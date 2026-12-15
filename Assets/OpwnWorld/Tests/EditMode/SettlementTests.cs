using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Every family home is lived in by two people or more and every business has somebody working there.</summary>
    public class SettlementTests
    {
        static bool IsFamilyHome(PlaceDef p) => p.type == "home" && !p.offMap && !p.rentable;

        /// <summary>People alive per home.</summary>
        static Dictionary<string, int> Residents(Simulation sim)
        {
            var perHome = new Dictionary<string, int>();
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c.homePlaceId == null) continue;
                perHome[c.homePlaceId] = (perHome.TryGetValue(c.homePlaceId, out int n) ? n : 0) + 1;
            }
            return perHome;
        }

        static List<string> HomesWithFewerThanTwo(Simulation sim)
        {
            var perHome = Residents(sim);
            var few = new List<string>();
            foreach (var p in sim.content.placeList)
                if (IsFamilyHome(p) && (!perHome.TryGetValue(p.id, out int n) || n < 2)) few.Add(p.id + " (" + (perHome.TryGetValue(p.id, out int k) ? k : 0) + ")");
            return few;
        }

        static List<string> BusinessesWithNobody(Simulation sim)
        {
            var empty = new List<string>();
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || type.jobs.Count == 0 || sim.world.DistrictOf(b.placeId) == null) continue;
                if (sim.business.Staff(b).Count == 0) empty.Add(b.placeId);
            }
            return empty;
        }

        [Test]
        public void EveryFamilyHomeStartsWithTwoPeopleOrMore()
        {
            foreach (int seed in new[] { 3, 42 })
            {
                var sim = TestSupport.NewGame(seed);
                var few = HomesWithFewerThanTwo(sim);
                Assert.IsEmpty(few, "seed " + seed + ": " + string.Join(", ", few));
            }
        }

        [Test]
        public void EveryBusinessStartsWithSomebodyWorkingThere()
        {
            foreach (int seed in new[] { 3, 42 })
            {
                var sim = TestSupport.NewGame(seed);
                var empty = BusinessesWithNobody(sim);
                Assert.IsEmpty(empty, "seed " + seed + ": " + string.Join(", ", empty));
            }
        }

        [Test]
        public void TheFoundersAreAWholeTown()
        {
            var sim = TestSupport.NewGame(42);
            int living = 0, children = 0, working = 0, old = 0, employed = 0;
            foreach (var c in sim.state.characters)
            {
                if (!c.alive) continue;
                living++;
                int age = c.AgeYears(sim.Today);
                if (age < 18) children++; else if (age >= 65) old++; else working++;
                if (c.job != null) employed++;
                if (c != sim.Player && age >= 65 && c.job == null) Assert.IsTrue(c.retired, c.FullName + " is " + age + " and has no pension");
            }
            Assert.Greater(living, 500);
            Assert.LessOrEqual(living, NpcSystem.MaxPopulation);
            Assert.Greater(children, living / 8, "children");
            Assert.Greater(old, living / 12, "pensioners");
            Assert.Greater(working, living / 2, "people of working age");
            Assert.Greater(employed, working * 0.8, "most of them have a job");
        }

        [Test]
        public void ChildrenOfTheFoundersAreYoungerThanTheirParents()
        {
            var sim = TestSupport.NewGame(42);
            foreach (var c in sim.state.characters)
            {
                foreach (var r in c.relationships)
                {
                    if (r.kind != RelationKind.Mother && r.kind != RelationKind.Father) continue;
                    var parent = sim.GetCharacter(r.otherId);
                    if (parent == null) continue;
                    Assert.GreaterOrEqual(parent.AgeYears(sim.Today) - c.AgeYears(sim.Today), 16, parent.FullName + " and " + c.FullName);
                }
            }
        }

        [Test]
        public void HomesAndBusinessesStayPeopledOverTheDecades()
        {
            var sim = TestSupport.NewGame(42);
            int start = sim.npcs.LivingCount();
            foreach (int age in new[] { sim.PlayerAge + 10, sim.PlayerAge + 25, sim.PlayerAge + 40 })
            {
                TestSupport.LiveUntilAge(sim, age);
                if (sim.state.meta.gameOver) break;
                // The weekly round has just run when a season starts; in between a death can leave a gap for a few days.
                while (GameCalendar.DayOfSeason(sim.Today) != 1) TestSupport.LiveDays(sim, 1);
                var few = HomesWithFewerThanTwo(sim);
                var empty = BusinessesWithNobody(sim);
                Assert.LessOrEqual(few.Count, 3, "age " + age + ", homes: " + string.Join(", ", few));
                Assert.LessOrEqual(empty.Count, 3, "age " + age + ", businesses: " + string.Join(", ", empty));

                int living = 0, children = 0, working = 0;
                foreach (var c in sim.state.characters)
                {
                    if (!c.alive) continue;
                    living++;
                    int a = c.AgeYears(sim.Today);
                    if (a < 18) children++; else if (a < 65) working++;
                }
                Assert.Greater(living, start * 0.8, "age " + age + ": the town emptied");
                Assert.Less(living, start * 1.3, "age " + age + ": the town overflowed");
                Assert.Greater(children, living / 12, "age " + age + ": no children left");
                Assert.Greater(working, living * 0.45, "age " + age + ": nobody of working age");
            }
        }

        [Test]
        public void TheLongDeadKeepOnlyNameAndFamily()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, sim.PlayerAge + 12);
            int checkedPeople = 0;
            foreach (var c in sim.state.characters)
            {
                if (c.alive || c == sim.Player || c.deathDay > sim.Today - 3 * GameCalendar.DaysPerYear) continue;
                if (sim.Player.GetRelationship(c.id) != null || c.householdId == sim.Player.householdId) continue;
                checkedPeople++;
                Assert.IsNotEmpty(c.firstName);
                Assert.AreEqual(0, c.skills.Count, c.FullName);
                Assert.LessOrEqual(c.history.Count, 3, c.FullName);
                foreach (var r in c.relationships)
                    Assert.IsTrue(RelationshipSystem.IsFamily(r.kind) || r.kind == RelationKind.Spouse, c.FullName + ": " + r.kind);
            }
            Assert.Greater(checkedPeople, 5);
        }
    }
}
