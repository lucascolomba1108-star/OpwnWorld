using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The city has several walkable districts linked by bus. These tests cover the layouts themselves (doors reachable,
    /// nothing overlapping), travelling between districts, saving in another district, what the downtown businesses
    /// offer and how the automatic routine commutes.
    /// </summary>
    [TestFixture]
    public class DistrictTests
    {
        const string Poor = "pobre", Centro = "comercial", Middle = "medio", Upscale = "nobre";
        static readonly string[] Residential = { Poor, Middle, Upscale };

        static readonly string[] CentroBusinesses =
        {
            "banco", "restaurante_centro", "loja_centro", "hospital", "faculdade", "escritorio_adv", "tech_company", "imobiliaria", "clinica_odonto"
        };

        /// <summary>The shared interior object vocabulary (an unknown type would still work, but should not be authored).</summary>
        static readonly HashSet<string> ObjectTypes = new HashSet<string>
        {
            "bed", "crib", "sofa", "armchair", "chair", "table", "desk", "computer", "tv", "bookshelf", "wardrobe", "nightstand", "mirror", "fridge",
            "stove", "kitchen_sink", "microwave", "toilet", "sink", "shower", "bathtub", "washer", "clothesline", "trash_bin", "plant", "rug", "lamp",
            "toy_box", "pet_bed",
            "shelf", "counter", "checkout", "board", "teacher_desk", "crate", "treadmill", "weights", "exercise_bike", "yoga_mat", "bar_counter",
            "bar_stool", "pool_table", "arcade", "stage", "salon_chair", "hospital_bed", "exam_table", "atm", "vending_machine", "display_case",
            "clothes_rack", "cinema_seat", "cinema_screen", "locker"
        };

        /// <summary>What every home must have, whatever the district.</summary>
        static readonly string[] HomeSet =
        {
            "bed", "wardrobe", "sofa", "tv", "table", "chair", "fridge", "stove", "kitchen_sink", "toilet", "sink", "shower", "washer", "mirror", "trash_bin", "desk"
        };

        static readonly HashSet<string> PropTypes = new HashSet<string>
        {
            "tree", "bush", "lamp", "bench", "car", "flower", "busstop", "fountain", "playground",
            "picnic_table", "litter_bin", "hoop", "goal", "lounger", "parasol", "fuel_pump", "fuel_canopy", "hedge", "planter", "bike_rack", "sculpture", "flagpole"
        };

        static readonly HashSet<string> ZoneKinds = new HashSet<string>
        {
            "road", "crosswalk", "sidewalk", "plaza", "yard", "dirt", "parking", "path", "lawn", "court", "water", "pool"
        };

        /// <summary>Place types that must exist at least once somewhere a player can walk into.</summary>
        static readonly string[] NewPlaceTypes =
        {
            "gym", "bar", "cafe", "pizzeria", "ice_cream", "butcher", "greengrocer", "convenience", "barber", "laundromat", "pet_shop", "vet",
            "bookstore", "stationery", "hardware", "gas_station", "post_office", "library", "cinema", "nightclub", "mall", "park", "sports_court",
            "pool_club", "clothing_store", "electronics_store", "furniture_store", "toy_store", "car_dealer", "hotel", "museum", "theater",
            "private_school", "community_center", "spa", "coworking"
        };

        static bool Overlap(int ax, int az, int aw, int ad, int bx, int bz, int bw, int bd) =>
            ax < bx + bw && bx < ax + aw && az < bz + bd && bz < az + ad;

        /// <summary>A new game with some pocket money, on a weekday morning with everything open.</summary>
        static Simulation Game(double money = 500, int advanceMinutes = 4 * 60)
        {
            var sim = TestSupport.NewGame();
            if (money > 0) sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, money, "teste");
            if (advanceMinutes > 0) sim.time.Advance(advanceMinutes);
            return sim;
        }

        static InteractionOption Option(Simulation sim, string placeId, string optionId)
        {
            var options = sim.interactions.GetOptions(InteractionTarget.Place(placeId));
            return options.Find(o => o.id == optionId);
        }

        // ------------------------------------------------------------------ layouts

        [Test]
        public void AllDistrictLayoutsLoad()
        {
            var world = TestSupport.Content().world;
            Assert.AreEqual(4, world.districts.Count);
            Assert.AreEqual(Poor, world.startDistrict);
            Assert.AreSame(world.District(Poor), world.Start);

            var poor = world.District(Poor);
            Assert.IsNotNull(poor);
            Assert.AreEqual("Riverside", poor.name);
            Assert.GreaterOrEqual(poor.width, 56);
            Assert.GreaterOrEqual(poor.depth, 44);
            foreach (var id in new[] { "home_player", "home_2", "home_3", "kitnet", "school_public", "supermarket", "bazar", "lanchonete" })
                Assert.IsTrue(poor.buildings.Exists(b => b.placeId == id), id + " is still in Riverside");
            Assert.AreEqual("bus_stop", poor.busStop);
            Assert.AreEqual("Maple Grove", world.District(Middle).name);
            Assert.AreEqual("Golden Hills", world.District(Upscale).name);

            var centro = world.District(Centro);
            Assert.IsNotNull(centro);
            Assert.AreEqual("Centro", centro.name);
            foreach (var id in CentroBusinesses)
                Assert.IsTrue(centro.buildings.Exists(b => b.placeId == id), id + " has a building downtown");
            Assert.IsTrue(centro.zones.Exists(z => z.kind == "crosswalk"), "crosswalks");
            Assert.IsTrue(centro.zones.Exists(z => z.kind == "parking"), "parking");
            Assert.IsTrue(centro.zones.Exists(z => z.kind == "plaza"), "a square");

            foreach (var d in world.districts)
            {
                Assert.IsFalse(string.IsNullOrEmpty(d.id));
                Assert.IsFalse(string.IsNullOrEmpty(d.name), d.id + " needs a name for the interface");
                var map = new WorldMap(world, d.id);
                Assert.AreEqual(d.id, map.DistrictId);
                Assert.AreSame(d, map.layout);
                Assert.IsTrue(map.IsOnMap(d.busStop), d.id + " has its bus stop on the map");
                Assert.IsTrue(map.grid.Walkable((int)Math.Floor(d.spawnX), (int)Math.Floor(d.spawnZ)), d.id + " spawn is walkable");
            }
        }

        [Test]
        public void PlacesAndLayoutsAgree()
        {
            var content = TestSupport.Content();
            var map = new WorldMap(content.world);
            var laidOut = new Dictionary<string, string>();
            foreach (var d in content.world.districts)
            {
                var ids = new List<string>();
                foreach (var b in d.buildings) ids.Add(b.placeId);
                foreach (var a in d.areas) ids.Add(a.placeId);
                foreach (var id in ids)
                {
                    Assert.IsFalse(laidOut.ContainsKey(id), id + " appears in two districts");
                    laidOut[id] = d.id;
                    var place = content.places[id];
                    Assert.IsFalse(place.offMap, id + " is walkable, so it cannot be off-map");
                    Assert.AreEqual(d.id, place.district, id);
                    Assert.AreEqual(d.id, map.DistrictOf(id));
                }
            }
            foreach (var place in content.placeList)
            {
                if (place.offMap) Assert.IsNull(map.DistrictOf(place.id), place.id + " is off-map but has a layout");
                else Assert.IsTrue(laidOut.ContainsKey(place.id), place.id + " is on-map but no district lays it out");
            }
            foreach (var id in CentroBusinesses)
            {
                Assert.AreEqual(Centro, content.places[id].district, id);
                Assert.IsFalse(content.places[id].offMap, id);
            }
            Assert.IsTrue(content.places["transportadora"].offMap, "the carrier stays a bus-only destination");
            Assert.IsTrue(content.places["offmap_residencial"].offMap);
        }

        [Test]
        public void EveryPlaceIsReachableOnFootFromTheBusStopAndTheSpawn()
        {
            var world = TestSupport.Content().world;
            foreach (var d in world.districts)
            {
                var map = new WorldMap(world, d.id);
                var stop = map.BusStop();
                Assert.AreEqual(d.busStop, map.PlaceAt(stop.x, stop.z), d.id + ": the bus leaves passengers at the stop");
                var starts = new[] { stop, new NavPoint(d.spawnX, d.spawnZ) };
                foreach (var from in starts)
                {
                    foreach (var b in d.buildings)
                    {
                        var inside = map.Entry(b.placeId);
                        var outside = map.Outside(b.placeId);
                        Assert.AreEqual(b.placeId, map.PlaceAt(inside.x, inside.z), "entry of " + b.placeId + " is indoors");
                        Assert.IsTrue(map.IsIndoors(inside.x, inside.z));
                        Assert.AreNotEqual(b.placeId, map.PlaceAt(outside.x, outside.z), "outside of " + b.placeId + " is outdoors");
                        Assert.IsNotNull(map.FindPath(from.x, from.z, inside.x, inside.z), d.id + ": no path into " + b.placeId);
                        Assert.IsNotNull(map.FindPath(from.x, from.z, outside.x, outside.z), d.id + ": no path to the door of " + b.placeId);
                    }
                    foreach (var a in d.areas)
                    {
                        var e = map.Entry(a.placeId);
                        Assert.AreEqual(a.placeId, map.PlaceAt(e.x, e.z), "entry of " + a.placeId);
                        Assert.IsNotNull(map.FindPath(from.x, from.z, e.x, e.z), d.id + ": no path to " + a.placeId);
                    }
                    foreach (var o in map.objects)
                    {
                        Assert.IsTrue(map.grid.Walkable((int)Math.Floor(o.standX), (int)Math.Floor(o.standZ)), "nowhere to stand next to " + o.type + " in " + o.placeId);
                        Assert.IsNotNull(map.FindPath(from.x, from.z, o.standX, o.standZ), d.id + ": cannot reach " + o.type + " in " + o.placeId);
                    }
                }
            }
        }

        [Test]
        public void BuildingsFitTheMapAndNothingOverlaps()
        {
            var world = TestSupport.Content().world;
            foreach (var d in world.districts)
            {
                var map = new WorldMap(world, d.id);
                foreach (var z in d.zones)
                {
                    Assert.IsTrue(ZoneKinds.Contains(z.kind), d.id + ": unknown zone kind " + z.kind);
                    Assert.IsTrue(z.w > 0 && z.d > 0 && z.x >= 0 && z.z >= 0 && z.x + z.w <= d.width && z.z + z.d <= d.depth, d.id + ": zone " + z.kind + " leaves the map");
                }
                for (int i = 0; i < d.buildings.Count; i++)
                {
                    var b = d.buildings[i];
                    Assert.IsTrue(b.w >= 4 && b.d >= 4, b.placeId + " is too small to have an interior");
                    Assert.IsTrue(b.x >= 0 && b.z >= 0 && b.x + b.w <= d.width && b.z + b.d <= d.depth, b.placeId + " leaves the map");
                    for (int j = i + 1; j < d.buildings.Count; j++)
                    {
                        var o = d.buildings[j];
                        Assert.IsFalse(Overlap(b.x, b.z, b.w, b.d, o.x, o.z, o.w, o.d), b.placeId + " overlaps " + o.placeId);
                    }
                    // Streets, sidewalks and squares stay free of buildings.
                    foreach (var z in d.zones)
                        if (z.kind != "yard" && z.kind != "dirt")
                            Assert.IsFalse(Overlap(b.x, b.z, b.w, b.d, z.x, z.z, z.w, z.d), b.placeId + " stands on a " + z.kind);
                    foreach (var a in d.areas)
                        Assert.IsFalse(Overlap(b.x, b.z, b.w, b.d, a.x, a.z, a.w, a.d), b.placeId + " overlaps the open area " + a.placeId);

                    // The door is on the wall (not on a corner), opens to walkable ground and is not blocked by furniture.
                    int along = b.door.side == "S" || b.door.side == "N" ? b.w : b.d;
                    Assert.IsTrue(b.door.offset >= 1 && b.door.offset + Math.Max(1, b.door.width) <= along - 1, b.placeId + ": door on a corner");
                    var inside = map.Entry(b.placeId);
                    var outside = map.Outside(b.placeId);
                    Assert.AreEqual(1.0, Math.Abs(inside.x - outside.x) + Math.Abs(inside.z - outside.z), 1.01, b.placeId + ": door is blocked on one side");
                    string ground = map.PlaceAt(outside.x, outside.z);
                    Assert.IsTrue(ground == null || map.Area(ground) != null, b.placeId + ": door opens into " + ground);

                    for (int k = 0; k < b.objects.Count; k++)
                    {
                        var f = b.objects[k];
                        Assert.IsTrue(ObjectTypes.Contains(f.type), b.placeId + ": unknown object type " + f.type);
                        Assert.IsTrue(f.w >= 1 && f.d >= 1 && f.x >= 1 && f.z >= 1 && f.x + f.w <= b.w - 1 && f.z + f.d <= b.d - 1, b.placeId + ": " + f.type + " is inside a wall");
                        Assert.IsFalse(Overlap(b.x + f.x, b.z + f.z, f.w, f.d, (int)Math.Floor(inside.x), (int)Math.Floor(inside.z), 1, 1), b.placeId + ": " + f.type + " blocks the door");
                        for (int m = k + 1; m < b.objects.Count; m++)
                        {
                            var g = b.objects[m];
                            Assert.IsFalse(Overlap(f.x, f.z, f.w, f.d, g.x, g.z, g.w, g.d), b.placeId + ": " + f.type + " overlaps " + g.type);
                        }
                    }
                }
                foreach (var a in d.areas)
                    Assert.IsTrue(a.x >= 0 && a.z >= 0 && a.x + a.w <= d.width && a.z + a.d <= d.depth, a.placeId + " leaves the map");
                foreach (var p in d.props)
                {
                    Assert.IsTrue(PropTypes.Contains(p.type), d.id + ": unknown prop type " + p.type);
                    Assert.IsTrue(p.x >= 0 && p.z >= 0 && p.x < d.width && p.z < d.depth, d.id + ": prop " + p.type + " leaves the map");
                    string at = map.PlaceAt(p.x, p.z);
                    Assert.IsTrue(at == null || map.Building(at) == null, d.id + ": prop " + p.type + " is inside " + at);
                    if (p.placeId != "") Assert.IsTrue(map.IsOnMap(p.placeId), d.id + ": prop of unknown place " + p.placeId);
                }

                // Every walkable cell is connected: there are no pockets the player could tap but never reach. The path finder
                // never cuts corners, so a 4-neighbour flood fill from the spawn sees exactly what it can reach.
                var reached = Flood(map, (int)Math.Floor(d.spawnX), (int)Math.Floor(d.spawnZ));
                for (int z = 0; z < d.depth; z++)
                    for (int x = 0; x < d.width; x++)
                        if (map.grid.Walkable(x, z))
                            Assert.IsTrue(reached[z * d.width + x], d.id + ": cell " + x + "," + z + " is cut off");
            }
        }

        static bool[] Flood(WorldMap map, int sx, int sz)
        {
            int w = map.layout.width, d = map.layout.depth;
            var seen = new bool[w * d];
            var queue = new Queue<int>();
            seen[sz * w + sx] = true;
            queue.Enqueue(sz * w + sx);
            int[] dx = { 1, -1, 0, 0 }, dz = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), x = c % w, z = c / w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + dx[k], nz = z + dz[k];
                    if (!map.grid.Walkable(nx, nz) || seen[nz * w + nx]) continue;
                    seen[nz * w + nx] = true;
                    queue.Enqueue(nz * w + nx);
                }
            }
            return seen;
        }

        [Test]
        public void EveryObjectIsReachableFromItsDoor()
        {
            // Furniture never blocks a door or walls another piece in: from just inside the door, the player can walk to a
            // spot next to every object of the building, without leaving it.
            var world = TestSupport.Content().world;
            int checkedObjects = 0;
            foreach (var d in world.districts)
            {
                var map = new WorldMap(world, d.id);
                foreach (var b in d.buildings)
                {
                    var door = map.Entry(b.placeId);
                    Assert.AreEqual(b.placeId, map.PlaceAt(door.x, door.z), b.placeId + ": the door opens inside");
                    foreach (var o in map.ObjectsIn(b.placeId))
                    {
                        if (o.x < b.x || o.z < b.z || o.x >= b.x + b.w || o.z >= b.z + b.d) continue;   // a prop outside (fuel pump, sun lounger)
                        Assert.AreEqual(b.placeId, map.PlaceAt(o.standX, o.standZ), b.placeId + ": the spot next to " + o.type + " is inside the building");
                        var path = map.FindPath(door.x, door.z, o.standX, o.standZ);
                        Assert.IsNotNull(path, b.placeId + ": " + o.type + " cannot be reached from the door");
                        foreach (var p in path)
                            Assert.AreEqual(b.placeId, map.PlaceAt(p.x, p.z), b.placeId + ": the way to " + o.type + " leaves the building");
                        checkedObjects++;
                    }
                }
            }
            Assert.Greater(checkedObjects, 500);
        }

        [Test]
        public void EveryHomeIsCompletelyFurnished()
        {
            var content = TestSupport.Content();
            foreach (var d in content.world.districts)
                foreach (var b in d.buildings)
                {
                    if (content.places[b.placeId].type != "home") continue;
                    foreach (var type in HomeSet)
                        Assert.IsTrue(b.objects.Exists(o => o.type == type), b.placeId + " has no " + type);
                    if (content.places[b.placeId].rentable)
                        Assert.IsTrue(b.objects.Exists(o => o.type == "bed" && o.owner == "player"), b.placeId + ": a rented home has a bed for the player");
                }
        }

        [Test]
        public void EveryKindOfEstablishmentCanBeVisited()
        {
            var content = TestSupport.Content();
            var map = new WorldMap(content.world);
            foreach (var type in NewPlaceTypes)
            {
                Assert.IsTrue(content.placeTypes.ContainsKey(type), type + " is a place type");
                Assert.IsTrue(content.placeList.Exists(p => p.type == type && map.DistrictOf(p.id) != null), "no " + type + " on any district map");
            }
            // The everyday ones are near home in every residential district.
            string[][] everyday =
            {
                new[] { "supermarket", "convenience" }, new[] { "bakery" }, new[] { "pharmacy" }, new[] { "bar" },
                new[] { "cafe", "restaurant", "pizzeria" }, new[] { "gym" }, new[] { "barber", "salon" }
            };
            foreach (var district in Residential)
                foreach (var kinds in everyday)
                    Assert.IsTrue(content.placeList.Exists(p => Array.IndexOf(kinds, p.type) >= 0 && map.DistrictOf(p.id) == district),
                        district + " has no " + string.Join("/", kinds));
        }

        [Test]
        public void HomesForRentEverywhereAndPricierUptown()
        {
            var content = TestSupport.Content();
            var map = new WorldMap(content.world);
            var cheapest = new Dictionary<string, float>();
            var comfort = new Dictionary<string, float>();
            foreach (var p in content.placeList)
            {
                if (p.type != "home" || !p.rentable) continue;
                string d = map.DistrictOf(p.id);
                Assert.IsNotNull(d, p.id + " can be visited before renting");
                Assert.Greater(p.rent, 0, p.id);
                Assert.That(p.comfort, Is.InRange(0f, 1f), p.id);
                if (!cheapest.ContainsKey(d) || p.rent < cheapest[d]) cheapest[d] = p.rent;
                if (!comfort.ContainsKey(d) || p.comfort > comfort[d]) comfort[d] = p.comfort;
            }
            foreach (var d in content.world.districts) Assert.IsTrue(cheapest.ContainsKey(d.id), d.id + " has a home for rent");
            Assert.Less(cheapest[Poor], cheapest[Middle]);
            Assert.Less(cheapest[Middle], cheapest[Upscale]);
            Assert.Less(comfort[Poor], comfort[Middle]);
            Assert.Less(comfort[Middle], comfort[Upscale]);
        }

        [Test]
        public void SidewalksOfTheCentroDoNotRunOverStreets()
        {
            // The 3D builder stacks zones by kind (a sidewalk is taller than asphalt), so a sidewalk drawn across a street
            // would hide its crosswalk. Downtown is authored without such overlaps.
            var centro = TestSupport.Content().world.District(Centro);
            foreach (var s in centro.zones)
            {
                if (s.kind != "sidewalk" && s.kind != "plaza") continue;
                foreach (var r in centro.zones)
                    if (r.kind == "road" || r.kind == "crosswalk")
                        Assert.IsFalse(Overlap(s.x, s.z, s.w, s.d, r.x, r.z, r.w, r.d), s.kind + " at " + s.x + "," + s.z + " crosses a " + r.kind);
            }
        }

        // ------------------------------------------------------------------ travel

        [Test]
        public void ANewLifeStartsInThePoorDistrict()
        {
            var sim = TestSupport.NewGame();
            Assert.AreEqual(Poor, sim.travel.District);
            Assert.AreEqual(Poor, sim.state.meta.districtId);
            Assert.IsTrue(sim.world.IsOnMap(sim.housing.PlayerHome));
            Assert.IsFalse(sim.world.IsOnMap("banco"), "downtown is not built while the player is home");
            Assert.AreEqual(Centro, sim.world.DistrictOf("banco"));
        }

        [Test]
        public void BusChangesDistrictChargesTheFareAndTakesTime()
        {
            var sim = Game();
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney, treasury = sim.GetAccount(sim.state.economy.treasuryAccountId).balance;
            double fare = sim.travel.Fare;
            long before = sim.Now;
            int placement = sim.travel.Placement;

            var ride = Option(sim, "bus_stop", "district:" + Centro);
            Assert.IsNotNull(ride, "the bus stop offers the trip downtown");
            Assert.IsTrue(ride.enabled, ride.detail);
            StringAssert.Contains("Centro", ride.label);
            Assert.IsNull(Option(sim, "bus_stop", "district:" + Poor), "no trip to where you already are");

            var result = ride.execute();
            Assert.IsTrue(result.success, result.message);
            Assert.AreEqual(Centro, sim.travel.District);
            Assert.AreEqual(Centro, sim.state.meta.districtId);
            Assert.AreEqual(Centro, sim.world.DistrictId);
            Assert.AreEqual(TravelSystem.BusMinutes, sim.Now - before);
            Assert.AreEqual(money - fare, sim.PlayerMoney, 0.001);
            Assert.AreEqual(treasury + fare, sim.GetAccount(sim.state.economy.treasuryAccountId).balance, 0.001);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001, "the fare is a transfer, not money destroyed");
            Assert.Greater(sim.travel.Placement, placement, "the visual layer is told the player was moved");

            // The player gets off at the destination's bus stop, and the active map is now downtown.
            var meta = sim.state.meta;
            Assert.IsTrue(meta.hasPos);
            Assert.AreEqual("bus_stop_centro", meta.locationPlaceId);
            Assert.AreEqual("bus_stop_centro", sim.world.PlaceAt(meta.posX, meta.posZ));
            Assert.IsTrue(sim.world.grid.Walkable((int)Math.Floor(meta.posX), (int)Math.Floor(meta.posZ)));
            Assert.IsTrue(sim.world.IsOnMap("banco"));
            Assert.IsFalse(sim.world.IsOnMap(sim.housing.PlayerHome));
            var door = sim.world.Entry("banco");
            Assert.IsNotNull(sim.world.FindPath(meta.posX, meta.posZ, door.x, door.z), "walk from the stop to the bank");

            // And back.
            var back = Option(sim, "bus_stop_centro", "district:" + Poor);
            Assert.IsNotNull(back);
            Assert.IsTrue(back.execute().success);
            Assert.AreEqual(Poor, sim.travel.District);
            Assert.AreEqual("bus_stop", sim.state.meta.locationPlaceId);
            Assert.AreEqual(money - 2 * fare, sim.PlayerMoney, 0.001);
            Assert.AreEqual(2 * TravelSystem.BusMinutes, sim.Now - before);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001);
        }

        [Test]
        public void TheBusReachesEveryDistrictAndBack()
        {
            var sim = Game(500);
            double total = sim.economy.TotalMoney();
            foreach (var d in sim.world.Districts)
            {
                if (d.id == sim.travel.District) continue;
                var ride = Option(sim, sim.world.layout.busStop, "district:" + d.id);
                Assert.IsNotNull(ride, "a bus to " + d.name);
                Assert.IsTrue(ride.execute().success);
                Assert.AreEqual(d.id, sim.travel.District);
                Assert.AreEqual(d.busStop, sim.state.meta.locationPlaceId);
                Assert.AreEqual(d.busStop, sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
                // From the stop, every building of the district is a walk away.
                foreach (var b in d.buildings)
                {
                    var door = sim.world.Entry(b.placeId);
                    Assert.IsNotNull(sim.world.FindPath(sim.state.meta.posX, sim.state.meta.posZ, door.x, door.z), d.id + ": walk to " + b.placeId);
                }
            }
            Assert.IsTrue(sim.travel.Ride(Poor).success);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001);
        }

        [Test]
        public void NoMoneyNoRide()
        {
            var sim = Game(0);
            var account = sim.AccountOf(sim.Player);
            if (account.balance > 0) sim.economy.Transfer(account.id, sim.state.economy.worldAccountId, account.balance, "teste");
            long before = sim.Now;
            var ride = Option(sim, "bus_stop", "district:" + Centro);
            Assert.IsNotNull(ride);
            Assert.IsFalse(ride.enabled);
            var result = sim.travel.Ride(Centro);
            Assert.IsFalse(result.success);
            Assert.AreEqual(Poor, sim.travel.District);
            Assert.AreEqual(before, sim.Now);
            Assert.IsFalse(sim.travel.Ride("nowhere").success);
            Assert.IsFalse(sim.travel.Ride(Poor).success, "already here");
        }

        [Test]
        public void OffMapPlacesAreStillReachedFromTheBusStop()
        {
            var sim = Game();
            foreach (var stop in new[] { "bus_stop", "bus_stop_centro" })
            {
                var options = sim.interactions.GetOptions(InteractionTarget.Place(stop));
                Assert.IsTrue(options.Exists(o => o.id == "bus:transportadora"), stop + ": the carrier is still a bus destination");
                foreach (var id in CentroBusinesses)
                    Assert.IsFalse(options.Exists(o => o.id == "bus:" + id), id + " is walkable now, not a menu at the bus stop");
            }
        }

        [Test]
        public void SaveAndLoadRestoreDistrictAndPosition()
        {
            var sim = Game();
            Assert.IsTrue(sim.travel.Ride(Centro).success);
            // The player walks into the bank; the visual layer records the position in the save.
            var door = sim.world.Entry("banco");
            var meta = sim.state.meta;
            meta.posX = door.x; meta.posZ = door.z; meta.hasPos = true; meta.locationPlaceId = "banco";

            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var loaded = SaveSerializer.Load(sim.content, storage);

            Assert.AreEqual(Centro, loaded.travel.District);
            Assert.AreEqual(Centro, loaded.world.DistrictId);
            Assert.IsTrue(loaded.state.meta.hasPos);
            Assert.AreEqual(door.x, loaded.state.meta.posX, 0.001);
            Assert.AreEqual(door.z, loaded.state.meta.posZ, 0.001);
            Assert.AreEqual("banco", loaded.state.meta.locationPlaceId);
            Assert.AreEqual("banco", loaded.world.PlaceAt(loaded.state.meta.posX, loaded.state.meta.posZ), "the saved position is read on the saved district's map");
            Assert.AreEqual(Poor, sim.content.world.startDistrict);

            // A save from before districts existed has no district: it opens in the starting one, where its position was taken.
            sim = Game();
            sim.state.meta.districtId = "";
            sim.state.meta.posX = 5.5f; sim.state.meta.posZ = 10.5f; sim.state.meta.hasPos = true;
            SaveSerializer.Save(sim, storage);
            loaded = SaveSerializer.Load(sim.content, storage);
            Assert.AreEqual(Poor, loaded.travel.District);
            Assert.IsTrue(loaded.state.meta.hasPos);
            Assert.AreEqual(5.5f, loaded.state.meta.posX, 0.001);

            // An unknown district (content changed) falls back to the starting one at its spawn point.
            sim.state.meta.districtId = "bairro_que_nao_existe";
            SaveSerializer.Save(sim, storage);
            loaded = SaveSerializer.Load(sim.content, storage);
            Assert.AreEqual(Poor, loaded.travel.District);
            Assert.IsFalse(loaded.state.meta.hasPos);
        }

        [Test]
        public void RelocateCarriesThePlayerAcrossDistrictsForFree()
        {
            var sim = Game();
            Assert.IsTrue(sim.travel.Ride(Centro).success);
            double money = sim.PlayerMoney;
            long now = sim.Now;
            string home = sim.housing.PlayerHome;
            sim.travel.Relocate(home);
            Assert.AreEqual(Poor, sim.travel.District);
            Assert.AreEqual(home, sim.state.meta.locationPlaceId);
            Assert.AreEqual(home, sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
            Assert.AreEqual(money, sim.PlayerMoney, 0.001);
            Assert.AreEqual(now, sim.Now);

            // A place that is on no map leaves the player at the bus stop of the district they are in.
            sim.travel.Relocate("transportadora");
            Assert.AreEqual(Poor, sim.travel.District);
            Assert.AreEqual("bus_stop", sim.state.meta.locationPlaceId);
        }

        // ------------------------------------------------------------------ downtown businesses

        [Test]
        public void CentroBusinessesWorkForThePlayer()
        {
            var sim = Game();
            Assert.IsTrue(sim.travel.Ride(Centro).success);
            Assert.That(GameCalendar.MinuteOfDay(sim.Now) / 60, Is.InRange(10, 15), "the test runs while everything is open");
            double total = sim.economy.TotalMoney();

            foreach (var id in CentroBusinesses)
            {
                Assert.IsNotNull(sim.BusinessAt(id), id + " is a business");
                Assert.IsTrue(sim.interactions.IsOpen(id), id + " is open");
                var target = InteractionTarget.Place(id);
                Assert.IsFalse(string.IsNullOrEmpty(sim.interactions.Title(target)));
                Assert.IsNotNull(Option(sim, id, "jobs"), id + ": job search");
                foreach (var o in sim.world.ObjectsIn(id))
                    Assert.IsNotNull(sim.interactions.GetOptions(InteractionTarget.Object(o.placeId, o.type, o.owner ?? "")));
                Assert.Greater(sim.world.ObjectsIn(id).FindAll(o => o.work).Count, 0, id + " has a work station for its staff");
            }

            // Job search lists real openings (a child is not eligible yet, but sees them).
            var openings = Option(sim, "banco", "jobs").children();
            Assert.Greater(openings.Count, 0);
            Assert.IsTrue(openings.TrueForAll(o => o.id.StartsWith("apply:")));

            // Shopping at the department store.
            var shop = Option(sim, "loja_centro", "shop");
            Assert.IsNotNull(shop, "Magazine Central sells things");
            Assert.IsTrue(shop.enabled, shop.detail);
            var goods = shop.children();
            Assert.Greater(goods.Count, 0);
            var affordable = goods.Find(o => o.enabled);
            Assert.IsNotNull(affordable, "something the player can buy");
            double money = sim.PlayerMoney;
            Assert.IsTrue(affordable.execute().success);
            Assert.Less(sim.PlayerMoney, money);
            Assert.IsNotNull(sim.interactions.GetOptions(InteractionTarget.Object("loja_centro", "checkout")).Find(o => o.id == "shop"), "the checkout sells too");

            // A meal at the restaurant, a consultation at the hospital, courses at the college.
            Assert.IsNotNull(Option(sim, "restaurante_centro", "shop"), "the restaurant serves meals");
            var care = Option(sim, "hospital", "act:consulta_publica");
            Assert.IsNotNull(care, "public health care at the hospital");
            Assert.IsTrue(care.enabled, care.detail);
            Assert.IsTrue(care.execute().success);
            var courses = Option(sim, "faculdade", "courses");
            Assert.IsNotNull(courses, "the college lists its courses");
            Assert.Greater(courses.children().Count, 0);

            // The square and the bus stop behave like their counterparts in the poor district.
            Assert.IsNotNull(Option(sim, "praca_centro", "act:exercise"));
            Assert.IsNotNull(sim.world.FindObject("praca_centro", "fountain"));
            Assert.IsNotNull(sim.world.FindObject("praca_centro", "bench"));

            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "money conserved while shopping downtown");
        }

        [Test]
        public void AnAdultCanBeHiredDowntownAndWorkThere()
        {
            var sim = Game(300, 0);
            var p = sim.Player;
            TestSupport.LiveUntilAge(sim, 18);
            Assert.IsFalse(sim.state.meta.gameOver);
            var biz = sim.BusinessAt("loja_centro");
            sim.career.Hire(p, biz, sim.content.professions["vendedor"], 0, false, false);
            Assert.IsTrue(sim.career.HasShiftJob(p));
            Assert.IsTrue(sim.travel.Ride(Centro).success || sim.travel.District == Centro);
            var options = sim.interactions.GetOptions(InteractionTarget.Place("loja_centro"));
            Assert.IsTrue(options.Exists(o => o.id == "work"), "the employee can work a shift at the store");
            Assert.IsTrue(options.Exists(o => o.id == "boss"));
        }

        // ------------------------------------------------------------------ routine and life skip

        /// <summary>Monday of the coming week at 06:00, reached by living the routine.</summary>
        static void LiveToNextMonday(Simulation sim)
        {
            int guard = 0;
            do TestSupport.LiveDays(sim, 1);
            while ((GameCalendar.Weekday(sim.Today) != 0 || !sim.education.IsSchoolDay(sim.Today)) && guard++ < 400);
        }

        static void Skip(Simulation sim, SkipKind kind)
        {
            sim.skipper.Begin(kind);
            int guard = 0;
            while (!sim.skipper.Step(7) && guard++ < 400) TestSupport.ResolvePending(sim);
            if (sim.skipper.Running) { TestSupport.ResolvePending(sim); sim.skipper.Abort(); }
        }

        [Test]
        public void SkipFromDowntownBringsASchoolChildBackAndChargesTheBus()
        {
            var sim = Game(200, 0);
            LiveToNextMonday(sim);
            Assert.IsTrue(sim.Player.education.InBasicSchool, "the player starts as a school child");
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.travel.Ride(Centro).success);
            double money = sim.PlayerMoney;
            double fare = sim.travel.Fare;
            long start = sim.Now;
            Assert.Less(GameCalendar.MinuteOfDay(start), EducationSystem.ClassEnd - 120, "class is still ahead");

            // Until noon: the child must be back in the poor district for school, by bus.
            sim.routine.RunUntil(sim.Today * GameCalendar.MinutesPerDay + 12 * 60);
            Assert.AreEqual(Poor, sim.travel.District, "school is in the poor district");
            Assert.AreEqual("school_public", sim.state.meta.locationPlaceId);
            Assert.AreEqual("school_public", sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
            Assert.LessOrEqual(sim.PlayerMoney, money - fare + 0.001, "the trip back was paid");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // After the rest of the day the avatar is home, in the same district.
            TestSupport.ResolvePending(sim);
            Skip(sim, SkipKind.NextDay);
            Assert.AreEqual(Poor, sim.travel.District);
            if (!sim.events.HasPending) Assert.AreEqual(sim.housing.PlayerHome, sim.state.meta.locationPlaceId);
        }

        [Test]
        public void WorkingDowntownCommutesByBusEveryDay()
        {
            var sim = Game(300, 0);
            var p = sim.Player;
            TestSupport.LiveUntilAge(sim, 19);
            Assert.IsFalse(sim.state.meta.gameOver);
            // Out of school and with a full-time job at the department store downtown.
            if (p.job != null) sim.career.Quit(p);
            p.education.courseId = "";
            sim.career.Hire(p, sim.BusinessAt("loja_centro"), sim.content.professions["vendedor"], 0, false, false);
            Assert.IsFalse(p.education.InBasicSchool, "an adult");
            Assert.IsFalse(p.education.InCourse);
            LiveToMondayMorning(sim);
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 200, "teste");
            Assert.AreEqual(Poor, sim.travel.District, "nights are spent at home");
            Assert.AreEqual(sim.housing.PlayerHome, sim.state.meta.locationPlaceId);

            double total = sim.economy.TotalMoney();
            long day = sim.Today;
            int rides = 0;

            // Mid-morning: at work, downtown, after a paid trip that took time.
            sim.routine.RunUntil(day * GameCalendar.MinutesPerDay + 10 * 60);
            TestSupport.ResolvePending(sim);
            Assert.AreEqual(Centro, sim.travel.District, "the shift is downtown");
            Assert.AreEqual("loja_centro", sim.state.meta.locationPlaceId);
            Assert.AreEqual("loja_centro", sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
            Assert.Greater(p.job.monthMinutesToday, 0, "the shift is being worked");

            // Evening: back home, in the poor district.
            sim.routine.RunUntil(day * GameCalendar.MinutesPerDay + 20 * 60);
            TestSupport.ResolvePending(sim);
            Assert.AreEqual(day, sim.Today);
            Assert.AreEqual(Poor, sim.travel.District, "free time is spent around home");
            Assert.AreEqual(sim.housing.PlayerHome, sim.state.meta.locationPlaceId);

            foreach (var txn in sim.AccountOf(p).statement) if (txn.day == day && txn.memo == "Ônibus") rides++;
            Assert.AreEqual(2, rides, "one fare each way");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "fares and wages are transfers");

            // A whole week on autopilot ends at home with the job kept.
            Skip(sim, SkipKind.Week);
            TestSupport.ResolvePending(sim);
            Assert.IsNotNull(p.job, "still employed after a week of commuting");
            Assert.AreEqual(Poor, sim.travel.District);
        }

        static void LiveToMondayMorning(Simulation sim)
        {
            int guard = 0;
            do TestSupport.LiveDays(sim, 1);
            while (GameCalendar.Weekday(sim.Today) != 0 && guard++ < 20);
        }

        [Test]
        public void WithoutMoneyTheRoutineWalksAndStillArrives()
        {
            var sim = Game(0, 0);
            LiveToNextMonday(sim);
            var account = sim.AccountOf(sim.Player);
            // Stranded downtown without a cent.
            sim.travel.Relocate("praca_centro");
            Assert.AreEqual(Centro, sim.travel.District);
            if (account.balance > 0) sim.economy.Transfer(account.id, sim.state.economy.worldAccountId, account.balance, "teste");
            double total = sim.economy.TotalMoney();
            long start = sim.Now;
            sim.routine.RunUntil(sim.Today * GameCalendar.MinutesPerDay + 12 * 60);
            Assert.AreEqual(Poor, sim.travel.District, "nobody is left behind in another district");
            Assert.GreaterOrEqual(sim.PlayerMoney, -0.001);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Greater(sim.Now, start);
        }
    }
}
