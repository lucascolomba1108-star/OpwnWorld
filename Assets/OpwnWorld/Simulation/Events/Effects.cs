using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Data-driven conditions: the vocabulary events, choices and content use to query the world.</summary>
    public static class Conditions
    {
        public static bool Check(Simulation sim, List<ConditionDef> list)
        {
            if (list == null) return true;
            foreach (var c in list) if (!Check(sim, c)) return false;
            return true;
        }

        public static bool Check(Simulation sim, ConditionDef c)
        {
            var p = sim.Player;
            int age = sim.PlayerAge;
            switch (c.type)
            {
                case "ageMin": return age >= c.value;
                case "ageMax": return age <= c.value;
                case "employed": return (sim.career.HasShiftJob(p)) == (c.value != 0);
                case "student": return p.education.InBasicSchool == (c.value != 0);
                case "inCourse": return p.education.InCourse == (c.value != 0);
                case "inTerm": return sim.education.InTerm(sim.Today) == (c.value != 0);
                case "hasItem": return p.HasItem(c.key) == (c.value != 0);
                case "needBelow": return p.needs.Get(c.key) < c.value;
                case "needAbove": return p.needs.Get(c.key) > c.value;
                case "attrBelow": return p.attr.Get(c.key) < c.value;
                case "attrAbove": return p.attr.Get(c.key) > c.value;
                case "moneyAbove": return sim.PlayerMoney >= sim.economy.Price(c.value);
                case "moneyBelow": return sim.PlayerMoney < sim.economy.Price(c.value);
                case "statAbove": return sim.state.meta.Stat(c.key) >= c.value;
                case "profession": return p.job != null && p.job.professionId == c.key;
                case "area": { var prof = sim.career.Prof(p); return prof != null && prof.area == c.key; }
                case "shift": return p.job != null && p.job.shift == c.key;
                case "managerial": return sim.career.IsManager(p) == (c.value != 0);
                case "dependent": return sim.PlayerIsDependent == (c.value != 0);
                case "familyArrears": { var h = sim.HouseholdOf(p); return h != null && h.weeksInArrears >= c.value; }
                case "hasFriend": return sim.relationships.CountOfKind(RelationKind.Friend, RelationKind.BestFriend) >= Math.Max(1, c.value);
                case "hasPartner": return (p.partnerId != "") == (c.value != 0);
                case "crime": return sim.crime.Check(c.key, c.value);
                case "recession": return (sim.state.economy.phase == 2) == (c.value != 0);
            }
            return true;
        }
    }

    /// <summary>Data-driven effects applied to the player and the world by activities, events and decisions.</summary>
    public static class Effects
    {
        public static void Apply(Simulation sim, List<EffectDef> effects, string npcId, float scale = 1f)
        {
            if (effects == null) return;
            var p = sim.Player;
            foreach (var e in effects)
            {
                float v = e.value * scale;
                switch (e.type)
                {
                    case "need": p.needs.Add(e.key, v); break;
                    case "attr": p.attr.Add(e.key, v); break;
                    case "skill": p.AddSkill(e.key, v); break;
                    case "jobskill": { var prof = sim.career.Prof(p); if (prof != null) p.AddSkill(prof.mainSkill, v); break; }
                    case "perf": if (p.job != null) p.job.performance = MathUtil.Clamp100(p.job.performance + v); break;
                    case "knowledge": if (p.education.InBasicSchool) p.education.knowledge += v; break;
                    case "stat": sim.state.meta.AddStat(e.key, v); break;
                    case "food": { var h = sim.HouseholdOf(p); if (h != null) h.foodStock = Math.Max(0, h.foodStock + v); break; }
                    case "item": p.items[e.key] = Math.Max(0, p.ItemCount(e.key) + (int)e.value); break;
                    case "rel": sim.relationships.Adjust(e.key, npcId, v); break;
                    case "money": Money(sim, e.key, v); break;
                    case "quality":
                    {
                        var b = p.job != null ? sim.GetBusiness(p.job.businessId) : null;
                        if (b != null) b.quality = MathUtil.Clamp(b.quality + v, 0.6f, 1.5f);
                        break;
                    }
                    case "bizcash":
                    {
                        var b = p.job != null ? sim.GetBusiness(p.job.businessId) : null;
                        if (b == null) break;
                        double amount = sim.economy.Price(Math.Abs(v));
                        string world = sim.state.economy.worldAccountId;
                        if (v < 0) b.weekCosts += sim.economy.TransferUpTo(b.accountId, world, amount, "Investimento");
                        else if (sim.economy.Transfer(world, b.accountId, amount, "Vendas extras")) b.weekRevenue += amount;
                        break;
                    }
                    case "job":
                    {
                        if (!sim.content.professions.TryGetValue(e.key, out var prof)) break;
                        if (!sim.career.CheckRequirements(p, prof, out _, out bool apprentice)) break;
                        foreach (var b in sim.state.businesses)
                        {
                            var type = sim.content.TypeOf(b.placeId);
                            if (type == null || !type.jobs.Exists(j => j.profession == prof.id)) continue;
                            bool part = apprentice || p.education.InBasicSchool;
                            sim.career.Hire(p, b, prof, 0, part, apprentice);
                            sim.Log(LogKind.Career, "Você começou a trabalhar como " + sim.career.Title(p) + " em " + b.name + ".", true);
                            break;
                        }
                        break;
                    }
                    case "fire": sim.career.Fire(p, e.text); break;
                    case "log": sim.Log(LogKind.Life, e.text, true); break;
                    case "crime": sim.crime.Resolve(e.key); break;
                }
            }
        }

        /// <summary>Positive: the player receives (from the family, employer or the world). Negative: the player pays.</summary>
        static void Money(Simulation sim, string counterpart, float value)
        {
            var p = sim.Player;
            double amount = sim.economy.Price(Math.Abs(value));
            string other = sim.state.economy.worldAccountId;
            if (counterpart == "family")
            {
                var h = sim.HouseholdOf(p);
                if (h != null && h.accountId != p.accountId) other = h.accountId;
            }
            else if (counterpart == "employer" && p.job != null)
            {
                var b = sim.GetBusiness(p.job.businessId);
                if (b != null) { other = b.accountId; if (value > 0) b.weekCosts += amount; }
            }
            if (value > 0) sim.economy.TransferUpTo(other, p.accountId, amount, "Recebido");
            else sim.economy.TransferUpTo(p.accountId, other, amount, "Pago");
        }
    }
}
