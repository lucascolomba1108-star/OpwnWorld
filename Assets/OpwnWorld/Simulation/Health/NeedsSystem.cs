using System;

namespace OpwnWorld.Sim
{
    /// <summary>Physical and emotional needs of the player over time, and their effect on health.</summary>
    public class NeedsSystem
    {
        readonly Simulation sim;
        public NeedsSystem(Simulation sim) { this.sim = sim; }

        public void ApplyTime(CharacterState c, int minutes, ActivityDef activity)
        {
            if (c == null || !c.alive) return;
            var n = c.needs;
            float h = minutes / 60f;
            bool sleeping = activity != null && activity.special == "sleep";

            n.Add("satiety", -(sleeping ? 1.1f : 3.2f) * h);
            if (activity == null || !activity.restful) n.Add("energy", -4.0f * h);
            n.Add("hygiene", -(sleeping ? 0.6f : 2.0f) * h);
            n.Add("stress", -0.15f * h);

            if (activity != null)
            {
                foreach (var kv in activity.needs)
                {
                    float v = kv.Value;
                    if (sleeping && kv.Key == "energy") v *= SleepQuality(c);
                    n.Add(kv.Key, v * h);
                }
            }

            // Well-being drifts towards a baseline defined by how well the other needs are met.
            float comfort = HomeComfort(c);
            float target = 52 + (n.satiety - 50) * 0.18f + (n.energy - 50) * 0.12f + (n.hygiene - 50) * 0.06f - n.stress * 0.28f + comfort * 12f;
            n.happiness = MathUtil.Clamp100(n.happiness + (target - n.happiness) * Math.Min(1f, 0.025f * h));

            float dh = 0;
            // Neglect wears health down over weeks, not hours: there is time to notice and react.
            if (n.satiety < 12) dh -= 0.25f * h;
            if (n.energy < 6) dh -= 0.15f * h;
            if (n.hygiene < 8) dh -= 0.04f * h;
            if (n.stress > 88) dh -= 0.06f * h;
            if (dh == 0 && n.satiety > 35 && n.energy > 20) dh = (0.06f + c.attr.fitness / 2000f) * h;
            float cap = HealthCap(c);
            n.health = MathUtil.Clamp(n.health + dh, 0, cap);

            if (n.health <= 0 && c == sim.Player)
            {
                // Before old age a collapse ends in the public hospital, not in the cemetery.
                if (c.AgeYears(sim.Today) < 65) Hospitalize(c);
                else sim.EndGame("A saúde chegou ao limite.");
            }
        }

        void Hospitalize(CharacterState c)
        {
            var n = c.needs;
            n.health = 35;
            n.energy = Math.Max(n.energy, 60);
            n.satiety = Math.Max(n.satiety, 70);
            n.hygiene = Math.Max(n.hygiene, 60);
            n.stress = MathUtil.Clamp100(n.stress + 10);
            n.happiness = MathUtil.Clamp100(n.happiness - 15);
            sim.state.meta.AddStat("hospitalizations", 1);
            sim.relationships.FamilyReaction(1);
            sim.Log(LogKind.Health, "Você passou mal e foi internado no hospital público. Recebeu alta fraco, mas vivo: cuide do sono e da alimentação.", true);
        }

        /// <summary>Maximum health declines slowly with old age.</summary>
        public float HealthCap(CharacterState c)
        {
            int age = c.AgeYears(sim.Today);
            float cap = age <= 60 ? 100f : Math.Max(25f, 100f - (age - 60) * 1.7f);
            if (c == sim.Player && sim.state.emergency.recoveryUntil > sim.Today) cap -= 15;
            return Math.Max(20f, cap - (c.mobilityLoss ? 5 : 0));
        }

        public float SleepQuality(CharacterState c)
        {
            float q = 0.9f + HomeComfort(c) * 0.25f;
            if (c.needs.satiety < 20) q -= 0.15f;
            if (c.needs.stress > 75) q -= 0.1f;
            return q;
        }

        /// <summary>0..1: comfort of the home (base comfort of the dwelling plus installed upgrades).</summary>
        public float HomeComfort(CharacterState c)
        {
            var h = sim.HouseholdOf(c);
            if (h == null) return 0;
            float comfort = sim.content.places.TryGetValue(h.homePlaceId, out var p) ? p.comfort : 0f;
            foreach (var up in h.upgrades)
                if (sim.content.items.TryGetValue(up, out var item) && item.gains.TryGetValue("comfort", out var g)) comfort += g;
            if (sim.Player != null && h.id == sim.Player.householdId) comfort += sim.furniture.ComfortBonus();
            // A tidy home is more comfortable (better sleep, better mood); a neglected one is not.
            comfort += (sim.household.TidyOf(c) - 50f) / 50f * 0.08f;
            return MathUtil.Clamp01(comfort);
        }

        /// <summary>Once a day: age-related mortality for the player.</summary>
        public void DayStart(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            int age = p.AgeYears(day);
            if (p.griefUntil > day) p.needs.Add("stress", 2);
            if (sim.state.emergency.recoveryUntil == day && day > 0)
                sim.Log(LogKind.Health, "Fim do período de recuperação.", true);
            if (age < 70) return;
            float yearly = 0.02f + (age - 70) * 0.012f + (100 - p.needs.health) * 0.002f;
            if (sim.Rng.Chance(yearly / GameCalendar.DaysPerYear)) sim.EndGame("Partiu em paz, de causas naturais.");
        }

        public static string Describe(string key, float v)
        {
            if (key == "stress") return v > 75 ? "muito alto" : v > 45 ? "moderado" : "baixo";
            return v > 75 ? "ótimo" : v > 45 ? "ok" : v > 20 ? "baixo" : "crítico";
        }
    }
}
