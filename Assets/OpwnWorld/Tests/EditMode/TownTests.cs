using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The two small towns reached by coach: Silverpine in the snow (chalets, a ski slope, a frozen lake) and Willow Creek
    /// in the country (farmhouses, barns, fields). Each has its own architecture, places and work.
    /// </summary>
    public class TownTests
    {
        const string City = "cidade", Snow = "neve", Farm = "campo";
        [Test]
        public void GeneratedServiceCourtsRemainConnectedAcrossMaps()
        {
            var map=Game().world;
            int count=0;
            foreach(var district in map.world.districts)
            {
                map.SetDistrict(district.id);
                foreach(var b in district.buildings)
                {
                    if(b.courtyardLeft==0) continue;
                    CheckServiceCourt(map,b.placeId);
                    count++;
                }
            }
            Assert.GreaterOrEqual(count,20);
        }

        [TestCase("casa_shows")]
        [TestCase("g_lago_library_1")]
        public void ServiceCourtyardConnectsBothEntrancesAndFurniture(string id)
        {
            var map=Game().world;
            map.SetDistrict(City);
            CheckServiceCourt(map,id);
        }

        static void CheckServiceCourt(WorldMap map,string id)
        {
            var b=map.Building(id);
            var yard=CourtyardPlan.For(b);
            Assert.True(yard.Active);
            var entrance=map.Entry(id);
            int x=b.x+yard.left,z=b.z+yard.row;
            Assert.False(map.grid.Walkable(x-1,z));
            Assert.False(map.grid.Walkable(x,z-1));
            for(int dx=0;dx<4;dx++)
            for(int dz=0;dz<4;dz++)
            {
                Assert.True(map.grid.Walkable(x+dx,z+dz));
                Assert.False(map.IsIndoors(x+dx+.5f,z+dz+.5f));
            }
            Assert.True(map.grid.Walkable(x+1,z-1));
            Assert.True(map.IsIndoors(x+1.5f,z-.5f));
            Assert.NotNull(map.FindPath(entrance.x,entrance.z,x+1.5f,z+4.5f),id);
            foreach(var o in map.ObjectsIn(id))
            {
                Assert.AreEqual(id,map.PlaceAt(o.x+.5f,o.z+.5f),o.type);
                Assert.NotNull(map.FindPath(x+1.5f,z+.5f,o.standX,o.standZ),o.type);
            }
        }
        [Test] public void MallShopsAndLoadingBayAreReachable()
        {
            var sim=Game();
            sim.world.SetDistrict(City);
            var b=sim.world.Building("shopping");
            var front=sim.world.Entry("shopping");
            int z=b.z+MallLayout.ServiceOffset;
            for(int j=0;j<MallLayout.ServiceWidth;j++)
            {
                Assert.True(sim.world.grid.Walkable(b.x+b.w-1,z+j));
                Assert.True(sim.world.grid.Walkable(b.x+b.w,z+j));
                Assert.NotNull(sim.world.FindPath(front.x,front.z,b.x+b.w+.5f,z+j+.5f));
            }
            var shops=new HashSet<string>();
            foreach(var o in sim.world.ObjectsIn("shopping"))
            {
                var target=InteractionTarget.Object(o.placeId,o.type,o.owner,o.x,o.z);
                string name=MallLayout.Department(b,target);
                if(name=="") continue;
                var shop=sim.interactions.GetOptions(target).Find(a=>a.id=="shop");
                Assert.NotNull(shop,name);
                Assert.AreEqual(name,shop.label);
                Assert.NotNull(sim.world.FindPath(front.x,front.z,o.standX,o.standZ),name);
                var stock=shop.children();
                Assert.IsNotEmpty(stock);
                Assert.Less(stock.Count,sim.inventory.SoldAt("shopping").Count);
                shops.Add(name);
            }
            Assert.AreEqual(6,shops.Count);
        }
        static readonly string[] SnowStyles = { "alpine", "cabin" }, FarmStyles = { "farmhouse", "frontier", "barn" };

        static Simulation Game(double money = 3000)
        {
            var sim = TestSupport.NewGame();
            if (money > 0) sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, money, "teste");
            sim.time.Advance(4 * 60);
            return sim;
        }

        static InteractionOption Option(Simulation sim, string placeId, string optionId) =>
            sim.interactions.GetOptions(InteractionTarget.Place(placeId)).Find(o => o.id == optionId);

        static int Count(WorldLayoutDef d, string[] styles) => d.buildings.FindAll(b => Array.IndexOf(styles, b.style) >= 0).Count;

        [Test]
        public void EachTownHasItsOwnLandAndArchitecture()
        {
            var world = TestSupport.Content().world;
            var snow = world.District(Snow);
            var farm = world.District(Farm);
            Assert.IsNotNull(snow);
            Assert.IsNotNull(farm);
            Assert.AreEqual("Silverpine", snow.name);
            Assert.AreEqual("Willow Creek", farm.name);
            Assert.AreEqual("snow", snow.climate);
            Assert.AreEqual("farm", farm.climate);
            Assert.AreEqual("", world.District(City).climate, "the big city keeps the ordinary climate");

            foreach (var d in new[] { snow, farm })
            {
                Assert.GreaterOrEqual(d.buildings.Count, 80, d.id);
                Assert.AreEqual(3, d.sectors.Count, d.id);
                var map = new WorldMap(world, d.id);
                foreach (var sector in d.sectors)
                {
                    Assert.IsFalse(string.IsNullOrEmpty(sector.name), sector.id);
                    Assert.IsTrue(map.stops.Exists(stop => map.SectorOf(stop) == sector.id), sector.id + " has a bus stop");
                }
                Assert.AreEqual(0, d.seaDepth, d.id + " is inland");
            }

            foreach (var kind in new[] { "piste", "ice" }) Assert.IsTrue(snow.zones.Exists(z => z.kind == kind), kind);
            foreach (var type in new[] { "tree_fir_snow", "lift_station", "lift_tower", "ski_gate", "ski_rack", "fire_pit", "skate_hut", "snow_pile" })
                Assert.IsTrue(snow.props.Exists(p => p.type == type), type);
            Assert.IsFalse(snow.props.Exists(p => p.type == "tree" || p.type == "flower"), "nothing blooms under the snow");

            foreach (var kind in new[] { "crop", "wheat", "pasture", "track" }) Assert.IsTrue(farm.zones.Exists(z => z.kind == kind), kind);
            foreach (var type in new[] { "silo", "windmill", "tractor", "hay_bale", "scarecrow", "fence_wood", "cow", "water_trough", "market_stall" })
                Assert.IsTrue(farm.props.Exists(p => p.type == type), type);

            // The mountain way of building stays in the mountains, the country way in the country.
            Assert.GreaterOrEqual(Count(snow, SnowStyles), 80);
            Assert.GreaterOrEqual(Count(farm, FarmStyles), 60);
            Assert.AreEqual(0, Count(snow, FarmStyles));
            Assert.AreEqual(0, Count(farm, SnowStyles));
            foreach (var d in world.districts)
            {
                if (d.id == Snow || d.id == Farm) continue;
                Assert.AreEqual(0, Count(d, SnowStyles) + Count(d, FarmStyles), d.id + " keeps its own architecture");
                Assert.IsFalse(d.zones.Exists(z => z.kind == "piste" || z.kind == "ice" || z.kind == "crop" || z.kind == "wheat"), d.id);
            }
        }

        [Test]
        public void TheIceAndTheSlopeAreWalkedOnAndFieldsAreWalkedRound()
        {
            var world = TestSupport.Content().world;
            var snow = world.District(Snow);
            var map = new WorldMap(world, Snow);
            int ice = 0, piste = 0;
            foreach (var zone in snow.zones)
            {
                if (zone.kind != "ice" && zone.kind != "piste") continue;
                for (int x = zone.x; x < zone.x + zone.w; x++)
                    for (int z = zone.z; z < zone.z + zone.d; z++)
                        if (map.grid.Walkable(x, z)) { if (zone.kind == "ice") ice++; else piste++; }
            }
            Assert.Greater(ice, 400, "the lake is frozen solid");
            Assert.Greater(piste, 1000, "the slope is open");
            foreach (var id in new[] { "pista_sp", "lago_gelado_sp", "lodge_sp", "rodoviaria_sp" })
            {
                Assert.IsTrue(map.IsOnMap(id), id);
                var at = map.Entry(id);
                Assert.IsNotNull(map.FindPath(snow.spawnX, snow.spawnZ, at.x, at.z), "no way on foot to " + id);
            }

            var farm = world.District(Farm);
            map = new WorldMap(world, Farm);
            int fields = 0;
            foreach (var zone in farm.zones)
            {
                if (zone.kind != "crop" && zone.kind != "wheat") continue;
                int x = zone.x + zone.w / 2, z = zone.z + zone.d / 2;
                if (!map.grid.Walkable(x, z)) continue;   // something stands there (a bale, the scarecrow)
                Assert.Greater(map.grid.Cost(x, z), WorldMap.CostGrass, "a field costs more than the grass beside it");
                fields++;
            }
            Assert.GreaterOrEqual(fields, 4);
            foreach (var id in new[] { "fazenda_1", "fazenda_2", "fazenda_3", "feira_wc", "rodoviaria_wc" })
            {
                Assert.IsTrue(map.IsOnMap(id), id);
                var at = map.Entry(id);
                Assert.IsNotNull(map.FindPath(farm.spawnX, farm.spawnZ, at.x, at.z), "no way on foot to " + id);
            }
        }

        [Test]
        public void TheCoachReachesBothTownsAndNoPlaneDoes()
        {
            var sim = Game();
            double total = sim.economy.TotalMoney();
            Assert.IsNotNull(Option(sim, "rodoviaria", "coach:" + Snow));
            Assert.IsNotNull(Option(sim, "rodoviaria", "coach:" + Farm));
            Assert.IsNull(Option(sim, "aeroporto", "fly:" + Snow));
            Assert.IsNull(Option(sim, "aeroporto", "fly:" + Farm));
            Assert.IsFalse(sim.travel.Fly(Snow).success, "there is no airport in the mountains");
            Assert.AreEqual(City, sim.travel.District);

            var go = sim.travel.Ride(Snow);
            Assert.IsTrue(go.success, go.message);
            Assert.AreEqual(Snow, sim.travel.District);
            Assert.AreEqual("rodoviaria_sp", sim.state.meta.locationPlaceId);
            Assert.IsTrue(sim.world.grid.Walkable((int)Math.Floor(sim.state.meta.posX), (int)Math.Floor(sim.state.meta.posZ)));
            Assert.IsNull(sim.travel.Airport);
            Assert.IsNotNull(Option(sim, "pista_sp", "act:esquiar"));
            Assert.IsNotNull(Option(sim, "pista_sp", "act:descer_de_treno"));
            Assert.IsNotNull(Option(sim, "lago_gelado_sp", "act:patinar_no_gelo"));

            // Town to town without going back through the city.
            go = sim.travel.Ride(Farm);
            Assert.IsTrue(go.success, go.message);
            Assert.AreEqual(Farm, sim.travel.District);
            Assert.AreEqual("rodoviaria_wc", sim.state.meta.locationPlaceId);
            Assert.IsNotNull(Option(sim, "fazenda_1", "act:colher_frutas"));
            // Helping with the harvest is for those of 14 and over: the catalogue has it, at the farms.
            sim.content.activities.TryGetValue("ajudar_na_colheita", out var harvest);
            Assert.IsNotNull(harvest);
            Assert.Contains("farm", harvest.places);
            Assert.AreEqual(sim.Player.AgeYears(sim.Today) >= harvest.minAge, Option(sim, "fazenda_1", "act:ajudar_na_colheita") != null);

            var back = sim.travel.Ride(City);
            Assert.IsTrue(back.success, back.message);
            Assert.AreEqual("rodoviaria", sim.state.meta.locationPlaceId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001, "tickets move money, they do not create it");
        }

        [Test]
        public void PeopleLiveAndWorkInBothTowns()
        {
            var sim = Game();
            foreach (var town in new[] { Snow, Farm })
            {
                int residents = 0, workers = 0;
                foreach (var c in sim.state.characters)
                {
                    if (!c.alive || c.id == sim.Player.id) continue;
                    if (sim.world.DistrictOf(c.homePlaceId) != town) continue;
                    residents++;
                    if (c.job == null) continue;
                    workers++;
                    var b = sim.state.businesses.Find(x => x.id == c.job.businessId);
                    if (b != null) Assert.AreEqual(town, sim.world.DistrictOf(b.placeId), c.id + " works in the town where they live");
                }
                Assert.GreaterOrEqual(residents, 80, town + " is lived in");
                Assert.GreaterOrEqual(workers, 30, town + " has people at work");
            }
            foreach (var id in new[] { "pista_sp", "lago_gelado_sp", "lodge_sp", "fazenda_1", "fazenda_2", "fazenda_3" })
            {
                var b = sim.state.businesses.Find(x => x.placeId == id);
                Assert.IsNotNull(b, id + " is a business");
                Assert.Greater(sim.business.Staff(b).Count, 0, id + " has somebody working there");
            }
            int farmers = 0;
            foreach (var c in sim.state.characters) if (c.alive && c.job != null && c.job.professionId == "agricultor") farmers++;
            Assert.GreaterOrEqual(farmers, 3, "the farms have farm hands");
        }

        [Test]
        public void TheLakesHaveANaturalShore()
        {
            var world = TestSupport.Content().world;
            foreach (var (town, kind, place) in new[] { (Snow, "ice", "lago_gelado_sp"), (Farm, "water", "acude_wc") })
            {
                var d = world.District(town);
                int at = d.zones.FindIndex(z => z.kind == kind);
                Assert.GreaterOrEqual(at, 0, kind);
                var lake = d.zones[at];
                // What the shore takes from the rectangle is plain ground again: "none" zones laid over the lake.
                var land = new bool[lake.w, lake.d];
                int cut = 0;
                for (int i = at + 1; i < d.zones.Count; i++)
                {
                    var z = d.zones[i];
                    if (z.kind != "none") continue;
                    for (int x = Math.Max(z.x, lake.x); x < Math.Min(z.x + z.w, lake.x + lake.w); x++)
                        for (int y = Math.Max(z.z, lake.z); y < Math.Min(z.z + z.d, lake.z + lake.d); y++)
                            if (!land[x - lake.x, y - lake.z]) { land[x - lake.x, y - lake.z] = true; cut++; }
                }
                int cells = lake.w * lake.d;
                Assert.Greater(cut, cells / 12, town + ": the corners are bitten off");
                Assert.Less(cut, cells / 3, town + ": it is still a lake");
                Assert.IsTrue(land[0, 0] && land[lake.w - 1, 0] && land[0, lake.d - 1] && land[lake.w - 1, lake.d - 1], town + ": no square corners");
                Assert.IsFalse(land[lake.w / 2, lake.d / 2], town + ": the middle is lake");

                var map = new WorldMap(world, town);
                Assert.AreEqual(kind == "ice", map.grid.Walkable(lake.x + lake.w / 2, lake.z + lake.d / 2), town + ": ice is walked on, water is not");
                if (kind == "ice")
                {
                    // Skaters stay on the ice: the place people go to is inside the shore.
                    var area = d.areas.Find(a => a.placeId == place);
                    Assert.IsNotNull(area);
                    for (int x = area.x; x < area.x + area.w; x++)
                        for (int y = area.z; y < area.z + area.d; y++)
                            Assert.IsFalse(land[x - lake.x, y - lake.z], "the rink reaches the bank at " + x + "," + y);
                }
                else
                {
                    int walkable = 0;
                    for (int x = 0; x < lake.w; x++)
                        for (int y = 0; y < lake.d; y++)
                            if (land[x, y] && map.grid.Walkable(lake.x + x, lake.z + y)) walkable++;
                    Assert.Greater(walkable, cut / 2, "the bank round the pond can be walked");
                }
            }
            Assert.AreEqual(WorldMap.CostGrass, WorldMap.ZoneCost("none"));
        }

        [Test]
        public void AJobInAnotherTownAsksYouToMoveThere()
        {
            var sim = TestSupport.NewGame(11);
            TestSupport.LiveUntilAge(sim, 18);
            var p = sim.Player;
            if (p.job != null) sim.career.Quit(p);
            Assert.AreEqual(City, sim.world.DistrictOf(sim.housing.PlayerHome));

            var far = new List<JobOpening>();
            foreach (var o in sim.career.GetOpenings(p))
            {
                var b = sim.state.businesses.Find(x => x.id == o.businessId);
                if (b == null) continue;
                string town = sim.world.DistrictOf(b.placeId);
                if (town == null || town == City) continue;
                far.Add(o);
                Assert.IsFalse(o.eligible, o.professionId + " at " + o.placeName + " is in another town");
            }
            Assert.IsNotEmpty(far, "vacancies of the other towns are listed");
            Assert.IsTrue(far.Exists(o => o.professionId == "agricultor" && o.reason.Contains("Willow Creek")), "the farm says where it is");

            // Renting a home in Willow Creek opens its vacancies (and closes those of the city left behind).
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 20000, "teste");
            PlaceDef home = null;
            foreach (var place in sim.housing.Rentables())
                if (sim.world.DistrictOf(place.id) == Farm && sim.housing.CanRent(place, out _)) { home = place; break; }
            Assert.IsNotNull(home, "a home to rent in Willow Creek");
            Assert.IsTrue(sim.housing.Rent(home).success);
            bool farmWork = false;
            foreach (var o in sim.career.GetOpenings(p))
            {
                var b = sim.state.businesses.Find(x => x.id == o.businessId);
                if (b == null) continue;
                string town = sim.world.DistrictOf(b.placeId);
                if (town == City) Assert.IsFalse(o.eligible, "the city is now the far one");
                if (town == Farm && o.professionId == "agricultor" && o.eligible) farmWork = true;
            }
            Assert.IsTrue(farmWork, "living there, the farm work can be taken");
        }
    }
}
