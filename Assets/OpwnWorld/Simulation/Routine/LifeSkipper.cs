using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>How far "advance time" goes. A week is also a season of the short year.</summary>
    public enum SkipKind { RestOfDay, NextDay, Week, Year, UntilBirthday, UntilEvent }

    public class SkipSummary
    {
        public long startMinute, endMinute;
        public int startAge, endAge;
        public double startMoney, endMoney, income, expense;
        public List<string> highlights = new List<string>();
        public List<string> changes = new List<string>();
        public bool interrupted;
        public string interruptReason = "";
        public int Days => (int)((endMinute - startMinute) / GameCalendar.MinutesPerDay);
    }

    /// <summary>
    /// "Advance life": runs the routine for days, weeks (seasons) or years in small steps so the UI can show progress.
    /// It never touches engine time scale; it only moves the simulation clock.
    /// Stops early when an event needs a decision.
    /// </summary>
    public class LifeSkipper
    {
        readonly Simulation sim;
        public LifeSkipper(Simulation sim) { this.sim = sim; }

        public const int MaxEventSearchDays = GameCalendar.DaysPerYear;

        long target;
        SkipKind kind;
        Snapshot snapshot;
        Dictionary<string, float> attrStart;
        string jobStart, eduStart;
        int importantSeen;
        float homeStart;
        public SkipSummary Summary { get; private set; }
        public bool Running { get; private set; }

        public static string Label(SkipKind k)
        {
            switch (k)
            {
                case SkipKind.RestOfDay: return "Até o fim do dia";
                case SkipKind.NextDay: return "Amanhã";
                case SkipKind.Week: return "Próxima semana (estação)";
                case SkipKind.Year: return "Próximo ano";
                case SkipKind.UntilBirthday: return "Até meu aniversário";
                default: return "Até algo importante acontecer";
            }
        }

        public float Progress => Summary == null || target <= Summary.startMinute ? 1f
            : MathUtil.Clamp01((sim.Now - Summary.startMinute) / (float)(target - Summary.startMinute));

        public void Begin(SkipKind skipKind)
        {
            kind = skipKind;
            long now = sim.Now;
            long tomorrow6 = (sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60;
            // Before dawn, "next day" means this coming morning.
            if (GameCalendar.MinuteOfDay(now) < 6 * 60) tomorrow6 -= GameCalendar.MinutesPerDay;
            switch (kind)
            {
                case SkipKind.RestOfDay: target = EndOfDay(now); break;
                case SkipKind.NextDay: target = tomorrow6; break;
                case SkipKind.Week:
                {
                    // Until the morning the next season (week) starts: the following Monday, 06:00.
                    long next = (GameCalendar.SeasonIndex(sim.Today) + 1) * GameCalendar.DaysPerSeason;
                    target = next * GameCalendar.MinutesPerDay + 6 * 60;
                    break;
                }
                case SkipKind.Year: target = tomorrow6 + (GameCalendar.DaysPerYear - 1L) * GameCalendar.MinutesPerDay; break;
                case SkipKind.UntilBirthday:
                {
                    long since = (sim.Today - sim.Player.birthDay) % GameCalendar.DaysPerYear;
                    long days = GameCalendar.DaysPerYear - since;
                    target = (sim.Today + days) * GameCalendar.MinutesPerDay + 6 * 60;
                    break;
                }
                default: target = tomorrow6 + (MaxEventSearchDays - 1L) * GameCalendar.MinutesPerDay; break;
            }
            var p = sim.Player;
            Summary = new SkipSummary { startMinute = now, startAge = sim.PlayerAge, startMoney = sim.PlayerMoney + (sim.AccountOf(p)?.savings ?? 0) };
            snapshot = Snapshot.Take(sim);
            attrStart = new Dictionary<string, float>();
            foreach (var k in Attributes.Keys) attrStart[k] = p.attr.Get(k);
            jobStart = sim.career.Title(p);
            eduStart = sim.education.Describe(p);
            sim.economy.playerIncome = 0;
            sim.economy.playerExpense = 0;
            importantSeen = 0;
            homeStart = HouseholdSystem.Tidy(sim.household.OfPlayer() ?? new UpkeepState());
            sim.OnLog += Collect;
            Running = true;
        }

        /// <summary>The end of the waking day (22:00). In the small hours it is the end of the night (06:00).</summary>
        static long EndOfDay(long now)
        {
            long tenPm = GameCalendar.DayIndex(now) * GameCalendar.MinutesPerDay + 22 * 60;
            return GameCalendar.MinuteOfDay(now) >= 6 * 60 && now < tenPm ? tenPm : GameCalendar.PeriodEnd(now);
        }

        void Collect(LogEntry e)
        {
            if (!e.important) return;
            importantSeen++;
            Summary.highlights.Add(GameCalendar.FormatDay(GameCalendar.DayIndex(e.minute)) + " — " + e.text);
        }

        /// <summary>Simulates up to <paramref name="maxDays"/> more days. Returns true when the skip is over.</summary>
        /// <summary>Stops a skip that cannot continue (the UI calls it if a step throws), so the game is not left "skipping".</summary>
        public void Abort()
        {
            if (!Running) return;
            Running = false;
            if (Summary != null) { Summary.endMinute = sim.Now; Summary.endAge = sim.PlayerAge; Summary.interrupted = true; }
        }

        public bool Step(int maxDays = 7)
        {
            if (!Running) return true;
            long stepTarget = Math.Min(target, sim.Now + (long)maxDays * GameCalendar.MinutesPerDay);
            if (kind == SkipKind.UntilEvent)
            {
                // Day by day so we can stop right after something important happens.
                long end = stepTarget;
                while (sim.Now < end && importantSeen == 0 && !sim.events.HasPending && !sim.state.meta.gameOver)
                    sim.routine.RunUntil(Math.Min(end, NextMorning()));
            }
            else sim.routine.RunUntil(stepTarget);

            bool done = sim.Now >= target || sim.events.HasPending || sim.state.meta.gameOver || (kind == SkipKind.UntilEvent && importantSeen > 0);
            if (done) Finish();
            return done;
        }

        long NextMorning()
        {
            long m = sim.Today * GameCalendar.MinutesPerDay + 6 * 60;
            return m > sim.Now ? m : m + GameCalendar.MinutesPerDay;
        }

        void Finish()
        {
            Running = false;
            sim.OnLog -= Collect;
            var p = sim.Player;
            var s = Summary;
            s.endMinute = sim.Now;
            s.endAge = sim.PlayerAge;
            s.endMoney = sim.PlayerMoney + (sim.AccountOf(p)?.savings ?? 0);
            s.income = sim.economy.playerIncome;
            s.expense = sim.economy.playerExpense;
            if (sim.state.meta.gameOver) { s.interrupted = true; s.interruptReason = "Fim da vida"; }
            else if (sim.events.HasPending) { s.interrupted = true; s.interruptReason = "Uma decisão precisa de você"; }
            else if (sim.Now < target) { s.interrupted = true; s.interruptReason = "Algo importante aconteceu"; }

            if (s.endAge != s.startAge) s.changes.Add("Idade: " + s.startAge + " → " + s.endAge + " anos");
            string job = sim.career.Title(p), edu = sim.education.Describe(p);
            if (job != jobStart) s.changes.Add("Trabalho: " + jobStart + " → " + job);
            if (edu != eduStart) s.changes.Add("Estudos: " + eduStart + " → " + edu);
            var home = sim.household.OfPlayer();
            if (home != null && Math.Abs(HouseholdSystem.Tidy(home) - homeStart) >= 8f)
                s.changes.Add("Arrumação da casa: " + homeStart.ToString("0") + " → " + HouseholdSystem.Tidy(home).ToString("0"));
            foreach (var k in Attributes.Keys)
            {
                float d = p.attr.Get(k) - attrStart[k];
                if (Math.Abs(d) >= 0.5f) s.changes.Add(Attributes.Label(k) + ": " + attrStart[k].ToString("0") + " → " + p.attr.Get(k).ToString("0"));
            }
        }
    }
}
