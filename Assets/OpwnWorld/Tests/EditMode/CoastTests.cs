using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The second city: Coral Bay, by the sea. It is another map, reached by coach from the bus terminal, by plane from
    /// the airport or by road with a vehicle of one's own. These tests cover its layout (sea, sand, piers, sectors), the
    /// three ways of getting there and back, and that the people of each city live their lives in their own city.
    /// </summary>
    [TestFixture]
    public class CoastTests
    {
        const string City = "cidade", Coast = "praia";
        static readonly string[] Sectors = { "orla", "vila", "palmar", "porto" };

        static Simulation Game(double money = 3000)
        {
            var sim = TestSupport.NewGame();
            if (money > 0) sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, money, "teste");
            sim.time.Advance(4 * 60);
            return sim;
        }

        static void Broke(Simulation sim)
        {
            var account = sim.AccountOf(sim.Player);
            if (account.balance > 0) sim.economy.Transfer(account.id, sim.state.economy.worldAccountId, account.balance, "teste");
        }

        static InteractionOption Option(Simulation sim, string placeId, string optionId) =>
            sim.interactions.GetOptions(InteractionTarget.Place(placeId)).Find(o => o.id == optionId);

        [Test]
        public void CoralBayIsASecondCityByTheSea()
        {
            var world = TestSupport.Content().world;
            var coast = world.District(Coast);
            Assert.IsNotNull(coast);
            Assert.AreEqual("Coral Bay", coast.name);
            Assert.Greater(coast.seaDepth, 0, "the sea takes the south edge");
            Assert.GreaterOrEqual(coast.width, 380);
            Assert.GreaterOrEqual(coast.depth, 320);
            Assert.GreaterOrEqual(coast.buildings.Count, 150);

            var map = new WorldMap(world, Coast);
            Assert.AreEqual(Sectors.Length, coast.sectors.Count);
            foreach (var id in Sectors)
            {
                var sector = coast.sectors.Find(s => s.id == id);
                Assert.IsNotNull(sector, id);
                Assert.IsFalse(string.IsNullOrEmpty(sector.name), id);
                Assert.IsTrue(map.stops.Exists(stop => map.SectorOf(stop) == id), id + " has a bus stop");
            }
            foreach (var kind in new[] { "sea", "shallows", "sand", "deck" })
                Assert.IsTrue(coast.zones.Exists(z => z.kind == kind), kind);
            foreach (var type in new[] { "lighthouse", "lifeguard_tower", "sailboat", "fishing_boat", "beach_kiosk", "volley_net", "tree_palm" })
                Assert.IsTrue(coast.props.Exists(p => p.type == type), type);

            // The inland city has none of it: the two places must not look alike.
            var city = world.District(City);
            Assert.AreEqual(0, city.seaDepth);
            Assert.IsFalse(city.zones.Exists(z => z.kind == "sea" || z.kind == "sand"));
            Assert.IsFalse(city.buildings.Exists(b => b.style == "coastal" || b.style == "resort"), "the coastal architecture stays on the coast");
            int coastal = coast.buildings.FindAll(b => b.style == "coastal" || b.style == "resort").Count;
            Assert.GreaterOrEqual(coastal, 30, "shops and hotels of Coral Bay are built the coastal way");
        }

        [Test]
        public void TheSeaIsNotWalkableButTheSandAndThePiersAre()
        {
            var world = TestSupport.Content().world;
            var coast = world.District(Coast);
            var map = new WorldMap(world, Coast);
            int sea = 0, sand = 0, deck = 0;
            foreach (var zone in coast.zones)
            {
                if (zone.kind != "sea" && zone.kind != "shallows" && zone.kind != "sand" && zone.kind != "deck") continue;
                for (int x = zone.x; x < zone.x + zone.w; x++)
                    for (int z = zone.z; z < zone.z + zone.d; z++)
                    {
                        // Later zones are drawn over earlier ones: a pier crosses the sand and the water.
                        string top = null;
                        foreach (var other in coast.zones)
                            if (x >= other.x && x < other.x + other.w && z >= other.z && z < other.z + other.d) top = other.kind;
                        if (top != zone.kind) continue;
                        if (zone.kind == "sea" || zone.kind == "shallows") { Assert.IsFalse(map.grid.Walkable(x, z), "water at " + x + "," + z); sea++; }
                        else if (zone.kind == "deck") { if (map.grid.Walkable(x, z)) deck++; }
                        else if (map.grid.Walkable(x, z)) sand++;
                    }
            }
            Assert.Greater(sea, 5000);
            Assert.Greater(sand, 3000, "the beach is a place to walk");
            Assert.Greater(deck, 150, "the piers can be walked to the end");

            // From the arrival point one can walk to both beaches, to the pier's end and to the marina.
            foreach (var id in new[] { "praia_oeste", "praia_leste", "pier_cb", "marina_cb" })
            {
                Assert.IsTrue(map.IsOnMap(id), id);
                var at = map.Entry(id);
                Assert.IsNotNull(map.FindPath(coast.spawnX, coast.spawnZ, at.x, at.z), "no way on foot to " + id);
            }
            var lighthouse = coast.props.Find(p => p.type == "lighthouse");
            Assert.Less(lighthouse.z, coast.seaDepth, "the lighthouse stands out at sea, at the end of the pier");
        }

        [Test]
        public void BothCitiesHaveACoachStationAndAnAirport()
        {
            var sim = Game();
            foreach (var d in sim.world.Districts)
            {
                string terminal = sim.travel.PlaceOfType(d.id, "bus_terminal"), airport = sim.travel.PlaceOfType(d.id, "airport");
                Assert.IsNotNull(terminal, d.id + " needs a bus terminal");
                Assert.AreEqual(d.id, sim.world.DistrictOf(terminal));
                // The two small towns (see TownTests) are reached by coach only.
                if (d.climate != "") { Assert.IsNull(airport, d.id + " is too small for an airport"); continue; }
                Assert.IsNotNull(airport, d.id + " needs an airport");
                Assert.AreEqual(d.id, sim.world.DistrictOf(airport));
            }
            Assert.AreEqual("rodoviaria", sim.travel.Terminal);
            Assert.AreEqual("aeroporto", sim.travel.Airport);
            Assert.Greater(sim.travel.FlightFare, sim.travel.CoachFare, "the plane is dearer");
            Assert.Greater(sim.travel.CoachFare, sim.travel.Fare, "a trip costs more than a city bus");
            Assert.Less(TravelSystem.FlightMinutes, TravelSystem.CoachMinutes, "and quicker");

            // The trips are sold where they leave from, not at an ordinary bus stop.
            Assert.IsNotNull(Option(sim, "rodoviaria", "coach:" + Coast));
            Assert.IsNull(Option(sim, "rodoviaria", "fly:" + Coast));
            Assert.IsNotNull(Option(sim, "aeroporto", "fly:" + Coast));
            Assert.IsNull(Option(sim, "aeroporto", "coach:" + Coast));
            foreach (var option in sim.interactions.GetOptions(InteractionTarget.Place("bus_stop")))
                Assert.IsFalse(option.id.StartsWith("coach:") || option.id.StartsWith("fly:") || option.id.StartsWith("district:"), option.id);
        }

        [Test]
        public void TheCoachRunsTerminalToTerminal()
        {
            var sim = Game();
            double total = sim.economy.TotalMoney();
            double fare = sim.travel.CoachFare;
            double before = sim.PlayerMoney;
            long start = sim.Now;

            var go = sim.travel.Ride(Coast);
            Assert.IsTrue(go.success, go.message);
            Assert.AreEqual(Coast, sim.travel.District);
            Assert.AreEqual("rodoviaria_cb", sim.state.meta.locationPlaceId);
            Assert.AreEqual("porto", sim.travel.Sector);
            Assert.GreaterOrEqual(sim.Now - start, TravelSystem.CoachMinutes, "hours on the road");
            Assert.LessOrEqual(before - sim.PlayerMoney, fare + sim.travel.Fare + 0.001, "the ticket, plus at most the bus to the terminal");
            Assert.GreaterOrEqual(before - sim.PlayerMoney, fare - 0.001);
            Assert.IsTrue(sim.world.grid.Walkable((int)Math.Floor(sim.state.meta.posX), (int)Math.Floor(sim.state.meta.posZ)));
            Assert.IsFalse(sim.travel.Ride(Coast).success, "already here");

            // The beach is a walk from the terminal, and the sea is something to do.
            Assert.IsTrue(sim.world.IsOnMap("praia_oeste"));
            Assert.IsNotNull(Option(sim, "praia_oeste", "act:banho_de_mar"));
            Assert.IsNotNull(Option(sim, "praia_oeste", "act:tomar_sol"));
            Assert.IsNotNull(Option(sim, "pier_cb", "act:pescar"));

            var back = sim.travel.Ride(City);
            Assert.IsTrue(back.success, back.message);
            Assert.AreEqual(City, sim.travel.District);
            Assert.AreEqual("rodoviaria", sim.state.meta.locationPlaceId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001, "tickets move money, they do not create it");
        }

        [Test]
        public void ThePlaneIsQuickAndLandsAtTheOtherAirport()
        {
            var sim = Game();
            double total = sim.economy.TotalMoney();
            sim.travel.Relocate("aeroporto");
            long start = sim.Now;
            double before = sim.PlayerMoney;

            var fly = Option(sim, "aeroporto", "fly:" + Coast);
            Assert.IsNotNull(fly);
            Assert.IsTrue(fly.enabled);
            var result = fly.execute();
            Assert.IsTrue(result.success, result.message);
            Assert.AreEqual(Coast, sim.travel.District);
            Assert.AreEqual("aeroporto_cb", sim.state.meta.locationPlaceId);
            Assert.AreEqual(TravelSystem.FlightMinutes, sim.Now - start, "already at the airport: only the flight");
            Assert.AreEqual(sim.travel.FlightFare, before - sim.PlayerMoney, 0.001);

            Assert.IsNotNull(Option(sim, "aeroporto_cb", "fly:" + City));
            Assert.IsNotNull(Option(sim, "rodoviaria_cb", "coach:" + City));
            Assert.IsTrue(sim.travel.Fly(City).success);
            Assert.AreEqual("aeroporto", sim.state.meta.locationPlaceId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001);
        }

        [Test]
        public void NoMoneyNoTicket()
        {
            var sim = Game(0);
            Broke(sim);
            sim.travel.Relocate("rodoviaria");
            long now = sim.Now;
            var coach = Option(sim, "rodoviaria", "coach:" + Coast);
            Assert.IsNotNull(coach);
            Assert.IsFalse(coach.enabled);
            Assert.IsFalse(sim.travel.Ride(Coast).success);
            Assert.IsFalse(sim.travel.Fly(Coast).success);
            Assert.IsFalse(sim.travel.Ride("nowhere").success);
            Assert.AreEqual(City, sim.travel.District);
            Assert.AreEqual(now, sim.Now, "a refused trip takes no time");
        }

        [Test]
        public void ATripSurvivesTheSave()
        {
            var sim = Game();
            Assert.IsTrue(sim.travel.Fly(Coast).success);
            var copy = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(Coast, copy.travel.District);
            Assert.AreEqual("aeroporto_cb", copy.state.meta.locationPlaceId);
            Assert.AreEqual(sim.state.meta.posX, copy.state.meta.posX, 0.001);
            Assert.IsTrue(copy.world.IsOnMap("praia_oeste"));
            Assert.IsFalse(copy.world.IsOnMap("banco"), "the other city is another map");
        }

        [Test]
        public void PeopleLiveTheirLivesInTheirOwnCity()
        {
            var sim = Game();
            // The families that founded the towns arrive without a job and look for one in their first weeks.
            TestSupport.LiveDays(sim, 14);
            int inCity = 0, onCoast = 0, working = 0, coastJobs = 0;
            foreach (var c in sim.state.characters)
            {
                if (c == sim.Player) continue;
                string home = sim.HouseholdOf(c)?.homePlaceId;
                string lives = sim.world.DistrictOf(home);
                if (lives == null) continue;
                if (lives == Coast) onCoast++; else inCity++;
                var business = c.job != null ? sim.GetBusiness(c.job.businessId) : null;
                if (business == null) continue;
                string works = sim.world.DistrictOf(business.placeId);
                if (works == null) continue;
                working++;
                if (works == Coast) coastJobs++;
                Assert.AreEqual(lives, works, c.id + " lives in " + lives + " and would commute to another city every day");
            }
            Assert.Greater(inCity, 40, "Northvale is lived in");
            Assert.Greater(onCoast, 10, "Coral Bay is lived in");
            Assert.Greater(working, 30);
            Assert.Greater(coastJobs, 3, "the businesses of Coral Bay hire the people of Coral Bay");
        }
    }
}
