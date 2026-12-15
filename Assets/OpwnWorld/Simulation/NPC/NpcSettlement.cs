using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Who lives where and who works where. Every family home of the two cities is lived in from the first day (two
    /// people or more), and no business stays without somebody: the founders take the posts of their own city, and
    /// each week a place that lost its last worker gets a new one.
    /// </summary>
    public partial class NpcSystem
    {
        /// <summary>Homes where somebody is alive.</summary>
        HashSet<string> OccupiedHomes()
        {
            var taken = new HashSet<string>();
            foreach (var h in sim.state.households)
                if (h.homePlaceId != null && !taken.Contains(h.homePlaceId) && AnyoneAlive(h)) taken.Add(h.homePlaceId);
            return taken;
        }

        bool IsFamilyHome(PlaceDef place) => place.type == "home" && !place.offMap && !place.rentable;

        /// <summary>
        /// The family homes that have no household written for them get one when a new life begins, so every street is
        /// lived in from day one; then the adults take the jobs of their city.
        /// </summary>
        public void SettleEmptyHomes(long day)
        {
            var taken = OccupiedHomes();
            int living = Living();
            foreach (var place in sim.content.placeList)
            {
                if (!IsFamilyHome(place) || taken.Contains(place.id)) continue;
                if (living >= MaxPopulation - 4) break;
                int before = sim.state.characters.Count;
                MoveIn(place.id, day, true);
                living += sim.state.characters.Count - before;
            }
            StaffTheCity(day);
            sim.state.meta.stats["pop.founders"] = living;
        }

        /// <summary>Somebody arrives with what the post asks for: schooling, the course, the experience and the skill.</summary>
        void Qualify(CharacterState c, ProfessionDef prof)
        {
            if (prof.RequiredLevel > c.education.level) c.education.level = prof.RequiredLevel;
            if (prof.requiredCourse != "" && !c.education.completedCourses.Contains(prof.requiredCourse)) c.education.completedCourses.Add(prof.requiredCourse);
            float months = Math.Max(prof.requiredExperience, prof.levels[0].minExperience) + 6;
            if (!c.experience.TryGetValue(prof.id, out float had) || had < months) c.experience[prof.id] = months;
            float skill = Math.Max(prof.levels[0].minSkill + 8, 25);
            if (!c.skills.TryGetValue(prof.mainSkill, out float has) || has < skill) c.skills[prof.mainSkill] = skill;
        }

        bool CanWork(CharacterState c, long day)
        {
            if (!c.alive || IsPlayer(c) || c.retired) return false;
            int age = c.AgeYears(day);
            return age >= 18 && age < 65;
        }

        /// <summary>The open post of a business that suits this person best: one they already qualify for, or else the first open one.</summary>
        ProfessionDef OpenPost(BusinessState b, PlaceTypeDef type, CharacterState c, out bool qualified)
        {
            qualified = false;
            ProfessionDef first = null;
            foreach (var slot in type.jobs)
            {
                var prof = sim.content.professions[slot.profession];
                if (prof.selfEmployed || sim.business.CountIn(b, prof.id) >= sim.business.Slots(b, slot)) continue;
                if (sim.career.CheckRequirements(c, prof, out _, out bool apprentice) && !apprentice) { qualified = true; return prof; }
                if (first == null && c.AgeYears(sim.Today) >= prof.minAge) first = prof;
            }
            return first;
        }

        /// <summary>
        /// The founding adults take the jobs of their own city: first one person for each place that has nobody (people
        /// who live nearby first), then the rest fill the other posts. About one in twelve stays without a job.
        /// </summary>
        void StaffTheCity(long day)
        {
            var free = new Dictionary<string, List<CharacterState>>();   // city -> adults without a job
            foreach (var c in sim.state.characters)
            {
                if (!CanWork(c, day) || c.job != null) continue;
                string city = CityOf(c.homePlaceId);
                if (city == null) continue;
                if (!free.TryGetValue(city, out var list)) free[city] = list = new List<CharacterState>();
                list.Add(c);
            }
            var open = new Dictionary<string, List<BusinessState>>();
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                string city = CityOf(b.placeId);
                if (type == null || type.jobs.Count == 0 || city == null) continue;
                if (!open.TryGetValue(city, out var list)) open[city] = list = new List<BusinessState>();
                list.Add(b);
            }
            foreach (var kv in open)
            {
                if (!free.TryGetValue(kv.Key, out var people)) continue;
                // 1. Nobody's place stays empty.
                foreach (var b in kv.Value)
                {
                    if (people.Count == 0) break;
                    if (sim.business.Staff(b).Count > 0) continue;
                    Take(b, people, sim.content.places.TryGetValue(b.placeId, out var at) ? at.district : null);
                }
                // 2. The others spread over the posts still open, the emptiest teams first.
                int stayHome = people.Count / 12;
                for (int round = 0; round < 12 && people.Count > stayHome; round++)
                {
                    bool any = false;
                    foreach (var b in kv.Value)
                    {
                        if (people.Count <= stayHome) break;
                        if (sim.business.Staff(b).Count > round || sim.business.Vacancies(b) == 0) continue;
                        if (Take(b, people, sim.content.places.TryGetValue(b.placeId, out var at) ? at.district : null)) any = true;
                    }
                    if (!any && round > 3) break;
                }
            }
        }

        /// <summary>One of <paramref name="people"/> starts at the business: a neighbour who already qualifies if there is one.</summary>
        bool Take(BusinessState b, List<CharacterState> people, string sector)
        {
            var type = sim.content.TypeOf(b.placeId);
            if (type == null) return false;
            int best = -1, bestScore = -1;
            ProfessionDef bestProf = null;
            for (int i = 0; i < people.Count && bestScore < 3; i++)
            {
                var prof = OpenPost(b, type, people[i], out bool qualified);
                if (prof == null) continue;
                bool near = sector != null && sim.content.places.TryGetValue(people[i].homePlaceId ?? "", out var home) && home.district == sector;
                int score = (qualified ? 2 : 0) + (near ? 1 : 0);
                if (score > bestScore) { best = i; bestScore = score; bestProf = prof; }
            }
            if (best < 0) return false;
            var c = people[best];
            people.RemoveAt(best);
            Qualify(c, bestProf);
            sim.career.Hire(c, b, bestProf, 0, false, false);
            return true;
        }

        /// <summary>
        /// Once a week: nobody is left living alone in a family home. A relative from out of town (a grown son or daughter
        /// for the old, a brother or sister for the others) comes to live with whoever stayed by themselves.
        /// </summary>
        void KeepCompany(long day)
        {
            var player = sim.Player;
            int living = Living();
            int count = sim.state.households.Count;
            for (int i = 0; i < count && living < MaxPopulation; i++)
            {
                var h = sim.state.households[i];
                if (h.homePlaceId == null || !sim.content.places.TryGetValue(h.homePlaceId, out var place) || !IsFamilyHome(place)) continue;
                if (player != null && (h.id == player.householdId || h.accountId == player.accountId)) continue;
                CharacterState alone = null;
                int n = 0;
                foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null && m.alive) { n++; alone = m; } }
                if (n != 1) continue;
                // Family who live out of town come first (then anybody from there); a new face only when there is nobody.
                var kin = OutOfTown(1, 3, alone) ?? OutOfTown(1, 3, null);
                if (kin != null)
                {
                    CharacterState someone = null;
                    foreach (var id in kin.memberIds.ToArray())
                    {
                        var m = sim.GetCharacter(id);
                        if (m == null || !m.alive) continue;
                        MoveMember(m, kin, h);
                        if (someone == null || m.AgeYears(day) >= 18) someone = m;
                    }
                    var left = sim.GetAccount(kin.accountId);
                    if (left != null && left.balance > 0) sim.economy.Transfer(kin.accountId, h.accountId, left.balance, "Mudança: contas juntadas");
                    if (someone != null) Notable(someone, "veio morar com " + alone.firstName);
                    continue;
                }
                var rng = sim.Rng;
                int age = alone.AgeYears(day);
                var gender = rng.Chance(0.5f) ? Gender.Female : Gender.Male;
                CharacterState relative;
                if (age >= 45)
                {
                    // A grown son or daughter comes back to look after the parent.
                    relative = NewAdult(h, alone.lastName, gender, Math.Max(19, Math.Min(50, age - rng.Range(22, 39))), day);
                    sim.relationships.Link(alone, relative, RelationKind.Child, alone.gender == Gender.Male ? RelationKind.Father : RelationKind.Mother, 70);
                }
                else
                {
                    // A brother or sister: older when it is a child who was left alone.
                    relative = NewAdult(h, alone.lastName, gender, age < 18 ? rng.Range(21, 31) : Math.Max(19, age + rng.Range(-6, 7)), day);
                    sim.relationships.Link(alone, relative, RelationKind.Sibling, RelationKind.Sibling, 65);
                }
                sim.economy.TransferUpTo(sim.state.economy.worldAccountId, h.accountId, sim.economy.Wage(NewcomerSavings) * 0.5, "Economias trazidas na mudança");
                Notable(relative, "veio morar com " + alone.firstName);
                living++;
            }
        }

        /// <summary>
        /// A household that lives out of town (never the player's) with that many people alive, or null. With
        /// <paramref name="kinOf"/> only one where a relative of that person lives.
        /// </summary>
        HouseholdState OutOfTown(int min, int max, CharacterState kinOf)
        {
            var player = sim.Player;
            foreach (var h in sim.state.households)
            {
                if (h.homePlaceId == null || !sim.content.places.TryGetValue(h.homePlaceId, out var place) || !place.offMap) continue;
                if (player != null && (h.id == player.householdId || h.accountId == player.accountId)) continue;
                int n = 0;
                bool kin = kinOf == null;
                foreach (var id in h.memberIds)
                {
                    var m = sim.GetCharacter(id);
                    if (m == null || !m.alive) continue;
                    if (m == player) { n = 99; break; }
                    n++;
                    if (!kin) { var rel = kinOf.GetRelationship(m.id); kin = rel != null && RelationshipSystem.IsFamily(rel.kind); }
                }
                if (kin && n >= min && n <= max) return h;
            }
            return null;
        }

        /// <summary>
        /// Once a week: a business left with nobody takes somebody on. Someone without a job first (of its city, or who
        /// lives out of town); if all are working, a person from the fullest team in town changes employer; and if there is
        /// nobody to spare, a couple from outside comes for the job. The owner's own places with manual hiring wait.
        /// </summary>
        void KeepStaffed(long day)
        {
            List<CharacterState> idle = null;
            int arrivals = 0;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || type.jobs.Count == 0 || sim.business.Staff(b).Count > 0) continue;
                if (b.manualHiring && sim.business.Managed(b)) continue;
                string city = CityOf(b.placeId);
                if (city == null) continue;
                string sector = sim.content.places.TryGetValue(b.placeId, out var at) ? at.district : null;
                if (idle == null)
                {
                    idle = new List<CharacterState>();
                    foreach (var c in sim.state.characters) if (CanWork(c, day) && c.job == null) idle.Add(c);
                }
                var local = idle.FindAll(c => Reaches(c, city));
                if (local.Count > 0 && Take(b, local, sector))
                {
                    idle.RemoveAll(c => c.job != null);
                    continue;
                }
                // Everybody in town works: the team with the most people who can change gives one up.
                List<CharacterState> movers = null;
                foreach (var other in sim.state.businesses)
                {
                    if (other == b || CityOf(other.placeId) != city || (other.manualHiring && sim.business.Managed(other))) continue;
                    var staff = sim.business.Staff(other);
                    if (staff.Count < 2 || (movers != null && staff.Count <= movers.Count)) continue;
                    var able = staff.FindAll(c => CanWork(c, day) && Reaches(c, city));
                    if (able.Count == staff.Count ? able.Count >= 2 : able.Count >= 1)
                        if (movers == null || able.Count > movers.Count) movers = able;
                }
                if (movers != null && movers.Count > 0 && Take(b, movers, null)) continue;
                // Nobody to spare: a young couple from outside comes for the job (a few per week at most).
                if (arrivals >= 6 || Living() >= MaxPopulation - 2) continue;
                int before = sim.state.characters.Count;
                MoveIn(EmptyHome() ?? ElsewhereHome(), day, false, Stage.Young);
                arrivals++;
                var came = new List<CharacterState>();
                for (int i = before; i < sim.state.characters.Count; i++)
                {
                    var c = sim.state.characters[i];
                    if (CanWork(c, day) && Reaches(c, city)) came.Add(c);
                }
                if (came.Count > 0) Take(b, came, null);
                foreach (var c in came) if (c.job == null) idle.Add(c);
            }
        }

        /// <summary>
        /// Two years after somebody the player never knew has died, only the name, the dates and the family ties are kept:
        /// what they knew, owned and lived through is let go, so a long life does not carry everybody's whole story.
        /// </summary>
        void LetGo(long day)
        {
            var player = sim.Player;
            long before = day - 2 * GameCalendar.DaysPerYear;
            foreach (var c in sim.state.characters)
            {
                if (c.alive || c == player || c.deathDay > before) continue;
                if (player != null && (player.GetRelationship(c.id) != null || c.householdId == player.householdId)) continue;
                c.skills.Clear();
                c.experience.Clear();
                c.items.Clear();
                c.education.exams.Clear();
                c.education.transcript.Clear();
                if (c.history.Count > 3) c.history.RemoveRange(0, c.history.Count - 3);
                c.relationships.RemoveAll(r => !RelationshipSystem.IsFamily(r.kind) && r.kind != RelationKind.Spouse);
                foreach (var r in c.relationships) r.history.Clear();
                var h = sim.HouseholdOf(c);
                if (h != null && !AnyoneAlive(h)) sim.GetAccount(h.accountId)?.statement.Clear();
            }
        }

        /// <summary>Lives in that city, or out of town (from where people commute to either).</summary>
        bool Reaches(CharacterState c, string city)
        {
            string home = CityOf(c.homePlaceId);
            return home == null || home == city;
        }
    }
}
