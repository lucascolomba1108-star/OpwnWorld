using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    [TestFixture]
    public class SafetyAndBudgetTests
    {
        [Test]
        public void MonthlyBudgetSpendsAShareOfWhatWasEarned()
        {
            var sim = TestSupport.NewGame();
            var p = sim.Player;
            var acc = sim.AccountOf(p);
            double total = sim.economy.TotalMoney();

            // Give the child pocket money the legitimate way (a transfer) and register it as income.
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 100, "Teste");
            sim.economy.NoteEarned(100);
            double before = acc.balance;
            sim.state.meta.lifestyle = 1;
            sim.economy.PlayerBudget(sim.Today);

            double share = sim.economy.LifestyleShare(1);
            Assert.AreEqual(before - System.Math.Round(100 * share), acc.balance, 0.01, "personal spending leaves the account");
            Assert.AreEqual(0, sim.state.meta.earnedThisMonth, 1e-9, "the monthly counter is reset");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "spending is a transfer, not destruction");

            // Nothing earned, nothing charged.
            double idle = acc.balance;
            sim.economy.PlayerBudget(sim.Today);
            Assert.AreEqual(idle, acc.balance, 1e-9);
        }

        [Test]
        public void FrugalLifestyleSpendsLessThanComfortable()
        {
            var sim = TestSupport.NewGame();
            Assert.Less(sim.economy.LifestyleShare(0), sim.economy.LifestyleShare(1));
            Assert.Less(sim.economy.LifestyleShare(1), sim.economy.LifestyleShare(2));
        }

        [Test]
        public void ACollapseBeforeOldAgeEndsInHospitalNotInDeath()
        {
            var sim = TestSupport.NewGame();
            var p = sim.Player;
            p.needs.health = 0.5f;
            p.needs.satiety = 0;      // starving: health keeps dropping
            sim.time.Advance(8 * 60);
            Assert.IsFalse(sim.state.meta.gameOver, "a child must not die of neglect");
            Assert.IsTrue(p.alive);
            Assert.Greater(p.needs.health, 20f);
            Assert.AreEqual(1f, sim.state.meta.Stat("hospitalizations"));
        }

        [Test]
        public void RoutineSleepsAtNightEvenIfTheAgendaSaysOtherwise()
        {
            var sim = TestSupport.NewGame();
            // An agenda with no sleep and no rest at all.
            for (int d = 0; d < 7; d++)
                for (int period = 0; period < 4; period++)
                    sim.routine.SetSlot(d, (DayPeriod)period, "study_home");
            TestSupport.LiveDays(sim, 56);
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.AreEqual(0f, sim.state.meta.Stat("hospitalizations"), "the body protects itself before it collapses");
            Assert.Greater(sim.Player.needs.health, 50f);
        }

        [Test]
        public void NobodyStarvesWithoutMoney()
        {
            var sim = TestSupport.NewGame();
            var p = sim.Player;
            var home = sim.HouseholdOf(p);
            // The family goes broke and the pantry is empty for three months.
            var acc = sim.GetAccount(home.accountId);
            sim.economy.Transfer(acc.id, sim.state.economy.worldAccountId, acc.balance, "Teste");
            sim.economy.Transfer(p.accountId, sim.state.economy.worldAccountId, sim.PlayerMoney, "Teste");
            home.foodStock = 0;
            TestSupport.LiveDays(sim, 14);
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.Greater(p.needs.health, 30f, "the community kitchen keeps the character going");
        }
    }
}
