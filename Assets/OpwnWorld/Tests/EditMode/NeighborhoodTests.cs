using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class NeighborhoodTests
    {
        [Test]
        public void ApprovedExchangePlacesTheStudentAndSchedulesFollowUpOnlyOnReturn()
        {
            var sim=TestSupport.NewGame(42);
            sim.Player.birthDay=sim.Today-16L*GameCalendar.DaysPerYear;
            sim.Player.attr.communication=100;
            sim.state.events.pending=new PendingEvent{eventId="y_intercambio_oferta"};
            sim.events.Resolve(1);
            Assert.IsNotEmpty(sim.neighborhood.Campus);
            Assert.IsFalse(sim.state.events.scheduled.Exists(x=>x.eventId=="y_f_intercambio_volta"));
            Assert.IsTrue(sim.neighborhood.Return().success);
            Assert.IsTrue(sim.state.events.scheduled.Exists(x=>x.eventId=="y_f_intercambio_volta"));
        }

        [Test]
        public void AutosavingAnotherLifeKeepsTheFirstSlot()
        {
            var storage=new MemoryStorage();
            var sim=TestSupport.NewGame(42);
            for(int i=1;i<=3;i++)
            {
                sim.state.meta.shownTips=i;
                SaveSerializer.Save(sim,storage,"save"+i);
            }
            for(int i=1;i<=3;i++)
                Assert.AreEqual(i,SaveSerializer.Load(TestSupport.FreshContent(),storage,"save"+i).state.meta.shownTips);
        }

        [Test]
        public void InvitationNeedsConsentAndCanOnlyBeAcceptedOnce()
        {
            var sim=TestSupport.NewGame(42);
            var state=sim.state.meta.neighborhood;
            sim.neighborhood.DayStart(1);
            Assert.IsEmpty(state.invitation);
            state.subscribed=true;
            long day=sim.Today;
            while(day%3!=1) day++;
            sim.neighborhood.DayStart(day);
            Assert.IsNotEmpty(state.invitation);
            Assert.IsTrue(sim.neighborhood.Project(state.project).success);
            Assert.IsEmpty(state.invitation);
            Assert.IsFalse(sim.neighborhood.Project(state.project).success);
        }

        [Test]
        public void PausingInvitesDoesNotKeepExpiredPlans()
        {
            var sim=TestSupport.NewGame(42);
            var state=sim.state.meta.neighborhood;
            state.subscribed=true;
            sim.neighborhood.DayStart(1);
            Assert.IsNotEmpty(state.invitation);
            state.subscribed=false;
            sim.neighborhood.DayStart(state.deadline+1);
            Assert.IsEmpty(state.invitation);
        }

        [Test]
        public void TermSurvivesSaveAndEndsAtHome()
        {
            var sim=TestSupport.NewGame(42);
            sim.Player.birthDay=sim.Today-14L*GameCalendar.DaysPerYear;
            Assert.IsTrue(sim.neighborhood.Depart("praia").success);
            var home=sim.housing.PlayerHome;
            for(int i=0;i<7;i++)
            {
                if(i<3)
                {
                    sim.Player.needs.energy=90;
                    Assert.IsTrue(sim.neighborhood.Project("research").success);
                    Assert.IsFalse(sim.neighborhood.Project("research").success);
                }
                if(i==1) sim=Simulation.FromState(TestSupport.FreshContent(),SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
                sim.time.Advance(1440);
                TestSupport.ResolvePending(sim);
            }
            Assert.AreEqual("",sim.neighborhood.Campus);
            Assert.AreEqual(1,sim.state.meta.neighborhood.completed);
            Assert.AreEqual(home,sim.neighborhood.Lodging);
            Assert.IsFalse(sim.neighborhood.Depart("praia").success);
        }

        [Test]
        public void PaintIsPersistentAndConservesMoney()
        {
            var sim=TestSupport.NewGame(42);
            sim.economy.Transfer(sim.state.economy.worldAccountId,sim.Player.accountId,100,"Teste");
            var total=sim.economy.TotalMoney();
            var home=sim.housing.PlayerHome;
            Assert.IsFalse(sim.neighborhood.Paint("invalid",0).success);
            Assert.IsTrue(sim.neighborhood.Paint(home,2).success);
            Assert.IsFalse(sim.neighborhood.Paint(home,2).success);
            Assert.AreEqual(total,sim.economy.TotalMoney(),.01);
            Assert.AreEqual(2,SaveSerializer.FromJson(SaveSerializer.ToJson(sim)).paint[home]);
        }
    }
}
