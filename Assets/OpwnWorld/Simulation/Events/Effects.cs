using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Data-driven conditions: the vocabulary events, choices and content use to query the world.</summary>
    public static class Conditions
    {
        /// <summary>Every condition type content may use (checked when the content loads).</summary>
        public static readonly string[] Known =
        {
            "ageMin", "ageMax", "employed", "student", "inCourse", "inTerm", "hasItem", "needBelow", "needAbove", "attrBelow", "attrAbove",
            "moneyAbove", "moneyBelow", "statAbove", "statBelow", "profession", "area", "shift", "managerial", "dependent", "familyArrears",
            "hasFriend", "hasPartner", "crime", "recession",
            "flag", "flagDays", "skillAbove", "skillBelow", "educationMin", "married", "hasChild", "hasVehicle", "ownsBusiness", "retired",
            "weekend", "season", "city", "hasRival", "traitAbove", "traitBelow", "hasJob", "savingsAbove", "interviewArea",
            "creditAbove", "creditBelow", "ownsHome", "inDebt", "defaulted",
            "grounded", "popularityAbove", "popularityBelow", "crowd",
            "inTeam", "proAthlete", "fan", "sport", "coach", "agent", "agentRep", "clients",
            "inParty", "party", "campaigning", "inOffice", "office", "executive", "approvalAbove", "approvalBelow", "exposureAbove", "govParty",
            "prison", "badge", "macroAbove", "macroBelow", "investor",
            "musician", "fansAbove", "fameAbove", "signed", "songsAbove", "songQualityAbove", "inBand", "released", "instrumentAbove", "show"
        };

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
                case "prison": return sim.crime.CheckPrison(c.key, c.value);
                case "badge": return sim.crime.CheckBadge(c.key, c.value);
                case "macroAbove": return sim.macro.Measure(c.key) >= c.value;   // the state of the economy: prices by family, interest, the market, the currency
                case "macroBelow": return sim.macro.Measure(c.key) <= c.value;
                case "investor": return (sim.state.macro.holdings.Count > 0) == (c.value != 0);
                case "recession": return (sim.state.economy.phase == 2) == (c.value != 0);
                case "flag": return sim.events.HasMark(c.key) == (c.value != 0);
                case "flagDays": return sim.events.HasMark(c.key) && sim.Today - sim.state.events.flags[c.key] >= c.value;
                case "statBelow": return sim.state.meta.Stat(c.key) < c.value;
                case "skillAbove": return p.Skill(c.key) > c.value;
                case "skillBelow": return p.Skill(c.key) < c.value;
                case "educationMin": return Enum.TryParse(c.key, true, out EducationLevel level) && p.education.level >= level;
                case "married": return sim.family.IsSpouse(sim.family.Partner) == (c.value != 0);
                case "hasChild": return sim.family.Children().Count >= Math.Max(1, (int)c.value);
                case "hasVehicle": return sim.vehicles.Meets(c.key == "" ? "any" : c.key) == (c.value != 0);
                case "ownsBusiness": return sim.state.businesses.Exists(b => b.ownerId == p.id) == (c.value != 0);
                case "retired": return p.retired == (c.value != 0);
                case "hasJob": return (p.job != null) == (c.value != 0);
                case "creditAbove": return sim.bank.Score > c.value;
                case "creditBelow": return sim.bank.Score < c.value;
                case "ownsHome": return (sim.state.credit.properties.Count > 0) == (c.value != 0);
                case "inDebt": return (sim.state.credit.loans.Count > 0) == (c.value != 0);
                case "defaulted": return sim.state.credit.defaulted == (c.value != 0);
                case "weekend": return GameCalendar.IsWeekend(sim.Today) == (c.value != 0);
                case "season": return GameCalendar.SeasonOf(sim.Today) == (int)c.value;
                case "city":
                {
                    string here = sim.state.meta.districtId != "" ? sim.state.meta.districtId : sim.content.world.startDistrict;
                    return (here == c.key) == (c.value != 0);
                }
                case "hasRival": return (sim.relationships.CountOfKind(RelationKind.Rival, RelationKind.Rival) >= 1) == (c.value != 0);
                case "traitAbove": return Trait(p, c.key) > c.value;
                case "traitBelow": return Trait(p, c.key) < c.value;
                case "interviewArea": return (sim.career.InterviewArea == c.key) == (c.value != 0);
                case "grounded": case "popularityAbove": case "popularityBelow": case "crowd": return sim.youth.Check(c);
                case "inTeam": case "proAthlete": case "fan": case "sport": case "coach": case "agent": case "agentRep": case "clients": return sim.sports.Check(c);
                case "inParty": case "party": case "campaigning": case "inOffice": case "office": case "executive":
                case "approvalAbove": case "approvalBelow": case "exposureAbove": case "govParty": return sim.politics.Check(c);
                case "musician": case "fansAbove": case "fameAbove": case "signed": case "songsAbove": case "songQualityAbove":
                case "inBand": case "released": case "instrumentAbove": case "show": return sim.music.Check(c);
                case "savingsAbove": { var acc = sim.AccountOf(p); return acc != null && acc.savings >= sim.economy.Price(c.value); }
            }
            return true;
        }

        /// <summary>A personality trait of the player on the 0..100 scale content uses (stored as 0..1).</summary>
        public static float Trait(CharacterState c, string key)
        {
            var per = c.personality;
            switch (key)
            {
                case "extroversion": return per.extroversion * 100f;
                case "ambition": return per.ambition * 100f;
                case "kindness": return per.kindness * 100f;
                case "diligence": return per.diligence * 100f;
            }
            return 50f;
        }

        /// <summary>Upbringing and choices bend the personality slowly: <paramref name="delta"/> is in the stored 0..1 scale.</summary>
        public static void AddTrait(CharacterState c, string key, float delta)
        {
            var per = c.personality;
            switch (key)
            {
                case "extroversion": per.extroversion = MathUtil.Clamp01(per.extroversion + delta); break;
                case "ambition": per.ambition = MathUtil.Clamp01(per.ambition + delta); break;
                case "kindness": per.kindness = MathUtil.Clamp01(per.kindness + delta); break;
                case "diligence": per.diligence = MathUtil.Clamp01(per.diligence + delta); break;
            }
        }
    }

    /// <summary>Data-driven effects applied to the player and the world by activities, events and decisions.</summary>
    public static class Effects
    {
        /// <summary>Every effect type content may use (checked when the content loads). The three "npc" ones are applied by
        /// the NPC system to the person of the event.</summary>
        public static readonly string[] Known =
        {
            "need", "attr", "skill", "jobskill", "perf", "knowledge", "stat", "food", "item", "rel", "money", "quality", "bizcash",
            "job", "fire", "raise", "credit", "log", "crime", "flag", "later", "personality", "interview", "npcMood", "npcMemory", "npcMoney",
            "ground", "popularity", "match", "politics", "prison", "music", "coach", "agent", "badge"
        };

        public static readonly string[] Traits = { "extroversion", "ambition", "kindness", "diligence" };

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
                    case "raise": sim.career.GrantRaise(v); break;
                    case "credit": sim.bank.AddScore(v); break;
                    case "log": sim.Log(LogKind.Life, e.text, true); break;
                    case "crime": sim.crime.Resolve(e.key); break;
                    case "flag": if (e.value < 0) sim.events.ClearMark(e.key); else sim.events.SetMark(e.key); break;
                    case "later": sim.events.Schedule(e.key, npcId, (int)Math.Max(1, e.value)); break;
                    case "personality": Conditions.AddTrait(p, e.key, v / 100f); break;
                    case "interview": sim.career.InterviewEffect(e.key, v); break;
                    case "ground": case "popularity": sim.youth.ApplyEffect(e, v); break;
                    case "match": sim.sports.ApplyEffect(e, v); break;
                    case "coach": case "agent": sim.sports.ApplyCareerEffect(e, v); break;
                    case "politics": sim.politics.ApplyEffect(e, v, npcId); break;
                    case "prison": sim.crime.ApplyPrison(e, v); break;
                    case "music": sim.music.ApplyEffect(e, v, npcId); break;
                    case "badge": sim.crime.ApplyBadge(e, v); break;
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
