using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Builds the whole 3D district from layout data, using only procedural geometry and procedural textures.
    /// Conventions: 1 unit = 1 m; cell (x,z) covers [x,x+1) x [z,z+1); ground at y = 0.
    /// The camera looks towards +x,+z, so the south (-z) and west (-x) faces are the visible ones.
    ///
    /// Geometry is authored as plain GameObjects with <see cref="Prims"/> and then baked by <see cref="MeshCombiner"/>:
    /// the ground and the props into map tiles, every building into a handful of meshes (static shell, interior,
    /// the two cutaway walls, facade details, roof). Colliders and <see cref="Interactable"/>s stay on their own objects.
    /// Everything created here lives under <see cref="WorldView.root"/>; destroying that root frees it all.
    /// </summary>
    public static partial class WorldBuilder
    {
        public const float WallThickness = 0.25f;
        public const float DoorHeight = 2.05f;
        public const float GroundMargin = 14f;
        /// <summary>Side of the square map tiles the ground and the props are baked into (for frustum culling).</summary>
        public const float ChunkSize = 14f;
        public const float RoadTop = 0.02f, SoftTop = 0.03f, PlazaTop = 0.07f, SidewalkTop = 0.08f;
        /// <summary>Bake static geometry into combined meshes after building. Turn off only to inspect the authored hierarchy.</summary>
        public static bool CombineStatic = true;
        /// <summary>Use the detailed props of PropBuilder instead of the simple built-in ones.</summary>
        public static bool DetailedProps = true;
        public static bool DetailedFurniture = true;
        static ContentDatabase buildContent;
        /// <summary>Climate of the town being built ("" temperate, "snow", "farm"): ground, roofs and scatter follow it.</summary>
        static string climate = "";
        static bool Snowy => climate == "snow";
        // The town in the snow and the town in the country.
        static readonly Color Snow = MaterialCache.Hex("#F3F7FB"), SnowShade = MaterialCache.Hex("#DDE7F1"), SnowPacked = MaterialCache.Hex("#E4E9EE"), Piste = MaterialCache.Hex("#FCFDFF");
        static readonly Color Ice = MaterialCache.Hex("#BFE2EC"), IceScratch = MaterialCache.Hex("#E6F4F8"), MountainRock = MaterialCache.Hex("#8C99AB"), MountainFar = MaterialCache.Hex("#B9C6D6");
        static readonly Color Soil = MaterialCache.Hex("#8A6747"), CropGreen = MaterialCache.Hex("#5FA858"), Wheat = MaterialCache.Hex("#E2BD55"), WheatDark = MaterialCache.Hex("#CFA743");
        static readonly Color Pasture = MaterialCache.Hex("#B4DD8E"), Track = MaterialCache.Hex("#CDAE82"), TrackRut = MaterialCache.Hex("#B8976B"), HillGreen = MaterialCache.Hex("#93C987"), HillFar = MaterialCache.Hex("#A9D3A6");

        static readonly Color Grass = MaterialCache.Hex("#85AF76");   // one green for all grass: lawns, yards and open land meet without a seam
        static readonly Color GrassOuter = Grass;
        static readonly Color Road = MaterialCache.Hex("#68727E");
        static readonly Color RoadMark = MaterialCache.Hex("#F4F1E6");
        static readonly Color Sidewalk = MaterialCache.Hex("#D3CFC5");
        static readonly Color Plaza = MaterialCache.Hex("#EDDDBB");
        static readonly Color PlazaTrim = MaterialCache.Hex("#DCC79E");
        static readonly Color Yard = Grass;
        static readonly Color Dirt = MaterialCache.Hex("#D8BE96");
        static readonly Color Parking = MaterialCache.Hex("#A2AAB6");
        static readonly Color Glass = MaterialCache.Hex("#BFE4F0");
        static readonly Color Wood = MaterialCache.Hex("#C99B6B");
        static readonly Color WoodDark = MaterialCache.Hex("#9C6F4A");
        static readonly Color WoodLight = MaterialCache.Hex("#DDB98F");
        static readonly Color Metal = MaterialCache.Hex("#6B7280");
        static readonly Color MetalDark = MaterialCache.Hex("#3D4148");
        static readonly Color White = MaterialCache.Hex("#F5F2EA");
        static readonly Color Cream = MaterialCache.Hex("#EDE7DA");
        static readonly Color[] Greens = { MaterialCache.Hex("#8CCB8A"), MaterialCache.Hex("#77BD83"), MaterialCache.Hex("#A3D59A"), MaterialCache.Hex("#6FB07C") };
        static readonly Color[] Accents = { MaterialCache.Hex("#EF6F6C"), MaterialCache.Hex("#F2A65A"), MaterialCache.Hex("#F7D460"), MaterialCache.Hex("#7CC68D"), MaterialCache.Hex("#5BB5C5"), MaterialCache.Hex("#5C8DD6"), MaterialCache.Hex("#9B7EDE"), MaterialCache.Hex("#F29BC1") };
        /// <summary>Set to false to build every building exactly as the layout file describes it (no per-building variation).</summary>
        public static bool VaryBuildings = true;
        // Deeper facade colours: about two thirds of the low buildings move towards one of these, the rest keep their pastel.
        static readonly Color[] FacadeDeep =
        {
            MaterialCache.Hex("#C8755A"), MaterialCache.Hex("#A8523F"), MaterialCache.Hex("#D9A441"), MaterialCache.Hex("#8FAE8B"),
            MaterialCache.Hex("#6F8FAF"), MaterialCache.Hex("#4F8A8B"), MaterialCache.Hex("#5A5F69"), MaterialCache.Hex("#D99A9A"),
            MaterialCache.Hex("#8C8F5A"), MaterialCache.Hex("#3F5673"), MaterialCache.Hex("#B89A7A"), MaterialCache.Hex("#7A6A8F")
        };
        static readonly Color[] TowerTones =
        {
            MaterialCache.Hex("#BDB6AA"), MaterialCache.Hex("#D8C7A8"), MaterialCache.Hex("#C98A6B"), MaterialCache.Hex("#9FA8B0"),
            MaterialCache.Hex("#F2F0EA"), MaterialCache.Hex("#5B6068"), MaterialCache.Hex("#A9B8A0"), MaterialCache.Hex("#8E6F5E")
        };
        static readonly Color[] RoofNeutrals =
        {
            MaterialCache.Hex("#8E9499"), MaterialCache.Hex("#D2CEC4"), MaterialCache.Hex("#5A5F66"), MaterialCache.Hex("#9C6B52"), MaterialCache.Hex("#6E7F6A")
        };
        static readonly Color[] ChaletShutters = { MaterialCache.Hex("#3F6B4F"), MaterialCache.Hex("#A63C2E"), MaterialCache.Hex("#2F5F7A"), MaterialCache.Hex("#5A3E2B") };
        static readonly Color[] GlassTints =
        {
            MaterialCache.Hex("#6C8FA8"), MaterialCache.Hex("#5E9C8F"), MaterialCache.Hex("#A8875E"), MaterialCache.Hex("#4A5B70"), MaterialCache.Hex("#8FB4C8")
        };

        static Color VaryWall(Color wall, string style, float v)
        {
            if (style == "mall") return wall;
            if (style == "tower" || style == "apartment" || style == "office")
                return Color.Lerp(wall, TowerTones[Mathf.Min(TowerTones.Length - 1, (int)(v * TowerTones.Length))], 0.85f);
            if (v < 0.34f) return wall;
            int i = Mathf.Min(FacadeDeep.Length - 1, (int)((v - 0.34f) / 0.66f * FacadeDeep.Length));
            return Color.Lerp(wall, FacadeDeep[i], 0.8f);
        }

        static readonly Color[] CarColors = { MaterialCache.Hex("#EF6F6C"), MaterialCache.Hex("#5C8DD6"), MaterialCache.Hex("#F7D460"), MaterialCache.Hex("#F4F1E6"), MaterialCache.Hex("#7CC68D") };
        // Extra tones for the detailed shells and streets.
        static readonly Color Curb = MaterialCache.Hex("#D3CFC5");
        static readonly Color Terracotta = MaterialCache.Hex("#B9694C");
        static readonly Color TankBlue = MaterialCache.Hex("#5B93CC");
        static readonly Color Brass = MaterialCache.Hex("#D9B45A");
        static readonly Color LampGlow = MaterialCache.Hex("#FFE9A8");
        static readonly Color Steel = MaterialCache.Hex("#C9CED6");
        static readonly Color WindowGlow = MaterialCache.Hex("#FFD98A");
        static readonly Color SolarBlue = MaterialCache.Hex("#34506E");
        // Parks, courts, ponds and pools.
        static readonly Color PathGravel = MaterialCache.Hex("#E2D3B3");
        static readonly Color Lawn = Grass;
        static readonly Color Runway = MaterialCache.Hex("#5F6772"), Taxiway = MaterialCache.Hex("#767E8A"), Apron = MaterialCache.Hex("#B9BDC1"), TaxiYellow = MaterialCache.Hex("#F2C230");
        static readonly Color CourtGreen = MaterialCache.Hex("#3F7F6A");
        static readonly Color CourtBand = MaterialCache.Hex("#B5563F");
        static readonly Color PondWater = MaterialCache.Hex("#6FAFC2");
        static readonly Color PondDeep = MaterialCache.Hex("#4F8FA6");
        static readonly Color PoolWater = MaterialCache.Hex("#6CC7E0");
        static readonly Color PoolTile = MaterialCache.Hex("#3A9CC0");
        static readonly Color Coping = MaterialCache.Hex("#F1EEE6");
        static readonly Color RimStone = MaterialCache.Hex("#B9B3A6");
        // The coast: open sea, the pale water over the sandbank, dry and wet sand, weathered boards.
        static readonly Color SeaDeep = MaterialCache.Hex("#2F86B5");
        static readonly Color SeaShallow = MaterialCache.Hex("#62C3CF");
        static readonly Color Sand = MaterialCache.Hex("#EFDDAE");
        static readonly Color SandWet = MaterialCache.Hex("#D2B985");
        static readonly Color Foam = MaterialCache.Hex("#F7FBFA");
        static readonly Color DeckWood = MaterialCache.Hex("#A98562");
        /// <summary>Height of the sea: the beach slopes down to it and piers stand above it.</summary>
        public const float SeaLevel = -0.3f;
        const float DeckTop = 0.1f;
        /// <summary>Share (0..1] of the ground scatter (grass tufts, clover, pebbles) kept on the map being built: big
        /// districts thin it out so that the whole district stays within the triangle budget.</summary>
        static float scatterDensity = 1f;

        /// <summary>Side, in meters, of the square pieces the world is built, kept and released in (see <see cref="WorldStreamer"/>).</summary>
        public const float StreamChunkSize = 28f;

        /// <summary>Builds the whole layout at once (every chunk). The game streams instead: <see cref="Begin"/> plus <see cref="WorldStreamer"/>.</summary>
        public static WorldView Build(WorldLayoutDef layout, ContentDatabase content, Transform parent)
        {
            var view = Begin(layout, content, parent);
            view.ForEachChunk((cx, cz) => BuildChunkNow(view, cx, cz));
            return view;
        }

        /// <summary>
        /// Creates an empty world for a layout: roots, shared materials, ground heights, the ground tap collider and the
        /// open-air areas. Nothing is drawn until chunks are built (<see cref="BuildChunk"/>, <see cref="BuildChunkNow"/>).
        /// </summary>
        public static WorldView Begin(WorldLayoutDef layout, ContentDatabase content, Transform parent)
        {
            buildContent = content;
            climate = layout.climate ?? ""; CharacterSpec.ColdWeather = Snowy;
            var view = new WorldView();
            view.layout = layout;
            view.AssignRoofs();
            view.content = content;
            view.root = Prims.Empty(parent, "World", Vector3.zero).transform;
            var resources = view.root.gameObject.AddComponent<WorldResources>();
            resources.atlas = new ColorAtlas();
            resources.glow = MaterialCache.NewGlow(WindowGlow, null);
            resources.glowSoft = MaterialCache.NewGlow(WindowGlow, MaterialCache.SoftDisc);
            view.SetGlow(resources.glow, resources.glowSoft);
            view.staticRoot = Prims.Empty(view.root, "Static", Vector3.zero).transform;
            view.dynamicRoot = Prims.Empty(view.root, "Dynamic", Vector3.zero).transform;
            view.bounds = new Bounds(new Vector3(layout.width * 0.5f, 0f, layout.depth * 0.5f), new Vector3(layout.width, 60f, layout.depth));
            var grid = new GroundGrid(layout);
            view.groundGrid = grid;
            view.SetGround(grid.width, grid.depth, grid.Tops());
            view.IndexSightLines(layout);
            view.SetChunkRange(-GroundMargin, -GroundMargin, layout.width + GroundMargin, layout.depth + GroundMargin, StreamChunkSize);
            GroundCollider(layout, view);
            foreach (var a in layout.areas) view.areas[a.placeId] = new Rect(a.x, a.z, a.w, a.d);
            Backdrop(view, layout, resources);
            return view;
        }

        const int PropsPerStep = 12;

        /// <summary>What the step of <see cref="BuildChunk"/> that just ran did (for measuring).</summary>
        public static string StepLabel = "";

        /// <summary>Builds one chunk to the end right away.</summary>
        public static void BuildChunkNow(WorldView view, int cx, int cz)
        {
            var steps = BuildChunk(view, cx, cz);
            while (steps.MoveNext()) { }
        }

        /// <summary>
        /// Builds the chunk (cx, cz) in small steps (ground, then each building, then the props): run it over several
        /// frames to spread the cost. Owns everything whose center lies in the chunk; the chunk is ready when the
        /// enumeration ends. Does nothing if the chunk already exists.
        /// </summary>
        public static System.Collections.IEnumerator BuildChunk(WorldView view, int cx, int cz)
        {
            var chunk = view.AddChunk(cx, cz);
            if (chunk == null) yield break;
            var layout = view.layout;
            var content = view.content;
            var grid = (GroundGrid)view.groundGrid;
            var nearby = grid.Near(cx, cz);
            var resources = view.root.GetComponent<WorldResources>();
            climate = layout.climate ?? ""; CharacterSpec.ColdWeather = Snowy;
            float size = StreamChunkSize;
            var region = new Rect(cx * size, cz * size, size, size);
            string label = "Chunk_" + cx + "_" + cz;
            var stat = Prims.Empty(view.staticRoot, label, Vector3.zero).transform;
            var dyn = Prims.Empty(view.dynamicRoot, label, Vector3.zero).transform;
            chunk.roots.Add(stat.gameObject);
            chunk.roots.Add(dyn.gameObject);

            // Ground: surfaces, markings, curbs and scatter of the cells in the chunk.
            {
                buildContent = content;
                // The original 56 x 44 district keeps full density; larger maps scale the scatter down (never below a third),
                // and the quality tier can thin it further.
                scatterDensity = Mathf.Clamp(2464f / Mathf.Max(1f, Mathf.Min(layout.width * layout.depth, 10000f)), 0.34f, 1f) * GraphicsQuality.ScatterDensity;
                var combiner = CombineStatic ? new MeshCombiner(resources.atlas, view.stats) : null;
                var ground = Prims.Empty(stat, "GroundVisual", Vector3.zero).transform;
                SetRegion(region, nearby);
                try
                {
                    ChunkGround(layout, region, ground);
                    BuildZones(layout, grid, ground, new Scatter(combiner, ground));
                }
                finally { ClearRegion(); }
                // Laying the ground and merging it are two steps: each one fits a frame on a weak phone more easily.
                StepLabel = "ground";
                if (combiner != null)
                {
                    yield return null;
                    StepLabel = "ground merge";
                    combiner.Collect(ground);
                    combiner.Build(ground, "Ground", ChunkSize, true);
                }
                resources.atlas.Apply();
            }
            yield return null;

            // Buildings whose footprint center is in the chunk, one per step.
            Transform buildingsStatic = null, buildingsDynamic = null;
            foreach (var laid in nearby.buildings)
            {
                // A building rebuilt from newer data (furniture moved by the player) comes back with that data.
                var b = view.rebuilt.TryGetValue(laid.placeId, out var newer) ? newer : laid;
                if (!region.Contains(new Vector2(b.x + b.w * 0.5f, b.z + b.d * 0.5f))) continue;
                if (view.buildings.ContainsKey(b.placeId)) continue;
                if (buildingsStatic == null)
                {
                    buildingsStatic = Prims.Empty(stat, "Buildings", Vector3.zero).transform;
                    buildingsDynamic = Prims.Empty(dyn, "Buildings", Vector3.zero).transform;
                }
                buildContent = content;
                climate = layout.climate ?? ""; CharacterSpec.ColdWeather = Snowy;
                var combiner = CombineStatic ? new MeshCombiner(resources.atlas, view.stats) : null;
                // The walls go up in one step; merging them (walls, details, roof) and opening the door to the player
                // are steps of their own, so no single one holds a frame for long.
                var later = new List<System.Action>();
                BuildBuilding(view, b, content, buildingsStatic, buildingsDynamic, combiner, later);
                chunk.buildings.Add(b.placeId);
                StepLabel = "building " + b.placeId;
                for (int k = 0; k < later.Count; k++)
                {
                    yield return null;
                    StepLabel = "building " + b.placeId + " merge " + (k + 1);
                    later[k]();
                }
                resources.atlas.Apply();
                yield return null;
            }

            // Props standing in the chunk.
            {
                var props = Prims.Empty(stat, "Props", Vector3.zero).transform;
                int lamps = PropBuilder.Lamps.Count;
                int placed = 0;
                foreach (var p in nearby.props)
                {
                    if (!region.Contains(new Vector2(p.x, p.z))) continue;
                    int stadium=ArenaLayout.Index(p.placeId);
                    if(p.type=="flagpole" && stadium>=0 && view.areas.TryGetValue(p.placeId,out var bounds))
                        BuildStands(view,props,bounds,stadium,p.placeId,p.rot==180);
                    else BuildProp(view,p,props);
                    // A dozen props a step, then the merge as a step of its own.
                    StepLabel = "props";
                    if (++placed % PropsPerStep == 0) yield return null;
                }
                if (placed % PropsPerStep != 0) yield return null;
                StepLabel = "props merge";
                // Parts that sway (canopies, water) leave the static tree before it is baked.
                if (DetailedProps) PropBuilder.ExtractDynamic(props, Prims.Empty(dyn, "Props", Vector3.zero).transform);
                if (CombineStatic)
                {
                    var combiner = new MeshCombiner(resources.atlas, view.stats);
                    combiner.Collect(props);
                    combiner.Build(props, "Props", ChunkSize, true);
                }
                resources.atlas.Apply();
                // Lanterns built at night light up like the others.
                if (PropBuilder.Lamps.Count > lamps) PropBuilder.SetLampsLit(PropBuilder.LampsLit);
            }
            chunk.ready = true;
        }

        /// <summary>
        /// Throws a chunk away: its buildings, props, ground and their meshes, colliders and tap targets. A building the
        /// player is inside should not be released (the streamer keeps the chunks around the player).
        /// </summary>
        public static void ReleaseChunk(WorldView view, int cx, int cz)
        {
            var chunk = view.RemoveChunk(cx, cz);
            if (chunk == null) return;
            foreach (var id in chunk.buildings)
                if (view.buildings.TryGetValue(id, out var bv))
                {
                    view.buildings.Remove(id);
                    view.buildingList.Remove(bv);
                }
            var roots = chunk.roots;
            System.Predicate<Interactable> gone = i =>
            {
                if (i == null) return true;
                for (int k = 0; k < roots.Count; k++) if (roots[k] != null && i.transform.IsChildOf(roots[k].transform)) return true;
                return false;
            };
            view.interactables.RemoveAll(gone);
            view.placeInteractables.RemoveAll(gone);
            view.objectInteractables.RemoveAll(gone);
            foreach (var go in roots)
            {
                if (go == null) continue;
                view.ForgetGlowUnder(go.transform);
                go.SetActive(false);   // Destroy only takes effect at the end of the frame
                Object.Destroy(go);
            }
        }

        /// <summary>
        /// Builds one building again from its current data (the player rearranged the furniture of the home): the old
        /// visuals, colliders and tap targets are thrown away and replaced. The rest of the district is untouched.
        /// The new building starts closed; the caller reopens it when the player is inside.
        /// </summary>
        public static bool RebuildBuilding(WorldView view, BuildingDef b, ContentDatabase content)
        {
            if (view == null || view.root == null || b == null) return false;
            view.rebuilt[b.placeId] = b;   // also what its chunk is built from if it is released and built again
            if (!view.buildings.TryGetValue(b.placeId, out var old)) return false;
            var oldStatic = old.staticRoot;
            var dynamicParent = old.transform.parent;
            var staticParent = oldStatic != null ? oldStatic.parent : null;
            if (staticParent == null || dynamicParent == null) return false;

            view.buildings.Remove(b.placeId);
            view.buildingList.Remove(old);
            System.Predicate<Interactable> gone = i => i == null || i.transform.IsChildOf(old.transform) || (oldStatic != null && i.transform.IsChildOf(oldStatic));
            view.interactables.RemoveAll(gone);
            view.placeInteractables.RemoveAll(gone);
            view.objectInteractables.RemoveAll(gone);
            // Destroy only takes effect at the end of the frame: hide and rename now so the new one takes the place.
            old.gameObject.SetActive(false);
            old.gameObject.name = "B_replaced";
            Object.Destroy(old.gameObject);
            if (oldStatic != null)
            {
                oldStatic.gameObject.SetActive(false);
                oldStatic.gameObject.name = "B_replaced";
                Object.Destroy(oldStatic.gameObject);
            }

            buildContent = content;
            var resources = view.root.GetComponent<WorldResources>();
            var combiner = CombineStatic && resources != null ? new MeshCombiner(resources.atlas, view.stats) : null;
            BuildBuilding(view, b, content, staticParent, dynamicParent, combiner);
            if (resources != null && resources.atlas != null) resources.atlas.Apply();
            return true;
        }

        // ------------------------------------------------------------------ ground and zones

        static void NoShadowCast(GameObject go)
        {
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Puts small scattered details either straight into the combiner (no GameObject at all) or, when baking is off, as objects.</summary>
        sealed class Scatter
        {
            readonly MeshCombiner combiner;
            readonly Transform parent;
            readonly Matrix4x4 toWorld;

            public Scatter(MeshCombiner combiner, Transform parent)
            {
                this.combiner = combiner;
                this.parent = parent;
                toWorld = parent.localToWorldMatrix;
            }

            public void Put(Mesh mesh, Material material, Vector3 position, Quaternion rotation, Vector3 scale)
            {
                if (combiner != null) combiner.Add(mesh, toWorld * Matrix4x4.TRS(position, rotation, scale), material, false, true);
                else NoShadowCast(Prims.MeshObject(parent, "Detail", mesh, material, position, rotation, scale));
            }
        }

        /// <summary>Which zone owns each map cell (later zones win), so surfaces never overlap and edges are known exactly.</summary>
        // Candidate lists preserve definition order. The original bounds tests below still
        // decide ownership, including objects whose center lies exactly on a chunk edge.
        sealed class Candidates
        {
            public readonly List<BuildingDef> buildings = new List<BuildingDef>();
            public readonly List<PropDef> props = new List<PropDef>();
            public readonly List<int> zones = new List<int>();
        }

        sealed class GroundGrid
        {
            public readonly int width, depth;
            readonly int[] zone;
            readonly WorldLayoutDef layout;

            readonly Dictionary<long, Candidates> index = new Dictionary<long, Candidates>();
            static readonly Candidates Empty = new Candidates();
            static long Key(int x, int z) => ((long)x << 32) | (uint)z;
            public Candidates Near(int x, int z) => index.TryGetValue(Key(x,z), out var c) ? c : Empty;

            void Index(float x0, float z0, float x1, float z1, BuildingDef building = null, PropDef prop = null, int zoneId = -1)
            {
                int firstX = Mathf.FloorToInt(x0 / StreamChunkSize), lastX = Mathf.FloorToInt(x1 / StreamChunkSize);
                int firstZ = Mathf.FloorToInt(z0 / StreamChunkSize), lastZ = Mathf.FloorToInt(z1 / StreamChunkSize);
                for (int z = firstZ; z <= lastZ; z++)
                    for (int x = firstX; x <= lastX; x++)
                    {
                        long key = Key(x,z);
                        if (!index.TryGetValue(key, out var c)) index[key] = c = new Candidates();
                        if (building != null) c.buildings.Add(building);
                        else if (prop != null) c.props.Add(prop);
                        else c.zones.Add(zoneId);
                    }
            }

            public GroundGrid(WorldLayoutDef layout)
            {
                this.layout = layout;
                foreach (var b in layout.buildings)
                    Index(b.x-2, b.z-2, b.x+b.w+2, b.z+b.d+2, building:b);
                foreach (var p in layout.props)
                {
                    float r = PropReach(p);
                    Index(p.x-r, p.z-r, p.x+r, p.z+r, prop:p);
                }
                width = Mathf.Max(1, layout.width);
                depth = Mathf.Max(1, layout.depth);
                zone = new int[width * depth];
                for (int i = 0; i < zone.Length; i++) zone[i] = -1;
                for (int i = 0; i < layout.zones.Count; i++)
                {
                    var z = layout.zones[i];
                    Index(z.x-3, z.z-3, z.x+z.w+3, z.z+z.d+3, zoneId:i);
                    // A "none" zone gives its cells back to the plain ground: that is how a lake gets a natural shore.
                    int mark = z.kind == "none" ? -1 : i;
                    for (int cz = Mathf.Max(0, z.z); cz < Mathf.Min(depth, z.z + z.d); cz++)
                        for (int cx = Mathf.Max(0, z.x); cx < Mathf.Min(width, z.x + z.w); cx++)
                            zone[cz * width + cx] = mark;
                }
            }

            public bool Inside(int x, int z) => x >= 0 && z >= 0 && x < width && z < depth;
            public int Zone(int x, int z) => Inside(x, z) ? zone[z * width + x] : -1;
            public string Kind(int x, int z) { int i = Zone(x, z); return i < 0 ? null : layout.zones[i].kind; }
            public bool IsRoad(int x, int z) { var k = Kind(x, z); return k == "road" || k == "crosswalk" || k == "parking" || k == "runway" || k == "taxiway" || k == "apron"; }
            public bool IsRaised(int x, int z) { var k = Kind(x, z); return k == "sidewalk" || k == "plaza"; }
            /// <summary>Lawn, yard or anything outside the map.</summary>
            public bool IsGrass(int x, int z) { var k = Kind(x, z); return k == null || k == "yard" || k == "lawn" || k == "airfield" || k == "pasture"; }
            public bool IsWater(int x, int z) { var k = Kind(x, z); return k == "water" || k == "pool"; }
            public float Top(int x, int z) { var k = Kind(x, z); return !Inside(x, z) ? -0.02f : k == null ? 0f : TopOf(k); }

            public float[] Tops()
            {
                var tops = new float[width * depth];
                for (int z = 0; z < depth; z++)
                    for (int x = 0; x < width; x++) tops[z * width + x] = Top(x, z);
                return tops;
            }

            /// <summary>Greedy merge of the cells owned by one zone into few rectangles (x, z, w, d).</summary>
            public void Rects(int index, List<int> output) => Rects(index, output, 0, 0, width, depth);

            bool[] used;

            /// <summary>Same, only over the cells [x0, x1) x [z0, z1) (the rectangles are cut to that window).</summary>
            public void Rects(int index, List<int> output, int x0, int z0, int x1, int z1)
            {
                output.Clear();
                x0 = Mathf.Max(0, x0); z0 = Mathf.Max(0, z0); x1 = Mathf.Min(width, x1); z1 = Mathf.Min(depth, z1);
                if (x1 <= x0 || z1 <= z0) return;
                if (used == null) used = new bool[zone.Length];
                for (int z = z0; z < z1; z++)
                    for (int x = x0; x < x1; x++) used[z * width + x] = false;
                for (int z = z0; z < z1; z++)
                    for (int x = x0; x < x1; x++)
                    {
                        if (zone[z * width + x] != index || used[z * width + x]) continue;
                        int w = 1;
                        while (x + w < x1 && zone[z * width + x + w] == index && !used[z * width + x + w]) w++;
                        int d = 1;
                        while (z + d < z1)
                        {
                            bool full = true;
                            for (int k = 0; k < w && full; k++) full = zone[(z + d) * width + x + k] == index && !used[(z + d) * width + x + k];
                            if (!full) break;
                            d++;
                        }
                        for (int dz = 0; dz < d; dz++)
                            for (int dx = 0; dx < w; dx++) used[(z + dz) * width + x + dx] = true;
                        output.Add(x); output.Add(z); output.Add(w); output.Add(d);
                    }
            }
        }

        static float TopOf(string kind)
        {
            switch (kind)
            {
                case "road": case "crosswalk": case "parking": case "runway": case "taxiway": case "apron": case "track": return RoadTop;
                case "piste": case "crop": case "wheat": return SoftTop + 0.004f;
                case "ice": return SoftTop + 0.002f;
                case "sidewalk": return SidewalkTop;
                case "plaza": return PlazaTop;
                case "path": return SoftTop + 0.006f;
                case "court": return SoftTop + 0.012f;
                case "water": return 0.012f;
                case "pool": return 0.02f;
                case "sea": return SeaLevel;
                case "shallows": return SeaLevel + 0.004f;
                case "sand": return SoftTop + 0.004f;
                case "deck": return DeckTop;
                default: return SoftTop;
            }
        }

        static Material ZoneMaterial(string kind)
        {
            switch (kind)
            {
                case "road": case "crosswalk": return MaterialCache.Get(Road, SurfaceKind.Asphalt);
                case "parking": return MaterialCache.Get(Parking, SurfaceKind.Asphalt);
                case "piste": return MaterialCache.Get(Piste, SurfaceKind.Plaster);
                case "ice": return MaterialCache.Get(Ice, SurfaceKind.Plaster);
                case "crop": return MaterialCache.Get(Soil, SurfaceKind.Dirt);
                case "wheat": return MaterialCache.Get(WheatDark, SurfaceKind.Dirt);
                case "pasture": return MaterialCache.Get(Pasture, SurfaceKind.Grass);
                case "track": return MaterialCache.Get(Track, SurfaceKind.Dirt);
                case "runway": return MaterialCache.Get(Runway, SurfaceKind.Asphalt);
                case "taxiway": return MaterialCache.Get(Taxiway, SurfaceKind.Asphalt);
                case "apron": return MaterialCache.Get(Apron, SurfaceKind.Concrete);
                case "sidewalk": return MaterialCache.Get(Snowy ? Color.Lerp(Sidewalk, Snow, 0.5f) : Sidewalk, SurfaceKind.Paving);
                case "plaza": return MaterialCache.Get(Plaza, SurfaceKind.PlazaTiles);
                case "dirt": return Snowy ? MaterialCache.Get(SnowPacked, SurfaceKind.Plaster) : MaterialCache.Get(Dirt, SurfaceKind.Dirt);
                case "path": return MaterialCache.Get(PathGravel, SurfaceKind.Paving);
                case "lawn": return Snowy ? MaterialCache.Get(Snow, SurfaceKind.Snow) : MaterialCache.Get(Lawn, SurfaceKind.Grass);
                case "court": return MaterialCache.Get(CourtGreen, SurfaceKind.Concrete);
                case "water": return MaterialCache.Get(PondWater, SurfaceKind.Glass);
                case "pool": return MaterialCache.Get(PoolWater, SurfaceKind.Glass);
                case "sea": return MaterialCache.Get(SeaDeep, SurfaceKind.Glass);
                case "shallows": return MaterialCache.Get(SeaShallow, SurfaceKind.Glass);
                case "sand": return MaterialCache.Get(Sand, SurfaceKind.Dirt);
                case "deck": return MaterialCache.Get(DeckWood, SurfaceKind.Planks);
                default: return Snowy ? MaterialCache.Get(Snow, SurfaceKind.Snow) : MaterialCache.Get(Yard, SurfaceKind.Grass);
            }
        }

        /// <summary>Dedicated collider for "tap on the ground" over the whole map and its margin (no renderer, no Interactable).</summary>
        static void GroundCollider(WorldLayoutDef layout, WorldView view)
        {
            float w = layout.width, d = layout.depth, m = GroundMargin;
            var col = Prims.Empty(view.root, "Ground", Vector3.zero);
            var box = col.AddComponent<BoxCollider>();
            box.center = new Vector3(w * 0.5f, -0.5f, d * 0.5f);
            box.size = new Vector3(w + m * 2f, 1f, d + m * 2f);
            view.groundCollider = box;
        }

        /// <summary>
        /// The grass under the map and around it, cut to the chunk. In a town by the sea the land begins at the shore:
        /// south of it there is only water, which goes on beyond the map.
        /// </summary>
        static void ChunkGround(WorldLayoutDef layout, Rect region, Transform ground)
        {
            float w = layout.width, d = layout.depth, m = GroundMargin, shore = Mathf.Clamp(layout.seaDepth, 0, layout.depth);
            if (Clip(new Rect(-m, shore > 0f ? shore : -m, w + m * 2f, d + m - (shore > 0f ? shore : -m)), region, out var outer))
                NoShadowCast(Prims.Cube(ground, "Outer", new Vector3(outer.center.x, -0.27f, outer.center.y), new Vector3(outer.width, 0.5f, outer.height),
                    Snowy ? MaterialCache.Get(Snow, SurfaceKind.Snow) : MaterialCache.Get(GrassOuter, SurfaceKind.Grass)));
            if (Clip(new Rect(0f, shore, w, d - shore), region, out var map))
                NoShadowCast(Prims.Cube(ground, "Map", new Vector3(map.center.x, -0.05f, map.center.y), new Vector3(map.width, 0.1f, map.height),
                    Snowy ? MaterialCache.Get(Snow, SurfaceKind.Snow) : MaterialCache.Get(Grass, SurfaceKind.Grass)));
            if (shore <= 0f) return;
            if (Clip(new Rect(-m, -m, w + m * 2f, shore + m), region, out var sea))
            {
                NoShadowCast(Prims.Cube(ground, "Sea", new Vector3(sea.center.x, SeaLevel - 0.25f, sea.center.y), new Vector3(sea.width, 0.5f, sea.height), MaterialCache.Get(SeaDeep, SurfaceKind.Glass)));
                // The seabed keeps the water from showing the void under it where a material lets light through.
                NoShadowCast(Prims.Cube(ground, "Seabed", new Vector3(sea.center.x, SeaLevel - 0.56f, sea.center.y), new Vector3(sea.width, 0.1f, sea.height), MaterialCache.Get(SandWet, SurfaceKind.Dirt)));
            }
        }

        static bool Clip(Rect a, Rect b, out Rect r)
        {
            float x0 = Mathf.Max(a.xMin, b.xMin), z0 = Mathf.Max(a.yMin, b.yMin), x1 = Mathf.Min(a.xMax, b.xMax), z1 = Mathf.Min(a.yMax, b.yMax);
            r = new Rect(x0, z0, x1 - x0, z1 - z0);
            return x1 > x0 + 1e-4f && z1 > z0 + 1e-4f;
        }

        // ---- region being built: ground loops only visit its cells; zone-wide decorations are kept by position.

        static bool regionOn;
        static int regionX0, regionZ0, regionX1, regionZ1;   // cells [x0, x1) x [z0, z1)
        static Rect regionRect;

        static readonly List<BuildingDef> regionBuildings = new List<BuildingDef>();
        static readonly List<PropDef> regionProps = new List<PropDef>();

        /// <summary>True when a point is clearly outside the region being built (nothing there belongs to this chunk).</summary>
        static bool Away(float x, float z)
            => regionOn && (x < regionRect.xMin - 2f || x > regionRect.xMax + 2f || z < regionRect.yMin - 2f || z > regionRect.yMax + 2f);

        static float PropReach(PropDef p)
            => Covers(p.type, out float rx, out float rz) ? Mathf.Max(rx, rz) + 2f : 2f;

        static List<int> regionZones;
        static void SetRegion(Rect r, Candidates nearby)
        {
            regionZones = nearby.zones;
            regionBuildings.Clear();
            regionProps.Clear();
            foreach (var b in nearby.buildings)
                if (b.x < r.xMax + 2f && b.x + b.w > r.xMin - 2f && b.z < r.yMax + 2f && b.z + b.d > r.yMin - 2f) regionBuildings.Add(b);
            foreach (var p in nearby.props)
            {
                float reach = PropReach(p);
                if (p.x < r.xMax + reach && p.x > r.xMin - reach && p.z < r.yMax + reach && p.z > r.yMin - reach) regionProps.Add(p);
            }
            regionOn = true;
            regionRect = r;
            regionX0 = Mathf.RoundToInt(r.xMin); regionZ0 = Mathf.RoundToInt(r.yMin);
            regionX1 = Mathf.RoundToInt(r.xMax); regionZ1 = Mathf.RoundToInt(r.yMax);
        }

        static void ClearRegion() { regionOn = false; regionZones = null; regionBuildings.Clear(); regionProps.Clear(); }

        /// <summary>Clamps a cell range [a0, a1) to the region along x (or z).</summary>
        static void CellRange(bool alongX, int a0, int a1, out int from, out int to)
        {
            from = a0; to = a1;
            if (!regionOn) return;
            from = Mathf.Max(a0, alongX ? regionX0 : regionZ0);
            to = Mathf.Min(a1, alongX ? regionX1 : regionZ1);
        }

        static bool ZoneTouchesRegion(ZoneDef z)
            => !regionOn || (z.x < regionX1 + 1 && z.x + z.w > regionX0 - 1 && z.z < regionZ1 + 1 && z.z + z.d > regionZ0 - 1);

        /// <summary>
        /// After a zone-wide decoration was authored under <paramref name="parent"/>: keeps the pieces centered in the
        /// region, plus the long ones that cross into it (a neighbour chunk keeps an identical copy, which draws the same).
        /// </summary>
        static void KeepInRegion(Transform parent)
        {
            if (!regionOn) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var c = parent.GetChild(i);
                if (!WorldBounds(c, out var min, out var max)) continue;
                float cx = (min.x + max.x) * 0.5f, cz = (min.z + max.z) * 0.5f;
                bool centered = regionRect.Contains(new Vector2(cx, cz));
                bool crosses = max.x > regionRect.xMin && min.x < regionRect.xMax && max.z > regionRect.yMin && min.z < regionRect.yMax;
                bool large = max.x - min.x > 1.5f || max.z - min.z > 1.5f;
                if (centered || (crosses && large)) continue;
                c.gameObject.SetActive(false);
                Object.Destroy(c.gameObject);
            }
        }

        static bool WorldBounds(Transform t, out Vector3 min, out Vector3 max)
        {
            min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            max = -min;
            bool any = false;
            foreach (var f in t.GetComponentsInChildren<MeshFilter>(false))
            {
                if (f.sharedMesh == null) continue;
                var b = f.sharedMesh.bounds;
                var m = f.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var p = m.MultiplyPoint3x4(new Vector3((k & 1) != 0 ? b.max.x : b.min.x, (k & 2) != 0 ? b.max.y : b.min.y, (k & 4) != 0 ? b.max.z : b.min.z));
                    min = Vector3.Min(min, p);
                    max = Vector3.Max(max, p);
                }
                any = true;
            }
            return any;
        }

        static bool IsRoadLike(string kind) => kind == "road" || kind == "crosswalk";

        static bool InsideOtherRoad(WorldLayoutDef layout, ZoneDef self, float x, float z)
        {
            foreach (int zoneIndex in regionZones)
            {
                var o = layout.zones[zoneIndex];
                if (o == self || !IsRoadLike(o.kind)) continue;
                if (x >= o.x && x <= o.x + o.w && z >= o.z && z <= o.z + o.d) return true;
            }
            return false;
        }

        static bool NearBuildingOrProp(WorldLayoutDef layout, float x, float z, float margin)
        {
            var buildings = regionOn ? regionBuildings : layout.buildings;
            var props = regionOn ? regionProps : layout.props;
            foreach (var b in buildings)
                if (x > b.x + 0.2f - margin && x < b.x + b.w - 0.2f + margin && z > b.z + 0.2f - margin && z < b.z + b.d - 0.2f + margin) return true;
            foreach (var p in props)
            {
                if (Mathf.Abs(p.x - x) < 0.55f && Mathf.Abs(p.z - z) < 0.55f) return true;
                if (Covers(p.type, out float rx, out float rz))
                {
                    float dx = (p.x - x) / (rx + margin), dz = (p.z - z) / (rz + margin);
                    if (dx * dx + dz * dz < 1f) return true;
                }
            }
            return false;
        }

        /// <summary>Props that cover the ground around them (a fountain's court, a pond): nothing is scattered on that oval.</summary>
        static bool Covers(string type, out float rx, out float rz)
        {
            switch (type)
            {
                case "fountain_grand": rx = rz = 5.45f; return true;
                case "pond": rx = 5.75f; rz = 3.98f; return true;
                case "gazebo": rx = rz = 2.9f; return true;
                case "fountain": rx = rz = 1.45f; return true;
                case "rose_bed": rx = rz = 1.3f; return true;
                default: rx = rz = 0f; return false;
            }
        }

        static void BuildZones(WorldLayoutDef layout, GroundGrid grid, Transform zones, Scatter scatter)
        {
            // Surfaces: every zone only where it is the top one, merged into few slabs. Raised paving shows its edge.
            var rects = new List<int>();
            var wide = regionOn ? Prims.Empty(zones, "ZoneWide", Vector3.zero).transform : zones;
            iceGrid = grid;
            foreach (int i in regionZones)
            {
                var z = layout.zones[i];
                if (z.w <= 0 || z.d <= 0 || z.kind == "none" || !ZoneTouchesRegion(z)) continue;
                float top = TopOf(z.kind);
                var material = ZoneMaterial(z.kind);
                if (regionOn) grid.Rects(i, rects, regionX0, regionZ0, regionX1, regionZ1);
                else grid.Rects(i, rects);
                // The open sea is the slab the ground already has; the shallows are a film over it; a pier is a platform on piles.
                bool film = z.kind == "shallows", platform = z.kind == "deck";
                for (int r = 0; r + 3 < rects.Count && z.kind != "sea"; r += 4)
                    NoShadowCast(Prims.Cube(zones, z.kind, new Vector3(rects[r] + rects[r + 2] * 0.5f, film ? top - 0.002f : platform ? top - 0.06f : top * 0.5f, rects[r + 1] + rects[r + 3] * 0.5f),
                        new Vector3(rects[r + 2], film ? 0.004f : platform ? 0.12f : top, rects[r + 3]), material));
                ZoneMarkings(layout, wide, z, i);
                if (z.kind == "ice") IceShore(grid, zones, z);
            }
            Curbs(grid, zones);
            WaterEdges(layout, grid, zones, wide, scatter);
            if (regionOn) KeepInRegion(wide);
            if (GraphicsQuality.GroundScatter && Snowy) SnowScatter(layout, grid, scatter);
            else if (GraphicsQuality.GroundScatter)
            {
                EdgeTufts(layout, grid, scatter);
                LawnScatter(layout, grid, scatter);
            }
        }

        /// <summary>Paint and wear on top of a zone (computed from its full rectangle, as authored).</summary>
        static void ZoneMarkings(WorldLayoutDef layout, Transform zones, ZoneDef z, int index)
        {
            float cx = z.x + z.w * 0.5f, cz = z.z + z.d * 0.5f;
            bool alongX = z.w >= z.d;
            float len = alongX ? z.w : z.d, wid = alongX ? z.d : z.w;
            float markY = RoadTop + 0.004f;

            if (z.kind == "road" && wid >= 3f)
            {
                // Dashed center line, skipped over intersections and crosswalks.
                for (float s = 1.1f; s < len - 0.5f; s += 2.2f)
                {
                    float px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
                    if (Away(px, pz) || InsideOtherRoad(layout, z, px, pz)) continue;
                    if (alongX ? InsideOtherRoad(layout, z, px - 0.75f, pz) || InsideOtherRoad(layout, z, px + 0.75f, pz)
                               : InsideOtherRoad(layout, z, px, pz - 0.75f) || InsideOtherRoad(layout, z, px, pz + 0.75f)) continue;
                    NoShadowCast(Prims.Cube(zones, "lane", new Vector3(px, markY, pz), alongX ? new Vector3(1f, 0.006f, 0.12f) : new Vector3(0.12f, 0.006f, 1f), RoadMark));
                }
                // Wear: resurfaced patches (a tone lighter or darker) and manhole covers.
                var patchDark = MaterialCache.Get(MaterialCache.Shade(Road, 0.88f), SurfaceKind.Asphalt);
                var patchLight = MaterialCache.Get(MaterialCache.Shade(Road, 1.07f), SurfaceKind.Asphalt);
                int patches = Mathf.FloorToInt(len / 7f);
                for (int k = 0; k < patches; k++)
                {
                    float h1 = Prims.Hash(z.x + k * 3.7f, z.z + index, 21), h2 = Prims.Hash(z.x + k * 5.1f, z.z + index, 22), h3 = Prims.Hash(z.x + k * 1.3f, z.z + index, 23);
                    float s = (k + 0.2f + h1 * 0.6f) * len / patches, off = (h2 - 0.5f) * (wid - 1.6f);
                    float pl = 1.1f + h3 * 1.4f, pw = 0.7f + h1 * 0.8f;
                    float px = alongX ? z.x + s : cx + off, pz = alongX ? cz + off : z.z + s;
                    if (Away(px, pz) || InsideOtherRoad(layout, z, px, pz)) continue;
                    NoShadowCast(Prims.Cube(zones, "patch", new Vector3(px, RoadTop + 0.0015f, pz), alongX ? new Vector3(pl, 0.003f, pw) : new Vector3(pw, 0.003f, pl), h2 > 0.5f ? patchDark : patchLight));
                }
                int holes = Mathf.Max(1, Mathf.RoundToInt(len / 19f));
                for (int k = 0; k < holes; k++)
                {
                    float h1 = Prims.Hash(z.z + k * 2.9f, z.x + index, 31);
                    float s = (k + 0.3f + h1 * 0.4f) * len / holes, off = wid * 0.24f * (k % 2 == 0 ? 1f : -1f);
                    float px = alongX ? z.x + s : cx + off, pz = alongX ? cz + off : z.z + s;
                    if (Away(px, pz) || InsideOtherRoad(layout, z, px, pz)) continue;
                    NoShadowCast(Prims.Cylinder(zones, "manhole", new Vector3(px, RoadTop + 0.004f, pz), 0.74f, 0.008f, MetalDark, false, 16));
                    NoShadowCast(Prims.Cylinder(zones, "manholeLid", new Vector3(px, RoadTop + 0.006f, pz), 0.56f, 0.012f, Metal, false, 16));
                    NoShadowCast(Prims.Cube(zones, "manholeSlot", new Vector3(px, RoadTop + 0.0125f, pz), new Vector3(0.3f, 0.002f, 0.05f), MetalDark));
                }
            }
            else if (z.kind == "crosswalk")
            {
                int n = Mathf.Max(1, Mathf.FloorToInt(len / 0.8f));
                float step = len / n;
                for (int k = 0; k < n; k++)
                {
                    float s = (k + 0.5f) * step;
                    float px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
                    if (Away(px, pz)) continue;
                    NoShadowCast(Prims.Cube(zones, "stripe", new Vector3(px, markY, pz),
                        alongX ? new Vector3(step * 0.5f, 0.006f, wid - 0.2f) : new Vector3(wid - 0.2f, 0.006f, step * 0.5f), RoadMark));
                }
            }
            else if (z.kind == "parking")
            {
                // Stalls 2.5 m wide: against both long edges with a driving aisle between when the yard is wide enough,
                // otherwise one row. A wheel stop closes each stall.
                var stop = MaterialCache.Get(Curb, SurfaceKind.Concrete);
                bool twoRows = wid >= 11f;
                float depth = twoRows ? Mathf.Min(5f, wid * 0.36f) : wid - 0.3f;
                for (int row = 0; row < (twoRows ? 2 : 1); row++)
                {
                    float t0 = row == 0 ? (twoRows ? 0.15f : 0.15f) : wid - 0.15f - depth, t1 = t0 + depth;
                    float edge = row == 0 && twoRows ? t0 + 0.35f : t1 - 0.35f;
                    for (float s = 0f; s <= len + 0.01f; s += 2.5f)
                    {
                        float tm = (t0 + t1) * 0.5f;
                        float px = alongX ? z.x + s : z.x + tm, pz = alongX ? z.z + tm : z.z + s;
                        if (!Away(px, pz))
                            NoShadowCast(Prims.Cube(zones, "stall", new Vector3(px, markY, pz),
                                alongX ? new Vector3(0.1f, 0.006f, depth) : new Vector3(depth, 0.006f, 0.1f), RoadMark));
                        if (s + 2.5f > len + 0.01f) continue;
                        float mx = alongX ? z.x + s + 1.25f : z.x + edge, mz = alongX ? z.z + edge : z.z + s + 1.25f;
                        if (!Away(mx, mz))
                            Prims.RoundedCube(zones, "wheelStop", new Vector3(mx, RoadTop + 0.05f, mz), alongX ? new Vector3(1.5f, 0.1f, 0.17f) : new Vector3(0.17f, 0.1f, 1.5f), 0.035f, stop);
                    }
                }
                if (twoRows && len >= 12f)
                {
                    // Arrows down the aisle.
                    for (float s = 5f; s < len - 3f; s += 12f)
                    {
                        float px = alongX ? z.x + s : cx, pz = alongX ? cz : z.z + s;
                        if (Away(px, pz)) continue;
                        NoShadowCast(Prims.Cube(zones, "arrow", new Vector3(px, markY, pz), alongX ? new Vector3(1.6f, 0.006f, 0.14f) : new Vector3(0.14f, 0.006f, 1.6f), RoadMark));
                        var head = Prims.Cube(zones, "arrowHead", new Vector3(alongX ? px + 0.95f : px, markY, alongX ? pz : pz + 0.95f), new Vector3(0.5f, 0.006f, 0.5f), RoadMark);
                        head.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                        NoShadowCast(head);
                    }
                }
            }
            else if (z.kind == "runway" || z.kind == "taxiway" || z.kind == "apron") AirfieldMarkings(zones, z);
            else if (z.kind == "court") CourtMarkings(zones, z);
            else if (z.kind == "pool") PoolDetails(zones, z);
            else if (z.kind == "shallows") ShoreDetails(zones, z);
            else if (z.kind == "deck") DeckDetails(layout, zones, z);
            else if (z.kind == "crop" && !(climate=="farm" && z.w==40 && z.d==28)) FieldRows(zones, z, 1f, 0.36f, 0.24f, MaterialCache.Get(CropGreen, SurfaceKind.Grass), 0.5f);
            else if (z.kind == "wheat") FieldRows(zones, z, 1f, 0.72f, 0.42f, MaterialCache.Get(Wheat, SurfaceKind.Grass), 0.5f);
            else if (z.kind == "piste") PisteDetails(zones, z);
            else if (z.kind == "ice") IceDetails(zones, z, index);
            else if (z.kind == "track" && wid >= 3f)
            {
                // Two wheel ruts worn into the dirt.
                var rut = MaterialCache.Get(TrackRut, SurfaceKind.Dirt);
                for (int k = -1; k <= 1; k += 2)
                    for (float s0 = 0f; s0 < len; s0 += 7f)
                    {
                        float l = Mathf.Min(7f, len - s0), sm = s0 + l * 0.5f, off = k * 0.75f;
                        float px = alongX ? z.x + sm : cx + off, pz = alongX ? cz + off : z.z + sm;
                        if (Away(px, pz)) continue;
                        NoShadowCast(Prims.Cube(zones, "rut", new Vector3(px, RoadTop + 0.002f, pz), alongX ? new Vector3(l, 0.004f, 0.42f) : new Vector3(0.42f, 0.004f, l), rut));
                    }
            }
            else if (z.kind == "plaza" && z.w >= 3 && z.d >= 3)
            {
                // Stone border, and on larger squares an inner inlay with corner medallions.
                var stone = MaterialCache.Get(PlazaTrim, SurfaceKind.Stone);
                float y = PlazaTop + 0.004f;
                FrameStrips(zones, stone, z.x, z.z, z.w, z.d, 0.22f, y, 0.008f);
                if (z.w >= 8 && z.d >= 8)
                {
                    float inset = 1.5f;
                    FrameStrips(zones, stone, z.x + inset, z.z + inset, z.w - inset * 2f, z.d - inset * 2f, 0.12f, y, 0.008f);
                    for (int sx = 0; sx < 2; sx++)
                        for (int sz = 0; sz < 2; sz++)
                            NoShadowCast(Prims.Cylinder(zones, "medallion", new Vector3(z.x + inset + sx * (z.w - inset * 2f), y + 0.001f, z.z + inset + sz * (z.d - inset * 2f)), 0.62f, 0.01f, stone, 16));
                }
            }
        }

        /// <summary>
        /// Rows of a crop standing on a field, along its longer side: one long box per row, cut into pieces so every
        /// chunk keeps the part that lies on it. A headland is left clear at both ends.
        /// </summary>
        static void FieldRows(Transform zones, ZoneDef z, float spacing, float width, float height, Material crop, float headland)
        {
            bool alongX = z.w >= z.d;
            float len = (alongX ? z.w : z.d) - headland * 2f, wid = alongX ? z.d : z.w, y = SoftTop + 0.004f + height * 0.5f;
            const float piece = 7f;
            for (float t = spacing * 0.5f; t < wid - width * 0.4f; t += spacing)
                for (float s0 = 0f; s0 < len - 0.01f; s0 += piece)
                {
                    float l = Mathf.Min(piece, len - s0), sm = headland + s0 + l * 0.5f;
                    float px = alongX ? z.x + sm : z.x + t, pz = alongX ? z.z + t : z.z + sm;
                    if (Away(px, pz)) continue;
                    // Rows are not ruler-straight: each piece stands a little taller or shorter than the next.
                    float hk = 0.9f + 0.2f * Prims.Hash(px, pz, 131);
                    // A plain box: at this size a rounded edge is not seen, and a field is hundreds of rows.
                    NoShadowCast(Prims.Cube(zones, "row", new Vector3(px, SoftTop + 0.004f + height * hk * 0.5f, pz),
                        alongX ? new Vector3(l, height * hk, width) : new Vector3(width, height * hk, l), crop));
                }
        }

        /// <summary>The groomed slope: the combing left by the snow cat, running down the fall line (Z), and a berm of loose snow along both edges.</summary>
        static void PisteDetails(Transform zones, ZoneDef z)
        {
            var comb = MaterialCache.Get(Color.Lerp(Piste, SnowShade, 0.3f), SurfaceKind.Plaster);
            var track = MaterialCache.Get(Color.Lerp(Piste, SnowShade, 0.85f), SurfaceKind.Plaster);
            var berm = MaterialCache.Get(Snow, SurfaceKind.Snow);
            float y = SoftTop + 0.007f;
            const float piece = 7f;
            for (float t = 1.5f; t < z.w - 1f; t += 2.5f)
                for (float s0 = 0f; s0 < z.d - 0.01f; s0 += piece)
                {
                    float l = Mathf.Min(piece, z.d - s0), px = z.x + t, pz = z.z + s0 + l * 0.5f;
                    if (Away(px, pz)) continue;
                    NoShadowCast(Prims.Cube(zones, "comb", new Vector3(px, y, pz), new Vector3(1.1f, 0.004f, l), comb));
                }
            // The tracks of the skiers: pairs of thin lines that swing from side to side down the fall line.
            int runs = Mathf.Max(2, z.w / 7);
            for (int r = 0; r < runs; r++)
            {
                float lane = z.x + (r + 0.5f) * z.w / runs, swing = Mathf.Min(2.6f, z.w / runs * 0.36f), turn = 9f + 4f * Prims.Hash(z.x + r, z.z, 151);
                for (float s0 = 1f; s0 < z.d - turn; s0 += turn)
                {
                    int dir = Mathf.RoundToInt(s0 / turn) % 2 == 0 ? 1 : -1;
                    float pz = z.z + s0 + turn * 0.5f;
                    if (Away(lane, pz)) continue;
                    float yaw = Mathf.Atan2(dir * swing * 2f, turn) * Mathf.Rad2Deg, len = Mathf.Sqrt(turn * turn + swing * swing * 4f);
                    for (int ski = -1; ski <= 1; ski += 2)
                    {
                        var mark = Prims.Cube(zones, "skitrack", new Vector3(lane + ski * 0.16f, y + 0.003f, pz), new Vector3(0.07f, 0.004f, len), track);
                        mark.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
                        NoShadowCast(mark);
                    }
                }
            }
            for (int k = 0; k < 2; k++)
                for (float s0 = 0f; s0 < z.d - 0.01f; s0 += piece)
                {
                    float l = Mathf.Min(piece, z.d - s0), px = k == 0 ? z.x - 0.3f : z.x + z.w + 0.3f, pz = z.z + s0 + l * 0.5f;
                    if (Away(px, pz)) continue;
                    NoShadowCast(Prims.RoundedCube(zones, "berm", new Vector3(px, 0.1f, pz), new Vector3(1.3f, 0.34f, l), 0.16f, berm, 2));
                }
        }

        /// <summary>The frozen lake: the curved scratches skates leave on it and a bank of shovelled snow all round.</summary>
        static void IceDetails(Transform zones, ZoneDef z, int index)
        {
            var scratch = MaterialCache.Get(IceScratch);
            float y = SoftTop + 0.005f;
            int n = Mathf.Max(6, z.w * z.d / 22);
            var grid = iceGrid;
            for (int k = 0; k < n; k++)
            {
                float h1 = Prims.Hash(z.x + k * 1.7f, z.z, 141), h2 = Prims.Hash(z.x, z.z + k * 2.3f, 142), h3 = Prims.Hash(z.x + k, z.z + k, 143);
                float px = z.x + 1.5f + h1 * (z.w - 3f), pz = z.z + 1.5f + h2 * (z.d - 3f);
                if (Away(px, pz)) continue;
                // Skate marks stay on the ice: the shore bites into the rectangle.
                float len = 1.2f + h3 * 2.6f, a = h3 * Mathf.PI * 2f, ex = Mathf.Cos(a) * len * 0.5f, ez = -Mathf.Sin(a) * len * 0.5f;
                if (grid != null && (grid.Zone(Mathf.FloorToInt(px + ex), Mathf.FloorToInt(pz + ez)) != index || grid.Zone(Mathf.FloorToInt(px - ex), Mathf.FloorToInt(pz - ez)) != index)) continue;
                var mark = Prims.Cube(zones, "scratch", new Vector3(px, y, pz), new Vector3(len, 0.003f, 0.035f), scratch);
                mark.transform.localRotation = Quaternion.Euler(0f, h3 * 360f, 0f);
                NoShadowCast(mark);
            }
        }

        static GroundGrid iceGrid;

        /// <summary>The bank of snow round a frozen lake: an uneven drift on every cell of the shore, inside the chunk.</summary>
        static void IceShore(GroundGrid grid, Transform zones, ZoneDef z)
        {
            var bank = MaterialCache.Get(Snow, SurfaceKind.Snow);
            CellRange(true, z.x, z.x + z.w, out int x0, out int x1);
            CellRange(false, z.z, z.z + z.d, out int z0, out int z1);
            for (int cz = z0; cz < z1; cz++)
                for (int cx = x0; cx < x1; cx++)
                {
                    if (grid.Kind(cx, cz) != "ice") continue;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = dir == 2 ? -1 : dir == 3 ? 1 : 0, nz = dir == 0 ? -1 : dir == 1 ? 1 : 0;
                        if (grid.Kind(cx + nx, cz + nz) == "ice") continue;
                        bool alongX = nz != 0;
                        float h = Prims.Hash(cx * 2.3f + dir, cz * 1.9f, 145), g = Prims.Hash(cx * 1.3f, cz * 2.7f + dir, 146);
                        // A few sizes only, so the drifts share their meshes.
                        h = Mathf.Floor(h * 4f) / 4f; g = Mathf.Floor(g * 3f) / 3f;
                        float wide = 0.95f + h * 0.7f, tall = 0.2f + g * 0.22f, along = 1.25f + g * 0.3f;
                        var p = new Vector3(cx + 0.5f + nx * (0.5f + wide * 0.22f), tall * 0.5f - 0.06f, cz + 0.5f + nz * (0.5f + wide * 0.22f));
                        // Soft drifts on strong phones; a chamfered block (a fifth of the triangles) on the others.
                        bool soft = GraphicsQuality.PropDetail == 0;
                        NoShadowCast(Prims.RoundedCube(zones, "bank", p, alongX ? new Vector3(along, tall, wide) : new Vector3(wide, tall, along), soft ? Mathf.Min(0.14f, tall * 0.45f) : 0.06f, bank, soft ? 2 : 1));
                    }
                }
        }

        /// <summary>
        /// What stands beyond the edge of a small town, north and east of it where the camera looks: the mountain behind
        /// the town in the snow (the slope the lift climbs, its firs and three peaks), the low hills around the town in
        /// the country. Built once with the world: a handful of large, plain shapes.
        /// </summary>
        static void Backdrop(WorldView view, WorldLayoutDef layout, WorldResources resources)
        {
            if (climate != "snow" && climate != "farm") return;
            var root = Prims.Empty(view.staticRoot, "Backdrop", Vector3.zero).transform;
            float w = layout.width, d = layout.depth, m = GroundMargin;
            if (climate == "snow")
            {
                var snow = MaterialCache.Get(Snow, SurfaceKind.Snow);
                var shade = MaterialCache.Get(SnowShade, SurfaceKind.Plaster);
                // The mountainside: a ramp rising north from just beyond the map, the full width of the town.
                const float rise = 24f, run = 70f;
                float tilt = Mathf.Atan2(rise, run) * Mathf.Rad2Deg, ramp = Mathf.Sqrt(rise * rise + run * run), z0 = d + 4f;
                var slope = Prims.Cube(root, "Mountainside", new Vector3(w * 0.5f, rise * 0.5f - 0.3f, z0 + run * 0.5f), new Vector3(w + m * 2f + 80f, 0.6f, ramp), shade);
                slope.transform.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
                NoShadowCast(slope);
                // The ski run goes on up it, where the slope zone leaves the map.
                foreach (var zone in layout.zones)
                {
                    if (zone.kind != "piste" || zone.z + zone.d < layout.depth) continue;
                    var run2 = Prims.Cube(root, "RunAbove", new Vector3(zone.x + zone.w * 0.5f, rise * 0.5f - 0.24f, z0 + run * 0.5f), new Vector3(zone.w, 0.6f, ramp), snow);
                    run2.transform.localRotation = Quaternion.Euler(-tilt, 0f, 0f);
                    NoShadowCast(run2);
                    var flat = Prims.Cube(root, "RunFoot", new Vector3(zone.x + zone.w * 0.5f, 0.02f, d + 2f), new Vector3(zone.w, 0.04f, 4.2f), snow);
                    NoShadowCast(flat);
                }
                // Firs on the mountainside, thinning with height; none on the run.
                var fir = MaterialCache.Get(MaterialCache.Hex("#2F6B52"));
                var firSnow = MaterialCache.Get(Snow);
                for (float fz = 3f; fz < run - 4f; fz += 5.5f)
                    for (float fx = -m; fx < w + m; fx += 6f)
                    {
                        float h1 = Prims.Hash(fx, fz, 151), h2 = Prims.Hash(fx, fz, 152), h3 = Prims.Hash(fx, fz, 153);
                        if (h1 > 0.72f - fz / run * 0.35f) continue;
                        float px = fx + h2 * 5f, pz = z0 + fz + h3 * 4.5f, py = (pz - z0) / run * rise;
                        bool onRun = false;
                        foreach (var zone in layout.zones)
                            if (zone.kind == "piste" && zone.z + zone.d >= layout.depth && px > zone.x - 2.5f && px < zone.x + zone.w + 2.5f) { onRun = true; break; }
                        if (onRun) continue;
                        float size = 0.9f + h2 * 0.7f;
                        var tree = Prims.MeshObject(root, "fir", Prims.ConeMesh(7), fir, new Vector3(px, py + 0.4f, pz), Quaternion.identity, new Vector3(3.2f * size, 6.4f * size, 3.2f * size));
                        NoShadowCast(tree);
                        NoShadowCast(Prims.MeshObject(root, "firSnow", Prims.ConeMesh(7), firSnow, new Vector3(px, py + 0.4f + 2.9f * size, pz), Quaternion.identity, new Vector3(2.0f * size, 3.7f * size, 2.0f * size)));
                    }
                // Three peaks behind the ridge: rock with snow on the upper half.
                var rock = MaterialCache.Get(MountainRock, SurfaceKind.Stone);
                var far = MaterialCache.Get(MountainFar);
                float[] peakX = { 0.16f, 0.52f, 0.86f }, peakH = { 62f, 84f, 56f }, peakR = { 70f, 86f, 64f };
                for (int k = 0; k < 3; k++)
                {
                    var at = new Vector3(w * peakX[k], rise - 6f, z0 + run + 34f + k % 2 * 14f);
                    NoShadowCast(Prims.MeshObject(root, "peak", Prims.ConeMesh(9), rock, at, Quaternion.Euler(0f, k * 23f, 0f), new Vector3(peakR[k] * 2f, peakH[k], peakR[k] * 1.6f)));
                    NoShadowCast(Prims.MeshObject(root, "peakSnow", Prims.ConeMesh(9), snow, at + Vector3.up * (peakH[k] * 0.46f), Quaternion.Euler(0f, k * 23f, 0f),
                        new Vector3(peakR[k] * 1.14f, peakH[k] * 0.55f, peakR[k] * 0.92f)));
                    NoShadowCast(Prims.MeshObject(root, "shoulder", Prims.ConeMesh(8), far, at + new Vector3(peakR[k] * 0.9f, -4f, 18f), Quaternion.Euler(0f, k * 51f, 0f),
                        new Vector3(peakR[k] * 1.5f, peakH[k] * 0.62f, peakR[k] * 1.3f)));
                }
                // The valley goes on to the east: lower white ridges beyond that edge.
                for (int k = 0; k < 4; k++)
                {
                    float h1 = Prims.Hash(k * 3.1f, 7f, 154);
                    var at = new Vector3(w + m + 46f + k % 2 * 20f, -3f, d * (0.1f + k * 0.27f));
                    NoShadowCast(Prims.MeshObject(root, "ridge", Prims.ConeMesh(8), k % 2 == 0 ? shade : far, at, Quaternion.Euler(0f, k * 37f, 0f), new Vector3(90f + h1 * 30f, 30f + h1 * 22f, 110f)));
                }
            }
            else
            {
                // Low green hills north and east, with a few woods on them and fields laid over the nearer ones.
                var near = MaterialCache.Get(HillGreen, SurfaceKind.Grass);
                var far = MaterialCache.Get(HillFar);
                var wood = MaterialCache.Get(MaterialCache.Hex("#4E9462"));
                var wheat = MaterialCache.Get(Wheat);
                for (int k = 0; k < 9; k++)
                {
                    bool north = k < 5;
                    float h1 = Prims.Hash(k * 2.3f, 3f, 161), h2 = Prims.Hash(k * 1.1f, 9f, 162);
                    float t = north ? (k + 0.3f + h1 * 0.4f) / 5f : (k - 5 + 0.3f + h1 * 0.4f) / 4f;
                    var at = north ? new Vector3(w * (t * 1.3f - 0.1f), -2f, d + m + 34f + h2 * 30f) : new Vector3(w + m + 36f + h2 * 30f, -2f, d * t);
                    var size = new Vector3(110f + h1 * 60f, 22f + h2 * 20f, 90f + h2 * 50f);
                    NoShadowCast(Prims.MeshObject(root, "hill", Prims.SphereMesh, k % 3 == 2 ? far : near, at, Quaternion.identity, size));
                    // A wood on the crest and a field on the near flank.
                    for (int j = 0; j < 5; j++)
                    {
                        float a = j * 1.3f + h1 * 6f;
                        var tp = at + new Vector3(Mathf.Cos(a) * size.x * 0.16f, size.y * 0.47f, Mathf.Sin(a) * size.z * 0.14f);
                        NoShadowCast(Prims.MeshObject(root, "wood", Prims.SphereMesh, wood, tp, Quaternion.identity, new Vector3(9f + j, 7f, 9f)));
                    }
                    if (k % 2 == 0)
                    {
                        NoShadowCast(Prims.MeshObject(root, "field", Prims.SphereMesh, wheat, at + new Vector3(north ? -size.x * 0.1f : -size.x * 0.2f, size.y * 0.02f, north ? -size.z * 0.14f : 0f),
                            Quaternion.identity, new Vector3(size.x * 0.5f, size.y * 1.004f, size.z * 0.5f)));
                    }
                }
            }
            if (CombineStatic)
            {
                var combiner = new MeshCombiner(resources.atlas, view.stats);
                combiner.Collect(root);
                combiner.Build(root, "Backdrop", 0f, true);
                resources.atlas.Apply();
            }
        }

        /// <summary>
        /// A painted rectangle on the ground, given along (s) and across (t) a zone. Long strokes are cut into pieces so
        /// every chunk keeps the part that lies on it.
        /// </summary>
        static void Paint(Transform zones, ZoneDef z, float s0, float t0, float s1, float t1, Color color, float lift = 0.004f)
        {
            bool alongX = z.w >= z.d;
            float len = s1 - s0;
            int parts = Mathf.Max(1, Mathf.CeilToInt(len / 6f));
            for (int k = 0; k < parts; k++)
            {
                float a = s0 + len * k / parts, b = s0 + len * (k + 1) / parts;
                float px = alongX ? z.x + (a + b) * 0.5f : z.x + (t0 + t1) * 0.5f, pz = alongX ? z.z + (t0 + t1) * 0.5f : z.z + (a + b) * 0.5f;
                if (Away(px, pz)) continue;
                NoShadowCast(Prims.Cube(zones, "paint", new Vector3(px, RoadTop + lift, pz),
                    alongX ? new Vector3(b - a, 0.006f, t1 - t0) : new Vector3(t1 - t0, 0.006f, b - a), color));
            }
        }

        /// <summary>Runway, taxiway and apron paint: thresholds, centre lines, touchdown marks, numbers, edge lights and slab joints.</summary>
        static void AirfieldMarkings(Transform zones, ZoneDef z)
        {
            bool alongX = z.w >= z.d;
            float len = alongX ? z.w : z.d, wid = alongX ? z.d : z.w, mid = wid * 0.5f;
            Vector3 At(float s, float t, float y) => alongX ? new Vector3(z.x + s, y, z.z + t) : new Vector3(z.x + t, y, z.z + s);
            if (z.kind == "runway")
            {
                if (len < 60f || wid < 8f) return;
                Color white = RoadMark, rubber = MaterialCache.Shade(Runway, 0.74f);
                // Tyre rubber where the aircraft touch down, under the paint.
                for (int end = 0; end < 2; end++)
                    for (int k = 0; k < 6; k++)
                    {
                        float h = Prims.Hash(z.x + k * 3.1f, z.z + end * 7f, 41), off = (k % 2 == 0 ? -1f : 1f) * (1.2f + h * 2.4f), s0 = 24f + h * 14f, l = 16f + h * 18f;
                        if (end == 1) s0 = len - s0 - l;
                        Paint(zones, z, s0, mid + off - 0.5f, s0 + l, mid + off + 0.5f, rubber, 0.0015f);
                    }
                Paint(zones, z, 0f, 0.7f, len, 1.05f, white);
                Paint(zones, z, 0f, wid - 1.05f, len, wid - 0.7f, white);
                for (float s = 22f; s + 8f < len - 22f; s += 14f) Paint(zones, z, s, mid - 0.22f, s + 8f, mid + 0.22f, white);
                int bars = Mathf.Max(2, Mathf.FloorToInt((wid - 4f) / 1.3f) / 2);
                for (int end = 0; end < 2; end++)
                {
                    float dir = end == 0 ? 1f : -1f, o = end == 0 ? 0f : len;
                    float S(float s) => o + dir * s;
                    void Bar(float sa, float sb, float ta, float tb) => Paint(zones, z, Mathf.Min(S(sa), S(sb)), ta, Mathf.Max(S(sa), S(sb)), tb, white);
                    // Threshold: a bar across and the "piano keys".
                    Bar(2.2f, 2.9f, 1.4f, wid - 1.4f);
                    for (int k = 0; k < bars; k++)
                    {
                        float t = 1.0f + k * 1.3f;
                        Bar(4f, 11f, mid + t, mid + t + 0.7f);
                        Bar(4f, 11f, mid - t - 0.7f, mid - t);
                    }
                    // Touchdown zone bars and the aiming point blocks.
                    for (int row = 0; row < 3; row++)
                        for (int k = 0; k < 3 - row; k++)
                        {
                            float t = 2.2f + k * 0.95f;
                            Bar(26f + row * 14f, 31f + row * 14f, mid + t, mid + t + 0.5f);
                            Bar(26f + row * 14f, 31f + row * 14f, mid - t - 0.5f, mid - t);
                        }
                    Bar(72f, 82f, mid + 2.4f, mid + 4.0f);
                    Bar(72f, 82f, mid - 4.0f, mid - 2.4f);
                    // Designation number, read on approach.
                    var at = At(S(16f), mid, RoadTop + 0.012f);
                    if (!Away(at.x, at.z))
                    {
                        float yaw = alongX ? (end == 0 ? 90f : -90f) : (end == 0 ? 0f : 180f);
                        string number = alongX ? (end == 0 ? "09" : "27") : (end == 0 ? "36" : "18");
                        Prims.Text(zones, "RunwayNumber", number, at, Quaternion.Euler(90f, yaw, 0f), 5.2f, white);
                    }
                }
                // Edge lights.
                for (float s = 5f; s < len; s += 10f)
                    for (int side = 0; side < 2; side++)
                    {
                        var p = At(s, side == 0 ? 0.3f : wid - 0.3f, RoadTop + 0.05f);
                        if (Away(p.x, p.z)) continue;
                        NoShadowCast(Prims.Cylinder(zones, "edgeLight", p, 0.26f, 0.1f, s < 30f || s > len - 30f ? Accents[0] : LampGlow, false, 8));
                    }
            }
            else if (z.kind == "taxiway")
            {
                Paint(zones, z, 0f, mid - 0.13f, len, mid + 0.13f, TaxiYellow);
                if (wid >= 6f)
                {
                    Paint(zones, z, 0f, 0.45f, len, 0.57f, TaxiYellow);
                    Paint(zones, z, 0f, wid - 0.57f, len, wid - 0.45f, TaxiYellow);
                }
                for (float s = 4f; s < len; s += 9f)
                    for (int side = 0; side < 2; side++)
                    {
                        var p = At(s, side == 0 ? 0.18f : wid - 0.18f, RoadTop + 0.04f);
                        if (Away(p.x, p.z)) continue;
                        NoShadowCast(Prims.Cylinder(zones, "taxiLight", p, 0.2f, 0.08f, Accents[5 % Accents.Length], false, 8));
                    }
            }
            else
            {
                // Apron: faint slab joints, the service road along the terminal side and the red clearance line.
                Color joint = MaterialCache.Shade(Apron, 0.9f);
                for (float s = 9f; s < len - 1f; s += 9f) Paint(zones, z, s - 0.04f, 0f, s + 0.04f, wid, joint, 0.001f);
                for (float t = 9f; t < wid - 1f; t += 9f) Paint(zones, z, 0f, t - 0.04f, len, t + 0.04f, joint, 0.001f);
                if (wid >= 14f && len >= 30f)
                {
                    Paint(zones, z, 1f, 0.9f, len - 1f, 1.05f, RoadMark);
                    for (float s = 2f; s + 2f < len - 1f; s += 4.5f) Paint(zones, z, s, 4.7f, s + 2f, 4.85f, RoadMark);
                    Paint(zones, z, 1f, wid - 1.2f, len - 1f, wid - 1.0f, TaxiYellow);
                }
            }
        }

        /// <summary>Four thin strips along the inside of a rectangle.</summary>
        static void FrameStrips(Transform parent, Material material, float x, float z, float w, float d, float t, float y, float thickness)
        {
            float cx = x + w * 0.5f, cz = z + d * 0.5f;
            NoShadowCast(Prims.Cube(parent, "trim", new Vector3(cx, y, z + t * 0.5f), new Vector3(w, thickness, t), material));
            NoShadowCast(Prims.Cube(parent, "trim", new Vector3(cx, y, z + d - t * 0.5f), new Vector3(w, thickness, t), material));
            NoShadowCast(Prims.Cube(parent, "trim", new Vector3(x + t * 0.5f, y, cz), new Vector3(t, thickness, d - t * 2f), material));
            NoShadowCast(Prims.Cube(parent, "trim", new Vector3(x + w - t * 0.5f, y, cz), new Vector3(t, thickness, d - t * 2f), material));
        }

        /// <summary>Painted lines of a sports court: boundary, centre line and circle, and a key with a free-throw circle at each end.</summary>
        static void CourtMarkings(Transform parent, ZoneDef z)
        {
            var paint = MaterialCache.Get(RoadMark);
            var band = MaterialCache.Get(CourtBand, SurfaceKind.Concrete);
            float y = SoftTop + 0.012f, t = 0.08f, inset = 0.45f;
            bool alongZ = z.d >= z.w;
            float x0 = z.x + inset, z0 = z.z + inset, w = z.w - inset * 2f, d = z.d - inset * 2f;
            // A darker run-off band around the playing area.
            NoShadowCast(Prims.Cube(parent, "runoff", new Vector3(z.x + z.w * 0.5f, y - 0.004f, z.z + z.d * 0.5f), new Vector3(z.w, 0.006f, z.d), band));
            NoShadowCast(Prims.Cube(parent, "field", new Vector3(x0 + w * 0.5f, y + 0.0005f, z0 + d * 0.5f), new Vector3(w, 0.006f, d), MaterialCache.Get(CourtGreen, SurfaceKind.Concrete)));
            FrameStrips(parent, paint, x0, z0, w, d, t, y + 0.004f, 0.004f);
            float cx = x0 + w * 0.5f, cz = z0 + d * 0.5f;
            NoShadowCast(Prims.Cube(parent, "midline", new Vector3(cx, y + 0.004f, cz), alongZ ? new Vector3(w, 0.004f, t) : new Vector3(t, 0.004f, d), paint));
            Ring(parent, new Vector3(cx, y + 0.003f, cz), Mathf.Min(w, d) * 0.15f, t, paint);
            float across = alongZ ? w : d, len = alongZ ? d : w;
            float keyW = Mathf.Min(3.6f, across * 0.45f), keyL = Mathf.Min(4.6f, len * 0.2f);
            for (int end = -1; end <= 1; end += 2)
            {
                float e = (alongZ ? cz : cx) + end * (len * 0.5f - keyL * 0.5f);
                var kc = alongZ ? new Vector3(cx, 0f, e) : new Vector3(e, 0f, cz);
                FrameStrips(parent, paint, kc.x - (alongZ ? keyW : keyL) * 0.5f, kc.z - (alongZ ? keyL : keyW) * 0.5f, alongZ ? keyW : keyL, alongZ ? keyL : keyW, t, y + 0.005f, 0.004f);
                float f = (alongZ ? cz : cx) + end * (len * 0.5f - keyL);
                Ring(parent, alongZ ? new Vector3(cx, y + 0.003f, f) : new Vector3(f, y + 0.003f, cz), keyW * 0.3f, t, paint);
            }
        }

        /// <summary>A painted circle drawn as short straight strokes.</summary>
        static void Ring(Transform parent, Vector3 center, float radius, float t, Material paint)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(radius * 9f), 12, 28);
            float seg = 2f * Mathf.PI * radius / n + 0.02f;
            for (int k = 0; k < n; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / n;
                var go = Prims.Cube(parent, "arc", center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius), new Vector3(seg, 0.004f, t), paint);
                go.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f);
                NoShadowCast(go);
            }
        }

        /// <summary>Swimming pool: tiled floor seen through the water, lane ropes, a ladder and steps.</summary>
        /// <summary>
        /// Where the sea meets the land (the north edge of the shallows): the wet sand sloping into the water, the line of
        /// foam where it goes under and a second, broken line of a wave coming in. Cut into pieces, one per stretch.
        /// </summary>
        static void ShoreDetails(Transform parent, ZoneDef z)
        {
            if (z.w < 4 || z.d < 3) return;
            float shore = z.z + z.d;
            var wet = MaterialCache.Get(SandWet, SurfaceKind.Dirt);
            var foam = MaterialCache.Get(Foam);
            const float step = 6f, slope = 5.1f, half = 2.1f;
            float rise = half * Mathf.Sin(slope * Mathf.Deg2Rad);
            float cy = SoftTop - rise - 0.03f;                       // the top of the slope meets the dry sand at its north edge
            for (float s = 0f; s < z.w; s += step)
            {
                float len = Mathf.Min(step, z.w - s), px = z.x + s + len * 0.5f;
                if (Away(px, shore)) continue;
                var ramp = Prims.Cube(parent, "wetSand", new Vector3(px, cy, shore - 0.5f), new Vector3(len, 0.06f, half * 2f), wet);
                ramp.transform.localRotation = Quaternion.Euler(-slope, 0f, 0f);
                NoShadowCast(ramp);
                float h1 = Prims.Hash(px, shore, 411), h2 = Prims.Hash(px * 1.7f, shore, 412);
                float line = shore - 0.5f - (SoftTop - SeaLevel) / Mathf.Tan(slope * Mathf.Deg2Rad) + half * Mathf.Cos(slope * Mathf.Deg2Rad);   // where the slope goes under
                NoShadowCast(Prims.Cube(parent, "foam", new Vector3(px, SeaLevel + 0.012f, line + (h1 - 0.5f) * 0.3f), new Vector3(len, 0.01f, 0.32f + h2 * 0.2f), foam));
                if (h1 > 0.25f)
                    NoShadowCast(Prims.Cube(parent, "wave", new Vector3(px + (h2 - 0.5f) * 1.5f, SeaLevel + 0.01f, line - 1.4f - h2 * 1.2f), new Vector3(len * (0.45f + h1 * 0.4f), 0.008f, 0.16f), foam));
                if (h2 > 0.55f && z.d > 5)
                    NoShadowCast(Prims.Cube(parent, "wave", new Vector3(px + (h1 - 0.5f) * 2f, SeaLevel + 0.01f, line - 3.6f - h1), new Vector3(len * (0.3f + h2 * 0.3f), 0.008f, 0.12f), foam));
            }
        }

        /// <summary>A pier or boardwalk: darker beams along its edges and, over the water, piles with rope between them.</summary>
        static void DeckDetails(WorldLayoutDef layout, Transform parent, ZoneDef z)
        {
            var beam = MaterialCache.Get(MaterialCache.Shade(DeckWood, 0.72f), SurfaceKind.Wood);
            var pile = MaterialCache.Get(MaterialCache.Shade(DeckWood, 0.6f), SurfaceKind.Wood);
            var rope = MaterialCache.Get(MaterialCache.Hex("#E8DCC0"));
            bool alongX = z.w >= z.d;
            float len = alongX ? z.w : z.d, wid = alongX ? z.d : z.w;
            for (int side = 0; side < 2; side++)
            {
                float t = side == 0 ? 0.08f : wid - 0.08f;
                for (float s = 0f; s < len; s += 3f)
                {
                    float seg = Mathf.Min(3f, len - s);
                    float px = alongX ? z.x + s + seg * 0.5f : z.x + t, pz = alongX ? z.z + t : z.z + s + seg * 0.5f;
                    if (Away(px, pz)) continue;
                    // Where another stretch of deck goes on beyond this edge there is neither beam nor pile.
                    float ox = alongX ? px : px + (side == 0 ? -0.6f : 0.6f), oz = alongX ? pz + (side == 0 ? -0.6f : 0.6f) : pz;
                    if (OnDeck(layout, z, ox, oz)) continue;
                    Prims.Cube(parent, "deckBeam", new Vector3(px, DeckTop - 0.05f, pz), alongX ? new Vector3(seg, 0.16f, 0.16f) : new Vector3(0.16f, 0.16f, seg), beam);
                    if (pz > layout.seaDepth + 1f) continue;            // on the sand a boardwalk lies on the ground
                    float ex = alongX ? z.x + s + 0.2f : px, ez = alongX ? pz : z.z + s + 0.2f;
                    Prims.Cylinder(parent, "pile", new Vector3(ex, 0f, ez), 0.24f, 1.5f, pile, 8);
                    Prims.Cube(parent, "rope", new Vector3(px, 0.62f, pz), alongX ? new Vector3(seg, 0.035f, 0.035f) : new Vector3(0.035f, 0.035f, seg), rope);
                }
            }
        }

        static bool OnDeck(WorldLayoutDef layout, ZoneDef self, float x, float z)
        {
            foreach (var o in layout.zones)
                if (o != self && o.kind == "deck" && x >= o.x && x < o.x + o.w && z >= o.z && z < o.z + o.d) return true;
            return false;
        }

        static void PoolDetails(Transform parent, ZoneDef z)
        {
            bool alongX = z.w >= z.d;
            float len = alongX ? z.w : z.d, wid = alongX ? z.d : z.w;
            var tile = MaterialCache.Get(PoolTile, SurfaceKind.FloorTiles);
            NoShadowCast(Prims.Cube(parent, "poolFloor", new Vector3(z.x + z.w * 0.5f, 0.004f, z.z + z.d * 0.5f), new Vector3(z.w - 0.1f, 0.006f, z.d - 0.1f), tile));
            var rope = MaterialCache.Hex("#F2F2EE");
            var ropeRed = MaterialCache.Hex("#E0533D");
            int lanes = Mathf.Max(2, Mathf.RoundToInt(wid / 1.6f));
            for (int k = 1; k < lanes; k++)
            {
                float o = k * wid / lanes;
                for (float s = 0.2f; s < len - 0.2f; s += 0.45f)
                {
                    var c = alongX ? new Vector3(z.x + s + 0.15f, 0.03f, z.z + o) : new Vector3(z.x + o, 0.03f, z.z + s + 0.15f);
                    bool red = s < 1.5f || s > len - 1.7f;
                    NoShadowCast(Prims.Bead(parent, "float", c, new Vector3(0.12f, 0.07f, 0.12f), red ? ropeRed : rope));
                }
                // Lane line on the floor.
                NoShadowCast(Prims.Cube(parent, "laneLine", alongX ? new Vector3(z.x + len * 0.5f, 0.008f, z.z + o - wid / lanes * 0.5f) : new Vector3(z.x + o - wid / lanes * 0.5f, 0.008f, z.z + len * 0.5f),
                    alongX ? new Vector3(len - 1.6f, 0.003f, 0.14f) : new Vector3(0.14f, 0.003f, len - 1.6f), MaterialCache.Get(MaterialCache.Hex("#1F5F80"))));
            }
            // Ladder at the far corner: two bent rails into the water.
            float lx = alongX ? z.x + z.w - 0.6f : z.x + 0.6f, lz = alongX ? z.z + z.d - 0.25f : z.z + z.d - 0.25f;
            for (int k = -1; k <= 1; k += 2)
            {
                var p = alongX ? new Vector3(lx + k * 0.25f, 0f, lz) : new Vector3(lx + k * 0.25f, 0f, lz);
                Prims.Cylinder(parent, "rail", p + new Vector3(0f, 0.45f, 0.15f), 0.05f, 0.9f, Steel, false, 8);
                Prims.Cylinder(parent, "railTop", p + new Vector3(0f, 0.9f, 0.05f), 0.05f, 0.22f, Steel, false, 8).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            }
        }

        static bool DeepWater(GroundGrid grid, int x, int z)
        {
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                    if (grid.Kind(x + dx, z + dz) != "water") return false;
            return true;
        }

        /// <summary>Stone rims around ponds (with reeds and lily pads) and white coping around pools.</summary>
        static void WaterEdges(WorldLayoutDef layout, GroundGrid grid, Transform parent, Transform wide, Scatter scatter)
        {
            var reed = Prims.ConeMesh(3);
            var pad = Prims.CylinderMesh(8);
            var reedGreen = MaterialCache.Get(MaterialCache.Hex("#5E9A4E"));
            var reedTip = MaterialCache.Get(MaterialCache.Hex("#7A5A3E"));
            var padGreen = MaterialCache.Get(MaterialCache.Hex("#4F9A5A"));
            var lily = MaterialCache.Get(MaterialCache.Hex("#F7C6D9"));
            // Plain colour: the deep water is laid in rows that follow the shore, and a sheen per row would show as stripes.
            var deep = MaterialCache.Get(PondDeep);
            foreach (int zoneIndex in regionZones)
            {
                var z = layout.zones[zoneIndex];
                if (z.kind != "water" && z.kind != "pool") continue;
                if (!ZoneTouchesRegion(z)) continue;
                bool pool = z.kind == "pool";
                var stone = pool ? MaterialCache.Get(Coping, SurfaceKind.Stone) : MaterialCache.Get(RimStone, SurfaceKind.Stone);
                CellRange(true, z.x, z.x + z.w, out int wx0, out int wx1);
                CellRange(false, z.z, z.z + z.d, out int wz0, out int wz1);
                // The deep water follows the shore: per row, the run of cells with water all round them.
                for (int cz = wz0; cz < wz1 && !pool; cz++)
                    for (int cx = wx0; cx < wx1; cx++)
                    {
                        if (!DeepWater(grid, cx, cz)) continue;
                        int from = cx;
                        while (cx + 1 < wx1 && DeepWater(grid, cx + 1, cz)) cx++;
                        NoShadowCast(Prims.Cube(parent, "deep", new Vector3((from + cx + 1) * 0.5f, 0.014f, cz + 0.5f), new Vector3(cx + 1 - from, 0.004f, 1f), deep));
                    }
                for (int cz = wz0; cz < wz1; cz++)
                    for (int cx = wx0; cx < wx1; cx++)
                    {
                        if (!grid.IsWater(cx, cz)) continue;
                        for (int dir = 0; dir < 4; dir++)
                        {
                            int nx = dir == 2 ? -1 : dir == 3 ? 1 : 0, nz = dir == 0 ? -1 : dir == 1 ? 1 : 0;
                            if (grid.IsWater(cx + nx, cz + nz)) continue;
                            bool alongX = nz != 0;
                            float ex = cx + 0.5f + nx * 0.42f, ez = cz + 0.5f + nz * 0.42f;
                            if (pool)
                                Prims.RoundedCube(parent, "coping", new Vector3(ex, 0.07f, ez), alongX ? new Vector3(1.02f, 0.1f, 0.34f) : new Vector3(0.34f, 0.1f, 1.02f), 0.025f, stone);
                            else
                            {
                                // Two irregular stones per cell edge.
                                for (int k = 0; k < 2; k++)
                                {
                                    float h = Prims.Hash(cx * 3.1f + k, cz * 1.7f + dir, 131);
                                    float off = (k - 0.5f) * 0.5f;
                                    var p = new Vector3(ex + (alongX ? off : 0f), 0.05f + h * 0.03f, ez + (alongX ? 0f : off));
                                    Prims.RoundedCube(parent, "rim", p, alongX ? new Vector3(0.5f, 0.12f + h * 0.06f, 0.3f + h * 0.1f) : new Vector3(0.3f + h * 0.1f, 0.12f + h * 0.06f, 0.5f), 0.05f, stone);
                                }
                                float hr = Prims.Hash(cx, cz + dir * 7f, 133);
                                if (hr < 0.3f)
                                {
                                    // A clump of reeds standing in the shallows.
                                    for (int k = 0; k < 5; k++)
                                    {
                                        float a = k * 1.3f + hr * 9f, r = 0.06f + k * 0.03f;
                                        var foot = new Vector3(cx + 0.5f + nx * 0.25f + Mathf.Cos(a) * r, 0.01f, cz + 0.5f + nz * 0.25f + Mathf.Sin(a) * r);
                                        float hh = 0.55f + Prims.Hash(a, r, 135) * 0.45f;
                                        scatter.Put(reed, reedGreen, foot, Quaternion.Euler((k - 2) * 5f, a * 40f, 0f), new Vector3(0.05f, hh, 0.05f));
                                        if (k % 2 == 0) scatter.Put(pad, reedTip, foot + new Vector3(0f, hh * 0.8f, 0f), Quaternion.identity, new Vector3(0.035f, 0.12f, 0.035f));
                                    }
                                }
                            }
                        }
                        if (!pool && Prims.Hash(cx, cz, 137) < 0.22f)
                        {
                            float h = Prims.Hash(cx, cz, 139);
                            var c = new Vector3(cx + 0.2f + h * 0.6f, 0.02f, cz + 0.2f + Prims.Hash(cz, cx, 141) * 0.6f);
                            scatter.Put(pad, padGreen, c, Quaternion.Euler(0f, h * 360f, 0f), new Vector3(0.36f + h * 0.14f, 0.008f, 0.33f + h * 0.12f));
                            if (h < 0.4f) scatter.Put(pad, lily, c + new Vector3(0.04f, 0.02f, 0f), Quaternion.identity, new Vector3(0.1f, 0.04f, 0.1f));
                        }
                    }
            }
        }

        /// <summary>
        /// Curb stones wherever raised paving meets a road: a rounded stone 0.16 m proud of the paving edge, a darker
        /// gutter strip on the road beside it, storm drains every few meters and a quarter-round at convex corners.
        /// </summary>
        static void Curbs(GroundGrid grid, Transform zones)
        {
            var stone = MaterialCache.Get(Curb, SurfaceKind.Concrete);
            var gutter = MaterialCache.Get(MaterialCache.Shade(Road, 0.80f), SurfaceKind.Asphalt);
            const float cw = 0.16f;
            // dir: 0 = road to the south (-z), 1 = north, 2 = west (-x), 3 = east.
            for (int dir = 0; dir < 4; dir++)
            {
                bool alongX = dir < 2;
                int nx = dir == 2 ? -1 : dir == 3 ? 1 : 0, nz = dir == 0 ? -1 : dir == 1 ? 1 : 0;
                int lines = alongX ? grid.depth : grid.width, cells = alongX ? grid.width : grid.depth;
                CellRange(!alongX, 0, lines, out int line0, out int line1);
                CellRange(alongX, 0, cells, out int k0, out int k1);
                for (int line = line0; line < line1; line++)
                {
                    int start = -1;
                    for (int k = k0; k <= k1; k++)
                    {
                        int x = alongX ? k : line, z = alongX ? line : k;
                        bool on = k < k1 && grid.IsRaised(x, z) && grid.IsRoad(x + nx, z + nz);
                        if (on && start < 0) start = k;
                        if (on || start < 0) continue;
                        float a0 = start, a1 = k, len = a1 - a0, mid = (a0 + a1) * 0.5f;
                        int rx = alongX ? start : line, rz = alongX ? line : start;
                        float h = grid.Top(rx, rz) + 0.03f;
                        float edge = (alongX ? line : line) + (dir == 1 || dir == 3 ? 1f : 0f);   // coordinate of the paving edge
                        float outSign = dir == 1 || dir == 3 ? 1f : -1f;
                        float across = edge + outSign * cw * 0.5f, gutterAcross = edge + outSign * (cw + 0.15f);
                        Prims.RoundedCube(zones, "curb", alongX ? new Vector3(mid, h * 0.5f, across) : new Vector3(across, h * 0.5f, mid),
                            alongX ? new Vector3(len, h, cw) : new Vector3(cw, h, len), 0.04f, stone);
                        NoShadowCast(Prims.Cube(zones, "gutter", alongX ? new Vector3(mid, RoadTop + 0.002f, gutterAcross) : new Vector3(gutterAcross, RoadTop + 0.002f, mid),
                            alongX ? new Vector3(len, 0.004f, 0.3f) : new Vector3(0.3f, 0.004f, len), gutter));
                        if (len >= 5f)
                        {
                            int drains = Mathf.Max(1, Mathf.RoundToInt(len / 12f));
                            for (int j = 0; j < drains; j++)
                            {
                                float along = a0 + (j + 0.25f + Prims.Hash(line + j * 3.3f, start + dir, 41) * 0.5f) * len / drains;
                                Drain(zones, alongX ? new Vector3(along, RoadTop, gutterAcross) : new Vector3(gutterAcross, RoadTop, along), alongX);
                            }
                        }
                        start = -1;
                    }
                }
            }
            // Convex corners: a raised cell with road on two adjacent sides gets a quarter-round between the two stones.
            CellRange(true, 0, grid.width, out int cx0, out int cx1);
            CellRange(false, 0, grid.depth, out int cz0, out int cz1);
            for (int z = cz0; z < cz1; z++)
                for (int x = cx0; x < cx1; x++)
                {
                    if (!grid.IsRaised(x, z)) continue;
                    float h = grid.Top(x, z) + 0.03f;
                    for (int sx = 0; sx < 2; sx++)
                        for (int sz = 0; sz < 2; sz++)
                        {
                            int dx = sx == 0 ? -1 : 1, dz = sz == 0 ? -1 : 1;
                            if (!grid.IsRoad(x + dx, z) || !grid.IsRoad(x, z + dz)) continue;
                            Prims.Cylinder(zones, "curbCorner", new Vector3(x + sx, h * 0.5f, z + sz), cw * 2f, h, stone, 16);
                        }
                }
        }

        static void Drain(Transform parent, Vector3 at, bool alongX)
        {
            Prims.RoundedCube(parent, "drain", at + Vector3.up * 0.008f, alongX ? new Vector3(0.6f, 0.016f, 0.27f) : new Vector3(0.27f, 0.016f, 0.6f), 0.006f, MetalDark);
            var slot = MaterialCache.Hex("#1E2126");
            for (int k = -2; k <= 2; k++)
            {
                var p = at + (alongX ? new Vector3(k * 0.1f, 0.0165f, 0f) : new Vector3(0f, 0.0165f, k * 0.1f));
                NoShadowCast(Prims.Cube(parent, "drainSlot", p, alongX ? new Vector3(0.045f, 0.003f, 0.2f) : new Vector3(0.2f, 0.003f, 0.045f), slot));
            }
        }

        static Material GrassTone(float h)
        {
            Color c = Greens[(int)(h * 4f) % 4];
            float tone = 0.92f + Mathf.Floor(Prims.Hash(h * 91f, h * 17f, 3) * 3f) * 0.07f;   // three steps: few palette entries
            return MaterialCache.Get(MaterialCache.Shade(c, tone));
        }

        /// <summary>A clump of three or four grass blades.</summary>
        static void Tuft(Scatter scatter, float x, float y, float z, float size, float seed)
        {
            var blade = Prims.ConeMesh(3);
            int blades = 3 + (Prims.Hash(x, z, 51) > 0.6f ? 1 : 0);
            for (int k = 0; k < blades; k++)
            {
                float h1 = Prims.Hash(x + k * 0.37f, z, 52), h2 = Prims.Hash(x, z + k * 0.53f, 53), h3 = Prims.Hash(x + k, z + k, 54);
                float a = k * 2.1f + h1 * 2f, r = 0.035f + h2 * 0.05f;
                var pos = new Vector3(x + Mathf.Cos(a) * r, y - 0.01f, z + Mathf.Sin(a) * r);
                var rot = Quaternion.Euler((h1 - 0.5f) * 34f, h2 * 360f, (h3 - 0.5f) * 34f);
                float w = (0.07f + h3 * 0.05f) * size, hgt = (0.17f + h1 * 0.2f) * size;
                scatter.Put(blade, GrassTone(Prims.Hash(seed + k, x + z, 55)), pos, rot, new Vector3(w, hgt, w));
            }
        }

        /// <summary>Grass tufts spilling over the edges of paving, roads and dirt paths.</summary>
        static void EdgeTufts(WorldLayoutDef layout, GroundGrid grid, Scatter scatter)
        {
            CellRange(true, -1, grid.width + 1, out int ex0, out int ex1);
            CellRange(false, -1, grid.depth + 1, out int ez0, out int ez1);
            for (int z = ez0; z < ez1; z++)
                for (int x = ex0; x < ex1; x++)
                {
                    if (!grid.IsGrass(x, z) || z < layout.seaDepth) continue;
                    float y = grid.Top(x, z);
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = dir == 2 ? -1 : dir == 3 ? 1 : 0, nz = dir == 0 ? -1 : dir == 1 ? 1 : 0;
                        if (!grid.Inside(x + nx, z + nz) || grid.IsGrass(x + nx, z + nz)) continue;
                        for (int k = 0; k < 3; k++)
                        {
                            float h1 = Prims.Hash(x + k * 0.31f, z + dir * 0.7f, 61), h2 = Prims.Hash(x + dir, z + k * 0.43f, 62);
                            if (h1 > 0.58f * Mathf.Sqrt(scatterDensity)) continue;
                            float along = (k + 0.15f + h2 * 0.7f) / 3f, inset = 0.05f + h1 * 0.22f;
                            float px = nx != 0 ? x + (nx > 0 ? 1f - inset : inset) : x + along;
                            float pz = nz != 0 ? z + (nz > 0 ? 1f - inset : inset) : z + along;
                            if (NearBuildingOrProp(layout, px, pz, 0.1f)) continue;
                            Tuft(scatter, px, y, pz, 0.85f + h2 * 0.5f, x * 7f + z);
                        }
                    }
                }
        }

        /// <summary>Under the snow nothing green shows: only soft mounds where the wind has piled it, and a stone here and there.</summary>
        static void SnowScatter(WorldLayoutDef layout, GroundGrid grid, Scatter scatter)
        {
            float step = 2.6f / Mathf.Sqrt(scatterDensity), margin = 7f;
            var mound = Prims.RoundedBoxMesh(new Vector3(1f, 0.3f, 0.8f), 0.14f, 2);
            var stone = Prims.RoundedBoxMesh(new Vector3(0.17f, 0.08f, 0.13f), 0.034f);
            var white = MaterialCache.Get(Snow);
            var shade = MaterialCache.Get(SnowShade);
            var grey = MaterialCache.Get(MaterialCache.Hex("#A8ADB4"));
            int nx = Mathf.CeilToInt((grid.width + margin * 2f) / step), nz = Mathf.CeilToInt((grid.depth + margin * 2f) / step);
            int ix0 = 0, ix1 = nx, iz0 = 0, iz1 = nz;
            if (regionOn)
            {
                ix0 = Mathf.Max(0, Mathf.CeilToInt((regionRect.xMin + margin) / step)); ix1 = Mathf.Min(nx, Mathf.CeilToInt((regionRect.xMax + margin) / step));
                iz0 = Mathf.Max(0, Mathf.CeilToInt((regionRect.yMin + margin) / step)); iz1 = Mathf.Min(nz, Mathf.CeilToInt((regionRect.yMax + margin) / step));
            }
            for (int iz = iz0; iz < iz1; iz++)
                for (int ix = ix0; ix < ix1; ix++)
                {
                    float gx = -margin + ix * step, gz = -margin + iz * step;
                    float h1 = Prims.Hash(gx, gz, 171), h2 = Prims.Hash(gx, gz, 172), h3 = Prims.Hash(gx, gz, 173);
                    float x = gx + h1 * step, z = gz + h2 * step;
                    int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
                    if (!grid.IsGrass(cx, cz) || NearBuildingOrProp(layout, x, z, 0.7f)) continue;
                    float y = grid.Top(cx, cz);
                    if (h3 < 0.5f)
                        scatter.Put(mound, h3 < 0.25f ? white : shade, new Vector3(x, y + 0.02f, z), Quaternion.Euler(0f, h2 * 360f, 0f), new Vector3(0.7f + h1 * 0.9f, 0.5f + h2 * 0.7f, 0.7f + h3));
                    else if (h3 > 0.93f)
                        scatter.Put(stone, grey, new Vector3(x, y + 0.03f, z), Quaternion.Euler(0f, h2 * 360f, 0f), Vector3.one * (1.2f + h1));
                }
        }

        /// <summary>Tufts, clover patches, small flowers and pebbles over lawns, yards and the land around the map; pebbles on dirt.</summary>
        static void LawnScatter(WorldLayoutDef layout, GroundGrid grid, Scatter scatter)
        {
            float step = 1.3f / Mathf.Sqrt(scatterDensity), margin = 7f;
            // Corner radius under half the smallest side: a radius of exactly half leaves zero-area faces in the mesh.
            var pebbleA = Prims.RoundedBoxMesh(new Vector3(0.17f, 0.08f, 0.13f), 0.034f);
            var pebbleB = Prims.RoundedBoxMesh(new Vector3(0.11f, 0.06f, 0.1f), 0.024f);
            var disc = Prims.CylinderMesh(8);
            var head = Prims.CylinderMesh(6);
            Color[] petals = { Accents[7], Accents[2], White, Accents[6], Accents[0] };
            var stoneA = MaterialCache.Get(MaterialCache.Hex("#C9C4B8"));
            var stoneB = MaterialCache.Get(MaterialCache.Hex("#B4AFA4"));
            // A fixed lattice over the map and its margin; a chunk takes the lattice points that fall inside it.
            int nx = Mathf.CeilToInt((grid.width + margin * 2f) / step), nz = Mathf.CeilToInt((grid.depth + margin * 2f) / step);
            int ix0 = 0, ix1 = nx, iz0 = 0, iz1 = nz;
            if (regionOn)
            {
                ix0 = Mathf.Max(0, Mathf.CeilToInt((regionRect.xMin + margin) / step)); ix1 = Mathf.Min(nx, Mathf.CeilToInt((regionRect.xMax + margin) / step));
                iz0 = Mathf.Max(0, Mathf.CeilToInt((regionRect.yMin + margin) / step)); iz1 = Mathf.Min(nz, Mathf.CeilToInt((regionRect.yMax + margin) / step));
            }
            for (int iz = iz0; iz < iz1; iz++)
                for (int ix = ix0; ix < ix1; ix++)
                {
                    float gx = -margin + ix * step, gz = -margin + iz * step;
                    float h1 = Prims.Hash(gx, gz, 71), h2 = Prims.Hash(gx, gz, 72), h3 = Prims.Hash(gx, gz, 73);
                    float x = gx + h1 * step, z = gz + h2 * step;
                    int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
                    if (NearBuildingOrProp(layout, x, z, 0.35f)) continue;
                    float y = grid.Top(cx, cz);
                    bool outside = !grid.Inside(cx, cz);
                    if (cz < layout.seaDepth) continue;   // open water
                    if (grid.Kind(cx, cz) == "sand")
                    {
                        // Shells and pebbles left by the tide; tufts of dune grass up by the promenade.
                        if (h3 < 0.13f) scatter.Put(pebbleB, h1 > 0.6f ? MaterialCache.Get(MaterialCache.Hex("#F6EFE4")) : h1 > 0.3f ? MaterialCache.Get(MaterialCache.Hex("#E9C9B8")) : stoneA,
                                                    new Vector3(x, y + 0.015f, z), Quaternion.Euler(0f, h2 * 360f, 0f), Vector3.one * (0.6f + h2 * 0.5f));
                        else if (h3 > 0.9f && cz > layout.seaDepth + 11) Tuft(scatter, x, y, z, 1.1f + h1 * 0.7f, gx + gz);
                        continue;
                    }
                    if (grid.Kind(cx, cz) == "dirt")
                    {
                        if (h3 < 0.45f) scatter.Put(h3 < 0.2f ? pebbleA : pebbleB, h1 > 0.5f ? stoneA : stoneB, new Vector3(x, y + 0.02f, z), Quaternion.Euler(0f, h2 * 360f, 0f), Vector3.one);
                        continue;
                    }
                    if (!grid.IsGrass(cx, cz)) continue;
                    if (h3 < (outside ? 0.30f : 0.44f)) Tuft(scatter, x, y, z, 0.9f + h1 * 0.6f, gx + gz);
                    else if (h3 < 0.52f && !outside)
                    {
                        // Small flower: two blades and a coloured head with a yellow heart.
                        Tuft(scatter, x, y, z, 0.6f, gx - gz);
                        Color petal = petals[(int)(h1 * 5f) % 5];
                        scatter.Put(head, MaterialCache.Get(petal), new Vector3(x, y + 0.13f, z), Quaternion.Euler((h2 - 0.5f) * 30f, h1 * 360f, 0f), new Vector3(0.12f, 0.035f, 0.12f));
                        scatter.Put(head, MaterialCache.Get(Accents[2]), new Vector3(x, y + 0.15f, z), Quaternion.identity, new Vector3(0.05f, 0.03f, 0.05f));
                    }
                    else if (h3 < 0.58f) scatter.Put(h1 > 0.5f ? pebbleA : pebbleB, h2 > 0.5f ? stoneA : stoneB, new Vector3(x, y + 0.02f, z), Quaternion.Euler(0f, h2 * 360f, 0f), Vector3.one);
                    else if (h3 < 0.64f)
                        scatter.Put(disc, MaterialCache.Get(MaterialCache.Shade(Greens[(int)(h1 * 4f) % 4], 1.02f)), new Vector3(x, y + 0.004f, z), Quaternion.Euler(0f, h2 * 360f, 0f), new Vector3(0.5f + h1 * 0.5f, 0.008f, 0.4f + h2 * 0.4f));
                }
        }

        // ------------------------------------------------------------------ buildings

        static bool IsCommercial(string type) => type != "home" && type != "school" && !string.IsNullOrEmpty(type);

        enum Facade { Home, School, Shop }

        /// <summary>Colors and materials of one building, resolved once.</summary>
        sealed class Look
        {
            public Facade facade;
            /// <summary>BuildingDef.style: "" | apartment | tower | office | mall.</summary>
            public string style = "";
            /// <summary>House architecture of the neighbourhood's social class: "" | humble | rundown | townhouse | cottage | villa | modern.</summary>
            public string klass = "";
            public Color wall, roof, trim, floor, door, shutter;
            public Material wallMat, baseMat, innerMat, floorMat, trimMat, glassMat;
            public float height, hash;
            /// <summary>Colour of the flat roof surface (the accent colour `roof` stays on signs, doors and awnings).</summary>
            public Color roofSurface;
            /// <summary>Per-building number that picks balcony layouts, glass tints and what stands on the roof.</summary>
            public int variant;
            /// <summary>Homes: curtains on the windows seen from inside.</summary>
            public bool curtains;
            /// <summary>Unlit "lights on" overlays (windows, lamps); hidden by day. Null when the unlit shader is missing.</summary>
            public Transform glowRoot;
            public Material glowMat, glowSoft;
        }

        /// <summary>Adds an unlit overlay box at a point of a wall frame; it is only shown at night (see WorldView.SetNight).</summary>
        static void Glow(Look look, Transform frame, Vector3 localCenter, Vector3 size)
        {
            if (look.glowRoot == null || look.glowMat == null) return;
            // The glow root sits at the world origin, so the frame's world pose is the overlay's local pose (frames of upper
            // floors are nested under the roof).
            var g = Prims.Empty(look.glowRoot, "g", frame.position).transform;
            g.localRotation = frame.rotation;
            var go = Prims.Cube(g, "Glow", localCenter, size, look.glowMat);
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>
        /// Empty at a point of a wall, oriented so that local +X runs along the wall and local +Z points INTO the
        /// building (so -Z is the street side for an exterior detail). Lets every facade detail be authored once.
        /// </summary>
        static Transform WallFrame(Transform parent, string name, string side, float along, float line)
        {
            bool onX = side == "S" || side == "N";
            var t = Prims.Empty(parent, name, onX ? new Vector3(along, 0f, line) : new Vector3(line, 0f, along)).transform;
            float yaw = side == "S" ? 0f : side == "W" ? 90f : side == "N" ? 180f : 270f;
            if (yaw != 0f) t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        /// <param name="dropHidden">Leave out faces the fixed camera can never see (only for groups that never rotate or scale).</param>
        /// <param name="squashed">The group is scaled in Y later (cutaway): keep hidden faces that point up.</param>
        static void Bake(MeshCombiner combiner, Transform group, string name, bool dropHidden = false, bool squashed = false)
        {
            if (combiner == null) return;
            combiner.Collect(group);
            combiner.Build(group, name, 0f, dropHidden, squashed);
        }

        /// <summary>
        /// Builds a building. With <paramref name="later"/>, the merging of its meshes and its registration (tap target,
        /// lights, cutaway) are not done here but queued there, in order, for the caller to run over the next frames.
        /// </summary>
        static void BuildBuilding(WorldView view, BuildingDef b, ContentDatabase content, Transform staticParent, Transform dynamicParent, MeshCombiner combiner,
            List<System.Action> later = null)
        {
            Color wall = MaterialCache.Hex(b.wall, Cream), roofColor = MaterialCache.Hex(b.roof, Accents[0]);
            Color floorColor = MaterialCache.Hex(b.floor, WoodLight), trim = MaterialCache.Hex(b.trim, White);
            float H = Mathf.Max(2.3f, b.height), T = WallThickness;
            float x0 = b.x, z0 = b.z, x1 = b.x + b.w, z1 = b.z + b.d;
            float wx0 = x0 + 0.5f, wx1 = x1 - 0.5f, wz0 = z0 + 0.5f, wz1 = z1 - 0.5f;   // wall center lines
            float cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f;
            PlaceDef placeDef = null;
            content?.places.TryGetValue(b.placeId, out placeDef);
            string placeType = placeDef?.type ?? "";
            bool commercial = IsCommercial(placeType);
            float hash = Prims.Hash(b.x, b.z, 81);

            string style = b.style ?? "";
            // A class style dresses an ordinary house or shop; the rest of the builder treats it as style "".
            string klass = "";
            if (style == "humble" || style == "rundown" || style == "townhouse" || style == "cottage" || style == "villa" || style == "modern" || style == "coastal"
                || style == "alpine" || style == "cabin" || style == "farmhouse" || style == "frontier" || style == "barn") { klass = style; style = ""; }
            // By the sea a block of flats or a hotel keeps the body of an apartment building and takes the resort's dress.
            if (style == "resort") { klass = style; style = b.floors >= 3 ? "apartment" : ""; }
            bool highRise = style == "tower" || style == "office" || style == "mall" || style == "terminal";
            // Variety: each building picks its own facade colour family, shop-front height and roof surface from its
            // position, so neighbours built from similar layout entries do not look the same.
            float v1 = Prims.Hash(b.x * 1.7f + 3f, b.z * 2.3f, 211), v2 = Prims.Hash(b.z * 1.3f, b.x * 0.7f + 5f, 212), v3 = Prims.Hash(b.x + b.w, b.z + b.d, 213);
            if (VaryBuildings)
            {
                // A class neighbourhood keeps its own palette (authored per class), only a little lighter or darker per house.
                if (klass == "") wall = VaryWall(wall, style, v1);
                else wall = klass == "rundown" ? MaterialCache.Shade(Color.Lerp(wall, new Color(0.45f, 0.43f, 0.4f), 0.25f), Mathf.Lerp(0.8f, 0.98f, v1)) : MaterialCache.Shade(wall, Mathf.Lerp(0.93f, 1.04f, v1));
                if (b.floors <= 1 && style == "" && klass == "" && b.placeId != "home_player") H *= Mathf.Lerp(0.96f, 1.30f, v3 * v3);
                if (klass == "humble" || klass == "rundown") H *= Mathf.Lerp(0.92f, 1.04f, v3);
            }
            if(VaryBuildings && view.layout.sectors!=null)
                foreach(var sector in view.layout.sectors)
                {
                    if(!sector.Contains(cx,cz)) continue;
                    string accent;
                    switch(sector.id)
                    {
                        case "nobre": case "colina": case "palmar": accent="#B69B68"; break;
                        case "industrial": case "gangue": accent="#784435"; break;
                        case "pobre": case "velha": accent="#C36D48"; break;
                        case "lago": case "orla": case "porto": accent="#138986"; break;
                        case "comercial": accent="#294561"; break;
                        default: accent="#657D69"; break;
                    }
                    var tone=MaterialCache.Hex(accent);
                    trim=Color.Lerp(trim,tone,commercial?.64f:.36f);
                    floorColor=Color.Lerp(floorColor,tone,.12f);
                    break;
                }
            var look = new Look { wall = wall, roof = roofColor, trim = trim, floor = floorColor, height = H, hash = hash, style = style, klass = klass };
            look.facade = commercial || highRise ? Facade.Shop : placeType == "school" || placeType == "private_school" ? Facade.School : Facade.Home;
            if (klass == "barn") look.facade = Facade.Home;      // a barn has small square windows and a boarded door, not a shop front
            // Wall finish: houses alternate lap siding, brick and render; shops are rendered or brick; the school is brick.
            SurfaceKind finish = look.facade == Facade.School ? SurfaceKind.Brick
                : klass == "humble" ? (hash < 0.3f ? SurfaceKind.Brick : SurfaceKind.Plaster)
                : klass == "rundown" ? (hash < 0.5f ? SurfaceKind.Concrete : SurfaceKind.Plaster)
                : klass == "townhouse" ? SurfaceKind.Brick
                : klass == "cottage" ? SurfaceKind.Siding
                : klass == "villa" ? SurfaceKind.Stucco
                : klass == "modern" ? (hash < 0.5f ? SurfaceKind.Plaster : SurfaceKind.ConcretePanel)
                : klass == "coastal" || klass == "resort" || klass == "alpine" ? SurfaceKind.Stucco
                : klass == "cabin" || klass == "farmhouse" || klass == "frontier" ? SurfaceKind.Siding
                : klass == "barn" ? SurfaceKind.Planks
                : style == "tower" || style == "apartment" || style == "office" ? SurfaceKind.ConcretePanel
                : style == "mall" || style == "terminal" ? SurfaceKind.MetalPanel
                : look.facade == Facade.Shop ? (hash < 0.34f ? SurfaceKind.Plaster : hash < 0.67f ? SurfaceKind.Brick : SurfaceKind.Stucco)
                : hash < 0.34f ? SurfaceKind.Siding : hash < 0.67f ? SurfaceKind.Brick : SurfaceKind.Plaster;
            look.wallMat = MaterialCache.Get(wall, finish);
            look.baseMat = MaterialCache.Get(MaterialCache.Shade(wall, 0.72f), SurfaceKind.Stone);
            look.innerMat = MaterialCache.Get(Color.Lerp(wall, Color.white, 0.55f), SurfaceKind.Plaster);
            if (placeType == "home" && VaryBuildings) look.innerMat = MaterialCache.Get(InteriorPaint[(int)(v2 * 997f) % InteriorPaint.Length], SurfaceKind.Plaster);
            if(view.paint!=null && view.paint.TryGetValue(b.placeId,out int chosen))
            {
                Color paint=InteriorPaint[Mathf.Clamp(chosen,0,3)];
                look.innerMat=MaterialCache.Get(paint,SurfaceKind.Plaster);
                trim=MaterialCache.Shade(paint,.66f);
            }
            if(VaryBuildings && look.facade!=Facade.Home)
                floorColor=Color.Lerp(floorColor,wall,.16f);
            look.floorMat = InteriorFloor(placeType, klass, floorColor, hash);
            look.trimMat = MaterialCache.Get(trim);
            look.glassMat = MaterialCache.Get(Glass, SurfaceKind.Glass);
            look.roofSurface = VaryBuildings && v2 < 0.55f ? RoofNeutrals[Mathf.Min(RoofNeutrals.Length - 1, (int)(v2 / 0.55f * RoofNeutrals.Length))] : roofColor;
            look.variant = VaryBuildings ? (int)(v3 * 997f) : 0;
            look.door = MaterialCache.Shade(roofColor, 0.92f);
            look.curtains = placeType == "home";
            look.shutter = MaterialCache.Shade(roofColor, 0.85f);
            // Whitewashed walls, and every frame, door and shutter in the house's one bright colour.
            if (klass == "coastal") { look.shutter = trim; look.door = MaterialCache.Shade(trim, 0.9f); }
            if (klass == "resort") look.door = MaterialCache.Shade(Wood, 0.95f);
            // Chalets: timber doors, and shutters in one of the valley's colours. Cabins: everything in dark timber.
            if (klass == "alpine") { look.door = MaterialCache.Shade(trim, 1.05f); look.shutter = ChaletShutters[look.variant % ChaletShutters.Length]; }
            if (klass == "cabin") { look.door = MaterialCache.Shade(wall, 0.7f); look.shutter = MaterialCache.Hex("#3F6B4F"); }
            if (klass == "farmhouse") look.door = MaterialCache.Shade(roofColor, 0.9f);
            if (klass == "barn") { look.door = MaterialCache.Shade(wall, 0.86f); look.shutter = trim; }

            var dyn = Prims.Empty(dynamicParent, "B_" + b.placeId, Vector3.zero);
            var stat = Prims.Empty(staticParent, "B_" + b.placeId, Vector3.zero).transform;
            var shell = Prims.Empty(stat, "Shell", Vector3.zero).transform;
            var furniture = Prims.Empty(stat, "Furniture", Vector3.zero).transform;
            var bv = dyn.AddComponent<BuildingView>();
            bv.staticRoot = stat;
            bv.placeId = b.placeId;
            bv.def = b;
            bv.footprint = new Rect(x0, z0, b.w, b.d);
            bv.wallHeight = H;
            var details = new List<GameObject>();

            var patio=CourtyardPlan.For(b);
            if(patio.Active) CourtyardBase(shell,b,patio,look,wall);
            else
            {
                // Plinth and interior floor.
                Prims.Cube(shell, "Plinth", new Vector3(cx, 0.015f, cz), new Vector3(b.w - 0.5f, 0.03f, b.d - 0.5f), MaterialCache.Shade(wall, 0.82f));
                NoShadowCast(Prims.Cube(shell, "Floor", new Vector3(cx, 0.0225f, cz), new Vector3(wx1 - wx0 - T, 0.045f, wz1 - wz0 - T), look.floorMat));
            }

            // Door span along its wall.
            string side = string.IsNullOrEmpty(b.door.side) ? "S" : b.door.side.ToUpperInvariant();
            bool doorOnX = side == "S" || side == "N";          // wall runs along X
            float g0 = (doorOnX ? x0 : z0) + b.door.offset;
            float g1 = g0 + Mathf.Max(1, b.door.width);
            float doorMid = (g0 + g1) * 0.5f;

            var pivotS = Prims.Empty(dyn.transform, "WallS", Vector3.zero).transform;
            var pivotW = Prims.Empty(dyn.transform, "WallW", Vector3.zero).transform;
            var pivotN = bv.north = Prims.Empty(dyn.transform, "WallN", Vector3.zero).transform;
            var pivotE = bv.east = Prims.Empty(dyn.transform, "WallE", Vector3.zero).transform;
            var detailRoot = Prims.Empty(dyn.transform, "Details", Vector3.zero).transform;
            details.Add(detailRoot.gameObject);
            look.glowMat = view.GlowMaterial;
            look.glowSoft = view.GlowSoftMaterial;
            if (look.glowMat != null) look.glowRoot = Prims.Empty(detailRoot, "Glow", Vector3.zero).transform;

            WallRun(pivotS, detailRoot, "S", wz0, wx0 - T * 0.5f, wx1 + T * 0.5f, look, side == "S", g0, g1);
            WallRun(pivotW, detailRoot, "W", wx0, wz0 - T * 0.5f, wz1 + T * 0.5f, look, side == "W", g0, g1);
            if(patio.Active) CourtyardWalls(b,patio,pivotN,pivotE,detailRoot,look);
            else WallRun(pivotN, pivotN, "N", wz1, wx0 - T * 0.5f, wx1 + T * 0.5f, look, side == "N", g0, g1);
            bool delivery=MallLayout.ServiceDoor(b);
            float eastA=delivery?b.z+MallLayout.ServiceOffset:g0;
            float eastB=delivery?eastA+MallLayout.ServiceWidth:g1;
            if(!patio.Active) WallRun(pivotE,pivotE,"E",wx1,wz0-T*.5f,wz1+T*.5f,look,delivery || side=="E",eastA,eastB);
            if(delivery) ReceivingBay(WallFrame(pivotE,"Recebimento","E",(eastA+eastB)*.5f,wx1));

            // Corner posts and a frieze under the roof on the two faces the camera sees (they sink with the walls).
            Prims.Cube(pivotS, "CornerSW", new Vector3(wx0 - T * 0.5f + 0.04f, H * 0.5f, wz0 - T * 0.5f + 0.04f), new Vector3(0.16f, H, 0.16f), look.trimMat);
            Prims.Cube(pivotS, "CornerSE", new Vector3(wx1 + T * 0.5f - 0.04f, H * 0.5f, wz0 - T * 0.5f + 0.04f), new Vector3(0.16f, H, 0.16f), look.trimMat);
            Prims.Cube(pivotW, "CornerNW", new Vector3(wx0 - T * 0.5f + 0.04f, H * 0.5f, wz1 + T * 0.5f - 0.04f), new Vector3(0.16f, H, 0.16f), look.trimMat);
            Prims.RoundedCube(pivotS, "Frieze", new Vector3(cx, H - 0.08f, wz0 - T * 0.5f - 0.01f), new Vector3(wx1 - wx0 + T, 0.16f, 0.07f), 0.02f, look.trimMat);
            Prims.RoundedCube(pivotW, "Frieze", new Vector3(wx0 - T * 0.5f - 0.01f, H - 0.08f, cz), new Vector3(0.07f, 0.16f, wz1 - wz0 + T), 0.02f, look.trimMat);


            // Windows on the two visible faces (a mall gets a glazed shop front on its entrance side instead).
            if (style == "terminal")
            {
                // A terminal is glass from floor to eaves on both faces the camera sees.
                MallFront(detailRoot, wz0, wx0, wx1, side == "S" ? g0 : -99f, side == "S" ? g1 : -98f, look, false, true);
                MallFront(detailRoot, wx0, wz0, wz1, side == "W" ? g0 : -99f, side == "W" ? g1 : -98f, look, true, true);
            }
            else
            {
                if (style == "mall" && side == "S") MallFront(detailRoot, wz0, wx0, wx1, g0, g1, look);
                else Windows(detailRoot, "S", wz0, b.x, b.w, side == "S", g0, g1, look, true);
                if (style == "mall" && side == "W") MallFront(detailRoot, wx0, wz0, wz1, g0, g1, look, true);
                else Windows(detailRoot, "W", wx0, b.z, b.d, side == "W", g0, g1, look, true);
            }
            // The player can orbit around the block. Use shallow service windows
            // on the back walls to keep this inexpensive even for long facades.
            void Rear(string face,float line,int origin,int length)
            {
                int step=GraphicsQuality.PropDetail==2?5:3;
                for(int i=2;i<=length-2;i+=step)
                {
                    float pos=origin+i;
                    if(face=="E" && delivery && pos>eastA-1.2f && pos<eastB+1.2f) continue;
                    if(side==face && pos>g0-1.15f && pos<g1+1.15f) continue;
                    var pane=WallFrame(detailRoot,"RearBay",face,pos,line);
                    float z=-T*.5f;
                    float width=look.facade==Facade.Shop?1.65f:1.18f;
                    Prims.Cube(pane,"Reveal",new Vector3(0,1.58f,z-.032f),new Vector3(width,1.22f,.09f),look.trimMat);
                    Prims.Cube(pane,"Glass",new Vector3(0,1.58f,z-.08f),new Vector3(width-.14f,1.08f,.025f),look.glassMat);
                    if(GraphicsQuality.PropDetail==2) continue;
                    Prims.Cube(pane,"Mullion",new Vector3(0,1.58f,z-.106f),new Vector3(.05f,1.12f,.048f),look.trimMat);
                    Prims.Cube(pane,"Sill",new Vector3(0,.96f,z-.105f),new Vector3(width+.15f,.074f,.23f),look.trimMat);
                    if(look.facade!=Facade.Home)
                    {
                        Prims.Cube(pane,"Brise",new Vector3(0,2.28f,z-.25f),new Vector3(width+.25f,.086f,.54f),look.trimMat);
                        if(GraphicsQuality.PropDetail==0)
                            for(int n=0;n<3;n++)
                                Prims.Cube(pane,"Louver",new Vector3(0,2.12f-.116f*n,z-.19f),new Vector3(width,.035f,.16f),look.trimMat)
                                    .transform.localRotation=Quaternion.Euler(-24,0,0);
                    }
                }
            }
            if(klass!="barn" && !patio.Active)
            {
                if(side=="N") Windows(detailRoot,"N",wz1,b.x,b.w,true,g0,g1,look,true);
                else Rear("N",wz1,b.x,b.w);
                if(side=="E" && !delivery) Windows(detailRoot,"E",wx1,b.z,b.d,true,g0,g1,look,true);
                else Rear("E",wx1,b.z,b.d);
            }
            if (b.units != null && b.units.Count > 0) Units(shell, b, look);
            if (klass != "") ClassDetails(pivotS, pivotW, b, look, wx0, wx1, wz0, wz1, side, g0, g1);

            // Door step, mat and threshold (static) and everything hanging on the door wall (hidden with the walls).
            Vector3 outDir = side == "S" ? Vector3.back : side == "N" ? Vector3.forward : side == "W" ? Vector3.left : Vector3.right;
            float doorLine = side == "S" ? wz0 : side == "N" ? wz1 : side == "W" ? wx0 : wx1;
            Vector3 doorCenter = doorOnX ? new Vector3(doorMid, 0f, doorLine) : new Vector3(doorLine, 0f, doorMid);
            float doorWidth = g1 - g0;
            Prims.RoundedCube(shell, "Step", doorCenter + outDir * 0.62f + Vector3.up * 0.03f,
                doorOnX ? new Vector3(doorWidth + 1.1f, 0.06f, 1.0f) : new Vector3(1.0f, 0.06f, doorWidth + 1.1f), 0.025f, MaterialCache.Get(Curb, SurfaceKind.Concrete));
            Vector3 matPos = doorCenter + outDir * 0.55f + Vector3.up * 0.075f;
            NoShadowCast(Prims.RoundedCube(shell, "Mat", matPos, doorOnX ? new Vector3(doorWidth * 0.85f, 0.02f, 0.6f) : new Vector3(0.6f, 0.02f, doorWidth * 0.85f), 0.008f, MaterialCache.Shade(roofColor, 0.95f)));
            NoShadowCast(Prims.Cube(shell, "Threshold", doorCenter + Vector3.up * 0.052f, doorOnX ? new Vector3(doorWidth, 0.016f, T + 0.1f) : new Vector3(T + 0.1f, 0.016f, doorWidth), MaterialCache.Shade(trim, 0.8f)));
            var doorFrame = WallFrame(detailRoot, "Door", side, doorMid, doorLine);
            Door(doorFrame, doorWidth, look);
            if (placeType == "city_hall") CivicEntrance(doorFrame,doorWidth);
            else if (style=="mall") MallPortal(doorFrame,doorWidth,H);
            else if (style == "terminal") TerminalCanopy(doorFrame, Mathf.Min((doorOnX ? b.w : b.d) - 6f, 34f), look);
            else DoorDressing(doorFrame, doorWidth, look, commercial, b, placeType, placeDef?.district);

            if(placeType=="courthouse" || placeType=="school" || placeType=="private_school" ||
                placeType=="city_hall" || placeType=="hospital")
            {
                for(int s=-1;s<=1;s+=2)
                {
                    var pos=new Vector3(s*(doorWidth*.5f+.19f),1.64f,-.26f);
                    Prims.Cube(doorFrame,"Arandela",pos,new Vector3(.12f,.87f,.16f),LampGlow);
                    Glow(look,doorFrame,pos,new Vector3(.13f,.88f,.17f));
                }
            }

            // Soft dark strip on the ground along the two visible walls (cheap ambient occlusion).
            var contact = MaterialCache.ContactShadow;
            if (contact != null)
            {
                float y = 0.1f, cw = 0.7f;
                var south = Prims.Quad(shell, "ContactS", new Vector3(cx, y, wz0 - T * 0.5f - cw * 0.5f), wx1 - wx0 + T, cw, contact);
                south.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);   // v = 0 against the wall
                var west = Prims.Quad(shell, "ContactW", new Vector3(wx0 - T * 0.5f - cw * 0.5f, y, cz), wz1 - wz0 + T, cw, contact);
                west.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
                south.GetComponent<MeshRenderer>().receiveShadows = false;
                west.GetComponent<MeshRenderer>().receiveShadows = false;
            }

            // Downpipes at the far ends of the two visible faces.
            var pipe = MaterialCache.Shade(trim, 0.82f);
            Prims.Cylinder(detailRoot, "PipeS", new Vector3(wx1 + T * 0.5f - 0.28f, (H + 0.12f) * 0.5f, wz0 - T * 0.5f - 0.06f), 0.09f, H - 0.12f, pipe, false, 8);
            Prims.Cylinder(detailRoot, "PipeW", new Vector3(wx0 - T * 0.5f - 0.06f, (H + 0.12f) * 0.5f, wz1 + T * 0.5f - 0.28f), 0.09f, H - 0.12f, pipe, false, 8);
            Prims.RoundedCube(detailRoot, "ShoeS", new Vector3(wx1 + T * 0.5f - 0.28f, 0.09f, wz0 - T * 0.5f - 0.1f), new Vector3(0.12f, 0.12f, 0.2f), 0.03f, pipe);
            Prims.RoundedCube(detailRoot, "ShoeW", new Vector3(wx0 - T * 0.5f - 0.1f, 0.09f, wz1 + T * 0.5f - 0.28f), new Vector3(0.2f, 0.12f, 0.12f), 0.03f, pipe);

            // Mount signage on the actual entrance wall for all four street orientations.
            if (!string.IsNullOrEmpty(b.sign) && style!="mall")
            {
                float along = doorMid;
                float wallLen = doorOnX ? b.w - 0.75f : b.d - 0.75f;
                float boardLen = Mathf.Clamp(b.sign.Length * 0.34f + 0.9f, 2.2f, Mathf.Max(2.2f, wallLen - 0.2f));
                float textHeight = Mathf.Clamp((boardLen - 0.5f) / (0.5f * b.sign.Length), 0.55f, 0.72f);
                float lo = (doorOnX ? x0 : z0) + 0.45f + boardLen * 0.5f, hi = (doorOnX ? x1 : z1) - 0.45f - boardLen * 0.5f;
                along = lo <= hi ? Mathf.Clamp(along, lo, hi) : (lo + hi) * 0.5f;
                var frame = WallFrame(detailRoot, "Sign", side, along, doorLine);
                float zf = -T * 0.5f;
                // A steep mountain roof rises quickly behind the eave (and carries snow): the roof sign stands higher on it.
                bool deepEave = (klass == "alpine" || klass == "cabin") && b.roofType == "gable" && doorOnX == (b.w >= b.d) && b.floors <= 1;
                if (deepEave)
                {
                    float y = H + 0.86f;
                    Prims.RoundedCube(frame, "SignBack", new Vector3(0f, y, zf - 0.05f), new Vector3(boardLen + 0.16f, 1.08f, 0.08f), 0.03f, look.trimMat);
                    Prims.RoundedCube(frame, "SignBoard", new Vector3(0f, y, zf - 0.1f), new Vector3(boardLen, 0.92f, 0.12f), 0.05f, MaterialCache.Shade(roofColor, 0.78f));
                    Prims.Cube(frame, "SignPostL", new Vector3(-boardLen * 0.36f, H + 0.2f, zf - 0.04f), new Vector3(0.08f, 0.5f, 0.06f), Metal);
                    Prims.Cube(frame, "SignPostR", new Vector3(boardLen * 0.36f, H + 0.2f, zf - 0.04f), new Vector3(0.08f, 0.5f, 0.06f), Metal);
                    Prims.Text(frame, "SignText", b.sign, new Vector3(0f, y, zf - 0.17f), Quaternion.identity, textHeight, Color.white);
                }
                else if (b.floors > 1 || b.roofType == "vault" || b.roofType == "sawtooth")
                {
                    // Storeys above (or a shaped roof): a slim fascia board under the eaves instead of a roof sign.
                    float y = H - 0.3f, len = Mathf.Min(boardLen * 0.7f, wallLen - 0.4f);
                    Prims.RoundedCube(frame, "SignBoard", new Vector3(0f, y, zf - 0.06f), new Vector3(len, 0.42f, 0.08f), 0.03f, MaterialCache.Shade(roofColor, 0.78f));
                    Prims.Text(frame, "SignText", b.sign, new Vector3(0f, y, zf - 0.11f), Quaternion.identity, Mathf.Min(0.36f, textHeight * 0.55f), Color.white);
                }
                else
                {
                    float y = H + 0.32f;
                    Prims.RoundedCube(frame, "SignBack", new Vector3(0f, y, zf - 0.05f), new Vector3(boardLen + 0.16f, 1.08f, 0.08f), 0.03f, look.trimMat);
                    Prims.RoundedCube(frame, "SignBoard", new Vector3(0f, y, zf - 0.1f), new Vector3(boardLen, 0.92f, 0.12f), 0.05f, MaterialCache.Shade(roofColor, 0.78f), 2);
                    Prims.Cube(frame, "SignPostL", new Vector3(-boardLen * 0.36f, H - 0.1f, zf - 0.04f), new Vector3(0.08f, 0.5f, 0.06f), Metal);
                    Prims.Cube(frame, "SignPostR", new Vector3(boardLen * 0.36f, H - 0.1f, zf - 0.04f), new Vector3(0.08f, 0.5f, 0.06f), Metal);
                    Prims.Text(frame, "SignText", b.sign, new Vector3(0f, y, zf - 0.17f), Quaternion.identity, textHeight, Color.white);
                }
            }

            // Roof (separate so it can shrink away), with the upper storeys under it: only the ground floor can be entered,
            // so everything above it disappears together with the roof in cutaway.
            var roof = Prims.Empty(dyn.transform, "Roof", new Vector3(cx, H, cz)).transform;
            int floors = Mathf.Max(1, b.floors);
            if (VaryBuildings && floors >= 4) floors += look.variant % 4 - 1;   // skyline: towers lose a storey or gain up to two
            float upper = floors > 1 ? UpperFloors(roof, b, look, floors - 1, UpperFloorHeight(b, look), cx, cz) : 0f;
            var top = upper > 0f ? Prims.Empty(roof, "Top", new Vector3(0f, upper, 0f)).transform : roof;
            float roofTop = upper + (patio.Active ? CourtyardRoof(top,b,patio,look) : b.roofType == "flat" ? FlatRoof(top, b, look, placeType, placeDef?.district,view.roofVariants.TryGetValue(b,out int variant)?variant:0) : b.roofType == "vault" ? VaultRoof(top, b, look)
                : b.roofType == "sawtooth" ? SawtoothRoof(top, b, look) : klass == "barn" ? GambrelRoof(top, b, look) : GableRoofParts(top, b, look, cx, cz));
            if (upper > 0f && b.roofType == "flat" && !HasPavilion(placeType,b) && (style == "tower" || style == "office")) RoofCrown(top, b, look, floors);
            bv.roof = roof;
            bv.topHeight = H + roofTop;
            bv.southParts = new[] { pivotS };
            bv.westParts = new[] { pivotW };
            bv.details = details.ToArray();

            // Door approach points.
            bv.doorOutside = doorCenter + outDir * 1.0f;
            bv.doorInside = doorCenter - outDir * 1.0f;

            // Tap target for the whole establishment.
            var box = dyn.AddComponent<BoxCollider>();
            float boxH = H + roofTop * 0.6f;
            box.center = new Vector3(cx, boxH * 0.5f, cz);
            box.size = new Vector3(b.w - 0.7f, boxH, b.d - 0.7f);
            bv.footprintCollider = box;
            if(patio.Active) CourtyardBounds(b,patio,bv,box,boxH);
            var it = dyn.AddComponent<Interactable>();
            it.kind = InteractableKind.Place;
            it.placeId = b.placeId;
            it.focusPoint = bv.doorOutside;
            bv.interactable = it;

            // Bake: each moving group keeps its own mesh.
            if (combiner != null && later != null)
            {
                later.Add(() =>
                {
                    Bake(combiner, pivotS, "WallS", true, true);
                    Bake(combiner, pivotW, "WallW", true, true);
                    Bake(combiner, pivotN, "WallN", true, true);
                    Bake(combiner, pivotE, "WallE", true, true);
                    if (look.glowRoot != null) Bake(combiner, look.glowRoot, "Glow");
                });
                later.Add(() => Bake(combiner, detailRoot, "Details", true));
                later.Add(() => Bake(combiner, roof, "Roof", true, true));
                later.Add(() => Bake(combiner, shell, "Shell", true));
            }
            else if (combiner != null)
            {
                Bake(combiner, pivotS, "WallS", true, true);
                Bake(combiner, pivotW, "WallW", true, true);
                Bake(combiner, pivotN, "WallN", true, true);
                Bake(combiner, pivotE, "WallE", true, true);
                if (look.glowRoot != null) Bake(combiner, look.glowRoot, "Glow");
                Bake(combiner, detailRoot, "Details", true);
                Bake(combiner, roof, "Roof", true, true);
                Bake(combiner, shell, "Shell", true);
            }

            // Everything only seen from inside (the room side of the two back walls, furniture and its tap targets, home
            // dressing) is built the first time the building opens: under a closed roof it would only cost memory and
            // loading time. The interior can then be switched off as a whole.
            float innerS = wz1 - T * 0.5f, innerW = wx1 - T * 0.5f, innerX0 = wx0 + T * 0.5f, innerZ0 = wz0 + T * 0.5f;
            bv.interiorBuilder = () =>
            {
                var room = Prims.Empty(furniture, "Room", Vector3.zero).transform;
                var liningN = Prims.Empty(pivotN, "LiningN", Vector3.zero).transform;
                var liningE = Prims.Empty(pivotE, "LiningE", Vector3.zero).transform;
                if(!patio.Active)
                {
                    InnerWall(liningN, "S", innerS, innerX0, innerW, look, side == "N", g0, g1);
                    InnerWall(liningE, "W", innerW, innerZ0, innerS, look, delivery || side=="E", eastA, eastB);
                    Windows(liningN, "S", wz1, b.x, b.w, side == "N", g0, g1, look, false);
                    Windows(liningE, "W", wx1, b.z,b.d,delivery || side=="E",eastA,eastB,look,false);
                }
                // Furniture (its colliders stay on the object roots; only the meshes are merged).
                foreach (var o in b.objects) BuildObject(view, b, o, furniture, roofColor);
                if (b.walls != null && b.walls.Count > 0) Partitions(room, b, look);
                if(delivery) FoodHall(room,b);
                if (placeType == "home") DressHome(room, b, look);
                else if (!delivery) DressBusiness(room, b, look, placeType);
                if (!patio.Active && !delivery)
                {
                    int seed = look.variant + (int)(look.hash * 811f);
                    WallDecor(liningN, b, look, true, seed, placeType);
                    WallDecor(liningE, b, look, false, seed + 17, placeType);
                }
                if (!CombineStatic) return null;
                var resources = view.root != null ? view.root.GetComponent<WorldResources>() : null;
                var late = new MeshCombiner(resources != null ? resources.atlas : null, view.stats);
                var interior = Prims.Empty(stat, "Interior", Vector3.zero);
                Bake(late, liningN, "LiningN", true, true);
                Bake(late, liningE, "LiningE", true, true);
                late.Collect(furniture);
                bool made = late.Build(interior.transform, "Interior", 0f, true) > 0;
                if (resources != null && resources.atlas != null) resources.atlas.Apply();
                if (made) return interior;
                Object.Destroy(interior);
                return null;
            };

            // The building answers taps and takes part in the night lights and the cutaway only once its meshes are
            // the final ones (the view keeps hold of them).
            System.Action register = () =>
            {
                view.interactables.Add(it);
                view.placeInteractables.Add(it);
                if (look.glowRoot != null) view.AddGlow(look.glowRoot.gameObject);
                view.buildings[b.placeId] = bv;
                view.buildingList.Add(bv);
                bv.SetCutaway(false, true);
            };
            if (later != null && later.Count > 0) later[later.Count - 1] += register;
            else register();
        }

        /// <summary>
        /// One wall on the given side (S/N run along X at z = line, W/E along Z at x = line), from a to b.
        /// When it has the door, a gap [g0,g1] is left and the lintel is added to <paramref name="detailParent"/>.
        /// </summary>
        static void WallRun(Transform parent, Transform detailParent, string side, float line, float a, float b, Look look, bool hasDoor, float g0, float g1)
        {
            bool alongX = side == "S" || side == "N";
            float outward = side == "S" || side == "W" ? -1f : 1f;
            float T = WallThickness, H = look.height;
            if (!hasDoor) { WallSegment(parent, alongX, line, a, b, H, look, outward); return; }
            g0 = Mathf.Clamp(g0, a + 0.05f, b - 0.1f);
            g1 = Mathf.Clamp(g1, g0 + 0.1f, b - 0.05f);
            WallSegment(parent, alongX, line, a, g0, H, look, outward);
            WallSegment(parent, alongX, line, g1, b, H, look, outward);
            float mid = (g0 + g1) * 0.5f, len = g1 - g0;
            if (H - DoorHeight > 0.12f)
            {
                float y = (DoorHeight + H) * 0.5f;
                Prims.Cube(detailParent, "Lintel", alongX ? new Vector3(mid, y, line) : new Vector3(line, y, mid),
                    alongX ? new Vector3(len, H - DoorHeight, T) : new Vector3(T, H - DoorHeight, len), look.wallMat);
            }
        }

        static void WallSegment(Transform parent, bool alongX, float line, float a, float b, float H, Look look, float outward)
        {
            float len = b - a;
            if (len < 0.02f) return;
            float T = WallThickness, mid = (a + b) * 0.5f;
            Prims.Cube(parent, "Wall", alongX ? new Vector3(mid, H * 0.5f, line) : new Vector3(line, H * 0.5f, mid), alongX ? new Vector3(len, H, T) : new Vector3(T, H, len), look.wallMat);
            // Stone foundation course on the outside face (the darker base band).
            float off = outward * (T * 0.5f + 0.015f);
            Prims.Cube(parent, "Band", alongX ? new Vector3(mid, 0.16f, line + off) : new Vector3(line + off, 0.16f, mid),
                alongX ? new Vector3(len, 0.32f, 0.07f) : new Vector3(0.07f, 0.32f, len), look.baseMat);
        }

        /// <summary>Lining of the room side of a back wall: render from floor to ceiling and a skirting board, leaving the door free.</summary>
        static void InnerWall(Transform parent, string frameSide, float face, float a, float b, Look look, bool hasDoor, float g0, float g1)
        {
            bool alongX = frameSide == "S";
            float H = look.height;
            for (int part = 0; part < 2; part++)
            {
                float p0 = part == 0 ? a : (hasDoor ? g1 : b), p1 = part == 0 ? (hasDoor ? g0 : b) : b;
                float len = p1 - p0, mid = (p0 + p1) * 0.5f;
                if (len < 0.05f) continue;
                float y = (H + 0.045f) * 0.5f, hgt = H - 0.045f;
                NoShadowCast(Prims.Cube(parent, "Lining", alongX ? new Vector3(mid, y, face - 0.01f) : new Vector3(face - 0.01f, y, mid), alongX ? new Vector3(len, hgt, 0.02f) : new Vector3(0.02f, hgt, len), look.innerMat));
                NoShadowCast(Prims.Cube(parent, "Skirting", alongX ? new Vector3(mid, 0.1f, face - 0.03f) : new Vector3(face - 0.03f, 0.1f, mid), alongX ? new Vector3(len, 0.11f, 0.03f) : new Vector3(0.03f, 0.11f, len), MaterialCache.Shade(look.trim, 0.86f)));
                // A cornice under the ceiling everywhere; shops and the school also get a tiled dado and a color band.
                NoShadowCast(Prims.Cube(parent, "Cornice", alongX ? new Vector3(mid, H - 0.06f, face - 0.035f) : new Vector3(face - 0.035f, H - 0.06f, mid), alongX ? new Vector3(len, 0.12f, 0.05f) : new Vector3(0.05f, 0.12f, len), look.trimMat));
                if (look.facade != Facade.Home)
                {
                    var dado = MaterialCache.Get(Color.Lerp(look.wall, Color.white, 0.3f), SurfaceKind.FloorTiles);
                    NoShadowCast(Prims.Cube(parent, "Dado", alongX ? new Vector3(mid, 0.38f, face - 0.026f) : new Vector3(face - 0.026f, 0.38f, mid), alongX ? new Vector3(len, 0.45f, 0.012f) : new Vector3(0.012f, 0.45f, len), dado));
                    NoShadowCast(Prims.Cube(parent, "Band", alongX ? new Vector3(mid, 0.63f, face - 0.03f) : new Vector3(face - 0.03f, 0.63f, mid), alongX ? new Vector3(len, 0.06f, 0.02f) : new Vector3(0.02f, 0.06f, len), MaterialCache.Shade(look.roof, 0.9f)));
                }
            }
        }

        /// <summary>
        /// Windows along one wall. <paramref name="frameSide"/> is the wall frame they are authored in: the real side
        /// for street-facing windows, or the opposite one ("S" for the north wall, "W" for the east wall) for the
        /// windows seen from inside the room on the two back walls.
        /// </summary>
        static void Windows(Transform parent, string frameSide, float line, int origin, int cells, bool hasDoor, float g0, float g1, Look look, bool exterior)
        {
            float H = look.height;
            if (H < 2.3f || cells < 4) return;
            float w, h, cy;
            switch (look.facade)
            {
                case Facade.Shop: w = 1.5f; h = Mathf.Min(1.5f, H - 1.25f); cy = 0.62f + h * 0.5f; break;
                case Facade.School: w = 1.2f; h = 1.15f; cy = 1.6f; break;
                default: w = 0.92f; h = 1.05f; cy = 1.5f; break;
            }
            for (int i = 1; i <= cells - 2; i++)
            {
                if ((i - 1) % 2 != 0) continue;
                float c = origin + i + 0.5f;
                if (hasDoor && c + w * 0.5f > g0 - 0.35f && c - w * 0.5f < g1 + 0.35f) continue;
                if (c + w * 0.5f > origin + cells - 0.9f) continue;
                var frame = WallFrame(parent, "Window", frameSide, c, line);
                Window(frame, w, h, cy, look, exterior, Prims.Hash(c, line, 91));
                if (!exterior && look.curtains) Curtains(frame, w, h, cy, look);
            }
        }

        /// <summary>One window, authored in a wall frame (street towards -Z): frame, glass, glazing bars and, outside, sill, head, shutters or stall riser.</summary>
        static void Window(Transform f, float w, float h, float cy, Look look, bool exterior, float hash)
        {
            float zf = -WallThickness * 0.5f;   // wall face
            var trim = look.trimMat;
            Prims.Cube(f, "Glass", new Vector3(0f, cy, zf - 0.005f), new Vector3(w, h, 0.04f), look.glassMat);
            Prims.Cube(f, "FrameT", new Vector3(0f, cy + h * 0.5f + 0.04f, zf - 0.03f), new Vector3(w + 0.16f, 0.08f, 0.1f), trim);
            Prims.Cube(f, "FrameB", new Vector3(0f, cy - h * 0.5f - 0.04f, zf - 0.03f), new Vector3(w + 0.16f, 0.08f, 0.1f), trim);
            Prims.Cube(f, "FrameL", new Vector3(-w * 0.5f - 0.04f, cy, zf - 0.03f), new Vector3(0.08f, h, 0.1f), trim);
            Prims.Cube(f, "FrameR", new Vector3(w * 0.5f + 0.04f, cy, zf - 0.03f), new Vector3(0.08f, h, 0.1f), trim);
            float bar = 0.045f, bz = zf - 0.035f;
            if (look.facade == Facade.Shop)
            {
                Prims.Cube(f, "Mullion", new Vector3(0f, cy, bz), new Vector3(bar, h, 0.05f), trim);
                Prims.Cube(f, "Transom", new Vector3(0f, cy + h * 0.27f, bz), new Vector3(w, bar, 0.05f), trim);
            }
            else if (look.facade == Facade.School)
            {
                Prims.Cube(f, "MullionL", new Vector3(-w / 6f, cy, bz), new Vector3(bar, h, 0.05f), trim);
                Prims.Cube(f, "MullionR", new Vector3(w / 6f, cy, bz), new Vector3(bar, h, 0.05f), trim);
                Prims.Cube(f, "Transom", new Vector3(0f, cy, bz), new Vector3(w, bar, 0.05f), trim);
            }
            else
            {
                Prims.Cube(f, "Mullion", new Vector3(0f, cy, bz), new Vector3(bar, h, 0.05f), trim);
                Prims.Cube(f, "Transom", new Vector3(0f, cy + h * 0.12f, bz), new Vector3(w, bar, 0.05f), trim);
            }
            if (!exterior) return;
            // Lights on at night: most windows of a house, every shop window.
            if (look.facade != Facade.Home || hash > 0.3f)
                Glow(look, f, new Vector3(0f, cy, zf - 0.032f), new Vector3(w, h, 0.004f));

            Prims.RoundedCube(f, "Sill", new Vector3(0f, cy - h * 0.5f - 0.115f, zf - 0.075f), new Vector3(w + 0.3f, 0.07f, 0.17f), 0.025f, trim);
            if (look.facade == Facade.Shop)
            {
                // Stall riser under the shop window.
                float top = cy - h * 0.5f - 0.15f, bottom = 0.33f;
                if (top - bottom > 0.08f)
                    Prims.Cube(f, "Riser", new Vector3(0f, (top + bottom) * 0.5f, zf - 0.02f), new Vector3(w + 0.16f, top - bottom, 0.05f), MaterialCache.Shade(look.roof, 0.82f));
                return;
            }
            Prims.RoundedCube(f, "Head", new Vector3(0f, cy + h * 0.5f + 0.115f, zf - 0.05f), new Vector3(w + 0.26f, 0.07f, 0.12f), 0.025f, trim);
            if (Snowy) Prims.RoundedCube(f, "SillSnow", new Vector3(0f, cy - h * 0.5f - 0.05f, zf - 0.08f), new Vector3(w + 0.24f, 0.07f, 0.14f), 0.03f, MaterialCache.Get(Snow));
            if (look.facade != Facade.Home || look.klass == "barn") return;
            bool bare = look.klass == "rundown" || look.klass == "modern";
            if (look.hash > 0.25f && !bare && look.klass != "humble")
            {
                // Louvred shutters folded back against the wall.
                var shutter = MaterialCache.Get(look.shutter, SurfaceKind.Siding);
                Prims.Cube(f, "ShutterL", new Vector3(-w * 0.5f - 0.26f, cy, zf - 0.025f), new Vector3(0.32f, h + 0.08f, 0.05f), shutter);
                Prims.Cube(f, "ShutterR", new Vector3(w * 0.5f + 0.26f, cy, zf - 0.025f), new Vector3(0.32f, h + 0.08f, 0.05f), shutter);
            }
            if (bare)
            {
                // Run-down blocks: a rust streak under some sills, a board over a broken pane.
                if (look.klass == "rundown")
                {
                    if (hash > 0.4f)
                        Prims.Cube(f, "Streak", new Vector3((hash - 0.5f) * w * 0.6f, cy - h * 0.5f - 0.42f, zf - 0.006f), new Vector3(0.1f + hash * 0.12f, 0.5f, 0.01f), MaterialCache.Hex("#5A4636"));
                    if (hash < 0.16f)
                        Prims.Cube(f, "Board", new Vector3(0f, cy, zf - 0.05f), new Vector3(w + 0.04f, h * 0.55f, 0.03f), MaterialCache.Get(WoodDark, SurfaceKind.Wood));
                }
                return;
            }
            if (hash > (look.klass == "humble" ? 0.8f : 0.45f))
            {
                // Flower box.
                float by = cy - h * 0.5f - 0.25f, bzc = zf - 0.15f;
                Prims.RoundedCube(f, "FlowerBox", new Vector3(0f, by, bzc), new Vector3(w + 0.06f, 0.17f, 0.2f), 0.03f, MaterialCache.Get(WoodDark, SurfaceKind.Wood));
                Color[] petals = { Accents[7], Accents[2], Accents[0], White, Accents[6] };
                if (Snowy) Prims.RoundedCube(f, "BoxSnow", new Vector3(0f, by + 0.12f, bzc), new Vector3(w + 0.02f, 0.1f, 0.19f), 0.04f, MaterialCache.Get(Snow));
                for (int k = 0; k < 4 && !Snowy; k++)
                {
                    float px = (k - 1.5f) * (w / 4f), hk = Prims.Hash(hash * 31f + k, k * 1.7f, 93);
                    // Bevelled mounds of leaves and plain little boxes for the blooms: at a few centimetres nothing rounder shows.
                    Prims.RoundedCube(f, "Leaves", new Vector3(px, by + 0.13f + hk * 0.03f, bzc), new Vector3(0.24f, 0.15f, 0.2f), 0.06f, MaterialCache.Shade(Greens[k % 4], 0.95f + hk * 0.1f));
                    Prims.Cube(f, "Bloom", new Vector3(px + (hk - 0.5f) * 0.1f, by + 0.22f + hk * 0.03f, bzc - 0.03f), new Vector3(0.09f, 0.08f, 0.09f), petals[(k + (int)(hash * 5f)) % 5]);
                }
            }
        }

        /// <summary>Door frame and leaves, authored in the door's wall frame. Leaves stand open into the room so the doorway stays clear.</summary>
        static void Door(Transform f, float width, Look look)
        {
            float T = WallThickness, half = width * 0.5f;
            var trim = look.trimMat;
            Prims.Cube(f, "FrameA", new Vector3(-half + 0.045f, DoorHeight * 0.5f, 0f), new Vector3(0.09f, DoorHeight, T + 0.08f), trim);
            Prims.Cube(f, "FrameB", new Vector3(half - 0.045f, DoorHeight * 0.5f, 0f), new Vector3(0.09f, DoorHeight, T + 0.08f), trim);
            Prims.Cube(f, "FrameTop", new Vector3(0f, DoorHeight + 0.045f, 0f), new Vector3(width + 0.02f, 0.09f, T + 0.08f), trim);

            bool twin = width >= 1.8f;
            float lw = twin ? (width - 0.2f) * 0.5f : width - 0.2f, lh = DoorHeight - 0.06f;
            for (int k = 0; k < (twin ? 2 : 1); k++)
            {
                float dir = k == 0 ? 1f : -1f;   // leaf extends towards +X from the left jamb, -X from the right one
                var hinge = Prims.Empty(f, "Leaf", new Vector3(-dir * (half - 0.1f), 0f, T * 0.5f - 0.02f)).transform;
                hinge.localRotation = Quaternion.Euler(0f, -dir * 80f, 0f);   // swung 80 degrees into the room
                float cx = dir * lw * 0.5f, cy = 0.03f + lh * 0.5f;
                if (look.facade == Facade.Home)
                {
                    Prims.Cube(hinge, "Body", new Vector3(cx, cy, 0f), new Vector3(lw, lh, 0.05f), MaterialCache.Get(look.door, SurfaceKind.Wood));
                    var panel = MaterialCache.Get(MaterialCache.Shade(look.door, 0.86f), SurfaceKind.Wood);
                    Prims.RoundedCube(hinge, "PanelTop", new Vector3(cx, cy + lh * 0.2f, 0f), new Vector3(lw - 0.24f, lh * 0.36f, 0.066f), 0.012f, panel);
                    Prims.RoundedCube(hinge, "PanelLow", new Vector3(cx, cy - lh * 0.24f, 0f), new Vector3(lw - 0.24f, lh * 0.32f, 0.066f), 0.012f, panel);
                    Prims.Bead(hinge, "Knob", new Vector3(dir * (lw - 0.09f), 1.0f, 0f), new Vector3(0.075f, 0.075f, 0.15f), Brass);
                }
                else
                {
                    // Glazed door: a frame around one tall pane and a push bar on both faces.
                    Prims.Cube(hinge, "Body", new Vector3(cx, cy, 0f), new Vector3(lw, lh, 0.045f), look.trimMat);
                    Prims.Cube(hinge, "Pane", new Vector3(cx, cy + 0.12f, 0f), new Vector3(lw - 0.2f, lh - 0.56f, 0.052f), look.glassMat);
                    Prims.Cube(hinge, "Bar", new Vector3(cx, 1.02f, 0f), new Vector3(lw - 0.24f, 0.045f, 0.11f), Metal);
                }
            }
        }

        /// <summary>What hangs around a street-facing door: shop awning or house porch, a wall lamp and the house number.</summary>
        // ------------------------------------------------------------------ architecture by social class

        /// <summary>A strip standing proud of one of the two visible walls (south or west), broken where the door is.</summary>
        static void Band(Transform root, string name, bool south, float line, float a, float b, bool hasDoor, float g0, float g1, float y, float h, float proud, Material mat)
        {
            float face = line - WallThickness * 0.5f - proud * 0.5f;
            for (int part = 0; part < 2; part++)
            {
                float p0 = part == 0 ? a : (hasDoor ? g1 + 0.12f : b), p1 = part == 0 ? (hasDoor ? g0 - 0.12f : b) : b;
                float len = p1 - p0, mid = (p0 + p1) * 0.5f;
                if (len < 0.1f) continue;
                Prims.Cube(root, name, south ? new Vector3(mid, y, face) : new Vector3(face, y, mid), south ? new Vector3(len, h, proud) : new Vector3(proud, h, len), mat);
            }
        }

        /// <summary>Alternating long and short stones up a corner.</summary>
        static void Quoins(Transform root, float x, float z, float H, Material mat)
        {
            int n = Mathf.Max(3, Mathf.FloorToInt((H - 0.3f) / 0.42f));
            for (int k = 0; k < n; k++)
            {
                float s = k % 2 == 0 ? 0.42f : 0.3f;
                Prims.RoundedCube(root, "Quoin", new Vector3(x, 0.3f + k * 0.42f, z), new Vector3(s, 0.3f, s), 0.02f, mat);
            }
        }

        /// <summary>
        /// What tells a neighbourhood's class from the street, on the two walls the camera sees: exposed brick and bare
        /// render downhill, patched and tagged walls by the docks, stone and quoins in the old town, dentils and a stone
        /// base uptown, dark bands on the modern boxes of the hill.
        /// </summary>
        static void ClassDetails(Transform south, Transform west, BuildingDef b, Look look, float wx0, float wx1, float wz0, float wz1, string side, float g0, float g1)
        {
            float T = WallThickness, H = look.height;
            float sa = wx0 - T * 0.5f, sb = wx1 + T * 0.5f, wa = wz0 - T * 0.5f, wb = wz1 + T * 0.5f;
            bool ds = side == "S", dw = side == "W";
            float h1 = Prims.Hash(b.x * 3.1f, b.z * 1.9f, 301), h2 = Prims.Hash(b.z * 2.7f, b.x * 1.3f, 302);
            var stone = MaterialCache.Get(Curb, SurfaceKind.Stone);
            switch (look.klass)
            {
                case "humble":
                {
                    // Half the houses never got their render finished: a brick skirt shows; the rest have a painted dado.
                    var skirt = h1 < 0.5f ? MaterialCache.Get(Terracotta, SurfaceKind.Brick) : MaterialCache.Get(MaterialCache.Shade(look.wall, 0.78f), SurfaceKind.Plaster);
                    float h = h1 < 0.5f ? 0.7f : 0.5f;
                    Band(south, "Skirt", true, wz0, sa, sb, ds, g0, g1, h * 0.5f, h, 0.03f, skirt);
                    Band(west, "Skirt", false, wx0, wa, wb, dw, g0, g1, h * 0.5f, h, 0.03f, skirt);
                    break;
                }
                case "rundown":
                {
                    var damp = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.62f), SurfaceKind.Concrete);
                    Band(south, "Damp", true, wz0, sa, sb, ds, g0, g1, 0.2f, 0.4f, 0.02f, damp);
                    Band(west, "Damp", false, wx0, wa, wb, dw, g0, g1, 0.2f, 0.4f, 0.02f, damp);
                    // Patches of new render that never got painted, and a tag sprayed low on the wall.
                    var patch = MaterialCache.Get(MaterialCache.Shade(look.wall, 1.18f), SurfaceKind.Plaster);
                    float len = sb - sa;
                    for (int k = 0; k < 3; k++)
                    {
                        float t = Prims.Hash(b.x + k * 7.3f, b.z, 310 + k);
                        float px = sa + 0.6f + t * (len - 1.6f);
                        if (ds && px > g0 - 0.8f && px < g1 + 0.8f) continue;
                        Prims.Cube(south, "Patch", new Vector3(px, 0.55f + 0.25f * Prims.Hash(k, b.x, 320), wz0 - T * 0.5f - 0.012f), new Vector3(0.5f + t * 0.5f, 0.35f + t * 0.2f, 0.024f), patch);
                    }
                    if (h2 < 0.7f)
                    {
                        Color[] spray = { MaterialCache.Hex("#D64550"), MaterialCache.Hex("#3D7EC9"), MaterialCache.Hex("#E8B830"), MaterialCache.Hex("#2E2A33"), MaterialCache.Hex("#58A65C") };
                        float tx = wa + 0.8f + h1 * Mathf.Max(0.1f, wb - wa - 3f);
                        if (!(dw && tx + 1.6f > g0 - 0.3f && tx < g1 + 0.3f))
                            for (int k = 0; k < 4; k++)
                                Prims.RoundedCube(west, "Tag", new Vector3(wx0 - T * 0.5f - 0.012f, 0.42f + (k % 2) * 0.24f, tx + k * 0.36f), new Vector3(0.024f, 0.34f, 0.5f), 0.01f, spray[(k + (int)(h2 * 50f)) % spray.Length]);
                    }
                    break;
                }
                case "townhouse":
                {
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.35f, 0.7f, 0.05f, stone);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.35f, 0.7f, 0.05f, stone);
                    Band(south, "Cornice", true, wz0, sa, sb, false, 0f, 0f, H - 0.3f, 0.14f, 0.09f, stone);
                    Band(west, "Cornice", false, wx0, wa, wb, false, 0f, 0f, H - 0.3f, 0.14f, 0.09f, stone);
                    Quoins(south, sa + 0.02f, wa + 0.02f, H, stone);
                    Quoins(south, sb - 0.02f, wa + 0.02f, H, stone);
                    Quoins(west, sa + 0.02f, wb - 0.02f, H, stone);
                    break;
                }
                case "cottage":
                {
                    var rock = MaterialCache.Get(MaterialCache.Hex("#A9A49A"), SurfaceKind.Stone);
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.25f, 0.5f, 0.05f, rock);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.25f, 0.5f, 0.05f, rock);
                    // Flower tubs by the corners.
                    for (int k = 0; k < 2; k++)
                    {
                        var p = new Vector3(k == 0 ? sa + 0.6f : sb - 0.6f, 0f, wa - 0.35f);
                        if (ds && p.x > g0 - 0.6f && p.x < g1 + 0.6f) continue;
                        Prims.RoundedCube(south, "Tub", p + Vector3.up * 0.2f, new Vector3(0.7f, 0.34f, 0.4f), 0.04f, MaterialCache.Get(WoodDark, SurfaceKind.Wood));
                        Prims.Ball(south, "Flowers", p + Vector3.up * 0.46f, new Vector3(0.66f, 0.3f, 0.4f), k == 0 ? MaterialCache.Hex("#E36C8E") : MaterialCache.Hex("#F2C14E"));
                    }
                    break;
                }
                case "villa":
                {
                    var pale = MaterialCache.Get(MaterialCache.Hex("#EDE6D6"), SurfaceKind.Stone);
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.3f, 0.6f, 0.06f, pale);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.3f, 0.6f, 0.06f, pale);
                    Band(south, "Cornice", true, wz0, sa, sb, false, 0f, 0f, H - 0.28f, 0.2f, 0.12f, pale);
                    Band(west, "Cornice", false, wx0, wa, wb, false, 0f, 0f, H - 0.28f, 0.2f, 0.12f, pale);
                    // Dentils under the cornice.
                    for (float x = sa + 0.2f; x < sb - 0.1f; x += 0.36f) Prims.Cube(south, "Dentil", new Vector3(x, H - 0.45f, wa - 0.04f), new Vector3(0.14f, 0.12f, 0.08f), pale);
                    for (float z = wa + 0.2f; z < wb - 0.1f; z += 0.36f) Prims.Cube(west, "Dentil", new Vector3(sa - 0.04f, H - 0.45f, z), new Vector3(0.08f, 0.12f, 0.14f), pale);
                    Quoins(south, sa + 0.02f, wa + 0.02f, H, pale);
                    Quoins(south, sb - 0.02f, wa + 0.02f, H, pale);
                    Quoins(west, sa + 0.02f, wb - 0.02f, H, pale);
                    break;
                }
                case "coastal":
                {
                    // A dado in the house's colour, a thin band of it under the eaves, and what the sea leaves at the
                    // door: clay pots, a coil of rope and buoys hung on the side wall.
                    var paint = MaterialCache.Get(look.trim, SurfaceKind.Plaster);
                    Band(south, "Dado", true, wz0, sa, sb, ds, g0, g1, 0.4f, 0.8f, 0.03f, paint);
                    Band(west, "Dado", false, wx0, wa, wb, dw, g0, g1, 0.4f, 0.8f, 0.03f, paint);
                    Band(south, "Frieze", true, wz0, sa, sb, false, 0f, 0f, H - 0.16f, 0.12f, 0.03f, paint);
                    Band(west, "Frieze", false, wx0, wa, wb, false, 0f, 0f, H - 0.16f, 0.12f, 0.03f, paint);
                    var clay = MaterialCache.Get(Terracotta, SurfaceKind.Plaster);
                    for (int k = 0; k < 2; k++)
                    {
                        float px = k == 0 ? sa + 0.55f : sb - 0.55f;
                        if (ds && px > g0 - 0.7f && px < g1 + 0.7f) continue;
                        float hk = Prims.Hash(b.x + k * 3.7f, b.z, 331);
                        Prims.Cylinder(south, "Pot", new Vector3(px, 0.2f, wa - 0.34f), 0.4f, 0.4f, clay, 10);
                        Prims.Ball(south, "PotPlant", new Vector3(px, 0.58f, wa - 0.34f), new Vector3(0.6f, 0.5f + hk * 0.2f, 0.6f), hk < 0.5f ? Greens[1] : MaterialCache.Hex("#D9567A"));
                    }
                    if (h2 < 0.6f)
                    {
                        Color[] floats = { MaterialCache.Hex("#E8612C"), MaterialCache.Hex("#F2C230"), MaterialCache.Hex("#F4F1E6") };
                        float tz = wa + 0.9f + h1 * Mathf.Max(0.1f, wb - wa - 2.6f);
                        if (!(dw && tz + 1.2f > g0 - 0.3f && tz - 0.2f < g1 + 0.3f))
                        {
                            Prims.Cube(west, "NetLine", new Vector3(wx0 - T * 0.5f - 0.03f, 1.7f, tz + 0.5f), new Vector3(0.03f, 0.03f, 1.3f), MaterialCache.Hex("#8A7A62"));
                            for (int k = 0; k < 3; k++)
                                Prims.Bead(west, "Float", new Vector3(wx0 - T * 0.5f - 0.1f, 1.52f - (k % 2) * 0.1f, tz + k * 0.5f), new Vector3(0.2f, 0.26f, 0.2f), floats[(k + (int)(h1 * 9f)) % 3]);
                        }
                    }
                    break;
                }
                case "resort":
                {
                    // A base of pale sandstone, a stripe of the building's colour under the parapet and planters of
                    // broad-leaved plants along the front.
                    var sandstone = MaterialCache.Get(MaterialCache.Hex("#E6D5B0"), SurfaceKind.Stone);
                    var paint = MaterialCache.Get(look.trim, SurfaceKind.Plaster);
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.3f, 0.6f, 0.05f, sandstone);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.3f, 0.6f, 0.05f, sandstone);
                    Band(south, "Stripe", true, wz0, sa, sb, false, 0f, 0f, H - 0.2f, 0.22f, 0.04f, paint);
                    Band(west, "Stripe", false, wx0, wa, wb, false, 0f, 0f, H - 0.2f, 0.22f, 0.04f, paint);
                    for (float x = sa + 1.1f; x < sb - 0.9f; x += 3.2f)
                    {
                        if (ds && x > g0 - 1.3f && x < g1 + 1.3f) continue;
                        float hk = Prims.Hash(x, b.z, 337);
                        Prims.RoundedCube(south, "Planter", new Vector3(x, 0.22f, wa - 0.36f), new Vector3(1.5f, 0.44f, 0.5f), 0.04f, sandstone);
                        for (int k = 0; k < 3; k++)
                            Prims.Ball(south, "Leaves", new Vector3(x + (k - 1) * 0.45f, 0.62f + (k % 2) * 0.12f + hk * 0.1f, wa - 0.36f), new Vector3(0.6f, 0.55f, 0.5f), MaterialCache.Shade(Greens[(k + (int)(hk * 4f)) % 4], 0.95f + hk * 0.1f));
                    }
                    break;
                }
                case "modern":
                {
                    var dark = MaterialCache.Get(MaterialCache.Hex("#2E3033"));
                    Band(south, "Plinth", true, wz0, sa, sb, ds, g0, g1, 0.12f, 0.24f, 0.04f, dark);
                    Band(west, "Plinth", false, wx0, wa, wb, dw, g0, g1, 0.12f, 0.24f, 0.04f, dark);
                    // A deep dark fascia that oversails the walls, and a timber-clad panel on the long wall.
                    Band(south, "Fascia", true, wz0, sa - 0.25f, sb + 0.25f, false, 0f, 0f, H - 0.16f, 0.32f, 0.5f, dark);
                    Band(west, "Fascia", false, wx0, wa - 0.25f, wb + 0.25f, false, 0f, 0f, H - 0.16f, 0.32f, 0.5f, dark);
                    var timber = MaterialCache.Get(Wood, SurfaceKind.Wood);
                    float w = Mathf.Min(2.4f, (sb - sa) * 0.22f), x0 = h1 < 0.5f ? sa + 0.15f : sb - 0.15f - w;
                    if (!(ds && x0 + w > g0 - 0.3f && x0 < g1 + 0.3f))
                        for (float x = x0 + 0.06f; x < x0 + w; x += 0.2f) Prims.Cube(south, "Slat", new Vector3(x, H * 0.5f, wa - 0.035f), new Vector3(0.12f, H - 0.5f, 0.05f), timber);
                    break;
                }
                case "alpine":
                {
                    // A chalet: rough stone to the knee, white render, and dark boards from the window heads to the eaves.
                    var rock = MaterialCache.Get(MaterialCache.Hex("#9C9A94"), SurfaceKind.Stone);
                    var timber = MaterialCache.Get(look.trim, SurfaceKind.Planks);
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.32f, 0.64f, 0.06f, rock);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.32f, 0.64f, 0.06f, rock);
                    float lo = 2.34f, hi = H - 0.16f;
                    if (hi - lo > 0.25f)
                    {
                        Band(south, "Boards", true, wz0, sa, sb, false, 0f, 0f, (lo + hi) * 0.5f, hi - lo, 0.05f, timber);
                        Band(west, "Boards", false, wx0, wa, wb, false, 0f, 0f, (lo + hi) * 0.5f, hi - lo, 0.05f, timber);
                        Band(south, "Rail", true, wz0, sa, sb, false, 0f, 0f, lo, 0.1f, 0.09f, MaterialCache.Get(MaterialCache.Shade(look.trim, 0.8f)));
                        Band(west, "Rail", false, wx0, wa, wb, false, 0f, 0f, lo, 0.1f, 0.09f, MaterialCache.Get(MaterialCache.Shade(look.trim, 0.8f)));
                    }
                    // Half the chalets have a carved balcony across the front, under the boards.
                    if (look.hash > 0.5f && sb - sa >= 7f && hi - lo > 0.25f)
                    {
                        float bl = sb - sa - 1.2f, mid = (sa + sb) * 0.5f, face = wa, deep = 0.75f;
                        Prims.RoundedCube(south, "Balcony", new Vector3(mid, lo - 0.02f, face - deep * 0.5f), new Vector3(bl, 0.09f, deep), 0.02f, timber);
                        Prims.RoundedCube(south, "BalconyRail", new Vector3(mid, lo + 0.78f, face - deep + 0.04f), new Vector3(bl, 0.08f, 0.09f), 0.02f, timber);
                        for (float x = mid - bl * 0.5f + 0.2f; x < mid + bl * 0.5f - 0.1f; x += 0.4f)
                            Prims.Cube(south, "Baluster", new Vector3(x, lo + 0.39f, face - deep + 0.04f), new Vector3(0.24f, 0.7f, 0.035f), timber);
                        for (int k = -1; k <= 1; k += 2)
                        {
                            var bracket = Prims.Cube(south, "Bracket", new Vector3(mid + k * (bl * 0.5f - 0.3f), lo - 0.3f, face - deep * 0.42f), new Vector3(0.1f, 0.1f, deep * 1.1f), timber);
                            bracket.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                        }
                        if (Snowy) Prims.RoundedCube(south, "RailSnow", new Vector3(mid, lo + 0.85f, face - deep + 0.04f), new Vector3(bl - 0.1f, 0.07f, 0.11f), 0.03f, MaterialCache.Get(Snow));
                    }
                    break;
                }
                case "cabin":
                {
                    // Round logs: a dark joint between each course, the log ends crossing at the corners, and a
                    // fieldstone chimney up the side wall.
                    var joint = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.62f));
                    var log = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.94f), SurfaceKind.Wood);
                    var cut = MaterialCache.Get(MaterialCache.Hex("#D9B98C"), SurfaceKind.Wood);
                    const float course = 0.34f;
                    int courses = Mathf.FloorToInt((H - 0.2f) / course);
                    for (int k = 1; k <= courses; k++)
                    {
                        Band(south, "Joint", true, wz0, sa, sb, ds && k * course < DoorHeight + 0.1f, g0, g1, k * course, 0.035f, 0.012f, joint);
                        Band(west, "Joint", false, wx0, wa, wb, dw && k * course < DoorHeight + 0.1f, g0, g1, k * course, 0.035f, 0.012f, joint);
                    }
                    if (GraphicsQuality.RoofRelief)
                        for (int k = 0; k < courses; k++)
                        {
                            float y = (k + 0.5f) * course, d = course * 0.92f;
                            bool alongX = k % 2 == 0;
                            // South-west, south-east and north-west corners: the ends of the logs of the wall that runs through.
                            if (alongX)
                            {
                                Prims.MeshObject(south, "LogEnd", Prims.CylinderMesh(8), log, new Vector3(sa - 0.16f, y, wa + 0.12f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d, 0.36f, d));
                                Prims.MeshObject(south, "LogEnd", Prims.CylinderMesh(8), log, new Vector3(sb + 0.16f, y, wa + 0.12f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d, 0.36f, d));
                                Prims.MeshObject(south, "LogCut", Prims.CylinderMesh(8), cut, new Vector3(sa - 0.345f, y, wa + 0.12f), Quaternion.Euler(0f, 0f, 90f), new Vector3(d * 0.8f, 0.01f, d * 0.8f));
                            }
                            else
                            {
                                Prims.MeshObject(west, "LogEnd", Prims.CylinderMesh(8), log, new Vector3(sa + 0.12f, y, wa - 0.16f), Quaternion.Euler(90f, 0f, 0f), new Vector3(d, 0.36f, d));
                                Prims.MeshObject(west, "LogEnd", Prims.CylinderMesh(8), log, new Vector3(sa + 0.12f, y, wb + 0.16f), Quaternion.Euler(90f, 0f, 0f), new Vector3(d, 0.36f, d));
                                Prims.MeshObject(west, "LogCut", Prims.CylinderMesh(8), cut, new Vector3(sa + 0.12f, y, wa - 0.345f), Quaternion.Euler(90f, 0f, 0f), new Vector3(d * 0.8f, 0.01f, d * 0.8f));
                            }
                        }
                    // Firewood stacked against the west wall, below the window sills, under a board (and the snow that fell on it).
                    float cz = wa + (wb - wa) * (h1 < 0.5f ? 0.3f : 0.68f);
                    if (!(dw && cz + 1.1f > g0 - 0.3f && cz - 1.1f < g1 + 0.3f))
                    {
                        var wood = MaterialCache.Get(MaterialCache.Hex("#9A6B42"), SurfaceKind.Wood);
                        Prims.Cube(west, "Firewood", new Vector3(sa - 0.24f, 0.4f, cz), new Vector3(0.44f, 0.8f, 2f), wood);
                        Prims.Cube(west, "FirewoodPost", new Vector3(sa - 0.24f, 0.45f, cz - 1.04f), new Vector3(0.5f, 0.9f, 0.08f), log);
                        Prims.Cube(west, "FirewoodPost", new Vector3(sa - 0.24f, 0.45f, cz + 1.04f), new Vector3(0.5f, 0.9f, 0.08f), log);
                        Prims.Cube(west, "FirewoodLid", new Vector3(sa - 0.27f, 0.84f, cz), new Vector3(0.56f, 0.05f, 2.2f), Snowy ? MaterialCache.Get(Snow, SurfaceKind.Snow) : log);
                    }
                    break;
                }
                case "farmhouse":
                {
                    var rock = MaterialCache.Get(MaterialCache.Hex("#B4AEA2"), SurfaceKind.Stone);
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.2f, 0.4f, 0.05f, rock);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.2f, 0.4f, 0.05f, rock);
                    // The porch runs the whole front of the house: boards, turned posts, a rail and its own low roof.
                    var deck = MaterialCache.Get(MaterialCache.Hex("#B9A27E"), SurfaceKind.Planks);
                    var roofing = MaterialCache.Get(MaterialCache.Shade(look.roof, 0.92f), SurfaceKind.MetalPanel);
                    if (dw) Porch(west, false, wx0, wa, wb, true, g0, g1, 1.5f, 2.45f, deck, look.trimMat, roofing, true);
                    else Porch(south, true, wz0, sa, sb, ds, g0, g1, 1.5f, 2.45f, deck, look.trimMat, roofing, true);
                    break;
                }
                case "frontier":
                {
                    // Main Street: a boardwalk under a porch roof along the shop front, and a tall false front with a
                    // cornice hiding the gable behind it.
                    bool onWest = dw;
                    var deck = MaterialCache.Get(MaterialCache.Hex("#A98B66"), SurfaceKind.Planks);
                    var post = MaterialCache.Get(MaterialCache.Shade(look.trim, 0.92f), SurfaceKind.Wood);
                    var roofing = MaterialCache.Get(MaterialCache.Shade(look.roof, 0.95f), SurfaceKind.MetalPanel);
                    if (onWest) Porch(west, false, wx0, wa, wb, true, g0, g1, 1.6f, 2.6f, deck, post, roofing, false);
                    else Porch(south, true, wz0, sa, sb, ds, g0, g1, 1.6f, 2.6f, deck, post, roofing, false);
                    float a = onWest ? wa : sa, e = onWest ? wb : sb, mid = (a + e) * 0.5f, len = e - a, face = (onWest ? sa : wa) + 0.06f, up = 1.5f;
                    var root = onWest ? west : south;
                    var front = MaterialCache.Get(look.wall, SurfaceKind.Siding);
                    Vector3 P(float along, float y, float off) => onWest ? new Vector3(face + off, y, along) : new Vector3(along, y, face + off);
                    Vector3 S(float along, float y, float thick) => onWest ? new Vector3(thick, y, along) : new Vector3(along, y, thick);
                    Prims.Cube(root, "FalseFront", P(mid, H + up * 0.5f - 0.04f, 0f), S(len, up, 0.14f), front);
                    Prims.Cube(root, "FrontStep", P(mid, H + up + 0.22f, 0f), S(len * 0.46f, 0.52f, 0.14f), front);
                    Prims.RoundedCube(root, "Cornice", P(mid, H + up + 0.02f, -0.05f), S(len + 0.3f, 0.14f, 0.3f), 0.03f, look.trimMat);
                    Prims.RoundedCube(root, "CorniceTop", P(mid, H + up + 0.5f, -0.05f), S(len * 0.46f + 0.26f, 0.12f, 0.28f), 0.03f, look.trimMat);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        Prims.Cube(root, "FrontPost", P(mid + k * (len * 0.5f - 0.08f), H + up * 0.5f - 0.04f, -0.03f), S(0.16f, up, 0.16f), look.trimMat);
                        Prims.RoundedCube(root, "Corbel", P(mid + k * (len * 0.5f - 0.3f), H + up - 0.16f, -0.12f), S(0.14f, 0.24f, 0.2f), 0.03f, look.trimMat);
                    }
                    break;
                }
                case "barn":
                {
                    var rock = MaterialCache.Get(MaterialCache.Hex("#A9A398"), SurfaceKind.Stone);
                    Band(south, "Base", true, wz0, sa, sb, ds, g0, g1, 0.18f, 0.36f, 0.05f, rock);
                    Band(west, "Base", false, wx0, wa, wb, dw, g0, g1, 0.18f, 0.36f, 0.05f, rock);
                    Band(south, "Belt", true, wz0, sa, sb, false, 0f, 0f, H - 0.3f, 0.16f, 0.04f, look.trimMat);
                    Band(west, "Belt", false, wx0, wa, wb, false, 0f, 0f, H - 0.3f, 0.16f, 0.04f, look.trimMat);
                    // Battens over the joints of the boards.
                    var batten = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.84f));
                    for (float x = sa + 0.6f; x < sb - 0.3f; x += 0.6f)
                        if (!(ds && x > g0 - 0.2f && x < g1 + 0.2f)) Prims.Cube(south, "Batten", new Vector3(x, H * 0.5f + 0.1f, wa - 0.012f), new Vector3(0.05f, H - 0.75f, 0.024f), batten);
                    for (float z = wa + 0.6f; z < wb - 0.3f; z += 0.6f)
                        if (!(dw && z > g0 - 0.2f && z < g1 + 0.2f)) Prims.Cube(west, "Batten", new Vector3(sa - 0.012f, H * 0.5f + 0.1f, z), new Vector3(0.024f, H - 0.75f, 0.05f), batten);
                    break;
                }
            }
        }

        /// <summary>
        /// A porch along one of the two visible walls (south: outwards is -Z; west: outwards is -X): a plank deck, posts,
        /// a low roof leaning on the wall and, for a house, a rail between the posts except in front of the door.
        /// </summary>
        static void Porch(Transform root, bool south, float line, float a, float b, bool hasDoor, float g0, float g1, float depth, float height, Material deck, Material post, Material roofing, bool rail)
        {
            float face = line - WallThickness * 0.5f, mid = (a + b) * 0.5f, len = b - a, outer = face - depth;
            Vector3 P(float along, float y, float across) => south ? new Vector3(along, y, across) : new Vector3(across, y, along);
            Vector3 S(float along, float y, float across) => south ? new Vector3(along, y, across) : new Vector3(across, y, along);
            Prims.RoundedCube(root, "PorchDeck", P(mid, 0.09f, face - depth * 0.5f), S(len, 0.18f, depth), 0.02f, deck);
            float drop = 0.32f, tilt = Mathf.Atan2(drop, depth) * Mathf.Rad2Deg, run = Mathf.Sqrt(depth * depth + drop * drop) + 0.3f;
            var slab = Prims.RoundedCube(root, "PorchRoof", P(mid, height + drop * 0.5f + 0.05f, face - depth * 0.5f - 0.1f), S(len + 0.3f, 0.08f, run), 0.02f, roofing);
            slab.transform.localRotation = south ? Quaternion.Euler(-tilt, 0f, 0f) : Quaternion.Euler(0f, 0f, tilt);
            if (Snowy)
            {
                var snow = Prims.RoundedCube(root, "PorchSnow", P(mid, height + drop * 0.5f + 0.15f, face - depth * 0.5f - 0.06f), S(len + 0.16f, 0.13f, run - 0.2f), 0.05f, MaterialCache.Get(Snow, SurfaceKind.Snow), 2);
                snow.transform.localRotation = slab.transform.localRotation;
            }
            Prims.Cube(root, "PorchBeam", P(mid, height - 0.06f, outer + 0.08f), S(len + 0.1f, 0.14f, 0.12f), post);
            int n = Mathf.Max(2, Mathf.RoundToInt(len / 3f) + 1);
            float prev = float.NaN;
            for (int k = 0; k < n; k++)
            {
                float t = a + 0.12f + (len - 0.24f) * k / (n - 1);
                // No post in front of the doorway: it moves to the nearer jamb.
                if (hasDoor && t > g0 - 0.25f && t < g1 + 0.25f) t = t - g0 < g1 - t ? g0 - 0.3f : g1 + 0.3f;
                Prims.RoundedCube(root, "PorchPost", P(t, height * 0.5f + 0.06f, outer + 0.08f), S(0.13f, height - 0.12f, 0.13f), 0.02f, post);
                Prims.RoundedCube(root, "PostCap", P(t, height - 0.2f, outer + 0.08f), S(0.2f, 0.08f, 0.2f), 0.02f, post);
                if (rail && !float.IsNaN(prev) && !(hasDoor && prev < g1 && t > g0))
                {
                    float rm = (prev + t) * 0.5f, rl = t - prev - 0.13f;
                    Prims.Cube(root, "PorchRail", P(rm, 0.98f, outer + 0.08f), S(rl, 0.07f, 0.07f), post);
                    Prims.Cube(root, "PorchRailLow", P(rm, 0.34f, outer + 0.08f), S(rl, 0.05f, 0.05f), post);
                    for (float x = prev + 0.3f; x < t - 0.15f; x += 0.3f) Prims.Cube(root, "Spindle", P(x, 0.66f, outer + 0.08f), S(0.04f, 0.6f, 0.04f), post);
                }
                prev = t;
            }
        }

        /// <summary>Front door of a house, by class (authored in the door's wall frame: +X along the wall, -Z to the street).</summary>
        static void ClassEntrance(Transform f, float width, Look look)
        {
            float T = WallThickness, zf = -T * 0.5f, H = look.height, half = width * 0.5f;
            switch (look.klass)
            {
                case "humble":
                {
                    // A sheet of corrugated roofing on two thin posts.
                    if (H < 2.5f) return;
                    var tilt = Prims.Empty(f, "TinPorch", new Vector3(0f, 2.3f, zf)).transform;
                    tilt.localRotation = Quaternion.Euler(-9f, 0f, 0f);
                    float L = width + 0.9f, depth = 0.9f;
                    Prims.Cube(tilt, "Sheet", new Vector3(0f, 0f, -depth * 0.5f), new Vector3(L, 0.04f, depth), MaterialCache.Get(MaterialCache.Hex("#9AA3A8"), SurfaceKind.MetalPanel));
                    for (int s = -1; s <= 1; s += 2) Prims.Cube(f, "Post", new Vector3(s * (L * 0.5f - 0.08f), 1.08f, zf - depth + 0.1f), new Vector3(0.06f, 2.16f, 0.06f), Metal);
                    return;
                }
                case "rundown":
                    // A bare bulb over a door that has seen better days.
                    Prims.Cube(f, "BulbArm", new Vector3(half + 0.25f, 2.15f, zf - 0.1f), new Vector3(0.04f, 0.04f, 0.2f), MetalDark);
                    Prims.Bead(f, "Bulb", new Vector3(half + 0.25f, 2.06f, zf - 0.2f), new Vector3(0.14f, 0.16f, 0.14f), LampGlow);
                    Glow(look, f, new Vector3(half + 0.25f, 2.06f, zf - 0.2f), new Vector3(0.16f, 0.16f, 0.16f));
                    return;
                case "townhouse":
                {
                    var stone = MaterialCache.Get(Curb, SurfaceKind.Stone);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Prims.Cube(f, "Pilaster", new Vector3(s * (half + 0.2f), 1.15f, zf - 0.06f), new Vector3(0.24f, 2.3f, 0.12f), stone);
                        Prims.RoundedCube(f, "Bracket", new Vector3(s * (half + 0.2f), 2.38f, zf - 0.2f), new Vector3(0.18f, 0.22f, 0.36f), 0.03f, stone);
                    }
                    Prims.RoundedCube(f, "Hood", new Vector3(0f, 2.54f, zf - 0.3f), new Vector3(width + 1.0f, 0.12f, 0.62f), 0.03f, stone);
                    return;
                }
                case "villa":
                {
                    // Portico: four columns, an entablature and a stepped pediment.
                    var pale = MaterialCache.Get(MaterialCache.Hex("#F3EEE2"), SurfaceKind.Stone);
                    float L = width + 2.6f, depth = 1.7f, top = Mathf.Min(H - 0.35f, 2.9f);
                    Prims.RoundedCube(f, "PorticoFloor", new Vector3(0f, 0.07f, zf - depth * 0.5f), new Vector3(L + 0.3f, 0.14f, depth + 0.2f), 0.03f, pale);
                    foreach (float x in new[] { -L * 0.5f + 0.2f, -half - 0.35f, half + 0.35f, L * 0.5f - 0.2f })
                    {
                        Prims.Cylinder(f, "Column", new Vector3(x, 0.14f + (top - 0.14f) * 0.5f, zf - depth + 0.22f), 0.26f, top - 0.14f, pale, 14);
                        Prims.RoundedCube(f, "ColumnBase", new Vector3(x, 0.2f, zf - depth + 0.22f), new Vector3(0.38f, 0.12f, 0.38f), 0.02f, pale);
                        Prims.RoundedCube(f, "ColumnCap", new Vector3(x, top - 0.06f, zf - depth + 0.22f), new Vector3(0.38f, 0.12f, 0.38f), 0.02f, pale);
                    }
                    Prims.RoundedCube(f, "Entablature", new Vector3(0f, top + 0.14f, zf - depth * 0.5f), new Vector3(L + 0.2f, 0.28f, depth + 0.1f), 0.03f, pale);
                    Prims.RoundedCube(f, "Pediment1", new Vector3(0f, top + 0.37f, zf - depth * 0.5f), new Vector3(L * 0.7f, 0.18f, depth), 0.03f, pale);
                    Prims.RoundedCube(f, "Pediment2", new Vector3(0f, top + 0.53f, zf - depth * 0.5f), new Vector3(L * 0.36f, 0.14f, depth * 0.9f), 0.03f, pale);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Prims.Bead(f, "Lantern", new Vector3(s * (half + 0.35f), 2.0f, zf - 0.14f), new Vector3(0.18f, 0.26f, 0.18f), LampGlow);
                        Glow(look, f, new Vector3(s * (half + 0.35f), 2.0f, zf - 0.14f), new Vector3(0.2f, 0.26f, 0.2f));
                    }
                    return;
                }
                case "coastal":
                {
                    // A little porch of clay tiles on two timber posts, and a lantern.
                    if (H < 2.5f) return;
                    var timber = MaterialCache.Get(WoodDark, SurfaceKind.Wood);
                    var tiles = MaterialCache.Get(look.roof, SurfaceKind.RoofTile);
                    float L = width + 1.3f, depth = 1.2f;
                    var tilt = Prims.Empty(f, "TilePorch", new Vector3(0f, 2.42f, zf)).transform;
                    tilt.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    Prims.Cube(tilt, "Tiles", new Vector3(0f, 0f, -depth * 0.5f), new Vector3(L, 0.09f, depth), tiles);
                    Prims.Cube(tilt, "Rafter", new Vector3(0f, -0.08f, -depth * 0.5f), new Vector3(L - 0.2f, 0.07f, depth - 0.1f), timber);
                    for (int s = -1; s <= 1; s += 2) Prims.Cube(f, "Post", new Vector3(s * (L * 0.5f - 0.1f), 1.02f, zf - depth + 0.14f), new Vector3(0.1f, 2.04f, 0.1f), timber);
                    Prims.Bead(f, "Lantern", new Vector3(half + 0.3f, 1.95f, zf - 0.12f), new Vector3(0.16f, 0.22f, 0.16f), LampGlow);
                    Glow(look, f, new Vector3(half + 0.3f, 1.95f, zf - 0.12f), new Vector3(0.18f, 0.22f, 0.18f));
                    return;
                }
                case "resort":
                {
                    // A striped canvas awning on two poles and a palm in a tub on each side of the door.
                    var canvas = MaterialCache.Get(look.trim);
                    var white = MaterialCache.Get(MaterialCache.Hex("#FBF8F1"));
                    float L = width + 1.8f, depth = 1.5f, y = Mathf.Min(H - 0.45f, 2.55f);
                    var tilt = Prims.Empty(f, "Awning", new Vector3(0f, y, zf)).transform;
                    tilt.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                    int stripes = Mathf.Max(4, Mathf.RoundToInt(L / 0.36f));
                    for (int k = 0; k < stripes; k++)
                        Prims.Cube(tilt, "Stripe", new Vector3(-L * 0.5f + (k + 0.5f) * L / stripes, 0f, -depth * 0.5f), new Vector3(L / stripes, 0.04f, depth), k % 2 == 0 ? canvas : white);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Prims.Cube(f, "Pole", new Vector3(s * (L * 0.5f - 0.06f), (y - 0.26f) * 0.5f, zf - depth + 0.08f), new Vector3(0.05f, y - 0.26f, 0.05f), Metal);
                        var tub = new Vector3(s * (half + 0.75f), 0f, zf - 0.45f);
                        Prims.Cylinder(f, "Tub", tub + Vector3.up * 0.22f, 0.5f, 0.44f, MaterialCache.Get(MaterialCache.Hex("#E6D5B0"), SurfaceKind.Stone), 10);
                        Prims.Cylinder(f, "Stem", tub + Vector3.up * 0.85f, 0.09f, 0.9f, MaterialCache.Get(WoodDark, SurfaceKind.Wood), 6);
                        for (int k = 0; k < 5; k++)
                        {
                            var frond = Prims.Sphere(f, "Frond", tub + new Vector3(Mathf.Cos(k * 1.257f) * 0.32f, 1.34f, Mathf.Sin(k * 1.257f) * 0.32f), new Vector3(0.8f, 0.1f, 0.22f), Greens[k % 4]);
                            frond.transform.localRotation = Quaternion.Euler(0f, -k * 72f, -18f);
                        }
                    }
                    return;
                }
                case "alpine":
                {
                    // A little pitched hood on two timber struts (the houses with a balcony have that over the door instead).
                    if (look.hash > 0.5f || H < 2.6f) return;
                    var timber = MaterialCache.Get(look.trim, SurfaceKind.Planks);
                    float L = width + 1.1f, depth = 0.95f;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var leaf = Prims.Cube(f, "HoodLeaf", new Vector3(s * L * 0.24f, 2.56f, zf - depth * 0.5f), new Vector3(L * 0.56f, 0.07f, depth), timber);
                        leaf.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 24f);
                        if (Snowy)
                        {
                            var snow = Prims.RoundedCube(f, "HoodSnow", new Vector3(s * L * 0.24f, 2.66f, zf - depth * 0.5f), new Vector3(L * 0.54f, 0.12f, depth - 0.06f), 0.05f, MaterialCache.Get(Snow, SurfaceKind.Snow), 2);
                            snow.transform.localRotation = Quaternion.Euler(0f, 0f, -s * 24f);
                        }
                        var strut = Prims.Cube(f, "HoodStrut", new Vector3(s * (half + 0.3f), 2.1f, zf - depth * 0.45f), new Vector3(0.09f, 0.09f, depth * 1.15f), timber);
                        strut.transform.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                    }
                    Prims.Cube(f, "Lantern", new Vector3(half + 0.42f, 1.85f, zf - 0.09f), new Vector3(0.14f, 0.22f, 0.14f), LampGlow);
                    Glow(look, f, new Vector3(half + 0.42f, 1.85f, zf - 0.1f), new Vector3(0.16f, 0.24f, 0.16f));
                    return;
                }
                case "cabin":
                {
                    // A plank stoop under a shed roof on two log posts, and a lantern by the door.
                    var log = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.9f), SurfaceKind.Wood);
                    float L = width + 1.6f, depth = 1.3f;
                    Prims.RoundedCube(f, "Stoop", new Vector3(0f, 0.1f, zf - depth * 0.5f), new Vector3(L, 0.2f, depth), 0.02f, MaterialCache.Get(MaterialCache.Hex("#A98B66"), SurfaceKind.Planks));
                    for (int s = -1; s <= 1; s += 2) Prims.Cylinder(f, "StoopPost", new Vector3(s * (L * 0.5f - 0.12f), 1.25f, zf - depth + 0.12f), 0.16f, 2.3f, log, 8);
                    var shed = Prims.RoundedCube(f, "StoopRoof", new Vector3(0f, 2.5f, zf - depth * 0.5f), new Vector3(L + 0.3f, 0.08f, depth + 0.35f), 0.02f, MaterialCache.Get(MaterialCache.Shade(look.wall, 0.7f), SurfaceKind.Planks));
                    shed.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    if (Snowy)
                    {
                        var snow = Prims.RoundedCube(f, "StoopSnow", new Vector3(0f, 2.61f, zf - depth * 0.5f + 0.02f), new Vector3(L + 0.2f, 0.14f, depth + 0.2f), 0.06f, MaterialCache.Get(Snow, SurfaceKind.Snow), 2);
                        snow.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
                    }
                    Prims.Cube(f, "Lantern", new Vector3(half + 0.35f, 1.8f, zf - 0.09f), new Vector3(0.14f, 0.22f, 0.14f), LampGlow);
                    Glow(look, f, new Vector3(half + 0.35f, 1.8f, zf - 0.1f), new Vector3(0.16f, 0.24f, 0.16f));
                    return;
                }
                case "farmhouse":
                    // The porch is built with the walls; here only the lamp over the door.
                    Prims.Cube(f, "Lantern", new Vector3(0f, 2.24f, zf - 0.1f), new Vector3(0.2f, 0.16f, 0.16f), LampGlow);
                    Glow(look, f, new Vector3(0f, 2.24f, zf - 0.11f), new Vector3(0.22f, 0.18f, 0.18f));
                    return;
                case "frontier":
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Prims.Cube(f, "Lantern", new Vector3(s * (half + 0.4f), 2.0f, zf - 0.1f), new Vector3(0.14f, 0.24f, 0.14f), LampGlow);
                        Glow(look, f, new Vector3(s * (half + 0.4f), 2.0f, zf - 0.11f), new Vector3(0.16f, 0.26f, 0.16f));
                    }
                    return;
                case "barn":
                {
                    // Sliding doors on a rail, drawn back to each side of the opening, each with its white cross brace.
                    var board = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.9f), SurfaceKind.Planks);
                    float lw = Mathf.Max(0.9f, half + 0.1f), lh = DoorHeight + 0.25f;
                    Prims.Cube(f, "DoorRail", new Vector3(0f, lh + 0.12f, zf - 0.08f), new Vector3(width + lw * 2f + 0.5f, 0.08f, 0.08f), MetalDark);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float cx = s * (half + lw * 0.5f + 0.06f);
                        Prims.Cube(f, "BarnDoor", new Vector3(cx, lh * 0.5f + 0.04f, zf - 0.05f), new Vector3(lw, lh, 0.06f), board);
                        Prims.Cube(f, "DoorTop", new Vector3(cx, lh - 0.02f, zf - 0.09f), new Vector3(lw, 0.12f, 0.03f), look.trimMat);
                        Prims.Cube(f, "DoorLow", new Vector3(cx, 0.1f, zf - 0.09f), new Vector3(lw, 0.12f, 0.03f), look.trimMat);
                        Prims.Cube(f, "DoorL", new Vector3(cx - lw * 0.5f + 0.06f, lh * 0.5f + 0.04f, zf - 0.09f), new Vector3(0.12f, lh, 0.03f), look.trimMat);
                        Prims.Cube(f, "DoorR", new Vector3(cx + lw * 0.5f - 0.06f, lh * 0.5f + 0.04f, zf - 0.09f), new Vector3(0.12f, lh, 0.03f), look.trimMat);
                        float diag = Mathf.Sqrt(lw * lw + lh * lh) - 0.2f, ang = Mathf.Atan2(lh, lw) * Mathf.Rad2Deg;
                        for (int x = -1; x <= 1; x += 2)
                        {
                            var brace = Prims.Cube(f, "Brace", new Vector3(cx, lh * 0.5f + 0.04f, zf - 0.088f), new Vector3(diag, 0.1f, 0.028f), look.trimMat);
                            brace.transform.localRotation = Quaternion.Euler(0f, 0f, x * ang);
                        }
                    }
                    Prims.Cube(f, "Lantern", new Vector3(0f, lh + 0.42f, zf - 0.1f), new Vector3(0.22f, 0.2f, 0.16f), LampGlow);
                    Glow(look, f, new Vector3(0f, lh + 0.42f, zf - 0.11f), new Vector3(0.24f, 0.22f, 0.18f));
                    return;
                }
                case "modern":
                {
                    // A thin cantilevered slab and a full-height timber fin beside the door.
                    var dark = MaterialCache.Get(MaterialCache.Hex("#2E3033"));
                    float y = Mathf.Min(H - 0.5f, 2.6f);
                    Prims.Cube(f, "Slab", new Vector3(0.3f, y, zf - 0.8f), new Vector3(width + 2.2f, 0.1f, 1.6f), dark);
                    var timber = MaterialCache.Get(Wood, SurfaceKind.Wood);
                    Prims.Cube(f, "Fin", new Vector3(-half - 0.5f, y * 0.5f, zf - 0.7f), new Vector3(0.12f, y, 1.4f), timber);
                    Prims.Cube(f, "Light", new Vector3(0f, y - 0.06f, zf - 0.7f), new Vector3(width * 0.8f, 0.02f, 0.1f), LampGlow);
                    Glow(look, f, new Vector3(0f, y - 0.07f, zf - 0.7f), new Vector3(width * 0.8f, 0.012f, 0.1f));
                    return;
                }
            }
        }

        /// <summary>
        /// Inner walls of a home (hall, kitchen, bedrooms, bathroom). They are drawn waist-high, like the outer walls of an
        /// open building, so every room stays visible from the fixed camera; the gaps between them are the doorways.
        /// </summary>
        static void Partitions(Transform room, BuildingDef b, Look look)
        {
            const float PH = 1.15f, PT = 0.22f, Y0 = 0.045f;
            var taken = new bool[b.w * b.d];
            foreach (var wl in b.walls)
                for (int z = wl.z; z < wl.z + wl.d; z++)
                    for (int x = wl.x; x < wl.x + wl.w; x++)
                        if (x >= 0 && z >= 0 && x < b.w && z < b.d) taken[z * b.w + x] = true;
            System.Func<int, int, bool> solid = (x, z) => x < 1 || z < 1 || x > b.w - 2 || z > b.d - 2 || taken[z * b.w + x];
            var cap = MaterialCache.Get(MaterialCache.Shade(look.trim, 0.9f));
            foreach (var wl in b.walls)
            {
                bool alongX = wl.w >= wl.d;
                Vector3 center, size;
                if ((alongX ? wl.d : wl.w) > 1)
                {
                    center = new Vector3(b.x + wl.x + wl.w * 0.5f, Y0 + PH * 0.5f, b.z + wl.z + wl.d * 0.5f);
                    size = new Vector3(wl.w, PH, wl.d);
                }
                else
                {
                    // One cell wide: a thin wall down the middle of its cells, running on into whatever it meets.
                    float a0 = alongX ? wl.x : wl.z, a1 = alongX ? wl.x + wl.w : wl.z + wl.d;
                    if (alongX ? solid(wl.x - 1, wl.z) : solid(wl.x, wl.z - 1)) a0 -= 0.5f;
                    if (alongX ? solid(wl.x + wl.w, wl.z) : solid(wl.x, wl.z + wl.d)) a1 += 0.5f;
                    float mid = (a0 + a1) * 0.5f, len = a1 - a0, line = (alongX ? wl.z : wl.x) + 0.5f;
                    center = alongX ? new Vector3(b.x + mid, Y0 + PH * 0.5f, b.z + line) : new Vector3(b.x + line, Y0 + PH * 0.5f, b.z + mid);
                    size = alongX ? new Vector3(len, PH, PT) : new Vector3(PT, PH, len);
                }
                Prims.Cube(room, "Partition", center, size, look.innerMat);
                Prims.Cube(room, "PartitionCap", center + Vector3.up * (PH * 0.5f + 0.02f), new Vector3(size.x + 0.05f, 0.04f, size.z + 0.05f), cap);
                NoShadowCast(Prims.Cube(room, "PartitionSkirt", new Vector3(center.x, Y0 + 0.05f, center.z), new Vector3(size.x + 0.03f, 0.1f, size.z + 0.03f), look.trimMat));
            }
        }

        static void DoorDressing(Transform f, float width, Look look, bool commercial, BuildingDef b, string use, string district)
        {
            float T = WallThickness, zf = -T * 0.5f, H = look.height;
            if (look.klass == "frontier" || look.klass == "barn") { ClassEntrance(f, width, look); return; }   // the porch (or the barn doors) is the whole dressing
            if (look.klass != "" && look.klass != "cottage" && !commercial) { ClassEntrance(f, width, look); return; }
            if (look.style != "" && H >= 2.6f) EntranceCanopy(f, width, look);
            else if(commercial && H>=2.5f && use!="bakery" && use!="pizzeria" && use!="cafe" && use!="ice_cream")
            {
                bool workshop=district=="industrial" || district=="pobre" || district=="gangue";
                bool timber=use=="bar" || use=="restaurant" || use=="florist" || district=="orla";
                float span=width+(timber?1.65f:1.35f);
                float reach=timber?1.28f:workshop?1.05f:1.15f;
                var frame=Prims.Empty(f,"Marquise",new Vector3(0,2.39f,zf)).transform;
                var rim=MaterialCache.Get(workshop?"#454F52":timber?"#794C32":"#34424A");
                var cover=timber?MaterialCache.Get("#BE8856"):workshop?MaterialCache.Get(look.roof,SurfaceKind.MetalPanel):look.glassMat;
                if(workshop) frame.localRotation=Quaternion.Euler(-7,0,0);
                Prims.Cube(frame,"Cobertura",new Vector3(0,0,-reach*.5f),new Vector3(span,.046f,reach),cover);
                Prims.Cube(frame,"Testeira",new Vector3(0,0,-reach),new Vector3(span+.06f,.124f,.078f),rim);
                int count=GraphicsQuality.PropDetail==2?1:timber?8:workshop?6:3;
                for(int i=0;i<=count;i++)
                {
                    float x=span*(i/(float)count-.5f);
                    Prims.Cube(frame,"Nervura",new Vector3(x,.038f,-reach*.5f),
                        new Vector3(timber?.09f:.045f,timber?.11f:.055f,reach+.075f),rim);
                }
                for(int i=-1;i<=1;i+=2)
                    Prims.Cube(frame,"Mão francesa",new Vector3(i*(span*.5f-.12f),-.16f,-.32f),
                        new Vector3(.064f,.067f,.71f),rim).transform.localRotation=Quaternion.Euler(26,0,0);
            }
            else if (commercial && H >= 2.5f)
            {
                // Striped awning with a scalloped valance.
                var tilt = Prims.Empty(f, "Awning", new Vector3(0f, 2.34f, zf)).transform;
                tilt.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                float L = width + 1.4f, depth = 1.0f;
                int n = Mathf.Max(3, Mathf.RoundToInt(L / 0.32f)) | 1;
                float sw = L / n;
                var disc = Prims.CylinderMesh(12);
                for (int k = 0; k < n; k++)
                {
                    Color c = k % 2 == 0 ? look.roof : White;
                    float x = -L * 0.5f + (k + 0.5f) * sw;
                    Prims.Cube(tilt, "Stripe", new Vector3(x, 0f, -depth * 0.5f), new Vector3(sw, 0.05f, depth), c);
                    Prims.Cube(tilt, "Lip", new Vector3(x, -0.05f, -depth + 0.015f), new Vector3(sw, 0.1f, 0.03f), c);
                    Prims.MeshObject(tilt, "Scallop", disc, MaterialCache.Get(c), new Vector3(x, -0.1f, -depth + 0.015f), Quaternion.Euler(90f, 0f, 0f), new Vector3(sw, 0.03f, sw));
                }
                Prims.Cube(f, "AwningRail", new Vector3(0f, 2.36f, zf - 0.03f), new Vector3(L + 0.06f, 0.07f, 0.06f), Metal);
            }
            else if (!commercial && H >= 2.6f)
            {
                // Small tiled porch roof on two posts.
                var tilt = Prims.Empty(f, "Porch", new Vector3(0f, 2.42f, zf)).transform;
                tilt.localRotation = Quaternion.Euler(-10f, 0f, 0f);
                float L = width + 1.0f, depth = 0.95f;
                Prims.RoundedCube(tilt, "PorchRoof", new Vector3(0f, 0f, -depth * 0.5f), new Vector3(L, 0.08f, depth), 0.03f, MaterialCache.Get(look.roof, SurfaceKind.RoofTile));
                Prims.RoundedCube(tilt, "PorchFascia", new Vector3(0f, -0.05f, -depth + 0.02f), new Vector3(L + 0.04f, 0.1f, 0.05f), 0.02f, look.trimMat);
                float postTop = 2.42f - Mathf.Sin(10f * Mathf.Deg2Rad) * (depth - 0.12f) - 0.04f;
                for (int s = -1; s <= 1; s += 2)
                {
                    Prims.Cylinder(f, "PorchPost", new Vector3(s * (L * 0.5f - 0.1f), (postTop + 0.06f) * 0.5f, zf - depth + 0.12f), 0.085f, postTop - 0.06f, look.trimMat, 10);
                    Prims.RoundedCube(f, "PostBase", new Vector3(s * (L * 0.5f - 0.1f), 0.11f, zf - depth + 0.12f), new Vector3(0.16f, 0.1f, 0.16f), 0.02f, look.trimMat);
                }
            }

            // Wall lamp beside the door.
            float lampX = (look.hash > 0.5f ? 1f : -1f) * (width * 0.5f + 0.2f);
            Prims.Cube(f, "LampArm", new Vector3(lampX, 2.0f, zf - 0.06f), new Vector3(0.04f, 0.04f, 0.14f), MetalDark);
            Prims.RoundedCube(f, "LampCap", new Vector3(lampX, 1.99f, zf - 0.15f), new Vector3(0.17f, 0.05f, 0.17f), 0.02f, MetalDark);
            Prims.RoundedCube(f, "LampGlass", new Vector3(lampX, 1.88f, zf - 0.15f), new Vector3(0.12f, 0.18f, 0.12f), 0.035f, LampGlow);
            Prims.RoundedCube(f, "LampFoot", new Vector3(lampX, 1.78f, zf - 0.15f), new Vector3(0.1f, 0.03f, 0.1f), 0.012f, MetalDark);
            Glow(look, f, new Vector3(lampX, 1.88f, zf - 0.15f), new Vector3(0.14f, 0.17f, 0.14f));
            // Pool of warm light on the ground in front of the door.
            if (look.glowRoot != null && look.glowSoft != null)
            {
                var g = Prims.Empty(look.glowRoot, "g", f.localPosition).transform;
                g.localRotation = f.localRotation;
                var pool = Prims.Quad(g, "LightPool", new Vector3(lampX * 0.5f, 0.115f, zf - 1.25f), width + 2.6f, 2.9f, look.glowSoft);
                pool.GetComponent<MeshRenderer>().receiveShadows = false;
            }

            // House number on a small plate beside the door (opposite the lamp).
            if (look.facade == Facade.Home)
            {
                float nx = -(look.hash > 0.5f ? 1f : -1f) * (width * 0.5f + 0.36f);
                int number = 10 + (int)(Prims.Hash(b.x, b.z, 95) * 89f);
                Prims.RoundedCube(f, "NumberPlate", new Vector3(nx, 1.6f, zf - 0.02f), new Vector3(0.36f, 0.25f, 0.03f), 0.012f, White);
                Prims.Text(f, "Number", number.ToString(), new Vector3(nx, 1.6f, zf - 0.04f), Quaternion.identity, 0.18f, MetalDark);
            }
        }

        // ------------------------------------------------------------------ upper storeys, malls and shop units

        static float UpperFloorHeight(BuildingDef b, Look look)
        {
            if (b.floorHeight > 0f) return Mathf.Clamp(b.floorHeight, 2.4f, 5f);
            return look.style == "" ? look.height : look.style == "office" ? 3.3f : 3.0f;
        }

        /// <summary>
        /// The storeys above the ground floor, under the roof root (local origin at the centre of the ground floor's top).
        /// One shell holds them all (they are never entered); every storey adds its slab edge and the facade of its style
        /// on the two faces the camera sees, with cheaper glazing on the two hidden ones. Returns their total height.
        /// </summary>
        static float UpperFloors(Transform roof, BuildingDef b, Look look, int count, float fh, float cx, float cz)
        {
            float T = WallThickness;
            float wx0 = b.x + 0.5f, wx1 = b.x + b.w - 0.5f, wz0 = b.z + 0.5f, wz1 = b.z + b.d - 0.5f;
            float total = count * fh, bw = wx1 - wx0 + T, bd = wz1 - wz0 + T;
            // Children of "Upper" use world x/z and a height measured from the top of the ground floor.
            var up = Prims.Empty(roof, "Upper", new Vector3(-cx, 0f, -cz)).transform;
            string style = look.style;
            bool office = style == "office", residential = style == "tower" || style == "apartment";
            var slab = MaterialCache.Get(office ? MaterialCache.Shade(look.roof, 0.85f) : MaterialCache.Shade(look.trim, 0.92f), SurfaceKind.Concrete);
            Prims.Cube(up, "Body", new Vector3(cx, total * 0.5f, cz), new Vector3(bw - 0.02f, total, bd - 0.02f), look.wallMat);
            // Corner pilasters on the visible corner, full height.
            Prims.Cube(up, "CornerSW", new Vector3(wx0 - T * 0.5f + 0.06f, total * 0.5f, wz0 - T * 0.5f + 0.06f), new Vector3(0.24f, total, 0.24f), look.trimMat);
            if (office)
            {
                // Curtain wall: a glass band per storey on every face, a dark spandrel at each slab and full-height mullions.
                var glass = MaterialCache.Get(Color.Lerp(Glass, GlassTints[look.variant % GlassTints.Length], 0.55f), SurfaceKind.Glass);
                var mullion = MaterialCache.Get(MaterialCache.Shade(look.roof, 0.7f));
                for (int k = 0; k < count; k++)
                {
                    float y0 = k * fh, gh = fh - 0.55f, gy = y0 + 0.36f + gh * 0.5f;
                    Prims.Cube(up, "Spandrel", new Vector3(cx, y0 + 0.16f, cz), new Vector3(bw + 0.1f, 0.32f, bd + 0.1f), slab);
                    Prims.Cube(up, "GlassS", new Vector3(cx, gy, wz0 - T * 0.5f - 0.015f), new Vector3(bw - 0.5f, gh, 0.04f), glass);
                    Prims.Cube(up, "GlassW", new Vector3(wx0 - T * 0.5f - 0.015f, gy, cz), new Vector3(0.04f, gh, bd - 0.5f), glass);
                    Prims.Cube(up, "GlassN", new Vector3(cx, gy, wz1 + T * 0.5f + 0.015f), new Vector3(bw - 0.5f, gh, 0.04f), glass);
                    Prims.Cube(up, "GlassE", new Vector3(wx1 + T * 0.5f + 0.015f, gy, cz), new Vector3(0.04f, gh, bd - 0.5f), glass);
                    // Lights left on in some offices at night.
                    if (Prims.Hash(b.x + k, b.z, 151) > 0.35f)
                    {
                        var fs = WallFrame(up, "GlowS", "S", cx, wz0);
                        fs.localPosition += new Vector3(0f, y0, 0f);
                        Glow(look, fs, new Vector3(0f, 0.36f + gh * 0.5f, -T * 0.5f - 0.04f), new Vector3(bw * 0.55f, gh * 0.8f, 0.004f));
                    }
                }
                for (float x = wx0 + 0.9f; x < wx1 - 0.4f; x += 1.5f)
                    Prims.Cube(up, "MullionS", new Vector3(x, total * 0.5f, wz0 - T * 0.5f - 0.05f), new Vector3(0.07f, total, 0.08f), mullion);
                for (float z = wz0 + 0.9f; z < wz1 - 0.4f; z += 1.5f)
                    Prims.Cube(up, "MullionW", new Vector3(wx0 - T * 0.5f - 0.05f, total * 0.5f, z), new Vector3(0.08f, total, 0.07f), mullion);
                return total;
            }
            for (int k = 0; k < count; k++)
            {
                float y0 = k * fh;
                Prims.RoundedCube(up, "Slab", new Vector3(cx, y0 + 0.09f, cz), new Vector3(bw + 0.14f, 0.18f, bd + 0.14f), 0.03f, slab);
                var lvl = Prims.Empty(up, "Floor" + (k + 2), new Vector3(0f, y0, 0f)).transform;
                if (!residential)
                {
                    // A house's upper storey repeats the ground floor's windows (shutters, flower boxes, lights at night).
                    Windows(lvl, "S", wz0, b.x, b.w, false, 0f, 0f, look, true);
                    Windows(lvl, "W", wx0, b.z, b.d, false, 0f, 0f, look, true);
                    HiddenFace(lvl, "N", wz1, wx0, wx1, fh, look);
                    HiddenFace(lvl, "E", wx1, wz0, wz1, fh, look);
                    continue;
                }
                ResidentialFace(lvl, "S", wz0, wx0, wx1, k, fh, look, b);
                ResidentialFace(lvl, "W", wx0, wz0, wz1, k, fh, look, b);
                HiddenFace(lvl, "N", wz1, wx0, wx1, fh, look);
                HiddenFace(lvl, "E", wx1, wz0, wz1, fh, look);
            }
            // Top cornice.
            Prims.RoundedCube(up, "Cornice", new Vector3(cx, total - 0.1f, cz), new Vector3(bw + 0.2f, 0.2f, bd + 0.2f), 0.04f, look.trimMat);
            return total;
        }

        /// <summary>
        /// One storey of a residential facade: bays of about 2 m, alternating windows and balconies (shifted on every other
        /// storey on towers so the balconies make a checker), authored in wall frames like the ground-floor windows.
        /// </summary>
        static void ResidentialFace(Transform lvl, string side, float line, float a, float b, int storey, float fh, Look look, BuildingDef def)
        {
            float len = b - a;
            int bays = Mathf.Max(1, Mathf.FloorToInt((len - 0.6f) / 2.1f));
            float step = (len - 0.6f) / bays;
            bool tower = look.style == "tower";
            for (int i = 0; i < bays; i++)
            {
                float along = a + 0.3f + (i + 0.5f) * step;
                var f = WallFrame(lvl, "Bay", side, along, line);
                int layout = look.variant % 5;
                bool balcony = layout == 0 ? (tower ? (i + storey) % 2 == 0 : i % 2 == 1)   // checker / alternate bays
                    : layout == 1 ? i % 2 == 0                                              // full-height balcony columns
                    : layout == 2 ? storey % 2 == 0                                         // a balcony band every other storey
                    : layout == 3 ? i == bays / 2                                           // one central column only
                    : (i + storey / 2) % 3 == 0;                                            // sparse diagonal
                bool glassRail = (look.variant / 5) % 2 == 0 ? tower : !tower;
                float hash = Prims.Hash(along + storey * 3.1f, line, 153);
                // Every room of a seafront block looks at the sea from its own balcony.
                if (look.klass == "resort") { balcony = true; glassRail = false; }
                if (balcony) Balcony(f, Mathf.Min(step - 0.2f, 1.9f), fh, look, glassRail, hash);
                else FlatWindow(f, Mathf.Min(step - 0.5f, 1.3f), 1.35f, 1.55f, look, hash);
            }
        }

        /// <summary>Cheap glazing on the faces the camera never sees (a plain pane per bay).</summary>
        static void HiddenFace(Transform lvl, string side, float line, float a, float b, float fh, Look look)
        {
            float len = b - a;
            int bays = Mathf.Max(1, Mathf.FloorToInt((len - 0.6f) / 2.1f));
            float step = (len - 0.6f) / bays;
            for (int i = 0; i < bays; i++)
            {
                var f = WallFrame(lvl, "Pane", side, a + 0.3f + (i + 0.5f) * step, line);
                float z = -WallThickness * .5f, width = Mathf.Min(step - .5f, 1.3f);
                Prims.Cube(f, "Glass", new Vector3(0,1.5f,z-.024f), new Vector3(width,1.35f,.04f), look.glassMat);
                if (!look.curtains || GraphicsQuality.PropDetail == 2) continue;
                Prims.Cube(f, "Frame", new Vector3(0,1.5f,z), new Vector3(width+.16f,1.5f,.04f), look.trimMat);
                Prims.Cube(f, "Sill", new Vector3(0,.79f,z-.075f), new Vector3(width+.27f,.12f,.24f), look.trimMat);
                Prims.Cube(f, "Divider", new Vector3(0,1.5f,z-.05f), new Vector3(.055f,1.36f,.05f), look.trimMat);
            }
        }

        /// <summary>Window of an upper storey: recessed frame, pane with a mullion, sill and a lintel band.</summary>
        static void FlatWindow(Transform f, float w, float h, float cy, Look look, float hash)
        {
            float zf = -WallThickness * 0.5f;
            Prims.Cube(f, "Reveal", new Vector3(0f, cy, zf - 0.02f), new Vector3(w + 0.18f, h + 0.18f, 0.05f), look.trimMat);
            Prims.Cube(f, "Glass", new Vector3(0f, cy, zf - 0.05f), new Vector3(w, h, 0.03f), look.glassMat);
            Prims.Cube(f, "Mullion", new Vector3(0f, cy, zf - 0.07f), new Vector3(0.05f, h, 0.03f), look.trimMat);
            Prims.Cube(f, "Transom", new Vector3(0f, cy + h * 0.2f, zf - 0.07f), new Vector3(w, 0.05f, 0.03f), look.trimMat);
            Prims.RoundedCube(f, "Sill", new Vector3(0f, cy - h * 0.5f - 0.1f, zf - 0.08f), new Vector3(w + 0.3f, 0.06f, 0.16f), 0.02f, look.trimMat);
            if (hash > 0.45f) Glow(look, f, new Vector3(0f, cy, zf - 0.068f), new Vector3(w, h, 0.004f));
        }

        /// <summary>Balcony: a French door, a projecting slab, a glass or railing balustrade, a handrail and sometimes a plant.</summary>
        static void Balcony(Transform f, float w, float fh, Look look, bool glassRail, float hash)
        {
            float zf = -WallThickness * 0.5f, depth = 0.95f, dh = Mathf.Min(2.15f, fh - 0.5f);
            Prims.Cube(f, "DoorFrame", new Vector3(0f, 0.22f + dh * 0.5f, zf - 0.02f), new Vector3(w * 0.62f + 0.16f, dh + 0.08f, 0.05f), look.trimMat);
            Prims.Cube(f, "DoorGlass", new Vector3(0f, 0.22f + dh * 0.5f, zf - 0.05f), new Vector3(w * 0.62f, dh, 0.03f), look.glassMat);
            Prims.Cube(f, "DoorBar", new Vector3(0f, 0.22f + dh * 0.5f, zf - 0.07f), new Vector3(0.05f, dh, 0.03f), look.trimMat);
            var slabMat = MaterialCache.Get(MaterialCache.Shade(look.trim, 0.9f), SurfaceKind.Concrete);
            Prims.RoundedCube(f, "BalconySlab", new Vector3(0f, 0.12f, zf - depth * 0.5f), new Vector3(w, 0.14f, depth), 0.03f, slabMat);
            float rh = 1.0f, ry = 0.19f + rh * 0.5f;
            if (glassRail)
            {
                var railGlass = MaterialCache.Get(Color.Lerp(Glass, Color.white, 0.25f), SurfaceKind.Glass);
                Prims.Cube(f, "RailFront", new Vector3(0f, ry, zf - depth + 0.04f), new Vector3(w - 0.06f, rh, 0.03f), railGlass);
                Prims.Cube(f, "RailL", new Vector3(-w * 0.5f + 0.03f, ry, zf - depth * 0.5f), new Vector3(0.03f, rh, depth - 0.08f), railGlass);
                Prims.Cube(f, "RailR", new Vector3(w * 0.5f - 0.03f, ry, zf - depth * 0.5f), new Vector3(0.03f, rh, depth - 0.08f), railGlass);
            }
            else if (look.klass == "resort")
            {
                // A solid parapet in the building's colour, white on the sides: the stripes of colour that mark a seafront.
                var front = MaterialCache.Get(look.trim, SurfaceKind.Plaster);
                Prims.Cube(f, "RailFront", new Vector3(0f, ry - 0.08f, zf - depth + 0.05f), new Vector3(w, rh - 0.16f, 0.08f), front);
                Prims.Cube(f, "RailL", new Vector3(-w * 0.5f + 0.04f, ry - 0.08f, zf - depth * 0.5f), new Vector3(0.07f, rh - 0.16f, depth - 0.08f), look.wallMat);
                Prims.Cube(f, "RailR", new Vector3(w * 0.5f - 0.04f, ry - 0.08f, zf - depth * 0.5f), new Vector3(0.07f, rh - 0.16f, depth - 0.08f), look.wallMat);
            }
            else
            {
                var iron = MaterialCache.Get(MetalDark);
                int n = Mathf.Max(3, Mathf.RoundToInt(w / 0.32f));
                for (int k = 0; k <= n; k++)
                    Prims.Cube(f, "Baluster", new Vector3(-w * 0.5f + 0.04f + k * (w - 0.08f) / n, ry - 0.03f, zf - depth + 0.05f), new Vector3(0.025f, rh - 0.06f, 0.025f), iron);
                Prims.Cube(f, "RailL", new Vector3(-w * 0.5f + 0.03f, ry, zf - depth * 0.5f), new Vector3(0.03f, rh, depth - 0.08f), iron);
                Prims.Cube(f, "RailR", new Vector3(w * 0.5f - 0.03f, ry, zf - depth * 0.5f), new Vector3(0.03f, rh, depth - 0.08f), iron);
            }
            Prims.Cube(f, "Handrail", new Vector3(0f, 0.19f + rh + 0.02f, zf - depth + 0.04f), new Vector3(w, 0.05f, 0.07f), MetalDark);
            if (hash > 0.55f)
            {
                // A potted plant in the corner of the balcony.
                Prims.Cylinder(f, "Pot", new Vector3(w * 0.5f - 0.28f, 0.36f, zf - 0.35f), 0.3f, 0.32f, Terracotta, false, 10);
                Prims.Ball(f, "Leaves", new Vector3(w * 0.5f - 0.28f, 0.7f, zf - 0.35f), new Vector3(0.48f, 0.5f, 0.48f), Greens[(int)(hash * 40f) % 4]);
            }
            if (hash > 0.35f) Glow(look, f, new Vector3(0f, 0.22f + dh * 0.5f, zf - 0.068f), new Vector3(w * 0.62f, dh, 0.004f));
        }

        /// <summary>Plant room, a band of lighter cladding and a mast on top of towers and office blocks.</summary>
        static void RoofCrown(Transform top, BuildingDef b, Look look, int floors)
        {
            float rw = b.w - 0.55f, rd = b.d - 0.55f;
            var clad = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.9f), SurfaceKind.MetalPanel);
            var room = new Vector3(rw * 0.18f, 0.18f, rd * 0.22f);
            Prims.Cube(top, "PlantRoom", room + new Vector3(0f, 1.1f, 0f), new Vector3(Mathf.Min(4f, rw * 0.4f), 2.2f, Mathf.Min(3f, rd * 0.35f)), clad);
            Prims.RoundedCube(top, "PlantRoomTop", room + new Vector3(0f, 2.25f, 0f), new Vector3(Mathf.Min(4f, rw * 0.4f) + 0.2f, 0.1f, Mathf.Min(3f, rd * 0.35f) + 0.2f), 0.03f, look.trimMat);
            for (int k = 0; k < 3; k++)
                Prims.Cube(top, "Louvre", room + new Vector3(0f, 0.8f + k * 0.25f, -Mathf.Min(3f, rd * 0.35f) * 0.5f - 0.01f), new Vector3(1.2f, 0.08f, 0.03f), MetalDark);
            if (floors >= 8)
            {
                var mast = room + new Vector3(0.6f, 2.3f, 0.3f);
                Prims.Cylinder(top, "Mast", mast + Vector3.up * 1.6f, 0.1f, 3.2f, Steel, false, 8);
                Prims.Bead(top, "Beacon", mast + Vector3.up * 3.25f, new Vector3(0.18f, 0.18f, 0.18f), Accents[0]);
            }
        }

        /// <summary>Flat entrance canopy of apartment blocks, towers, offices and the mall: a slab on two tie rods with downlights.</summary>
        static void EntranceCanopy(Transform f, float width, Look look)
        {
            float zf = -WallThickness * 0.5f, L = width + 1.8f, depth = 1.5f, y = Mathf.Min(look.height - 0.25f, 2.85f);
            var slab = MaterialCache.Get(MaterialCache.Shade(look.trim, 0.95f));
            Prims.RoundedCube(f, "Canopy", new Vector3(0f, y, zf - depth * 0.5f), new Vector3(L, 0.16f, depth), 0.03f, slab);
            Prims.Cube(f, "CanopyFascia", new Vector3(0f, y + 0.02f, zf - depth + 0.02f), new Vector3(L + 0.02f, 0.22f, 0.05f), MaterialCache.Shade(look.roof, 0.85f));
            for (int s = -1; s <= 1; s += 2)
            {
                var rod = Prims.Cube(f, "TieRod", new Vector3(s * (L * 0.5f - 0.3f), y + 0.55f, zf - depth * 0.5f), new Vector3(0.03f, 0.03f, depth * 1.25f), MetalDark);
                rod.transform.localRotation = Quaternion.Euler(-38f, 0f, 0f);
                Prims.Cylinder(f, "Downlight", new Vector3(s * L * 0.22f, y - 0.085f, zf - depth * 0.5f), 0.16f, 0.02f, LampGlow, false, 10);
                Glow(look, f, new Vector3(s * L * 0.22f, y - 0.09f, zf - depth * 0.5f), new Vector3(0.14f, 0.012f, 0.14f));
            }
        }

        /// <summary>
        /// Glazed front of a mall on its entrance wall: tall panes between slim mullions with a transom, a stone band above,
        /// columns at the bay ends and the entrance left free (its doors and canopy are added with the door).
        /// <paramref name="line"/> is the wall line, a..b its extent along the wall.
        /// </summary>
        static void MallFront(Transform parent, float line, float a, float b, float g0, float g1, Look look, bool west = false, bool terminal = false)
        {
            string side = west ? "W" : "S";
            float H = look.height, zf = -WallThickness * 0.5f, top = H - (terminal ? 0.3f : 0.85f), bottom = terminal ? 0.2f : 0.3f;
            var glass = MaterialCache.Get(Color.Lerp(Glass, MaterialCache.Hex("#7FA6BF"), 0.25f), SurfaceKind.Glass);
            var frame = MaterialCache.Get(MetalDark);
            var stone = MaterialCache.Get(MaterialCache.Shade(look.trim, 0.95f), SurfaceKind.Stone);
            float bay = 1.6f;
            for (float c = a + 0.8f; c + bay * 0.5f < b - 0.4f; c += bay)
            {
                if (c + bay * 0.5f > g0 - 0.5f && c - bay * 0.5f < g1 + 0.5f) continue;
                var f = WallFrame(parent, "Pane", side, c, line);
                Prims.Cube(f, "Glass", new Vector3(0f, (top + bottom) * 0.5f, zf - 0.02f), new Vector3(bay - 0.08f, top - bottom, 0.04f), glass);
                Prims.Cube(f, "Mullion", new Vector3(bay * 0.5f, (top + bottom) * 0.5f, zf - 0.05f), new Vector3(0.07f, top - bottom, 0.08f), frame);
                Prims.Cube(f, "Transom", new Vector3(0f, 2.5f, zf - 0.05f), new Vector3(bay, 0.06f, 0.07f), frame);
                if (terminal && top > 5f) Prims.Cube(f, "Transom2", new Vector3(0f, 4.6f, zf - 0.05f), new Vector3(bay, 0.06f, 0.07f), frame);
                Prims.Cube(f, "Kick", new Vector3(0f, bottom * 0.5f, zf - 0.03f), new Vector3(bay, bottom, 0.06f), stone);
                Glow(look, f, new Vector3(0f, (top + bottom) * 0.5f, zf - 0.045f), new Vector3(bay - 0.1f, top - bottom, 0.004f));
            }
            float mid = (a + b) * 0.5f;
            if (terminal)
            {
                // A slim white eaves beam, and raking steel struts every few bays carrying the roof edge.
                var eaves = WallFrame(parent, "Eaves", side, mid, line);
                Prims.RoundedCube(eaves, "Beam", new Vector3(0f, H - 0.14f, zf - 0.1f), new Vector3(b - a + 0.5f, 0.3f, 0.3f), 0.05f, look.trimMat);
                for (float c = a + 2.4f; c < b - 1.5f; c += 4.8f)
                {
                    if (c > g0 - 1.2f && c < g1 + 1.2f) continue;
                    var f = WallFrame(parent, "Strut", side, c, line);
                    for (int k = -1; k <= 1; k += 2)
                    {
                        var strut = Prims.Cylinder(f, "Strut", new Vector3(k * 0.55f, H * 0.5f, zf - 0.75f), 0.14f, H + 0.2f, look.trim, false, 8);
                        strut.transform.localRotation = Quaternion.Euler(-9f, 0f, -k * 12f);
                    }
                    Prims.RoundedCube(f, "Foot", new Vector3(0f, 0.14f, zf - 1.35f), new Vector3(0.7f, 0.28f, 0.7f), 0.05f, stone);
                }
                return;
            }
            // Stone band with a cornice over the glazing, and columns flanking the entrance.
            var band = WallFrame(parent, "Band", side, mid, line);
            Prims.Cube(band, "Band", new Vector3(0f, H - 0.42f, zf - 0.06f), new Vector3(b - a + 0.2f, 0.84f, 0.12f), stone);
            Prims.RoundedCube(band, "Cornice", new Vector3(0f, H - 0.02f, zf - 0.12f), new Vector3(b - a + 0.4f, 0.12f, 0.26f), 0.03f, look.trimMat);
            for (int s = 0; s < 2; s++)
            {
                float c = s == 0 ? g0 - 0.35f : g1 + 0.35f;
                var col = WallFrame(parent, "Column", side, c, line);
                Prims.Cylinder(col, "Column", new Vector3(0f, (H - 0.85f) * 0.5f, zf - 0.3f), 0.5f, H - 0.85f, look.trim, false, 16);
                Prims.RoundedCube(col, "Base", new Vector3(0f, 0.12f, zf - 0.3f), new Vector3(0.62f, 0.24f, 0.62f), 0.03f, stone);
            }
        }

        /// <summary>
        /// Shop units inside a mall: a floor inlay in the unit's colour, a coloured back panel, two pilasters at the open
        /// front and a fascia with the shop's name (all visual; the floor stays walkable).
        /// </summary>
        static void Units(Transform shell, BuildingDef b, Look look)
        {
            float H = look.height;
            foreach (var u in b.units)
            {
                Color c = MaterialCache.Hex(u.color, Cream);
                float x0 = b.x + u.x, z0 = b.z + u.z, x1 = x0 + u.w, z1 = z0 + u.d;
                NoShadowCast(Prims.Cube(shell, "UnitFloor", new Vector3((x0 + x1) * 0.5f, 0.047f, (z0 + z1) * 0.5f), new Vector3(u.w - 0.06f, 0.006f, u.d - 0.06f),
                    MaterialCache.Get(Color.Lerp(c, Color.white, 0.45f), SurfaceKind.FloorTiles)));
                // Which side is open to the mall's hall: the one facing away from the outer wall the unit leans on.
                string front = u.z + u.d >= b.d - 1 ? "S" : u.x <= 1 ? "E" : u.x + u.w >= b.w - 1 ? "W" : "N";
                bool alongX = front == "S" || front == "N";
                float fline = front == "S" ? z0 : front == "N" ? z1 : front == "E" ? x1 : x0;
                float a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, mid = (a0 + a1) * 0.5f, len = a1 - a0;
                var panel = MaterialCache.Get(c, SurfaceKind.Plaster);
                if (front == "S") NoShadowCast(Prims.Cube(shell, "UnitBack", new Vector3(mid, H * 0.45f, z1 - 0.02f), new Vector3(len - 0.1f, H * 0.7f, 0.03f), panel));
                if (front == "E") NoShadowCast(Prims.Cube(shell, "UnitBack", new Vector3(x0 + 0.02f, H * 0.45f, mid), new Vector3(0.03f, H * 0.7f, len - 0.1f), panel));
                if (front == "W") NoShadowCast(Prims.Cube(shell, "UnitBack", new Vector3(x1 - 0.02f, H * 0.45f, mid), new Vector3(0.03f, H * 0.7f, len - 0.1f), panel));
                float fy = H - 0.7f;
                var fascia = MaterialCache.Get(MaterialCache.Shade(c, 0.75f));
                Vector3 fc = alongX ? new Vector3(mid, fy, fline) : new Vector3(fline, fy, mid);
                Prims.Cube(shell, "Fascia", fc, alongX ? new Vector3(len, 0.5f, 0.12f) : new Vector3(0.12f, 0.5f, len), fascia);
                for (int s = 0; s < 2; s++)
                {
                    float a = s == 0 ? a0 + 0.08f : a1 - 0.08f;
                    Prims.Cube(shell, "Pilaster", alongX ? new Vector3(a, (fy - 0.25f) * 0.5f, fline) : new Vector3(fline, (fy - 0.25f) * 0.5f, a), new Vector3(0.16f, fy - 0.25f, 0.16f), look.trimMat);
                }
                // Keep the public aisle and the centre of the opening clear.
                var shop=WallFrame(shell,"Vitrine",front,mid,fline);
                for(int j=-1;j<=1;j+=2)
                {
                    float edge=j*(len*.5f-.245f);
                    Prims.Cube(shop,"Revestimento",new Vector3(edge,fy*.5f,.022f),new Vector3(.16f,fy,.105f),MaterialCache.Get(c,SurfaceKind.Wood));
                    Prims.Cube(shop,"Luz",new Vector3(edge,fy-.37f,-.07f),new Vector3(.14f,.064f,.26f),MaterialCache.Get("#FFE1A5"));
                }
                Prims.Cube(shop,"Marquise",new Vector3(0,fy+.30f,.06f),new Vector3(len,.105f,.78f),look.trimMat);
                NoShadowCast(Prims.Cube(shop,"Soleira",new Vector3(0,.058f,0),new Vector3(len-.36f,.012f,.12f),fascia));
                if (!string.IsNullOrEmpty(u.name))
                {
                    float yaw = front == "S" ? 0f : front == "N" ? 180f : front == "E" ? 270f : 90f;
                    var dir = front == "S" ? Vector3.back : front == "N" ? Vector3.forward : front == "E" ? Vector3.right : Vector3.left;
                    float size = Mathf.Clamp((len - 0.6f) / Mathf.Max(4, u.name.Length) * 1.6f, 0.2f, 0.36f);
                    Prims.Text(shell, "UnitName", u.name, fc + dir * 0.07f, Quaternion.Euler(0f, yaw, 0f), size, Color.white);
                }
            }
        }

        // ------------------------------------------------------------------ roofs

        /// <summary>Flat roof with parapet and rooftop equipment, local to the roof root (center of the building, y = wall top). Returns its height.</summary>
        static float FlatRoof(Transform roof, BuildingDef b, Look look, string use, string district,int variant)
        {
            float rw = b.w - 0.55f, rd = b.d - 0.55f;
            var trim = look.trimMat;
            var coping = MaterialCache.Get(MaterialCache.Shade(look.trim, 0.9f), SurfaceKind.Concrete);
            Prims.Cube(roof, "Slab", new Vector3(0f, 0.09f, 0f), new Vector3(rw, 0.18f, rd), MaterialCache.Get(look.roofSurface, SurfaceKind.RoofGravel));
            Prims.Cube(roof, "ParapetS", new Vector3(0f, 0.3f, -rd * 0.5f + 0.08f), new Vector3(rw, 0.28f, 0.16f), trim);
            Prims.Cube(roof, "ParapetN", new Vector3(0f, 0.3f, rd * 0.5f - 0.08f), new Vector3(rw, 0.28f, 0.16f), trim);
            Prims.Cube(roof, "ParapetW", new Vector3(-rw * 0.5f + 0.08f, 0.3f, 0f), new Vector3(0.16f, 0.28f, rd), trim);
            Prims.Cube(roof, "ParapetE", new Vector3(rw * 0.5f - 0.08f, 0.3f, 0f), new Vector3(0.16f, 0.28f, rd), trim);
            Prims.RoundedCube(roof, "CopingS", new Vector3(0f, 0.47f, -rd * 0.5f + 0.08f), new Vector3(rw + 0.06f, 0.06f, 0.24f), 0.02f, coping);
            Prims.RoundedCube(roof, "CopingN", new Vector3(0f, 0.47f, rd * 0.5f - 0.08f), new Vector3(rw + 0.06f, 0.06f, 0.24f), 0.02f, coping);
            Prims.RoundedCube(roof, "CopingW", new Vector3(-rw * 0.5f + 0.08f, 0.47f, 0f), new Vector3(0.24f, 0.06f, rd + 0.06f), 0.02f, coping);
            Prims.RoundedCube(roof, "CopingE", new Vector3(rw * 0.5f - 0.08f, 0.47f, 0f), new Vector3(0.24f, 0.06f, rd + 0.06f), 0.02f, coping);

            if(b.style=="mall") return MallGallery(roof,rw,rd);
            if (HasPavilion(use,b)) return Pavilion(roof,rw,rd,use,district,look,variant);
            // Roofing membrane: lapped sheets every 2 m, a darker gutter channel inside the parapet and two outlets.
            var seam = MaterialCache.Get(MaterialCache.Shade(look.roofSurface, 0.86f), SurfaceKind.Concrete);
            var channel = MaterialCache.Get(MaterialCache.Shade(look.roofSurface, 0.76f), SurfaceKind.Concrete);
            // What stands on the roof: 0 plain, 1 terrace with tables, 2 planted roof, 3 billboard, 4 satellite dish.
            int program = !VaryBuildings || b.floors > 1 || b.w < 7 || b.d < 6 || b.w >= 12 ? 0 : (look.variant / 7) % 5;
            bool leisure = program == 1 || program == 2;
            float ix = rw - 0.32f, iz = rd - 0.32f;
            for (float sx = -ix * 0.5f + 2f; sx < ix * 0.5f - 0.6f; sx += 2f)
                NoShadowCast(Prims.Cube(roof, "Seam", new Vector3(sx, 0.183f, 0f), new Vector3(0.07f, 0.008f, iz - 0.5f), seam));
            NoShadowCast(Prims.Cube(roof, "ChannelS", new Vector3(0f, 0.182f, -iz * 0.5f + 0.13f), new Vector3(ix, 0.006f, 0.26f), channel));
            NoShadowCast(Prims.Cube(roof, "ChannelN", new Vector3(0f, 0.182f, iz * 0.5f - 0.13f), new Vector3(ix, 0.006f, 0.26f), channel));
            NoShadowCast(Prims.Cube(roof, "ChannelW", new Vector3(-ix * 0.5f + 0.13f, 0.182f, 0f), new Vector3(0.26f, 0.006f, iz - 0.52f), channel));
            NoShadowCast(Prims.Cube(roof, "ChannelE", new Vector3(ix * 0.5f - 0.13f, 0.182f, 0f), new Vector3(0.26f, 0.006f, iz - 0.52f), channel));
            NoShadowCast(Prims.Cylinder(roof, "OutletSE", new Vector3(ix * 0.5f - 0.13f, 0.186f, -iz * 0.5f + 0.13f), 0.2f, 0.012f, MetalDark, false, 10));
            NoShadowCast(Prims.Cylinder(roof, "OutletNW", new Vector3(-ix * 0.5f + 0.13f, 0.186f, iz * 0.5f - 0.13f), 0.2f, 0.012f, MetalDark, false, 10));

            if (use == "home" && rw >= 7f && rd >= 6f && b.floors <= 3 &&
                (district == "gangue" || district == "pobre" || district == "colina" || district == "orla" || district == "nobre"))
                return HomeTerrace(roof, rw, rd, look, b.x + b.z * 3, district == "gangue" || district == "pobre");

            // Access hatch with a row of stepping slabs leading to the equipment.
            if (b.w >= 5 && b.d >= 5)
            {
                var hp = new Vector3(rw * 0.5f - 1.15f, 0.18f, -rd * 0.5f + 1.15f);
                Prims.RoundedCube(roof, "HatchCurb", hp + Vector3.up * 0.13f, new Vector3(0.9f, 0.26f, 0.9f), 0.03f, trim);
                Prims.RoundedCube(roof, "HatchLid", hp + Vector3.up * 0.29f, new Vector3(0.98f, 0.07f, 0.98f), 0.025f, Steel);
                Prims.Cube(roof, "HatchHandle", hp + new Vector3(0f, 0.34f, -0.3f), new Vector3(0.3f, 0.03f, 0.04f), MetalDark);
                var slab = MaterialCache.Get(Curb, SurfaceKind.Concrete);
                float pz0 = hp.z + 0.85f, pz1 = rd * 0.18f - 0.75f;
                for (float pz = pz0; pz < pz1; pz += 0.62f)
                    NoShadowCast(Prims.RoundedCube(roof, "Paver", new Vector3(hp.x, 0.2f, pz), new Vector3(0.5f, 0.04f, 0.5f), 0.012f, slab));
            }
            // Ducts from the air conditioners down through the roof.
            if (b.w >= 8 && b.d >= 6 && !leisure)
            {
                var d0 = new Vector3(rw * 0.22f, 0.18f, rd * 0.18f);
                Prims.RoundedCube(roof, "Duct", d0 + new Vector3(-1.5f, 0.2f, 0f), new Vector3(2.0f, 0.3f, 0.34f), 0.03f, Steel);
                Prims.RoundedCube(roof, "DuctDrop", d0 + new Vector3(-2.5f, 0.15f, 0f), new Vector3(0.5f, 0.3f, 0.5f), 0.03f, Steel);
                for (int k = 0; k < 3; k++)
                    Prims.Cube(roof, "DuctBand", d0 + new Vector3(-0.8f - k * 0.6f, 0.2f, 0f), new Vector3(0.04f, 0.32f, 0.36f), Metal);
            }
            // Solar panels on the big roofs.
            if (b.w >= 12 && b.d >= 8)
            {
                var panel = MaterialCache.Get(SolarBlue, SurfaceKind.FloorTiles);
                for (int k = 0; k < 4; k++)
                {
                    var tilt = Prims.Empty(roof, "Solar", new Vector3(-rw * 0.36f + k * 1.25f, 0.4f, -rd * 0.3f)).transform;
                    tilt.localRotation = Quaternion.Euler(-16f, 0f, 0f);
                    Prims.Cube(tilt, "Frame", Vector3.zero, new Vector3(1.12f, 0.05f, 1.72f), Steel);
                    Prims.Cube(tilt, "Cells", new Vector3(0f, 0.03f, 0f), new Vector3(1.02f, 0.012f, 1.62f), panel);
                    Prims.Cube(roof, "SolarLegF", new Vector3(-rw * 0.36f + k * 1.25f, 0.38f, -rd * 0.3f + 0.7f), new Vector3(0.9f, 0.42f, 0.04f), Metal);
                    Prims.Cube(roof, "SolarLegB", new Vector3(-rw * 0.36f + k * 1.25f, 0.22f, -rd * 0.3f - 0.7f), new Vector3(0.9f, 0.1f, 0.04f), Metal);
                }
            }

            if (b.w >= 5 && b.d >= 5 && !leisure) AirConditioner(roof, new Vector3(rw * 0.22f, 0.18f, rd * 0.18f));
            if (program != 0) RoofProgram(roof, look, program, rw, rd);
            if (b.w >= 12) AirConditioner(roof, new Vector3(rw * 0.36f, 0.18f, -rd * 0.2f));
            // Vent pipes with rain caps.
            for (int k = 0; k < 2; k++)
            {
                var p = new Vector3(-rw * 0.32f + k * 0.5f, 0.18f, rd * 0.28f);
                Prims.Cylinder(roof, "Vent", p + Vector3.up * 0.25f, 0.13f, 0.5f, Metal, false, 10);
                Prims.Cone(roof, "VentCap", p + Vector3.up * 0.5f, 0.26f, 0.12f, MetalDark, 10);
            }
            if (b.w >= 6)
            {
                // Water tank on a concrete stand.
                var p = new Vector3(-rw * 0.24f, 0.18f, -rd * 0.12f);
                Prims.RoundedCube(roof, "TankStand", p + Vector3.up * 0.14f, new Vector3(1.3f, 0.28f, 1.3f), 0.04f, coping);
                Prims.Cylinder(roof, "Tank", p + Vector3.up * 0.7f, 1.15f, 0.84f, TankBlue, false, 18);
                Prims.Cylinder(roof, "TankRim", p + Vector3.up * 1.12f, 1.2f, 0.06f, MaterialCache.Shade(TankBlue, 0.88f), false, 18);
                Prims.Cone(roof, "TankLid", p + Vector3.up * 1.15f, 1.15f, 0.2f, MaterialCache.Shade(TankBlue, 1.08f), 18);
                Prims.Cylinder(roof, "TankCap", p + Vector3.up * 1.33f, 0.26f, 0.07f, MaterialCache.Shade(TankBlue, 0.88f), false, 12);
            }
            else Antenna(roof, new Vector3(-rw * 0.25f, 0.18f, -rd * 0.1f));
            if (b.w >= 12 && b.d >= 8)
            {
                // Skylights along the middle of large roofs.
                for (int k = -1; k <= 1; k++)
                {
                    var p = new Vector3(k * rw * 0.22f - rw * 0.02f, 0.18f, rd * 0.02f);
                    Prims.RoundedCube(roof, "SkylightCurb", p + Vector3.up * 0.09f, new Vector3(1.7f, 0.18f, 1.1f), 0.03f, trim);
                    Prims.Cube(roof, "SkylightGlass", p + Vector3.up * 0.185f, new Vector3(1.5f, 0.02f, 0.9f), look.glassMat);
                }
            }
            return 0.45f;
        }

        /// <summary>The long glass canopy over a terminal's forecourt, on slim columns with tie rods back to the wall.</summary>
        static void TerminalCanopy(Transform f, float length, Look look)
        {
            float zf = -WallThickness * 0.5f, y = 4.3f, depth = 5.4f;
            length = Mathf.Max(8f, length);
            var steel = MaterialCache.Get(look.trim);
            var glass = MaterialCache.Get(Color.Lerp(Glass, Color.white, 0.25f), SurfaceKind.Glass);
            var tilt = Prims.Empty(f, "Canopy", new Vector3(0f, y, zf - depth * 0.5f)).transform;
            tilt.localRotation = Quaternion.Euler(5f, 0f, 0f);
            Prims.Cube(tilt, "Glass", Vector3.zero, new Vector3(length, 0.05f, depth), glass);
            Prims.RoundedCube(tilt, "EdgeFront", new Vector3(0f, 0f, -depth * 0.5f), new Vector3(length + 0.2f, 0.2f, 0.2f), 0.05f, steel);
            Prims.RoundedCube(tilt, "EdgeBack", new Vector3(0f, 0f, depth * 0.5f), new Vector3(length + 0.2f, 0.2f, 0.2f), 0.05f, steel);
            int bays = Mathf.Max(2, Mathf.RoundToInt(length / 5f));
            for (int k = 0; k <= bays; k++)
            {
                float x = -length * 0.5f + length * k / bays;
                Prims.Cube(tilt, "Purlin", new Vector3(x, -0.07f, 0f), new Vector3(0.14f, 0.14f, depth), steel);
                Prims.Cylinder(f, "Column", new Vector3(x, (y + 0.2f) * 0.5f, zf - depth + 0.6f), 0.2f, y + 0.2f, look.trim, false, 10);
                var rod = Prims.Cylinder(f, "Tie", new Vector3(x, y + 1.0f, zf - depth * 0.42f), 0.05f, depth * 0.95f, look.trim, false, 5);
                rod.transform.localRotation = Quaternion.Euler(66f, 0f, 0f);
            }
        }

        /// <summary>
        /// Barrel vault over the short span (terminals, stations): white standing-seam metal on steel ribs, a rooflight
        /// along the crown and glazed lunettes at both ends.
        /// </summary>
        static float VaultRoof(Transform roof, BuildingDef b, Look look)
        {
            bool alongX = b.w >= b.d;
            float len = (alongX ? b.w : b.d) + 0.4f, span = (alongX ? b.d : b.w) + 1.0f;
            float rise = Mathf.Clamp(span * 0.24f, 1.6f, 4.6f);
            var holder = Prims.Empty(roof, "Vault", Vector3.zero).transform;
            if (!alongX) holder.localRotation = Quaternion.Euler(0f, 90f, 0f);
            var skin = MaterialCache.Get(Color.Lerp(look.roof, Color.white, 0.72f), SurfaceKind.MetalPanel);
            var rib = MaterialCache.Get(Steel);
            var glass = MaterialCache.Get(Color.Lerp(Glass, MaterialCache.Hex("#7FA6BF"), 0.2f), SurfaceKind.Glass);
            const int n = 14;
            int ribs = Mathf.Max(2, Mathf.RoundToInt(len / 6f));
            for (int i = 0; i < n; i++)
            {
                float a0 = Mathf.PI * i / n, a1 = Mathf.PI * (i + 1) / n;
                float z0 = -Mathf.Cos(a0) * span * 0.5f, y0 = Mathf.Sin(a0) * rise, z1 = -Mathf.Cos(a1) * span * 0.5f, y1 = Mathf.Sin(a1) * rise;
                float l = Mathf.Sqrt((z1 - z0) * (z1 - z0) + (y1 - y0) * (y1 - y0)), pitch = -Mathf.Atan2(y1 - y0, z1 - z0) * Mathf.Rad2Deg;
                var rot = Quaternion.Euler(pitch, 0f, 0f);
                var mid = new Vector3(0f, (y0 + y1) * 0.5f + 0.12f, (z0 + z1) * 0.5f);
                bool crown = i == n / 2 - 1 || i == n / 2;
                Prims.Cube(holder, "Skin", mid, new Vector3(len, 0.1f, l + 0.04f), skin).transform.localRotation = rot;
                if (crown) Prims.Cube(holder, "Rooflight", mid + Vector3.up * 0.07f, new Vector3(len - 3f, 0.05f, l * 0.8f), glass).transform.localRotation = rot;
                for (int k = 0; k <= ribs; k++)
                    Prims.Cube(holder, "Rib", mid + new Vector3(-len * 0.5f + len * k / ribs, 0.06f, 0f), new Vector3(0.2f, 0.2f, l + 0.06f), rib).transform.localRotation = rot;
                // Lunettes: the wall under the arch at both ends, glazed between slim mullions.
                float h = (y0 + y1) * 0.5f;
                if (h > 0.15f)
                    for (int end = -1; end <= 1; end += 2)
                    {
                        Prims.Cube(holder, "Lunette", new Vector3(end * (len * 0.5f - 0.45f), h * 0.5f, (z0 + z1) * 0.5f), new Vector3(0.08f, h, z1 - z0), glass);
                        Prims.Cube(holder, "Mullion", new Vector3(end * (len * 0.5f - 0.5f), h * 0.5f, z0), new Vector3(0.12f, h, 0.1f), rib);
                    }
            }
            for (int side = -1; side <= 1; side += 2)
                Prims.RoundedCube(holder, "Gutter", new Vector3(0f, 0.1f, side * span * 0.5f), new Vector3(len + 0.2f, 0.26f, 0.4f), 0.06f, look.trimMat);
            return rise + 0.3f;
        }

        /// <summary>
        /// Factory roof: a row of north-light teeth (glazed upright face, sheet-metal slope) and two brick-red chimney
        /// stacks with white bands.
        /// </summary>
        static float SawtoothRoof(Transform roof, BuildingDef b, Look look)
        {
            bool alongX = b.w >= b.d;
            float len = (alongX ? b.w : b.d) - 0.2f, span = (alongX ? b.d : b.w) - 0.2f;
            var holder = Prims.Empty(roof, "Sawtooth", Vector3.zero).transform;
            if (!alongX) holder.localRotation = Quaternion.Euler(0f, -90f, 0f);
            int teeth = Mathf.Max(2, Mathf.RoundToInt(len / 5.2f));
            float tooth = len / teeth, h = Mathf.Min(2.1f, tooth * 0.42f);
            var sheet = MaterialCache.Get(MaterialCache.Shade(look.roofSurface, 1.05f), SurfaceKind.MetalPanel);
            var glass = MaterialCache.Get(Color.Lerp(Glass, MaterialCache.Hex("#7FA6BF"), 0.3f), SurfaceKind.Glass);
            var frame = MaterialCache.Get(MetalDark);
            float slope = Mathf.Sqrt(tooth * tooth + h * h), pitch = Mathf.Atan2(h, tooth) * Mathf.Rad2Deg;
            Prims.Cube(holder, "Deck", new Vector3(0f, 0.04f, 0f), new Vector3(len, 0.08f, span), look.wallMat);
            for (int k = 0; k < teeth; k++)
            {
                float x0 = -len * 0.5f + k * tooth, x1 = x0 + tooth;
                Prims.Cube(holder, "Light", new Vector3(x0 + 0.06f, h * 0.5f + 0.06f, 0f), new Vector3(0.08f, h - 0.12f, span - 0.5f), glass);
                Prims.Cube(holder, "Sill", new Vector3(x0 + 0.08f, 0.1f, 0f), new Vector3(0.2f, 0.2f, span), frame);
                Prims.Cube(holder, "Head", new Vector3(x0 + 0.08f, h + 0.02f, 0f), new Vector3(0.24f, 0.12f, span + 0.1f), frame);
                int mullions = Mathf.Max(2, Mathf.RoundToInt(span / 2.4f));
                for (int m = 0; m <= mullions; m++)
                    Prims.Cube(holder, "Mullion", new Vector3(x0 + 0.04f, h * 0.5f, -span * 0.5f + 0.25f + (span - 0.5f) * m / mullions), new Vector3(0.1f, h, 0.08f), frame);
                var slab = Prims.Cube(holder, "Slope", new Vector3((x0 + x1) * 0.5f, h * 0.5f + 0.03f, 0f), new Vector3(slope, 0.1f, span + 0.16f), sheet);
                slab.transform.localRotation = Quaternion.Euler(0f, 0f, -pitch);
                // Gable ends of the tooth, stepped under the slope.
                for (int end = -1; end <= 1; end += 2)
                    for (int st = 0; st < 5; st++)
                    {
                        float f0 = st / 5f, f1 = (st + 1) / 5f, hh = h * (1f - (f0 + f1) * 0.5f);
                        Prims.Cube(holder, "Cheek", new Vector3(x0 + tooth * (f0 + f1) * 0.5f, hh * 0.5f, end * (span * 0.5f - 0.06f)), new Vector3(tooth / 5f, hh, 0.1f), look.wallMat);
                    }
            }
            // Chimney stacks at the back.
            var brick = MaterialCache.Get(Terracotta, SurfaceKind.Brick);
            for (int k = 0; k < 2; k++)
            {
                var p = new Vector3(len * 0.5f - 1.6f - k * 2.6f, 0f, span * 0.5f - 1.5f);
                float sh = 6.4f - k * 1.3f;
                Prims.Cylinder(holder, "Stack", p + Vector3.up * sh * 0.5f, 0.95f - k * 0.1f, sh, brick, 14);
                Prims.Cylinder(holder, "BandLow", p + Vector3.up * (sh - 1.5f), 1.0f - k * 0.1f, 0.4f, White, false, 14);
                Prims.Cylinder(holder, "BandTop", p + Vector3.up * (sh - 0.5f), 1.0f - k * 0.1f, 0.4f, White, false, 14);
                Prims.Cylinder(holder, "Rim", p + Vector3.up * (sh + 0.06f), 1.06f - k * 0.1f, 0.12f, MetalDark, false, 14);
            }
            return h + 0.3f;
        }

        /// <summary>Extra life on some flat roofs (terrace, planted beds, billboard, dish), east of the water tank.</summary>
        static void RoofProgram(Transform roof, Look look, int program, float rw, float rd)
        {
            float y = 0.18f;
            Color accent = look.roof;
            if (program == 1)
            {
                // Terrace: timber deck, two tables with stools and parasols, a planter along the parapet.
                var deck = MaterialCache.Get(MaterialCache.Hex("#B98A5E"), SurfaceKind.Planks);
                float dw = rw * 0.46f, dd = rd * 0.52f, dx = rw * 0.2f, dz = rd * 0.12f;
                NoShadowCast(Prims.Cube(roof, "Deck", new Vector3(dx, y + 0.03f, dz), new Vector3(dw, 0.06f, dd), deck));
                for (int k = 0; k < 2; k++)
                {
                    var p = new Vector3(dx + (k == 0 ? -dw * 0.24f : dw * 0.24f), y + 0.06f, dz + (k == 0 ? dd * 0.18f : -dd * 0.16f));
                    Prims.Cylinder(roof, "TableLeg", p + Vector3.up * 0.34f, 0.08f, 0.68f, MetalDark, false, 8);
                    Prims.Cylinder(roof, "TableTop", p + Vector3.up * 0.7f, 0.8f, 0.05f, White, false, 14);
                    Prims.Cylinder(roof, "ParasolPole", p + Vector3.up * 1.2f, 0.05f, 2.2f, Metal, false, 6);
                    Prims.Cone(roof, "Parasol", p + Vector3.up * 2.0f, 2.0f, 0.5f, k == 0 ? accent : Color.Lerp(accent, Color.white, 0.6f), 10);
                    for (int q = 0; q < 3; q++)
                    {
                        float a = q * 2.1f + k;
                        Prims.Cylinder(roof, "Stool", p + new Vector3(Mathf.Cos(a) * 0.62f, 0.22f, Mathf.Sin(a) * 0.62f), 0.3f, 0.44f, MaterialCache.Shade(accent, 0.8f), false, 8);
                    }
                }
                var box = new Vector3(dx, y + 0.2f, dz + dd * 0.5f + 0.25f);
                Prims.RoundedCube(roof, "Planter", box, new Vector3(dw, 0.4f, 0.4f), 0.04f, MaterialCache.Hex("#8A8D91"));
                for (float px = -dw * 0.42f; px <= dw * 0.42f; px += 0.55f)
                    Prims.Ball(roof, "Shrub", box + new Vector3(px, 0.32f, 0f), new Vector3(0.55f, 0.5f, 0.45f), px > 0 ? MaterialCache.Hex("#5E9B5A") : MaterialCache.Hex("#7CB56B"));
            }
            else if (program == 2)
            {
                // Planted roof: raised beds with grass, shrubs and a gravel path between them.
                var soil = MaterialCache.Get(MaterialCache.Hex("#6FA460"), SurfaceKind.Grass);
                var edge = MaterialCache.Get(MaterialCache.Hex("#9A7B5C"), SurfaceKind.Wood);
                for (int k = 0; k < 3; k++)
                {
                    var p = new Vector3(rw * (0.02f + k * 0.17f), y, rd * 0.14f);
                    float bw = rw * 0.13f, bd = rd * 0.5f;
                    Prims.RoundedCube(roof, "Bed", p + Vector3.up * 0.13f, new Vector3(bw + 0.1f, 0.26f, bd + 0.1f), 0.03f, edge);
                    NoShadowCast(Prims.Cube(roof, "BedGrass", p + Vector3.up * 0.265f, new Vector3(bw, 0.02f, bd), soil));
                    for (int q = 0; q < 3; q++)
                    {
                        float h = Prims.Hash(k * 3.1f + q, rw, 233);
                        Prims.Ball(roof, "Shrub", p + new Vector3((h - 0.5f) * bw * 0.4f, 0.42f + h * 0.12f, (q - 1) * bd * 0.3f), new Vector3(0.5f + h * 0.3f, 0.45f + h * 0.35f, 0.5f + h * 0.3f),
                            q == 1 ? MaterialCache.Hex("#E58FA6") : h > 0.5f ? MaterialCache.Hex("#4F8F4F") : MaterialCache.Hex("#7CB56B"));
                    }
                }
            }
            else if (program == 3)
            {
                // Billboard on a steel frame along the back of the roof, facing the street.
                float bw = Mathf.Min(rw * 0.6f, 5.5f), bz = rd * 0.5f - 0.5f, bx = rw * 0.12f;
                for (int k = -1; k <= 1; k += 2)
                {
                    Prims.Cube(roof, "BillboardPost", new Vector3(bx + k * bw * 0.36f, y + 1.0f, bz), new Vector3(0.12f, 2.0f, 0.12f), MetalDark);
                    Prims.Cube(roof, "BillboardBrace", new Vector3(bx + k * bw * 0.36f, y + 0.5f, bz + 0.3f), new Vector3(0.08f, 1.0f, 0.08f), MetalDark);
                }
                Prims.RoundedCube(roof, "BillboardFrame", new Vector3(bx, y + 1.9f, bz - 0.05f), new Vector3(bw + 0.16f, 1.9f, 0.1f), 0.03f, Steel);
                Prims.Cube(roof, "BillboardPanel", new Vector3(bx, y + 1.9f, bz - 0.11f), new Vector3(bw, 1.74f, 0.03f), accent);
                Prims.Cube(roof, "BillboardBand", new Vector3(bx, y + 1.45f, bz - 0.13f), new Vector3(bw, 0.5f, 0.02f), Color.Lerp(accent, Color.white, 0.75f));
                Prims.Sphere(roof, "BillboardSun", new Vector3(bx - bw * 0.28f, y + 2.2f, bz - 0.13f), new Vector3(0.7f, 0.7f, 0.06f), MaterialCache.Hex("#F7D460"));
            }
            else
            {
                // Satellite dish on a short mast.
                var p = new Vector3(rw * 0.3f, y, -rd * 0.25f);
                Prims.Cylinder(roof, "DishMast", p + Vector3.up * 0.45f, 0.08f, 0.9f, Metal, false, 8);
                var tilt = Prims.Empty(roof, "Dish", p + Vector3.up * 0.95f).transform;
                tilt.localRotation = Quaternion.Euler(-55f, 30f, 0f);
                Prims.Cone(tilt, "DishBowl", Vector3.zero, 1.1f, 0.22f, White, 14);
                Prims.Cylinder(tilt, "DishArm", new Vector3(0f, 0.3f, 0f), 0.04f, 0.5f, MetalDark, false, 6);
            }
        }

        static void AirConditioner(Transform roof, Vector3 at)
        {
            Prims.Cube(roof, "AcFootL", at + new Vector3(-0.4f, 0.04f, 0f), new Vector3(0.1f, 0.08f, 0.7f), MetalDark);
            Prims.Cube(roof, "AcFootR", at + new Vector3(0.4f, 0.04f, 0f), new Vector3(0.1f, 0.08f, 0.7f), MetalDark);
            Prims.RoundedCube(roof, "AcBody", at + Vector3.up * 0.33f, new Vector3(1.1f, 0.5f, 0.8f), 0.05f, Steel);
            Prims.Cylinder(roof, "AcGrill", at + Vector3.up * 0.585f, 0.56f, 0.02f, MetalDark, false, 16);
            Prims.Cylinder(roof, "AcHub", at + Vector3.up * 0.6f, 0.16f, 0.03f, Metal, false, 12);
            for (int k = 0; k < 4; k++)
                Prims.Cube(roof, "AcLouvre", at + new Vector3(0f, 0.2f + k * 0.08f, -0.405f), new Vector3(0.86f, 0.03f, 0.02f), MaterialCache.Hex("#9AA3AF"));
        }

        static void Antenna(Transform roof, Vector3 at)
        {
            Prims.Cylinder(roof, "AntennaPole", at + Vector3.up * 0.7f, 0.04f, 1.4f, Metal, false, 6);
            for (int k = 0; k < 4; k++)
                Prims.Cube(roof, "AntennaBar", at + new Vector3(0f, 0.85f + k * 0.16f, 0f), new Vector3(0.62f - k * 0.12f, 0.022f, 0.022f), Metal);
            Prims.Cube(roof, "AntennaBoom", at + new Vector3(0f, 1.1f, 0f), new Vector3(0.022f, 0.6f, 0.022f), Metal);
        }

        /// <summary>
        /// Pitched roof: a wall-colored attic prism, two overhanging tiled slabs with a row of barrel tiles every
        /// 0.25 m, ridge cap, gutters, attic vents, a brick chimney and sometimes an antenna. Returns its height.
        /// </summary>
        static float GableRoofParts(Transform roof, BuildingDef b, Look look, float worldCx, float worldCz)
        {
            bool ridgeX = b.w >= b.d;
            // Steep, deep-eaved roofs in the mountains; seamed metal in the country; snow lying on all of them in the snow.
            bool steep = look.klass == "alpine" || look.klass == "cabin", metal = look.klass == "farmhouse" || look.klass == "frontier", snowy = Snowy;
            bool regional = steep || metal;
            // Authored with the ridge along local X; turned a quarter when the ridge runs along Z.
            var g = Prims.Empty(roof, "Gable", Vector3.zero).transform;
            if (!ridgeX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
            float atticLen = (ridgeX ? b.w : b.d) - 0.75f, span = (ridgeX ? b.d : b.w) - 0.75f;
            float A = span * 0.5f, ha = steep ? Mathf.Clamp(Mathf.Min(b.w, b.d) * 0.44f, 1.4f, 3.3f) : Mathf.Clamp(Mathf.Min(b.w, b.d) * 0.3f, 0.8f, 1.9f);
            float alpha = Mathf.Atan2(ha, A), deg = alpha * Mathf.Rad2Deg, cos = Mathf.Cos(alpha), sin = Mathf.Sin(alpha);
            const float t = 0.09f;
            float eave = steep ? 0.62f : 0.38f;
            float slope = A / cos + eave, RX = atticLen + (steep ? 1.1f : 0.6f);
            var tiles = MaterialCache.Get(look.roof, metal ? SurfaceKind.MetalPanel : SurfaceKind.RoofTile);
            var gutter = MaterialCache.Shade(look.trim, 0.8f);
            var white = MaterialCache.Get(Snow, SurfaceKind.Snow);
            var timber = MaterialCache.Get(look.trim, SurfaceKind.Planks);

            // A chalet's gable is boarded in the same dark timber as the top of its walls.
            Prims.GableRoof(g, "Attic", Vector3.zero, atticLen, span, ha, true, look.klass == "alpine" ? timber : look.wallMat);
            var slab = Prims.RoundedBoxMesh(new Vector3(RX, t, slope + 0.04f), 0.03f);
            var cover = snowy ? Prims.RoundedBoxMesh(new Vector3(RX - 0.16f, 0.2f, slope - 0.1f), 0.08f, 2) : null;
            var barrel = Prims.CylinderMesh(8);
            var ridge = new Vector3(0f, ha, 0f);
            float worldAlong = ridgeX ? worldCx : worldCz, dirSign = ridgeX ? 1f : -1f;
            for (int s = -1; s <= 1; s += 2)
            {
                // s = -1: slope falling towards local -Z, s = +1: towards +Z.
                var down = new Vector3(0f, -sin, s * cos);
                var normal = new Vector3(0f, cos, s * sin);
                var rot = Quaternion.Euler(s * deg, 0f, 0f);
                Prims.MeshObject(g, "Slope", slab, tiles, ridge + down * (slope * 0.5f - 0.02f) + normal * (t * 0.5f), rot, Vector3.one);
                if (snowy)
                    // The snow stops short of the eave and the verges, so the roof's own colour edges it.
                    Prims.MeshObject(g, "SnowCover", cover, white, ridge + down * (slope * 0.5f - 0.1f) + normal * (t + 0.08f), rot, Vector3.one);
                else if (metal)
                {
                    // Standing seams.
                    if (GraphicsQuality.RoofRelief)
                        for (float lx = -RX * 0.5f + 0.3f; lx < RX * 0.5f - 0.1f; lx += 0.6f)
                            Prims.MeshObject(g, "Seam", Prims.CubeMesh, tiles, new Vector3(lx, 0f, 0f) + ridge + down * (slope * 0.5f) + normal * (t + 0.02f), rot, new Vector3(0.04f, 0.05f, slope - 0.04f));
                }
                else if (GraphicsQuality.RoofRelief)
                {
                    // Barrel tiles, lined up with the columns of the tile texture (which repeats every 0.25 m of world space).
                    int k0 = Mathf.CeilToInt((worldAlong - RX * 0.5f + 0.12f) / 0.25f - 0.5f), k1 = Mathf.FloorToInt((worldAlong + RX * 0.5f - 0.12f) / 0.25f - 0.5f);
                    for (int k = k0; k <= k1; k++)
                    {
                        float lx = dirSign * ((k + 0.5f) * 0.25f - worldAlong);
                        Prims.MeshObject(g, "Tile", barrel, tiles, new Vector3(lx, 0f, 0f) + ridge + down * (slope * 0.5f) + normal * t,
                            rot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.19f, slope - 0.04f, 0.11f));
                    }
                }
                // Gutter under the eave.
                var edge = ridge + down * slope;
                Prims.MeshObject(g, "Gutter", Prims.CylinderMesh(8), MaterialCache.Get(gutter), edge + new Vector3(0f, -0.02f, s * 0.04f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.12f, RX, 0.13f));
                if (steep)
                {
                    // Bargeboards along the verges of both gables.
                    for (int end = -1; end <= 1; end += 2)
                        Prims.MeshObject(g, "Bargeboard", Prims.CubeMesh, timber, new Vector3(end * (RX * 0.5f - 0.05f), 0f, 0f) + ridge + down * (slope * 0.5f) - normal * 0.07f, rot, new Vector3(0.1f, 0.22f, slope));
                }
                else if (ha >= 1f)
                {
                    // Attic vent on each gable end.
                    float vx = s * (atticLen * 0.5f + 0.012f);
                    Prims.MeshObject(g, "VentRing", Prims.CylinderMesh(14), look.trimMat, new Vector3(vx, ha * 0.4f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.46f, 0.05f, 0.46f));
                    Prims.MeshObject(g, "VentGrille", Prims.CylinderMesh(14), MaterialCache.Get(MetalDark), new Vector3(vx + s * 0.008f, ha * 0.4f, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.32f, 0.05f, 0.32f));
                }
                if (steep)
                {
                    // A small window under each gable peak, with its shutters.
                    float vx = s * (atticLen * 0.5f + 0.012f);
                    Prims.Cube(g, "GableWindow", new Vector3(vx, ha * 0.36f, 0f), new Vector3(0.05f, 0.62f, 0.56f), look.glassMat);
                    Prims.Cube(g, "GableFrame", new Vector3(vx - s * 0.006f, ha * 0.36f, 0f), new Vector3(0.05f, 0.74f, 0.68f), look.trimMat);
                    for (int k = -1; k <= 1; k += 2)
                        Prims.Cube(g, "GableShutter", new Vector3(vx + s * 0.01f, ha * 0.36f, k * 0.5f), new Vector3(0.04f, 0.66f, 0.26f), MaterialCache.Get(look.shutter, SurfaceKind.Siding));
                }
            }
            if (snowy) Prims.MeshObject(g, "RidgeSnow", Prims.CylinderMesh(10), white, ridge + Vector3.up * (t + 0.1f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.36f, RX - 0.2f, 0.52f));
            else Prims.MeshObject(g, "RidgeCap", Prims.CylinderMesh(10), tiles, ridge + Vector3.up * (t + 0.01f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.2f, RX + 0.04f, 0.28f));

            bool reverse = look.curtains && (ridgeX ? b.door.side == "N" : b.door.side == "E");
            if (look.curtains && A >= 2.5f && atticLen >= 6f)
            {
                RoofWindows(g, look, atticLen, A, ha, deg, reverse, snowy, metal, b.x + b.z * 3);
            }

            // Chimney on the far slope: brick, or fieldstone in the mountains.
            float chimneyTop = ha + 0.55f, chimneyBase = 0.25f;
            var cpos = new Vector3(atticLen * 0.24f, 0f, (reverse ? -A : A) * 0.45f);
            var stack = steep ? MaterialCache.Get(MaterialCache.Hex("#8F8D88"), SurfaceKind.Stone) : MaterialCache.Get(Terracotta, SurfaceKind.Brick);
            Prims.Cube(g, "Chimney", cpos + Vector3.up * (chimneyBase + chimneyTop) * 0.5f, new Vector3(0.5f, chimneyTop - chimneyBase, 0.5f), stack);
            Prims.RoundedCube(g, "ChimneyCap", cpos + Vector3.up * (chimneyTop + 0.045f), new Vector3(0.64f, 0.09f, 0.64f), 0.025f, MaterialCache.Get(Curb, SurfaceKind.Concrete));
            if (snowy) Prims.RoundedCube(g, "ChimneySnow", cpos + Vector3.up * (chimneyTop + 0.14f), new Vector3(0.6f, 0.12f, 0.6f), 0.05f, white, 2);
            else Prims.Cylinder(g, "ChimneyPot", cpos + Vector3.up * (chimneyTop + 0.2f), 0.22f, 0.22f, MaterialCache.Shade(Terracotta, 0.9f), false, 10);
            if (look.hash > 0.4f && !regional && !snowy) Antenna(g, new Vector3(-atticLen * 0.3f, ha - 0.1f, 0f));
            return ha + (snowy ? 0.35f : 0.15f);
        }

        /// <summary>
        /// The roof of a barn: two steep lower slopes and two shallow upper ones (a gambrel), in seamed metal, with the
        /// hay door and its hoist beam in each gable, white boards along the verges and a louvred cupola on the ridge.
        /// </summary>
        static float GambrelRoof(Transform roof, BuildingDef b, Look look)
        {
            bool ridgeX = b.w >= b.d;
            var g = Prims.Empty(roof, "Gambrel", Vector3.zero).transform;
            if (!ridgeX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
            float len = (ridgeX ? b.w : b.d) - 0.75f, span = (ridgeX ? b.d : b.w) - 0.75f, A = span * 0.5f;
            float knee = A * 0.6f, h1 = Mathf.Min(A * 0.62f, 3.2f), h2 = knee * 0.42f, top = h1 + h2;
            const float t = 0.1f;
            float RX = len + 0.7f, eave = 0.3f;
            var metal = MaterialCache.Get(look.roof, SurfaceKind.MetalPanel);
            var wall = look.wallMat;
            // The body of the loft: a block between the knees, a prism over it, and a wedge under each lower slope.
            Prims.Cube(g, "Loft", new Vector3(0f, h1 * 0.5f, 0f), new Vector3(len, h1, knee * 2f), wall);
            Prims.GableRoof(g, "LoftTop", new Vector3(0f, h1, 0f), len, knee * 2f, h2, true, wall);
            float l1 = Mathf.Sqrt((A - knee) * (A - knee) + h1 * h1), a1 = Mathf.Atan2(h1, A - knee), l2 = Mathf.Sqrt(knee * knee + h2 * h2), a2 = Mathf.Atan2(h2, knee);
            float wedge = (A - knee) * h1 / l1;
            for (int s = -1; s <= 1; s += 2)
            {
                // Lower slope: from the knee down to the eave.
                var down1 = new Vector3(0f, -Mathf.Sin(a1), s * Mathf.Cos(a1));
                var n1 = new Vector3(0f, Mathf.Cos(a1), s * Mathf.Sin(a1));
                var rot1 = Quaternion.Euler(s * a1 * Mathf.Rad2Deg, 0f, 0f);
                var kneeAt = new Vector3(0f, h1, s * knee);
                Prims.MeshObject(g, "Wedge", Prims.CubeMesh, wall, kneeAt + down1 * (l1 * 0.5f) - n1 * (wedge * 0.5f), rot1, new Vector3(len - 0.02f, wedge, l1));
                Prims.MeshObject(g, "LowerSlope", Prims.CubeMesh, metal, kneeAt + down1 * ((l1 + eave) * 0.5f) + n1 * (t * 0.5f), rot1, new Vector3(RX, t, l1 + eave));
                // Upper slope: from the ridge down to the knee, oversailing it a little.
                var down2 = new Vector3(0f, -Mathf.Sin(a2), s * Mathf.Cos(a2));
                var n2 = new Vector3(0f, Mathf.Cos(a2), s * Mathf.Sin(a2));
                var rot2 = Quaternion.Euler(s * a2 * Mathf.Rad2Deg, 0f, 0f);
                var ridgeAt = new Vector3(0f, top, 0f);
                Prims.MeshObject(g, "UpperSlope", Prims.CubeMesh, metal, ridgeAt + down2 * ((l2 + 0.12f) * 0.5f) + n2 * (t * 0.5f), rot2, new Vector3(RX, t, l2 + 0.12f));
                if (GraphicsQuality.RoofRelief)
                    for (float lx = -RX * 0.5f + 0.35f; lx < RX * 0.5f - 0.1f; lx += 0.7f)
                    {
                        Prims.MeshObject(g, "Seam", Prims.CubeMesh, metal, new Vector3(lx, 0f, 0f) + kneeAt + down1 * ((l1 + eave) * 0.5f) + n1 * (t + 0.02f), rot1, new Vector3(0.04f, 0.05f, l1 + eave - 0.04f));
                        Prims.MeshObject(g, "Seam", Prims.CubeMesh, metal, new Vector3(lx, 0f, 0f) + ridgeAt + down2 * (l2 * 0.5f) + n2 * (t + 0.02f), rot2, new Vector3(0.04f, 0.05f, l2));
                    }
                // White boards along the verges of both gables.
                for (int end = -1; end <= 1; end += 2)
                {
                    var at = new Vector3(end * (RX * 0.5f - 0.05f), 0f, 0f);
                    Prims.MeshObject(g, "Verge", Prims.CubeMesh, look.trimMat, at + kneeAt + down1 * ((l1 + eave) * 0.5f) - n1 * 0.06f, rot1, new Vector3(0.1f, 0.2f, l1 + eave));
                    Prims.MeshObject(g, "Verge", Prims.CubeMesh, look.trimMat, at + ridgeAt + down2 * (l2 * 0.5f) - n2 * 0.06f, rot2, new Vector3(0.1f, 0.2f, l2));
                }
            }
            Prims.MeshObject(g, "RidgeCap", Prims.CylinderMesh(8), metal, new Vector3(0f, top + t, 0f), Quaternion.Euler(0f, 0f, 90f), new Vector3(0.2f, RX, 0.3f));
            // Hay door, frame and hoist beam in each gable.
            float dh = Mathf.Min(1.7f, h1 - 0.3f), dwid = Mathf.Min(1.5f, knee * 1.1f);
            var board = MaterialCache.Get(MaterialCache.Shade(look.wall, 0.82f), SurfaceKind.Planks);
            for (int end = -1; end <= 1; end += 2)
            {
                float fx = end * (len * 0.5f + 0.012f);
                Prims.Cube(g, "HayDoor", new Vector3(fx, 0.25f + dh * 0.5f, 0f), new Vector3(0.05f, dh, dwid), board);
                Prims.Cube(g, "HayDoorTop", new Vector3(fx + end * 0.01f, 0.25f + dh + 0.06f, 0f), new Vector3(0.05f, 0.12f, dwid + 0.24f), look.trimMat);
                Prims.Cube(g, "HayDoorSill", new Vector3(fx + end * 0.01f, 0.19f, 0f), new Vector3(0.05f, 0.12f, dwid + 0.24f), look.trimMat);
                for (int k = -1; k <= 1; k += 2) Prims.Cube(g, "HayDoorJamb", new Vector3(fx + end * 0.01f, 0.25f + dh * 0.5f, k * (dwid * 0.5f + 0.06f)), new Vector3(0.05f, dh, 0.12f), look.trimMat);
                float diag = Mathf.Sqrt(dh * dh + dwid * dwid) - 0.1f, ang = Mathf.Atan2(dh, dwid) * Mathf.Rad2Deg;
                for (int k = -1; k <= 1; k += 2)
                {
                    var brace = Prims.Cube(g, "HayBrace", new Vector3(fx + end * 0.012f, 0.25f + dh * 0.5f, 0f), new Vector3(0.04f, 0.09f, diag), look.trimMat);
                    brace.transform.localRotation = Quaternion.Euler(k * ang, 0f, 0f);
                }
                Prims.Cube(g, "Hoist", new Vector3(end * (len * 0.5f + 0.4f), top - 0.3f, 0f), new Vector3(1.0f, 0.14f, 0.14f), MaterialCache.Get(WoodDark, SurfaceKind.Wood));
            }
            // Cupola.
            Prims.Cube(g, "Cupola", new Vector3(0f, top + 0.5f, 0f), new Vector3(1.1f, 0.9f, 1.1f), look.trimMat);
            Prims.Cube(g, "Louvres", new Vector3(0f, top + 0.52f, 0f), new Vector3(1.13f, 0.5f, 0.7f), MaterialCache.Get(MetalDark));
            Prims.Cube(g, "LouvresX", new Vector3(0f, top + 0.52f, 0f), new Vector3(0.7f, 0.5f, 1.13f), MaterialCache.Get(MetalDark));
            Prims.MeshObject(g, "CupolaRoof", Prims.ConeMesh(4), metal, new Vector3(0f, top + 0.95f, 0f), Quaternion.Euler(0f, 45f, 0f), new Vector3(2.0f, 0.8f, 2.0f));
            Prims.Cylinder(g, "Vane", new Vector3(0f, top + 2.05f, 0f), 0.04f, 0.6f, MetalDark, false, 6);
            Prims.Cube(g, "VaneArrow", new Vector3(0f, top + 2.25f, 0f), new Vector3(0.7f, 0.05f, 0.03f), MetalDark);
            return top + 0.3f;
        }

        // ------------------------------------------------------------------ furniture

        static float ObjectHeight(string type)
        {
            switch (type)
            {
                case "bed": return 0.75f;
                case "fridge": return 1.8f;
                case "table": return 0.85f;
                case "shower": return 2.0f;
                case "sofa": return 0.9f;
                case "desk": return 1.1f;
                case "stove": return 1.05f;
                case "shelf": return 1.6f;
                case "checkout": return 1.2f;
                case "counter": return 1.15f;
                case "board": return 2.1f;
                case "bookshelf": return 1.9f;
                default: return 0.7f;
            }
        }

        static void BuildObject(WorldView view, BuildingDef b, ObjectDef o, Transform parent, Color accent)
        {
            float w = Mathf.Max(1, o.w), d = Mathf.Max(1, o.d);
            var center = new Vector3(b.x + o.x + w * 0.5f, 0.045f, b.z + o.z + d * 0.5f);
            var root = Prims.Empty(parent, "obj_" + o.type + (string.IsNullOrEmpty(o.id) ? "" : "_" + o.id), center);
            var t = root.transform;
            bool alongX = w >= d;
            float L = Mathf.Max(w, d), S = Mathf.Min(w, d);
            float hash = Prims.Hash(center.x, center.z, 7);

            // Detailed furniture (FurnitureBuilder); the switch below is the simple fallback.
            if (DetailedFurniture && FurnitureBuilder.IsKnown(o.type))
            {
                var place = buildContent != null && buildContent.places.TryGetValue(b.placeId ?? "", out var pd) ? pd.type : "";
                FurnitureBuilder.PlaceType = place;
                FurnitureBuilder.OrientAppliance(t,b,o);
                FurnitureBuilder.Build(t, o.type, w, d, o.owner, accent, center.x, center.z);
            }
            else switch (o.type)
            {
                case "bed":
                {
                    // Built with its length along local Z (head at +Z); rotated so the head points north or east.
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = S - 0.16f, Z = L - 0.14f;
                    Color blanket = o.owner == "player" ? Accents[5] : Accents[(int)(hash * 4f) % 4];
                    Prims.Cube(g, "Frame", new Vector3(0f, 0.17f, 0f), new Vector3(X, 0.34f, Z), Wood);
                    Prims.Cube(g, "Mattress", new Vector3(0f, 0.4f, 0f), new Vector3(X - 0.08f, 0.14f, Z - 0.08f), White);
                    Prims.Cube(g, "Blanket", new Vector3(0f, 0.475f, -Z * 0.15f), new Vector3(X - 0.04f, 0.05f, Z * 0.62f), blanket);
                    Prims.Cube(g, "Pillow", new Vector3(0f, 0.52f, Z * 0.5f - 0.32f), new Vector3(X * 0.62f, 0.1f, 0.3f), Cream);
                    Prims.Cube(g, "Head", new Vector3(0f, 0.45f, Z * 0.5f - 0.04f), new Vector3(X, 0.9f, 0.08f), WoodDark);
                    break;
                }
                case "fridge":
                {
                    float bw = Mathf.Min(w, 0.95f) - 0.2f, bd = Mathf.Min(d, 0.95f) - 0.22f;
                    Prims.Cube(t, "Body", new Vector3(0f, 0.9f, 0f), new Vector3(bw, 1.8f, bd), MaterialCache.Hex("#EEF2F4"));
                    Prims.Cube(t, "Split", new Vector3(0f, 1.2f, -bd * 0.5f - 0.005f), new Vector3(bw, 0.02f, 0.02f), Metal);
                    Prims.Cube(t, "HandleTop", new Vector3(bw * 0.32f, 1.5f, -bd * 0.5f - 0.02f), new Vector3(0.04f, 0.32f, 0.04f), Metal);
                    Prims.Cube(t, "HandleLow", new Vector3(bw * 0.32f, 0.85f, -bd * 0.5f - 0.02f), new Vector3(0.04f, 0.4f, 0.04f), Metal);
                    break;
                }
                case "table":
                {
                    float tw = w - 0.24f, td = d - 0.24f;
                    Prims.Cube(t, "Top", new Vector3(0f, 0.74f, 0f), new Vector3(tw, 0.07f, td), WoodLight);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Prims.Cube(t, "Leg", new Vector3(sx * (tw * 0.5f - 0.08f), 0.35f, sz * (td * 0.5f - 0.08f)), new Vector3(0.08f, 0.7f, 0.08f), Wood);
                    Prims.Bead(t, "Bowl", new Vector3(0f, 0.82f, 0f), new Vector3(0.28f, 0.14f, 0.28f), Accents[1]);
                    break;
                }
                case "shower":
                {
                    Color tile = MaterialCache.Hex("#BFE0EA");
                    Prims.Cube(t, "Tray", new Vector3(0f, 0.04f, 0f), new Vector3(w - 0.12f, 0.08f, d - 0.12f), MaterialCache.Hex("#DDEEF2"));
                    Prims.Cube(t, "TileN", new Vector3(0f, 1.0f, d * 0.5f - 0.1f), new Vector3(w - 0.12f, 2.0f, 0.06f), tile);
                    Prims.Cube(t, "TileE", new Vector3(w * 0.5f - 0.1f, 1.0f, 0f), new Vector3(0.06f, 2.0f, d - 0.12f), tile);
                    Prims.Cylinder(t, "Pipe", new Vector3(w * 0.5f - 0.2f, 1.0f, d * 0.5f - 0.2f), 0.05f, 2.0f, Metal, false, 6);
                    Prims.Cube(t, "Head", new Vector3(w * 0.5f - 0.36f, 1.96f, d * 0.5f - 0.36f), new Vector3(0.22f, 0.05f, 0.22f), Metal);
                    break;
                }
                case "sofa":
                {
                    // Length along local X, backrest at +Z; rotated so the back is to the north or east.
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.16f, Z = S - 0.16f;
                    Color fabric = MaterialCache.Hex("#86B6B0");
                    Prims.Cube(g, "Base", new Vector3(0f, 0.2f, 0f), new Vector3(X, 0.4f, Z), fabric);
                    Prims.Cube(g, "Back", new Vector3(0f, 0.55f, Z * 0.5f - 0.1f), new Vector3(X, 0.6f, 0.2f), MaterialCache.Shade(fabric, 0.9f));
                    Prims.Cube(g, "ArmL", new Vector3(-X * 0.5f + 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.36f, Z), MaterialCache.Shade(fabric, 0.9f));
                    Prims.Cube(g, "ArmR", new Vector3(X * 0.5f - 0.1f, 0.42f, 0f), new Vector3(0.2f, 0.36f, Z), MaterialCache.Shade(fabric, 0.9f));
                    Prims.Cube(g, "Cushion", new Vector3(0f, 0.43f, -0.06f), new Vector3(X - 0.44f, 0.08f, Z - 0.3f), MaterialCache.Shade(fabric, 1.1f));
                    break;
                }
                case "desk":
                {
                    float tw = w - 0.18f, td = d - 0.3f;
                    Prims.Cube(t, "Top", new Vector3(0f, 0.7f, 0.08f), new Vector3(tw, 0.06f, td), WoodLight);
                    Prims.Cube(t, "SideL", new Vector3(-tw * 0.5f + 0.04f, 0.34f, 0.08f), new Vector3(0.06f, 0.68f, td - 0.06f), Wood);
                    Prims.Cube(t, "SideR", new Vector3(tw * 0.5f - 0.04f, 0.34f, 0.08f), new Vector3(0.06f, 0.68f, td - 0.06f), Wood);
                    Prims.Cube(t, "Book", new Vector3(-tw * 0.18f, 0.755f, 0.05f), new Vector3(0.26f, 0.05f, 0.34f), Accents[(int)(hash * 8f) % 8]);
                    Prims.Cube(t, "Stool", new Vector3(0f, 0.22f, -d * 0.5f + 0.2f), new Vector3(0.34f, 0.44f, 0.3f), Accents[(int)(hash * 5f + 3f) % 8]);
                    break;
                }
                case "stove":
                {
                    float bw = w - 0.18f, bd = d - 0.18f;
                    Prims.Cube(t, "Body", new Vector3(0f, 0.43f, 0f), new Vector3(bw, 0.86f, bd), MaterialCache.Hex("#F1F1EE"));
                    Prims.Cube(t, "Plate", new Vector3(0f, 0.875f, 0f), new Vector3(bw, 0.03f, bd), MetalDark);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Prims.Cylinder(t, "Burner", new Vector3(sx * bw * 0.22f, 0.9f, sz * bd * 0.22f), 0.2f, 0.02f, MaterialCache.Hex("#2E3033"), false, 8);
                    Prims.Cube(t, "Oven", new Vector3(0f, 0.4f, -bd * 0.5f - 0.01f), new Vector3(bw - 0.2f, 0.45f, 0.02f), MaterialCache.Hex("#5A5F66"));
                    Prims.Cylinder(t, "Pot", new Vector3(bw * 0.22f, 0.98f, bd * 0.22f), 0.22f, 0.14f, MaterialCache.Hex("#C9CED6"), false, 8);
                    break;
                }
                case "shelf":
                {
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.12f, Z = Mathf.Min(S - 0.3f, 0.7f);
                    Prims.Cube(g, "Base", new Vector3(0f, 0.1f, 0f), new Vector3(X, 0.2f, Z), MaterialCache.Hex("#8E99A8"));
                    Prims.Cube(g, "Back", new Vector3(0f, 0.85f, 0f), new Vector3(X, 1.5f, 0.06f), MaterialCache.Hex("#C9D1DB"));
                    float[] levels = { 0.2f, 0.62f, 1.07f };
                    for (int lv = 0; lv < levels.Length; lv++)
                    {
                        if (lv > 0) Prims.Cube(g, "Board", new Vector3(0f, levels[lv] - 0.02f, 0f), new Vector3(X, 0.04f, Z), MaterialCache.Hex("#E8ECF1"));
                        int n = Mathf.Max(1, Mathf.RoundToInt(X / 0.66f));
                        float step = X / n;
                        for (int k = 0; k < n; k++)
                        {
                            float px = -X * 0.5f + (k + 0.5f) * step;
                            float hh = 0.2f + Prims.Hash(center.x + k, center.z + lv, 3) * 0.12f;
                            Color c = Accents[(int)(Prims.Hash(center.x + k * 1.7f, center.z + lv * 2.3f, 5) * 8f) % 8];
                            Prims.Cube(g, "Goods", new Vector3(px, levels[lv] + hh * 0.5f, 0f), new Vector3(step - 0.14f, hh, Z - 0.12f), c);
                        }
                    }
                    break;
                }
                case "checkout":
                {
                    float bw = w - 0.34f, bd = d - 0.2f;
                    Prims.Cube(t, "Counter", new Vector3(0f, 0.45f, 0f), new Vector3(bw, 0.9f, bd), MaterialCache.Hex("#E7E2D8"));
                    Prims.Cube(t, "Belt", new Vector3(0f, 0.91f, -0.05f), new Vector3(bw - 0.12f, 0.02f, bd - 0.3f), MetalDark);
                    Prims.Cube(t, "Register", new Vector3(0f, 1.04f, bd * 0.5f - 0.2f), new Vector3(0.32f, 0.24f, 0.28f), MaterialCache.Hex("#5C6470"));
                    Prims.Cylinder(t, "Pole", new Vector3(bw * 0.5f - 0.06f, 1.3f, bd * 0.5f - 0.08f), 0.05f, 0.8f, Metal, false, 6);
                    Prims.Cube(t, "Lane", new Vector3(bw * 0.5f - 0.06f, 1.78f, bd * 0.5f - 0.08f), new Vector3(0.3f, 0.22f, 0.06f), accent);
                    break;
                }
                case "counter":
                {
                    Prims.Cube(t, "Body", new Vector3(0f, 0.5f, 0f), new Vector3(w - 0.12f, 1.0f, d - 0.34f), Wood);
                    Prims.Cube(t, "Top", new Vector3(0f, 1.025f, 0f), new Vector3(w - 0.04f, 0.05f, d - 0.24f), MaterialCache.Hex("#F3EDE2"));
                    Prims.Cube(t, "Register", new Vector3(w * 0.5f - 0.45f, 1.16f, 0f), new Vector3(0.32f, 0.22f, 0.28f), MaterialCache.Hex("#5C6470"));
                    Prims.Bead(t, "Jar", new Vector3(-w * 0.5f + 0.4f, 1.17f, 0f), new Vector3(0.22f, 0.26f, 0.22f), Accents[(int)(hash * 8f) % 8]);
                    break;
                }
                case "board":
                {
                    // Hangs on the far edge of its cells (north when wide, east when deep), facing the camera.
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.1f, edge = S * 0.5f;
                    Prims.Cube(g, "Frame", new Vector3(0f, 1.5f, edge - 0.06f), new Vector3(X, 1.12f, 0.06f), Wood);
                    Prims.Cube(g, "Surface", new Vector3(0f, 1.5f, edge - 0.1f), new Vector3(X - 0.16f, 0.96f, 0.04f), MaterialCache.Hex("#3F6B58"));
                    Prims.Cube(g, "Tray", new Vector3(0f, 0.97f, edge - 0.14f), new Vector3(X - 0.3f, 0.04f, 0.1f), Wood);
                    break;
                }
                case "bookshelf":
                {
                    var g = Prims.Empty(t, "g", Vector3.zero).transform;
                    if (!alongX) g.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float X = L - 0.12f, edge = S * 0.5f;
                    Prims.Cube(g, "Body", new Vector3(0f, 0.95f, edge - 0.24f), new Vector3(X, 1.9f, 0.36f), WoodDark);
                    float[] rows = { 0.32f, 0.77f, 1.22f, 1.67f };
                    for (int r = 0; r < rows.Length; r++)
                    {
                        Color c = Accents[(int)(Prims.Hash(center.x + r * 3.1f, center.z, 11) * 8f) % 8];
                        Prims.Cube(g, "Books", new Vector3(0f, rows[r], edge - 0.28f), new Vector3(X - 0.16f, 0.3f, 0.36f), c);
                    }
                    break;
                }
                default:
                    Prims.Cube(t, "Crate", new Vector3(0f, 0.3f, 0f), new Vector3(w - 0.24f, 0.6f, d - 0.24f), MaterialCache.Hex("#C9B79C"));
                    break;
            }

            float oh = DetailedFurniture && FurnitureBuilder.IsKnown(o.type) ? FurnitureBuilder.Height(o.type) : ObjectHeight(o.type);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, oh * 0.5f, 0f);
            box.size = new Vector3(w - 0.05f, oh, d - 0.05f);
            var it = root.AddComponent<Interactable>();
            it.kind = InteractableKind.Object;
            it.placeId = b.placeId;
            it.objectType = o.type ?? "";
            it.objectId = o.id ?? "";
            it.objectOwner = o.owner ?? "";
            it.focusPoint = new Vector3(center.x, 0f, center.z);
            view.interactables.Add(it);
            view.objectInteractables.Add(it);
        }

        // ------------------------------------------------------------------ props

        static void BuildProp(WorldView view, PropDef p, Transform parent)
        {
            var root = Prims.Empty(parent, "prop_" + p.type + (string.IsNullOrEmpty(p.id) ? "" : "_" + p.id), new Vector3(p.x, 0f, p.z));
            var t = root.transform;
            if (p.rot != 0f) t.localRotation = Quaternion.Euler(0f, p.rot, 0f);
            float h = Prims.Hash(p.x, p.z, 1), h2 = Prims.Hash(p.x, p.z, 2);
            Vector3 colCenter = new Vector3(0f, 0.75f, 0f), colSize = new Vector3(1.2f, 1.5f, 1.2f);

            if (DetailedProps && PropBuilder.IsKnown(p.type))
            {
                // Detailed trees, vehicles and street furniture (PropBuilder); the switch below is the simple fallback.
                PropBuilder.BuildWithDetail(t, p.type, p.x, p.z, p.rot, GraphicsQuality.PropDetail);
                PropBuilder.TapBounds(p.type, p.x, p.z, out colCenter, out colSize);
            }
            else switch (p.type)
            {
                case "tree":
                {
                    float s = 0.85f + 0.4f * h;
                    Color g1 = Greens[(int)(h2 * 4f) % 4], g2 = Greens[((int)(h2 * 4f) + 2) % 4];
                    Prims.Cylinder(t, "Trunk", new Vector3(0f, 0.6f * s, 0f), 0.28f * s, 1.2f * s, MaterialCache.Hex("#9A7B5B"), false, 6);
                    if (h > 0.62f)
                    {
                        Prims.Cone(t, "Crown", new Vector3(0f, 0.95f * s, 0f), 1.75f * s, 1.5f * s, g1);
                        Prims.Cone(t, "Top", new Vector3(0f, 1.85f * s, 0f), 1.25f * s, 1.3f * s, g2);
                    }
                    else
                    {
                        Prims.Sphere(t, "Crown", new Vector3(0f, 1.85f * s, 0f), new Vector3(1.7f, 1.45f, 1.7f) * s, g1);
                        Prims.Sphere(t, "Puff", new Vector3(0.36f * s, 2.45f * s, -0.16f * s), new Vector3(1.1f, 0.95f, 1.1f) * s, g2);
                    }
                    colCenter = new Vector3(0f, 1.4f * s, 0f); colSize = new Vector3(1.4f * s, 2.8f * s, 1.4f * s);
                    break;
                }
                case "bench":
                    Prims.Cube(t, "Seat", new Vector3(0f, 0.42f, 0f), new Vector3(1.5f, 0.07f, 0.45f), Wood);
                    Prims.Cube(t, "Back", new Vector3(0f, 0.74f, 0.2f), new Vector3(1.5f, 0.38f, 0.06f), Wood);
                    Prims.Cube(t, "LegL", new Vector3(-0.6f, 0.2f, 0f), new Vector3(0.08f, 0.4f, 0.4f), Metal);
                    Prims.Cube(t, "LegR", new Vector3(0.6f, 0.2f, 0f), new Vector3(0.08f, 0.4f, 0.4f), Metal);
                    colCenter = new Vector3(0f, 0.5f, 0.05f); colSize = new Vector3(1.6f, 1.0f, 0.7f);
                    break;
                case "lamp":
                    Prims.Cylinder(t, "Base", new Vector3(0f, 0.08f, 0f), 0.26f, 0.16f, MetalDark, false, 8);
                    Prims.Cylinder(t, "Pole", new Vector3(0f, 1.5f, 0f), 0.09f, 3.0f, Metal, false, 6);
                    Prims.Sphere(t, "Light", new Vector3(0f, 3.08f, 0f), new Vector3(0.36f, 0.32f, 0.36f), MaterialCache.Hex("#FFE9A8"));
                    colCenter = new Vector3(0f, 1.6f, 0f); colSize = new Vector3(0.5f, 3.2f, 0.5f);
                    break;
                case "playground":
                {
                    Color blue = Accents[5], red = Accents[0], yellow = Accents[2], orange = Accents[1];
                    // Swing set.
                    Prims.Cube(t, "SwingBar", new Vector3(-0.6f, 2.1f, 0f), new Vector3(2.1f, 0.08f, 0.08f), red);
                    Prims.Cube(t, "SwingPostL", new Vector3(-1.6f, 1.05f, 0f), new Vector3(0.09f, 2.1f, 0.09f), blue);
                    Prims.Cube(t, "SwingPostR", new Vector3(0.4f, 1.05f, 0f), new Vector3(0.09f, 2.1f, 0.09f), blue);
                    for (int k = 0; k < 2; k++)
                    {
                        float sx = -1.1f + k * 0.95f;
                        Prims.Cube(t, "Seat", new Vector3(sx, 0.5f, 0f), new Vector3(0.42f, 0.05f, 0.2f), yellow);
                        Prims.Cube(t, "RopeA", new Vector3(sx - 0.18f, 1.3f, 0f), new Vector3(0.025f, 1.6f, 0.025f), Metal);
                        Prims.Cube(t, "RopeB", new Vector3(sx + 0.18f, 1.3f, 0f), new Vector3(0.025f, 1.6f, 0.025f), Metal);
                    }
                    // Slide.
                    Prims.Cube(t, "Deck", new Vector3(1.4f, 1.0f, 0.55f), new Vector3(0.8f, 0.08f, 0.8f), orange);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Prims.Cube(t, "DeckPost", new Vector3(1.4f + sx * 0.35f, 0.5f, 0.55f + sz * 0.35f), new Vector3(0.08f, 1.0f, 0.08f), blue);
                    var chute = Prims.Cube(t, "Chute", new Vector3(1.4f, 0.55f, -0.7f), new Vector3(0.6f, 0.06f, 1.95f), yellow);
                    chute.transform.localRotation = Quaternion.Euler(-27.5f, 0f, 0f);
                    // Sandbox.
                    Prims.Cube(t, "Sand", new Vector3(-0.5f, 0.06f, -1.35f), new Vector3(1.7f, 0.12f, 1.0f), MaterialCache.Hex("#EBD9A8"));
                    colCenter = new Vector3(0f, 1.1f, -0.3f); colSize = new Vector3(4.0f, 2.2f, 3.2f);
                    break;
                }
                case "fountain":
                {
                    Color stone = MaterialCache.Hex("#D9D4C7"), water = MaterialCache.Hex("#9FD6E8");
                    Prims.Cylinder(t, "Basin", new Vector3(0f, 0.25f, 0f), 2.8f, 0.5f, stone, false, 8);
                    Prims.Cylinder(t, "Water", new Vector3(0f, 0.47f, 0f), 2.4f, 0.1f, water, false, 8);
                    Prims.Cylinder(t, "Column", new Vector3(0f, 0.85f, 0f), 0.35f, 1.0f, stone, false, 8);
                    Prims.Cylinder(t, "Bowl", new Vector3(0f, 1.32f, 0f), 1.0f, 0.14f, stone, false, 8);
                    Prims.Cylinder(t, "BowlWater", new Vector3(0f, 1.38f, 0f), 0.8f, 0.06f, water, false, 8);
                    Prims.Bead(t, "Jet", new Vector3(0f, 1.56f, 0f), new Vector3(0.2f, 0.36f, 0.2f), MaterialCache.Hex("#CFEFF8"));
                    colCenter = new Vector3(0f, 0.8f, 0f); colSize = new Vector3(2.9f, 1.6f, 2.9f);
                    break;
                }
                case "busstop":
                {
                    Color blue = Accents[5];
                    Prims.Cube(t, "Roof", new Vector3(0f, 2.3f, 0f), new Vector3(2.6f, 0.1f, 1.2f), blue);
                    Prims.Cube(t, "PostL", new Vector3(-1.2f, 1.15f, 0.5f), new Vector3(0.08f, 2.3f, 0.08f), Metal);
                    Prims.Cube(t, "PostR", new Vector3(1.2f, 1.15f, 0.5f), new Vector3(0.08f, 2.3f, 0.08f), Metal);
                    Prims.Cube(t, "Panel", new Vector3(0f, 1.3f, 0.52f), new Vector3(2.4f, 1.6f, 0.05f), MaterialCache.Hex("#CFE8F2"));
                    Prims.Cube(t, "Bench", new Vector3(0f, 0.45f, 0.25f), new Vector3(1.8f, 0.07f, 0.4f), Wood);
                    Prims.Cube(t, "BenchLegL", new Vector3(-0.75f, 0.21f, 0.25f), new Vector3(0.07f, 0.42f, 0.36f), Metal);
                    Prims.Cube(t, "BenchLegR", new Vector3(0.75f, 0.21f, 0.25f), new Vector3(0.07f, 0.42f, 0.36f), Metal);
                    Prims.Cylinder(t, "SignPole", new Vector3(1.65f, 1.3f, -0.3f), 0.07f, 2.6f, Metal, false, 6);
                    Prims.Cube(t, "Sign", new Vector3(1.65f, 2.4f, -0.3f), new Vector3(0.46f, 0.46f, 0.05f), MaterialCache.Hex("#3B82C4"));
                    Prims.Cube(t, "SignMark", new Vector3(1.65f, 2.4f, -0.33f), new Vector3(0.26f, 0.16f, 0.02f), White);
                    colCenter = new Vector3(0.2f, 1.25f, 0.1f); colSize = new Vector3(3.2f, 2.5f, 1.5f);
                    break;
                }
                case "bush":
                    Prims.Ball(t, "Bush", new Vector3(0f, 0.3f, 0f), new Vector3(0.95f, 0.62f, 0.95f) * (0.85f + h * 0.3f), Greens[(int)(h2 * 4f) % 4]);
                    Prims.Ball(t, "Bush2", new Vector3(0.3f, 0.25f, 0.2f), new Vector3(0.6f, 0.5f, 0.6f), Greens[((int)(h2 * 4f) + 1) % 4]);
                    colCenter = new Vector3(0f, 0.35f, 0f); colSize = new Vector3(1.1f, 0.7f, 1.1f);
                    break;
                case "car":
                {
                    Color body = CarColors[(int)(h * CarColors.Length) % CarColors.Length];
                    Prims.Cube(t, "Body", new Vector3(0f, 0.52f, 0f), new Vector3(1.7f, 0.5f, 3.9f), body);
                    Prims.Cube(t, "Cabin", new Vector3(0f, 1.0f, -0.15f), new Vector3(1.5f, 0.46f, 2.0f), Glass);
                    Prims.Cube(t, "Roof", new Vector3(0f, 1.26f, -0.15f), new Vector3(1.54f, 0.07f, 2.04f), body);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            var wheel = Prims.Cylinder(t, "Wheel", new Vector3(sx * 0.82f, 0.32f, sz * 1.22f), 0.64f, 0.26f, MaterialCache.Hex("#2E3033"), false, 10);
                            wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                        }
                    Prims.Cube(t, "LightL", new Vector3(-0.55f, 0.58f, 1.96f), new Vector3(0.3f, 0.14f, 0.04f), MaterialCache.Hex("#FFE9A8"));
                    Prims.Cube(t, "LightR", new Vector3(0.55f, 0.58f, 1.96f), new Vector3(0.3f, 0.14f, 0.04f), MaterialCache.Hex("#FFE9A8"));
                    colCenter = new Vector3(0f, 0.7f, 0f); colSize = new Vector3(1.8f, 1.4f, 4.0f);
                    break;
                }
                case "flower":
                {
                    Color[] petals = { Accents[7], Accents[2], Accents[0], White, Accents[6] };
                    NoShadowCast(Prims.Cylinder(t, "Patch", new Vector3(0f, 0.05f, 0f), 1.0f, 0.1f, Greens[0], false, 8));
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * 1.2566f + h * 6.28f, r = 0.16f + Prims.Hash(p.x + k, p.z, 9) * 0.2f;
                        Prims.Bead(t, "Flower", new Vector3(Mathf.Cos(a) * r, 0.17f, Mathf.Sin(a) * r), new Vector3(0.15f, 0.13f, 0.15f), petals[(k + (int)(h2 * 5f)) % 5]);
                    }
                    colCenter = new Vector3(0f, 0.15f, 0f); colSize = new Vector3(1.0f, 0.3f, 1.0f);
                    break;
                }
                default:
                    Prims.Cube(t, "Prop", new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), MaterialCache.Hex("#C9B79C"));
                    break;
            }

            if (string.IsNullOrEmpty(p.placeId)) return;
            var box = root.AddComponent<BoxCollider>();
            box.center = colCenter;
            box.size = colSize;
            var it = root.AddComponent<Interactable>();
            it.kind = InteractableKind.Object;
            it.placeId = p.placeId;
            it.objectType = p.type ?? "";
            it.objectId = p.id ?? "";
            it.focusPoint = new Vector3(p.x, 0f, p.z);
            view.interactables.Add(it);
            view.objectInteractables.Add(it);
        }
    }
}
