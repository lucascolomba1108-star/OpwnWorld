using System;

namespace OpwnWorld.Sim
{
    public enum DayPeriod { Morning = 0, Afternoon = 1, Evening = 2, Night = 3 }

    public struct GameDate
    {
        /// <summary>Season of the year: 1 = Primavera ... 4 = Inverno.</summary>
        public int year, season, day, hour, minute;
        public long dayIndex;
        /// <summary>0 = Monday ... 6 = Sunday.</summary>
        public int weekday;
        public bool IsWeekend => weekday >= 5;
    }

    /// <summary>
    /// Short-year calendar: a year has 4 seasons of 7 days (one week each) = 28 days, so every day of a life is meant
    /// to be played. Every season starts on a Monday: the weekly routine, paydays (once per season) and school terms
    /// line up exactly. The clock is a single long: minutes since day 1 of Primavera of StartYear, 00:00.
    ///
    /// Life progress is compressed accordingly: a day now carries <see cref="LifePace"/> times the learning, career
    /// and ageing of a day in the former 336-day year, so each age arrives with the same level as before. Durations
    /// that content keeps in months (courses, career experience) advance <see cref="MonthsPerSeason"/> months per season.
    /// Needs per hour, activity durations and opening hours do not change.
    /// </summary>
    public static class GameCalendar
    {
        public const int MinutesPerHour = 60;
        public const int MinutesPerDay = 1440;
        public const int DaysPerWeek = 7;
        public const int DaysPerSeason = 7;
        public const int SeasonsPerYear = 4;
        public const int DaysPerYear = DaysPerSeason * SeasonsPerYear;
        public const int StartYear = 2026;

        /// <summary>Life-progress months a season stands for (content durations in months advance this much per season).</summary>
        public const int MonthsPerSeason = 3;
        public const int MonthsPerYear = MonthsPerSeason * SeasonsPerYear;
        /// <summary>Days of the former 336-day year per day of the current one: the speed-up of learning, career and ageing.</summary>
        public const float LifePace = 336f / DaysPerYear;

        static readonly string[] SeasonNames = { "Primavera", "Verão", "Outono", "Inverno" };
        static readonly string[] WeekdayNames = { "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb", "Dom" };
        static readonly string[] WeekdayLong = { "Segunda", "Terça", "Quarta", "Quinta", "Sexta", "Sábado", "Domingo" };
        static readonly string[] PeriodNames = { "Manhã", "Tarde", "Noite", "Madrugada" };

        public static long DayIndex(long minutes) => minutes / MinutesPerDay;
        public static int MinuteOfDay(long minutes) => (int)(minutes % MinutesPerDay);
        public static int Weekday(long dayIndex) => (int)(dayIndex % DaysPerWeek);
        public static bool IsWeekend(long dayIndex) => Weekday(dayIndex) >= 5;
        /// <summary>1 = Primavera ... 4 = Inverno.</summary>
        public static int SeasonOf(long dayIndex) => (int)(dayIndex % DaysPerYear / DaysPerSeason) + 1;
        /// <summary>1..7 (day 1 is always a Monday).</summary>
        public static int DayOfSeason(long dayIndex) => (int)(dayIndex % DaysPerSeason) + 1;
        public static bool IsSeasonStart(long dayIndex) => DayOfSeason(dayIndex) == 1;
        public static int YearOf(long dayIndex) => StartYear + (int)(dayIndex / DaysPerYear);
        public static int DayOfYear(long dayIndex) => (int)(dayIndex % DaysPerYear);
        /// <summary>Seasons since the epoch (a running counter, e.g. for things that change once per season).</summary>
        public static long SeasonIndex(long dayIndex) => dayIndex / DaysPerSeason;

        /// <summary>Chance per season of something that used to have <paramref name="monthly"/> chance per month.</summary>
        public static float PerSeason(float monthly) => 1f - (float)Math.Pow(1f - MathUtil.Clamp01(monthly), MonthsPerSeason);

        public static GameDate FromMinutes(long minutes)
        {
            long d = DayIndex(minutes);
            int mod = MinuteOfDay(minutes);
            return new GameDate
            {
                dayIndex = d,
                year = YearOf(d),
                season = SeasonOf(d),
                day = DayOfSeason(d),
                hour = mod / 60,
                minute = mod % 60,
                weekday = Weekday(d)
            };
        }

        public static long ToMinutes(int year, int season, int day, int hour = 0, int minute = 0) =>
            ToDayIndex(year, season, day) * MinutesPerDay + hour * 60 + minute;

        public static long ToDayIndex(int year, int season, int day) => (long)(year - StartYear) * DaysPerYear + (season - 1) * DaysPerSeason + (day - 1);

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

        public static string SeasonName(int season) => SeasonNames[(season - 1) & 3];
        public static string WeekdayName(int weekday) => WeekdayNames[weekday % 7];
        public static string WeekdayLongName(int weekday) => WeekdayLong[weekday % 7];
        public static string PeriodName(DayPeriod p) => PeriodNames[(int)p];

        /// <summary>"Seg, dia 3 da Primavera de 2026".</summary>
        public static string FormatDate(long minutes)
        {
            var d = FromMinutes(minutes);
            return WeekdayName(d.weekday) + ", dia " + d.day + " " + Of(d.season) + " de " + d.year;
        }

        /// <summary>Compact date for logs and lists: "3 Primavera 2026".</summary>
        public static string FormatDay(long dayIndex) => DayOfSeason(dayIndex) + " " + SeasonName(SeasonOf(dayIndex)) + " " + YearOf(dayIndex);

        static string Of(int season) => (season == 2 ? "do " : "da ") + SeasonName(season);

        /// <summary>A span of days for the player: "1 dia", "5 dias", "2 estações", "1 ano e 1 estação".</summary>
        public static string FormatDays(long days)
        {
            if (days < DaysPerSeason * 2) return days == 1 ? "1 dia" : days + " dias";
            return FormatSeasons((int)Math.Round(days / (double)DaysPerSeason));
        }

        /// <summary>A number of seasons as years and seasons: "1 estação", "3 estações", "2 anos", "1 ano e 2 estações".</summary>
        public static string FormatSeasons(int seasons)
        {
            if (seasons < 1) seasons = 1;
            int years = seasons / SeasonsPerYear, rest = seasons % SeasonsPerYear;
            string y = years == 0 ? "" : years == 1 ? "1 ano" : years + " anos";
            string s = rest == 0 ? "" : rest == 1 ? "1 estação" : rest + " estações";
            return y != "" && s != "" ? y + " e " + s : y + s;
        }

        /// <summary>A duration that content keeps in months (courses, experience), shown as years and seasons.</summary>
        public static string FormatMonths(float months) => months <= 0.01f ? "0 estações" : FormatSeasons((int)Math.Ceiling(months / MonthsPerSeason - 0.01f));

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
            return (neg ? "-$ " : "$ ") + w + "," + (cents % 100).ToString("00");
        }

        /// <summary>Compact money for the HUD: $ 1,2 mil / $ 3,4 mi.</summary>
        public static string MoneyShort(double v)
        {
            double a = Math.Abs(v);
            string sign = v < 0 ? "-" : "";
            string Short(double scale,string unit) =>
                sign+"$ "+(a/scale).ToString("0.0",System.Globalization.CultureInfo.InvariantCulture).Replace('.',',')+" "+unit;
            if (a >= 999950000000) return Short(1e12,"tri");
            if (a >= 999950000) return Short(1e9,"bi");
            if (a >= 999950) return Short(1e6,"mi");
            if (a >= 10000) return Short(1e3,"mil");
            return Money(v);
        }
    }
}
