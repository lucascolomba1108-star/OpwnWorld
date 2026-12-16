using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The profession catalogue as data: every entry must be coherent, placed somewhere in the city and reachable by a
    /// player who studies for it. Also covers the generic career mechanics: branches, lateral moves and shift variants.
    /// </summary>
    public class ProfessionCatalogTests
    {
        // ------------------------------------------------------------------ helpers

        static string adultSnapshot;

        /// <summary>
        /// A fresh copy of the same young adult for every case: school finished, no job, no work history, and the
        /// attributes of a dedicated student (so interviews measure the requirements of the profession, not the luck of
        /// one childhood).
        /// </summary>
        static Simulation Adult()
        {
            if (adultSnapshot == null)
            {
                var sim = TestSupport.NewGame(11);
                TestSupport.LiveUntilAge(sim, 18);
                int guard = 0;
                while (sim.Player.education.InBasicSchool && guard++ < 16) TestSupport.LiveDays(sim, 84);
                Assert.IsFalse(sim.state.meta.gameOver, "the player reaches adulthood");
                var p = sim.Player;
                foreach (var key in Attributes.Keys)
                    if (p.attr.Get(key) < 70) p.attr.Add(key, 70 - p.attr.Get(key));
                if (p.education.level < EducationLevel.Medio) Study(sim, CourseGranting(sim, EducationLevel.Medio));
                if (p.job != null) sim.career.Quit(p);
                p.experience.Clear();   // whatever teenage job the seed brought does not count in these cases
                adultSnapshot = SaveSerializer.ToJson(sim);
            }
            return Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(adultSnapshot));
        }

        static void TopUp(Simulation sim, double atLeast)
        {
            if (sim.PlayerMoney < atLeast)
                sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, Math.Round(atLeast - sim.PlayerMoney), "Teste");
        }

        static bool Employable(ProfessionDef prof) => !prof.selfEmployed || CareerSystem.IsFreelance(prof);

        static BusinessState BusinessFor(Simulation sim, ProfessionDef prof)
        {
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null) continue;
                foreach (var slot in type.jobs) if (slot.profession == prof.id && slot.slots > 0) return b;
            }
            return null;
        }

        static void HireDirectly(Simulation sim, string professionId, int level = 0, string shift = "")
        {
            var prof = sim.content.professions[professionId];
            var biz = CareerSystem.IsFreelance(prof) ? null : BusinessFor(sim, prof);
            if (!CareerSystem.IsFreelance(prof)) Assert.IsNotNull(biz, "an employer for " + professionId);
            sim.career.Hire(sim.Player, biz, prof, level, false, false, shift);
        }

        /// <summary>The shortest course that grants a schooling level and that the player may take now.</summary>
        static CourseDef CourseGranting(Simulation sim, EducationLevel level)
        {
            CourseDef best = null;
            foreach (var c in sim.content.courseList)
            {
                if (c.grants == "" || (EducationLevel)Enum.Parse(typeof(EducationLevel), c.grants, true) < level) continue;
                if (c.RequiredLevel >= level) continue;
                if (best == null || c.months < best.months) best = c;
            }
            Assert.IsNotNull(best, "a course granting " + level);
            return best;
        }

        /// <summary>Enrolls (paying) and attends the classes through the routine until the diploma.</summary>
        static void Study(Simulation sim, CourseDef course)
        {
            var p = sim.Player;
            if (p.education.completedCourses.Contains(course.id)) return;
            if (p.education.level < course.RequiredLevel) Study(sim, CourseGranting(sim, course.RequiredLevel));
            if (sim.PlayerAge < course.minAge) TestSupport.LiveUntilAge(sim, course.minAge);
            TopUp(sim, sim.economy.Price(course.tuition) * 4 + sim.economy.Price(3000));
            var r = sim.education.EnrollPrivate(course);
            Assert.IsTrue(r.success, "enrolls in " + course.id + ": " + r.message);
            int guard = course.months * 2 + 12;
            while (!p.education.completedCourses.Contains(course.id) && guard-- > 0)
            {
                Assert.AreEqual(course.id, p.education.courseId, "still enrolled in " + course.id);
                TopUp(sim, sim.economy.Price(course.tuition) * 4 + sim.economy.Price(3000));
                TestSupport.LiveDays(sim, 28);
                Assert.IsFalse(sim.state.meta.gameOver, "alive while studying " + course.id);
            }
            Assert.IsTrue(p.education.completedCourses.Contains(course.id), "finishes " + course.id);
        }

        /// <summary>Everything the profession asks for, obtained the way a player would: age, schooling, course, experience.</summary>
        static void Qualify(Simulation sim, ProfessionDef prof)
        {
            var p = sim.Player;
            if (prof.requiredCourse != "") Study(sim, sim.content.courses[prof.requiredCourse]);
            if (p.education.level < prof.RequiredLevel) Study(sim, CourseGranting(sim, prof.RequiredLevel));
            if (prof.requiredExperience > 0 && sim.career.EffectiveExperience(p, prof) < prof.requiredExperience)
            {
                // Experience in the field comes from the closest related profession.
                ProfessionDef step = null; float share = 0;
                foreach (var kv in prof.related)
                    if (kv.Value > share && Employable(sim.content.professions[kv.Key])) { share = kv.Value; step = sim.content.professions[kv.Key]; }
                Assert.IsNotNull(step, prof.id + " asks for experience, so it needs a related profession");
                int guard = (int)(prof.requiredExperience / share * 2) + 36;
                while (sim.career.EffectiveExperience(p, prof) < prof.requiredExperience && guard-- > 0)
                {
                    if (p.job == null || p.job.professionId != step.id) Assert.IsTrue(Reach(sim, step), "gets hired as " + step.id + " on the way to " + prof.id);
                    TestSupport.LiveDays(sim, 28);
                }
            }
            if (sim.PlayerAge < prof.minAge) TestSupport.LiveUntilAge(sim, prof.minAge);
        }

        /// <summary>Qualifies and applies (again next month after a lost interview or when no seat is open).</summary>
        static bool Reach(Simulation sim, ProfessionDef prof)
        {
            var p = sim.Player;
            Qualify(sim, prof);
            Assert.IsTrue(sim.career.CheckRequirements(p, prof, out string reason, out _), prof.id + " requirements after studying: " + reason);
            MoveToTheWork(sim, prof);
            for (int attempt = 0; attempt < 30; attempt++)
            {
                foreach (var o in sim.career.GetOpenings(p))
                {
                    if (o.professionId != prof.id || !o.eligible || o.shiftId != "") continue;
                    sim.career.Apply(o);
                    TestSupport.ResolvePending(sim);
                    break;
                }
                if (p.job != null && p.job.professionId == prof.id) return true;
                TestSupport.LiveDays(sim, 28);
                if (sim.state.meta.gameOver) return false;
            }
            return false;
        }

        /// <summary>
        /// A trade found only in another town (farm work in the country): the player rents a home there first, since a
        /// job is held in the town one lives in.
        /// </summary>
        static void MoveToTheWork(Simulation sim, ProfessionDef prof)
        {
            if (prof.selfEmployed || prof.employerType == "") return;
            string home = sim.world.DistrictOf(sim.housing.PlayerHome), town = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || !type.jobs.Exists(j => j.profession == prof.id)) continue;
                string d = sim.world.DistrictOf(b.placeId);
                if (d == home) return;
                town = town ?? d;
            }
            if (town == null) return;
            // Money for the move comes from the outside economy account, so totals stay comparable.
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            world.balance += 20000;
            Assert.IsTrue(sim.economy.Transfer(world.id, sim.Player.accountId, 20000, "Teste"));
            foreach (var place in sim.housing.Rentables())
            {
                if (sim.world.DistrictOf(place.id) != town || !sim.housing.CanRent(place, out _)) continue;
                Assert.IsTrue(sim.housing.Rent(place).success, prof.id + ": renting a home in " + town);
                sim.travel.Relocate(place.id);
                return;
            }
            Assert.Fail(prof.id + ": no home to rent in " + town);
        }

        static bool Obtainable(ContentDatabase content, EducationLevel level, int depth = 0)
        {
            if (level <= EducationLevel.Medio) return true;   // regular school (or the adult catch-up courses)
            if (depth > 4) return false;
            foreach (var c in content.courseList)
                if (c.grants != "" && (EducationLevel)Enum.Parse(typeof(EducationLevel), c.grants, true) >= level
                    && c.RequiredLevel < level && Obtainable(content, c.RequiredLevel, depth + 1)) return true;
            return false;
        }

        static long NextDay(Simulation sim, Func<long, bool> match)
        {
            long day = sim.Today + 1;
            while (!match(day)) day++;
            return day;
        }

        // ------------------------------------------------------------------ catalogue

        [Test]
        public void CatalogCoversTheWholeSocialLadder()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.professionList.Count, 40, "at least 40 professions");
            var perArea = new Dictionary<string, int>();
            foreach (var prof in content.professionList)
                perArea[prof.area] = (perArea.TryGetValue(prof.area, out int n) ? n : 0) + 1;
            Assert.GreaterOrEqual(content.areaList.Count, 10, "professional families");
            foreach (var area in content.areaList)
            {
                Assert.IsTrue(perArea.ContainsKey(area), "area without professions: " + area);
                Assert.AreNotEqual("Outras áreas", content.AreaName(area));
            }
            int noSchooling = 0, graduates = 0, freelance = 0;
            foreach (var prof in content.professionList)
            {
                if (prof.RequiredLevel <= EducationLevel.Fundamental && prof.requiredCourse == "") noSchooling++;
                if (prof.RequiredLevel == EducationLevel.Superior) graduates++;
                if (CareerSystem.IsFreelance(prof)) freelance++;
            }
            Assert.GreaterOrEqual(noSchooling, 8, "jobs for people with little schooling");
            Assert.GreaterOrEqual(graduates, 8, "careers for graduates");
            Assert.GreaterOrEqual(freelance, 3, "informal and self-employed work");
        }

        [Test]
        public void EveryProfessionIsValid()
        {
            var sim = TestSupport.NewGame(3);
            var content = sim.content;
            var career = sim.career;
            float pension = content.economy.pension;
            var problems = new List<string>();
            foreach (var prof in content.professionList)
            {
                void Check(bool ok, string what) { if (!ok) problems.Add(prof.id + ": " + what); }

                Check(!string.IsNullOrEmpty(prof.name), "name");
                Check(content.areaNames.ContainsKey(prof.area), "unknown area '" + prof.area + "'");
                Check(content.skillNames.ContainsKey(prof.mainSkill), "unknown skill '" + prof.mainSkill + "'");
                Check(prof.weights.Count > 0, "attribute weights");
                foreach (var w in prof.weights.Keys) Check(Array.IndexOf(Attributes.Keys, w) >= 0, "unknown attribute '" + w + "'");

                // The skill can be trained outside the job: by a course or by an activity.
                bool trainable = false;
                foreach (var c in content.courseList) if (c.skill == prof.mainSkill) trainable = true;
                foreach (var a in content.activityList) if (a.gains.ContainsKey(prof.mainSkill)) trainable = true;
                Check(trainable, "no course or activity trains '" + prof.mainSkill + "'");

                // Ladder: three to five steps on the main track, every step reachable, pay and demands growing along it.
                int main = 0;
                foreach (var l in prof.levels) { if (l.track == "") main++; Check(!string.IsNullOrEmpty(l.title), "level without a title"); }
                Check(main >= 3 && main <= 5, "main ladder has " + main + " levels");
                // (Influencers and owners reuse the ladder for follower counts and company value: only its order is checked.)
                bool paid = prof.incomeModel == "" || prof.incomeModel == "clients";
                Check(prof.levels.Count > 0 && prof.levels[0].track == "", "entry level on the main ladder");
                if (paid) Check(prof.levels[0].minExperience == 0 && prof.levels[0].minSkill == 0, "open entry level");
                var reached = new HashSet<int> { 0 };
                var queue = new Queue<int>(); queue.Enqueue(0);
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    foreach (int n in career.NextLevels(prof, i))
                    {
                        var a = prof.levels[i]; var b = prof.levels[n];
                        Check(paid ? b.salary > a.salary : b.salary >= a.salary, "salary does not rise from '" + a.title + "' to '" + b.title + "'");
                        Check(paid ? b.minExperience > a.minExperience : b.minExperience >= a.minExperience, "experience does not rise to '" + b.title + "'");
                        Check(b.minSkill >= a.minSkill, "skill demand drops at '" + b.title + "'");
                        if (reached.Add(n)) queue.Enqueue(n);
                    }
                }
                Check(reached.Count == prof.levels.Count, "levels that no promotion leads to");
                if (paid)
                {
                    // An employer pays at least the minimum income; informal work on one's own may start below it.
                    Check(prof.levels[0].salary >= (prof.selfEmployed ? pension * 0.7f : pension), "entry salary below the minimum income");
                    foreach (var l in prof.levels) Check(l.salary <= 45000, "salary out of scale: " + l.title);
                }

                // Requirements exist and can be obtained.
                var courses = new List<string>(prof.altCourses);
                if (prof.requiredCourse != "") courses.Add(prof.requiredCourse);
                foreach (var id in courses)
                {
                    if (!content.courses.TryGetValue(id, out var course)) { Check(false, "unknown course '" + id + "'"); continue; }
                    Check(Obtainable(content, course.RequiredLevel), "course '" + id + "' asks for schooling nobody can get");
                    Check(course.minAge <= Math.Max(18, prof.minAge), "course '" + id + "' starts later than the profession");
                    Check(course.months > 0 && course.months <= 72, "course '" + id + "' length");
                }
                Check(Obtainable(content, prof.RequiredLevel), "schooling nobody can get");
                Check(prof.minAge >= 13 && prof.minAge <= 30, "minimum age " + prof.minAge);
                foreach (var kv in prof.related)
                {
                    Check(content.professions.ContainsKey(kv.Key) && kv.Key != prof.id, "related profession '" + kv.Key + "'");
                    Check(kv.Value > 0 && kv.Value <= 1, "share of related experience");
                }
                if (prof.requiredExperience > 0) Check(prof.related.Count > 0, "asks for experience but has no related profession to get it from");

                // Hours.
                Check(prof.workStart >= 6 && prof.workEnd <= 24 && prof.workEnd - prof.workStart >= 4, "working hours");
                var shiftIds = new HashSet<string>();
                foreach (var s in prof.shifts)
                {
                    Check(s.id != "" && shiftIds.Add(s.id), "shift id");
                    Check(!string.IsNullOrEmpty(s.name), "shift name");
                    Check(s.start >= 6 && s.end <= 24 && s.end - s.start >= 2, "shift hours of '" + s.id + "'");
                    Check(s.pay > 0 && s.pay <= 1.5f, "shift pay of '" + s.id + "'");
                    foreach (int d in s.days) Check(d >= 0 && d <= 6, "shift weekday");
                }

                // A place to work: a seat in some establishment of the city, or self-employment with an income model.
                if (prof.selfEmployed) Check(prof.incomeModel == "clients" || prof.incomeModel == "followers" || prof.incomeModel == "owner", "self-employed without an income model");
                else Check(BusinessFor(sim, prof) != null, "no establishment offers this job");
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void NewSkillsAndCoursesAreNamedAndUsed()
        {
            var content = TestSupport.Content();
            foreach (var kv in content.skillNames) Assert.IsFalse(string.IsNullOrEmpty(kv.Value), "skill name: " + kv.Key);
            foreach (var c in content.courseList)
                if (c.skill != "") Assert.IsTrue(content.skillNames.ContainsKey(c.skill), "course " + c.id + " trains an unknown skill");
            // Every skill demanded by a profession shows up in the character sheet with a pt-BR name.
            foreach (var prof in content.professionList) Assert.AreNotEqual(prof.mainSkill, content.SkillName(prof.mainSkill), prof.id);
        }

        [Test]
        public void EveryFamilyHasItsOwnWorkEvents()
        {
            var content = TestSupport.Content();
            var perArea = new Dictionary<string, int>();
            int shiftEvents = 0;
            foreach (var e in content.eventList)
            {
                if (e.context != "work") continue;
                foreach (var c in e.conditions)
                {
                    if (c.type == "area") perArea[c.key] = (perArea.TryGetValue(c.key, out int n) ? n : 0) + 1;
                    if (c.type == "shift") shiftEvents++;
                }
                Assert.GreaterOrEqual(e.choices.Count, 1, e.id);
            }
            foreach (var area in content.areaList)
                Assert.GreaterOrEqual(perArea.TryGetValue(area, out int n) ? n : 0, 2, "work events of the family " + area);
            Assert.GreaterOrEqual(shiftEvents, 1, "events for people on special shifts");
        }

        [Test]
        public void AreaEventsOnlyReachTheirOwnFamily()
        {
            var sim = Adult();
            var p = sim.Player;
            var nurse = new ConditionDef { type = "area", key = "saude", value = 1 };
            var night = new ConditionDef { type = "shift", key = "noite", value = 1 };
            Assert.IsFalse(Conditions.Check(sim, nurse), "unemployed");
            HireDirectly(sim, "tecnico_enfermagem");
            Assert.IsTrue(Conditions.Check(sim, nurse));
            Assert.IsFalse(Conditions.Check(sim, night));
            Assert.IsTrue(sim.career.SetShift(p, "noite"));
            Assert.IsTrue(Conditions.Check(sim, night));
            HireDirectly(sim, "pedreiro");
            Assert.IsFalse(Conditions.Check(sim, nurse));
            Assert.IsFalse(Conditions.Check(sim, night));
        }

        // ------------------------------------------------------------------ reachability

        [Test]
        public void EveryProfessionIsReachableByStudyingForIt()
        {
            var content = TestSupport.Content();
            var failures = new List<string>();
            int reached = 0;
            foreach (var prof in content.professionList)
            {
                if (!Employable(prof)) continue;   // influencer and business owner are reached through their own systems
                var sim = Adult();
                var p = sim.Player;
                bool hired;
                try { hired = Reach(sim, prof); }
                catch (AssertionException e) { failures.Add(prof.id + ": " + e.Message); continue; }
                if (!hired) { failures.Add(prof.id + ": qualified but never hired"); continue; }
                // The job is real: a month later the hours were worked and counted as experience.
                TestSupport.LiveDays(sim, 35);
                if (p.job == null || p.job.professionId != prof.id) { failures.Add(prof.id + ": lost the job in the first month"); continue; }
                if (!p.experience.TryGetValue(prof.id, out float months) || months <= 0.2f) { failures.Add(prof.id + ": no experience after a month of work"); continue; }
                reached++;
            }
            Assert.IsEmpty(failures, string.Join("\n", failures));
            Assert.GreaterOrEqual(reached, 40);
        }

        [Test]
        public void SelfMadeCareersKeepTheirOwnIncomeModels()
        {
            var content = TestSupport.Content();
            var models = new List<string>();
            foreach (var prof in content.professionList)
                if (prof.selfEmployed && !CareerSystem.IsFreelance(prof)) models.Add(prof.incomeModel);
            CollectionAssert.AreEquivalent(new[] { "followers", "owner" }, models);
        }

        [Test]
        public void AlternativeCourseAlsoQualifies()
        {
            var content = TestSupport.Content();
            int tested = 0;
            foreach (var prof in content.professionList)
            {
                if (prof.altCourses.Count == 0 || prof.requiredExperience > 0) continue;
                var sim = Adult();
                var p = sim.Player;
                if (p.education.level < prof.RequiredLevel) p.education.level = prof.RequiredLevel;
                if (sim.PlayerAge < prof.minAge) p.birthDay -= (long)(prof.minAge - sim.PlayerAge) * GameCalendar.DaysPerYear;
                Assert.IsFalse(sim.career.CheckRequirements(p, prof, out string reason, out _), prof.id + " without any course");
                StringAssert.Contains(content.courses[prof.requiredCourse].name, reason);
                p.education.completedCourses.Add(prof.altCourses[0]);
                Assert.IsTrue(sim.career.CheckRequirements(p, prof, out reason, out _), prof.id + " with " + prof.altCourses[0] + ": " + reason);
                tested++;
            }
            Assert.GreaterOrEqual(tested, 1, "some profession accepts an alternative course");
        }

        // ------------------------------------------------------------------ branches and lateral moves

        [Test]
        public void CareerBranchesFollowThePlayersPlan()
        {
            var content = TestSupport.Content();
            int forks = 0;
            foreach (var prof in content.professionList)
            {
                if (!Employable(prof)) continue;
                for (int fork = 0; fork < prof.levels.Count; fork++)
                {
                    if (prof.levels[fork].branches.Count == 0) continue;
                    forks++;
                    string track = prof.levels[fork].branches[0];
                    var sim = Adult();
                    var p = sim.Player;
                    HireDirectly(sim, prof.id, fork);
                    var options = sim.career.NextLevels(prof, fork);
                    Assert.GreaterOrEqual(options.Count, 2, prof.id + ": the ladder forks at " + prof.levels[fork].title);

                    // Without a plan the worker stays on the ladder they are on.
                    int straight = sim.career.PromotionTarget(p);
                    Assert.AreEqual(prof.levels[fork].track, prof.levels[straight].track, prof.id);
                    sim.career.SetPath(p, track);
                    int target = sim.career.PromotionTarget(p);
                    Assert.AreEqual(track, prof.levels[target].track, prof.id);
                    Assert.AreNotEqual(straight, target, prof.id);
                    Assert.IsFalse(prof.levels[target].managerial, prof.id + ": the branch is a technical alternative to management");

                    // With the experience and the skill, the next promotion goes to the chosen track.
                    p.experience[prof.id] = prof.levels[target].minExperience + 1;
                    p.AddSkill(prof.mainSkill, 100);
                    p.job.performance = 90;
                    p.job.monthsInLevel = 24;
                    double before = sim.career.WeeklyGross(p);
                    int guard = 0;
                    while (p.job != null && p.job.level == fork && guard++ < 60) TestSupport.LiveDays(sim, 28);
                    Assert.IsNotNull(p.job, prof.id + ": kept the job");
                    Assert.AreEqual(target, p.job.level, prof.id + ": promoted into the chosen track");
                    Assert.Greater(sim.career.WeeklyGross(p), before, prof.id + ": the branch pays more");

                    // From there the track continues on its own steps (never back into the management ladder).
                    int next = sim.career.PromotionTarget(p);
                    if (next >= 0) Assert.AreEqual(track, prof.levels[next].track, prof.id);
                }
            }
            Assert.GreaterOrEqual(forks, 10, "professions with a career fork");
        }

        [Test]
        public void RelatedExperienceCountsInLateralMoves()
        {
            var content = TestSupport.Content();
            int tested = 0;
            foreach (var prof in content.professionList)
            {
                if (!Employable(prof) || prof.related.Count == 0) continue;
                string other = null; float share = 0;
                foreach (var kv in prof.related) if (kv.Value > share) { share = kv.Value; other = kv.Key; }
                var sim = Adult();
                var p = sim.Player;
                float fresh = sim.career.InterviewScore(p, prof);
                Assert.AreEqual(0, sim.career.StartLevel(p, prof), prof.id + ": a newcomer starts at the bottom");
                p.experience[other] = 120;
                Assert.AreEqual(120 * share, sim.career.EffectiveExperience(p, prof), 0.01f, prof.id);
                Assert.Greater(sim.career.InterviewScore(p, prof), fresh, prof.id + ": related experience helps in the interview");
                // With the skill as well, the candidate is hired above the entry level (but never straight into management).
                p.AddSkill(prof.mainSkill, 100);
                int level = sim.career.StartLevel(p, prof);
                var second = prof.levels[sim.career.NextLevels(prof, 0)[0]];
                if (!second.managerial && 120 * share >= second.minExperience) Assert.Greater(level, 0, prof.id + ": hired above the entry level");
                Assert.IsFalse(prof.levels[level].managerial, prof.id);
                Assert.AreEqual("", prof.levels[level].track, prof.id);
                tested++;
            }
            Assert.GreaterOrEqual(tested, 20, "professions with related experience");
        }

        [Test]
        public void ExperienceRequirementIsMetThroughRelatedWork()
        {
            var content = TestSupport.Content();
            int tested = 0;
            foreach (var prof in content.professionList)
            {
                if (prof.requiredExperience <= 0) continue;
                var sim = Adult();
                var p = sim.Player;
                p.education.level = prof.RequiredLevel;
                if (prof.requiredCourse != "") p.education.completedCourses.Add(prof.requiredCourse);
                if (sim.PlayerAge < prof.minAge) p.birthDay -= (long)(prof.minAge - sim.PlayerAge) * GameCalendar.DaysPerYear;
                Assert.IsFalse(sim.career.CheckRequirements(p, prof, out string reason, out _), prof.id + " without experience");
                StringAssert.Contains("experiência", reason);
                string other = null; float share = 0;
                foreach (var kv in prof.related) if (kv.Value > share) { share = kv.Value; other = kv.Key; }
                p.experience[other] = prof.requiredExperience / share + 1;
                Assert.IsTrue(sim.career.CheckRequirements(p, prof, out reason, out _), prof.id + ": " + reason);
                tested++;
            }
            Assert.GreaterOrEqual(tested, 1);
        }

        // ------------------------------------------------------------------ shifts

        [Test]
        public void ShiftVariantsChangeHoursAndPay()
        {
            var content = TestSupport.Content();
            int variants = 0, nights = 0, weekends = 0;
            foreach (var prof in content.professionList)
            {
                if (!Employable(prof) || prof.shifts.Count == 0) continue;
                var sim = Adult();
                var p = sim.Player;
                HireDirectly(sim, prof.id);
                double full = sim.career.WeeklyGross(p);
                sim.career.ShiftWindow(p, out int start, out int end);
                Assert.AreEqual(prof.workStart * 60, start, prof.id);
                Assert.AreEqual(prof.workEnd * 60, end, prof.id);
                var options = sim.career.ShiftOptions(p);
                Assert.AreEqual(prof.shifts.Count + 1, options.Count, prof.id + ": standard hours plus every variant");
                foreach (var s in prof.shifts)
                {
                    variants++;
                    Assert.IsTrue(sim.career.SetShift(p, s.id), prof.id + "/" + s.id);
                    sim.career.ShiftWindow(p, out start, out end);
                    Assert.AreEqual(s.start * 60, start);
                    Assert.AreEqual(s.end * 60, end);
                    Assert.AreEqual(s.pay, sim.career.PayFactor(p), 0.001f);
                    Assert.AreEqual(full * s.pay, sim.career.WeeklyGross(p), 1.0, prof.id + "/" + s.id + " pay");
                    StringAssert.Contains(s.name, sim.career.ShiftLabel(p));

                    // The routine works exactly the periods the shift covers.
                    int minutes = 0;
                    foreach (DayPeriod period in Enum.GetValues(typeof(DayPeriod)))
                        if (sim.career.ShiftBlock(p, period, out int from, out int to))
                        {
                            Assert.GreaterOrEqual(from, s.start * 60);
                            Assert.LessOrEqual(to, s.end * 60);
                            minutes += to - from;
                        }
                    Assert.AreEqual(sim.career.ShiftMinutes(p), minutes, prof.id + "/" + s.id + ": periods add up to the shift");

                    long monday = NextDay(sim, d => GameCalendar.Weekday(d) == 0);
                    for (int d = 0; d < 7; d++)
                        Assert.AreEqual(s.days.Count > 0 ? s.days.Contains(d) : d < 5, sim.career.IsWorkday(p, monday + d), prof.id + "/" + s.id + " weekday " + d);
                    if (s.end == 24)
                    {
                        nights++;
                        Assert.IsTrue(sim.career.ShiftBlock(p, DayPeriod.Night, out _, out int nightTo), "a late shift reaches into the night");
                        Assert.AreEqual(24 * 60, nightTo);
                        float standardHours = prof.workEnd - prof.workStart - (prof.workStart < 12 && prof.workEnd > 13 ? 1 : 0);
                        float weeklyHours = (s.end - s.start) * (s.days.Count > 0 ? s.days.Count : 5);
                        Assert.GreaterOrEqual(s.pay / weeklyHours, 1f / (standardHours * 5) - 0.0001f, prof.id + ": a late hour is not paid less than a daytime hour");
                    }
                    if (s.days.Contains(5) || s.days.Contains(6)) weekends++;
                }
                Assert.IsFalse(sim.career.SetShift(p, "turno-que-nao-existe"));
                Assert.IsTrue(sim.career.SetShift(p, ""));
                Assert.AreEqual(full, sim.career.WeeklyGross(p), 0.5);
            }
            Assert.GreaterOrEqual(variants, 15, "shift variants in the catalogue");
            Assert.GreaterOrEqual(nights, 5, "night shifts (health, security...)");
            Assert.GreaterOrEqual(weekends, 1, "weekend shifts");
        }

        [Test]
        public void HealthAndSecurityOfferNightShifts()
        {
            var content = TestSupport.Content();
            foreach (var id in new[] { "medico", "enfermeiro", "tecnico_enfermagem", "seguranca", "porteiro", "policial", "bombeiro" })
            {
                var night = content.professions[id].shifts.Find(s => s.id == "noite");
                Assert.IsNotNull(night, id + " has a night shift");
                Assert.GreaterOrEqual(night.start, 16, id);
                Assert.AreEqual(24, night.end, id);
            }
        }

        [Test]
        public void NightShiftIsWorkedByTheRoutine()
        {
            var sim = Adult();
            var p = sim.Player;
            HireDirectly(sim, "tecnico_enfermagem", 0, "noite");
            Assert.AreEqual("noite", p.job.shift);
            Assert.IsFalse(p.job.partTime);
            long monday = NextDay(sim, d => GameCalendar.Weekday(d) == 0);
            Assert.IsNull(sim.routine.GetObligation(monday, DayPeriod.Morning), "mornings are free");
            Assert.IsNull(sim.routine.GetObligation(monday, DayPeriod.Afternoon), "afternoons are free");
            Assert.AreEqual("work", sim.routine.GetObligation(monday, DayPeriod.Evening).kind);
            Assert.AreEqual("work", sim.routine.GetObligation(monday, DayPeriod.Night).kind);
            Assert.IsNull(sim.routine.GetObligation(monday + 5, DayPeriod.Evening), "Saturday off");

            double net = sim.career.WeeklyGross(p);
            TestSupport.LiveDays(sim, 70);
            Assert.IsNotNull(p.job, "still employed");
            Assert.AreEqual(0, p.job.warnings, "no absences on the night shift");
            Assert.GreaterOrEqual(p.experience["tecnico_enfermagem"], 1.8f, "two months of night shifts counted");
            Assert.Greater(p.job.lastPay, net * 0.8, "paid with the night premium");
        }

        [Test]
        public void NightShiftCanBeWorkedManually()
        {
            var sim = Adult();
            var p = sim.Player;
            HireDirectly(sim, "seguranca", 0, "noite");
            int start = sim.career.ShiftStart(p);
            // A Tuesday (never the last day of a season, so no payroll resets the presence count), early in the morning.
            long day = NextDay(sim, d => GameCalendar.Weekday(d) == 1);
            sim.routine.RunUntil(day * GameCalendar.MinutesPerDay + 5 * 60 + 30);
            TestSupport.ResolvePending(sim);
            Assert.IsFalse(sim.career.CanWorkNow(out string early), "too early for a shift that starts at " + start / 60 + "h");
            StringAssert.Contains("Seu turno começa", early);
            sim.routine.RunUntil(day * GameCalendar.MinutesPerDay + start - 60);
            TestSupport.ResolvePending(sim);
            int worked = p.job.weekWorked;
            var r = sim.career.WorkNow();
            Assert.IsTrue(r.success, r.message);
            TestSupport.ResolvePending(sim);
            Assert.AreEqual(day + 1, sim.Today, "the shift ended at midnight");
            Assert.AreEqual(0, GameCalendar.MinuteOfDay(sim.Now));
            Assert.AreEqual(worked + 1, p.job.weekWorked, "presence counted for the day the shift started");
        }

        [Test]
        public void EveningCourseHidesClashingShifts()
        {
            var sim = Adult();
            var p = sim.Player;
            HireDirectly(sim, "tecnico_enfermagem");
            Assert.Contains("noite", sim.career.ShiftOptions(p));
            p.education.courseId = "ingles";
            Assert.IsFalse(sim.career.ShiftOptions(p).Contains("noite"), "classes are in the evening");
            Assert.IsFalse(sim.career.SetShift(p, "noite"));
        }

        [Test]
        public void StudentsOnlySeeShiftsThatFitSchool()
        {
            var sim = TestSupport.NewGame(5);
            TestSupport.LiveUntilAge(sim, 16);
            var p = sim.Player;
            if (!p.education.InBasicSchool) Assert.Ignore("this seed left school early");
            foreach (var o in sim.career.GetOpenings(p))
            {
                if (!o.eligible || o.shiftId == "") continue;
                var s = sim.content.professions[o.professionId].shifts.Find(x => x.id == o.shiftId);
                bool weekdays = s.days.Count == 0 || s.days.Exists(d => d < 5);
                if (weekdays) Assert.GreaterOrEqual(s.start, 13, o.professionId + "/" + o.shiftId + " would clash with the morning classes");
            }
        }

        // ------------------------------------------------------------------ freelancers

        [Test]
        public void FreelancersNeedNoEmployerAndLiveOffClients()
        {
            var content = TestSupport.Content();
            int tested = 0;
            foreach (var prof in content.professionList)
            {
                if (!CareerSystem.IsFreelance(prof)) continue;
                var sim = Adult();
                var p = sim.Player;
                Qualify(sim, prof);
                var opening = sim.career.GetOpenings(p).Find(o => o.professionId == prof.id && o.shiftId == "");
                Assert.IsNotNull(opening, prof.id + " is offered once, outside any establishment");
                Assert.IsTrue(opening.freelance);
                Assert.AreEqual("", opening.businessId);
                Assert.IsTrue(opening.eligible, opening.reason);
                Assert.IsTrue(sim.career.Apply(opening).success, prof.id + ": no interview");
                Assert.IsNotNull(p.job);
                Assert.IsTrue(string.IsNullOrEmpty(p.job.businessId));
                Assert.IsFalse(sim.career.AskRaise().success, "nobody to ask for a raise");

                double total = sim.economy.TotalMoney();
                TestSupport.LiveDays(sim, 84);
                Assert.IsNotNull(p.job, prof.id + ": a freelancer is never dismissed");
                Assert.Greater(p.job.lastPay, 0, prof.id + ": clients paid");
                Assert.Greater(p.experience[prof.id], 1.5f, prof.id);
                Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, prof.id + ": client money comes from the rest of the city");
                tested++;
            }
            Assert.GreaterOrEqual(tested, 3);
        }

        // ------------------------------------------------------------------ money

        [TestCase("pedreiro", "")]
        [TestCase("tecnico_enfermagem", "noite")]
        [TestCase("musico", "fds")]
        [TestCase("bancario", "")]
        [TestCase("diarista", "")]
        [TestCase("motorista_app", "noite")]
        public void WorkingYearConservesMoney(string professionId, string shift)
        {
            var sim = Adult();
            var p = sim.Player;
            HireDirectly(sim, professionId, 0, shift);
            Assert.AreEqual(shift, p.job.shift, "the shift exists in the catalogue");
            double before = sim.economy.TotalMoney();
            double earned = 0;
            for (int season = 0; season < GameCalendar.SeasonsPerYear; season++)
            {
                TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason);
                if (p.job != null) earned += p.job.lastPay;
                Assert.AreEqual(before, sim.economy.TotalMoney(), 0.01, "money created or destroyed in season " + season);
            }
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.Greater(earned, 0, "a year of work was paid");
            Assert.Greater(p.experience.TryGetValue(professionId, out float exp) ? exp : 0, 3f, "the year counted as experience");
        }

        [Test]
        public void EmployersOfNewJobsStaySolvent()
        {
            // Ten years of city life: no establishment that employs people may end up unable to pay them.
            var sim = Adult();
            double before = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, 10 * GameCalendar.DaysPerYear);
            Assert.AreEqual(before, sim.economy.TotalMoney(), 0.01);
            var broke = new List<string>();
            int staffed = 0, workers = 0;
            foreach (var b in sim.state.businesses)
            {
                if (sim.GetAccount(b.accountId).balance < 0) broke.Add(b.name);
                if (b.employeeIds.Count > 0) { staffed++; workers += b.employeeIds.Count; }
            }
            Assert.IsEmpty(broke, "establishments in the red: " + string.Join(", ", broke));
            Assert.GreaterOrEqual(staffed, 8, "establishments with staff");
            Assert.GreaterOrEqual(workers, 15, "neighbours with a job");
        }

        // ------------------------------------------------------------------ jobs app

        static List<UiItem> Buttons(UiPage page) => page.items.FindAll(i => i.kind == UiKind.Button);

        [Test]
        public void JobsAppGroupsOpeningsByArea()
        {
            var sim = Adult();
            var p = sim.Player;
            var openings = sim.career.GetOpenings(p);
            Assert.Greater(openings.Count, 40, "many openings in the city");

            var page = sim.phone.Open("empregos");
            Assert.IsNotNull(page);
            Assert.Less(page.items.Count, 30, "the first screen stays short however many openings there are");
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Vagas para você"));
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Vagas por área"));

            // One entry per professional family, each opening its own list.
            int areas = 0;
            foreach (var area in sim.content.areaList)
            {
                var button = Buttons(page).Find(b => b.title == sim.content.AreaName(area));
                if (button == null) continue;
                areas++;
                var sub = button.onTap();
                Assert.IsNotNull(sub, "the area opens a sub-page");
                Assert.AreEqual(sim.content.AreaName(area), sub.title);
                Assert.IsNotNull(sub.rebuild, "sub-pages refresh themselves");
                Assert.Greater(sub.items.Count, 0);
                Assert.IsNotNull(sub.rebuild());
            }
            Assert.GreaterOrEqual(areas, 8, "areas listed");

            // The full list for the player's profile is one tap away and applying from it works.
            var all = Buttons(page).Find(b => b.title.StartsWith("Ver todas"));
            Assert.IsNotNull(all);
            var mine = all.onTap();
            var apply = Buttons(mine).Find(b => b.enabled);
            Assert.IsNotNull(apply, "an opening to apply to");
            Assert.IsNull(apply.onTap(), "applying refreshes the list");
            TestSupport.ResolvePending(sim);
        }

        [Test]
        public void JobsAppShowsShiftAndCareerPlanOfTheCurrentJob()
        {
            var sim = Adult();
            var p = sim.Player;
            var prof = sim.content.professions["enfermeiro"];
            int fork = prof.levels.FindIndex(l => l.branches.Count > 0);
            HireDirectly(sim, prof.id, fork);
            var page = sim.phone.Open("empregos");
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Seu trabalho"));
            var plans = Buttons(page).FindAll(b => b.title.StartsWith("Plano de carreira: ") || b.title.StartsWith("Mudar o plano para: "));
            Assert.AreEqual(2, plans.Count, "both sides of the fork are shown");
            var change = plans.Find(b => b.title.StartsWith("Mudar o plano para: "));
            change.onTap();
            Assert.AreEqual(prof.levels[fork].branches[0], p.job.path);

            var shift = Buttons(page).Find(b => b.title == "Trocar de horário");
            Assert.IsNotNull(shift, "the profession has shift variants");
            shift.onTap();
            Assert.AreEqual(prof.shifts[0].id, p.job.shift);
            page = page.rebuild();
            Assert.IsTrue(page.items.Exists(i => i.value.Contains(prof.shifts[0].name) || i.detail.Contains(prof.shifts[0].name) || i.title.Contains(prof.shifts[0].name)), "the current shift is shown");
        }
    }
}
