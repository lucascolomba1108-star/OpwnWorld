using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Executes data-defined activities (sleep, eat, study, play, exercise...). An activity consumes simulated time,
    /// not real time: eight hours of sleep are a short animation followed by a clock jump.
    /// </summary>
    public class ActivitySystem
    {
        readonly Simulation sim;
        public ActivitySystem(Simulation sim) { this.sim = sim; }

        /// <summary>A person who gives an activity full attention (manual action) learns more than on autopilot.</summary>
        public const float ManualFocus = 1.5f;

        /// <summary>The first hour of practice teaches the most: a six-hour block is worth about three focused hours.</summary>
        public static float LearningHours(int minutes) => (float)Math.Pow(Math.Max(0, minutes) / 60.0, 0.6);

        public ActivityDef Get(string id) => sim.content.activities.TryGetValue(id, out var a) ? a : null;

        public bool CanPerform(ActivityDef a, out string reason, string placeId = null, bool ignoreGrounding = false)
        {
            reason = "";
            var p = sim.Player;
            int age = sim.PlayerAge;
            if (age < a.minAge) { reason = "A partir de " + a.minAge + " anos"; return false; }
            if (age > a.maxAge) { reason = "Você já passou dessa fase"; return false; }
            if(a.project!="")
            {
                sim.state.youth.projects.TryGetValue(a.project,out int done);
                if(done>=a.step) { reason="Etapa concluída"; return false; }
                if(done+1!=a.step)
                {
                    reason="Conclua a etapa anterior";
                    foreach(var pending in sim.content.activities.Values)
                        if(pending.project==a.project && pending.step==done+1)
                        { reason="Primeiro · "+pending.name; break; }
                    return false;
                }
            }
            if (a.requiresItem != "" && !p.HasItem(a.requiresItem))
            {
                reason = "Precisa de: " + (sim.content.items.TryGetValue(a.requiresItem, out var it) ? it.name : a.requiresItem);
                return false;
            }
            if (!sim.kin.HasPet(a.requiresPet)) { reason = KinSystem.PetNeedText(sim, a.requiresPet); return false; }
            if (!sim.vehicles.Meets(a.requiresVehicle)) { reason = a.requiresVehicle == "motor" ? "Precisa de um veículo a motor" : "Precisa de um veículo"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (a.openFrom >= 0 && (hour < a.openFrom || hour >= a.openTo)) { reason = "Disponível das " + a.openFrom + "h às " + a.openTo + "h"; return false; }
            if (a.cost > 0 && sim.PlayerMoney < sim.economy.Price(a.cost)) { reason = "Custa " + GameCalendar.Money(sim.economy.Price(a.cost)); return false; }
            // Grounded: no leisure or social outing outside home (school, courses, work, health and chores go on).
            if (!ignoreGrounding && sim.youth.BlocksActivity(a, placeId, out string grounded)) { reason = grounded; return false; }
            if (a.IsBundle)
            {
                // A bundle is offered while at least one of its steps can be done now.
                foreach (var id in a.bundle)
                {
                    var m = Get(id);
                    if (m != null && !m.IsBundle && CanPerform(m, out _, placeId)) return true;
                }
                reason = "Nada para fazer agora";
                return false;
            }
            if (a.special == "meal")
            {
                var h = sim.HouseholdOf(p);
                if (h == null || h.foodStock < 1) { reason = "Não há comida em casa"; return false; }
                if (p.needs.satiety > 92) { reason = "Você está sem fome"; return false; }
            }
            if (a.special == "sleep" && a.minutes >= 240 && p.needs.energy > 85) { reason = "Você está sem sono"; return false; }
            if (!a.restful && a.special != "meal" && a.special != "shower" && p.needs.energy < 6) { reason = "Você está exausto"; return false; }
            return true;
        }

        public int ManualMinutes(ActivityDef a)
        {
            if (a.IsBundle)
            {
                int total = 0;
                foreach (var id in a.bundle)
                {
                    var m = Get(id);
                    if (m != null && !m.IsBundle && CanPerform(m, out _)) total += ManualMinutes(m);
                }
                return Math.Max(1, total);
            }
            if (a.special == "sleep" && a.minutes >= 240)
            {
                int mod = GameCalendar.MinuteOfDay(sim.Now);
                // At night you sleep until 06:00; during the day, a full sleep.
                if (mod >= 19 * 60) return Math.Max(180, GameCalendar.MinutesPerDay - mod + 6 * 60);
                if (mod < 5 * 60) return Math.Max(120, 6 * 60 - mod);
            }
            return a.minutes;
        }

        public ActionResult PerformManual(ActivityDef a, string placeId = null, bool sneaking = false)
        {
            if (!CanPerform(a, out string reason, placeId, sneaking)) return ActionResult.Fail(reason);
            var snap = Snapshot.Take(sim);
            var home = sim.household.Snapshot();
            int minutes = ManualMinutes(a);
            if (!Perform(a, minutes, placeId, true, sneaking)) return ActionResult.Fail("Não foi possível " + a.name.ToLowerInvariant() + ".");
            var r = ActionResult.Ok(a.name + " — " + GameCalendar.FormatDuration(minutes));
            r.deltas = snap.Diff(sim);
            foreach (var line in sim.household.Diff(home)) r.deltas.Add(line);
            return r;
        }

        /// <summary>Core execution shared by manual interactions and the automated routine.</summary>
        public bool Perform(ActivityDef a, int minutes, string placeId = null, bool manual = false, bool sneaking = false)
        {
            if (minutes <= 0) return true;
            var p = sim.Player;
            if(a.project!="" && (minutes<a.minutes || !CanPerform(a,out _,placeId,sneaking))) return false;
            if (a.IsBundle) return PerformBundle(a, minutes, placeId, manual);
            if (a.special == "meal") return Meal(p, false);
            float scale = minutes / (float)Math.Max(1, a.minutes);
            float h = minutes / 60f;
            float learn = LearningHours(minutes) * (manual ? ManualFocus : 1f);
            if (a.cost > 0 && !sim.economy.PlayerPay(sim.economy.Price(a.cost * scale), placeId, a.name)) return false;

            sim.time.Advance(minutes, a);
            if (!p.alive) return true;
            if(a.project!="")
            {
                sim.state.youth.projects[a.project]=a.step;
                if(a.step==3)
                {
                    sim.youth.AddPopularity(3);
                    sim.relationships.PassiveContact("classmate",.8f);
                    sim.Notify("Projeto concluído · "+a.name+" · +3 de popularidade");
                }
                else
                    foreach(var next in sim.content.activities.Values)
                        if(next.project==a.project && next.step==a.step+1)
                        { sim.Notify("Próxima etapa · "+next.name); break; }
            }

            // Learning keeps its pace per year of age: a day of practice is worth LifePace days of the former long year.
            float pace = learn * GameCalendar.LifePace;
            foreach (var kv in a.gains)
            {
                if (Array.IndexOf(Attributes.Keys, kv.Key) >= 0) p.attr.Add(kv.Key, kv.Value * pace);
                else p.AddSkill(kv.Key, kv.Value * pace);
            }
            if (a.effects.Count > 0) Effects.Apply(sim, a.effects, null, a.special == "shower" ? 1f : scale);
            if (a.household.Count > 0) { sim.household.Apply(a, scale, manual); sim.youth.OnChore(a, scale); }
            sim.kin.OnPetCare(a, scale);

            switch (a.special)
            {
                case "study": sim.education.OnStudy(p, minutes); break;
                case "vehicle_fuel": sim.vehicles.Refuel(); break;
                case "vehicle_care": sim.vehicles.Care(8f * scale); break;
                case "vehicle_service": sim.vehicles.Care(100f); break;
                case "play":
                    sim.relationships.PassiveContact(sim.PlayerAge < 18 ? "classmate" : "friend", 0.15f * pace);
                    if (p.HasItem("bola")) p.needs.Add("happiness", 1.5f * h);
                    break;
                case "social": sim.relationships.PassiveContact("friend", 0.3f * pace); break;
                case "family": sim.relationships.FamilyReaction(0.25f * pace); break;
                case "content":
                {
                    float followers = sim.state.meta.Stat("followers");
                    float gain = (2f + p.attr.creativity * 0.15f + p.attr.charisma * 0.1f + p.Skill("midia") * 0.3f)
                                 * (float)Math.Sqrt(1f + followers / 4000f) * sim.Rng.Range(0.6f, 1.5f) * h * GameCalendar.LifePace;
                    sim.state.meta.AddStat("followers", (float)Math.Round(gain));
                    sim.state.meta.stats["postedThisWeek"] = 1;
                    sim.career.UpdateInfluencer();
                    break;
                }
            }
            return true;
        }

        /// <summary>
        /// Runs the steps of a bundle in order, each for its own duration. Steps that cannot be done now (no food, no money,
        /// closed, too young) are skipped. By hand the bundle lasts as long as its steps; in the automatic routine it fills
        /// exactly the time given (what is left over is spent resting, steps that no longer fit are dropped).
        /// </summary>
        bool PerformBundle(ActivityDef a, int minutes, string placeId, bool manual)
        {
            long start = sim.Now;
            foreach (var id in a.bundle)
            {
                var m = Get(id);
                if (m == null || m.IsBundle || sim.state.meta.gameOver) continue;
                int left = manual ? int.MaxValue : minutes - (int)(sim.Now - start);
                int need = ManualMinutes(m);
                if (need > left) break;
                if (!CanPerform(m, out _, placeId)) continue;
                Perform(m, need, m.cost > 0 ? (sim.household.PlaceFor(m) ?? placeId) : placeId, manual);
            }
            int rest = minutes - (int)(sim.Now - start);
            if (!manual && rest > 0 && !sim.state.meta.gameOver) sim.time.Advance(rest, Get("rest"));
            return true;
        }

        /// <summary>Eats a meal: from the pantry at home when available, otherwise buys a snack.</summary>
        public bool Meal(CharacterState p, bool allowSnack)
        {
            var h = sim.HouseholdOf(p);
            if (h != null && h.foodStock >= 1)
            {
                h.foodStock -= 1;
                sim.time.Advance(30, Get("eat_home"));
                p.needs.Add("satiety", 45);
                p.needs.Add("happiness", 1);
                return true;
            }
            if (allowSnack && sim.content.items.TryGetValue("lanche", out var snack))
            {
                double price = sim.economy.Price(snack.price);
                if (sim.economy.PlayerPay(price, "supermarket", snack.name))
                {
                    sim.time.Advance(15, Get("eat_home"));
                    foreach (var kv in snack.needs) p.needs.Add(kv.Key, kv.Value);
                    return true;
                }
            }
            return false;
        }
    }
}
