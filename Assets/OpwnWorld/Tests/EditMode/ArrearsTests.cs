using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class ArrearsTests
    {
        [Test] public void OverdueRentSurvivesMovingAndReturnsToAgencyOnce()
        {
            var sim=TestSupport.NewGame();
            var h=sim.state.households.Find(f=>f.rent>0 && f.memberIds.Count>0 && !f.memberIds.Contains(sim.Player.id));
            sim.GetAccount(h.accountId).balance=0;
            double rent=sim.economy.RentOf(h);
            sim.economy.HouseholdBills(sim.Today);
            Assert.AreEqual(rent,h.rentArrears,.01);
            string account=h.accountId;
            sim=Simulation.FromState(sim.content,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            h=sim.state.households.Find(f=>f.accountId==account);
            h.rent=0;
            foreach(var other in sim.state.households)
                if(other!=h) { other.rent=0;other.debt=other.rentArrears=other.condoArrears=0; }
            var agency=sim.BusinessAt("imobiliaria");
            double before=agency.weekRevenue;
            sim.GetAccount(account).balance=100000;
            double total=sim.economy.TotalMoney();
            sim.economy.HouseholdBills(sim.Today);
            Assert.AreEqual(0,h.rentArrears,.01);
            Assert.AreEqual(0,h.debt,.01);
            sim.economy.HouseholdBills(sim.Today);
            Assert.AreEqual(rent,agency.weekRevenue-before,.01);
            Assert.AreEqual(total,sim.economy.TotalMoney(),.1);
        }
    }
}
