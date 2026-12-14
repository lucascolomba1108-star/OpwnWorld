using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Society simulation. NPCs are never physically simulated when out of sight: their lives advance once a month
    /// through data (jobs, promotions, couples, births, retirement, death), and their whereabouts at any moment are
    /// derived from a schedule function so the visual layer can show only those who are nearby.
    /// </summary>
    public class NpcSystem
    {
        readonly Simulation sim;
        public NpcSystem(Simulation sim) { this.sim = sim; }

        public const int MaxPopulation = 60;

        // ------------------------------------------------------------------ schedule (pure function of time)

        /// <summary>Place where an NPC is at a given moment, or null when outside the simulated region.</summary>
        public string PlaceAt(CharacterState c, long clock)
        {
            if (c == null || !c.alive) return null;
            long day = GameCalendar.DayIndex(clock);
            int hour = GameCalendar.MinuteOfDay(clock) / 60;
            int age = c.AgeYears(day);
            string home = c.homePlaceId;
            if (hour < 6 || hour >= 22 || age < 6) return home;
            bool weekday = GameCalendar.Weekday(day) < 5;
            if (age < 18 && sim.education.IsSchoolDay(day) && hour >= 7 && hour < 12) return "school_public";
            if (c.job != null && weekday && hour >= 8 && hour < 17)
            {
                var biz = sim.GetBusiness(c.job.businessId);
                if (biz != null) return c.job.partTime && hour < 13 ? home : biz.placeId;
            }
            bool homeOffMap = !sim.content.places.TryGetValue(home ?? "", out var hp) || hp.offMap;
            if (homeOffMap) return home;   // people from other districts are only seen here while working/studying
            int period = (int)GameCalendar.PeriodOf(hour * 60);
            float r = Rng.Hash01(Rng.StableHash(c.id), day * 4 + period);
            if (hour < 8) return home;
            if (age < 13) return r < 0.5f ? "plaza" : home;
            if (period == (int)DayPeriod.Evening) return r < 0.62f ? home : r < 0.82f ? "plaza" : r < 0.93f ? "lanchonete" : "supermarket";
            return r < 0.45f ? home : r < 0.68f ? "plaza" : r < 0.82f ? "supermarket" : r < 0.92f ? "lanchonete" : "bazar";
        }

        public List<CharacterState> PeopleAt(string placeId, long clock)
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
                if (c != sim.Player && c.alive && PlaceAt(c, clock) == placeId) list.Add(c);
            return list;
        }

        /// <summary>What the NPC is doing there, for labels and idle behaviour.</summary>
        public string ActivityAt(CharacterState c, long clock)
        {
            string place = PlaceAt(c, clock);
            int hour = GameCalendar.MinuteOfDay(clock) / 60;
            if (place == null) return "";
            if (place == c.homePlaceId) return hour < 6 || hour >= 22 ? "Dormindo" : "Em casa";
            if (place == "school_public" && c.AgeYears(GameCalendar.DayIndex(clock)) < 18) return "Estudando";
            var biz = c.job != null ? sim.GetBusiness(c.job.businessId) : null;
            if (biz != null && biz.placeId == place) return "Trabalhando";
            return place == "plaza" ? "Passeando" : "Fazendo compras";
        }

        // ------------------------------------------------------------------ abstract life simulation

        public void DayStart(long day) { }

        public void MonthTick(long day)
        {
            var chars = sim.state.characters;
            int count = chars.Count;
            var eco = sim.state.economy;
            for (int i = 0; i < count; i++)
            {
                var c = chars[i];
                if (c == sim.Player || !c.alive) continue;
                int age = c.AgeYears(day);
                var rng = sim.Rng;

                if (age >= 70 && rng.Chance((0.02f + (age - 70) * 0.012f) / 12f)) { Die(c, day); continue; }

                if (age >= 65 && !c.retired && (c.job == null || !sim.career.Prof(c).selfEmployed) && rng.Chance(0.1f))
                {
                    if (c.job != null) sim.career.Quit(c);
                    c.retired = true;
                    Notable(c, "se aposentou");
                    continue;
                }

                if (age == 18 && c.education.level < EducationLevel.Medio && GameCalendar.MonthOf(day) == 12)
                    c.education.level = c.personality.diligence > 0.3f ? EducationLevel.Medio : EducationLevel.Fundamental;

                // Abstract schooling for neighbours: some take a short course at 19, the most dedicated graduate at 22.
                if (GameCalendar.MonthOf(day) == 12 && c.education.level >= EducationLevel.Medio)
                {
                    if (age == 19 && rng.Chance(0.35f)) GrantCourse(c, "curso");
                    else if (age == 22 && c.education.level < EducationLevel.Superior && c.personality.ambition + c.personality.diligence > 1.05f)
                    {
                        c.education.level = EducationLevel.Superior;
                        string course = GrantCourse(c, "superior");
                        if (course != null) Notable(c, "se formou em " + course);
                    }
                }

                if (age >= 18 && age < 65 && c.job == null && !c.retired)
                {
                    float chance = (1f - eco.unemployment * 3f) * 0.16f * (0.5f + c.personality.diligence);
                    if (rng.Chance(chance)) SeekJob(c);
                }
                else if (c.job != null && !sim.career.Prof(c).selfEmployed)
                {
                    float layoff = 0.003f + (eco.phase == 2 ? eco.unemployment * 0.03f : 0f);
                    if (rng.Chance(layoff))
                    {
                        sim.career.Fire(c, "");
                        Notable(c, "perdeu o emprego");
                    }
                }

                if (age >= 18 && age <= 45) Romance(c, age, day);
            }
        }

        string GrantCourse(CharacterState c, string kind)
        {
            var options = new List<CourseDef>();
            foreach (var course in sim.content.courses.Values)
                if (course.kind == kind && !c.education.completedCourses.Contains(course.id)) options.Add(course);
            if (options.Count == 0) return null;
            var pick = sim.Rng.Pick(options);
            c.education.completedCourses.Add(pick.id);
            return pick.name;
        }

        /// <summary>Qualified people look for the best-paid opening first.</summary>
        void SeekJob(CharacterState c)
        {
            BusinessState bestBiz = null; ProfessionDef bestProf = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null) continue;
                foreach (var slot in type.jobs)
                {
                    var prof = sim.content.professions[slot.profession];
                    if (prof.selfEmployed || !sim.career.CheckRequirements(c, prof, out _, out bool apprentice) || apprentice) continue;
                    int filled = 0;
                    foreach (var id in b.employeeIds) { var e = sim.GetCharacter(id); if (e?.job != null && e.job.professionId == prof.id) filled++; }
                    if (filled >= slot.slots) continue;
                    if (bestProf == null || prof.levels[0].salary > bestProf.levels[0].salary) { bestBiz = b; bestProf = prof; }
                }
            }
            if (bestProf == null) return;
            sim.career.Hire(c, bestBiz, bestProf, 0, false, false);
            Notable(c, "conseguiu emprego como " + bestProf.levels[0].title + " em " + bestBiz.name);
        }

        void Romance(CharacterState c, int age, long day)
        {
            var rng = sim.Rng;
            if (c.partnerId == "")
            {
                if (!rng.Chance(0.02f)) return;
                foreach (var o in sim.state.characters)
                {
                    if (o == c || o == sim.Player || !o.alive || o.partnerId != "" || o.householdId == c.householdId) continue;
                    int oa = o.AgeYears(day);
                    if (oa < 18 || Math.Abs(oa - age) > 8) continue;
                    c.partnerId = o.id; o.partnerId = c.id; c.partnerSince = o.partnerSince = day;
                    sim.relationships.Link(c, o, RelationKind.Partner, RelationKind.Partner, 70);
                    Notable(c, "começou a namorar " + o.firstName);
                    return;
                }
                return;
            }
            if (c.partnerId == sim.Player.id) return;
            var partner = sim.GetCharacter(c.partnerId);
            if (partner == null || !partner.alive) { c.partnerId = ""; return; }
            var rel = c.GetRelationship(partner.id);
            if (rel == null) return;
            if (rel.kind == RelationKind.Partner && day - c.partnerSince > GameCalendar.DaysPerYear && rng.Chance(0.04f))
            {
                sim.relationships.Link(c, partner, RelationKind.Spouse, RelationKind.Spouse, 80);
                Notable(c, "se casou com " + partner.firstName);
            }
            else if (rel.kind == RelationKind.Spouse && c.gender == Gender.Female && age <= 40 && sim.state.characters.Count < MaxPopulation && rng.Chance(0.01f))
            {
                var h = sim.HouseholdOf(c);
                if (h != null && h.memberIds.Count < 5) Birth(c, partner, h, day);
            }
        }

        void Birth(CharacterState mother, CharacterState father, HouseholdState h, long day)
        {
            var pop = sim.content.population;
            var gender = sim.Rng.Chance(0.5f) ? Gender.Female : Gender.Male;
            var baby = new CharacterState
            {
                id = sim.NewId("npc"), gender = gender,
                firstName = sim.Rng.Pick(gender == Gender.Female ? pop.femaleNames : pop.maleNames),
                lastName = mother.lastName, birthDay = day, householdId = h.id, homePlaceId = h.homePlaceId, accountId = h.accountId
            };
            baby.personality.extroversion = sim.Rng.Range(0.2f, 0.9f);
            baby.personality.kindness = sim.Rng.Range(0.3f, 0.95f);
            baby.personality.ambition = sim.Rng.Range(0.2f, 0.9f);
            baby.personality.diligence = sim.Rng.Range(0.3f, 0.9f);
            WorldGenerator.SeedAppearance(baby, 0);
            sim.Register(baby);
            h.memberIds.Add(baby.id);
            sim.relationships.Link(mother, baby, RelationKind.Child, RelationKind.Mother, 75);
            sim.relationships.Link(father, baby, RelationKind.Child, RelationKind.Father, 75);
            Notable(mother, "teve um bebê: " + baby.firstName);
        }

        void Die(CharacterState c, long day)
        {
            c.alive = false;
            c.deathDay = day;
            if (c.job != null) sim.career.Quit(c);
            var partner = sim.GetCharacter(c.partnerId);
            if (partner != null) partner.partnerId = "";
            c.partnerId = "";
            var h = sim.HouseholdOf(c);
            Notable(c, "faleceu aos " + c.AgeYears(day) + " anos", true);
            var p = sim.Player;
            var rel = p.GetRelationship(c.id);
            if (rel != null && (RelationshipSystem.IsFamily(rel.kind) || rel.affinity > 60))
            {
                p.needs.Add("happiness", -25);
                p.needs.Add("stress", 20);
            }
            if (h == null) return;
            // If the player's last guardian dies, the player inherits the household.
            if (h.id == p.householdId && h.accountId != p.accountId)
            {
                bool adultLeft = false;
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m != null && m != p && m.alive && m.AgeYears(day) >= 18) adultLeft = true;
                }
                if (!adultLeft)
                {
                    var acc = sim.GetAccount(h.accountId);
                    double inheritance = acc != null ? acc.balance : 0;
                    if (inheritance > 0) sim.economy.Transfer(h.accountId, p.accountId, inheritance, "Herança");
                    h.accountId = p.accountId;
                    sim.Log(LogKind.Life, "Você agora é responsável pela casa" + (inheritance > 0 ? " e herdou " + GameCalendar.Money(inheritance) + "." : "."), true);
                }
            }
        }

        /// <summary>Reports an NPC life event to the player when they know each other.</summary>
        public void Notable(CharacterState c, string what, bool force = false)
        {
            var p = sim.Player;
            if (p == null || c == p) return;
            c.history.Add(new HistoryEntry { day = sim.Today, text = what });
            if (c.history.Count > 30) c.history.RemoveAt(0);
            var rel = p.GetRelationship(c.id);
            if (rel == null) return;
            bool close = RelationshipSystem.IsFamily(rel.kind) || rel.affinity >= 40 || rel.kind == RelationKind.Partner || rel.kind == RelationKind.Spouse;
            if (!close && !force) return;
            string text = c.firstName + " " + what + ".";
            sim.phone.AddMessage(c, "Novidade: " + text);
            sim.Log(LogKind.Social, text, RelationshipSystem.IsFamily(rel.kind));
        }
    }
}
