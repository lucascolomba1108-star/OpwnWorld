using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Society simulation. NPCs are never physically simulated when out of sight: their lives advance once per season
    /// in three monthly life steps (so jobs, promotions, couples, births, retirement and deaths keep their per-YEAR
    /// rates) through data, and their whereabouts at any moment are
    /// derived from a schedule function so the visual layer can show only those who are nearby.
    /// The class is split by concern: this file holds the life events, NpcSchedule the daily plans,
    /// NpcMinds mood/goals/reactions to the player, NpcSocial the ties between NPCs and NpcEconomy their spending.
    /// </summary>
    public partial class NpcSystem
    {
        readonly Simulation sim;
        public NpcSystem(Simulation sim) { this.sim = sim; }

        /// <summary>Ceiling for births and newcomers. The founding population is what the homes hold (about 650 people).</summary>
        public const int MaxPopulation = 1400;

        // ------------------------------------------------------------------ abstract life simulation

        bool IsPlayer(CharacterState c) => c.id == sim.state.playerId;

        /// <summary>Midnight: yesterday's paid outings are charged and pending mood swings take effect.</summary>
        public void DayStart(long day)
        {
            SettleDay(day - 1);
            var chars = sim.state.characters;
            for (int i = 0; i < chars.Count; i++)
            {
                var m = chars[i].mind;
                if (m == null || m.moodPending == 0) continue;
                chars[i].needs.happiness = MathUtil.Clamp100(chars[i].needs.happiness + m.moodPending);
                m.moodPending = 0;
            }
        }

        /// <summary>
        /// Once per season: three monthly steps of life (careers, studies, romance, ageing, mood), then what happens once a
        /// week (illness, household money, newcomers). Money moves once per season; life events keep their yearly odds.
        /// </summary>
        public void SeasonTick(long day)
        {
            SettleDay(day - 1);
            unpaidThisSeason.Clear();
            int first = (GameCalendar.SeasonOf(day) - 1) * GameCalendar.MonthsPerSeason + 1;
            for (int m = 0; m < GameCalendar.MonthsPerSeason; m++) LifeMonth(day, first + m, m == 0);
            Illnesses(day);
            HouseholdTick(day);
            Newcomers(day);
            RefillHomes(day);
            KeepCompany(day);
            KeepStaffed(day);
            LetGo(day);
        }

        /// <summary>Courses whose weekly fee could not be paid this season: they do not progress.</summary>
        readonly HashSet<string> unpaidThisSeason = new HashSet<string>();

        /// <summary>
        /// One month of the neighbours' lives. <paramref name="monthOfYear"/> (1-12) keeps the yearly rhythm of the former
        /// calendar (school months, end of the school year); <paramref name="payDay"/> is the step where course fees are paid.
        /// </summary>
        void LifeMonth(long day, int monthOfYear, bool payDay)
        {
            var chars = sim.state.characters;
            int count = chars.Count;
            var eco = sim.state.economy;
            for (int i = 0; i < count; i++)
            {
                var c = chars[i];
                if (IsPlayer(c) || !c.alive) continue;
                int age = c.AgeYears(day);
                var rng = sim.Rng;
                var mind = EnsureMind(c, day);

                if (age >= 70 && rng.Chance((0.02f + (age - 70) * 0.012f) / 12f)) { Die(c, day); continue; }

                var prof = sim.career.Prof(c);
                if (!c.retired && (c.job == null || prof == null || !prof.selfEmployed))
                {
                    // Whoever planned for it retires as soon as the cushion is there; everyone else drifts out after 65.
                    // Those who live for the career stay a few years longer.
                    bool planned = mind.goal == NpcGoals.Retire && age >= PlannedRetirementAge && HasRetirementCushion(c) && rng.Chance(0.06f);
                    if (planned || (age >= (mind.goal == NpcGoals.Career ? 68 : 65) && rng.Chance(0.07f)))
                    {
                        sim.career.Retire(c);
                        Notable(c, "se aposentou");
                        if (mind.goal == NpcGoals.Retire) Achieve(c, mind, age, day);
                        else ChooseGoal(c, mind, age, day);
                        continue;
                    }
                }

                GrowUp(c, age, monthOfYear);
                Study(c, mind, age, day, payDay);
                PursueGoal(c, mind, age, day);

                if (age >= 18 && age < 65 && c.job == null && !c.retired)
                {
                    float chance = (1f - eco.unemployment * 3f) * 0.16f * (0.5f + c.personality.diligence) * (mind.goal == NpcGoals.Job ? 1.6f : 1f);
                    if (rng.Chance(chance) && SeekJob(c, 0)) mind.moodPending += 10;
                }
                else if (c.job != null && prof != null && !prof.selfEmployed)
                {
                    float layoff = 0.003f + (eco.phase == 2 ? eco.unemployment * 0.03f : 0f);
                    if (rng.Chance(layoff))
                    {
                        sim.career.Fire(c, "");
                        Notable(c, "perdeu o emprego");
                        mind.moodPending -= 12;
                    }
                    else if (mind.goal == NpcGoals.Career) PushCareer(c, mind, prof, age, day);
                }

                if (age >= 18 && age <= 45) Romance(c, mind, age, day);
                Wellbeing(c, mind, age, day);
            }
            SocialTick(day);
        }

        /// <summary>Savings a newcomer household brings from outside (at wage index 1; a stock sized for the short year).</summary>
        const float NewcomerSavings = 250;

        /// <summary>Earliest age at which a neighbour who planned for it (goal + savings) stops working.</summary>
        const int PlannedRetirementAge = 63;

        /// <summary>School years and play build a child up towards an adult's baseline; school ends at 18.</summary>
        void GrowUp(CharacterState c, int age, int monthOfYear)
        {
            if (age >= 6 && age < 18)
            {
                float effort = 0.5f + c.personality.diligence;
                // Nine months of lessons per year (the former school calendar), so a child grows at the same pace per year.
                if (monthOfYear >= 2 && monthOfYear <= 11 && monthOfYear != 7)
                {
                    c.attr.Add("intelligence", 0.3f * effort);
                    c.attr.Add("discipline", 0.22f * effort);
                    c.attr.Add("communication", 0.2f);
                }
                c.attr.Add("charisma", 0.1f + 0.2f * c.personality.extroversion);
                c.attr.Add("fitness", 0.2f);
                c.attr.Add("creativity", 0.15f);
                c.attr.Add("reputation", 0.12f);
            }
            if (age == 18 && c.education.level < EducationLevel.Medio && monthOfYear == 12)
                c.education.level = c.personality.diligence > 0.3f ? EducationLevel.Medio : EducationLevel.Fundamental;
        }

        public int LivingCount()
        {
            int n = 0;
            foreach (var c in sim.state.characters) if (c.alive) n++;
            return n;
        }

        /// <summary>Size of the founding population: what the neighbourhood tends back to over the decades.</summary>
        int PopulationTarget
        {
            get
            {
                int founders = (int)sim.state.meta.Stat("pop.founders");
                if (founders > 0) return founders;
                int target = 0;
                foreach (var hd in sim.content.population.households) target += hd.members.Count;
                return target;
            }
        }

        bool AnyoneAlive(HouseholdState h)
        {
            foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null && m.alive) return true; }
            return false;
        }

        /// <summary>A house of the neighbourhood where nobody lives any more (never the player's home), or null.</summary>
        string EmptyHome()
        {
            string playerHome = sim.housing.PlayerHome;
            var taken = OccupiedHomes();
            foreach (var place in sim.content.placeList)
                if (IsFamilyHome(place) && place.id != playerHome && !taken.Contains(place.id)) return place.id;
            return null;
        }

        /// <summary>Where people live when they are not in the neighbourhood: the off-map residential district.</summary>
        string ElsewhereHome() => First(Places.offMap, "residential") ?? "offmap_residencial";

        /// <summary>
        /// Keeps the city alive over the decades: twice a year (Primavera and Outono), when deaths have shrunk the population, a new household
        /// moves in (into an emptied house of the neighbourhood when there is one). Their savings come from the outside
        /// economy account, so money stays a closed loop.
        /// </summary>
        void Newcomers(long day)
        {
            int season = GameCalendar.SeasonOf(day);
            if (season != 1 && season != 3) return;
            int target = PopulationTarget;
            int living = 0, workers = 0;
            foreach (var c in sim.state.characters)
            {
                if (!c.alive) continue;
                living++;
                int a = c.AgeYears(day);
                if (a >= 18 && a < 65) workers++;
            }
            // Half the town, at least, is of working age: that is what keeps the shops open.
            int missing = Math.Max(target - living, (target / 2 - workers) * 2);
            if (living >= MaxPopulation || missing <= 0) return;
            int households = Math.Max(1, Math.Min(6, missing / 6));
            for (int i = 0; i < households && living < MaxPopulation - 4; i++)
            {
                int before = sim.state.characters.Count;
                MoveIn(EmptyHome() ?? ElsewhereHome(), day, false);
                living += sim.state.characters.Count - before;
            }
        }

        long censusDay = -1;
        int censusLiving, censusChildren;

        /// <summary>Head count of the day (everybody alive, and the under-18s), taken once and reused.</summary>
        void Census(long day)
        {
            if (censusDay == day) return;
            censusDay = day;
            censusLiving = censusChildren = 0;
            foreach (var c in sim.state.characters)
            {
                if (!c.alive) continue;
                censusLiving++;
                if (c.AgeYears(day) < 18) censusChildren++;
            }
        }

        /// <summary>Every week: the family homes where nobody lives any more get new people (a few at a time).</summary>
        void RefillHomes(long day)
        {
            int living = Living();
            string playerHome = sim.housing.PlayerHome;
            var taken = OccupiedHomes();
            int moved = 0;
            foreach (var place in sim.content.placeList)
            {
                if (moved >= 4 || living >= MaxPopulation - 4) break;
                if (!IsFamilyHome(place) || place.id == playerHome || taken.Contains(place.id)) continue;
                // People who already live out of town come first; only when there are none does somebody new arrive.
                var waiting = OutOfTown(2, 6, null);
                if (waiting != null)
                {
                    MoveHousehold(waiting, place);
                    sim.Log(LogKind.Life, "Gente nova no bairro: a " + waiting.name + " se mudou para a casa que estava vazia.", true);
                }
                else
                {
                    int before = sim.state.characters.Count;
                    MoveIn(place.id, day, false);
                    living += sim.state.characters.Count - before;
                }
                moved++;
            }
        }

        int Living()
        {
            int n = 0;
            foreach (var c in sim.state.characters) if (c.alive) n++;
            return n;
        }

        /// <summary>The moments of life a household can be in when it arrives.</summary>
        enum Stage { Young, Family, Mature, Retired, OneParent }

        /// <summary>
        /// Founders are a whole town (young couples, families, people near retirement, pensioners), so it does not grow
        /// old all at once; whoever arrives later comes to work.
        /// </summary>
        Stage PickStage(bool founding)
        {
            float r = sim.Rng.Value();
            if (!founding) return r < 0.5f ? Stage.Young : (r < 0.88f ? Stage.Family : Stage.OneParent);
            return r < 0.22f ? Stage.Young : (r < 0.52f ? Stage.Family : (r < 0.72f ? Stage.Mature : (r < 0.9f ? Stage.Retired : Stage.OneParent)));
        }

        /// <summary>A new household moves into a home. Their savings come from the outside economy account.</summary>
        void MoveIn(string home, long day, bool founding) => MoveIn(home, day, founding, PickStage(founding));

        void MoveIn(string home, long day, bool founding, Stage stage)
        {
            var rng = sim.Rng;
            var pop = sim.content.population;
            if (!sim.content.places.TryGetValue(home, out var place)) return;
            string last = rng.Pick(pop.lastNames);
            var hh = new HouseholdState { id = sim.NewId("hh"), name = "Família " + last, homePlaceId = home, rent = place.rent, foodStock = 40 };
            hh.accountId = sim.economy.CreateAccount("household", hh.id, hh.name, 0).id;
            sim.Register(hh);
            sim.economy.TransferUpTo(sim.state.economy.worldAccountId, hh.accountId, sim.economy.Wage(NewcomerSavings), "Economias trazidas na mudança");

            // Nobody moves in alone: a couple, with or without children, or one parent with a child.
            int adults = stage == Stage.OneParent ? 1 : 2;
            int minAge, maxAge, children;
            switch (stage)
            {
                case Stage.Young: minAge = 20; maxAge = 34; children = rng.Chance(0.25f) ? 1 : 0; break;
                case Stage.Family: minAge = 30; maxAge = 49; children = rng.Chance(0.6f) ? 1 : 2; break;
                case Stage.Mature: minAge = 50; maxAge = 64; children = rng.Chance(0.2f) ? 1 : 0; break;
                case Stage.Retired: minAge = 65; maxAge = 78; children = 0; break;
                default: minAge = 24; maxAge = 49; children = rng.Chance(0.7f) ? 1 : 2; break;
            }
            int youngest = 99;
            CharacterState first = null, second = null;
            for (int i = 0; i < adults; i++)
            {
                var gender = first == null ? (rng.Chance(0.5f) ? Gender.Female : Gender.Male) : (first.gender == Gender.Female ? Gender.Male : Gender.Female);
                int age = first == null ? rng.Range(minAge, maxAge + 1)
                    : Math.Max(minAge, Math.Min(maxAge, first.AgeYears(day) + rng.Range(-4, 5)));
                youngest = Math.Min(youngest, age);
                var c = NewAdult(hh, last, gender, age, day);
                if (first == null) first = c;
                else
                {
                    second = c;
                    sim.relationships.Link(first, c, RelationKind.Spouse, RelationKind.Spouse, 75);
                    first.partnerId = c.id; c.partnerId = first.id;
                    first.partnerSince = c.partnerSince = day - 2 * GameCalendar.DaysPerYear;
                }
            }
            for (int k = 0; k < children; k++)
            {
                var mother = first.gender == Gender.Female ? first : second;
                var father = first.gender == Gender.Male ? first : second;
                // A child was born when the younger parent was at least 19, and still lives at home (under 18).
                int oldest = Math.Min(17, youngest - 19);
                int newest = Math.Max(1, Math.Min(oldest, youngest - 44));
                CreateChild(mother, father, hh, day, oldest <= newest ? Math.Max(1, oldest) : rng.Range(newest, oldest + 1));
            }
            if (!place.offMap && !founding)
                sim.Log(LogKind.Life, "Gente nova no bairro: " + (adults == 2 ? "a " + hh.name + " se mudou" : first.firstName + " " + last + " se mudou") + " para a casa que estava vazia.", true);
        }

        /// <summary>A grown-up who arrives from outside and joins a household: schooling done, pension if already past 65.</summary>
        CharacterState NewAdult(HouseholdState hh, string last, Gender gender, int age, long day)
        {
            var rng = sim.Rng;
            var pop = sim.content.population;
            var c = new CharacterState
            {
                id = sim.NewId("npc"), gender = gender,
                firstName = rng.Pick(gender == Gender.Female ? pop.femaleNames : pop.maleNames), lastName = last,
                birthDay = day - (long)age * GameCalendar.DaysPerYear - rng.Range(0, GameCalendar.DaysPerYear),
                householdId = hh.id, homePlaceId = hh.homePlaceId, accountId = hh.accountId
            };
            c.personality.extroversion = rng.Range(0.2f, 0.9f);
            c.personality.kindness = rng.Range(0.3f, 0.95f);
            c.personality.ambition = rng.Range(0.2f, 0.9f);
            c.personality.diligence = rng.Range(0.3f, 0.9f);
            foreach (var k in Attributes.Keys) c.attr.Set(k, (k == "reputation" ? 35 : 46) + rng.Noise(8));
            c.education.level = EducationLevel.Medio;
            if (rng.Chance(0.2f)) { c.education.level = EducationLevel.Superior; GrantCourse(c, "superior"); }
            else if (rng.Chance(0.4f)) GrantCourse(c, "curso");
            if (age >= 65) c.retired = true;
            WorldGenerator.SeedAppearance(c, age);
            sim.Register(c);
            hh.memberIds.Add(c.id);
            return c;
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

        /// <summary>
        /// Qualified people look for the best-paid opening first. With <paramref name="minSalary"/> (entry salary at
        /// wage index 1) only a better-paid opening than that is taken: that is how employed NPCs change jobs.
        /// </summary>
        bool SeekJob(CharacterState c, float minSalary)
        {
            BusinessState bestBiz = null; ProfessionDef bestProf = null;
            float bestPay = 0;
            // What the current employer really pays counts: an owner who pays above the market keeps the team.
            var current = c.job != null ? sim.GetBusiness(c.job.businessId) : null;
            if (current != null) minSalary *= current.wageFactor;
            string homeCity = CityOf(c.homePlaceId);
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || (b.manualHiring && sim.business.Managed(b))) continue;   // the owner picks who works there
                string city = CityOf(b.placeId);
                if (homeCity != null && city != null && city != homeCity) continue;          // nobody commutes to another city every day
                foreach (var slot in type.jobs)
                {
                    var prof = sim.content.professions[slot.profession];
                    if (prof.selfEmployed) continue;
                    // The pay is the cheap question, so it is asked first: most posts are ruled out before anybody
                    // checks diplomas or counts the team.
                    float pay = prof.levels[0].salary * b.wageFactor;
                    if (pay <= minSalary || (bestProf != null && pay <= bestPay)) continue;
                    if (!sim.career.CheckRequirements(c, prof, out _, out bool apprentice) || apprentice) continue;
                    int filled = 0;
                    foreach (var id in b.employeeIds) { var e = sim.GetCharacter(id); if (e?.job != null && e.job.professionId == prof.id) filled++; }
                    if (filled >= sim.business.Slots(b, slot)) continue;
                    bestBiz = b; bestProf = prof; bestPay = pay;
                }
            }
            if (bestProf == null) return false;
            bool switching = c.job != null;
            sim.career.Hire(c, bestBiz, bestProf, 0, false, false);
            Notable(c, (switching ? "trocou de emprego: agora é " : "conseguiu emprego como ") + bestProf.levels[0].title + " em " + bestBiz.name);
            return true;
        }

        /// <summary>0 single, 1 dating, 2 married, 3+ married with children.</summary>
        int FamilyStage(CharacterState c)
        {
            if (c.partnerId == "") return 0;
            var rel = c.GetRelationship(c.partnerId);
            if (rel == null || rel.kind != RelationKind.Spouse) return 1;
            int kids = 0;
            foreach (var r in c.relationships) if (r.kind == RelationKind.Child) kids++;
            return 2 + kids;
        }

        int LivingMembers(HouseholdState h)
        {
            int n = 0;
            foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null && m.alive) n++; }
            return n;
        }

        void Romance(CharacterState c, NpcMind mind, int age, long day)
        {
            var rng = sim.Rng;
            bool wantsFamily = mind.goal == NpcGoals.Family;
            if (c.partnerId == "")
            {
                if (!rng.Chance(wantsFamily ? 0.06f : 0.02f)) return;
                // People fall for someone they already get along with more often than for a stranger.
                CharacterState pick = null;
                float best = -1;
                foreach (var o in sim.state.characters)
                {
                    if (o == c || IsPlayer(o) || !o.alive || o.partnerId != "" || o.householdId == c.householdId) continue;
                    int oa = o.AgeYears(day);
                    if (oa < 18 || Math.Abs(oa - age) > 8) continue;
                    var tie = c.GetRelationship(o.id);
                    if (tie != null && (RelationshipSystem.IsFamily(tie.kind) || tie.kind == RelationKind.Rival)) continue;
                    float score = (tie != null ? tie.affinity : 25f) + rng.Value() * 30f;
                    if (score > best) { best = score; pick = o; }
                }
                if (pick == null) return;
                c.partnerId = pick.id; pick.partnerId = c.id; c.partnerSince = pick.partnerSince = day;
                sim.relationships.Link(c, pick, RelationKind.Partner, RelationKind.Partner, 70);
                Notable(c, "começou a namorar " + pick.firstName);
                mind.moodPending += 8;
                EnsureMind(pick, day).moodPending += 8;
                return;
            }
            if (c.partnerId == sim.Player.id) return;
            var partner = sim.GetCharacter(c.partnerId);
            if (partner == null || !partner.alive) { c.partnerId = ""; return; }
            var rel = c.GetRelationship(partner.id);
            if (rel == null) return;
            if (partner.mind != null && partner.mind.goal == NpcGoals.Family) wantsFamily = true;
            if (rel.kind == RelationKind.Partner && day - c.partnerSince > GameCalendar.DaysPerYear && rng.Chance(wantsFamily ? 0.08f : 0.04f))
            {
                sim.relationships.Link(c, partner, RelationKind.Spouse, RelationKind.Spouse, 80);
                Notable(c, "se casou com " + partner.firstName);
                mind.moodPending += 10;
                EnsureMind(partner, day).moodPending += 10;
                MoveInTogether(c, partner, day);
            }
            else if (rel.kind == RelationKind.Spouse && c.gender == Gender.Female && age <= 40)
            {
                // Fewer babies when the neighbourhood is already full, more when it has been emptying.
                Census(day);
                // Babies keep the town young: about one resident in five is a child. Fewer are born when the streets
                // are full of children or the town has outgrown its homes, more when it has been ageing.
                int target = PopulationTarget;
                float wanted = target * 0.22f;
                float room = MathUtil.Clamp((wanted + 4 - censusChildren) / Math.Max(4f, wanted * 0.25f), 0.1f, 1f);
                if (censusLiving > target * 1.2f) room = 0.1f;
                if (censusLiving >= MaxPopulation || !rng.Chance((wantsFamily ? 0.016f : 0.006f) * room)) return;
                var h = sim.HouseholdOf(c);
                if (h != null && LivingMembers(h) < 5) { Birth(c, partner, h, day); censusLiving++; censusChildren++; }
            }
        }

        void Birth(CharacterState mother, CharacterState father, HouseholdState h, long day)
        {
            var baby = CreateChild(mother, father, h, day, 0);
            Notable(mother, "teve um bebê: " + baby.firstName);
            EnsureMind(mother, day).moodPending += 12;
            EnsureMind(father, day).moodPending += 12;
        }

        /// <summary>
        /// A new child of the given age joins a household, linked to its parents (either may be null: a single
        /// parent, or an adoption). Used for births in the neighbourhood and for the player's own family.
        /// </summary>
        public CharacterState CreateChild(CharacterState mother, CharacterState father, HouseholdState h, long day, int age)
        {
            var pop = sim.content.population;
            var gender = sim.Rng.Chance(0.5f) ? Gender.Female : Gender.Male;
            var parent = mother ?? father;
            var baby = new CharacterState
            {
                id = sim.NewId("npc"), gender = gender,
                firstName = sim.Rng.Pick(gender == Gender.Female ? pop.femaleNames : pop.maleNames),
                lastName = parent != null ? parent.lastName : sim.Rng.Pick(pop.lastNames),
                birthDay = day - (long)age * GameCalendar.DaysPerYear, householdId = h.id, homePlaceId = h.homePlaceId, accountId = h.accountId
            };
            baby.personality.extroversion = sim.Rng.Range(0.2f, 0.9f);
            baby.personality.kindness = sim.Rng.Range(0.3f, 0.95f);
            baby.personality.ambition = sim.Rng.Range(0.2f, 0.9f);
            baby.personality.diligence = sim.Rng.Range(0.3f, 0.9f);
            WorldGenerator.SeedAppearance(baby, age);
            sim.Register(baby);
            h.memberIds.Add(baby.id);
            if (mother != null) sim.relationships.Link(mother, baby, RelationKind.Child, RelationKind.Mother, 75);
            if (father != null && father != mother) sim.relationships.Link(father, baby, RelationKind.Child, mother == null || father.gender == Gender.Male ? RelationKind.Father : RelationKind.Mother, 75);
            EnsureMind(baby, day);
            return baby;
        }

        /// <summary>Where someone who leaves the player's home goes to live: an emptied house of the neighbourhood, or out of it.</summary>
        public string HomeElsewhere() => EmptyHome() ?? ElsewhereHome();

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
            Grieve(c, day);
            // Savings are part of the estate too.
            if (h != null && h.accountId != sim.Player.accountId && !AnyoneAlive(h)) ReleaseSavings(sim.GetAccount(h.accountId), 1f);
            var p = sim.Player;
            var rel = p.GetRelationship(c.id);
            if (rel != null && (RelationshipSystem.IsFamily(rel.kind) || rel.affinity > 60))
            {
                p.needs.Add("happiness", -25);
                p.needs.Add("stress", 20);
            }
            if (h == null) return;
            // Nobody left in a household that is not the player's: what remains goes to the public treasury.
            if (h.accountId != p.accountId && !AnyoneAlive(h))
            {
                // ...unless the player is family (e.g. moved out before the parents died): then the player inherits.
                var estate = sim.GetAccount(h.accountId);
                double left = estate != null ? estate.balance : 0;
                bool family = rel != null && RelationshipSystem.IsFamily(rel.kind);
                if (left > 0 && sim.economy.Transfer(h.accountId, family ? p.accountId : sim.state.economy.treasuryAccountId, left, family ? "Herança" : "Herança vacante") && family)
                    sim.Log(LogKind.Life, "Você herdou " + GameCalendar.Money(left) + " de " + c.firstName + ".", true);
                return;
            }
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
