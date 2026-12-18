using System;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The only place where the simulation clock moves. Time is a number of minutes that jumps forward;
    /// it never depends on frame rate, animation speed or Time.timeScale.
    /// Day/season boundaries trigger the periodic systems in a fixed, documented order.
    /// </summary>
    public class TimeSystem
    {
        readonly Simulation sim;
        public TimeSystem(Simulation sim) { this.sim = sim; }

        public GameDate Date => GameCalendar.FromMinutes(sim.state.clock);

        /// <summary>Advances the clock, applying the passage of time to the player under the given activity (null = idle/exploring).</summary>
        public void Advance(int minutes, ActivityDef activity = null)
        {
            var st = sim.state;
            depth++;
            try
            {
                while (minutes > 0 && !st.meta.gameOver)
                {
                    long day = GameCalendar.DayIndex(st.clock);
                    long dayEnd = (day + 1) * GameCalendar.MinutesPerDay;
                    int step = (int)Math.Min(minutes, dayEnd - st.clock);
                    sim.needs.ApplyTime(sim.Player, step, activity);
                    st.clock += step;
                    minutes -= step;
                    if(st.farms.Count!=0) FarmLogistics.Tick(sim);
                    if (st.clock == dayEnd) DayEnded(day);
                }
            }
            finally { depth--; }
            sim.initiative.Tick();
            sim.phone.Tick();
            // A prison sentence handed down while the clock was moving starts once it has stopped.
            if (depth == 0) sim.crime.AfterAdvance();
        }

        int depth;
        /// <summary>True while the clock is being moved (day and week boundaries run inside it).</summary>
        public bool Advancing => depth > 0;

        void DayEnded(long endedDay)
        {
            long newDay = endedDay + 1;
            sim.youth.DayEnd(endedDay);     // before school closes the day: it reads who attended
            sim.education.DayEnd(endedDay);
            sim.career.DayEnd(endedDay);
            sim.sports.DayEnd(endedDay);
            sim.music.DayEnd(endedDay);
            sim.politics.DayEnd(endedDay);   // the polls close on election days   // the matches of the day nobody took by hand
            if (GameCalendar.IsSeasonStart(newDay)) SeasonStarted(newDay);
            if (GameCalendar.Weekday(newDay) == 0) { sim.relationships.WeekTick(newDay); sim.family.WeekTick(newDay); sim.bonds.WeekTick(newDay); sim.youth.WeekTick(newDay); }
            sim.youth.DayStart(newDay);
            sim.npcs.DayStart(newDay);
            sim.family.DayStart(newDay);
            sim.initiative.DayStart(newDay);
            sim.bonds.DayStart(newDay);
            sim.kin.DayStart(newDay);
            sim.phone.DayStart(newDay);
            sim.sports.DayStart(newDay);
            sim.music.DayStart(newDay);
            sim.politics.DayStart(newDay);
            sim.macro.DayStart(newDay);      // currencies, prices, world news and the stock market
            FarmLogistics.Morning(sim);
            sim.household.DayEnded(newDay);
            CheckBirthday(newDay);
            sim.needs.DayStart(newDay);
            sim.crime.DayStart(newDay);
            sim.neighborhood.DayStart(newDay);
            sim.development.Day(newDay);
            sim.legacy.Day(newDay);
            sim.events.DailyRoll(newDay);
        }

        /// <summary>
        /// Settlement at the start of every season (each Monday that opens a season, i.e. once a week): all recurring
        /// money moves here, once. Order matters: revenue enters businesses before payroll, wages reach households before bills.
        /// </summary>
        void SeasonStarted(long newDay)
        {
            sim.macro.SeasonTick(newDay);    // the other countries move and the central bank meets, before the cycle turns
            sim.economy.MacroTick(newDay);
            sim.economy.Readjust(newDay);    // the owner's price lists, and once a year the player's pay and rent
            sim.business.CollectRevenue(newDay);
            sim.career.Payroll(newDay);
            sim.work.SeasonTick(newDay);   // offers from other employers, colleagues with a grudge, the terms agreed with the boss
            sim.economy.PublicTransfers(newDay);
            sim.economy.HouseholdBills(newDay);
            sim.vehicles.SeasonTick(newDay);
            sim.kin.SeasonTick(newDay);    // what a divorce left to pay, and the animals of the house
            sim.bank.SeasonTick(newDay);   // homes and installments come before the week's own spending
            sim.economy.PlayerBudget(newDay);
            sim.business.Settle(newDay);
            sim.business.CompetitionSeason(newDay);   // price wars between businesses of the same kind
            sim.economy.SavingsInterest(newDay);
            sim.education.SeasonTick(newDay);
            sim.npcs.SeasonTick(newDay);
            sim.phone.SeasonTick(newDay);
            sim.sports.SeasonTick(newDay);
            sim.music.SeasonTick(newDay);           // sales, rights, the band and the contract of a musical career
            sim.politics.SeasonTick(newDay);        // the week of whoever holds an office: votes, pay, approval
            sim.opportunities.SeasonTick(newDay);   // doors that open to whoever prepared for them
            sim.crime.SeasonTick(newDay);
            sim.events.SeasonTick(newDay);
            if (GameCalendar.SeasonOf(newDay) == 1) sim.npcs.Archive(newDay);   // once a year the long dead leave the record
        }

        void CheckBirthday(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive) return;
            long since = day - p.birthDay;
            if (since <= 0 || since % GameCalendar.DaysPerYear != 0) return;
            int age = p.AgeYears(day);
            var before = CharacterState.StageForAge(age - 1);
            var now = CharacterState.StageForAge(age);
            string msg = "Aniversário! " + p.firstName + " completou " + age + " anos.";
            if (before != now) msg += " Nova fase da vida: " + CharacterState.StageLabel(now) + ".";
            sim.Log(LogKind.Life, msg, true);
            p.needs.Add("happiness", 8);
            sim.routine.OnBirthday(age);
            sim.youth.OnBirthday(age);
        }
    }
}
