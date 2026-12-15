using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The short year: 4 seasons of 7 days (one week each), recurring money settled once per season, life progress
    /// compressed so each age keeps its level, and a day that is always worth playing.
    /// </summary>
    [TestFixture]
    public class ShortYearTests
    {
        static Simulation Adult(long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            var p = sim.Player;
            p.birthDay = sim.Today - 25L * GameCalendar.DaysPerYear - 3;
            p.education.stage = "";
            p.education.grade = 0;
            p.education.level = EducationLevel.Medio;
            return sim;
        }

        [Test]
        public void YearHasTwentyEightDaysInFourSeasonsOfOneWeek()
        {
            Assert.AreEqual(28, GameCalendar.DaysPerYear);
            Assert.AreEqual(GameCalendar.DaysPerWeek, GameCalendar.DaysPerSeason, "a season is exactly one week");
            Assert.AreEqual(4, GameCalendar.SeasonsPerYear);
            for (long d = 0; d < 3 * GameCalendar.DaysPerYear; d++)
            {
                int season = GameCalendar.SeasonOf(d), day = GameCalendar.DayOfSeason(d);
                Assert.AreEqual((int)(d % 28 / 7) + 1, season, "season of day " + d);
                Assert.AreEqual((int)(d % 7) + 1, day);
                Assert.AreEqual(GameCalendar.IsSeasonStart(d), GameCalendar.Weekday(d) == 0, "every season starts on a Monday");
                Assert.AreEqual(GameCalendar.StartYear + (int)(d / 28), GameCalendar.YearOf(d));
                Assert.AreEqual(d, GameCalendar.ToDayIndex(GameCalendar.YearOf(d), season, day), "round trip");
            }
            // Boundaries: day 6 is the last of Primavera, day 7 opens Verão, day 27 closes the year, day 28 opens the next.
            Assert.AreEqual(1, GameCalendar.SeasonOf(6)); Assert.AreEqual(2, GameCalendar.SeasonOf(7));
            Assert.AreEqual(4, GameCalendar.SeasonOf(27)); Assert.AreEqual(1, GameCalendar.SeasonOf(28));
            Assert.AreEqual(GameCalendar.StartYear + 1, GameCalendar.YearOf(28));
            Assert.AreEqual("Primavera", GameCalendar.SeasonName(1));
            Assert.AreEqual("Inverno", GameCalendar.SeasonName(4));
            StringAssert.Contains("Verão", GameCalendar.FormatDate(GameCalendar.ToMinutes(2027, 2, 3, 8, 0)));
            StringAssert.Contains("2027", GameCalendar.FormatDate(GameCalendar.ToMinutes(2027, 2, 3, 8, 0)));
            Assert.AreEqual("2 anos e 1 estação", GameCalendar.FormatMonths(27));
            Assert.AreEqual("3 estações", GameCalendar.FormatDays(21));
            Assert.AreEqual("5 dias", GameCalendar.FormatDays(5));
        }

        [Test]
        public void DatesShownToThePlayerNeverNameAMonth()
        {
            string[] months = { "jan", "fev", "mar", "abr", "mai", "jun", "jul", "ago", "set", "out ", "nov", "dez", "mês", "meses" };
            for (long d = 0; d < GameCalendar.DaysPerYear; d++)
            {
                string text = (GameCalendar.FormatDate(d * GameCalendar.MinutesPerDay) + " " + GameCalendar.FormatDay(d)).ToLowerInvariant();
                foreach (var m in months) StringAssert.DoesNotContain(m, text.Replace("outono", ""), text);
            }
        }

        [Test]
        public void RecurringMoneySettlesExactlyOncePerSeason()
        {
            var sim = Adult();
            var p = sim.Player;
            var prof = sim.content.professions["caixa"];
            sim.career.Hire(p, sim.BusinessAt("supermarket"), prof, 0, false, false);
            var payDays = new List<long>();
            sim.OnLog += e => { if (e.text.StartsWith("Salário recebido")) payDays.Add(GameCalendar.DayIndex(e.minute)); };
            var family = sim.HouseholdOf(p);
            long start = sim.Today;
            TestSupport.LiveDays(sim, 2 * GameCalendar.DaysPerYear);
            Assert.AreEqual(2 * GameCalendar.SeasonsPerYear, payDays.Count, "one weekly pay per season");
            foreach (long d in payDays) Assert.IsTrue(GameCalendar.IsSeasonStart(d), "paid on the Monday that opens a season");
            for (int i = 1; i < payDays.Count; i++) Assert.AreEqual(GameCalendar.DaysPerSeason, payDays[i] - payDays[i - 1]);

            // Household bills follow the same rhythm: one rent payment per season, never more.
            var rentDays = new List<long>();
            foreach (var t in sim.GetAccount(family.accountId).statement)
                if (t.memo == "Aluguel" && t.day > start) rentDays.Add(t.day);
            Assert.Greater(rentDays.Count, 0);
            Assert.AreEqual(new HashSet<long>(rentDays).Count, rentDays.Count, "never two rents on the same day");
            foreach (long d in rentDays) Assert.IsTrue(GameCalendar.IsSeasonStart(d));
        }

        [Test]
        public void AWeekOfPayIsAQuarterOfTheFormerMonth()
        {
            // Content keeps weekly values: a profession's entry salary over 4 weeks is a month of the former calendar,
            // while everyday prices did not change (a sandwich costs the same).
            var content = TestSupport.Content();
            Assert.AreEqual(388, content.professions["caixa"].levels[0].salary, 1, "former $1.550 a month");
            Assert.AreEqual(6, content.items["lanche"].price, 1e-6, "everyday prices unchanged");
            Assert.AreEqual(5, content.economy.busFare, 1e-6);
        }

        [Test]
        public void OneSleepNeverAdvancesMoreThanOneNight()
        {
            var sleep = TestSupport.Content().activities["sleep"];
            foreach (int hour in new[] { 13, 19, 21, 23 })
            {
                var sim = Adult();
                long day = sim.Today + 1;
                sim.time.Advance((int)(day * GameCalendar.MinutesPerDay + hour * 60 - sim.Now));
                TestSupport.ResolvePending(sim);
                sim.Player.needs.energy = 20;
                long before = sim.Now;
                var r = sim.activities.PerformManual(sleep);
                Assert.IsTrue(r.success, r.message);
                Assert.LessOrEqual(sim.Today - day, 1, "slept from " + hour + "h: at most one night passes");
                Assert.LessOrEqual(sim.Now - before, 12 * 60, "a sleep lasts at most twelve hours");
                if (hour >= 19) Assert.AreEqual(6 * 60, GameCalendar.MinuteOfDay(sim.Now), "a night's sleep ends at 06:00 the next day");
            }
            // The automatic routine through a night also moves exactly one day.
            var auto = Adult(7);
            long d0 = auto.Today;
            auto.routine.RunUntil((d0 + 1) * GameCalendar.MinutesPerDay + 6 * 60);
            TestSupport.ResolvePending(auto);
            Assert.AreEqual(d0 + 1, auto.Today);
        }

        [Test]
        public void BirthdayComesEveryTwentyEightDays()
        {
            var sim = TestSupport.NewGame();
            var birthdays = new List<long>();
            sim.OnLog += e => { if (e.text.StartsWith("Aniversário!")) birthdays.Add(GameCalendar.DayIndex(e.minute)); };
            int age0 = sim.PlayerAge;
            TestSupport.LiveDays(sim, 3 * GameCalendar.DaysPerYear);
            Assert.AreEqual(3, birthdays.Count);
            for (int i = 1; i < birthdays.Count; i++) Assert.AreEqual(GameCalendar.DaysPerYear, birthdays[i] - birthdays[i - 1]);
            Assert.AreEqual(age0 + 3, sim.PlayerAge);
        }

        [Test]
        public void ASchoolYearCompletesInOneGameYear()
        {
            var sim = TestSupport.NewGame();
            var e = sim.Player.education;
            int exams = 0;
            var examDays = new List<long>();
            // The grade is published as Friday ends (the clock reads midnight), so the exam belongs to the minute before.
            sim.OnLog += l => { if (l.text.StartsWith("Prova da estação")) { exams++; examDays.Add(GameCalendar.DayIndex(l.minute - 1)); } };
            Assert.AreEqual(1, GameCalendar.SeasonOf(sim.Today), "the game starts with the school year");
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear);
            Assert.AreEqual(4, exams, "one exam per season");
            Assert.AreEqual(1, e.transcript.Count, "one report card per year");
            Assert.AreEqual(GameCalendar.StartYear, e.transcript[0].year);
            Assert.AreEqual(EducationSystem.SchoolDaysPerYear, 20);
            foreach (long d in examDays) Assert.AreEqual(4, GameCalendar.Weekday(d), "exams on the Friday of a season");
            Assert.Greater(e.transcript[0].attendance, 0.85f);
            // Two more years: two more grades.
            TestSupport.LiveDays(sim, 2 * GameCalendar.DaysPerYear);
            Assert.AreEqual(3, e.transcript.Count);
        }

        [Test]
        public void EventsComeAboutEveryOtherDayAndNeverTwoDecisionsADay()
        {
            var sim = TestSupport.NewGame(17);
            int days = 0, fired = 0, decisionDaysWithTwo = 0;
            var lastSeen = new Dictionary<string, long>();
            long end = sim.Today + 10L * GameCalendar.DaysPerYear;
            while (sim.Today < end && !sim.state.meta.gameOver)
            {
                long d0 = sim.Today;
                int decisions = 0;
                for (int guard = 0; guard < 10 && sim.Today == d0; guard++)
                {
                    sim.routine.RunUntil((d0 + 1) * GameCalendar.MinutesPerDay + 6 * 60);
                    if (sim.events.HasPending) { decisions++; TestSupport.ResolvePending(sim); }
                }
                foreach (var kv in sim.state.events.lastFired)
                    if (kv.Value > d0 && (!lastSeen.TryGetValue(kv.Key, out long seen) || seen != kv.Value)) { fired++; lastSeen[kv.Key] = kv.Value; }
                if (decisions > 1) decisionDaysWithTwo++;
                days++;
            }
            double perDay = fired / (double)days;
            double perYear = fired / (days / (double)GameCalendar.DaysPerYear);
            Assert.AreEqual(0, decisionDaysWithTwo, "never more than one decision event per day");
            Assert.That(perDay, Is.InRange(0.3, 0.7), "about one event every two days (measured " + perDay.ToString("0.00") + ")");
            // The former calendar had about 11 life events per year (measured over 60 years, 3 seeds); with the street
            // events added since, five seeds measure 17.2 to 18.1. The ceiling is the daily one above (0.7 x 28 days).
            Assert.That(perYear, Is.InRange(8.0, 19.6), "yearly odds of life events kept (measured " + perYear.ToString("0.0") + ")");
        }

        [Test]
        public void ManualWorkNeverAddsASecondDecisionOnTheSameDay()
        {
            var sim = Adult();
            sim.career.Hire(sim.Player, sim.BusinessAt("supermarket"), sim.content.professions["caixa"], 0, false, false);
            sim.state.events.lastDecisionDay = sim.Today;
            Assert.IsFalse(sim.events.TriggerContext("work"), "a decision already came up today");
            sim.state.events.lastDecisionDay = sim.Today - 1;
            sim.events.DailyRoll(sim.Today);   // may or may not fire; it must respect the rule afterwards
            if (sim.events.HasPending)
            {
                TestSupport.ResolvePending(sim);
                Assert.IsFalse(sim.events.TriggerContext("work"));
            }
        }

        [Test]
        public void FiveFriendsKeptWithOneContactAWeekEachAndNeglectCools()
        {
            var sim = Adult(9);
            var p = sim.Player;
            var friends = new List<CharacterState>();
            CharacterState neglected = null;
            foreach (var c in sim.state.characters)
            {
                if (c == p || !c.alive || c.householdId == p.householdId || c.AgeYears(sim.Today) < 18) continue;
                if (friends.Count < 5) friends.Add(c);
                else if (neglected == null) neglected = c;
            }
            Assert.AreEqual(5, friends.Count);
            Assert.IsNotNull(neglected);
            foreach (var f in friends) sim.relationships.Link(p, f, RelationKind.Friend, RelationKind.Friend, 60);
            sim.relationships.Link(p, neglected, RelationKind.Friend, RelationKind.Friend, 60);

            // Three years; each friend gets one modest chat a week, on a different weekday.
            for (int day = 0; day < 3 * GameCalendar.DaysPerYear; day++)
            {
                int weekday = GameCalendar.Weekday(sim.Today);
                if (weekday < friends.Count)
                {
                    var r = p.GetRelationship(friends[weekday].id);
                    float before = r.affinity;
                    sim.relationships.Converse(friends[weekday], 2f);
                    Assert.LessOrEqual(r.affinity - before, 5f, "a single chat moves a bond by a few points at most");
                }
                TestSupport.LiveDays(sim, 1);
                if (sim.state.meta.gameOver) break;
            }
            foreach (var f in friends)
            {
                var r = p.GetRelationship(f.id);
                if (!f.alive) continue;
                Assert.GreaterOrEqual(r.affinity, 55f, f.firstName + " is still a friend");
                Assert.IsTrue(r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend, f.firstName + ": " + r.kind);
            }
            // Neglect: a friend without any contact (not even passing ones) cools down week after week.
            var lost = p.GetRelationship(neglected.id);
            lost.affinity = 60f;
            lost.kind = RelationKind.Friend;
            lost.lastDay = sim.Today;
            for (int week = 1; week <= 10; week++) sim.relationships.WeekTick(sim.Today + week * GameCalendar.DaysPerWeek);
            Assert.Less(lost.affinity, 45f, "ten weeks without contact");
            Assert.Greater(lost.affinity, 20f, "but not wiped out at once");
        }

        [Test]
        public void ASaveFromTheLongYearIsRejected()
        {
            var sim = TestSupport.NewGame();
            string json = SaveSerializer.ToJson(sim).Replace("\"version\":" + SaveSerializer.Version, "\"version\":1");
            StringAssert.Contains("\"version\":1", json);
            Assert.Throws<FormatException>(() => SaveSerializer.FromJson(json));
            var storage = new MemoryStorage();
            storage.Write(SaveSerializer.DefaultSlot, json);
            Assert.IsNull(SaveSerializer.ReadSummary(storage), "the start screen does not offer to continue it");
            Assert.Throws<FormatException>(() => SaveSerializer.Load(TestSupport.Content(), storage));
        }

        [Test]
        public void AdvanceTimeOffersNoMonths()
        {
            var names = Enum.GetNames(typeof(SkipKind));
            CollectionAssert.AreEquivalent(new[] { "RestOfDay", "NextDay", "Week", "Year", "UntilBirthday", "UntilEvent" }, names);
            foreach (SkipKind k in Enum.GetValues(typeof(SkipKind))) StringAssert.DoesNotContain("mês", LifeSkipper.Label(k));
            var sim = TestSupport.NewGame(5);
            sim.skipper.Begin(SkipKind.Week);
            while (!sim.skipper.Step()) { }
            if (!sim.events.HasPending)
            {
                Assert.IsTrue(GameCalendar.IsSeasonStart(sim.Today), "a week ends on the Monday that opens the next season");
                Assert.AreEqual(6 * 60, GameCalendar.MinuteOfDay(sim.Now));
            }
        }
    }
}
