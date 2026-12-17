using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Childhood and adolescence: allowance, grounding, popularity and crowds, clubs and finales, upbringing.</summary>
    [TestFixture]
    public class YouthTests
    {
        [TestCase("photo",6)]
        [TestCase("science",8)]
        [TestCase("radio",12)]
        [TestCase("music",13)]
        public void SchoolProjectsKeepProgressAndRewardOnlyOnce(string id,int age)
        {
            var sim=TestSupport.NewGame();
            sim.Player.birthDay=sim.Today-age*GameCalendar.DaysPerYear;
            string key="junior_"+id;
            Assert.False(sim.activities.CanPerform(sim.activities.Get(key+"3"),out _));
            Assert.True(sim.activities.PerformManual(sim.activities.Get(key+"1")).success);
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.True(sim.activities.PerformManual(sim.activities.Get(key+"2")).success);
            var before=sim.youth.Popularity;
            Assert.True(sim.activities.PerformManual(sim.activities.Get(key+"3")).success);
            Assert.AreEqual(before+3,sim.youth.Popularity,.01);
            Assert.False(sim.activities.PerformManual(sim.activities.Get(key+"3")).success);
        }

        // ------------------------------------------------------------------ helpers

        static Simulation Kid(int age = 8, long seed = 5)
        {
            var sim = TestSupport.NewGame(seed);
            if (age > sim.PlayerAge) TestSupport.LiveUntilAge(sim, age);
            // Whatever the years before did (a grounding, a promise to the parents, a club), each test starts clean.
            sim.state.youth = new YouthState();
            sim.state.events.lastDecisionDay = -1;   // and with a day in which nothing was decided yet
            return sim;
        }

        static List<CharacterState> Parents(Simulation sim)
        {
            var list = new List<CharacterState>();
            foreach (var r in sim.Player.relationships)
                if (r.kind == RelationKind.Mother || r.kind == RelationKind.Father) list.Add(sim.GetCharacter(r.otherId));
            Assert.GreaterOrEqual(list.Count, 1, "the player has parents");
            return list;
        }

        static void SetParents(Simulation sim, float kindness, float diligence, float affinity)
        {
            foreach (var p in Parents(sim))
            {
                p.personality.kindness = kindness;
                p.personality.diligence = diligence;
                sim.Player.GetRelationship(p.id).affinity = affinity;
                p.GetRelationship(sim.Player.id).affinity = affinity;
            }
        }

        static void WellOff(Simulation sim)
        {
            var h = sim.HouseholdOf(sim.Player);
            sim.GetAccount(h.accountId).balance = 50000;
            h.debt = 0;
            h.weeksInArrears = 0;
        }

        static double Allowance(Simulation sim)
        {
            var acc = sim.AccountOf(sim.Player);
            double before = acc.balance;
            sim.economy.HouseholdBills(sim.Today);
            return acc.balance - before;
        }

        static ActivityDef Chore(Simulation sim)
        {
            var a = sim.content.activityList.Find(x => !x.IsBundle && x.household.Count > 0 && x.cost <= 0 && x.minutes >= 10 && x.minutes <= 45);
            Assert.IsNotNull(a, "there is a household chore");
            return a;
        }

        static void DoChores(Simulation sim, int n)
        {
            var a = Chore(sim);
            for (int i = 0; i < n; i++) Assert.IsTrue(sim.activities.Perform(a, a.minutes));
        }

        /// <summary>A leisure activity that costs nothing and has no hours, with a place of the right type outside the home.</summary>
        static ActivityDef Outing(Simulation sim, out string placeId)
        {
            int age = sim.PlayerAge;
            foreach (var a in sim.content.activityList)
            {
                if (a.IsBundle || a.category != "lazer" || a.cost > 0 || a.openFrom >= 0 || a.requiresItem != "" || a.requiresVehicle != "" || a.minAge > age || a.maxAge < age) continue;
                foreach (var place in sim.content.placeList)
                    if (place.type != "home" && !place.offMap && a.places.Contains(place.type)) { placeId = place.id; return a; }
            }
            Assert.Fail("no outing found");
            placeId = null;
            return null;
        }

        static string SchoolPlace(Simulation sim) => sim.content.placeList.Find(p => p.type == "school").id;

        static List<CharacterState> Classmates(Simulation sim, int count)
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
            {
                if (list.Count >= count) break;
                int age = c.AgeYears(sim.Today);
                if (c == sim.Player || !c.alive || c.householdId == sim.Player.householdId || age < 6 || age > 17) continue;
                var r = sim.relationships.Ensure(c);
                if (RelationshipSystem.IsFamily(r.kind)) continue;
                list.Add(c);
            }
            Assert.AreEqual(count, list.Count, "enough classmates in town");
            return list;
        }

        static void Befriend(Simulation sim, CharacterState c, float affinity = 70)
        {
            var r = sim.relationships.Ensure(c);
            r.affinity = affinity; r.kind = RelationKind.Friend; r.lastDay = sim.Today;
            var back = c.GetRelationship(sim.Player.id);
            if (back != null) { back.affinity = affinity; back.kind = RelationKind.Friend; }
        }

        static long SeasonStartOnOrAfter(long day) { while (!GameCalendar.IsSeasonStart(day)) day++; return day; }

        // ------------------------------------------------------------------ 1. allowance and the negotiation

        [Test]
        public void AllowanceFactorChangesWhatIsActuallyPaid()
        {
            var sim = Kid(8);
            WellOff(sim);
            double normal = Allowance(sim);
            Assert.Greater(normal, 0, "a child of this age gets an allowance");
            sim.state.youth.allowanceFactor = 1.5f;
            WellOff(sim);
            double raised = Allowance(sim);
            Assert.AreEqual(normal * 1.5, raised, 0.011);
            sim.state.youth.allowanceFactor = 0.5f;
            WellOff(sim);
            Assert.AreEqual(normal * 0.5, Allowance(sim), 0.011);
            // The factor is kept between 0.5 and 2 whatever the save says.
            sim.state.youth.allowanceFactor = 9f;
            Assert.AreEqual(2f, sim.youth.AllowanceFactor);
            WellOff(sim);
            Assert.AreEqual(normal * 2, Allowance(sim), 0.011);
        }

        [Test]
        public void AskingForARaiseGivesAHigherAllowanceWhenTheParentSaysYes()
        {
            var sim = Kid(8);
            WellOff(sim);
            var parent = Parents(sim)[0];
            var res = sim.youth.AskRaise(parent, "ask", 0f);
            Assert.IsTrue(res.success);
            Assert.AreEqual(1.25f, sim.youth.AllowanceFactor, 0.001f);
            Assert.AreEqual(sim.youth.BaseAllowance(sim.PlayerAge) * 1.25, sim.youth.AllowanceNow(sim.PlayerAge), 0.001);
            // A "no" leaves it as it is.
            sim.state.youth.raiseAskedDay = -1000;
            sim.youth.AskRaise(parent, "ask", 0.999f);
            Assert.AreEqual(1.25f, sim.youth.AllowanceFactor, 0.001f);
        }

        [Test]
        public void ThePromiseOfBetterGradesIsKeptOrBroken()
        {
            // Kept: the raise stays and the parents trust more.
            var kept = Kid(8);
            WellOff(kept);
            var parent = Parents(kept)[0];
            Assert.IsTrue(kept.youth.AskRaise(parent, "grades", 0f).success);
            Assert.AreEqual("grades", kept.state.youth.promiseKind);
            float raised = kept.youth.AllowanceFactor;
            Assert.Greater(raised, 1f);
            float affinity = kept.Player.GetRelationship(parent.id).affinity;
            kept.time.Advance(GameCalendar.MinutesPerDay);
            kept.youth.OnExam(10f);
            Assert.AreEqual(raised, kept.youth.AllowanceFactor, 0.001f);
            Assert.AreEqual("", kept.state.youth.promiseKind);
            Assert.AreEqual(1, kept.state.youth.promisesKept);
            Assert.Greater(kept.state.youth.trust, 0);
            Assert.Greater(kept.Player.GetRelationship(parent.id).affinity, affinity);

            // Broken: the raise is lost and the next request is harder.
            var broken = Kid(8);
            WellOff(broken);
            var p2 = Parents(broken)[0];
            float oddsBefore = broken.youth.RaiseOdds(p2, "ask");
            Assert.IsTrue(broken.youth.AskRaise(p2, "grades", 0f).success);
            broken.time.Advance(GameCalendar.MinutesPerDay);
            broken.youth.OnExam(1f);
            Assert.AreEqual(1f, broken.youth.AllowanceFactor, 0.001f, "the raise is gone");
            Assert.AreEqual(1, broken.state.youth.promisesBroken);
            Assert.Less(broken.state.youth.trust, 0);
            Assert.Less(broken.youth.RaiseOdds(p2, "ask"), oddsBefore, "the next request is harder");
            Assert.Less(p2.mind.memories.Last().impact, 0, "the parent remembers it");
        }

        [Test]
        public void TheOfferToDoMoreAtHomeIsCheckedAgainstChoresReallyDone()
        {
            var kept = Kid(8);
            WellOff(kept);
            var parent = Parents(kept)[0];
            Assert.IsTrue(kept.youth.AskRaise(parent, "chores", 0f).success);
            float raised = kept.youth.AllowanceFactor;
            DoChores(kept, YouthSystem.ChoresPromised);
            kept.youth.WeekTick(kept.Today + GameCalendar.DaysPerSeason);
            Assert.AreEqual(raised, kept.youth.AllowanceFactor, 0.001f);
            Assert.AreEqual(1, kept.state.youth.promisesKept);

            var broken = Kid(8);
            WellOff(broken);
            var p2 = Parents(broken)[0];
            Assert.IsTrue(broken.youth.AskRaise(p2, "chores", 0f).success);
            DoChores(broken, 1);
            broken.youth.WeekTick(broken.Today + GameCalendar.DaysPerSeason);
            Assert.AreEqual(1f, broken.youth.AllowanceFactor, 0.001f);
            Assert.AreEqual(1, broken.state.youth.promisesBroken);
        }

        [Test]
        public void AFamilyInArrearsOrBelowItsReserveRefuses()
        {
            var sim = Kid(8);
            var parent = Parents(sim)[0];
            WellOff(sim);
            sim.HouseholdOf(sim.Player).weeksInArrears = 2;
            var res = sim.youth.AskRaise(parent, "ask", 0f);
            Assert.AreEqual(1f, sim.youth.AllowanceFactor);
            StringAssert.Contains("atrasadas", res.message);

            var poor = Kid(8, 6);
            WellOff(poor);
            poor.GetAccount(poor.HouseholdOf(poor.Player).accountId).balance = 3;
            var r2 = poor.youth.AskRaise(Parents(poor)[0], "ask", 0f);
            Assert.AreEqual(1f, poor.youth.AllowanceFactor);
            StringAssert.Contains("curto", r2.message);
        }

        [Test]
        public void TheAnswerDependsOnTheParentAndOnTheChild()
        {
            var sim = Kid(8);
            var parent = Parents(sim)[0];
            SetParents(sim, 0.95f, 0.3f, 90);
            float warm = sim.youth.RaiseOdds(parent, "ask");
            SetParents(sim, 0.1f, 0.95f, 15);
            float cold = sim.youth.RaiseOdds(parent, "ask");
            Assert.Greater(warm, cold + 0.3f);
            // A demanding parent prefers a bet on grades, a lenient one a promise of chores.
            Assert.Greater(sim.youth.RaiseOdds(parent, "grades"), sim.youth.RaiseOdds(parent, "ask"));
            // Good marks help, and so does trust.
            SetParents(sim, 0.5f, 0.5f, 50);
            float middle = sim.youth.RaiseOdds(parent, "ask");
            sim.Player.education.exams.Add(9.5f);
            Assert.Greater(sim.youth.RaiseOdds(parent, "ask"), middle);
            sim.state.youth.trust = 20;
            Assert.Greater(sim.youth.RaiseOdds(parent, "ask"), middle + 0.1f);
            // Grounded: a flat no, and the cooldown does not start.
            WellOff(sim);
            sim.youth.Ground(3);
            var res = sim.youth.AskRaise(parent, "ask", 0f);
            StringAssert.Contains("castigo", res.message);
            Assert.AreEqual(1f, sim.youth.AllowanceFactor);
        }

        [Test]
        public void InsistingDuringTheCooldownAnnoysTheParent()
        {
            var sim = Kid(8);
            WellOff(sim);
            var parent = Parents(sim)[0];
            sim.youth.AskRaise(parent, "ask", 0.999f);
            Assert.IsTrue(sim.youth.InRaiseCooldown);
            float affinity = sim.Player.GetRelationship(parent.id).affinity;
            float grudge = sim.bonds.Grudge(parent);
            int memories = parent.mind != null ? parent.mind.memories.Count : 0;
            sim.youth.AskRaise(parent, "ask", 0f);   // asking again at once is never granted
            Assert.AreEqual(1f, sim.youth.AllowanceFactor);
            Assert.Less(sim.Player.GetRelationship(parent.id).affinity, affinity);
            Assert.Greater(sim.bonds.Grudge(parent), grudge, "it feeds the existing grudge system");
            Assert.Greater(parent.mind.memories.Count, memories);
            Assert.Less(parent.mind.memories.Last().impact, 0);
            // A season later the parent listens again.
            sim.time.Advance(YouthSystem.RaiseCooldownDays * GameCalendar.MinutesPerDay);
            Assert.IsFalse(sim.youth.InRaiseCooldown);
        }

        [Test]
        public void TheParentMenuOffersTheWaysToAsk()
        {
            var sim = Kid(8);
            var parent = Parents(sim)[0];
            var options = sim.interactions.GetOptions(InteractionTarget.Npc(parent.id));
            var raise = options.Find(o => o.id == "raise_allowance");
            Assert.IsNotNull(raise, "ask for a raise is on the menu of a parent");
            Assert.IsTrue(raise.enabled);
            var ways = raise.children();
            CollectionAssert.AreEquivalent(new[] { "raise_ask", "raise_grades", "raise_chores" }, ways.Select(w => w.id).ToArray());
            Assert.IsNull(options.Find(o => o.id == "ground_apology"), "no apology to make while free");
            sim.youth.Ground(4);
            options = sim.interactions.GetOptions(InteractionTarget.Npc(parent.id));
            Assert.IsNotNull(options.Find(o => o.id == "ground_apology"));
            // Not a parent: nothing about allowances.
            var other = Classmates(sim, 1)[0];
            Assert.IsNull(sim.interactions.GetOptions(InteractionTarget.Npc(other.id)).Find(o => o.id == "raise_allowance"));
        }

        // ------------------------------------------------------------------ 2. grounding

        [Test]
        public void GroundingBlocksTheAllowanceAndOutsideLeisureButNotSchoolOrChores()
        {
            var sim = Kid(9);
            WellOff(sim);
            var outing = Outing(sim, out string place);
            string home = sim.housing.PlayerHome;
            Assert.IsFalse(sim.youth.BlocksActivity(outing, place, out _), "free to go out");
            double paid = Allowance(sim);
            sim.youth.Ground(5, "teste");
            Assert.IsTrue(sim.youth.Grounded);
            Assert.AreEqual(5, sim.youth.GroundedDaysLeft);
            Assert.IsTrue(sim.youth.BlocksActivity(outing, place, out string why));
            StringAssert.Contains("castigo", why);
            Assert.IsFalse(sim.activities.CanPerform(outing, out string reason, place));
            StringAssert.Contains("castigo", reason);
            Assert.IsTrue(sim.activities.CanPerform(outing, out _, place, true), "only the grounding is in the way");
            // Home, school, chores and the routine stay as they are.
            Assert.IsFalse(sim.youth.BlocksActivity(outing, home, out _));
            Assert.IsFalse(sim.youth.BlocksActivity(outing, SchoolPlace(sim), out _));
            Assert.IsFalse(sim.youth.BlocksActivity(Chore(sim), place, out _), "a chore is not leisure");
            Assert.IsFalse(sim.youth.BlocksActivity(outing, null, out _));
            // The option is shown with the reason, and a way to sneak out.
            var park = sim.interactions.GetOptions(InteractionTarget.Place(place)).Find(o => o.id == "act:" + outing.id);
            Assert.IsNotNull(park);
            StringAssert.Contains("castigo", park.detail);
            Assert.IsNotNull(park.children, "sneaking out is an explicit choice");
            Assert.AreEqual("sneak:" + outing.id, park.children()[0].id);
            // The allowance is not paid.
            Assert.AreEqual(0, Allowance(sim), 0.001);
            Assert.Greater(paid, 0);
            // A week of life while grounded goes on without trouble.
            TestSupport.LiveDays(sim, 6);
        }

        [Test]
        public void SchoolClassIsStillAttendedWhileGrounded()
        {
            var sim = Kid(9);
            sim.youth.Ground(14);
            var school = sim.content.placeList.Find(p => p.type == "school");
            Assert.IsNotNull(school);
            // Go to the next weekday morning and attend by hand.
            long target = (sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60;
            while (!sim.education.IsSchoolDay(GameCalendar.DayIndex(target))) target += GameCalendar.MinutesPerDay;
            sim.time.Advance((int)(target - sim.Now));
            Assert.IsTrue(sim.youth.Grounded);
            Assert.IsTrue(sim.education.CanAttendNow(out _));
            var res = sim.education.AttendNow();
            Assert.IsTrue(res.success, res.message);
        }

        [Test]
        public void GroundingTurnsDownInvitationsAndLetsTheChildStayHomeOrSneakOut()
        {
            var sim = Kid(9);
            var friends = Classmates(sim, 6);
            foreach (var f in friends) Befriend(sim, f);
            sim.youth.Ground(6);
            Invitation inv = null;
            foreach (var f in friends) { inv = sim.initiative.Propose(f, sim.Today, InviteKind.Outing); if (inv != null) break; }
            Assert.IsNotNull(inv, "a friend proposes something");
            // The arrival of the invitation raises the choice: stay home or sneak out.
            Assert.IsTrue(sim.events.HasPending);
            Assert.AreEqual("Convite proibido", sim.events.GetPending().title);
            Assert.AreEqual(2, sim.events.GetPending().choices.Count);
            sim.events.Resolve(0);
            Assert.AreEqual(InviteStatus.Declined, inv.status, "staying home turns it down");
            Assert.IsTrue(sim.state.phone.messages.Exists(m => m.text.Contains("castigo")), "the friend is told");
            // Asking the friend out is refused too.
            var friend = sim.GetCharacter(inv.npcId);
            StringAssert.Contains("castigo", sim.initiative.InviteBlock(friend));
        }

        [Test]
        public void AnInvitationAlreadyAgreedIsCalledOffWhenTheGroundingBegins()
        {
            var sim = Kid(9);
            var friends = Classmates(sim, 6);
            foreach (var f in friends) Befriend(sim, f);
            Invitation inv = null;
            foreach (var f in friends) { inv = sim.initiative.Propose(f, sim.Today, InviteKind.Outing); if (inv != null) break; }
            Assert.IsNotNull(inv);
            Assert.AreEqual(InviteStatus.Pending, inv.status);
            sim.youth.Ground(4);
            Assert.AreEqual(InviteStatus.Declined, inv.status);
            Assert.IsFalse(sim.initiative.Accept(inv).success);
        }

        [Test]
        public void SneakingOutForAnInvitationEitherWorksOrIsCaught()
        {
            int sneaked = 0, caught = 0;
            for (long seed = 1; seed <= 12 && (sneaked == 0 || caught == 0); seed++)
            {
                var sim = Kid(9, seed);
                SetParents(sim, 0.5f, 0.6f, 60);
                var friends = Classmates(sim, 6);
                foreach (var f in friends) Befriend(sim, f);
                sim.youth.Ground(6);
                Invitation inv = null;
                foreach (var f in friends) { inv = sim.initiative.Propose(f, sim.Today, InviteKind.Outing); if (inv != null) break; }
                if (inv == null || !sim.events.HasPending) continue;
                long until = sim.state.youth.groundedUntil;
                sim.events.Resolve(1);
                if (inv.status == InviteStatus.Accepted)
                {
                    sneaked++;
                    Assert.IsTrue(inv.sneaking);
                    Assert.AreEqual(until, sim.state.youth.groundedUntil, "nobody noticed");
                }
                else
                {
                    caught++;
                    Assert.AreEqual(InviteStatus.Declined, inv.status);
                    Assert.Greater(sim.state.youth.groundedUntil, until, "caught: the grounding grew");
                    Assert.AreEqual(1, sim.state.youth.timesCaught);
                }
            }
            Assert.Greater(sneaked, 0, "sneaking out can work");
            Assert.Greater(caught, 0, "and can be caught");
        }

        [Test]
        public void ChoresAndApologiesShortenTheGrounding()
        {
            var sim = Kid(9);
            SetParents(sim, 0.9f, 0.5f, 70);
            sim.youth.Ground(8);
            Assert.AreEqual(8, sim.youth.GroundedDaysLeft);
            DoChores(sim, 1);
            Assert.AreEqual(7, sim.youth.GroundedDaysLeft, "a real chore takes a day off");
            Assert.AreEqual(1, sim.state.youth.choresDone);
            DoChores(sim, 5);
            Assert.AreEqual(6, sim.youth.GroundedDaysLeft, "at most two a day count");
            var parent = Parents(sim)[0];
            var failed = sim.youth.ApologizeGrounded(parent, 0.999f);
            Assert.AreEqual(6, sim.youth.GroundedDaysLeft);
            StringAssert.Contains("castigo", failed.message);
            Assert.IsFalse(sim.youth.CanApologize(parent, out _), "a pause before trying again");
            sim.time.Advance(3 * GameCalendar.MinutesPerDay);
            Assert.IsTrue(sim.youth.CanApologize(parent, out _));
            Assert.Less(sim.youth.GroundedDaysLeft, 6, "time passes too");
            int left = sim.youth.GroundedDaysLeft;
            sim.youth.ApologizeGrounded(parent, 0f);
            Assert.Less(sim.youth.GroundedDaysLeft, left);
            // Longer than the limit is cut.
            sim.youth.Ground(100);
            Assert.LessOrEqual(sim.youth.GroundedDaysLeft, YouthSystem.MaxGroundDays);
        }

        [Test]
        public void SneakingOutOfTheHouseCanBeCaughtAndTheParentRemembers()
        {
            var sim = Kid(9);
            SetParents(sim, 0.5f, 0.9f, 60);
            var strict = sim.youth.SneakRisk();
            SetParents(sim, 0.5f, 0.1f, 60);
            Assert.Greater(strict, sim.youth.SneakRisk() + 0.3f, "strict parents are harder to fool");
            SetParents(sim, 0.5f, 0.9f, 60);
            sim.youth.Ground(3);
            long until = sim.state.youth.groundedUntil;
            Assert.IsTrue(sim.youth.Sneak(0f), "caught");
            Assert.Greater(sim.state.youth.groundedUntil, until);
            Assert.AreEqual(1, sim.state.youth.timesCaught);
            var memory = Parents(sim).Select(p => p.mind?.memories.LastOrDefault()).Where(m => m != null).OrderBy(m => m.impact).First();
            Assert.Less(memory.impact, 0);
            StringAssert.Contains("escondido", memory.text);
            until = sim.state.youth.groundedUntil;
            Assert.IsFalse(sim.youth.Sneak(0.999f), "not caught");
            Assert.AreEqual(until, sim.state.youth.groundedUntil);

            // By the menu of an outing.
            var outing = Outing(sim, out string place);
            Assert.IsTrue(sim.youth.CanSneak(outing, place));
            var caught = sim.youth.SneakOut(outing, place, 0f);
            Assert.IsFalse(caught.success);
            var free = sim.youth.SneakOut(outing, place, 0.999f);
            Assert.IsTrue(free.success, free.message);
            StringAssert.Contains("escapou", free.message);
        }

        [Test]
        public void TheReportCardGroundsWhenTheGradesAreBadAndTheParentIsDemanding()
        {
            var strict = Kid(9);
            SetParents(strict, 0.5f, 0.9f, 60);
            strict.youth.OnReportCard(3f, false);
            Assert.IsTrue(strict.youth.Grounded);
            Assert.GreaterOrEqual(strict.youth.GroundedDaysLeft, 4);

            var lenient = Kid(9);
            SetParents(lenient, 0.5f, 0.2f, 60);
            lenient.youth.OnReportCard(3f, false);
            Assert.IsFalse(lenient.youth.Grounded);

            var good = Kid(9);
            SetParents(good, 0.5f, 0.95f, 60);
            good.youth.OnReportCard(8f, true);
            Assert.IsFalse(good.youth.Grounded);
        }

        [Test]
        public void ContentCanGroundAndAsksIfGrounded()
        {
            Assert.Contains("ground", Effects.Known);
            Assert.Contains("popularity", Effects.Known);
            foreach (var c in new[] { "grounded", "popularityAbove", "popularityBelow", "crowd" }) Assert.Contains(c, Conditions.Known);
            var sim = Kid(9);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "ground", value = 5 } }, null);
            Assert.AreEqual(5, sim.youth.GroundedDaysLeft);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "grounded", value = 1 }));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "grounded", value = 0 }));
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "ground", value = -2 } }, null);
            Assert.AreEqual(3, sim.youth.GroundedDaysLeft);
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "ground", value = -9 } }, null);
            Assert.IsFalse(sim.youth.Grounded);
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "grounded", value = 1 }));
            // Existing youth events where the parents find out ground the child.
            var content = TestSupport.Content();
            foreach (var id in new[] { "y_f_pais_descobrem", "y_castigo", "y_matar_aula", "y_festa_alcool", "y_f_cola_descoberta" })
            {
                bool grounds = content.events[id].choices.Any(c => c.effects.Concat(c.outcomes.SelectMany(o => o.effects)).Any(e => e.type == "ground" && e.value > 0));
                Assert.IsTrue(grounds, id + " grounds the child");
            }
        }

        [Test]
        public void GroundingDoesNotApplyToAdultsOrToThoseWhoLeftHome()
        {
            var sim = Kid(8);
            TestSupport.LiveUntilAge(sim, 18);
            Assert.AreEqual(0, sim.youth.GroundedDaysLeft);
            sim.youth.Ground(5);
            Assert.IsFalse(sim.youth.Grounded);
            Assert.IsFalse(sim.youth.Active);
        }

        // ------------------------------------------------------------------ 3. popularity and the crowd

        [Test]
        public void PopularityMovesEveryWeekWithWhoThePlayerIsAndWhoTheirFriendsAre()
        {
            var shining = Kid(10);
            shining.Player.attr.charisma = 90; shining.Player.attr.fitness = 80; shining.Player.attr.communication = 70;
            foreach (var c in Classmates(shining, 5)) Befriend(shining, c, 75);
            float start = shining.youth.Popularity;
            for (int i = 0; i < 8; i++) shining.youth.WeekTick(shining.Today + 7 * (i + 1));
            Assert.Greater(shining.youth.Popularity, start + 15f);

            var shy = Kid(10);
            shy.Player.attr.charisma = 5; shy.Player.attr.fitness = 10; shy.Player.attr.communication = 5;
            foreach (var r in shy.Player.relationships) if (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) { r.kind = RelationKind.Acquaintance; r.affinity = 20; }   // and nobody to sit with
            for (int i = 0; i < 8; i++) shy.youth.WeekTick(shy.Today + 7 * (i + 1));
            Assert.Less(shy.youth.Popularity, start - 10f);
            Assert.GreaterOrEqual(shy.youth.Popularity, 0);
            Assert.LessOrEqual(shining.youth.Popularity, 100);

            // A rival classmate drags it down for as long as the rivalry lasts.
            var withRival = Kid(10);
            withRival.Player.attr.charisma = 60;
            var mates = Classmates(withRival, 2);
            var plain = Kid(10);
            plain.Player.attr.charisma = 60;
            for (int i = 0; i < 6; i++) { plain.youth.WeekTick(plain.Today + 7 * (i + 1)); }
            foreach (var m in mates) { var r = withRival.relationships.Ensure(m); r.kind = RelationKind.Rival; r.affinity = 3; }
            for (int i = 0; i < 6; i++) { withRival.youth.WeekTick(withRival.Today + 7 * (i + 1)); }
            Assert.Less(withRival.youth.Popularity, plain.youth.Popularity - 5f, "the rivals pull it down");
            Assert.AreEqual(2, withRival.youth.ClassmateRivals());
        }

        [Test]
        public void ContentMovesPopularityAndAsksAboutIt()
        {
            var sim = Kid(10);
            float before = sim.youth.Popularity;
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "popularity", value = 12 } }, null);
            Assert.AreEqual(before + 12, sim.youth.Popularity, 0.01f);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "popularityAbove", value = before + 5 }));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "popularityBelow", value = before + 5 }));
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "popularity", value = -200 } }, null);
            Assert.AreEqual(0, sim.youth.Popularity);
            // The bullying events weigh popularity: the invisible kid is more exposed.
            var content = TestSupport.Content();
            Assert.AreEqual("youth.popularity", content.events["bullying"].weightKey);
            Assert.IsTrue(content.events["bullying"].weightInvert);
            Assert.AreEqual("youth.popularity", content.events["y_grupo_convite"].weightKey);
        }

        [Test]
        public void PopularKidsGetMoreInvitationsFromClassmates()
        {
            int Invites(float popularity)
            {
                var sim = Kid(10, 11);
                var mates = Classmates(sim, 5);
                foreach (var m in mates) { Befriend(sim, m, 70); m.needs.happiness = 70; }
                int count = 0;
                for (int k = 0; k < 120; k++)
                {
                    sim.state.youth.popularity = popularity;
                    foreach (var o in sim.initiative.Open()) o.status = InviteStatus.Declined;
                    foreach (var m in mates) sim.relationships.Ensure(m).lastDay = sim.Today + 99 + k;
                    // Everything open was declined above: what is open after the morning is what the morning brought
                    // (the length of the whole list also shrinks when old invitations are cleared away).
                    sim.initiative.DayStart(sim.Today + 100 + k);
                    count += sim.initiative.Open().Count;
                }
                return count;
            }
            var sim0 = Kid(10);
            var mate = Classmates(sim0, 1)[0];
            sim0.state.youth.popularity = 95;
            float high = sim0.youth.InviteFactor(mate);
            sim0.state.youth.popularity = 5;
            float low = sim0.youth.InviteFactor(mate);
            Assert.Greater(high, 1.3f);
            Assert.Less(low, 0.7f);
            int popular = Invites(95), unpopular = Invites(5);
            Assert.Greater(popular, unpopular, "popular " + popular + " vs unpopular " + unpopular);
        }

        [Test]
        public void TheCrowdIsDerivedFromWhatThePlayerActuallyDoes()
        {
            var sim = Kid(10);
            sim.state.youth.group = ""; sim.state.youth.crowd.Clear();
            sim.Player.attr.fitness = 85;
            Assert.IsTrue(sim.youth.Join(sim.content.clubs["futebol"]).success);
            for (int i = 0; i < 4; i++) sim.youth.WeekTick(sim.Today + 7 * (i + 1));
            Assert.AreEqual("atletas", sim.youth.Group);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "crowd", key = "atletas", value = 1 }));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "crowd", key = "artistas", value = 1 }));

            // Troublemakers end up with the rebels: low discipline, time grounded, marks.
            var rebel = Kid(12);
            rebel.Player.attr.discipline = 8;
            rebel.events.SetMark("y_gazeteiro");
            rebel.events.SetMark("y_festeiro_cedo");
            rebel.state.youth.timesCaught = 2;
            for (int i = 0; i < 5; i++) { rebel.state.youth.weekGroundedDays = 6; rebel.youth.WeekTick(rebel.Today + 7 * (i + 1)); }
            Assert.AreEqual("rebeldes", rebel.youth.Group);
        }

        [Test]
        public void TheCrowdGivesASmallSeasonalNudge()
        {
            var sim = Kid(10);
            sim.Player.attr.creativity = 80;
            sim.youth.Join(sim.content.clubs["teatro"]);
            for (int i = 0; i < 3; i++) sim.youth.WeekTick(sim.Today + 7 * (i + 1));
            Assert.AreEqual("artistas", sim.youth.Group);
            float c = sim.Player.attr.creativity;
            sim.youth.WeekTick(sim.Today + 70);
            Assert.Greater(sim.Player.attr.creativity, c);
            Assert.Less(sim.Player.attr.creativity - c, 1.5f, "small");
        }

        // ------------------------------------------------------------------ 4. clubs and finales

        [Test]
        public void ClubsFileIsValid()
        {
            var content = TestSupport.Content();
            Assert.Contains("clubs", ContentDatabase.Files);
            Assert.GreaterOrEqual(content.clubList.Count, 8);
            foreach (var id in new[] { "futebol", "basquete", "natacao", "banda", "teatro", "xadrez", "ciencias", "debate", "voluntariado" })
                Assert.IsTrue(content.clubs.ContainsKey(id), id);
            var finales = new HashSet<string>();
            foreach (var c in content.clubList)
            {
                Assert.IsNotEmpty(c.name, c.id);
                Assert.IsNotEmpty(c.desc, c.id);
                Assert.LessOrEqual(c.minAge, c.maxAge, c.id);
                Assert.GreaterOrEqual(c.minAge, 6, c.id);
                Assert.LessOrEqual(c.maxAge, 17, c.id);
                Assert.Greater(c.trains.Count, 0, c.id);
                foreach (var kv in c.trains)
                {
                    Assert.Greater(kv.Value, 0, c.id);
                    Assert.IsTrue(Array.IndexOf(Attributes.Keys, kv.Key) >= 0 || content.skillNames.ContainsKey(kv.Key), c.id + " trains " + kv.Key);
                }
                Assert.That(c.sessions, Is.InRange(1, 5), c.id);
                Assert.GreaterOrEqual(c.energy, 0, c.id);
                Assert.IsTrue(c.crowd == "" || Array.IndexOf(YouthSystem.Crowds, c.crowd) >= 0, c.id);
                Assert.Contains(c.finale, new[] { "match", "recital", "olympiad", "none" }, c.id);
                finales.Add(c.finale);
                if (c.finale != "none")
                {
                    Assert.IsNotEmpty(c.finaleName, c.id);
                    Assert.IsTrue(Array.IndexOf(Attributes.Keys, c.finaleKey) >= 0 || content.skillNames.ContainsKey(c.finaleKey), c.id + " finale key");
                }
                foreach (var m in new[] { c.joinMark, c.winMark }) Assert.IsTrue(m == "" || content.marks.ContainsKey(m), c.id + " mark " + m);
            }
            CollectionAssert.IsSupersetOf(finales, new[] { "match", "recital", "olympiad", "none" });
            // A bad file is rejected when the content loads.
            string root = TestSupport.ContentDir();
            Assert.Throws<FormatException>(() => ContentDatabase.Load(name => name == "clubs"
                ? "{\"clubs\":[{\"id\":\"x\",\"name\":\"X\",\"trains\":{\"nada\":1},\"finale\":\"none\"}]}"
                : System.IO.File.ReadAllText(System.IO.Path.Combine(root, name + ".json"))));
        }

        [Test]
        public void ClubsAreJoinedAndLeftAtTheSchoolWithAtMostTwo()
        {
            var sim = Kid(12);
            var options = sim.interactions.GetOptions(InteractionTarget.Place(SchoolPlace(sim)));
            var clubs = options.Find(o => o.id == "clubs");
            Assert.IsNotNull(clubs, "clubs are an option at the school");
            var list = clubs.children();
            Assert.IsTrue(list.Exists(o => o.id == "club_join:futebol" && o.enabled));
            Assert.IsTrue(list.Find(o => o.id == "club_join:futebol").execute().success);
            Assert.IsTrue(sim.events.HasMark("y_atleta"), "joining a team earns the athlete mark");
            Assert.IsTrue(sim.youth.Join(sim.content.clubs["xadrez"]).success);
            Assert.IsFalse(sim.youth.Join(sim.content.clubs["banda"]).success, "two at most");
            Assert.IsFalse(sim.youth.CanJoin(sim.content.clubs["banda"], out string why));
            StringAssert.Contains("No máximo", why);
            list = sim.interactions.GetOptions(InteractionTarget.Place(SchoolPlace(sim))).Find(o => o.id == "clubs").children();
            Assert.IsTrue(list.Exists(o => o.id == "club_leave:futebol"));
            Assert.IsTrue(list.Find(o => o.id == "club_leave:futebol").execute().success);
            Assert.AreEqual(1, sim.youth.Memberships.Count);
            Assert.IsTrue(sim.youth.Join(sim.content.clubs["banda"]).success);
            // Too young for debate (12+): the player is 12, a ten year old is not.
            var small = Kid(8);
            Assert.IsFalse(small.youth.CanJoin(small.content.clubs["debate"], out string young));
            StringAssert.Contains("A partir de", young);
        }

        [Test]
        public void JoiningAClubTrainsOverTheWeeksAndCostsEnergy()
        {
            var with = Kid(9, 3);
            var without = Kid(9, 3);
            Assert.IsTrue(with.youth.Join(with.content.clubs["banda"]).success);
            float musicBefore = with.Player.Skill("musica");
            TestSupport.LiveDays(with, 21);
            TestSupport.LiveDays(without, 21);
            Assert.Greater(with.Player.Skill("musica"), without.Player.Skill("musica") + 0.5f, "trained over three weeks");
            Assert.Greater(with.Player.Skill("musica"), musicBefore);
            var m = with.youth.Memberships[0];
            Assert.GreaterOrEqual(m.weeks, 2);
            Assert.Greater(m.attended, 0.5f);
            Assert.AreEqual(0, without.youth.Memberships.Count);

            // The weekly tick scales with the school days actually attended.
            var sim = Kid(9, 3);
            sim.youth.Join(sim.content.clubs["xadrez"]);
            sim.state.youth.weekSchoolDays = 5; sim.state.youth.weekAttended = 5;
            float full = sim.Player.attr.intelligence;
            sim.youth.WeekTick(sim.Today + 7);
            float gainFull = sim.Player.attr.intelligence - full;
            var half = Kid(9, 3);
            half.youth.Join(half.content.clubs["xadrez"]);
            half.state.youth.weekSchoolDays = 5; half.state.youth.weekAttended = 0;
            float none = half.Player.attr.intelligence;
            half.youth.WeekTick(half.Today + 7);
            // Whatever else the week gives (the crowd the child runs with), the session is what makes the difference.
            float gainNone = half.Player.attr.intelligence - none;
            Assert.Greater(gainFull - gainNone, 0.1f);
            Assert.Less(gainNone, 0.06f, "no school, no session");
        }

        [Test]
        public void StrictParentsKeepAGroundedChildAwayFromTheClubButLenientOnesDoNot()
        {
            float Attended(float diligence)
            {
                var sim = Kid(9);
                SetParents(sim, 0.5f, diligence, 60);
                sim.youth.Join(sim.content.clubs["xadrez"]);
                sim.youth.Ground(10);
                sim.state.youth.weekSchoolDays = 5; sim.state.youth.weekAttended = 5;
                sim.youth.WeekTick(sim.Today + 7);
                return sim.youth.Memberships[0].attended;
            }
            Assert.AreEqual(0f, Attended(0.9f), 0.001f);
            Assert.AreEqual(1f, Attended(0.2f), 0.001f);
        }

        /// <summary>Lives day by day from the start of a year up to the closing of the school year, answering decisions with the first choice.</summary>
        static void LiveThroughTheFinale(Simulation sim, Action<Simulation> morning)
        {
            int guard = 0;
            // The finale is on the Friday of Inverno (day 5 of season 4); the loop ends the morning after it.
            while (guard++ < 60)
            {
                long today = sim.Today;
                bool past = GameCalendar.SeasonOf(today) == 4 && GameCalendar.DayOfSeason(today) >= 6;
                if (past) break;
                TestSupport.LiveDays(sim, 1, morning);
            }
        }

        static void ToStartOfYear(Simulation sim)
        {
            int guard = 0;
            while (GameCalendar.SeasonOf(sim.Today) != 1 || GameCalendar.DayOfSeason(sim.Today) != 1)
            {
                TestSupport.LiveDays(sim, 1);
                Assert.Less(guard++, 40);
            }
        }

        [Test]
        public void TheFinaleOfASportsClubGivesFamilyPrideThePopularityAndTheMark()
        {
            var sim = Kid(9, 8);
            ToStartOfYear(sim);
            sim.youth.Join(sim.content.clubs["futebol"]);
            LiveThroughTheFinale(sim, s =>
            {
                s.Player.attr.fitness = 100;   // the strongest player of the school
                s.Player.needs.energy = Math.Max(s.Player.needs.energy, 60);
            });
            Assert.IsTrue(sim.events.HasMark("y_campeao"), "the title earns the champion mark");
            Assert.AreEqual(1, sim.youth.Memberships[0].wins);
            Assert.IsTrue(sim.state.log.Exists(l => l.text.Contains("Campeonato escolar de futebol") && l.text.Contains("venceu")), "the finale is told in the log");
            Assert.AreEqual(0, sim.youth.Memberships[0].weeks, "the year's counters start over");
            Assert.Greater(sim.youth.Popularity, 40f, "winning is popular");
        }

        [Test]
        public void AnAcademicFinaleAddsALastingBonusToTheEntranceScore()
        {
            var sim = Kid(9, 9);
            ToStartOfYear(sim);
            sim.youth.Join(sim.content.clubs["xadrez"]);
            float before = sim.education.EntranceScore(sim.Player);
            LiveThroughTheFinale(sim, s => { s.Player.attr.intelligence = 100; s.Player.needs.energy = Math.Max(s.Player.needs.energy, 60); });
            Assert.IsTrue(sim.events.HasMark("y_estudioso"));
            Assert.GreaterOrEqual(sim.youth.EntranceBonus, 0.4f);
            sim.Player.attr.intelligence = 100;
            sim.state.youth.entranceBonus = 0;
            float without = sim.education.EntranceScore(sim.Player);
            sim.state.youth.entranceBonus = 0.4f;
            Assert.AreEqual(without + 0.4f, sim.education.EntranceScore(sim.Player), 0.001f);
            Assert.GreaterOrEqual(before, 0);
            // The bonus is saved and stays.
            var again = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(0.4f, again.youth.EntranceBonus, 0.001f);
        }

        [Test]
        public void TheFinaleIsAsksForADecisionAndTheChoiceMatters()
        {
            var sim = Kid(9, 10);
            ToStartOfYear(sim);
            sim.youth.Join(sim.content.clubs["natacao"]);
            bool asked = false;
            int guard = 0;
            // Live up to the days before the final, answering every other decision but the club's own.
            while (!asked && guard++ < 80)
            {
                sim.routine.RunUntil((sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60);
                if (!sim.events.HasPending) continue;
                if (sim.events.GetPending().title == "A final está chegando") asked = true; else sim.events.Resolve(0);
            }
            Assert.IsTrue(asked, "the club asks for a decision before the final");
            Assert.AreEqual(4, GameCalendar.SeasonOf(sim.Today), "in the last season of the year");
            Assert.That(GameCalendar.DayOfSeason(sim.Today), Is.InRange(3, 5));
            Assert.AreEqual(3, sim.events.GetPending().choices.Count);
            sim.events.Resolve(0);
            Assert.AreEqual(0.12f, sim.state.youth.finaleEdge["natacao"], 0.001f);
            // A better edge makes a better strength.
            var m = sim.youth.Memberships[0];
            m.weeks = 4; m.attended = 4;
            float trained = sim.youth.FinaleStrength(m, sim.content.clubs["natacao"], 0);
            sim.state.youth.finaleEdge.Clear();
            Assert.Greater(trained, sim.youth.FinaleStrength(m, sim.content.clubs["natacao"], 0));
        }

        // ------------------------------------------------------------------ 5. upbringing

        [Test]
        public void TheUpbringingMovesTheTraitsALittleTowardsTheCloseParent()
        {
            var sim = Kid(12);
            var parents = Parents(sim);
            foreach (var p in parents) { p.personality.kindness = 0.95f; p.personality.diligence = 0.95f; p.personality.extroversion = 0.9f; p.personality.ambition = 0.9f; }
            var per = sim.Player.personality;
            per.kindness = 0.2f; per.diligence = 0.2f; per.extroversion = 0.3f; per.ambition = 0.3f;
            foreach (var p in parents) sim.Player.GetRelationship(p.id).affinity = 95;
            var before = new[] { per.extroversion, per.ambition, per.kindness, per.diligence };
            sim.state.youth.stageChores = 12;
            sim.youth.OnBirthday(12);
            var after = new[] { per.extroversion, per.ambition, per.kindness, per.diligence };
            for (int i = 0; i < 4; i++)
            {
                Assert.GreaterOrEqual(after[i], before[i], "traits " + i + " grew toward the loved parents");
                Assert.LessOrEqual(Math.Abs(after[i] - before[i]), 0.0401f, "a few hundredths at most");
                Assert.That(after[i], Is.InRange(0f, 1f));
            }
            Assert.Greater(after[3], before[3], "chores and a diligent parent make for diligence");
            var line = sim.state.log.Last(l => l.text.StartsWith("Sua criação deixou marcas"));
            StringAssert.Contains("dedicação", line.text);
            // It shows on the page of the life marks.
            var page = CharacterPages.Build(sim).items.First(i => i.title == "Marcas da vida").onTap();
            Assert.IsTrue(page.items.Any(i => i.title.Contains("Sua criação deixou marcas")), "upbringing is on the marks page");
            Assert.IsTrue(page.items.Any(i => i.title == "Dedicação"), "the traits are listed there");
        }

        [Test]
        public void ResentingAParentPushesTheChildAwayAndTroubledChildhoodsLeaveTheirMark()
        {
            var sim = Kid(12);
            var parents = Parents(sim);
            foreach (var p in parents) { p.personality.diligence = 0.95f; p.personality.kindness = 0.9f; }
            var per = sim.Player.personality;
            per.diligence = 0.6f; per.kindness = 0.6f; per.extroversion = 0.5f;
            foreach (var p in parents) sim.Player.GetRelationship(p.id).affinity = 2;
            sim.state.youth.stageGroundedDays = 15;
            sim.state.youth.popularity = 10;
            float d = per.diligence, k = per.kindness, e = per.extroversion;
            sim.youth.OnBirthday(12);
            Assert.Less(per.diligence, d, "away from a resented parent, and grounded often");
            Assert.Less(per.kindness, k);
            Assert.Less(per.extroversion, e, "an invisible child");
            Assert.GreaterOrEqual(per.diligence, d - 0.0401f);
            Assert.AreEqual(0, sim.state.youth.stageGroundedDays, "the next stage starts clean");
        }

        [Test]
        public void TheBirthdaysOfTwelveAndEighteenRunTheUpbringing()
        {
            var sim = Kid(8, 4);
            TestSupport.LiveUntilAge(sim, 13);
            Assert.GreaterOrEqual(sim.state.youth.upbringing.Count, 1, "the birthday of 12 left its note");
            StringAssert.StartsWith("Aos 12 anos", sim.state.youth.upbringing[0]);
            foreach (var t in Effects.Traits) Assert.That(Conditions.Trait(sim.Player, t), Is.InRange(0f, 100f));
            TestSupport.LiveUntilAge(sim, 18);
            Assert.GreaterOrEqual(sim.state.youth.upbringing.Count, 2);
            Assert.IsTrue(sim.state.youth.upbringing.Any(l => l.StartsWith("Aos 18 anos")));
        }

        // ------------------------------------------------------------------ pages and saves

        [Test]
        public void ThePlayerPageShowsAllowancePromisePopularityAndCrowd()
        {
            var sim = Kid(10);
            WellOff(sim);
            var parent = Parents(sim)[0];
            sim.youth.AskRaise(parent, "grades", 0f);
            sim.youth.Ground(3);
            sim.youth.Join(sim.content.clubs["banda"]);
            var page = CharacterPages.Build(sim);
            var titles = page.items.Select(i => i.title).ToList();
            CollectionAssert.IsSubsetOf(new[] { "Mesada", "Promessa", "Castigo", "Popularidade", "Turma", "Clube" }, titles);
            Assert.AreEqual("Banda da escola", page.items.First(i => i.title == "Clube").value);
            // An adult has none of it.
            var adult = Kid(8);
            TestSupport.LiveUntilAge(adult, 18);
            Assert.IsFalse(CharacterPages.Build(adult).items.Any(i => i.title == "Popularidade"));
        }

        [Test]
        public void EverythingSurvivesASaveAndLoad()
        {
            var sim = Kid(11, 12);
            WellOff(sim);
            var parent = Parents(sim)[0];
            sim.youth.AskRaise(parent, "chores", 0f);
            sim.youth.Ground(6, "teste");
            sim.youth.Join(sim.content.clubs["futebol"]);
            sim.youth.Join(sim.content.clubs["teatro"]);
            sim.state.youth.popularity = 63.5f;
            sim.state.youth.group = "atletas";
            sim.state.youth.entranceBonus = 0.4f;
            sim.state.youth.upbringing.Add("Aos 6 anos. Sua criação deixou marcas: nada.");
            sim.state.youth.finaleEdge["futebol"] = 0.12f;
            var again = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var a = sim.state.youth; var b = again.state.youth;
            Assert.AreEqual(a.allowanceFactor, b.allowanceFactor);
            Assert.AreEqual(a.groundedUntil, b.groundedUntil);
            Assert.AreEqual(a.promiseKind, b.promiseKind);
            Assert.AreEqual(a.promiseChoresBase, b.promiseChoresBase);
            Assert.AreEqual(63.5f, b.popularity);
            Assert.AreEqual("atletas", b.group);
            Assert.AreEqual(2, b.clubs.Count);
            Assert.AreEqual(0.4f, b.entranceBonus);
            Assert.AreEqual(0.12f, b.finaleEdge["futebol"]);
            Assert.AreEqual(a.upbringing[0], b.upbringing[0]);
            Assert.IsTrue(again.youth.Grounded);
            Assert.AreEqual(sim.youth.AllowanceNow(11), again.youth.AllowanceNow(11), 0.0001);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(again));
            // A loaded game goes on exactly like the original.
            TestSupport.LiveDays(sim, 40);
            TestSupport.LiveDays(again, 40);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(again));
        }

        [Test]
        public void AnOldSaveWithoutYouthStateLoadsWithSafeDefaults()
        {
            var sim = Kid(8);
            string json = SaveSerializer.ToJson(sim);
            var state = SaveSerializer.FromJson(json);
            state.youth = new YouthState();
            var loaded = Simulation.FromState(sim.content, state);
            Assert.AreEqual(1f, loaded.youth.AllowanceFactor);
            Assert.IsFalse(loaded.youth.Grounded);
            Assert.AreEqual(40f, loaded.youth.Popularity);
            TestSupport.LiveDays(loaded, 14);
        }
    }
}
