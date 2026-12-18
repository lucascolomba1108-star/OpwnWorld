using System;
using System.Collections.Generic;
using System.IO;
using OpwnWorld.Game;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.SceneExport
{
    /// <summary>
    /// Builds the district and the characters with the game's own code and writes one scene per shot:
    /// bairro (district with people), dentro_&lt;building&gt; (a building in cutaway) and elenco (character line-up).
    /// </summary>
    static class Program
    {
        static string FindRepo()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (dir != null)
            {
                if (Directory.Exists(Path.Combine(dir.FullName, "Assets", "OpwnWorld", "Resources", "Content"))) return dir.FullName;
                dir = dir.Parent;
            }
            throw new DirectoryNotFoundException("Assets/OpwnWorld/Resources/Content not found above " + Directory.GetCurrentDirectory());
        }

        static int Main(string[] args)
        {
            string repo = FindRepo();
            string outDir = args.Length > 0 ? args[0] : Path.Combine(repo, "tools", "Preview3D", "out", "scene");
            string resources = Path.Combine(repo, "Assets", "OpwnWorld", "Resources");
            Shim.ResourcesRoot = resources;
            var content = ContentDatabase.Load(n => File.ReadAllText(Path.Combine(resources, "Content", n + ".json")));
            var sim = Simulation.NewGame(content, new NewGameOptions { seed = 2026, firstName = "Lucas" });
            // QUALITY=low|medium|high builds the world as that tier would (default: high, the full look).
            GraphicsQuality.TryParse(Environment.GetEnvironmentVariable("QUALITY"), out var tier);
            GraphicsQuality.Set(tier);
            Console.WriteLine("QUALITY " + tier + " (stream radius " + GraphicsQuality.StreamRadius + " m, people " + GraphicsQuality.PeopleRadius + " m)");
            var exporter = new Exporter(outDir);
            if(Environment.GetEnvironmentVariable("SIGHT")=="1")
            {
                var world=new WorldView();
                var wall=new GameObject("Wall").AddComponent<BuildingView>();
                wall.footprint=new Rect(0,0,10,10);
                world.buildingList.Add(wall);
                var point=new Vector3(5,0,12);
                float pitch=world.StreetPitch(point,0);
                if(pitch<46 || pitch>48 || world.StreetPitch(point,180)!=0 ||
                    world.StreetPitch(point,90)!=0 || world.StreetPitch(new Vector3(5,0,10.1f),0)!=78 ||
                    world.StreetPitch(new Vector3(5,0,20),0)!=0) throw new Exception("Sight line");
                wall.transform.position=Vector3.up;
                if(world.StreetPitch(point,0)<=pitch) throw new Exception("Slope");
                wall.SetCutaway(true);
                if(world.StreetPitch(point,0)!=0) throw new Exception("Open building");
                var farm=new WorldLayoutDef();
                farm.props.Add(new PropDef{type="silo",x=5,z=6});
                world.IndexSightLines(farm);
                if(world.StreetPitch(point,0)<59 || world.StreetPitch(point,180)!=0 ||
                   world.StreetPitch(new Vector3(9,0,12),0)!=0) throw new Exception("Silo sight line");
                farm.props.Clear();
                farm.props.Add(new PropDef{type="tree",x=5,z=17});
                world.IndexSightLines(farm);
                if(world.StreetPitch(point,180)<=0 || world.StreetPitch(point,0)!=0)
                    throw new Exception("Tree sight line or stale prop");
                Console.WriteLine("Street clearance, orbit, pitch limit, slope, cutaway, silo and tree OK");
                return 0;
            }
            if(Environment.GetEnvironmentVariable("OBJECTS")=="1") return WorldBuilder.ReviewObjects(exporter,outDir);
            if(Environment.GetEnvironmentVariable("BUILDINGS")=="1") return WorldBuilder.ReviewBuildings(content,exporter,outDir,tier.ToString());
            if(Environment.GetEnvironmentVariable("DAIRY")=="1")
            {
                Shim.Reset();
                var stage=new GameObject("Leiteria");
                var stall=new DairyStall(stage.transform);
                for(int i=0;i<3;i++)
                {
                    stall.Frame(i*2,i*.5f);
                    exporter.Export("leite"+i,new[]{stage},new Dictionary<string,object>{
                        ["focus"]=new[]{-.12f,.94f,.16f},["zoom"]=1.83f});
                }
                stall.Release();
                return 0;
            }
            if(Environment.GetEnvironmentVariable("FREIGHT")=="1")
            {
                Shim.Reset();
                var dock=new GameObject("Doca");
                var freight=new FreightView(dock.transform,true,420);
                foreach(var shot in new[]{("coleta",.25f),("viagem",.58f),("descarga",.88f)})
                {
                    var focus=freight.Draw(shot.Item2);
                    exporter.Export(shot.Item1,new[]{dock},new Dictionary<string,object>{
                        ["focus"]=new[]{focus.x,focus.y,focus.z},["zoom"]=6f});
                }
                freight.Release();
                return 0;
            }
            if(Environment.GetEnvironmentVariable("TILLAGE")=="1")
            {
                Shim.Reset();
                var stage=new GameObject("Preparo");
                var run=new FieldRun();
                bool planting=Environment.GetEnvironmentVariable("PLANTER")=="1";
                var view=new TillageView(stage.transform,sim.Player.appearance,sim.Player.gender,28,true,planting);
                for(int i=0;i<28;i++)
                {
                    if(i==17) run.Steer(1);
                    run.Step(.25f);
                }
                if(run.Count<=FieldRun.Rows) throw new Exception("Trator não mudou de faixa");
                view.Draw(run);
                for(int i=0;i<22;i++) Shim.Tick(1f/24);
                exporter.Export(planting?"plantadeira":"trator",new[]{stage},new Dictionary<string,object>{
                    ["focus"]=new[]{-.7f,1f,4f},["zoom"]=7.6f});
                return 0;
            }
            if (Environment.GetEnvironmentVariable("EMERGENCY_STUDY") == "1")
            {
                string[] labels={"Resgate","Atendimento","Velório","Cemitério da família"};
                sim.Player.birthDay=sim.Today-36*GameCalendar.DaysPerYear;
                for(int i=0;i<labels.Length;i++)
                {
                    Shim.Reset();
                    var root=Prims.Empty(null,"Cena",Vector3.zero).transform;
                    if(i==0)
                    {
                        CarView.Road(root);
                        EmergencyView.Vehicle(root,0).localPosition=new Vector3(-3.3f,0,0);
                        EmergencyView.Vehicle(root,1).localPosition=new Vector3(0,0,4.4f);
                        EmergencyView.Vehicle(root,2).localPosition=new Vector3(-3.3f,0,5);
                        EmergencyView.Vehicle(root,3).localPosition=new Vector3(3.28f,0,7.32f);
                        var car=Prims.Empty(root,"Carro",new Vector3(3.28f,0,0)).transform;
                        PropBuilder.OwnedCar(car,new VehicleState {defId="luxury",dented=true});
                        EmergencyView.Person(root,null,sim.Today,new Vector3(1.35f,0,1.7f),175,CharacterPose.Direct,OutfitKind.Work);
                    }
                    if(i==1) EmergencyView.Ward(root);
                    if(i<2)
                    {
                        EmergencyView.Person(root,null,sim.Today,new Vector3(i==0?-.61f:-.69f,0,-.16f),90,CharacterPose.Examine,OutfitKind.Scrubs,i==0);
                        EmergencyView.Person(root,sim.Player,sim.Today,new Vector3(0,i==0?0:.8f,0),0,CharacterPose.Sleep,i==0?OutfitKind.Casual:OutfitKind.Sleepwear);
                    }
                    else
                    {
                        if(i==3) EmergencyView.GraveCover(root);
                        EmergencyView.Memorial(root,i==2,sim.Player.FullName,GameCalendar.YearOf(sim.Player.birthDay)+" – "+GameCalendar.YearOf(sim.Today)).localPosition=Vector3.up*(i==2?.46f:-1);
                        for(int j=0;j<4;j++)
                            EmergencyView.Person(root,sim.state.characters[j+1],sim.Today,new Vector3(j%2==0?-1.48f:1.48f,0,j/2-.5f),j%2==0?90:-90,CharacterPose.SadSlump);
                    }
                    exporter.Export("emergency"+i,new[]{root.gameObject},new Dictionary<string,object>{
                        ["focus"]=new[]{0f,.85f,0f}, ["label"]=labels[i], ["camera"]=new[]{i==0?6.6f:i==1?1.85f:i==2?2.5f:3.4f,12,33,.85f}});
                }
                return 0;
            }
            if (Environment.GetEnvironmentVariable("CAR_STUDY") == "1")
            {
                string[] names = { "Sedã", "Perua", "Picape", "Cupê", "Sedã de luxo", "Supercarro", "Oficina · colisão", "Oficina · personalizado" };
                float[] paints = { .17f, .45f, .81f, .06f, .1f, .65f };
                for (int i=0;i<names.Length;i++)
                {
                    Shim.Reset();
                    var root = Prims.Empty(null,"Studio",Vector3.zero).transform;
                    if(i<6) Prims.Cube(root,"Floor",new Vector3(0,-.05f,0),new Vector3(60,.1f,60), MaterialCache.Hex("#B7B6B2"));
                    var vehicle=Prims.Empty(root,"Vehicle",Vector3.zero).transform;
                    if(i>=6)
                    {
                        CarView.Workshop(root);
                        PropBuilder.OwnedCar(vehicle,new VehicleState { defId="supercar", dented=i==6, paint=i==6?0:1, rims=i==6?0:2 });
                    }
                    else PropBuilder.BuildVehicle(vehicle,i==5?PropBuilder.Supercar:i,paints[i],GraphicsQuality.PropDetail);
                    exporter.Export("car"+i,new[]{root.gameObject},new Dictionary<string,object>{
                        ["focus"]=new[]{0f,.72f,0f}, ["label"]=names[i], ["camera"]=new[]{1.95f,138,19,.72f}});
                }
                return 0;
            }
            if (Environment.GetEnvironmentVariable("STREET_STUDY") == "1")
            {
                foreach (string name in new[]{"frota","jardim","garagem"})
                {
                    Shim.Reset();
                    var root = Prims.Empty(null,name,Vector3.zero).transform;
                    bool cars = name != "jardim";
                    Prims.Cube(root,"Ground",new Vector3(0,-.05f,0),new Vector3(45,.1f,32), MaterialCache.Hex(cars?"#85878B":"#85AF76"));
                    for (int i=0;i<(cars?4:7);i++)
                    {
                        Vector3 position = cars ? new Vector3(i%2==0 ? -1.95f : 1.95f,0,i<2 ? 3.2f : -3.2f)
                            : new Vector3((i-3)*4.6f,0,0);
                        var item=Prims.Empty(root,"Sample",position).transform;
                        if(cars) item.localRotation=Quaternion.Euler(0,150,0);
                        if(name=="garagem")
                        {
                            int kind = i==0 ? PropBuilder.Luxury : i==3 ? 3 : PropBuilder.Motorcycle;
                            PropBuilder.BuildVehicle(item,kind,.02f+i*.24f,GraphicsQuality.PropDetail,i==2);
                        }
                        else if(cars) PropBuilder.BuildVehicle(item,i,Prims.Hash(3.7f+i*7.31f,1.3f+i*3.17f,1),GraphicsQuality.PropDetail);
                        else PropBuilder.BuildWithDetail(item,PropBuilder.TreeSpecies[i],3.7f+i*7.31f,1.3f+i*3.17f,0,GraphicsQuality.PropDetail);
                    }
                    Settle();
                    exporter.Export(name,new[]{root.gameObject},new Dictionary<string,object>{
                        ["focus"]=new[]{0f,cars?.7f:2f,0f},["zoom"]=cars?5:12,
                        ["camera"]=cars ? new[]{4.25f,0,34,.74f} : new[]{16.7f,0,16,2.3f},
                        ["label"]=name=="garagem" ? "Luxo e motos" : cars ? "Picape e carros" : "Árvores"});
                }
                return 0;
            }
            if (Environment.GetEnvironmentVariable("RIG") == "1") return RigCheck.Run(outDir);
            if (Environment.GetEnvironmentVariable("REVIEW")=="concert") return PoseReview.Show(sim,exporter);
            if (Environment.GetEnvironmentVariable("REVIEW") is string mode) return PoseReview.Run(exporter,mode);
            if (Environment.GetEnvironmentVariable("STUDY") == "1") return MovementStudy.Run(exporter);
            if (Environment.GetEnvironmentVariable("MATCHES") == "1") return MatchCheck.Run(sim,exporter);
            if (Environment.GetEnvironmentVariable("STAGING") == "1") return StageCheck.Run(sim, exporter);
            if (Environment.GetEnvironmentVariable("MOTION") == "1") return MotionCheck.Run(content, exporter);
            var index = new List<object>();

            var layouts = Layouts(content);

            // TRAFFIC_SIM=1 only runs ten minutes of traffic in every district and prints how it went.
            if (Environment.GetEnvironmentVariable("TRAFFIC_SIM") == "1")
            {
                foreach (var layout in layouts) Console.WriteLine("TRAFFIC " + LayoutId(layout, 0) + ": " + TrafficManager.SelfTest(layout, 600f, Environment.GetEnvironmentVariable("WET") == "1" ? 1f : 0f));
                return 0;
            }

            // SPOTS="name[@city]:x,z,radius[:placeId];..." exports only what the streamer keeps around each point of a map
            // (the first one unless a city is named; with the named building open, when given). This is how a large city is previewed: never the whole map.
            // NOCOMBINE=1 leaves every piece as its own object, so BREAKDOWN can count triangles by the name of the piece.
            if (Environment.GetEnvironmentVariable("NOCOMBINE") == "1") WorldBuilder.CombineStatic = false;
            string spotsEnv = Environment.GetEnvironmentVariable("SPOTS");
            if (!string.IsNullOrEmpty(spotsEnv))
            {
                foreach (string spec in spotsEnv.Split(';'))
                {
                    var parts = spec.Split(':');
                    if (parts.Length < 2) continue;
                    // "name@city" picks another map than the first one.
                    var layout = layouts[0];
                    int cityAt = parts[0].IndexOf('@');
                    if (cityAt > 0)
                    {
                        string city = parts[0].Substring(cityAt + 1);
                        parts[0] = parts[0].Substring(0, cityAt);
                        layout = layouts.Find(l => l.id == city) ?? layout;
                    }
                    sim.world.SetDistrict(layout.id);
                    var nums = parts[1].Split(',');
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    var at = new Vector3(float.Parse(nums[0], inv), 0f, float.Parse(nums[1], inv));
                    float radius = nums.Length > 2 ? float.Parse(nums[2], inv) : GraphicsQuality.StreamRadius;
                    Shim.Reset();
                    var view = WorldBuilder.Begin(layout, content, Prims.Empty(null, "WorldRoot", Vector3.zero).transform);
                    var streamer = WorldStreamer.Attach(view, () => at);
                    if (Environment.GetEnvironmentVariable("STEPS") == "1") Steps(view, at, radius, parts[0]);
                    streamer.LoadAround(at, radius);
                    var farmDemo = Environment.GetEnvironmentVariable("FARM_DEMO");
                    if ((farmDemo == "1" || farmDemo == "soy" || farmDemo=="nursery") && layout.id == "campo" && view.TryGetBuilding("fazenda_1", out var barn))
                        FarmYard.Build(view, barn, new FarmPlot { placeId="fazenda_1", pigs=2, feeds=3, coop=farmDemo=="nursery",fold=farmDemo=="nursery",fleece=3,layingDays=2,litterDue=farmDemo=="nursery"?sim.Today:-1, installed=true, sprinkler=true, coldStore=true, silo=true, tilled=true,
                            fields=new List<NorthField>{new NorthField{index=0,crop="wheat"},new NorthField{index=1,crop="orange"}},
                            crop=farmDemo=="soy" ? "soy" : "corn", fruit=0 }, sim.Today);
                    var people = Prims.Empty(null, "People", Vector3.zero).transform;
                    BuildingDef inside = null;
                    if (parts.Length > 2 && view.TryGetBuilding(parts[2], out var open))
                    {
                        open.SetCutaway(true, true);
                        inside = open.def;
                        PlacePeopleInside(sim, inside, people);
                    }
                    else PlacePeopleOutdoors(sim, layout, people, false, at, Mathf.Min(radius, GraphicsQuality.PeopleRadius));
                    Console.WriteLine("TRAFFIC " + parts[0] + " " + TrafficManager.SpawnPreview(layout, view, people) + " cars");
                    Settle();
                    Console.WriteLine("   STREAM " + parts[0] + ": " + view.ChunkCount + " chunks of " + view.ChunkSize + " m, " + view.buildings.Count + " buildings");
                    var meta = Meta(layout, inside);
                    if (Environment.GetEnvironmentVariable("NIGHT")=="1")
                    {
                        view.SetNight(1);
                        PropBuilder.SetLampsLit(true);
                        PropBuilder.FocusLamps(new Vector3(at.x,0,at.z));
                        meta["hour"]=22;
                    }
                    if (inside == null) meta["focus"] = new[] { at.x, 0f, at.z };
                    index.Add(Report(parts[0], exporter.Export(parts[0], Roots(view, people), meta)));
                    if (Environment.GetEnvironmentVariable("BREAKDOWN") == "1") Kinds(view.root);
                }
                File.WriteAllText(Path.Combine(outDir, "index.json"), System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["scenes"] = index, ["warnings"] = Shim.Warnings }));
                return 0;
            }

            // CAST_ONLY=1 exports only the character scenes.
            bool castOnly = Environment.GetEnvironmentVariable("CAST_ONLY") == "1";

            // ---- each district with people outdoors (the first one keeps the name "bairro")
            for (int i = 0; i < layouts.Count && !castOnly; i++)
            {
                if (i > 0) Shim.Reset();
                var layout = layouts[i];
                string name = i == 0 ? "bairro" : "bairro_" + LayoutId(layout, i);
                var view = BuildWorld(layout, content);
                Optional.StreetDress(layout, view);
                var people = Prims.Empty(null, "People", Vector3.zero).transform;
                PlacePeopleOutdoors(sim, layout, people, i == 0);
                Console.WriteLine("TRAFFIC " + name + " " + TrafficManager.SpawnPreview(layout, view, people) + " cars on " + TrafficNetwork.Build(layout).Count + " lanes");
                // Today's street encounters of this district (all of them, whatever their hours).
                string before = sim.world.DistrictId;
                if (sim.world.SetDistrict(layout.id))
                {
                    foreach (var spot in new StreetEventSystem(sim).Spots())
                    {
                        StreetEventProps.Build(people, spot.def.marker, spot.index, new Vector3(spot.x, view.GroundHeight(spot.x, spot.z), spot.z));
                        Console.WriteLine("STREET " + name + " " + spot.def.id + " (" + spot.def.marker + ") at " + spot.x + "," + spot.z);
                    }
                    sim.world.SetDistrict(before);
                }
                Settle();
                index.Add(Report(name, exporter.Export(name, Roots(view, people), Meta(layout, null))));
                if (Environment.GetEnvironmentVariable("BREAKDOWN") == "1") Breakdown(view.root);
                if (Environment.GetEnvironmentVariable("CHUNKS") == "1") ChunkReport(view);
                // Towers that hide the street become see-through: export one view with the effect on (focus of shot 25).
                var occl = view.GetType().GetMethod("UpdateOcclusion");
                if (occl != null && LayoutId(layout, i) == "nobre")
                {
                    float yaw = 45f * Mathf.Deg2Rad, pitch = 50f * Mathf.Deg2Rad;
                    var fwd = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), -Mathf.Sin(pitch), Mathf.Cos(yaw) * Mathf.Cos(pitch));
                    occl.Invoke(view, new object[] { new Vector3(78f, 0f, 16f), -fwd });
                    Settle();
                    index.Add(Report(name + "_fantasma", exporter.Export(name + "_fantasma", Roots(view, people), Meta(layout, null))));
                }
                var setNight = view.GetType().GetMethod("SetNight");
                if (i == 0 && setNight != null)
                {
                    setNight.Invoke(view, new object[] { 1f });
                    Settle();
                    index.Add(Report(name + "_noite", exporter.Export(name + "_noite", Roots(view, people), Meta(layout, null))));
                }
            }

            // ---- what a phone keeps around the player: the chunks within the tier's stream radius of the spawn point,
            //      with people and cars only within the tier's people radius (STREAM=0 skips these scenes).
            for (int i = 0; i < layouts.Count && !castOnly && Environment.GetEnvironmentVariable("STREAM") != "0"; i++)
            {
                Shim.Reset();
                var layout = layouts[i];
                string name = (i == 0 ? "bairro" : "bairro_" + LayoutId(layout, i)) + "_perto";
                var spawn = new Vector3(layout.spawnX, 0f, layout.spawnZ);
                var view = WorldBuilder.Begin(layout, content, Prims.Empty(null, "WorldRoot", Vector3.zero).transform);
                var streamer = WorldStreamer.Attach(view, () => spawn);
                streamer.LoadAround(spawn, GraphicsQuality.StreamRadius);
                var people = Prims.Empty(null, "People", Vector3.zero).transform;
                PlacePeopleOutdoors(sim, layout, people, i == 0, spawn, GraphicsQuality.PeopleRadius);
                Console.WriteLine("TRAFFIC " + name + " " + TrafficManager.SpawnPreview(layout, view, people) + " cars");
                Settle();
                Console.WriteLine("   STREAM " + name + ": " + view.ChunkCount + " chunks of " + view.ChunkSize + " m, " + view.buildings.Count + " buildings");
                index.Add(Report(name, exporter.Export(name, Roots(view, people), Meta(layout, null))));
            }

            // ---- interiors (walls facing the camera lowered, roof hidden)
            var interiors = new List<string> { "home_player", "supermarket", "school_public", "lanchonete", "restaurante_centro",
                "academia_rv", "bar_rv", "casa_mg_1", "apto_gh_1", "shopping", "cinema" };
            var only = Environment.GetEnvironmentVariable("INTERIORS");
            if (!string.IsNullOrEmpty(only)) interiors = new List<string>(only.Split(','));
            if (castOnly) interiors.Clear();
            foreach (string id in interiors)
            {
                WorldLayoutDef layout = null;
                foreach (var l in layouts) foreach (var b in l.buildings) if (b.placeId == id) layout = l;
                if (layout == null) { Console.Error.WriteLine("no building '" + id + "' in any district, skipped"); continue; }
                Shim.Reset();
                // FURNISH=1: the player's home is shown with bought furniture placed by the game's own rules, and one
                // more piece "in hand" over a free spot, as in the furniture mode.
                bool furnish = Environment.GetEnvironmentVariable("FURNISH") == "1" && id == sim.housing.PlayerHome;
                string heldKey = null;
                if (furnish)
                {
                    foreach (string defId in new[] { "tapete", "luminaria", "planta" })
                    {
                        var piece = new FurniturePiece { id = sim.NewId("mob"), defId = defId };
                        sim.state.furniture.pieces.Add(piece);
                        var placed = sim.furniture.AutoPlace(piece.id);
                        Console.WriteLine("FURNISH " + defId + ": " + (placed.success ? "at " + piece.x + "," + piece.z + (piece.turned ? " turned" : "") : placed.message));
                    }
                    var held = new FurniturePiece { id = sim.NewId("mob"), defId = "estante" };
                    sim.state.furniture.pieces.Add(held);
                    heldKey = held.id;
                    Console.WriteLine("FURNISH free cells left: " + sim.furniture.FreeCells());
                }
                var view = BuildWorld(layout, content);
                view.TryGetBuilding(id, out var building);
                Optional.StreetDress(layout, view);
                building.SetCutaway(true, true);
                var people = Prims.Empty(null, "People", Vector3.zero).transform;
                if (heldKey != null && sim.furniture.FindSpot(heldKey, out int hx, out int hz, out bool hturned))
                {
                    var item = sim.furniture.Item(heldKey);
                    int hw = hturned != item.turned ? item.d : item.w, hd = hturned != item.turned ? item.w : item.d;
                    var centre = new Vector3(building.def.x + hx + hw * 0.5f, 0f, building.def.z + hz + hd * 0.5f);
                    var ghost = Prims.Empty(people, "DecorGhost", centre + Vector3.up * 0.16f).transform;
                    FurnitureBuilder.PlaceType = "home";
                    FurnitureBuilder.Build(ghost, item.type, hw, hd, "", MaterialCache.Hex("#C8553D"), centre.x, centre.z);
                    Prims.Cube(people, "DecorPad", centre + Vector3.up * 0.075f, new Vector3(hw - 0.06f, 0.04f, hd - 0.06f), new Color(0.23f, 0.70f, 0.45f));
                    Console.WriteLine("FURNISH held " + item.name + " over " + hx + "," + hz);
                }
                PlacePeopleInside(sim, building.def, people);
                Settle();
                index.Add(Report("dentro_" + id, exporter.Export("dentro_" + id, Roots(view, people), Meta(layout, building.def))));
            }

            // ---- character line-up
            {
                Shim.Reset();
                var root = Prims.Empty(null, "Cast", Vector3.zero).transform;
                Prims.Cube(root, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(26f, 0.1f, 12f), MaterialCache.Hex("#E3DED2"));
                int[] ages = { 5, 8, 12, 16, 22, 30, 45, 60, 78 };
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < ages.Length; i++)
                    {
                        var look = new Appearance { skin = i + row * 2, hair = i * 2 + row, hairStyle = i + row * 5, shirt = i + row * 3, pants = i + row };
                        var c = CharacterModel.Create(root, look, row == 0 ? Gender.Female : Gender.Male, ages[i]);
                        c.transform.localPosition = new Vector3((i - (ages.Length - 1) * 0.5f) * 1.35f, 0f, row == 0 ? -1.2f : 1.4f);
                        c.SetMood(i / (float)(ages.Length - 1));
                        if (int.TryParse(Environment.GetEnvironmentVariable("ELENCO_LOD"), out int lodLevel)) c.SetDetail(lodLevel);
                        if (i % 3 == 1) { c.SetMoving(true, 1.6f); c.Face(new Vector3(1f, 0f, -0.4f)); }
                    }
                Settle();
                if (Environment.GetEnvironmentVariable("ELENCO_STATS") != null)
                    foreach (int ci in new[] { 5, 15 })
                    {
                        var ch = root.GetChild(ci);
                        foreach (var smr in ch.GetComponentsInChildren<SkinnedMeshRenderer>()) Console.WriteLine("   STAT body " + smr.sharedMesh.triangles.Length / 3);
                        foreach (var mf in ch.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) Console.WriteLine("   STAT " + mf.gameObject.name + " " + mf.sharedMesh.triangles.Length / 3);
                    }
                var extra = new Dictionary<string, object> { ["focus"] = new[] { 0f, 0.9f, 0f }, ["zoom"] = 5.2f, ["width"] = 26, ["depth"] = 12 };
                index.Add(Report("elenco", exporter.Export("elenco", new[] { root.gameObject }, extra)));
                Console.WriteLine("   palette rows used: " + CharPalette.RowCount + " / " + CharPalette.MaxRows);
            }

            if (Environment.GetEnvironmentVariable("STUDIO") == "1")
            {
                Shim.Reset();
                var root = Prims.Empty(null, "Studio", Vector3.zero).transform;
                Prims.Cube(root, "Floor", new Vector3(0,-.05f,0), new Vector3(15,.1f,8), MaterialCache.Hex("#D4DFDE"));
                for (int i = 0; i < 5; i++)
                {
                    var look = new Appearance { skin = (i + 2) % 7, hair = i, hairStyle = new[] { 9, 13, 7, 15, 8 }[i],
                        shirt = i + 6, bodyType = i % 3 + 1, pants = i, faceShape = i % 3 + 1, eyes = i + 1,
                        bag = 1, eyewear = i == 1 ? 2 : 1, beard = i == 2 ? 5 : 1, freckles = 2, earrings = 2,
                        topStyle = i % 4 + 1, bottomStyle = i % 4 + 1, fabric = i == 2 ? 10 : i + 1 };
                    var gender = i % 2 == 0 ? Gender.Male : Gender.Female;
                    look.identity = CharacterSpec.Hash(look, gender);
                    var before = CharacterSpec.Derive(look, gender, 27, OutfitKind.Casual, 0);
                    var draft = look.Copy();
                    draft.shirt = 0;
                    var after = CharacterSpec.Derive(draft, gender, 27, OutfitKind.Casual, 0);
                    if (before.hash != after.hash || before.irisRow != after.irisRow || before.topRow == after.topRow)
                        throw new Exception("Changing a shirt must preserve identity and change its colour");
                    var model = CharacterModel.Create(root, look, gender, 27);
                    model.transform.localPosition = new Vector3((i - 2) * .89f, 0, 0);
                    model.Face(new Vector3(.08f * (2-i), 0,-1));
                    model.SetMood(.35f + i * .15f);
                }
                Settle();
                var extra = new Dictionary<string, object> { ["focus"] = new[] { 0f, 1.0f, 0f }, ["zoom"] = 1.48f, ["width"] = 15, ["depth"] = 8 };
                index.Add(Report("studio", exporter.Export("studio", new[] { root.gameObject }, extra)));
            }

            // ---- portraits: the same cast in one row, standing still, for close-ups of each character
            {
                Shim.Reset();
                var root = Prims.Empty(null, "Cast", Vector3.zero).transform;
                Prims.Cube(root, "Floor", new Vector3(0f, -0.05f, 0f), new Vector3(22f, 0.1f, 6f), MaterialCache.Hex("#E3DED2"));
                int[] ages = { 5, 8, 12, 16, 22, 30, 45, 60, 78 };
                var cast = new List<object>();
                for (int i = 0; i < ages.Length; i++)
                    for (int row = 0; row < 2; row++)
                    {
                        var look = new Appearance { skin = i + row * 2, hair = i * 2 + row, hairStyle = i + row * 5, shirt = i + row * 3, pants = i + row };
                        var c = CharacterModel.Create(root, look, row == 0 ? Gender.Female : Gender.Male, ages[i]);
                        float x = (i * 2 + row - 8.5f) * 1.1f;
                        c.transform.localPosition = new Vector3(x, 0f, 0f);
                        c.SetMood(0.5f + 0.5f * ((i + row) % 3) / 2f);
                        if (int.TryParse(Environment.GetEnvironmentVariable("ELENCO_LOD"), out int lodLevel)) c.SetDetail(lodLevel);
                        cast.Add(new[] { x, c.Height });
                    }
                Settle();
                var extra = new Dictionary<string, object> { ["focus"] = new[] { 0f, 0.9f, 0f }, ["zoom"] = 5.2f, ["width"] = 22, ["depth"] = 6, ["cast"] = cast };
                index.Add(Report("retratos", exporter.Export("retratos", new[] { root.gameObject }, extra)));
            }

            // ---- showcases of builders that may not be wired into WorldBuilder yet
            foreach (var show in castOnly ? new string[0] : new[] { "moveis", "objetos" })
            {
                Shim.Reset();
                var root = Prims.Empty(null, "Showcase", Vector3.zero).transform;
                var size = show == "moveis" ? Optional.FurnitureShowcase(root) : Optional.PropShowcase(root);
                if (size.x <= 0f) continue;
                Prims.Cube(root, "Floor", new Vector3(size.x * 0.5f, -0.05f, size.y * 0.5f), new Vector3(size.x + 4f, 0.1f, size.y + 4f), MaterialCache.Hex(show == "moveis" ? "#D9C3A5" : "#B4DBA2"));
                Settle();
                var extra = new Dictionary<string, object> { ["focus"] = new[] { size.x * 0.5f, 0f, size.y * 0.5f }, ["zoom"] = 7f, ["width"] = size.x, ["depth"] = size.y };
                index.Add(Report(show, exporter.Export(show, new[] { root.gameObject }, extra)));
            }

            // ---- every kind of street encounter side by side
            if (!castOnly)
            {
                Shim.Reset();
                var root = Prims.Empty(null, "Showcase", Vector3.zero).transform;
                string[] kinds = { "wallet", "coin", "umbrella", "dog", "cat", "chalk", "box", "birds", "works", "bike", "child", "person", "musician", "stand", "cart", "table", "group", "garden" };
                for (int k = 0; k < kinds.Length; k++)
                    StreetEventProps.Build(root, kinds[k], k, new Vector3(2f + (k % 6) * 3.4f, 0f, 2f + (k / 6) * 3.6f));
                Prims.Cube(root, "Floor", new Vector3(10.5f, -0.05f, 5.6f), new Vector3(25f, 0.1f, 15f), MaterialCache.Hex("#E3DED2"));
                Settle();
                var extra = new Dictionary<string, object> { ["focus"] = new[] { 10.5f, 0f, 5.6f }, ["zoom"] = 7f, ["width"] = 21f, ["depth"] = 11f };
                index.Add(Report("eventos", exporter.Export("eventos", new[] { root.gameObject }, extra)));
            }

            if (!castOnly) File.WriteAllText(Path.Combine(outDir, "index.json"), System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object> { ["scenes"] = index, ["warnings"] = Shim.Warnings }));
            Console.WriteLine("StaticBatchingUtility.Combine calls: " + StaticBatchingUtility.Calls + " | cached flat materials: " + MaterialCache.Count);
            if (Shim.Warnings.Count > 0) Console.WriteLine("shim warnings: " + Shim.Warnings.Count);
            return 0;
        }

        /// <summary>District layouts, whether the content has one layout (old schema) or a list of districts.</summary>
        static List<WorldLayoutDef> Layouts(ContentDatabase content)
        {
            object world = typeof(ContentDatabase).GetField("world").GetValue(content);
            if (world is WorldLayoutDef single) return new List<WorldLayoutDef> { single };
            var list = new List<WorldLayoutDef>((IEnumerable<WorldLayoutDef>)world.GetType().GetField("districts").GetValue(world));
            string start = world.GetType().GetField("startDistrict")?.GetValue(world) as string;
            list.Sort((x, y) => (LayoutId(x, 1) == start ? 0 : 1).CompareTo(LayoutId(y, 1) == start ? 0 : 1));
            return list;
        }

        static string LayoutId(WorldLayoutDef layout, int fallback)
            => typeof(WorldLayoutDef).GetField("id")?.GetValue(layout) as string ?? fallback.ToString();

        static WorldView BuildWorld(WorldLayoutDef layout, ContentDatabase content)
        {
            var root = Prims.Empty(null, "WorldRoot", Vector3.zero).transform;
            return WorldBuilder.Build(layout, content, root);
        }

        static IEnumerable<GameObject> Roots(WorldView view, Transform people)
        {
            yield return view.root.root.gameObject;
            yield return people.gameObject;
        }

        /// <summary>Runs a few frames so walk cycles, turns and cutaways reach a natural pose.</summary>
        static void Settle()
        {
            for (int i = 0; i < 40; i++) Shim.Tick(1f / 30f);
        }

        static Dictionary<string, object> Meta(WorldLayoutDef layout, BuildingDef inside)
        {
            var d = new Dictionary<string, object> { ["width"] = layout.width, ["depth"] = layout.depth, ["spawn"] = new[] { layout.spawnX, layout.spawnZ } };
            var list = new List<object>();
            foreach (var b in layout.buildings)
                list.Add(new Dictionary<string, object> { ["id"] = b.placeId, ["x"] = b.x, ["z"] = b.z, ["w"] = b.w, ["d"] = b.d, ["h"] = b.height });
            d["buildings"] = list;
            if (inside != null) { d["focus"] = new[] { inside.x + inside.w * 0.5f, 0f, inside.z + inside.d * 0.5f }; d["zoom"] = 6f; d["inside"] = inside.placeId; }
            return d;
        }

        /// <summary>Triangles drawn per stream chunk (static and dynamic parts together), as a grid, set CHUNKS=1.</summary>
        static void ChunkReport(WorldView view)
        {
            var sums = new SortedDictionary<string, long>();
            foreach (var root in new[] { view.staticRoot, view.dynamicRoot })
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var t = r.transform;
                    while (t.parent != null && t.parent != root) t = t.parent;
                    long tris = 0;
                    foreach (var sub in mf.sharedMesh.RawSubMeshes) tris += sub.Length / 3;
                    sums[t.gameObject.name] = (sums.TryGetValue(t.gameObject.name, out var old) ? old : 0) + tris;
                }
            long max = 0, total = 0;
            foreach (var kv in sums) { max = Math.Max(max, kv.Value); total += kv.Value; }
            Console.WriteLine("   CHUNKS " + sums.Count + " chunks of " + view.ChunkSize + " m: max " + max + " triangles, mean " + (sums.Count > 0 ? total / sums.Count : 0));
            foreach (var kv in sums) Console.WriteLine("      " + kv.Value.ToString().PadLeft(8) + "  " + kv.Key);
        }

        /// <summary>Triangles per building and per ground/prop group (set BREAKDOWN=1), to see where a district's budget goes.</summary>
        /// <summary>BREAKDOWN=1 with SPOTS: triangles by kind of thing (each part of the buildings, each type of prop, the ground).</summary>
        static void Kinds(Transform root)
        {
            var sums = new Dictionary<string, long>();
            var counts = new Dictionary<string, int>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string key = null, building = null, last = null;
                for (var t = r.transform; t != null; t = t.parent)
                {
                    string n = t.gameObject.name;
                    if (n.StartsWith("B_")) { building = last ?? "(root)"; break; }
                    if (n.StartsWith("prop_")) { key = "prop " + System.Text.RegularExpressions.Regex.Replace(n.Substring(5), "_(bench|banco|trator|boneco|centro|hoop|baliza|teleferico|cabana|fogueira|barraca).*$", ""); break; }
                    if (n == "GroundVisual") { key = "ground"; break; }
                    if (n == "Backdrop") { key = "backdrop"; break; }
                    last = n;
                }
                if (building != null) key = "building " + building + (WorldBuilder.CombineStatic ? "" : " / " + r.gameObject.name);
                if (key == null) key = "other " + r.transform.parent?.gameObject.name;
                long tris = 0;
                foreach (var sub in mf.sharedMesh.RawSubMeshes) tris += sub.Length / 3;
                sums[key] = (sums.TryGetValue(key, out var old) ? old : 0) + tris;
                counts[key] = (counts.TryGetValue(key, out var c) ? c : 0) + 1;
            }
            var list = new List<KeyValuePair<string, long>>(sums);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (var kv in list.GetRange(0, Math.Min(26, list.Count))) Console.WriteLine("      " + kv.Value.ToString().PadLeft(8) + "  " + kv.Key + "  (" + counts[kv.Key] + " renderers)");
        }

        static void Breakdown(Transform root)
        {
            var sums = new Dictionary<string, long>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                string key = null;
                var names = new List<string>();
                for (var t = r.transform; t != null; t = t.parent) names.Add(t.gameObject.name);
                names.Reverse();
                foreach (var n in names) if (n.StartsWith("B_")) { key = n; break; }
                if (key == null) key = string.Join("/", names.GetRange(0, Math.Min(names.Count, 4)));
                long tris = 0;
                foreach (var sub in mf.sharedMesh.RawSubMeshes) tris += sub.Length / 3;
                sums[key] = (sums.TryGetValue(key, out var old) ? old : 0) + tris;
            }
            var list = new List<KeyValuePair<string, long>>(sums);
            list.Sort((a, b) => b.Value.CompareTo(a.Value));
            foreach (var kv in list) Console.WriteLine("      " + kv.Value.ToString().PadLeft(8) + "  " + kv.Key);
        }

        static Dictionary<string, object> Report(string name, Dictionary<string, object> stats)
        {
            Console.WriteLine("== " + name + ": " + stats["triangles"] + " triangles, " + stats["renderers"] + " renderers (" + stats["uniqueMeshes"] + " meshes), "
                + stats["batches"] + " material batches, " + stats["textures"] + " textures, " + stats["texts"] + " texts, " + stats["lights"] + " lights");
            Console.WriteLine("   COST " + name + ": draw calls " + stats["drawCalls"] + " (+" + stats["shadowDrawCalls"] + " shadow, " + stats["shadowTriangles"] + " shadow triangles)"
                + ", hidden triangles " + stats["hiddenTriangles"] + ", mesh MB " + ((long)stats["meshBytes"] / 1048576.0).ToString("0.0")
                + ", scene textures " + stats["sceneTextures"] + " (" + ((long)stats["sceneTextureBytes"] / 1048576.0).ToString("0.0") + " MB)"
                + (stats.ContainsKey("viewTriangles9") ? ", on screen at zoom 9: " + stats["viewTriangles9"] + " triangles / " + stats["viewDrawCalls9"] + " draws, zoom 16: " + stats["viewTriangles16"] + " / " + stats["viewDrawCalls16"] : ""));
            foreach (var kv in (SortedDictionary<string, long>)stats["trianglesByCategory"]) Console.WriteLine("   " + kv.Value.ToString().PadLeft(8) + "  " + kv.Key);
            var problems = (SortedDictionary<string, int>)stats["problems"];
            int shown = 0;
            foreach (var kv in problems) { if (shown++ >= 25) { Console.WriteLine("   ... " + (problems.Count - 25) + " more problems"); break; } Console.WriteLine("   PROBLEM x" + kv.Value + ": " + kv.Key); }
            return new Dictionary<string, object> { ["name"] = name, ["stats"] = stats };
        }

        // ------------------------------------------------------------------ people

        static IEnumerable<CharacterState> Living(Simulation sim)
        {
            foreach (var c in sim.state.characters) if (c.alive) yield return c;
        }

        static CharacterModel Spawn(Simulation sim, CharacterState c, Transform parent, Vector3 pos, int n)
        {
            CharacterModel.DefaultDetail = 1;      // what the game shows at its normal zoom (see NpcVisualManager)
            var m = CharacterModel.Create(parent, c.appearance, c.gender, c.AgeYears(sim.Today));
            CharacterModel.DefaultDetail = 0;
            m.transform.position = pos;
            m.SetMood(Mathf.Clamp01(c.needs.happiness / 100f));
            if (n % 3 == 0)
            {
                float a = Prims.Hash(pos.x, pos.z, 5) * Mathf.PI * 2f;
                m.SetMoving(true, 1.5f);
                m.Face(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)));
            }
            return m;
        }

        /// <summary>The player at the spawn point and neighbours spread over sidewalks and plazas (deterministic).</summary>
        /// <summary>
        /// STEPS=1: how long each step of building the chunks round a point takes (ground, one building, the props of a
        /// chunk). A step runs inside one frame of the game, so the longest one is the worst hitch while walking. Built
        /// twice: the first time also bakes the shared models, the second is what walking back and forth costs.
        /// </summary>
        static void Steps(WorldView view, Vector3 at, float radius, string name)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var times = new List<KeyValuePair<double, string>>();
                var cells = new List<KeyValuePair<int, int>>();
                view.ForEachChunk((cx, cz) =>
                {
                    float s = view.ChunkSize;
                    float dx = Mathf.Max(0f, Mathf.Max(cx * s - at.x, at.x - (cx + 1) * s)), dz = Mathf.Max(0f, Mathf.Max(cz * s - at.z, at.z - (cz + 1) * s));
                    if (Mathf.Sqrt(dx * dx + dz * dz) <= radius) cells.Add(new KeyValuePair<int, int>(cx, cz));
                });
                double total = 0;
                foreach (var c in cells)
                {
                    var steps = WorldBuilder.BuildChunk(view, c.Key, c.Value);
                    var clock = System.Diagnostics.Stopwatch.StartNew();
                    int k = 0;
                    while (true)
                    {
                        clock.Restart();
                        bool more = steps.MoveNext();
                        double ms = clock.Elapsed.TotalMilliseconds;
                        string kind = WorldBuilder.StepLabel;
                        times.Add(new KeyValuePair<double, string>(ms, kind + " (chunk " + c.Key + "," + c.Value + ")"));
                        total += ms;
                        k++;
                        if (!more) break;
                    }
                }
                times.Sort((x, y) => y.Key.CompareTo(x.Key));
                Console.WriteLine("   STEPS " + name + (pass == 0 ? " first build" : " built again") + ": " + cells.Count + " chunks, " + times.Count + " steps, " + total.ToString("0") + " ms in all, median "
                    + times[times.Count / 2].Key.ToString("0.0") + " ms, over 8 ms: " + times.FindAll(t => t.Key > 8).Count + ", over 16 ms: " + times.FindAll(t => t.Key > 16).Count);
                for (int i = 0; i < Math.Min(6, times.Count); i++) Console.WriteLine("        " + times[i].Key.ToString("0.0") + " ms  " + times[i].Value);
                if (pass == 0) foreach (var c in cells) WorldBuilder.ReleaseChunk(view, c.Key, c.Value);
                else foreach (var c in cells) WorldBuilder.ReleaseChunk(view, c.Key, c.Value);
            }
        }

        static string LastBuilding(WorldView view)
        {
            string last = "";
            foreach (var id in view.buildings.Keys) last = id;
            return last;
        }

        static void PlacePeopleOutdoors(Simulation sim, WorldLayoutDef layout, Transform parent, bool withPlayer)
            => PlacePeopleOutdoors(sim, layout, parent, withPlayer, Vector3.zero, -1f);

        static void PlacePeopleOutdoors(Simulation sim, WorldLayoutDef layout, Transform parent, bool withPlayer, Vector3 near, float radius)
        {
            var spots = new List<Vector3>();
            foreach (var z in layout.zones)
            {
                if (z.kind != "sidewalk" && z.kind != "plaza") continue;
                for (int x = z.x; x < z.x + z.w; x++)
                    for (int y = z.z; y < z.z + z.d; y++)
                        if (Prims.Hash(x, y, 77) < 0.035f && !Blocked(layout, x, y)) spots.Add(new Vector3(x + 0.5f, 0f, y + 0.5f));
            if (radius > 0f) spots.RemoveAll(p => (new Vector2(p.x - near.x, p.z - near.z)).magnitude > radius);
            }
            int n = 0;
            foreach (var c in Living(sim))
            {
                if (c == sim.Player) { if (withPlayer) Spawn(sim, c, parent, new Vector3(layout.spawnX, 0f, layout.spawnZ), 1); continue; }
                if (n >= spots.Count || n >= 26) break;
                Spawn(sim, c, parent, spots[n], n);
                n++;
            }
        }

        static bool Blocked(WorldLayoutDef layout, int x, int z)
        {
            foreach (var p in layout.props) if (p.solid && Mathf.FloorToInt(p.x) == x && Mathf.FloorToInt(p.z) == z) return true;
            foreach (var b in layout.buildings) if (x >= b.x && x < b.x + b.w && z >= b.z && z < b.z + b.d) return true;
            return false;
        }

        /// <summary>A few people standing on free interior cells of a building.</summary>
        static void PlacePeopleInside(Simulation sim, BuildingDef b, Transform parent)
        {
            var free = new List<Vector3>();
            for (int x = b.x + 1; x < b.x + b.w - 1; x++)
                for (int z = b.z + 1; z < b.z + b.d - 1; z++)
                {
                    bool taken = false;
                    foreach (var o in b.objects) if (x >= b.x + o.x && x < b.x + o.x + o.w && z >= b.z + o.z && z < b.z + o.z + o.d) { taken = true; break; }
                    if (!taken) free.Add(new Vector3(x + 0.5f, 0f, z + 0.5f));
                }
            if (free.Count == 0) return;
            int want = Mathf.Clamp(free.Count / 8, 2, 6), n = 0;
            foreach (var c in Living(sim))
            {
                if (n >= want) break;
                int pick = (int)(Prims.Hash(b.x + n * 3.7f, b.z + n * 1.3f, 9) * free.Count) % free.Count;
                Spawn(sim, c, parent, free[pick], n + 1);
                free.RemoveAt(pick);
                if (free.Count == 0) break;
                n++;
            }
        }
    }
}
