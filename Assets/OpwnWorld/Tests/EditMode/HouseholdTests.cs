using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Household routines: the activity catalogue, bundles, upkeep meters, autopilot, neglect and saving.</summary>
    [TestFixture]
    public class HouseholdTests
    {
        static readonly HashSet<string> ObjectTypes = new HashSet<string>
        {
            "bed", "crib", "sofa", "armchair", "chair", "table", "desk", "computer", "tv", "bookshelf", "wardrobe", "nightstand", "mirror",
            "fridge", "stove", "kitchen_sink", "microwave", "toilet", "sink", "shower", "bathtub", "washer", "clothesline", "trash_bin",
            "plant", "rug", "lamp", "toy_box", "pet_bed", "shelf", "counter", "checkout", "board", "teacher_desk", "crate", "treadmill",
            "weights", "exercise_bike", "yoga_mat", "bar_counter", "bar_stool", "pool_table", "arcade", "stage", "salon_chair",
            "hospital_bed", "exam_table", "atm", "vending_machine", "display_case", "clothes_rack", "cinema_seat", "cinema_screen", "locker",
            // outdoor props of the original city that older activities already use
            "bench", "fountain", "playground", "busstop", "fountain_grand", "gazebo"
        };

        static readonly HashSet<string> PlaceTypes = new HashSet<string>
        {
            "home", "residential", "school", "supermarket", "plaza", "shop", "restaurant", "bus_stop", "bank", "hospital", "college",
            "office_law", "tech", "transport", "realestate", "clinic", "pharmacy", "bakery", "salon", "garage", "construction", "garment",
            "delivery", "condominium", "security", "accounting", "callcenter", "agency", "newsroom", "venue", "health_post", "daycare",
            "city_hall", "police", "fire_station", "courthouse", "gym", "bar", "cafe", "pizzeria", "ice_cream", "butcher", "greengrocer",
            "convenience", "barber", "laundromat", "pet_shop", "vet", "bookstore", "stationery", "hardware", "gas_station", "post_office",
            "library", "cinema", "nightclub", "mall", "park", "sports_court", "pool_club", "clothing_store", "electronics_store",
            "furniture_store", "toy_store", "car_dealer", "hotel", "museum", "theater", "private_school", "community_center", "spa", "coworking"
        };

        static readonly string[] Frequencies = { "", "several_daily", "daily", "weekly", "yearly", "occasional" };   // no months in the short year

        // ------------------------------------------------------------------------------------------------ content

        [Test]
        public void ActivitiesUseKnownVocabularyAndValidAges()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.activityList.Count, 120, "the catalogue should be large");
            foreach (var a in content.activityList)
            {
                string who = "activity '" + a.id + "': ";
                foreach (var place in a.places)
                    Assert.IsTrue(ObjectTypes.Contains(place) || PlaceTypes.Contains(place) || content.placeTypes.ContainsKey(place), who + "unknown place or object '" + place + "'");
                Assert.GreaterOrEqual(a.minAge, 0, who + "minAge");
                Assert.LessOrEqual(a.minAge, a.maxAge, who + "age range is empty");
                Assert.Greater(a.minutes, 0, who + "minutes");
                Assert.GreaterOrEqual(a.cost, 0f, who + "cost");
                Assert.Contains(a.frequency, Frequencies, who + "frequency '" + a.frequency + "'");
                if (a.category != "") Assert.IsTrue(ActivityCategories.Known(a.category), who + "category '" + a.category + "'");
                foreach (var kv in a.household) CollectionAssert.Contains(HouseholdSystem.Meters, kv.Key, who + "household key");
                if (a.autopilotFor != "") CollectionAssert.Contains(HouseholdSystem.Meters, a.autopilotFor, who + "autopilotFor");
                foreach (var kv in a.needs) CollectionAssert.Contains(Needs.Keys, kv.Key, who + "need key");
                foreach (var e in a.effects)
                    if (e.type == "need") CollectionAssert.Contains(Needs.Keys, e.key, who + "effect need key");
                if (a.openFrom >= 0) Assert.Less(a.openFrom, a.openTo, who + "opening hours");
                if (a.requiresItem != "") Assert.IsTrue(content.items.ContainsKey(a.requiresItem), who + "required item");
                // A home chore must stay reachable even when the object it names is missing from the house.
                bool homeOnly = a.places.Count > 0 && a.places.TrueForAll(p => !content.placeTypes.ContainsKey(p) || p == "home");
                bool allHomeObjects = a.places.Count > 0 && a.places.TrueForAll(p => p == "home" || HomeObjects.Contains(p));
                if (a.frequency != "" && homeOnly && allHomeObjects) CollectionAssert.Contains(a.places, "home", who + "needs the home fallback");
            }
        }

        static readonly HashSet<string> HomeObjects = new HashSet<string>
        {
            "bed", "crib", "sofa", "armchair", "chair", "table", "desk", "computer", "tv", "bookshelf", "wardrobe", "nightstand", "mirror",
            "fridge", "stove", "kitchen_sink", "microwave", "toilet", "sink", "shower", "bathtub", "washer", "clothesline", "trash_bin",
            "plant", "rug", "lamp", "toy_box", "pet_bed", "shelf", "counter", "locker"
        };

        [Test]
        public void BundlesReferenceExistingActivities()
        {
            var content = TestSupport.Content();
            int bundles = 0;
            foreach (var b in content.activityList)
            {
                if (!b.IsBundle) continue;
                bundles++;
                int total = 0;
                foreach (var id in b.bundle)
                {
                    Assert.IsTrue(content.activities.TryGetValue(id, out var m), "bundle '" + b.id + "' names unknown activity '" + id + "'");
                    Assert.IsFalse(m.IsBundle, "bundles do not nest ('" + id + "' in '" + b.id + "')");
                    total += m.minutes;
                }
                Assert.AreEqual(total, b.minutes, "bundle '" + b.id + "' lasts as long as its steps");
                Assert.AreEqual("rotinas", b.category, b.id);
            }
            Assert.GreaterOrEqual(bundles, 8);
            foreach (var id in new[] { "rotina_manha", "rotina_noite", "faxina_casa", "dia_mercado" })
                Assert.IsTrue(content.activities.ContainsKey(id), id);
        }

        [Test]
        public void EveryUpkeepMeterHasAnAutopilotChore()
        {
            var content = TestSupport.Content();
            foreach (var m in HouseholdSystem.Meters)
            {
                var chore = content.activityList.Find(a => a.autopilotFor == m);
                Assert.IsNotNull(chore, "no autopilot activity for " + m);
                Assert.Greater(chore.household.TryGetValue(m, out var v) ? v : 0, 10f, m + " chore must lift its own meter");
            }
        }

        [Test]
        public void CatalogueRowsAllPointToSomethingThatExists()
        {
            var content = TestSupport.Content();
            string root = Path.GetFullPath(Path.Combine(TestSupport.ContentDir(), "..", "..", "..", ".."));
            string path = Path.Combine(root, "Docs", "ROTINAS.md");
            Assert.IsTrue(File.Exists(path), path);
            var apps = new HashSet<string>();
            foreach (var a in content.apps) apps.Add(a.id);
            var rowRx = new Regex(@"^\| [a-z]{3}\d+ \| .+ \| ([abcd]) \| (.+) \|$");
            var idRx = new Regex(@"`([^`]+)`");
            int rows = 0;
            foreach (var line in File.ReadAllLines(path))
            {
                var m = rowRx.Match(line);
                if (!m.Success) continue;
                rows++;
                string kind = m.Groups[1].Value;
                var ids = new List<string>();
                foreach (Match x in idRx.Matches(m.Groups[2].Value)) ids.Add(x.Groups[1].Value);
                Assert.IsNotEmpty(ids, line);
                string what = m.Groups[2].Value;
                switch (kind)
                {
                    case "a":
                        Assert.IsTrue(content.activities.ContainsKey(ids[0]), "activity " + line);
                        Assert.IsFalse(content.activities[ids[0]].IsBundle, line);
                        break;
                    case "b":
                        Assert.AreEqual(2, ids.Count, line);
                        Assert.IsTrue(content.activities.TryGetValue(ids[0], out var bundle) && bundle.IsBundle, "bundle " + line);
                        Assert.Contains(ids[1], bundle.bundle, line);
                        break;
                    case "c":
                        if (what.StartsWith("medidor")) CollectionAssert.Contains(HouseholdSystem.Meters, ids[0], line);
                        else CollectionAssert.Contains(Needs.Keys, ids[0], line);
                        break;
                    case "d":
                        if (what.StartsWith("app")) CollectionAssert.Contains(apps, ids[0], line);
                        else Assert.IsTrue(content.events.ContainsKey(ids[0]), "event " + line);
                        break;
                }
            }
            Assert.GreaterOrEqual(rows, 300, "the catalogue must be exhaustive");
        }

        [Test]
        public void HomeOffersBundlesAndFoldsChoresIntoAreas()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var options = sim.interactions.GetOptions(InteractionTarget.Place(sim.housing.PlayerHome));
            Assert.IsTrue(options.Exists(o => o.id == "act:rotina_manha"), "morning routine bundle");
            Assert.IsTrue(options.Exists(o => o.id == "act:faxina_casa"), "cleaning bundle");
            Assert.IsTrue(options.Exists(o => o.id == "house_state"), "state of the home");
            Assert.IsTrue(options.Exists(o => o.id == "cat:casa"), "chores folded into an area");
            Assert.Less(options.Count, 50, "the list of a home stays readable");
            var folder = options.Find(o => o.id == "cat:casa");
            var inside = folder.children();
            Assert.IsTrue(inside.Exists(o => o.id == "act:limpar_casa"));
        }

        // ------------------------------------------------------------------------------------------------ by hand

        static void ForceAdult(Simulation sim)
        {
            // Test shortcut: the player becomes an adult head of a one-person home without playing 18 years.
            var p = sim.Player;
            p.birthDay = sim.Today - 25L * GameCalendar.DaysPerYear;
            var old = sim.HouseholdOf(p);
            if (old != null) old.memberIds.Remove(p.id);
            var h = new HouseholdState { id = sim.NewId("hh"), name = "Casa de teste", accountId = p.accountId, homePlaceId = old != null ? old.homePlaceId : "", foodStock = 6 };
            h.memberIds.Add(p.id);
            sim.Register(h);
            p.householdId = h.id;
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 20000, "Teste");
        }

        /// <summary>Gives the player a shift job (work blocks take the free time the autopilot would use).</summary>
        static void Employ(Simulation sim)
        {
            var prof = sim.content.professions["caixa"];
            foreach (var b in sim.state.businesses)
            {
                var t = sim.content.TypeOf(b.placeId);
                if (t != null && t.jobs.Exists(j => j.profession == "caixa")) { sim.career.Hire(sim.Player, b, prof, 0, false, false); return; }
            }
        }

        [Test]
        public void MorningRoutineRunsItsStepsWithOneTap()
        {
            var sim = TestSupport.NewGame();
            var bundle = sim.content.activities["rotina_manha"];
            sim.Player.needs.hygiene = 20;
            long before = sim.Now;
            var r = sim.activities.PerformManual(bundle);
            Assert.IsTrue(r.success, r.message);
            Assert.Greater(sim.Now - before, 30, "several steps took time");
            Assert.Greater(sim.Player.needs.hygiene, 60f, "shower and teeth");
        }

        [Test]
        public void ChoresDoneByHandLiftTheirMeterMoreThanTheAutopilotDoes()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            var wash = sim.content.activities["lavar_louca"];
            u.dishes = 10;
            float baseline = u.dishes;
            var r = sim.activities.PerformManual(wash);
            Assert.IsTrue(r.success);
            float byHand = u.dishes - baseline;
            Assert.Greater(byHand, 50f);
            Assert.IsTrue(r.deltas.Exists(d => d.Contains("Louça")), "the result mentions the home");
            u.dishes = 10;
            sim.activities.Perform(wash, wash.minutes);
            Assert.Less(u.dishes - 10f, byHand, "the autopilot gets the minimum");
        }

        [Test]
        public void TidyHomeIsBetterThanMessyHomeForSleepAndMood()
        {
            var tidy = TestSupport.NewGame();
            var messy = TestSupport.NewGame();
            foreach (var s in new[] { tidy, messy }) ForceAdult(s);
            foreach (var m in HouseholdSystem.Meters) { tidy.household.OfPlayer().Set(m, 95); messy.household.OfPlayer().Set(m, 5); }
            Assert.Greater(tidy.needs.HomeComfort(tidy.Player), messy.needs.HomeComfort(messy.Player));
            Assert.Greater(tidy.needs.SleepQuality(tidy.Player), messy.needs.SleepQuality(messy.Player));
        }

        // ------------------------------------------------------------------------------------------------ neglect

        static long NextDayOf(Simulation sim, int weekday)
        {
            long d = sim.Today + 1;
            while (GameCalendar.Weekday(d) != weekday || GameCalendar.IsSeasonStart(d)) d++;
            return d;
        }

        [Test]
        public void NeglectHurtsHygieneMoodStressAndHealth()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            var n = sim.Player.needs;
            n.hygiene = 80; n.happiness = 80; n.stress = 10; n.health = 90;
            foreach (var m in HouseholdSystem.Meters) u.Set(m, 0);
            long day = NextDayOf(sim, 2);
            for (int i = 0; i < 10; i++) sim.household.DayEnded(day + i * 28);   // Wednesdays: no visitors, never the first day of a season
            Assert.Less(n.hygiene, 60f, "no clean clothes, no soap, a dirty bathroom");
            Assert.Less(n.happiness, 70f);
            Assert.Greater(n.stress, 15f);
            Assert.Less(n.health, 90f, "pests and filth");
            Assert.GreaterOrEqual(n.health, 5f, "neglect alone never kills");
            Assert.Greater(u.pestDays, 2);
        }

        [Test]
        public void TidyHomeGivesAReward()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            var n = sim.Player.needs;
            n.happiness = 50; n.stress = 50;
            foreach (var m in HouseholdSystem.Meters) u.Set(m, 100);
            sim.household.DayEnded(NextDayOf(sim, 2));
            Assert.Greater(n.happiness, 50f);
            Assert.Less(n.stress, 50f);
        }

        [Test]
        public void UnattendedPapersCostALateFeeAndMoneyIsConserved()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney;
            u.paperwork = 5;
            long seasonStart = (sim.Today / GameCalendar.DaysPerSeason + 2) * GameCalendar.DaysPerSeason;
            sim.household.DayEnded(seasonStart);
            Assert.Less(sim.PlayerMoney, money, "late fee");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void ExpensiveBreakdownWhenRepairsAreNeglected()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney;
            for (int week = 2; week < 40 && sim.PlayerMoney >= money; week++)
            {
                u.maintenance = 5;
                sim.household.DayEnded((sim.Today / GameCalendar.DaysPerSeason + week) * GameCalendar.DaysPerSeason);
            }
            Assert.Less(sim.PlayerMoney, money, "an emergency repair eventually costs money");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void MessyHomeWearsDownFamilyAndFriendsOnSaturdays()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            // The player's own mother (the starting family) is the one who minds the mess.
            foreach (var m in HouseholdSystem.Meters) u.Set(m, 0);
            float Mother()
            {
                foreach (var r in sim.Player.relationships) if (r.kind == RelationKind.Mother) return r.affinity;
                return -1;
            }
            float before = Mother();
            if (before < 0) Assert.Inconclusive("no mother in this seed");
            sim.household.DayEnded(NextDayOf(sim, 5));
            Assert.Less(Mother(), before);
        }

        [Test]
        public void ChildrenLiveInAHomeKeptByTheirParents()
        {
            var sim = TestSupport.NewGame();
            Assert.IsTrue(sim.PlayerIsDependent);
            var u = sim.household.OfPlayer();
            float sum = 0;
            int days = 0;
            TestSupport.LiveDays(sim, 3 * GameCalendar.DaysPerYear, s => { sum += HouseholdSystem.Tidy(s.household.OfPlayer()); days++; });
            Assert.Greater(sum / days, 40f, "average tidiness of the family home");
        }

        // ------------------------------------------------------------------------------------------------ autopilot

        static void YearOnAutopilot(float discipline, out float avgTidy, out float minMeter, out float minHealth, out float avgHygiene, out double moneySpent)
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            Employ(sim);
            sim.Player.attr.discipline = discipline;
            double total = sim.economy.TotalMoney();
            double start = sim.PlayerMoney;
            float tidySum = 0, hygSum = 0; int days = 0;
            float min = 100, hp = 100;
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear, s =>
            {
                s.Player.attr.discipline = discipline;   // keep the test about the setting, not about training
                var u = s.household.OfPlayer();
                tidySum += HouseholdSystem.Tidy(u);
                hygSum += s.Player.needs.hygiene;
                days++;
                foreach (var m in HouseholdSystem.Meters) min = Math.Min(min, u.Get(m));
                hp = Math.Min(hp, s.Player.needs.health);
            });
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "money is conserved");
            avgTidy = tidySum / days;
            minMeter = min;
            minHealth = hp;
            avgHygiene = hygSum / days;
            moneySpent = start - sim.PlayerMoney;
        }

        [Test]
        public void AYearOnAutopilotKeepsTheHomeAndTheNeedsInSaneBounds()
        {
            YearOnAutopilot(30f, out float tidy, out float minMeter, out float minHealth, out float hygiene, out _);
            Assert.Greater(tidy, 40f, "average tidiness");
            Assert.Greater(minMeter, 0f, "no meter bottoms out");
            Assert.Greater(minHealth, 30f, "health");
            Assert.Greater(hygiene, 35f, "hygiene");
        }

        [Test]
        public void DisciplineMakesTheAutopilotKeepAnOrderlierHome()
        {
            YearOnAutopilot(15f, out float low, out _, out _, out _, out _);
            YearOnAutopilot(85f, out float high, out float minHigh, out _, out _, out _);
            Assert.Greater(high, low, "a disciplined character keeps a tidier home");
            Assert.Greater(minHigh, 0f);
            Assert.Greater(low, 25f, "even a careless character never lives in a pigsty on autopilot");
        }

        [Test]
        public void LifeSkipperRunsTheHouseholdToo()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            sim.skipper.Begin(SkipKind.Year);
            int guard = 0;
            while (!sim.skipper.Step(30) && guard++ < 100) TestSupport.ResolvePending(sim);
            Assert.Greater(HouseholdSystem.Tidy(u), 25f);
            Assert.IsFalse(sim.state.meta.gameOver);
        }

        [Test]
        public void RoutineCanScheduleABundleAndItFillsTheBlock()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            sim.routine.SetSlot(2, DayPeriod.Evening, "rotina_noite");
            Assert.AreEqual("rotina_noite", sim.routine.GetSlot(2, DayPeriod.Evening));
            // Wednesday 18:00 to 22:00 must end exactly at 22:00.
            long wednesday = 2;
            while (GameCalendar.Weekday(wednesday) != 2 || wednesday < sim.Today) wednesday++;
            long at = wednesday * GameCalendar.MinutesPerDay + 18 * 60;
            // Life events are frequent in the short year: answer them so the routine can go on.
            for (int i = 0; i < 20 && sim.Now < at; i++) { sim.routine.RunUntil(at); TestSupport.ResolvePending(sim); }
            for (int i = 0; i < 20 && sim.Now < at + 4 * 60; i++) { sim.routine.RunUntil(at + 4 * 60); TestSupport.ResolvePending(sim); }
            Assert.AreEqual(wednesday * GameCalendar.MinutesPerDay + 22 * 60, sim.Now);
        }

        // ------------------------------------------------------------------------------------------------ saving

        [Test]
        public void SaveAndLoadKeepTheHouseholdState()
        {
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            var u = sim.household.OfPlayer();
            float v = 11;
            foreach (var m in HouseholdSystem.Meters) u.Set(m, v += 7.5f);
            u.pestDays = 4;
            u.lastDay = sim.Today;
            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var loaded = SaveSerializer.Load(TestSupport.Content(), storage);
            var u2 = loaded.household.OfPlayer();
            Assert.AreEqual(sim.state.upkeep.Count, loaded.state.upkeep.Count);
            foreach (var m in HouseholdSystem.Meters) Assert.AreEqual(u.Get(m), u2.Get(m), 0.001f, m);
            Assert.AreEqual(4, u2.pestDays);
            Assert.AreEqual(u.householdId, u2.householdId);
        }

        [Test]
        public void OldSavesWithoutUpkeepStillLoad()
        {
            var sim = TestSupport.NewGame();
            sim.state.upkeep.Clear();
            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var loaded = SaveSerializer.Load(TestSupport.Content(), storage);
            Assert.IsNotNull(loaded.household.OfPlayer());
        }

        [Test]
        public void EveryActivityCanBeFoundOrPerformedWithoutThrowing()
        {
            // Smoke test: every activity, tried by hand on an adult with money, either fails politely or succeeds.
            var sim = TestSupport.NewGame();
            ForceAdult(sim);
            sim.Player.attr.discipline = 50;
            foreach (var a in sim.content.activityList)
            {
                if (sim.state.meta.gameOver) break;
                sim.Player.needs.energy = 90;
                sim.Player.needs.health = 90;
                if (a.special == "work" || a.special == "class" || a.places.Count == 0) continue;
                if (sim.activities.CanPerform(a, out _)) Assert.DoesNotThrow(() => sim.activities.PerformManual(a), a.id);
                foreach (var m in HouseholdSystem.Meters)
                {
                    float x = sim.household.OfPlayer().Get(m);
                    Assert.That(x, Is.InRange(0f, 100f), a.id + " " + m);
                }
            }
        }
    }
}
