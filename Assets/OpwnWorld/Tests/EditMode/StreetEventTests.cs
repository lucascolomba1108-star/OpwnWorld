using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Random encounters on the street: content, where and when they appear, answering them, and money.</summary>
    [TestFixture]
    public class StreetEventTests
    {
        static readonly HashSet<string> Markers = new HashSet<string>
        {
            "wallet", "coin", "umbrella", "musician", "stand", "cart", "dog", "cat", "child", "person", "group", "chalk", "box", "table",
            "works", "bike", "birds", "garden"
        };

        static void SetHour(Simulation sim, int hour) =>
            sim.state.clock = sim.Today * GameCalendar.MinutesPerDay + hour * 60;

        [Test]
        public void ContentIsWellFormed()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.streetEvents.Count, 25);
            foreach (var e in content.streetEvents)
            {
                Assert.AreEqual("street", e.context, e.id);
                Assert.IsTrue(Markers.Contains(e.marker), e.id + ": unknown marker " + e.marker);
                Assert.Less(e.hourMin, e.hourMax, e.id);
                Assert.GreaterOrEqual(e.choices.Count, 2, e.id);
                Assert.IsTrue(content.events.ContainsKey(e.id), e.id + " must be resolvable by the event dialog");
                Assert.IsFalse(content.eventList.Contains(e), e.id + " must not be picked by the daily roll");
                // Always one way out that costs nothing and asks nothing.
                bool free = false;
                foreach (var c in e.choices)
                    if (c.conditions.Count == 0 && !c.effects.Exists(f => f.type == "money" && f.value < 0)) free = true;
                Assert.IsTrue(free, e.id + ": needs a choice anyone can take");
                foreach (var c in e.choices)
                    foreach (var f in c.effects)
                    {
                        if (f.type == "need") Assert.Contains(f.key, Needs.Keys, e.id);
                        if (f.type == "attr") Assert.Contains(f.key, Attributes.Keys, e.id);
                    }
            }
        }

        [Test]
        public void EveryDistrictGetsReachableEncountersEveryDay()
        {
            var sim = TestSupport.NewGame();
            var street = new StreetEventSystem(sim);
            var visited = new HashSet<string>();
            foreach (var stop in new List<string>(sim.world.stops))
            {
                // Standing at each neighbourhood's bus stop: the encounters are the ones of that neighbourhood.
                sim.travel.Relocate(stop);
                string sector = sim.travel.Sector;
                if (!visited.Add(sector)) continue;
                Assert.AreEqual(sector, street.Area);
                var rect = sim.world.layout.sectors.Find(x => x.id == sector);
                for (int day = 0; day < 6; day++)
                {
                    sim.state.clock = (sim.Today + 1) * GameCalendar.MinutesPerDay + 12 * 60;
                    var spots = street.Spots();
                    Assert.GreaterOrEqual(spots.Count, StreetEventSystem.MinPerDay - 1, sector + " day " + day);
                    Assert.LessOrEqual(spots.Count, StreetEventSystem.MaxPerDay, sector);
                    var seen = new HashSet<string>();
                    foreach (var s in spots)
                    {
                        Assert.IsTrue(seen.Add(s.def.id), "repeated encounter in one day");
                        int x = (int)Math.Floor(s.x), z = (int)Math.Floor(s.z);
                        Assert.IsTrue(rect.Contains(s.x, s.z), sector + ": " + s.def.id + " outside the neighbourhood");
                        Assert.IsTrue(sim.world.grid.Walkable(x, z), sector + ": " + s.def.id + " on a blocked cell");
                        Assert.IsFalse(sim.world.IsIndoors(s.x, s.z), sector + ": " + s.def.id + " inside a building");
                        var from = sim.world.Entry(stop);
                        Assert.IsNotNull(sim.world.FindPath(from.x, from.z, s.x, s.z), sector + ": " + s.def.id + " cannot be reached");
                    }
                }
            }
            Assert.AreEqual(sim.world.layout.sectors.Count, visited.Count, "every neighbourhood has its own street life");
        }

        [Test]
        public void SameDaySameSpotsAndTheRandomStreamIsUntouched()
        {
            var a = TestSupport.NewGame(7);
            var b = TestSupport.NewGame(7);
            var sa = new StreetEventSystem(a);
            var first = sa.Spots();
            var again = new StreetEventSystem(a).Spots();
            Assert.AreEqual(first.Count, again.Count);
            for (int i = 0; i < first.Count; i++)
            {
                Assert.AreEqual(first[i].def.id, again[i].def.id);
                Assert.AreEqual(first[i].x, again[i].x);
                Assert.AreEqual(first[i].z, again[i].z);
            }
            // Looking at the street must not change the life that follows.
            TestSupport.LiveDays(a, 10);
            TestSupport.LiveDays(b, 10);
            Assert.AreEqual(b.PlayerMoney, a.PlayerMoney, 1e-9);
            Assert.AreEqual(b.Player.needs.happiness, a.Player.needs.happiness, 1e-6);
            Assert.AreEqual(b.Rng.Value(), a.Rng.Value());
        }

        [Test]
        public void AnsweringAnEncounterAppliesItOnceAndKeepsMoneyClosed()
        {
            var sim = TestSupport.NewGame();
            var street = new StreetEventSystem(sim);
            int answered = 0;
            for (int day = 0; day < 12; day++)
            {
                sim.state.clock = (sim.Today + 1) * GameCalendar.MinutesPerDay;
                for (int hour = 6; hour < 23; hour += 2)
                {
                    SetHour(sim, hour);
                    foreach (var spot in new List<StreetSpot>(street.Spots()))
                    {
                        if (!street.IsVisible(spot)) continue;
                        double before = sim.economy.TotalMoney();
                        Assert.IsTrue(street.Trigger(spot.index), spot.def.id);
                        Assert.IsTrue(sim.events.HasPending);
                        var view = sim.events.GetPending();
                        Assert.AreEqual(spot.def.title, view.title);
                        // Take the last choice that is enabled (the paid ones come first, when affordable).
                        int choice = 0;
                        for (int i = 0; i < view.choices.Count; i++) if (view.choices[i].enabled) choice = i;
                        int rotate = (answered + choice) % view.choices.Count;
                        sim.events.Resolve(view.choices[rotate].enabled ? rotate : choice);
                        Assert.IsFalse(sim.events.HasPending);
                        Assert.AreEqual(before, sim.economy.TotalMoney(), 1e-6, spot.def.id + " created or destroyed money");
                        Assert.IsFalse(street.IsVisible(spot), "answered encounters leave the street");
                        Assert.IsFalse(street.Trigger(spot.index), "cannot be answered twice");
                        answered++;
                    }
                }
            }
            Assert.Greater(answered, 30);
            Assert.AreEqual(answered, (int)sim.state.meta.Stat("streetEvents"));
        }

        [Test]
        public void EncountersFollowTheirHoursAndSurviveSaving()
        {
            var sim = TestSupport.NewGame();
            var street = new StreetEventSystem(sim);
            SetHour(sim, 3);
            foreach (var s in street.Spots())
                Assert.AreEqual(s.def.hourMin <= 3, street.IsVisible(s), s.def.id);

            SetHour(sim, 12);
            StreetSpot target = null;
            foreach (var s in street.Spots()) if (street.IsVisible(s)) { target = s; break; }
            Assert.IsNotNull(target);
            Assert.IsTrue(street.Trigger(target.index));
            TestSupport.ResolvePending(sim);

            // A reloaded game remembers that it was answered today.
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var streetLoaded = new StreetEventSystem(loaded);
            var spots = streetLoaded.Spots();
            Assert.AreEqual(target.def.id, spots[target.index].def.id);
            Assert.IsTrue(spots[target.index].done);
            Assert.IsFalse(streetLoaded.Trigger(target.index));

            // The next day everything is new again.
            loaded.state.clock = (loaded.Today + 1) * GameCalendar.MinutesPerDay + 12 * 60;
            foreach (var s in streetLoaded.Spots()) Assert.IsFalse(s.done);
        }
    }
}
