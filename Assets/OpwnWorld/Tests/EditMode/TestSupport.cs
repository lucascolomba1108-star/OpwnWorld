using System;
using System.IO;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Shared helpers. Tests are engine-free: they run in Unity's Test Runner (EditMode) and with `dotnet test`.</summary>
    public static class TestSupport
    {
        static ContentDatabase cached;

        public static string ContentDir()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "Assets", "OpwnWorld", "Resources", "Content");
                if (Directory.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Assets/OpwnWorld/Resources/Content not found above " + Directory.GetCurrentDirectory());
        }

        public static ContentDatabase Content()
        {
            if (cached != null) return cached;
            string root = ContentDir();
            cached = ContentDatabase.Load(name => File.ReadAllText(Path.Combine(root, name + ".json")));
            return cached;
        }

        /// <summary>A copy of the content that a test may add to (test-only events, marks) without touching the shared one.</summary>
        public static ContentDatabase FreshContent()
        {
            string root = ContentDir();
            return ContentDatabase.Load(name => File.ReadAllText(Path.Combine(root, name + ".json")));
        }

        public static Simulation NewGame(long seed = 42) => Simulation.NewGame(Content(), new NewGameOptions { seed = seed, firstName = "Lucas", gender = Gender.Male });

        /// <summary>Lives the routine for a number of days, answering any decision with its first available choice.</summary>
        public static void LiveDays(Simulation sim, int days, Action<Simulation> everyMorning = null)
        {
            long target = sim.Now + (long)days * GameCalendar.MinutesPerDay;
            int guard = 0;
            while (sim.Now < target && !sim.state.meta.gameOver && guard++ < days * 8 + 100)
            {
                long next = Math.Min(target, (sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60);
                if (next <= sim.Now) next = Math.Min(target, sim.Now + GameCalendar.MinutesPerDay);
                sim.routine.RunUntil(next);
                ResolvePending(sim);
                if (sim.Now >= next) everyMorning?.Invoke(sim);
            }
        }

        public static void ResolvePending(Simulation sim)
        {
            int guard = 0;
            while (sim.events.HasPending && guard++ < 10)
            {
                var view = sim.events.GetPending();
                if (view == null) break;
                int choice = 0;
                for (int i = 0; i < view.choices.Count; i++) if (view.choices[i].enabled) { choice = i; break; }
                sim.events.Resolve(choice);
            }
        }

        public static void LiveUntilAge(Simulation sim, int age, Action<Simulation> everyMorning = null)
        {
            int guard = 0;
            // A week at a time: with 28-day years a bigger step would overshoot the target age.
            while (sim.PlayerAge < age && !sim.state.meta.gameOver && guard++ < 2000) LiveDays(sim, GameCalendar.DaysPerSeason, everyMorning);
        }
    }
}
