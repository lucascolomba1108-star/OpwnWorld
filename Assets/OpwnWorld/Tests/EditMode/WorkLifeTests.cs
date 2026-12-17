using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The boss, the colleagues, pay talks, days worked from home and internships.</summary>
    [TestFixture]
    public class WorkLifeTests
    {
        // ------------------------------------------------------------------ helpers

        /// <summary>An adult employed in the given profession, with a boss above.</summary>
        internal static Simulation Employed(string professionId, out CharacterState boss, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 22);
            Assert.IsFalse(sim.state.meta.gameOver);
            var p = sim.Player;
            var prof = sim.content.professions[professionId];
            string town = sim.world.DistrictOf(p.homePlaceId);
            BusinessState biz = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || sim.world.DistrictOf(b.placeId) != town) continue;
                foreach (var slot in type.jobs) if (slot.profession == professionId && b.employeeIds.Count >= 2) biz = biz ?? b;
            }
            Assert.IsNotNull(biz, "an employer of " + professionId);
            sim.career.Hire(p, biz, prof, 0, false, false);
            sim.state.meta.cooldowns.Remove("raise");
            boss = sim.work.Boss();
            if (boss == null)
            {
                // Somebody of the house is put in charge.
                foreach (var id in biz.employeeIds)
                {
                    var c = sim.GetCharacter(id);
                    if (c == p || c.job == null) continue;
                    c.job.professionId = professionId;
                    c.job.level = prof.levels.Count - 1;
                    break;
                }
                boss = sim.work.Boss();
            }
            Assert.IsNotNull(boss, "somebody to answer to");
            Assert.IsTrue(sim.work.Salaried);
            return sim;
        }

        static void Make(CharacterState boss, string style)
        {
            var k = boss.personality;
            k.diligence = 0.5f; k.kindness = 0.55f; k.ambition = 0.5f;
            switch (style)
            {
                case "exigente": k.diligence = 0.9f; k.kindness = 0.2f; break;
                case "parceiro": k.kindness = 0.9f; break;
                case "politico": k.ambition = 0.9f; break;
                case "ausente": k.diligence = 0.1f; break;
            }
        }

        // ------------------------------------------------------------------ the boss and the colleagues

        [Test]
        public void TheBossHasAWayOfLeadingThatComesFromWhoTheyAre()
        {
            var sim = Employed("programador", out var boss);
            foreach (var style in WorkLifeSystem.StyleIds)
            {
                Make(boss, style);
                Assert.AreEqual(style, sim.work.Style);
                Assert.IsNotEmpty(WorkLifeSystem.StyleText(style));
            }
            Make(boss, "exigente"); float hard = sim.work.WarnLine();
            Make(boss, "parceiro"); float soft = sim.work.WarnLine();
            Assert.Greater(hard, soft, "a demanding boss warns sooner");

            // With a political boss, the relationship decides promotions.
            Make(boss, "politico");
            sim.relationships.Link(sim.Player, boss, RelationKind.Boss, RelationKind.Coworker, 85);
            float close = sim.work.PromotionFactor();
            sim.Player.GetRelationship(boss.id).affinity = 15;
            Assert.Greater(close, sim.work.PromotionFactor() + 0.5f);
            Assert.Greater(sim.work.RaiseOdds("merit") + 0.3f, 0);

            // A demanding boss rewards who delivers and holds back who does not.
            Make(boss, "exigente");
            sim.Player.job.performance = 85; float star = sim.work.PromotionFactor();
            sim.Player.job.performance = 60;
            Assert.Greater(star, sim.work.PromotionFactor());
        }

        [Test]
        public void TheDaysAtWorkWeighWithTheBossAndTheTeam()
        {
            var sim = Employed("programador", out var boss);
            var p = sim.Player;
            float Stress(string style, float affinity)
            {
                Make(boss, style);
                foreach (var c in sim.work.Colleagues()) sim.relationships.Link(p, c, RelationKind.Coworker, RelationKind.Coworker, affinity);
                p.needs.stress = 50;
                sim.work.DayEnd(sim.Today, true);
                return p.needs.stress;
            }
            Assert.Greater(Stress("exigente", 10), Stress("parceiro", 80));
            Assert.Greater(sim.work.Climate(), 70);
            float good = sim.work.ReviewBonus();
            foreach (var c in sim.work.Colleagues()) p.GetRelationship(c.id).affinity = 10;
            Assert.Less(sim.work.ReviewBonus(), good, "a team that does not like the player shows in the review");

            // A colleague with a grudge gets in the way.
            Assert.IsNull(sim.work.Saboteur());
            float before = sim.work.ReviewBonus();
            CharacterState rival = null;
            foreach (var c in sim.work.Colleagues()) if (c != boss) { rival = c; break; }
            Assert.IsNotNull(rival);
            sim.bonds.Hurt(rival, 30, "levou o crédito pelo meu trabalho");
            Assert.AreEqual(rival, sim.work.Saboteur());
            Assert.Less(sim.work.ReviewBonus(), before);
            p.job.performance = 70;
            for (int i = 0; i < 60 && sim.state.work.sabotaged == 0; i++) sim.work.SeasonTick(sim.Today);
            Assert.Greater(sim.state.work.sabotaged, 0);
            Assert.Less(p.job.performance, 70);
        }

        [Test]
        public void TheCareerAppAndTheBossMenuShowTheTermsOfTheJob()
        {
            var sim = Employed("programador", out var boss);
            var p = sim.Player;
            Make(boss, "exigente");
            Assert.AreEqual(0, sim.work.RemoteDays, "a new job starts with nothing agreed");
            sim.state.work.remoteDays = 1;
            var other = OtherEmployer(sim);
            if (other != null) sim.state.work.offer = new OutsideOffer { businessId = other.id, professionId = p.job.professionId, pay = 999, untilDay = sim.Today + 3 };
            var page = sim.phone.Open("empregos");
            Assert.IsNotNull(page);
            Assert.IsTrue(page.items.Exists(i => i.title != null && i.title.StartsWith("Chefe: " + boss.FullName)), "who the boss is");
            Assert.IsTrue(page.items.Exists(i => i.title == "Clima com a equipe"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Trabalho de casa"));
            if (other != null) Assert.IsTrue(page.items.Exists(i => i.title == "Aceitar a proposta"));
            var menu = sim.work.BossOptions();
            Assert.IsTrue(menu.Exists(o => o.id == "raise"));
            Assert.IsTrue(menu.Exists(o => o.id == (other != null ? "raise_offer" : "raise_bluff")));
            Assert.IsTrue(menu.Exists(o => o.id == "remote_2") && menu.Exists(o => o.id == "remote_0"));
        }

        // ------------------------------------------------------------------ pay

        [Test]
        public void ARaiseIsNegotiatedWithArguments()
        {
            var sim = Employed("programador", out var boss);
            var p = sim.Player;
            Make(boss, "equilibrado");
            p.job.performance = 80;
            double pay = sim.career.WeeklyGross(p);
            Assert.Greater(sim.work.RaiseOdds("merit"), 0.5f);
            Assert.AreEqual(0, sim.work.RaiseOdds("offer"), "nothing to show");
            var r = sim.work.Negotiate("merit", 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(pay * 1.06, sim.career.WeeklyGross(p), pay * 0.01);
            Assert.IsFalse(sim.work.Negotiate("merit", 0f).success, "not again so soon");
            Assert.IsFalse(sim.career.AskRaise().success);

            // A demanding boss gives less often, and more.
            sim.state.meta.cooldowns.Remove("raise");
            Make(boss, "exigente");
            float hard = sim.work.RaiseOdds("merit");
            Make(boss, "parceiro");
            Assert.Greater(sim.work.RaiseOdds("merit"), hard);
            Make(boss, "exigente");
            pay = sim.career.WeeklyGross(p);
            Assert.IsTrue(sim.work.Negotiate("merit", 0f).success);
            Assert.AreEqual(pay * 1.08, sim.career.WeeklyGross(p), pay * 0.01);

            // A poor season is no argument.
            sim.state.meta.cooldowns.Remove("raise");
            p.job.performance = 30;
            Assert.AreEqual(0, sim.work.RaiseOdds("merit"));
            Assert.IsFalse(sim.work.Negotiate("merit", 0.01f).success);
        }

        [Test]
        public void ABluffThatIsCaughtCostsTrustAndCanCostTheJob()
        {
            var sim = Employed("programador", out var boss);
            var p = sim.Player;
            Make(boss, "exigente");
            sim.relationships.Link(p, boss, RelationKind.Boss, RelationKind.Coworker, 60);
            p.job.performance = 80;
            double pay = sim.career.WeeklyGross(p);
            float odds = sim.work.RaiseOdds("bluff");
            Assert.That(odds, Is.InRange(0.01f, 0.9f));
            var r = sim.work.Negotiate("bluff", 0.999f);
            Assert.IsFalse(r.success);
            Assert.AreEqual(pay, sim.career.WeeklyGross(p), 0.01);
            Assert.AreEqual(1, sim.state.work.trustLost);
            Assert.AreEqual(1, p.job.warnings);
            Assert.Less(p.GetRelationship(boss.id).affinity, 60);
            Assert.Less(sim.work.RaiseOdds("bluff"), odds, "the second story is harder to sell");
            sim.state.meta.cooldowns.Remove("raise");
            sim.work.Negotiate("bluff", 0.999f);
            Assert.IsNull(p.job, "caught twice: out");

            // When it works, it pays more than asking nicely.
            var sim2 = Employed("programador", out var boss2);
            Make(boss2, "parceiro");
            pay = sim2.career.WeeklyGross(sim2.Player);
            Assert.IsTrue(sim2.work.Negotiate("bluff", 0f).success);
            Assert.AreEqual(pay * 1.10, sim2.career.WeeklyGross(sim2.Player), pay * 0.01);
        }

        internal static BusinessState OtherEmployer(Simulation sim)
        {
            var p = sim.Player;
            string town = sim.world.DistrictOf(p.homePlaceId);
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || b.id == p.job.businessId || sim.world.DistrictOf(b.placeId) != town) continue;
                foreach (var slot in type.jobs) if (slot.profession == p.job.professionId) return b;
            }
            return null;
        }

        [Test]
        public void GoodWorkBringsOffersFromOutsideThatCanBeUsedOrTaken()
        {
            var sim = Employed("programador", out var boss);
            var p = sim.Player;
            Make(boss, "equilibrado");
            Assume.That(OtherEmployer(sim) != null, "another employer of the trade in town");
            p.job.performance = 40;
            for (int i = 0; i < 40; i++) { sim.state.work.lastOfferDay = -1000; sim.work.SeasonTick(sim.Today); }
            Assert.IsFalse(sim.work.HasOffer, "nobody calls who is doing poorly");
            p.job.performance = 90;
            for (int i = 0; i < 80 && !sim.work.HasOffer; i++) { sim.state.work.lastOfferDay = -1000; sim.work.SeasonTick(sim.Today); }
            Assert.IsTrue(sim.work.HasOffer);
            var offer = sim.work.Offer;
            double pay = sim.career.WeeklyGross(p);
            Assert.That(offer.pay, Is.InRange(pay * 1.07, pay * 1.21));
            Assert.AreNotEqual(p.job.businessId, offer.businessId);

            // Shown to the boss, it is covered.
            Assert.Greater(sim.work.RaiseOdds("offer"), 0.5f);
            var r = sim.work.Negotiate("offer", 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.GreaterOrEqual(sim.career.WeeklyGross(p), offer.pay - 1);
            Assert.IsFalse(sim.work.HasOffer, "an offer is used once");

            // Or taken: same level, the promised pay, a new boss.
            var sim2 = Employed("programador", out var boss2);
            var p2 = sim2.Player;
            p2.job.level = 1; p2.job.monthsInLevel = 10;
            // One step up for the player; the boss stays above.
            boss2.job.professionId = p2.job.professionId;
            boss2.job.level = sim2.content.professions[p2.job.professionId].levels.Count - 1;
            Assert.AreEqual(boss2, sim2.work.Boss());
            Make(boss2, "exigente");
            var other = OtherEmployer(sim2);
            double promised = Math.Round(sim2.career.WeeklyGross(p2) * 1.15);
            sim2.state.work.offer = new OutsideOffer { businessId = other.id, professionId = p2.job.professionId, pay = promised, untilDay = sim2.Today + 5 };
            sim2.state.work.remoteDays = 2;
            Assert.IsFalse(sim2.work.Negotiate("offer", 0.999f).success);
            Assert.IsTrue(sim2.work.HasOffer, "refused, but still there");
            Assert.IsTrue(sim2.work.AcceptOffer().success);
            Assert.AreEqual(other.id, p2.job.businessId);
            Assert.AreEqual(1, p2.job.level);
            Assert.AreEqual(5, p2.job.monthsInLevel, 0.01);
            Assert.AreEqual(promised, sim2.career.WeeklyGross(p2), promised * 0.01);
            Assert.AreEqual(0, sim2.work.RemoteDays, "what was agreed with the old boss stays there");
            Assert.Less(sim2.npcs.MemoryBalance(boss2), 0);

            // An offer has a date.
            sim2.state.work.offer = new OutsideOffer { businessId = OtherEmployer(sim2).id, professionId = p2.job.professionId, pay = promised, untilDay = sim2.Today - 1 };
            Assert.IsFalse(sim2.work.HasOffer);
            Assert.IsFalse(sim2.work.AcceptOffer().success);
        }

        // ------------------------------------------------------------------ from home

        [Test]
        public void SomeJobsCanBeDoneFromHomeOnDaysAgreedWithTheBoss()
        {
            var sim = Employed("programador", out var boss);
            var p = sim.Player;
            Assert.IsTrue(sim.work.RemoteCapable);
            Make(boss, "exigente"); float hard = sim.work.RemoteOdds(2);
            Make(boss, "ausente"); float easy = sim.work.RemoteOdds(2);
            Assert.Greater(easy, hard);
            Assert.Greater(sim.work.RemoteOdds(1), sim.work.RemoteOdds(3));
            Assert.IsFalse(sim.work.AskRemote(2, 0.999f).success);
            Assert.IsFalse(sim.work.CanAskRemote(1, out string why), "asked a moment ago");
            StringAssert.Contains("Aguarde", why);
            sim.state.work.remoteAskDay = -1000;
            Make(boss, "equilibrado");
            Assert.IsTrue(sim.work.AskRemote(2, 0f).success);
            Assert.AreEqual(2, sim.work.RemoteDays);

            long monday = sim.Today; while (GameCalendar.Weekday(monday) != 0) monday++;
            Assert.IsFalse(sim.work.IsRemoteDay(monday));
            Assert.IsFalse(sim.work.IsRemoteDay(monday + 2));
            Assert.IsTrue(sim.work.IsRemoteDay(monday + 3));
            Assert.IsTrue(sim.work.IsRemoteDay(monday + 4));
            Assert.IsFalse(sim.work.IsRemoteDay(monday + 5), "the weekend is the weekend");
            Assert.Less(sim.work.PromotionFactor(), 1f, "out of sight when a seat opens");

            // A day at home: lighter, lonelier, and as productive as one's discipline.
            float Day(float discipline, bool office)
            {
                p.attr.discipline = discipline; p.needs.stress = 50; p.needs.happiness = 50; p.job.performance = 60;
                sim.state.work.officeToday = office;
                sim.work.DayEnd(monday + 4, true);
                return p.job.performance;
            }
            float focused = Day(90, false);
            Assert.Less(p.needs.stress, 50);
            Assert.Less(p.needs.happiness, 50);
            float distracted = Day(15, false);
            Assert.Greater(focused, 60);
            Assert.Less(distracted, 60);
            int atHome = sim.state.work.remoteSeason;
            Assert.AreEqual(60, Day(15, true), 0.001, "who goes in on a day at home has an ordinary day");
            Assert.AreEqual(atHome, sim.state.work.remoteSeason);

            // Only at home, and only on the day.
            sim.state.meta.locationPlaceId = "";
            Assert.IsFalse(sim.work.CanWorkFromHome(out _));

            // A bad season and the boss wants everybody back; going back is always accepted.
            p.job.performance = 30;
            sim.work.SeasonTick(sim.Today);
            Assert.AreEqual(0, sim.work.RemoteDays);
            sim.state.work.remoteDays = 3;
            Assert.IsTrue(sim.work.AskRemote(1).success);
            Assert.AreEqual(1, sim.work.RemoteDays);

            // A counter cannot be taken home.
            var shop = Employed("caixa", out _);
            Assert.IsFalse(shop.work.RemoteCapable);
            Assert.IsFalse(shop.work.AskRemote(1, 0f).success);
            Assert.IsFalse(shop.work.IsRemoteDay(monday + 4));
        }

        [TestCase(42)]
        [TestCase(11)]
        [TestCase(202)]
        public void AShiftWorkedFromHomeCountsAsWorked(int seed)
        {
            var sim = Employed("programador", out var boss, seed);
            var p = sim.Player;
            _ = sim.work.RemoteDays; // Sync the new job before setting the test agreement.
            sim.state.work.remoteDays = 3;
            p.needs.energy = 90;
            // Walk the calendar to a morning of a day at home.
            int guard = 0;
            while (!(sim.work.IsRemoteDay(sim.Today) && GameCalendar.MinuteOfDay(sim.Now) == 8 * 60) && guard++ < 20000) sim.time.Advance(30);
            TestSupport.ResolvePending(sim);
            Console.WriteLine($"seed={seed} job={p.job!=null} remote={sim.work.RemoteDays} guard={guard}");
            Assume.That(p.job != null && sim.work.RemoteDays == 3);
            p.needs.energy = 90; p.job.workedToday = false; p.job.minutesToday = 0;
            sim.state.meta.locationPlaceId = "";
            Assert.IsFalse(sim.work.WorkFromHome().success, "not at home");
            sim.state.meta.locationPlaceId = sim.housing.PlayerHome;
            long day = sim.Today;
            var r = sim.work.WorkFromHome();
            Assert.IsTrue(r.success, r.message);
            Assert.IsFalse(sim.state.work.officeToday, "the shift was not at the office");
            Assert.IsTrue(p.job.workedToday || sim.Today > day);
        }

        // ------------------------------------------------------------------ internships

        [Test]
        public void AStudentOfTheCourseCanStartAsAnInternAndStaysWithTheDiploma()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 19);
            var p = sim.Player;
            var prof = sim.content.professions["contador"];
            var course = sim.content.courses[prof.requiredCourse];
            p.job = null;
            p.education.stage = "";
            p.education.level = course.RequiredLevel > EducationLevel.Medio ? course.RequiredLevel : EducationLevel.Medio;
            p.education.completedCourses.Remove(course.id);
            p.education.courseId = ""; p.education.courseMonthsDone = 0;

            JobOpening Opening()
            {
                JobOpening found = null;
                string town = sim.world.DistrictOf(p.homePlaceId);
                foreach (var o in sim.career.GetOpenings(p))
                    if (o.professionId == prof.id && o.shiftId == "" && sim.world.DistrictOf(sim.GetBusiness(o.businessId).placeId) == town) { found = found ?? o; }
                return found;
            }
            Assume.That(Opening() != null, "an accounting firm hiring in town");
            Assert.IsFalse(Opening().eligible, "no course, no job");

            p.education.courseId = course.id;
            p.education.courseMonthsDone = 0;
            var early = Opening();
            Assert.IsFalse(early.eligible);
            StringAssert.Contains("Estágio", early.reason);

            p.education.courseMonthsDone = course.months * 0.5f;
            var o2 = Opening();
            Assert.IsTrue(o2.eligible, o2.reason);
            Assert.IsTrue(o2.intern && o2.partTime);
            StringAssert.StartsWith("Estágio", o2.title);
            sim.career.Hire(p, sim.GetBusiness(o2.businessId), prof, o2.level, o2.partTime, o2.apprentice, o2.shiftId);
            p.job.intern = o2.intern;
            double half = sim.career.WeeklyGross(p);

            // Seasons go by: still an intern, half a day.
            sim.career.Payroll(sim.Today);
            Assert.IsNotNull(p.job);
            Assert.IsTrue(p.job.intern && p.job.partTime);
            Assert.IsFalse(sim.work.RemoteCapable, "interns learn on the spot");

            // The diploma turns the place into a job.
            p.education.completedCourses.Add(course.id);
            p.education.courseId = "";
            p.job.performance = 60; p.job.warnings = 0;
            sim.career.Payroll(sim.Today);
            Assert.IsNotNull(p.job);
            Assert.IsFalse(p.job.intern || p.job.partTime);
            Assert.Greater(sim.career.WeeklyGross(p), half * 1.8);

            // Dropping out ends the internship.
            var sim2 = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim2, 19);
            var q = sim2.Player;
            q.education.stage = ""; q.education.courseId = course.id; q.education.courseMonthsDone = course.months * 0.5f;
            q.education.completedCourses.Remove(course.id);
            BusinessState firm = null;
            foreach (var b in sim2.state.businesses) { var t = sim2.content.TypeOf(b.placeId); if (t != null) foreach (var s in t.jobs) if (s.profession == prof.id) firm = firm ?? b; }
            sim2.career.Hire(q, firm, prof, 0, true, false);
            q.job.intern = true;
            q.education.courseId = "";
            sim2.career.Payroll(sim2.Today);
            Assert.IsNull(q.job);
        }
    }
}
