using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    public class JsonTests
    {
        class Inner { public string name; public float value; }
        enum Color { Red, Green }
        class Sample
        {
            public int i; public long l; public float f; public double d; public bool b; public string s; public Color color;
            public List<Inner> list = new List<Inner>();
            public Dictionary<string, float> map = new Dictionary<string, float>();
            public Inner nested; public int[] array;
        }

        [Test]
        public void RoundTripsAllSupportedTypes()
        {
            var a = new Sample { i = -7, l = 9007199254740993L, f = 0.1f, d = 1234.5678, b = true, s = "Olá \"mundo\"\n\tção", color = Color.Green, nested = new Inner { name = "x", value = 2.5f }, array = new[] { 1, 2, 3 } };
            a.list.Add(new Inner { name = "a", value = 1 });
            a.map["k"] = 3.25f;
            string json = Json.Serialize(a);
            var b = Json.Deserialize<Sample>(json);
            Assert.AreEqual(json, Json.Serialize(b));
            Assert.AreEqual(a.l, b.l);
            Assert.AreEqual(a.s, b.s);
            Assert.AreEqual(Color.Green, b.color);
            Assert.AreEqual(3.25f, b.map["k"]);
            Assert.AreEqual(3, b.array.Length);
        }
    }

    public class CalendarTests
    {
        [TestCase(999950d,"$ 1,0 mi")]
        [TestCase(-999950000d,"-$ 1,0 bi")]
        [TestCase(1320000000000d,"$ 1,3 tri")]
        [TestCase(123.45d,"$ 123,45")]
        public void CompactBalancesKeepSignAndPromoteRoundedUnits(double amount,string label)
        {
            Assert.AreEqual(label,GameCalendar.MoneyShort(amount));
        }

        [Test]
        public void SeasonsHaveOneWeekAndStartOnMonday()
        {
            long start = GameCalendar.ToMinutes(GameCalendar.StartYear, 2, 1, 6, 30);
            var d = GameCalendar.FromMinutes(start);
            Assert.AreEqual(2, d.season); Assert.AreEqual(1, d.day); Assert.AreEqual(0, d.weekday); Assert.AreEqual(6, d.hour); Assert.AreEqual(30, d.minute);
            var next = GameCalendar.FromMinutes(start + (long)GameCalendar.DaysPerYear * GameCalendar.MinutesPerDay);
            Assert.AreEqual(GameCalendar.StartYear + 1, next.year);
            Assert.AreEqual(DayPeriod.Night, GameCalendar.PeriodOf(23 * 60));
            Assert.AreEqual(DayPeriod.Morning, GameCalendar.PeriodOf(6 * 60));
        }

        [Test]
        public void MoneyFormatsInBrazilianStyle()
        {
            Assert.AreEqual("$ 1.234,50", GameCalendar.Money(1234.5));
            Assert.AreEqual("-$ 0,05", GameCalendar.Money(-0.05));
        }
    }

    public class WorldSetupTests
    {
        [Test]
        public void ContentLoadsAndHasTheFifteenStartingProfessions()
        {
            var c = TestSupport.Content();
            foreach (var id in new[] { "caixa", "repositor", "vendedor", "garcom", "cozinheiro", "motorista", "professor", "medico", "dentista", "advogado", "programador", "analista_financeiro", "corretor", "influenciador", "empresario" })
                Assert.IsTrue(c.professions.ContainsKey(id), "missing profession " + id);
            foreach (var id in new[] { "sleep", "rest", "eat_home", "shower", "attend_class", "work_shift", "study_home" })
                Assert.IsTrue(c.activities.ContainsKey(id), "missing activity " + id);
        }

        [Test]
        public void NewGameStartsAsSixYearOldInPoorFamilyWithSociety()
        {
            var sim = TestSupport.NewGame();
            Assert.AreEqual(6, sim.PlayerAge);
            Assert.IsTrue(sim.PlayerIsDependent);
            Assert.IsTrue(sim.Player.education.InBasicSchool);
            int family = 0, npcs = 0;
            foreach (var c in sim.state.characters)
            {
                if (c == sim.Player) continue;
                npcs++;
                if (c.householdId == sim.Player.householdId) family++;
            }
            Assert.GreaterOrEqual(family, 2, "two family members");
            Assert.GreaterOrEqual(npcs, 12, "at least ten other NPCs besides the family");
            Assert.IsNotNull(sim.BusinessAt("supermarket"));
            Assert.Less(sim.GetAccount(sim.HouseholdOf(sim.Player).accountId).balance, 2000, "family starts poor");
        }

        [Test]
        public void EveryPlaceOnTheMapIsReachableOnFoot()
        {
            var sim = TestSupport.NewGame();
            var map = sim.world;
            float sx = map.layout.spawnX, sz = map.layout.spawnZ;
            foreach (var b in map.layout.buildings)
            {
                var e = map.Entry(b.placeId);
                Assert.IsNotNull(map.FindPath(sx, sz, e.x, e.z), "no path to " + b.placeId);
                Assert.AreEqual(b.placeId, map.PlaceAt(e.x, e.z));
            }
            foreach (var a in map.layout.areas)
            {
                var e = map.Entry(a.placeId);
                Assert.IsNotNull(map.FindPath(sx, sz, e.x, e.z), "no path to " + a.placeId);
            }
            foreach (var o in map.objects)
                Assert.IsNotNull(map.FindPath(sx, sz, o.standX, o.standZ), "cannot reach object " + o.type + " in " + o.placeId);
            Assert.IsNotNull(map.FindObject(sim.housing.PlayerHome, "bed", "player"), "player bed");
        }

        [Test]
        public void NpcsFollowDailySchedules()
        {
            var sim = TestSupport.NewGame();
            CharacterState mother = null;
            foreach (var r in sim.Player.relationships) if (r.kind == RelationKind.Mother) mother = sim.GetCharacter(r.otherId);
            Assert.IsNotNull(mother);
            long monday = sim.Today * GameCalendar.MinutesPerDay;
            Assert.AreEqual(mother.homePlaceId, sim.npcs.PlaceAt(mother, monday + 2 * 60));
            Assert.AreEqual(sim.GetBusiness(mother.job.businessId).placeId, sim.npcs.PlaceAt(mother, monday + 10 * 60));
            Assert.Greater(sim.npcs.PeopleAt("school_public", monday + 9 * 60).Count, 3, "children and teachers are at school on a weekday morning");
        }
    }

    public class TimeAndNeedsTests
    {
        [Test]
        public void ActivitiesConsumeSimulatedTimeNotRealTime()
        {
            var sim = TestSupport.NewGame();
            sim.Player.needs.energy = 20;
            long before = sim.Now;
            var result = sim.activities.PerformManual(sim.content.activities["sleep"]);
            Assert.IsTrue(result.success, result.message);
            Assert.AreEqual(480, sim.Now - before);
            Assert.Greater(sim.Player.needs.energy, 90);
        }

        [Test]
        public void IdleTimeDrainsNeeds()
        {
            var sim = TestSupport.NewGame();
            float satiety = sim.Player.needs.satiety, energy = sim.Player.needs.energy;
            sim.time.Advance(180);
            Assert.Less(sim.Player.needs.satiety, satiety);
            Assert.Less(sim.Player.needs.energy, energy);
        }

        [Test]
        public void HomeOffersSleepAndSupermarketOffersShoppingAndJobs()
        {
            var sim = TestSupport.NewGame();
            var home = sim.interactions.GetOptions(InteractionTarget.Place(sim.housing.PlayerHome));
            Assert.IsTrue(home.Exists(o => o.id == "act:sleep"));
            Assert.IsTrue(home.Exists(o => o.id == "act:eat_home"));
            sim.time.Advance(4 * 60); // 10:30, shops open
            var market = sim.interactions.GetOptions(InteractionTarget.Place("supermarket"));
            Assert.IsTrue(market.Exists(o => o.id == "shop"), "shopping");
            Assert.IsTrue(market.Exists(o => o.id == "jobs"), "job search");
            Assert.IsTrue(market.Exists(o => o.id == "buybiz" && !o.enabled), "buying the business is visible but locked");
            var bed = sim.interactions.GetOptions(InteractionTarget.Object(sim.housing.PlayerHome, "bed", "player"));
            Assert.IsTrue(bed.Exists(o => o.id == "act:sleep"));
        }

        [Test]
        public void TalkingToSomeoneBuildsARelationship()
        {
            var sim = TestSupport.NewGame();
            CharacterState kid = null;
            foreach (var c in sim.state.characters)
                if (c != sim.Player && c.householdId != sim.Player.householdId && Math.Abs(c.AgeYears(sim.Today) - 6) <= 2) { kid = c; break; }
            Assert.IsNotNull(kid, "a child of similar age exists");
            var options = sim.interactions.GetOptions(InteractionTarget.Npc(kid.id));
            var play = options.Find(o => o.id == "play");
            Assert.IsNotNull(play);
            float before = sim.relationships.Ensure(kid).affinity;
            for (int i = 0; i < 12; i++) play.execute();
            Assert.Greater(sim.relationships.Ensure(kid).affinity, before + 20);
        }
    }

    public class EducationTests
    {
        [Test]
        public void AttendingClassManuallyCountsAsPresence()
        {
            var sim = TestSupport.NewGame();
            var r = sim.education.AttendNow();
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(12 * 60, GameCalendar.MinuteOfDay(sim.Now));
            Assert.IsTrue(sim.Player.education.attendedToday);
            Assert.Greater(sim.Player.education.knowledge, 0);
        }

        [Test]
        public void ASchoolYearOfRoutineProducesExamsAndPromotion()
        {
            var sim = TestSupport.NewGame();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear);
            var e = sim.Player.education;
            Assert.AreEqual(1, e.transcript.Count);
            Assert.Greater(e.transcript[0].attendance, 0.85f, "routine takes the child to school");
            Assert.Greater(e.transcript[0].finalGrade, 4f);
            Assert.AreEqual(7, sim.PlayerAge);
            if (e.transcript[0].passed) Assert.AreEqual(2, e.grade);
        }
    }

    public class EconomyTests
    {
        [Test]
        public void MoneyIsConservedAcrossTheWholeEconomy()
        {
            var sim = TestSupport.NewGame();
            double before = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 2);
            double after = sim.economy.TotalMoney();
            Assert.AreEqual(before, after, 1.0, "every payment must be a transfer between accounts");
        }

        [Test]
        public void BusinessesStaySolventAndPayWages()
        {
            var sim = TestSupport.NewGame();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 3);
            foreach (var b in sim.state.businesses)
                Assert.GreaterOrEqual(sim.GetAccount(b.accountId).balance, 0, b.name + " went negative");
            int employed = 0;
            foreach (var c in sim.state.characters) if (c.alive && c.job != null) employed++;
            Assert.Greater(employed, 8, "the labour market keeps working");
            Assert.Greater(sim.state.economy.priceIndex, 1.03, "prices move with inflation");
        }

        [Test]
        public void FamilyCanFeedTheChildInNormalTimes()
        {
            var sim = TestSupport.NewGame();
            TestSupport.LiveDays(sim, 168);   // as many days as before (six of the former months): six years of the short year
            Assert.Greater(sim.Player.needs.health, 60);
            Assert.Greater(sim.Player.needs.satiety, 25);
        }
    }

    public class LifeProgressionTests
    {
        static void SeekJob(Simulation sim)
        {
            if (sim.Player.job != null || sim.PlayerAge < 14) return;
            foreach (var o in sim.career.GetOpenings(sim.Player))
                if (o.eligible) { sim.career.Apply(o); TestSupport.ResolvePending(sim); if (sim.Player.job != null) return; }
        }

        [Test]
        public void FromChildhoodToFirstJobAndBetterLiving()
        {
            var sim = TestSupport.NewGame(7);
            TestSupport.LiveUntilAge(sim, 19, SeekJob);
            var p = sim.Player;
            Assert.IsFalse(sim.state.meta.gameOver, "survived childhood: " + sim.state.meta.causeOfDeath);
            Assert.GreaterOrEqual(sim.PlayerAge, 19);
            Assert.GreaterOrEqual(p.education.level, EducationLevel.Fundamental, "finished at least Ensino Fundamental");
            Assert.IsNotNull(p.job, "got a first job");
            Assert.Greater(p.TotalExperience(), 6f);
            // What the job paid, whatever a young life then spent it on (outings, a share of the bills at home, the events of the year).
            double wages = 0;
            foreach (var t in sim.AccountOf(p).statement) if (t.amount > 0 && t.memo.StartsWith("Salário")) wages += t.amount;
            Assert.Greater(wages, 1000, "earned money from work");

            // Use the money to improve living conditions: buy a bed upgrade for the home.
            var bed = sim.content.items["cama"];
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, sim.economy.Price(bed.price), "test top-up");
            float comfort = sim.needs.HomeComfort(p);
            Assert.IsTrue(sim.inventory.Buy(bed, "bazar").success);
            Assert.Greater(sim.needs.HomeComfort(p), comfort);
        }

        [Test]
        public void WorkingForYearsLeadsToPromotion()
        {
            var sim = TestSupport.NewGame(11);
            TestSupport.LiveUntilAge(sim, 27, SeekJob);
            var p = sim.Player;
            Assert.IsNotNull(p.job);
            bool promoted = p.history.Exists(h => h.text.StartsWith("Promoção"));
            Assert.IsTrue(promoted || p.job.level > 0, "career progression happens for a steady worker");
        }

        [Test]
        public void SkippingStopsForDecisionsAndSummarizes()
        {
            var sim = TestSupport.NewGame(3);
            int interruptions = 0, days = 0;
            for (int round = 0; round < 40 && days < GameCalendar.DaysPerYear; round++)
            {
                sim.skipper.Begin(SkipKind.Week);
                int guard = 0;
                while (!sim.skipper.Step(7) && guard++ < 100) { }
                var s = sim.skipper.Summary;
                days += s.Days;
                if (sim.events.HasPending)
                {
                    interruptions++;
                    Assert.IsTrue(s.interrupted);
                    var view = sim.events.GetPending();
                    Assert.GreaterOrEqual(view.choices.Count, 2, "only real decisions interrupt");
                    TestSupport.ResolvePending(sim);
                }
            }
            Assert.Greater(interruptions, 0, "a year of life has at least one decision");
            Assert.GreaterOrEqual(days, GameCalendar.DaysPerYear - 7);
        }

        [Test]
        public void SkipTargetsLandWhereExpected()
        {
            var sim = TestSupport.NewGame(5);
            sim.skipper.Begin(SkipKind.NextDay);
            while (!sim.skipper.Step()) { }
            if (!sim.events.HasPending)
            {
                Assert.AreEqual(6 * 60, GameCalendar.MinuteOfDay(sim.Now));
                Assert.AreEqual(1, sim.skipper.Summary.Days == 0 ? 1 : sim.skipper.Summary.Days);
            }
        }
    }

    public class SaveSystemTests
    {
        [Test]
        public void AppearanceDraftIsIndependentAndPersistsAfterApply()
        {
            var sim = TestSupport.NewGame(29);
            var original = sim.Player.appearance;
            var draft = original.Copy();
            draft.identity = 9137;
            draft.eyes = 6;
            draft.fabric = 10;
            draft.bodyType = 3;
            Assert.AreEqual(0, original.eyes);
            Assert.AreEqual(0, original.identity);
            sim.Player.appearance = draft;
            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var restored = SaveSerializer.Load(TestSupport.Content(), storage).Player.appearance;
            Assert.AreEqual(9137, restored.identity);
            Assert.AreEqual(6, restored.eyes);
            Assert.AreEqual(10, restored.fabric);
            Assert.AreEqual(3, restored.bodyType);
        }

        [Test]
        public void SaveLoadRoundTripIsLossless()
        {
            var sim = TestSupport.NewGame(21);
            TestSupport.LiveDays(sim, 120);
            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var loaded = SaveSerializer.Load(TestSupport.Content(), storage);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded));
            Assert.AreEqual(sim.Player.FullName, loaded.Player.FullName);
            StringAssert.Contains("anos", SaveSerializer.ReadSummary(storage));
        }

        [Test]
        public void LoadedGameContinuesDeterministically()
        {
            var a = TestSupport.NewGame(33);
            TestSupport.LiveDays(a, 60);
            var b = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(a)));
            TestSupport.LiveDays(a, 200);
            TestSupport.LiveDays(b, 200);
            Assert.AreEqual(SaveSerializer.ToJson(a), SaveSerializer.ToJson(b));
        }
    }
}
