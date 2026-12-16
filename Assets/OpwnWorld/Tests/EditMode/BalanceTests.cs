using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Rules that keep the economy in proportion over a whole life.</summary>
    [TestFixture]
    public class BalanceTests
    {
        [Test]
        public void WhoEarnsMorePaysALargerShareOfIncomeTax()
        {
            var sim = TestSupport.NewGame(5);
            var eco = sim.economy;
            Assert.AreEqual(0, eco.IncomeTax(eco.Wage(400)), "the lowest pay is free of income tax");
            double last = 0;
            foreach (double pay in new double[] { 700, 1200, 2000, 3500, 6000, 12000 })
            {
                double share = eco.IncomeTaxShare(eco.Wage(pay));
                Assert.Greater(share, last, "the share grows with the pay (" + pay + ")");
                last = share;
            }
            Assert.Less(last, 0.27, "and never reaches the top rate");
            // 6000 a week: 950 at 8%, 1500 at 14%, 2000 at 20% and 1000 at 27%.
            Assert.AreEqual(76 + 210 + 400 + 270, eco.IncomeTax(eco.Wage(6000)), 1.0);
        }

        [Test]
        public void TaxSlicesFollowTheWagesOverTheDecades()
        {
            var sim = TestSupport.NewGame(5);
            double before = sim.economy.IncomeTaxShare(sim.economy.Wage(4000));
            sim.state.economy.wageIndex *= 10;   // decades of inflation
            Assert.AreEqual(before, sim.economy.IncomeTaxShare(sim.economy.Wage(4000)), 0.002, "the same job pays the same share");
        }

        [Test]
        public void IncomeTaxLeavesThePayAndReachesTheTreasury()
        {
            var sim = TestSupport.NewGame(5);
            TestSupport.LiveUntilAge(sim, 19);
            double total = sim.economy.TotalMoney();
            double treasury = sim.economy.Treasury.balance;
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "taxes move money, they do not create or destroy it");
            Assert.AreNotEqual(treasury, sim.economy.Treasury.balance);
        }
    }
}
