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

        [Test]
        public void ABusinessCanAffordTheCareersOfItsOwnStaff()
        {
            // Every private kind of business, fully staffed by people at the top of their professions, still pays
            // suppliers and wages out of its sales: experience brings in most of what it costs.
            var sim = TestSupport.NewGame(5);
            foreach (var type in sim.content.placeTypes.Values)
            {
                if (type.publicFunded || type.externalRevenue <= 0 || type.jobs.Count == 0) continue;
                double entry = 0, top = 0;
                foreach (var slot in type.jobs)
                {
                    var prof = sim.content.professions[slot.profession];
                    if (prof.selfEmployed) continue;
                    float best = 0;
                    foreach (var level in prof.levels) best = System.Math.Max(best, level.salary);
                    entry += prof.levels[0].salary * slot.slots;
                    top += best * slot.slots;
                }
                double sales = type.externalRevenue + (top - entry) * BusinessSystem.SeniorityReturn / (1.0 - type.supplyRatio);
                double left = sales * (1.0 - type.supplyRatio) - top;
                Assert.Greater(left, 0, type.id + ": sales " + type.externalRevenue + ", wages from " + entry + " to " + top);
            }
        }

        [Test]
        public void ExperiencedStaffBringInWhatTheyCost()
        {
            var sim = TestSupport.NewGame(5);
            TestSupport.LiveDays(sim, 14);
            BusinessState shop = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type != null && !type.publicFunded && b.employeeIds.Count > 0 && b.ownerId == "corp") { shop = b; break; }
            }
            Assert.IsNotNull(shop);
            var kind = sim.content.TypeOf(shop.placeId);
            double before = sim.business.SeniorityRevenue(shop, kind), wages = sim.business.WageBill(shop);
            foreach (var id in shop.employeeIds)
            {
                var c = sim.GetCharacter(id);
                c.job.level = sim.content.professions[c.job.professionId].levels.Count - 1;
            }
            double raise = sim.business.WageBill(shop) - wages, more = sim.business.SeniorityRevenue(shop, kind) - before;
            Assert.Greater(raise, 0);
            Assert.AreEqual(raise * BusinessSystem.SeniorityReturn, more * (1.0 - kind.supplyRatio), raise * 0.02 + 2);
        }
    }
}
