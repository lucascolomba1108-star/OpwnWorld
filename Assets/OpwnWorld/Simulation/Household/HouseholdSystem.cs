using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Household upkeep: eight meters per home (cleanliness, laundry, dishes, trash, supplies, paperwork, maintenance,
    /// plants and pets) that decay a little every day and are lifted by chores. Neglect has consequences for the
    /// player's needs, family and visitors; a tidy home gives a small, real benefit.
    /// While the player lives the routine automatically, <see cref="Autopilot"/> spends part of the free time on the
    /// chore that needs it most, according to discipline and available time, so long stretches can be skipped without the home
    /// (or the player) falling apart. Other members of the household do their share every day.
    /// </summary>
    public class HouseholdSystem
    {
        public static readonly string[] Meters = { "cleanliness", "laundry", "dishes", "trash", "supplies", "paperwork", "maintenance", "plants" };

        public static string Label(string key)
        {
            switch (key)
            {
                case "cleanliness": return "Limpeza da casa";
                case "laundry": return "Roupa limpa";
                case "dishes": return "Louça";
                case "trash": return "Lixo";
                case "supplies": return "Suprimentos da casa";
                case "paperwork": return "Contas e papéis";
                case "maintenance": return "Reparos";
                case "plants": return "Plantas e bichos";
            }
            return key;
        }

        readonly Simulation sim;
        Dictionary<string, UpkeepState> index;
        readonly Dictionary<string, string> placeByType = new Dictionary<string, string>();
        Dictionary<string, ActivityDef> autopilotActs;

        public HouseholdSystem(Simulation sim) { this.sim = sim; }

        // ------------------------------------------------------------------------------------------------ state

        public UpkeepState Of(HouseholdState h)
        {
            if (h == null) return null;
            var list = sim.state.upkeep;
            if (index == null || index.Count != list.Count)
            {
                index = new Dictionary<string, UpkeepState>();
                foreach (var s in list) index[s.householdId] = s;
            }
            if (!index.TryGetValue(h.id, out var u))
            {
                u = new UpkeepState { householdId = h.id, lastDay = sim.Today };
                list.Add(u);
                index[h.id] = u;
            }
            return u;
        }

        public UpkeepState OfPlayer() => Of(sim.HouseholdOf(sim.Player));

        /// <summary>0..100: how orderly the home is (what visitors and the people living there notice).</summary>
        public static float Tidy(UpkeepState u) =>
            0.35f * u.cleanliness + 0.25f * u.dishes + 0.20f * u.trash + 0.10f * u.laundry + 0.10f * u.plants;

        /// <summary>Tidiness of the home of a character; 50 (neutral) when nothing is known.</summary>
        public float TidyOf(CharacterState c)
        {
            if (c == null || c.householdId == null) return 50f;
            var h = sim.HouseholdOf(c);
            return h == null ? 50f : Tidy(Of(h));
        }

        public List<KeyValuePair<string, float>> Status()
        {
            var list = new List<KeyValuePair<string, float>>();
            var u = OfPlayer();
            if (u != null) foreach (var m in Meters) list.Add(new KeyValuePair<string, float>(m, u.Get(m)));
            return list;
        }

        public static string Describe(float v) => v >= 75 ? "em ordem" : v >= 45 ? "aceitável" : v >= 20 ? "precisa de atenção" : "crítico";

        public float[] Snapshot()
        {
            var u = OfPlayer();
            var a = new float[Meters.Length];
            if (u != null) for (int i = 0; i < Meters.Length; i++) a[i] = u.Get(Meters[i]);
            return a;
        }

        /// <summary>What changed in the home since <paramref name="before"/>, ready for the result of an action.</summary>
        public List<string> Diff(float[] before)
        {
            var list = new List<string>();
            var u = OfPlayer();
            if (u == null || before == null) return list;
            for (int i = 0; i < Meters.Length; i++)
            {
                float d = u.Get(Meters[i]) - before[i];
                if (Math.Abs(d) >= 1f) list.Add((d > 0 ? "+" : "−") + Math.Abs(d).ToString("0") + " " + Label(Meters[i]));
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ chores

        /// <summary>Applies the household effect of a finished activity to the home of the player.</summary>
        public void Apply(ActivityDef a, float scale, bool manual)
        {
            if (a.household.Count == 0) return;
            var u = OfPlayer();
            if (u == null) return;
            // Doing it yourself, with attention, is worth a bit more than the minimum the autopilot gets away with.
            float k = scale * (manual ? 1.25f : 1f);
            foreach (var kv in a.household) u.Add(kv.Key, kv.Value > 0 ? kv.Value * k : kv.Value * scale);
        }

        /// <summary>Place (id) where an activity happens, used to pay the right business; null when it is a home chore.</summary>
        public string PlaceFor(ActivityDef a)
        {
            foreach (var tag in a.places)
            {
                if (placeByType.TryGetValue(tag, out var cached)) { if (cached != "") return cached; continue; }
                string found = "";
                if (sim.content.placeTypes.ContainsKey(tag))
                    foreach (var p in sim.content.placeList) if (p.type == tag) { found = p.id; break; }
                placeByType[tag] = found;
                if (found != "") return found;
            }
            return null;
        }

        void BuildAutopilot()
        {
            autopilotActs = new Dictionary<string, ActivityDef>();
            foreach (var a in sim.content.activityList)
                if (a.autopilotFor != "" && !autopilotActs.ContainsKey(a.autopilotFor)) autopilotActs[a.autopilotFor] = a;
        }

        /// <summary>
        /// Called at the start of a free block of the routine. Looks after the chore that is most behind, as much as the
        /// character's discipline and the time left in the block allow. Never touches blocks taken by school or work.
        /// </summary>
        public void Autopilot(long blockEnd)
        {
            var p = sim.Player;
            if (p == null || !p.alive || sim.state.meta.gameOver) return;
            int age = sim.PlayerAge;
            if (age < 12) return;
            var h = sim.HouseholdOf(p);
            if (h == null) return;
            int avail = (int)(blockEnd - sim.Now);
            if (avail < 40 || p.needs.energy < 25 || p.needs.health < 25) return;
            if (autopilotActs == null) BuildAutopilot();
            var u = Of(h);
            bool head = h.accountId == p.accountId;
            float disc = p.attr.discipline;
            int budget = (int)Math.Min(120, avail * (0.2f + disc / 300f));
            float threshold = 28f + disc * 0.35f;
            if (!head) { budget /= 2; threshold = Math.Min(threshold, 45f); }

            int skipped = 0;   // bit per meter whose chore cannot be done right now (no money, too young...)
            for (int guard = 0; guard < 6; guard++)
            {
                int pickIndex = -1;
                float lowest = threshold;
                for (int i = 0; i < Meters.Length; i++)
                {
                    string m = Meters[i];
                    if ((skipped & (1 << i)) != 0) continue;
                    if (!head && m != "cleanliness" && m != "dishes" && m != "laundry" && m != "trash") continue;
                    float v = u.Get(m);
                    if (v < lowest) { lowest = v; pickIndex = i; }
                }
                if (pickIndex < 0) return;
                if (!autopilotActs.TryGetValue(Meters[pickIndex], out var act) || !CanDo(act)) { skipped |= 1 << pickIndex; continue; }
                int minutes = act.minutes;
                bool urgent = lowest < 18f;
                if (minutes > budget && !(urgent && minutes <= avail - 10)) { skipped |= 1 << pickIndex; continue; }
                if (!sim.activities.Perform(act, minutes, PlaceFor(act))) { skipped |= 1 << pickIndex; continue; }
                budget -= minutes;
                avail -= minutes;
                if (sim.state.meta.gameOver || avail < 20) return;
            }
        }

        bool CanDo(ActivityDef a)
        {
            int age = sim.PlayerAge;
            if (age < a.minAge || age > a.maxAge) return false;
            if (a.requiresItem != "" && !sim.Player.HasItem(a.requiresItem)) return false;
            if (!sim.vehicles.Meets(a.requiresVehicle)) return false;
            if (a.cost > 0 && sim.PlayerMoney < sim.economy.Price(a.cost) * 3) return false;
            return true;
        }

        // ------------------------------------------------------------------------------------------------ time

        /// <summary>Daily update (called when a day ends): wear, help from the others, consequences and benefits.</summary>
        public void DayEnded(long newDay)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            var h = sim.HouseholdOf(p);
            if (h == null) return;
            var u = Of(h);
            u.lastDay = newDay;

            int members = 0, adults = 0, teens = 0;
            foreach (var id in h.memberIds)
            {
                var m = sim.GetCharacter(id);
                if (m == null || !m.alive) continue;
                members++;
                if (m == p) continue;
                int a = m.AgeYears(newDay);
                if (a >= 16 && a < 80) adults++;
                else if (a >= 10 && a < 16) teens++;
            }
            if (members == 0) return;
            bool head = h.accountId == p.accountId;
            int age = p.AgeYears(newDay);

            // The others do their share: a partner or an adult child takes a large part of the daily chores. A child living
            // with working adults has them looking after the home, unless the family is going under.
            float help;
            if (head) help = Math.Min(0.7f, 0.3f * adults + 0.08f * teens);
            else if (adults > 0) help = h.weeksInArrears >= 2 ? 0.6f : 0.85f;
            else help = 0f;
            float load = 0.8f + 0.25f * members;
            float daily = load * (1f - help);

            u.cleanliness = MathUtil.Clamp100(u.cleanliness - (3.0f + (u.pestDays >= 3 ? 2f : 0f)) * daily);
            u.dishes = MathUtil.Clamp100(u.dishes - 25f * daily);
            u.trash = MathUtil.Clamp100(u.trash - 15f * daily);
            u.laundry = MathUtil.Clamp100(u.laundry - 5f * daily);
            u.plants = MathUtil.Clamp100(u.plants - 3f * daily);
            u.supplies = MathUtil.Clamp100(u.supplies - 1.5f * load);
            u.paperwork = MathUtil.Clamp100(u.paperwork - 1.5f);
            u.maintenance = MathUtil.Clamp100(u.maintenance - 0.4f);

            // What the others do is real work, not just less wear: they pull the home back towards a decent level every day.
            if (help > 0f)
            {
                float target = head ? 75f : (h.weeksInArrears >= 2 ? 40f : 70f);
                float pull = help * 0.5f;
                u.cleanliness += (target - u.cleanliness) * pull;
                u.dishes += (target - u.dishes) * pull;
                u.trash += (target - u.trash) * pull;
                u.laundry += (target - u.laundry) * pull;
                u.plants += (target - u.plants) * pull;
            }

            // A small child never lives in a pigsty: with nobody else at home the neighbours and relatives step in.
            if (!head && adults == 0 && age < 14)
                foreach (var m in Meters) if (u.Get(m) < 45f) u.Set(m, 45f);

            if (GameCalendar.IsSeasonStart(newDay)) WeekTick(h, u, head, members);

            Consequences(u, p, head, newDay);
        }

        void Consequences(UpkeepState u, CharacterState p, bool head, long day)
        {
            var n = p.needs;
            float tidy = Tidy(u);
            if (tidy >= 70f) { n.Add("happiness", 0.8f); n.Add("stress", -0.6f); }
            else if (tidy < 30f)
            {
                n.Add("happiness", -1.2f);
                n.Add("stress", 0.9f);
                Warn("house_messy", day, "A casa está uma bagunça e isso pesa no humor de quem mora nela. Vale arrumar um pouco.");
            }

            bool pests = u.dishes < 22f || u.trash < 15f;
            u.pestDays = pests ? u.pestDays + 1 : 0;
            if (u.pestDays >= 3)
            {
                Hurt(n, 0.3f);
                n.Add("happiness", -0.8f);
                Warn("house_pests", day, "Louça e lixo acumulados atraíram baratas e moscas. Limpe a cozinha e leve o lixo para fora.");
            }
            if (u.cleanliness < 30f) n.Add("hygiene", -2f);
            if (u.cleanliness < 12f) Hurt(n, 0.4f);
            if (u.laundry < 25f)
            {
                n.Add("hygiene", -3f);
                n.Add("happiness", -0.6f);
                Warn("house_laundry", day, "Acabaram as roupas limpas. Está na hora de lavar roupa.");
            }
            if (u.supplies < 15f)
            {
                n.Add("hygiene", -3f);
                n.Add("stress", 0.5f);
                Warn("house_supplies", day, "Faltam sabão, papel higiênico e produtos de limpeza em casa.");
            }
            if (u.plants < 20f) n.Add("happiness", -0.4f);

            // Saturdays are when people drop by: a tidy home is a pleasure to visit, a messy one is embarrassing.
            if (GameCalendar.Weekday(day) == 5 && sim.PlayerAge >= 13)
            {
                if (tidy < 25f)
                {
                    sim.relationships.PassiveContact("friend", -0.4f);
                    sim.relationships.FamilyReaction(-0.6f);
                }
                else if (tidy >= 70f)
                {
                    sim.relationships.PassiveContact("friend", 0.25f);
                    sim.relationships.FamilyReaction(0.2f);
                }
            }
        }

        static void Hurt(Needs n, float amount) => n.health = Math.Max(5f, n.health - amount);

        void Warn(string key, long day, string text)
        {
            var cd = sim.state.meta.cooldowns;
            if (cd.TryGetValue(key, out long last) && day - last < GameCalendar.DaysPerSeason) return;
            cd[key] = day;
            sim.Log(LogKind.Life, text, false);
        }

        /// <summary>
        /// Weekly, with the other bills (at the start of each season): the family looks after what the player does not,
        /// and unattended paperwork and repairs cost money. The meters themselves still wear day by day.
        /// </summary>
        void WeekTick(HouseholdState h, UpkeepState u, bool head, int members)
        {
            var eco = sim.state.economy;
            if (!head)
            {
                // Somebody else heads the household: they stock the cupboard, sort the bills and call the repairman if they can pay.
                if (u.supplies < 75f)
                {
                    double cost = sim.economy.Price(18 * members) * (100 - u.supplies) / 100.0;
                    double paid = sim.economy.TransferUpTo(h.accountId, WorldOrMarket(), cost, "Material de limpeza e higiene");
                    if (cost > 0) u.supplies += (100f - u.supplies) * (float)(paid / cost);
                }
                if (u.paperwork < 80f && h.debt <= 0) u.paperwork = 80f;
                if (u.maintenance < 70f)
                {
                    double cost = sim.economy.Price(60) * (85 - u.maintenance) / 30.0;
                    double paid = sim.economy.TransferUpTo(h.accountId, eco.worldAccountId, cost, "Pequenos reparos");
                    if (cost > 0) u.maintenance += (85f - u.maintenance) * (float)(paid / cost);
                }
                return;
            }

            var p = sim.Player;
            if (u.paperwork < 20f)
            {
                double fee = sim.economy.Price(PaperworkFine);
                sim.economy.TransferUpTo(p.accountId, eco.treasuryAccountId, fee, "Multa por papéis atrasados");
                p.needs.Add("stress", 4);
                sim.Log(LogKind.Money, "Contas e papéis acumulados custaram uma multa de " + GameCalendar.Money(fee) + " e muita dor de cabeça.", true);
                u.paperwork = Math.Max(u.paperwork, 35f);
            }
            if (u.maintenance < 25f && sim.Rng.Chance(0.5f))
            {
                double cost = sim.economy.Price(120);
                double paid = sim.economy.TransferUpTo(p.accountId, eco.worldAccountId, cost, "Conserto emergencial em casa");
                u.maintenance = Math.Max(u.maintenance, 45f + 25f * (float)(cost > 0 ? paid / cost : 1));
                p.needs.Add("stress", 5);
                p.needs.Add("happiness", -3);
                sim.Log(LogKind.Money, "Um problema que vinha sendo adiado estragou de vez (cano, fiação ou telhado): conserto de " + GameCalendar.Money(paid) + ".", true);
            }
        }

        /// <summary>Fine for overdue paperwork, charged with the weekly bills (a quarter of the former monthly fine, rounded up).</summary>
        public const float PaperworkFine = 8;

        string WorldOrMarket()
        {
            string place = null;
            foreach (var pl in sim.content.placeList) if (pl.type == "supermarket") { place = pl.id; break; }
            var biz = sim.BusinessAt(place);
            return biz != null ? biz.accountId : sim.state.economy.worldAccountId;
        }
    }
}
