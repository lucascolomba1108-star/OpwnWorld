using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The city is ONE walkable map made of neighbourhoods (sectors): everything can be reached on foot and the city bus
    /// only saves the walk. These tests cover the layout itself (doors reachable, nothing overlapping, rooms inside the
    /// homes), getting around, saving far from home, what the downtown businesses offer and how the routine commutes.
    /// </summary>
    [TestFixture]
    public class DistrictTests
    {
        const string City = "cidade";
        const string Poor = "pobre", Centro = "comercial", Middle = "medio", Upscale = "nobre";
        static readonly string[] Residential = { Poor, Middle, Upscale, "lago", "velha" };
        static readonly string[] Sectors = { Poor, Centro, Middle, Upscale, "industrial", "gangue", "lago", "velha", "colina", "arredores" };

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
            "picnic_table", "litter_bin", "hoop", "goal", "lounger", "parasol", "fuel_pump", "fuel_canopy", "hedge", "planter", "bike_rack", "sculpture", "flagpole",
            "tree_shade", "tree_ipe", "tree_palm", "tree_mango", "tree_ornamental", "tree_pine", "tree_flamboyant",
            "airliner", "light_plane", "control_tower", "jet_bridge", "hangar", "windsock", "floodlight", "radar", "baggage_train", "airfence",
            "fountain_grand", "gazebo", "rose_bed", "bush_big", "reeds", "rock", "pond",
            "dumpster", "pallet_stack", "barrels", "container", "scrap_pile", "tyre_stack", "trash_bags", "crate_stack", "pipe_stack", "forklift", "weeds",
            "lighthouse", "lifeguard_tower", "sailboat", "fishing_boat", "beach_kiosk", "surf_rack", "volley_net", "buoy", "coach",
            "tree_fir_snow", "bush_snow", "snowman", "snow_pile", "log_pile", "sled", "ski_rack", "lift_station", "lift_tower", "ski_gate", "snow_fence", "fire_pit", "skate_hut",
            "silo", "windmill", "tractor", "hay_bale", "scarecrow", "fence_wood", "cow", "water_trough", "market_stall"
        };

        static readonly HashSet<string> ZoneKinds = new HashSet<string>
        {
            "road", "crosswalk", "sidewalk", "plaza", "yard", "dirt", "parking", "path", "lawn", "court", "water", "pool",
            "airfield", "runway", "taxiway", "apron", "sea", "shallows", "sand", "deck",
            "piste", "ice", "track", "crop", "wheat", "pasture", "none"
        };

        /// <summary>Place types that must exist at least once somewhere a player can walk into.</summary>
        static readonly string[] NewPlaceTypes =
        {
            "gym", "bar", "cafe", "pizzeria", "ice_cream", "butcher", "greengrocer", "convenience", "barber", "laundromat", "pet_shop", "vet",
            "bookstore", "stationery", "hardware", "gas_station", "post_office", "library", "cinema", "nightclub", "mall", "park", "sports_court",
            "pool_club", "clothing_store", "electronics_store", "furniture_store", "toy_store", "car_dealer", "hotel", "museum", "theater",
            "private_school", "community_center", "spa", "coworking",
            "factory", "warehouse", "internet_cafe", "pawn_shop", "scrapyard", "hideout", "prison", "bus_terminal", "airport"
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
        public void TheCityIsOneMapMadeOfNeighbourhoods()
        {
            var world = TestSupport.Content().world;
            Assert.AreEqual(4, world.districts.Count, "Northvale, Coral Bay (see CoastTests), Silverpine and Willow Creek (see TownTests)");
            Assert.AreEqual(City, world.startDistrict);
            var city = world.Start;
            Assert.AreSame(world.District(City), city);
            Assert.IsFalse(string.IsNullOrEmpty(city.name));
            Assert.GreaterOrEqual(city.width, 600);
            Assert.GreaterOrEqual(city.depth, 600);
            Assert.GreaterOrEqual(city.buildings.Count, 500);

            var map = new WorldMap(world, City);
            Assert.AreEqual(City, map.DistrictId);
            Assert.AreSame(city, map.layout);
            Assert.AreEqual(Sectors.Length, city.sectors.Count);
            foreach (var id in Sectors)
            {
                var sector = city.sectors.Find(x => x.id == id);
                Assert.IsNotNull(sector, id);
                Assert.IsFalse(string.IsNullOrEmpty(sector.name), id + " needs a name for the interface");
                Assert.AreEqual(sector.name, map.SectorName(id));
                Assert.IsTrue(map.stops.Exists(stop => map.SectorOf(stop) == id), id + " has a bus stop");
                int buildings = city.buildings.FindAll(b => map.SectorOf(b.placeId) == id).Count;
                Assert.GreaterOrEqual(buildings, 25, id + " is a whole neighbourhood");
            }
            Assert.AreEqual("Riverside", map.SectorName(Poor));
            Assert.AreEqual("Centro", map.SectorName(Centro));
            Assert.AreEqual("Maple Grove", map.SectorName(Middle));
            Assert.AreEqual("Golden Hills", map.SectorName(Upscale));

            foreach (var id in new[] { "home_player", "home_2", "home_3", "kitnet", "school_public", "supermarket", "bazar", "lanchonete" })
                Assert.AreEqual(Poor, map.SectorOf(id), id + " is still in Riverside");
            foreach (var id in CentroBusinesses)
                Assert.AreEqual(Centro, map.SectorOf(id), id + " has a building downtown");
            Assert.IsTrue(city.zones.Exists(z => z.kind == "crosswalk"), "crosswalks");
            Assert.IsTrue(city.zones.Exists(z => z.kind == "parking"), "parking");
            Assert.IsTrue(city.zones.Exists(z => z.kind == "plaza"), "squares");

            Assert.IsTrue(map.IsOnMap(city.busStop));
            Assert.IsTrue(map.grid.Walkable((int)Math.Floor(city.spawnX), (int)Math.Floor(city.spawnZ)), "spawn is walkable");
            Assert.AreEqual(Poor, map.SectorAt(city.spawnX, city.spawnZ).id, "a new life starts in the poor neighbourhood");
        }

        [Test]
        public void PlacesAndLayoutsAgree()
        {
            var content = TestSupport.Content();
            var laidOut = new HashSet<string>();
            WorldMap map = null;
            foreach (var d in content.world.districts)
            {
                map = new WorldMap(content.world, d.id);
                var ids = new List<string>();
                foreach (var b in d.buildings) ids.Add(b.placeId);
                foreach (var a in d.areas) ids.Add(a.placeId);
                foreach (var id in ids)
                {
                    Assert.IsTrue(laidOut.Add(id), id + " is laid out twice");
                    var place = content.places[id];
                    Assert.IsFalse(place.offMap, id + " is walkable, so it cannot be off-map");
                    Assert.AreEqual(d.id, map.DistrictOf(id));
                    Assert.AreEqual(place.district, map.SectorOf(id), id + ": places.json and the map agree on the neighbourhood");
                }
            }
            foreach (var place in content.placeList)
            {
                if (place.offMap) Assert.IsNull(map.DistrictOf(place.id), place.id + " is off-map but has a layout");
                else Assert.IsTrue(laidOut.Contains(place.id), place.id + " is on-map but nothing lays it out");
            }
            foreach (var id in CentroBusinesses)
            {
                Assert.AreEqual(Centro, content.places[id].district, id);
                Assert.IsFalse(content.places[id].offMap, id);
            }
            // Companies that used to be "somewhere else in town" have an address now.
            Assert.IsFalse(content.places["transportadora"].offMap);
            Assert.AreEqual("industrial", new WorldMap(content.world, City).SectorOf("transportadora"));
            Assert.IsTrue(content.places["offmap_residencial"].offMap);
        }

        [Test]
        public void EveryPlaceIsReachableOnFootFromTheSpawn()
        {
            var world = TestSupport.Content().world;
            foreach (var d in world.districts)
            {
                var map = new WorldMap(world, d.id);
                var stop = map.BusStop();
                Assert.AreEqual(d.busStop, map.PlaceAt(stop.x, stop.z), d.id + ": the bus leaves passengers at the stop");
                // The path finder never cuts corners, so a flood fill from the spawn sees exactly what can be walked to.
                var reached = Flood(map, (int)Math.Floor(d.spawnX), (int)Math.Floor(d.spawnZ));
                Func<NavPoint, bool> ok = p => reached[(int)Math.Floor(p.z) * d.width + (int)Math.Floor(p.x)];
                Assert.IsTrue(ok(stop));
                foreach (var b in d.buildings)
                {
                    var inside = map.Entry(b.placeId);
                    var outside = map.Outside(b.placeId);
                    Assert.AreEqual(b.placeId, map.PlaceAt(inside.x, inside.z), "entry of " + b.placeId + " is indoors");
                    Assert.IsTrue(map.IsIndoors(inside.x, inside.z));
                    Assert.AreNotEqual(b.placeId, map.PlaceAt(outside.x, outside.z), "outside of " + b.placeId + " is outdoors");
                    Assert.IsTrue(ok(inside), d.id + ": no way into " + b.placeId);
                    Assert.IsTrue(ok(outside), d.id + ": no way to the door of " + b.placeId);
                }
                foreach (var a in d.areas)
                {
                    var e = map.Entry(a.placeId);
                    Assert.AreEqual(a.placeId, map.PlaceAt(e.x, e.z), "entry of " + a.placeId);
                    Assert.IsTrue(ok(e), d.id + ": no way to " + a.placeId);
                }
                foreach (var o in map.objects)
                {
                    Assert.IsTrue(map.grid.Walkable((int)Math.Floor(o.standX), (int)Math.Floor(o.standZ)), "nowhere to stand next to " + o.type + " in " + o.placeId);
                    Assert.IsTrue(ok(new NavPoint(o.standX, o.standZ)), d.id + ": cannot reach " + o.type + " in " + o.placeId);
                }
            }
        }

        [Test]
        public void ThePlayerCanWalkFromHomeToAnywhereInTown()
        {
            // "If I want to walk to the office, I can": real routes from the first home's door to the far ends of the city.
            var sim = TestSupport.NewGame();
            var map = sim.world;
            var home = map.Outside(sim.housing.PlayerHome);
            foreach (var id in new[] { "tech_company", "banco", "fabrica_alimentos", "esconderijo", "presidio", "aeroporto", "rodoviaria", "shopping" })
            {
                Assert.IsTrue(map.IsOnMap(id), id);
                var door = map.Entry(id);
                var path = map.FindPath(home.x, home.z, door.x, door.z);
                Assert.IsNotNull(path, "no way on foot to " + id);
                Assert.Greater(path.Count, 2);
                Assert.AreEqual(id, map.PlaceAt(path[path.Count - 1].x, path[path.Count - 1].z));
            }
            // Walking costs nothing but the time on the clock; the routine knows how long a way is.
            Assert.AreEqual(0, TravelSystem.WalkTime(TravelSystem.NearCells));
            Assert.Greater(TravelSystem.WalkTime(400), TravelSystem.BusTime(400));
            Assert.LessOrEqual(TravelSystem.WalkTime(5000), TravelSystem.WalkMinutes);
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
                        if (z.kind != "yard" && z.kind != "dirt" && z.kind != "lawn" && z.kind != "path" && z.kind != "sand")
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
                        foreach (var wl in b.walls)
                            Assert.IsFalse(Overlap(f.x, f.z, f.w, f.d, wl.x, wl.z, wl.w, wl.d), b.placeId + ": " + f.type + " is inside an inner wall");
                        for (int m = k + 1; m < b.objects.Count; m++)
                        {
                            var g = b.objects[m];
                            Assert.IsFalse(Overlap(f.x, f.z, f.w, f.d, g.x, g.z, g.w, g.d), b.placeId + ": " + f.type + " overlaps " + g.type);
                        }
                    }
                    foreach (var wl in b.walls)
                        Assert.IsTrue(wl.w >= 1 && wl.d >= 1 && wl.x >= 1 && wl.z >= 1 && wl.x + wl.w <= b.w - 1 && wl.z + wl.d <= b.d - 1, b.placeId + ": inner wall outside the floor");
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
                Assert.IsTrue(content.placeList.Exists(p => p.type == type && map.DistrictOf(p.id) != null), "no " + type + " anywhere in town");
            }
            // The everyday ones are near home in every residential district.
            string[][] everyday =
            {
                new[] { "supermarket", "convenience" }, new[] { "bakery" }, new[] { "pharmacy" }, new[] { "bar" },
                new[] { "cafe", "restaurant", "pizzeria" }, new[] { "gym" }, new[] { "barber", "salon" }
            };
            foreach (var district in Residential)
                foreach (var kinds in everyday)
                    Assert.IsTrue(content.placeList.Exists(p => Array.IndexOf(kinds, p.type) >= 0 && map.SectorOf(p.id) == district),
                        district + " has no " + string.Join("/", kinds));
            // Every neighbourhood has variety: many different kinds of places, not rows of the same house.
            foreach (var sector in Sectors)
            {
                var kinds = new HashSet<string>();
                foreach (var p in content.placeList) if (map.SectorOf(p.id) == sector) kinds.Add(p.type);
                Assert.GreaterOrEqual(kinds.Count, sector == "arredores" ? 6 : 10, sector + " has little variety");
            }
        }

        [Test]
        public void HomesForRentEverywhereAndPricierUptown()
        {
            var content = TestSupport.Content();
            var maps = new Dictionary<string, WorldMap>();
            foreach (var layout in content.world.districts) maps[layout.id] = new WorldMap(content.world, layout.id);
            var map = maps[City];
            var cheapest = new Dictionary<string, float>();
            var comfort = new Dictionary<string, float>();
            foreach (var p in content.placeList)
            {
                if (p.type != "home" || !p.rentable) continue;
                string d = maps[map.DistrictOf(p.id) ?? City].SectorOf(p.id);
                Assert.IsNotNull(d, p.id + " can be visited before renting");
                Assert.Greater(p.rent, 0, p.id);
                Assert.That(p.comfort, Is.InRange(0f, 1f), p.id);
                if (!cheapest.ContainsKey(d) || p.rent < cheapest[d]) cheapest[d] = p.rent;
                if (!comfort.ContainsKey(d) || p.comfort > comfort[d]) comfort[d] = p.comfort;
            }
            foreach (var sector in Sectors) Assert.IsTrue(cheapest.ContainsKey(sector), sector + " has a home for rent");
            Assert.Less(cheapest["gangue"], cheapest[Poor]);
            Assert.Less(cheapest[Poor], cheapest[Middle]);
            Assert.Less(cheapest[Middle], cheapest["lago"]);
            Assert.Less(cheapest["lago"], cheapest[Upscale]);
            Assert.Less(comfort[Poor], comfort[Middle]);
            Assert.Less(comfort[Middle], comfort[Upscale]);
            // Coral Bay: the fishing village is the cheap end, the seafront and Palm Heights the dear one.
            foreach (var sector in new[] { "vila", "orla", "palmar" }) Assert.IsTrue(cheapest.ContainsKey(sector), sector + " has a home for rent");
            Assert.Less(cheapest["vila"], cheapest["orla"]);
            Assert.Less(cheapest["vila"], cheapest["palmar"]);
        }

        [Test]
        public void HomesHaveRoomsAndEveryClassBuildsItsOwnWay()
        {
            var content = TestSupport.Content();
            var city = content.world.Start;
            var map = new WorldMap(content.world);
            int homes = 0, withRooms = 0;
            var styles = new Dictionary<string, HashSet<string>>();
            foreach (var b in city.buildings)
            {
                if (content.places[b.placeId].type != "home") continue;
                homes++;
                string sector = map.SectorOf(b.placeId);
                if (!styles.ContainsKey(sector)) styles[sector] = new HashSet<string>();
                styles[sector].Add(b.style);
                if (b.walls.Count == 0) continue;
                withRooms++;
                // Inner walls leave doorways: every free cell of the floor is still connected to the front door.
                var blocked = new bool[b.w * b.d];
                foreach (var wl in b.walls)
                    for (int z = wl.z; z < wl.z + wl.d; z++)
                        for (int x = wl.x; x < wl.x + wl.w; x++) blocked[z * b.w + x] = true;
                var door = map.Entry(b.placeId);
                var seen = new bool[b.w * b.d];
                var queue = new Queue<int>();
                int start = ((int)Math.Floor(door.z) - b.z) * b.w + (int)Math.Floor(door.x) - b.x;
                seen[start] = true; queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int c = queue.Dequeue(), x = c % b.w, z = c / b.w;
                    foreach (var n in new[] { c + 1, c - 1, c + b.w, c - b.w })
                    {
                        int nx = n % b.w, nz = n / b.w;
                        if (nx < 1 || nz < 1 || nx > b.w - 2 || nz > b.d - 2 || Math.Abs(nx - x) + Math.Abs(nz - z) != 1 || blocked[n] || seen[n]) continue;
                        seen[n] = true; queue.Enqueue(n);
                    }
                }
                for (int z = 1; z <= b.d - 2; z++)
                    for (int x = 1; x <= b.w - 2; x++)
                        if (!blocked[z * b.w + x]) Assert.IsTrue(seen[z * b.w + x], b.placeId + ": a room without a doorway");
                // A bathroom and a bedroom are behind walls, away from the front door.
                Assert.IsTrue(b.objects.Exists(o => o.type == "toilet"), b.placeId);
                Assert.IsTrue(b.objects.Exists(o => o.type == "bed"), b.placeId);
            }
            Assert.GreaterOrEqual(homes, 250);
            Assert.GreaterOrEqual(withRooms * 10, homes * 7, "most homes are split into rooms");
            // The architecture follows the social class of the neighbourhood.
            Assert.IsTrue(styles[Poor].Contains("humble"));
            Assert.IsTrue(styles["gangue"].Contains("rundown"));
            Assert.IsTrue(styles["velha"].Contains("townhouse"));
            Assert.IsTrue(styles["lago"].Contains("cottage"));
            Assert.IsTrue(styles[Upscale].Contains("villa"));
            Assert.IsTrue(styles["colina"].Contains("modern"));
            Assert.IsTrue(styles[Centro].Contains("apartment") || styles[Centro].Contains("tower"));
        }

        [Test]
        public void SidewalksDoNotRunOverStreets()
        {
            // The 3D builder stacks zones by kind (a sidewalk is taller than asphalt), so a sidewalk drawn across a street
            // would hide its crosswalk. The city is authored without such overlaps.
            var city = TestSupport.Content().world.Start;
            var road = new bool[city.width * city.depth];
            foreach (var r in city.zones)
                if (r.kind == "road" || r.kind == "crosswalk")
                    for (int z = r.z; z < r.z + r.d; z++)
                        for (int x = r.x; x < r.x + r.w; x++) road[z * city.width + x] = true;
            foreach (var s in city.zones)
            {
                if (s.kind != "sidewalk" && s.kind != "plaza") continue;
                for (int z = s.z; z < s.z + s.d; z++)
                    for (int x = s.x; x < s.x + s.w; x++)
                        Assert.IsFalse(road[z * city.width + x], s.kind + " at " + x + "," + z + " crosses a street");
            }
        }

        // ------------------------------------------------------------------ getting around

        [Test]
        public void ANewLifeStartsInThePoorNeighbourhood()
        {
            var sim = TestSupport.NewGame();
            Assert.AreEqual(City, sim.travel.District);
            Assert.AreEqual(City, sim.state.meta.districtId);
            Assert.AreEqual(Poor, sim.travel.Sector);
            Assert.AreEqual(Poor, sim.world.SectorOf(sim.housing.PlayerHome));
            Assert.IsTrue(sim.world.IsOnMap("banco"), "downtown is part of the same map");
            Assert.AreEqual(Centro, sim.world.SectorOf("banco"));
            StringAssert.Contains("Centro", sim.travel.Elsewhere("banco"));
            Assert.AreEqual("", sim.travel.Elsewhere("supermarket"));
        }

        [Test]
        public void TheCityBusRidesBetweenStopsForAFare()
        {
            var sim = Game();
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney, treasury = sim.GetAccount(sim.state.economy.treasuryAccountId).balance;
            double fare = sim.travel.Fare;
            long before = sim.Now;
            int placement = sim.travel.Placement;

            var ride = Option(sim, "bus_stop", "stop:bus_stop_centro");
            Assert.IsNotNull(ride, "the bus stop offers the trip downtown");
            Assert.IsTrue(ride.enabled, ride.detail);
            StringAssert.Contains("Centro", ride.label);
            Assert.IsNull(Option(sim, "bus_stop", "stop:bus_stop"), "no trip to where you already are");
            int minutes = sim.travel.StopMinutes("bus_stop", "bus_stop_centro");
            Assert.That(minutes, Is.InRange(6, TravelSystem.BusMinutes));

            sim.travel.Relocate("bus_stop");
            before = sim.Now;
            var result = ride.execute();
            Assert.IsTrue(result.success, result.message);
            Assert.AreEqual(City, sim.travel.District, "still the same city, the same map");
            Assert.AreEqual(Centro, sim.travel.Sector);
            Assert.AreEqual(minutes, sim.Now - before);
            Assert.AreEqual(money - fare, sim.PlayerMoney, 0.001);
            Assert.AreEqual(treasury + fare, sim.GetAccount(sim.state.economy.treasuryAccountId).balance, 0.001);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001, "the fare is a transfer, not money destroyed");
            Assert.Greater(sim.travel.Placement, placement, "the visual layer is told the player was moved");

            // The player gets off at the destination's stop and walks from there.
            var meta = sim.state.meta;
            Assert.IsTrue(meta.hasPos);
            Assert.AreEqual("bus_stop_centro", meta.locationPlaceId);
            Assert.AreEqual("bus_stop_centro", sim.world.PlaceAt(meta.posX, meta.posZ));
            Assert.IsTrue(sim.world.grid.Walkable((int)Math.Floor(meta.posX), (int)Math.Floor(meta.posZ)));
            var door = sim.world.Entry("banco");
            Assert.IsNotNull(sim.world.FindPath(meta.posX, meta.posZ, door.x, door.z), "walk from the stop to the bank");

            // And back.
            var back = Option(sim, "bus_stop_centro", "stop:bus_stop");
            Assert.IsNotNull(back);
            Assert.IsTrue(back.execute().success);
            Assert.AreEqual(Poor, sim.travel.Sector);
            Assert.AreEqual("bus_stop", sim.state.meta.locationPlaceId);
            Assert.AreEqual(money - 2 * fare, sim.PlayerMoney, 0.001);
            Assert.AreEqual(2 * minutes, sim.Now - before);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001);
        }

        [Test]
        public void TheBusReachesEveryNeighbourhood()
        {
            var sim = Game(2000);
            double total = sim.economy.TotalMoney();
            Assert.GreaterOrEqual(sim.world.stops.Count, Sectors.Length);
            var seen = new HashSet<string>();
            foreach (var stop in new List<string>(sim.world.stops))
            {
                if (stop == sim.state.meta.locationPlaceId) { seen.Add(sim.travel.Sector); continue; }
                var here = sim.world.stops.Contains(sim.state.meta.locationPlaceId) ? sim.state.meta.locationPlaceId : "bus_stop";
                var ride = Option(sim, here, "stop:" + stop);
                Assert.IsNotNull(ride, "a bus to " + stop);
                Assert.IsTrue(ride.execute().success, stop);
                Assert.AreEqual(stop, sim.state.meta.locationPlaceId);
                Assert.AreEqual(stop, sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
                seen.Add(sim.travel.Sector);
            }
            foreach (var sector in Sectors) Assert.IsTrue(seen.Contains(sector), "no bus reaches " + sector);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.001);
        }

        [Test]
        public void NoMoneyNoRideButTheWalkIsFree()
        {
            var sim = Game(0);
            var account = sim.AccountOf(sim.Player);
            if (account.balance > 0) sim.economy.Transfer(account.id, sim.state.economy.worldAccountId, account.balance, "teste");
            sim.travel.Relocate("bus_stop");
            long before = sim.Now;
            var ride = Option(sim, "bus_stop", "stop:bus_stop_centro");
            Assert.IsNotNull(ride);
            Assert.IsFalse(ride.enabled);
            Assert.IsFalse(sim.travel.RideToStop("bus_stop_centro").success);
            Assert.AreEqual(Poor, sim.travel.Sector);
            Assert.AreEqual(before, sim.Now);
            Assert.IsFalse(sim.travel.RideToStop("nowhere").success);
            Assert.IsFalse(sim.travel.RideToStop("bus_stop").success, "already here");
            Assert.IsFalse(sim.travel.Ride("nowhere").success);
            Assert.IsFalse(sim.travel.Ride(City).success, "already in this city");
            var door = sim.world.Entry("banco");
            Assert.IsNotNull(sim.world.FindPath(sim.state.meta.posX, sim.state.meta.posZ, door.x, door.z), "downtown is a walk away");
        }

        [Test]
        public void WalkablePlacesAreNotBusMenus()
        {
            var sim = Game();
            foreach (var stop in new[] { "bus_stop", "bus_stop_centro" })
            {
                var options = sim.interactions.GetOptions(InteractionTarget.Place(stop));
                foreach (var id in CentroBusinesses)
                    Assert.IsFalse(options.Exists(o => o.id == "bus:" + id), id + " is walkable, not a menu at the bus stop");
                Assert.IsFalse(options.Exists(o => o.id == "bus:transportadora"), "the carrier has an address now");
            }
        }

        [Test]
        public void SaveAndLoadRestoreThePositionFarFromHome()
        {
            var sim = Game();
            sim.travel.Relocate("banco");
            var door = sim.world.Entry("banco");
            var meta = sim.state.meta;
            Assert.AreEqual(door.x, meta.posX, 0.001);

            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var loaded = SaveSerializer.Load(sim.content, storage);

            Assert.AreEqual(City, loaded.travel.District);
            Assert.AreEqual(City, loaded.world.DistrictId);
            Assert.AreEqual(Centro, loaded.travel.Sector);
            Assert.IsTrue(loaded.state.meta.hasPos);
            Assert.AreEqual(door.x, loaded.state.meta.posX, 0.001);
            Assert.AreEqual(door.z, loaded.state.meta.posZ, 0.001);
            Assert.AreEqual("banco", loaded.state.meta.locationPlaceId);
            Assert.AreEqual("banco", loaded.world.PlaceAt(loaded.state.meta.posX, loaded.state.meta.posZ));

            // A save without a district opens in the city, where its position was taken.
            sim = Game();
            sim.state.meta.districtId = "";
            float x = sim.content.world.Start.spawnX, z = sim.content.world.Start.spawnZ;
            sim.state.meta.posX = x; sim.state.meta.posZ = z; sim.state.meta.hasPos = true;
            SaveSerializer.Save(sim, storage);
            loaded = SaveSerializer.Load(sim.content, storage);
            Assert.AreEqual(City, loaded.travel.District);
            Assert.IsTrue(loaded.state.meta.hasPos);
            Assert.AreEqual(x, loaded.state.meta.posX, 0.001);

            // A save from when the neighbourhoods were separate maps (or any unknown map) starts again at the spawn point.
            sim.state.meta.districtId = "pobre";
            SaveSerializer.Save(sim, storage);
            loaded = SaveSerializer.Load(sim.content, storage);
            Assert.AreEqual(City, loaded.travel.District);
            Assert.IsFalse(loaded.state.meta.hasPos);
        }

        [Test]
        public void RelocateCarriesThePlayerForFree()
        {
            var sim = Game();
            sim.travel.Relocate("banco");
            Assert.AreEqual(Centro, sim.travel.Sector);
            double money = sim.PlayerMoney;
            long now = sim.Now;
            string home = sim.housing.PlayerHome;
            sim.travel.Relocate(home);
            Assert.AreEqual(Poor, sim.travel.Sector);
            Assert.AreEqual(home, sim.state.meta.locationPlaceId);
            Assert.AreEqual(home, sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
            Assert.AreEqual(money, sim.PlayerMoney, 0.001);
            Assert.AreEqual(now, sim.Now);

            // A place that is on no map leaves the player at the city's main bus stop.
            sim.travel.Relocate("offmap_residencial");
            Assert.AreEqual(City, sim.travel.District);
            Assert.AreEqual(sim.world.layout.busStop, sim.state.meta.locationPlaceId);
        }

        // ------------------------------------------------------------------ downtown businesses

        [Test]
        public void CentroBusinessesWorkForThePlayer()
        {
            var sim = Game();
            sim.travel.Relocate("praca_centro");
            Assert.That(GameCalendar.MinuteOfDay(sim.Now) / 60, Is.InRange(10, 15), "the test runs while everything is open");
            double total = sim.economy.TotalMoney();

            int hiring = 0;
            foreach (var id in CentroBusinesses)
            {
                Assert.IsNotNull(sim.BusinessAt(id), id + " is a business");
                Assert.IsTrue(sim.interactions.IsOpen(id), id + " is open");
                var target = InteractionTarget.Place(id);
                Assert.IsFalse(string.IsNullOrEmpty(sim.interactions.Title(target)));
                // The city is fully lived in: a place whose posts are all taken has no job to offer.
                if (sim.business.Vacancies(sim.BusinessAt(id)) > 0)
                {
                    Assert.IsNotNull(Option(sim, id, "jobs"), id + ": job search");
                    hiring++;
                }
                foreach (var o in sim.world.ObjectsIn(id))
                    Assert.IsNotNull(sim.interactions.GetOptions(InteractionTarget.Object(o.placeId, o.type, o.owner ?? "")));
                Assert.Greater(sim.world.ObjectsIn(id).FindAll(o => o.work).Count, 0, id + " has a work station for its staff");
            }
            Assert.Greater(hiring, CentroBusinesses.Length / 2, "most downtown places are hiring");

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
            sim.travel.Relocate("loja_centro");
            Assert.AreEqual(Centro, sim.travel.Sector);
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
            sim.travel.Relocate("praca_centro");
            Assert.Greater(sim.travel.CellsTo("school_public"), TravelSystem.WalkCells, "too far to simply walk");
            double money = sim.PlayerMoney;
            double fare = sim.travel.Fare;
            long start = sim.Now;
            Assert.Less(GameCalendar.MinuteOfDay(start), EducationSystem.ClassEnd - 120, "class is still ahead");

            // Until noon: the child must be back in Riverside for school, by bus.
            sim.routine.RunUntil(sim.Today * GameCalendar.MinutesPerDay + 12 * 60);
            Assert.AreEqual(Poor, sim.travel.Sector, "school is in Riverside");
            Assert.AreEqual("school_public", sim.state.meta.locationPlaceId);
            Assert.AreEqual("school_public", sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
            Assert.LessOrEqual(sim.PlayerMoney, money - fare + 0.001, "the trip back was paid");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // After the rest of the day the avatar is home, in the same district.
            TestSupport.ResolvePending(sim);
            Skip(sim, SkipKind.NextDay);
            Assert.AreEqual(Poor, sim.travel.Sector);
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
            Assert.AreEqual(Poor, sim.travel.Sector, "nights are spent at home");
            Assert.AreEqual(sim.housing.PlayerHome, sim.state.meta.locationPlaceId);

            double total = sim.economy.TotalMoney();
            long day = sim.Today;
            int rides = 0;

            // Mid-morning: at work, downtown, after a paid trip that took time.
            sim.routine.RunUntil(day * GameCalendar.MinutesPerDay + 10 * 60);
            TestSupport.ResolvePending(sim);
            Assert.AreEqual(Centro, sim.travel.Sector, "the shift is downtown");
            Assert.AreEqual("loja_centro", sim.state.meta.locationPlaceId);
            Assert.AreEqual("loja_centro", sim.world.PlaceAt(sim.state.meta.posX, sim.state.meta.posZ));
            Assert.Greater(p.job.minutesToday, 0, "the shift is being worked");

            // Evening: back home, in the poor district.
            sim.routine.RunUntil(day * GameCalendar.MinutesPerDay + 20 * 60);
            TestSupport.ResolvePending(sim);
            Assert.AreEqual(day, sim.Today);
            Assert.AreEqual(Poor, sim.travel.Sector, "free time is spent around home");
            Assert.AreEqual(sim.housing.PlayerHome, sim.state.meta.locationPlaceId);

            foreach (var txn in sim.AccountOf(p).statement) if (txn.day == day && txn.memo == "Ônibus") rides++;
            Assert.AreEqual(2, rides, "one fare each way");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "fares and wages are transfers");

            // A whole week on autopilot ends at home with the job kept.
            Skip(sim, SkipKind.Week);
            TestSupport.ResolvePending(sim);
            Assert.IsNotNull(p.job, "still employed after a week of commuting");
            Assert.AreEqual(Poor, sim.travel.Sector);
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
            Assert.AreEqual(Centro, sim.travel.Sector);
            if (account.balance > 0) sim.economy.Transfer(account.id, sim.state.economy.worldAccountId, account.balance, "teste");
            double total = sim.economy.TotalMoney();
            long start = sim.Now;
            sim.routine.RunUntil(sim.Today * GameCalendar.MinutesPerDay + 12 * 60);
            Assert.AreEqual(Poor, sim.travel.Sector, "nobody is left behind across town");
            Assert.GreaterOrEqual(sim.PlayerMoney, -0.001);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Greater(sim.Now, start);
        }
    }
}
