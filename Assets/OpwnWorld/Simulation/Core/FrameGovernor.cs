namespace OpwnWorld.Sim
{
    /// <summary>
    /// Watches the real frame time and says when the game is too heavy for the device it runs on. Frames are averaged
    /// over a few seconds; only several slow windows in a row count, so a stutter while a place loads changes nothing.
    /// Pure arithmetic: fed by the runtime every frame.
    /// </summary>
    public sealed class FrameGovernor
    {
        /// <summary>Seconds averaged into one sample.</summary>
        public const float Window = 2.5f;
        /// <summary>Slow samples in a row before the game is lightened.</summary>
        public const int SlowWindows = 3;
        /// <summary>A sample is slow when its average frame takes this many times the target frame.</summary>
        public const float Tolerance = 1.22f;
        /// <summary>Seconds left alone after a start or a change, while the world loads and the frame rate settles.</summary>
        public const float Settle = 6f;
        /// <summary>A frame longer than this is a load, a pause or the app coming back: not a sign of a weak phone.</summary>
        public const float LongestFrame = 0.5f;

        float time, wait = Settle;
        int frames, slow;

        /// <summary>Average frame of the last full sample, in milliseconds (0 before the first one).</summary>
        public float LastAverageMs { get; private set; }

        /// <summary>
        /// One frame went by. True when the game has been too slow for long enough: the caller makes it lighter, and the
        /// count starts over after a rest.
        /// </summary>
        public bool Tick(float deltaSeconds, int targetFrameRate)
        {
            if (deltaSeconds <= 0f) return false;
            if (wait > 0f) { wait -= deltaSeconds < LongestFrame ? deltaSeconds : LongestFrame; return false; }
            if (deltaSeconds > LongestFrame) { time = 0f; frames = 0; return false; }
            time += deltaSeconds;
            frames++;
            if (time < Window) return false;
            float average = time / frames;
            LastAverageMs = average * 1000f;
            time = 0f; frames = 0;
            float target = 1f / (targetFrameRate < 15 ? 15 : targetFrameRate);
            slow = average > target * Tolerance ? slow + 1 : 0;
            if (slow < SlowWindows) return false;
            Rest();
            return true;
        }

        /// <summary>Starts counting again after a rest (the settings changed, or the world was rebuilt).</summary>
        public void Rest()
        {
            slow = 0; time = 0f; frames = 0; wait = Settle;
        }
    }
}
