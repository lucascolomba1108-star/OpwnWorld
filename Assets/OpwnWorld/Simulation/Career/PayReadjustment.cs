using System;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The player's pay is nominal: it is written at the wage index of the day of a new job, a promotion or a negotiated
    /// raise, and stays there. Once a year, at the first season of the year, the employer readjusts it by what the wage
    /// index did over the period, moved by how the player worked and by the cycle. Everybody else's pay follows the wage
    /// index continuously, as it always did.
    /// </summary>
    public partial class CareerSystem
    {
        /// <summary>Most a year of excellent (or poor) work moves the readjustment, over the wage index.</summary>
        public const double ReadjustPerformance = 0.03;
        /// <summary>What the cycle adds to the readjustment: expansion, stable, recession.</summary>
        public static readonly double[] ReadjustCycle = { 0.01, 0.0, -0.025 };
        /// <summary>A pay written less than this many days ago waits for the next year.</summary>
        public const int ReadjustMinDays = 2 * GameCalendar.DaysPerSeason;

        /// <summary>Wage of a level at the index the pay is written at (the player's), or at today's index (everybody else).</summary>
        double NominalWage(CharacterState c, double salaryTimesRaise)
        {
            var j = c.job;
            if (c == sim.Player && j != null && j.payIndex > 0 && Math.Abs(j.payBase - salaryTimesRaise) < 1e-6)
                return Math.Round(salaryTimesRaise * j.payIndex);
            return sim.economy.Wage(salaryTimesRaise);
        }

        /// <summary>True when the pay of this job is nominal (written at an index) instead of following the wage index.</summary>
        public bool PayIsNominal(CharacterState c) =>
            c == sim.Player && c.job != null && c.job.payIndex > 0 && Level(c) != null && Math.Abs(c.job.payBase - Level(c).salary * c.job.raise) < 1e-6;

        /// <summary>Writes the player's pay at today's wage index (new job, promotion, negotiated raise).</summary>
        public void StampPay(CharacterState c)
        {
            if (c != sim.Player || c.job == null) return;
            var prof = Prof(c);
            var level = Level(c);
            if (prof == null || level == null || prof.selfEmployed) return;   // freelancers live off clients, owners off their business
            var j = c.job;
            var eco = sim.state.economy;
            j.payIndex = eco.wageIndex;
            j.payBase = level.salary * j.raise;
            j.payRef = eco.wageIndex;
            j.payPrices = eco.priceIndex;
            j.payDay = sim.Today;
        }

        /// <summary>The yearly readjustment of the player's pay, at the first season of the year.</summary>
        public void ReadjustPay(long day)
        {
            var p = sim.Player;
            if (p == null || !p.alive || p.job == null || !HasShiftJob(p) || IsFreelance(Prof(p)) || Level(p) == null) return;
            var j = p.job;
            var eco = sim.state.economy;
            if (!PayIsNominal(p)) { StampPay(p); return; }   // an old save, or a pay somebody else changed: written today, without a notice
            if (day - j.payDay < ReadjustMinDays) return;
            double years = Math.Min(1.0, (day - j.payDay) / (double)GameCalendar.DaysPerYear);
            double reference = j.payRef > 0 ? j.payRef : j.payIndex;
            double growth = eco.wageIndex / reference - 1.0;
            double performance = MathUtil.Clamp((j.performance - 60f) / 40f, -1f, 1f) * ReadjustPerformance * years;
            double cycle = ReadjustCycle[Math.Max(0, Math.Min(ReadjustCycle.Length - 1, eco.phase))] * years;
            double adjustment = Math.Max(0.0, growth + performance + cycle);   // nominal pay is never cut
            double inflation = j.payPrices > 0 ? eco.priceIndex / j.payPrices - 1.0 : sim.macro.YearInflation;
            j.payIndex *= 1.0 + adjustment;
            j.payRef = eco.wageIndex;
            j.payPrices = eco.priceIndex;
            j.payDay = day;
            string text = adjustment > 0.0005
                ? "Reajuste anual: seu salário subiu " + Pct1(adjustment) + ". A inflação do período foi de " + Pct1(inflation) + ". Agora são " + GameCalendar.Money(WeeklyGross(p)) + " por semana."
                : "Reajuste anual: seu salário não foi reajustado neste ano. A inflação do período foi de " + Pct1(inflation) + ".";
            sim.Log(LogKind.Career, text, true);
            sim.phone.notices.Add("pagamento", "Reajuste anual do salário", text);
        }

        /// <summary>A percentage with one decimal, comma as the separator ("5,2%").</summary>
        public static string Pct1(double v) => (v * 100.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "%";
    }
}
