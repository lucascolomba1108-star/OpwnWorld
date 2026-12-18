using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class EmergencyTests
    {
        [Test]
        public void AssaultCanKillAndSurrenderIsSafe()
        {
            var sim = TestSupport.NewGame(42);
            var ev = sim.content.events["assalto"];
            sim.Player.needs.health = 10;
            sim.events.Ask(ev,"");
            sim.events.Resolve(0);
            Assert.IsFalse(sim.state.meta.gameOver);
            sim.events.Ask(ev,"");
            sim.events.Resolve(2);
            Assert.IsTrue(sim.state.meta.gameOver);
            StringAssert.Contains("assalto",sim.state.meta.causeOfDeath);
            Assert.IsTrue(sim.state.emergency.funeral);
            Assert.Contains(sim.Player.id,sim.state.memorials);
        }

        [Test]
        public void SurgeryAndDischargePersistWithoutChargingTimeTwice()
        {
            var sim = TestSupport.NewGame(23);
            sim.Player.needs.health = 100;
            Emergency.Treat(sim,new Emergency {source="assalto"},45,0);
            var restored = Simulation.FromState(TestSupport.Content(),SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var episode = restored.state.emergency;
            Assert.IsTrue(episode.surgery);
            long start = restored.Now;
            episode.Discharge(restored);
            episode.Discharge(restored);
            Assert.AreEqual(start+1440,restored.Now);
            Assert.IsFalse(episode.pending);
            Assert.Greater(episode.recoveryUntil,restored.Today);
            Assert.IsTrue(restored.phone.Open("saude").items.Exists(i => i.title=="Recuperação"));
            Assert.LessOrEqual(restored.needs.HealthCap(restored.Player),85);
            long recovery = episode.recoveryUntil;
            Emergency.Treat(restored,new Emergency { source="colisão" },2,0);
            Assert.AreEqual(recovery,restored.state.emergency.recoveryUntil);
        }
    }
}
