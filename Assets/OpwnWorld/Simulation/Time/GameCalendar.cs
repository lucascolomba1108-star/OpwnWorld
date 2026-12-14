using System;

namespace OpwnWorld.Sim
{
    public enum DayPeriod { Morning = 0, Afternoon = 1, Evening = 2, Night = 3 }

    public struct GameDate
    {
        public int year, month, day, hour, minute;
        public long dayIndex;
        /// <summary>0 = Monday ... 6 = Sunday.</summary>
        public int weekday;
        public bool IsWeekend => weekday >= 5;
    }

    /// <summary>
    /// Simplified calendar: 12 months x 28 days (4 full weeks each) = 336 days per year.
    /// Every month starts on a Monday, which keeps routines, paydays and school terms predictable.
    /// The clock is a single long: minutes since 01/Jan/StartYear 00:00.
    /// </summary>
    public static class GameCalendar
    {
        public const int MinutesPerHour = 60;
        public const int MinutesPerDay = 1440;
        public const int DaysPerWeek = 7;
        public const int DaysPerMonth = 28;
        public const int MonthsPerYear = 12;
        public const int DaysPerYear = DaysPerMonth * MonthsPerYear;
        public const int StartYear = 2026;

        static readonly string[] MonthNames = { "Jan", "Fev", "Mar", "Abr", "Mai", "Jun", "Jul", "Ago", "Set", "Out", "Nov", "Dez" };
        static readonly string[] WeekdayNames = { "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom" };
        static readonly string[] WeekdayLong = { "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado", "Domingo" };
        static readonly string[] PeriodNames = { "Manhã", "Tarde", "Noite", "Madrugada" };

        public static long DayIndex(long minutes) => minutes / MinutesPerDay;
        public static int MinuteOfDay(long minutes) => (int)(minutes % MinutesPerDay);
        public static int Weekday(long dayIndex) => (int)(dayIndex % DaysPerWeek);
        public static bool IsWeekend(long dayIndex) => Weekday(dayIndex) >= 5;
        public static int MonthOf(long dayIndex) => (int)(dayIndex % DaysPerYear / DaysPerMonth) + 1;
        public static int DayOfMonth(long dayIndex) => (int)(dayIndex % DaysPerMonth) + 1;
        public static int YearOf(long dayIndex) => StartYear + (int)(dayIndex / DaysPerYear);
        public static int DayOfYear(long dayIndex) => (int)(dayIndex % DaysPerYear);
        public static long MonthIndex(long dayIndex) => dayIndex / DaysPerMonth;

        public static GameDate FromMinutes(long minutes)
        {
            long d = DayIndex(minutes);
            int mod = MinuteOfDay(minutes);
            return new GameDate
            {
                dayIndex = d,
                year = YearOf(d),
                month = MonthOf(d),
                day = DayOfMonth(d),
                hour = mod / 60,
                minute = mod % 60,
                weekday = Weekday(d)
            };
        }

        public static long ToMinutes(int year, int month, int day, int hour = 0, int minute = 0) =>
            ((long)(year - StartYear) * DaysPerYear + (month - 1) * DaysPerMonth + (day - 1)) * MinutesPerDay + hour * 60 + minute;

        public static long ToDayIndex(int year, int month, int day) => (long)(year - StartYear) * DaysPerYear + (month - 1) * DaysPerMonth + (day - 1);

        /// <summary>Morning 06-12, Afternoon 12-18, Evening 18-22, Night 22-06.</summary>
        public static DayPeriod PeriodOf(int minuteOfDay)
        {
            int h = minuteOfDay / 60;
            if (h >= 6 && h < 12) return DayPeriod.Morning;
            if (h >= 12 && h < 18) return DayPeriod.Afternoon;
            if (h >= 18 && h < 22) return DayPeriod.Evening;
            return DayPeriod.Night;
        }

        /// <summary>Absolute minute at which the period containing <paramref name="minutes"/> ends.</summary>
        public static long PeriodEnd(long minutes)
        {
            long dayStart = DayIndex(minutes) * MinutesPerDay;
            int h = MinuteOfDay(minutes) / 60;
            if (h < 6) return dayStart + 6 * 60;
            if (h < 12) return dayStart + 12 * 60;
            if (h < 18) return dayStart + 18 * 60;
            if (h < 22) return dayStart + 22 * 60;
            return dayStart + MinutesPerDay + 6 * 60;
        }

        public static string MonthName(int month) => MonthNames[(month - 1) % 12];
        public static string WeekdayName(int weekday) => WeekdayNames[weekday % 7];
        public static string WeekdayLongName(int weekday) => WeekdayLong[weekday % 7];
        public static string PeriodName(DayPeriod p) => PeriodNames[(int)p];

        public static string FormatDate(long minutes)
        {
            var d = FromMinutes(minutes);
            return WeekdayName(d.weekday) + ", " + d.day + " " + MonthName(d.month) + " " + d.year;
        }

        public static string FormatDay(long dayIndex) => DayOfMonth(dayIndex) + " " + MonthName(MonthOf(dayIndex)) + " " + YearOf(dayIndex);

        public static string FormatTime(long minutes)
        {
            int mod = MinuteOfDay(minutes);
            return (mod / 60).ToString("00") + ":" + (mod % 60).ToString("00");
        }

        public static string FormatDuration(int minutes)
        {
            if (minutes < 60) return minutes + " min";
            int h = minutes / 60, m = minutes % 60;
            return m == 0 ? h + " h" : h + " h " + m + " min";
        }

        public static string Money(double v)
        {
            bool neg = v < 0;
            long cents = (long)Math.Round(Math.Abs(v) * 100.0);
            long whole = cents / 100;
            string w = whole.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.');
            return (neg ? "-R$ " : "R$ ") + w + "," + (cents % 100).ToString("00");
        }

        /// <summary>Compact money for the HUD: R$ 1,2 mil / R$ 3,4 mi.</summary>
        public static string MoneyShort(double v)
        {
            double a = Math.Abs(v);
            string sign = v < 0 ? "-" : "";
            if (a >= 1000000) return sign + "R$ " + (a / 1000000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " mi";
            if (a >= 10000) return sign + "R$ " + (a / 1000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " mil";
            return Money(v);
        }
    }
}
