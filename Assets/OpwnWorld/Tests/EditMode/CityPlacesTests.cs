using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Institutions and shops added to the map, car shops by neighbourhood, and saves from before them.</summary>
    [TestFixture]
    public class CityPlacesTests
    {
        static List<PlaceDef> Of(ContentDatabase content, string type) => content.placeList.FindAll(p => p.type == type && !p.offMap);

        [Test]
        public void ArenasHaveAccessibleGatesAndTransitInEveryCity()
        {
            var content=TestSupport.Content();
            foreach(var town in content.world.districts)
            {
                var map=new WorldMap(content.world,town.id);
                int venues=0;
                foreach(var a in town.areas)
                {
                    if(content.places[a.placeId].type!="stadium") continue;
                    venues++;
                    Assert.GreaterOrEqual(ArenaLayout.Index(a.placeId),0);
                    Assert.GreaterOrEqual(a.w*a.d,800);
                    Assert.IsTrue(map.stops.Contains("bus_"+a.placeId));
                    Assert.IsFalse(map.grid.Walkable(a.x+1,a.z+1));
                    Assert.IsTrue(map.grid.Walkable(a.x+a.w/2,a.z+1));
                    Assert.IsTrue(map.grid.Walkable(a.x+a.w/2,a.z+a.d-2));
                    var stop=map.Entry("bus_"+a.placeId);
                    Assert.Less(Math.Abs(stop.x-a.x-a.w/2),17);
                    Assert.Less(Math.Min(Math.Abs(stop.z-a.z),Math.Abs(stop.z-a.z-a.d)),6);
                }
                Assert.Positive(venues,town.id);
            }
            Assert.AreEqual("pobre",content.places[content.teams["fut_riverside"].home].district);
        }

        [Test]
        public void TheCityHasItsInstitutionsAndEveryTownItsTownHall()
        {
            var sim = TestSupport.NewGame(42);
            var content = sim.content;
            Assert.AreEqual(1, Of(content, "central_bank").Count);
            Assert.AreEqual(1, Of(content, "parliament").Count);
            Assert.AreEqual(1, Of(content, "palace").Count);
            Assert.GreaterOrEqual(Of(content, "jewelry").Count, 3);
            Assert.GreaterOrEqual(Of(content, "bank").Count, 8);
            foreach (var type in new[] { "central_bank", "parliament", "palace" })
                Assert.AreEqual(content.world.startDistrict, sim.world.DistrictOf(Of(content, type)[0].id), type + " stands in the capital");
            foreach (var town in content.world.districts)
                Assert.IsTrue(Of(content, "city_hall").Exists(p => sim.world.DistrictOf(p.id) == town.id), town.name + " has a town hall");
            // Every one of them is a working place: on the map, with a house of its own and people employed.
            foreach (var type in new[] { "central_bank", "parliament", "palace", "jewelry", "car_dealer", "city_hall" })
                foreach (var place in Of(content, type))
                {
                    Assert.IsNotNull(sim.world.DistrictOf(place.id), place.name + " is on the map");
                    var biz = sim.BusinessAt(place.id);
                    Assert.IsNotNull(biz, place.name);
                    Assert.AreEqual(content.placeTypes[type].publicFunded ? "gov" : "corp", biz.ownerId, place.name);
                }
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear);
            foreach (var type in new[] { "central_bank", "parliament", "jewelry" })
                Assert.Greater(sim.BusinessAt(Of(content, type)[0].id).employeeIds.Count, 0, type + " found people to work there");
        }

        [Test]
        public void CarShopsSellWhatTheirNeighbourhoodBuys()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 20);
            var content = sim.content;
            var shops = Of(content, "car_dealer");
            Assert.GreaterOrEqual(shops.Count, 6);
            var sectors = new HashSet<string>();
            foreach (var s in shops) sectors.Add(s.district);
            Assert.GreaterOrEqual(sectors.Count, 5, "in several neighbourhoods");
            foreach (var v in content.vehicleList) Assert.Contains(v.tier, new[] { "popular", "medio", "luxo" }, v.id);

            PlaceDef poor = shops.Find(s => s.district == "pobre"), rich = shops.Find(s => s.district == "nobre");
            Assert.IsNotNull(poor); Assert.IsNotNull(rich);
            CollectionAssert.DoesNotContain(sim.vehicles.TiersAt(poor), "luxo");
            CollectionAssert.Contains(sim.vehicles.TiersAt(rich), "luxo");
            CollectionAssert.DoesNotContain(sim.vehicles.TiersAt(rich), "popular");
            var poorOptions = sim.interactions.GetOptions(InteractionTarget.Place(poor.id)).Find(o => o.id == "cars").children();
            var richOptions = sim.interactions.GetOptions(InteractionTarget.Place(rich.id)).Find(o => o.id == "cars").children();
            Assert.IsTrue(poorOptions.Exists(o => o.id == "buy_used_car") && !poorOptions.Exists(o => o.id == "buy_sports"));
            Assert.IsTrue(richOptions.Exists(o => o.id == "buy_sports") && !richOptions.Exists(o => o.id == "buy_used_car"));
            Assert.IsTrue(richOptions.Exists(o => o.id == "buy_supercar"));
            Assert.IsFalse(poorOptions.Exists(o => o.id == "buy_supercar"));

            // The sale goes to the shop that sells that kind of car.
            sim.state.garage.license = true;
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 200000, "Teste");
            var sports = content.vehicles["sports"];
            var seller = sim.vehicles.DealerFor(sports);
            Assert.AreEqual("nobre", seller.district);
            double till = sim.GetAccount(sim.BusinessAt(seller.id).accountId).balance;
            Assert.IsTrue(sim.vehicles.Buy(sports).success);
            Assert.Greater(sim.GetAccount(sim.BusinessAt(seller.id).accountId).balance, till);

            // In a small town the luxury models are a trip away.
            string small = null;
            foreach (var town in content.world.districts) if (!shops.Exists(s => sim.world.DistrictOf(s.id) == town.id && sim.vehicles.TiersAt(s).Contains("luxo"))) small = town.id;
            Assert.IsNotNull(small);
            sim.state.meta.districtId = small;
            var luxury = content.vehicles["luxury"];
            Assert.IsFalse(sim.vehicles.CanBuy(luxury, out string why));
            StringAssert.Contains("À venda em", why);
            StringAssert.Contains(rich.name, why);
        }

        [Test]
        public void ASaveFromBeforeTheNewPlacesKeepsItsBusinessesUnderTheNewRoofs()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveDays(sim, 30);
            // Put the city back the way an older version had it: a software studio where the central bank now stands.
            var bank = Of(sim.content, "central_bank")[0];
            var biz = sim.BusinessAt(bank.id);
            biz.placeId = "g_comercial_tech_2"; biz.name = "Estúdio de software Antigo"; biz.ownerId = sim.Player.id;
            var coder = sim.npcs.CreateChild(null, null, sim.state.households[1], sim.Today, 30);
            sim.career.Hire(coder, biz, sim.content.professions["programador"], 0, false, false);
            var guard = sim.npcs.CreateChild(null, null, sim.state.households[1], sim.Today, 30);
            sim.career.Hire(guard, biz, sim.content.professions["seguranca"], 0, false, false);
            sim.economy.Transfer(sim.state.economy.worldAccountId, biz.accountId, 1000, "Teste");
            double total = sim.economy.TotalMoney(), money = sim.PlayerMoney, till = sim.GetAccount(biz.accountId).balance;

            var loaded = Simulation.FromState(TestSupport.FreshContent(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var now = loaded.BusinessAt(bank.id);
            Assert.IsNotNull(now, "the same house, under the new roof");
            Assert.AreEqual(biz.id, now.id);
            Assert.AreEqual(bank.name, now.name);
            Assert.AreEqual("gov", now.ownerId);
            Assert.IsNull(loaded.GetCharacter(coder.id).job, "a job the new house does not have");
            Assert.IsNotNull(loaded.GetCharacter(guard.id).job, "a job it has");
            Assert.AreEqual(money + till, loaded.PlayerMoney, 0.01, "the owner kept what was in the till");
            Assert.AreEqual(total, loaded.economy.TotalMoney(), 0.01);
            foreach (var b in loaded.state.businesses) Assert.IsTrue(loaded.content.places.ContainsKey(b.placeId), b.placeId);
            TestSupport.LiveDays(loaded, 40);
            Assert.AreEqual(total, loaded.economy.TotalMoney(), 1.0);
        }
    
        [Test]
        public void TheBiggestClubsPlayInStadiumsThatHoldMoreAndEarnTheirOwn()
        {
            var sim = TestSupport.NewGame(42);
            var stadiums = sim.content.placeList.FindAll(p => p.type == "stadium" && !p.offMap);
            Assert.GreaterOrEqual(stadiums.Count, 4);
            var towns = new HashSet<string>();
            foreach (var s in stadiums)
            {
                towns.Add(sim.world.DistrictOf(s.id));
                Assert.IsNotNull(sim.BusinessAt(s.id), s.name + " has people working there");
                Assert.IsTrue(sim.content.teamList.Exists(t => t.home == s.id), s.name + " is somebody's home ground");
            }
            Assert.GreaterOrEqual(towns.Count, 3, "more than one town has one");

            TestSupport.LiveDays(sim, 1);   // the clubs are founded on the first morning
            // The same club draws more people in a stadium than it would on a neighbourhood court.
            TeamState big = null, small = null;
            foreach (var t in sim.state.sports.teams)
            {
                if (sim.sports.HasStadium(t)) big = big ?? t; else small = small ?? t;
            }
            Assert.IsNotNull(big); Assert.IsNotNull(small);
            float rating = small.rating, morale = small.morale; int titles = small.titles;
            small.rating = big.rating; small.morale = big.morale; small.titles = big.titles;
            Assert.AreEqual(sim.sports.Crowd(small) * SportsSystem.StadiumCrowd, sim.sports.Crowd(big), 0.01f);
            small.rating = rating; small.morale = morale; small.titles = titles;

            // A year of home games leaves money in the stadium's own till, and none is made out of nothing.
            var biz = sim.BusinessAt(sim.content.teams[big.id].home);
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, 21);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            Assert.Greater(biz.weekRevenue + sim.GetAccount(biz.accountId).balance, 0);

            // The big stage: only for a name the whole country knows.
            var stage = sim.content.music.tiers.Find(t => t.id == "palco");
            Assert.Contains("stadium", stage.places);
            Assert.Greater(stage.CapacityAt("stadium"), stage.CapacityAt("venue"));
            Assert.Greater(stage.minFames["stadium"], stage.minFames["venue"]);
        }
    }
}
