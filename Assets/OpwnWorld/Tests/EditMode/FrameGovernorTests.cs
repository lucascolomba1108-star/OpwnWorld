using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The watch on the frame rate that makes the game lighter on a phone that cannot keep up.</summary>
    public class FrameGovernorTests
    {
        static int Run(FrameGovernor g, float frame, float seconds, int target)
        {
            int fired = 0;
            for (float t = 0; t < seconds; t += frame) if (g.Tick(frame, target)) fired++;
            return fired;
        }

        [Test]
        public void AFrameRateOnTargetIsLeftAlone()
        {
            Assert.AreEqual(0, Run(new FrameGovernor(), 1f / 30f, 120f, 30));
            Assert.AreEqual(0, Run(new FrameGovernor(), 1f / 27f, 120f, 30), "a little under the target is within the tolerance");
            Assert.AreEqual(0, Run(new FrameGovernor(), 1f / 60f, 120f, 60));
        }

        [Test]
        public void SustainedSlownessAsksForALighterGameOnceAndThenRests()
        {
            var g = new FrameGovernor();
            Assert.AreEqual(0, Run(g, 1f / 20f, FrameGovernor.Settle - 1f, 30), "nothing while the game settles after the start");
            float needed = FrameGovernor.Window * FrameGovernor.SlowWindows + 1.5f;
            Assert.AreEqual(1, Run(g, 1f / 20f, needed + 1f, 30));
            Assert.Greater(g.LastAverageMs, 45f);
            Assert.AreEqual(0, Run(g, 1f / 20f, FrameGovernor.Settle - 1f, 30), "it rests after asking");
            Assert.AreEqual(1, Run(g, 1f / 20f, needed + 1f, 30), "and asks again if the game is still slow");
            Assert.GreaterOrEqual(Run(new FrameGovernor(), 1f / 45f, 30f, 60), 1, "45 frames a second is slow for a 60 target");
        }

        [Test]
        public void StuttersAndLoadsAreNotAWeakPhone()
        {
            var g = new FrameGovernor();
            Run(g, 1f / 30f, FrameGovernor.Settle + 1f, 30);
            int fired = 0;
            // A place loading: one long frame in sixty.
            for (int k = 0; k < 600; k++) if (g.Tick(k % 60 == 0 ? 0.3f : 1f / 30f, 30)) fired++;
            // The app coming back from the background, a save, a trip: frames of seconds.
            for (int k = 0; k < 2000; k++) if (g.Tick(k % 200 == 0 ? 2f : 1f / 30f, 30)) fired++;
            Assert.AreEqual(0, fired);
            Assert.IsFalse(g.Tick(0f, 30));
            Assert.IsFalse(g.Tick(-1f, 30));
        }

        [Test]
        public void ARecoveryInBetweenStartsTheCountOver()
        {
            var g = new FrameGovernor();
            Run(g, 1f / 30f, FrameGovernor.Settle + 0.1f, 30);
            int fired = 0;
            for (int round = 0; round < 6; round++)
            {
                fired += Run(g, 1f / 20f, FrameGovernor.Window * (FrameGovernor.SlowWindows - 1), 30);   // two slow samples...
                fired += Run(g, 1f / 30f, FrameGovernor.Window * 1.2f, 30);                               // ...then a good one
            }
            Assert.AreEqual(0, fired);
        }
    }
}
