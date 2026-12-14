using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Old age and the long run: retirement of the player and renewal of the neighbourhood.</summary>
    [TestFixture]
    public class LateLifeTests
    {
        static void MakeOlder(Simulation sim, CharacterState c, int years) => c.birthDay -= (long)years * GameCalendar.DaysPerYear;

        [Test]
        public void ThePlayerCanRetireAtSixtyAndReceivesThePension()
        {
            var sim = TestSupport.NewGame();
            var p = sim.Player;
            Assert.IsFalse(sim.career.CanRetire(p), "a child cannot retire");

            MakeOlder(sim, p, 61 - sim.PlayerAge);
            var market = sim.BusinessAt("supermarket");
            var prof = sim.content.professions[sim.content.TypeOf("supermarket").jobs[0].profession];
            sim.career.Hire(p, market, prof, 0, false, false);
            Assert.IsTrue(sim.career.CanRetire(p));

            sim.career.Retire(p);
            Assert.IsTrue(p.retired);
            Assert.IsNull(p.job);
            Assert.IsFalse(market.employeeIds.Contains(p.id), "the seat is free again");
            Assert.IsFalse(sim.career.CanRetire(p), "already retired");

            double total = sim.economy.TotalMoney();
            double before = sim.AccountOf(p).balance;
            sim.economy.PublicTransfers(sim.Today);
            Assert.AreEqual(before + sim.economy.Wage(sim.content.economy.pension), sim.AccountOf(p).balance, 0.01, "the pension is paid by the treasury");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // Going back to work suspends the benefit.
            sim.career.Hire(p, market, prof, 0, false, false);
            Assert.IsFalse(p.retired);
        }

        [Test]
        public void AnEmployeeIsRetiredAtSeventyFiveOnTheMonthlyReview()
        {
            var sim = TestSupport.NewGame();
            var p = sim.Player;
            MakeOlder(sim, p, 76 - sim.PlayerAge);
            var market = sim.BusinessAt("supermarket");
            var prof = sim.content.professions[sim.content.TypeOf("supermarket").jobs[0].profession];
            sim.career.Hire(p, market, prof, 0, false, false);
            sim.career.MonthlyPayroll(sim.Today);
            Assert.IsTrue(p.retired);
            Assert.IsNull(p.job);
        }

        [Test]
        public void NewResidentsMoveInWhenTheCityShrinks()
        {
            var sim = TestSupport.NewGame();
            var p = sim.Player;
            int initial = sim.npcs.LivingCount();

            // Half of the people outside the player's home are gone.
            int removed = 0;
            foreach (var c in sim.state.characters)
            {
                if (c == p || c.householdId == p.householdId) continue;
                if (removed % 2 == 0) { c.alive = false; c.deathDay = sim.Today; if (c.job != null) sim.career.Quit(c); }
                removed++;
            }
            int after = sim.npcs.LivingCount();
            Assert.Less(after, initial);
            double total = sim.economy.TotalMoney();

            TestSupport.LiveDays(sim, 3 * GameCalendar.DaysPerYear);

            Assert.Greater(sim.npcs.LivingCount(), after, "newcomers replace part of the people who died");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "their savings come from the outside account, not from thin air");
            foreach (var h in sim.state.households)
                Assert.IsTrue(sim.content.places.ContainsKey(h.homePlaceId), "every household lives in a known place");
        }
    }
}
