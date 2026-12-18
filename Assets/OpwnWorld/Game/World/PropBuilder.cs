using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Detailed outdoor props (trees, vehicles, street furniture, yard items), all procedural. Each type is baked once into a
    /// cached <see cref="OutdoorModel"/>; instances differ by transform and colours picked from <see cref="Prims.Hash"/>,
    /// so a layout always looks the same. Parts that never move go under the root's "Static" child and animated parts under
    /// "Dynamic" (see <see cref="ExtractDynamic"/>).
    /// Local axes follow the old WorldBuilder props: benches and shelters face -Z, vehicles point towards +Z.
    /// </summary>
    public static partial class PropBuilder
    {
        /// <summary>Every prop type <see cref="Build(Transform, string, float, float, float)"/> understands.</summary>
        public static readonly string[] Types =
        {
            // the original nine
            "tree", "bush", "flower", "lamp", "bench", "car", "busstop", "fountain", "playground",
            // explicit tree species
            "tree_shade", "tree_ipe", "tree_palm", "tree_mango", "tree_ornamental", "tree_pine", "tree_flamboyant",
            // parks, courts, pool club, gas station and upscale streets (Props/PropPark.cs)
            "picnic_table", "litter_bin", "hoop", "goal", "lounger", "parasol", "fuel_pump", "fuel_canopy", "hedge", "planter", "bike_rack",
            "sculpture", "flagpole",
            // the airfield (Props/PropAirport.cs)
            "airliner", "light_plane", "control_tower", "jet_bridge", "hangar", "windsock", "floodlight", "radar", "baggage_train", "airfence",
            // parks and gardens (Props/PropGarden.cs)
            "fountain_grand", "gazebo", "rose_bed", "bush_big", "reeds", "rock", "pond",
            // yards behind factories and workshops (Props/PropYard.cs)
            "site_crane", "dumpster", "pallet_stack", "barrels", "container", "scrap_pile", "tyre_stack", "trash_bags", "crate_stack", "pipe_stack", "forklift", "weeds",
            // the seaside (Props/PropBeach.cs)
            "lighthouse", "lifeguard_tower", "sailboat", "fishing_boat", "beach_kiosk", "surf_rack", "volley_net", "buoy", "coach",
            "tree_fir_snow", "bush_snow", "snowman", "snow_pile", "log_pile", "sled", "ski_rack", "lift_station", "lift_tower", "ski_gate", "snow_fence", "fire_pit", "skate_hut",
            "silo", "windmill", "tractor", "hay_bale", "scarecrow", "fence_wood", "cow", "water_trough", "market_stall"
        };

        static readonly HashSet<string> Known = new HashSet<string>(Types);

        /// <summary>When true, <see cref="Build(Transform, string, float, float, float)"/> uses the low-detail tree meshes (under 500 triangles each).</summary>
        public static bool LowDetailTrees = false;

        /// <summary>Detail of the prop being built (0 full, 1 lighter, 2 lightest): read by the models that have lighter versions.</summary>
        static int detailNow;

        public static bool IsKnown(string type) => type != null && Known.Contains(type);

        /// <summary>
        /// Builds a prop in the local space of <paramref name="root"/> (already placed at x,0,z and rotated).
        /// x/z only seed the deterministic variety.
        /// </summary>
        public static void Build(Transform root, string type, float x, float z, float rotDeg)
        {
            BuildWithDetail(root, type, x, z, rotDeg, LowDetailTrees ? 2 : 0);
        }

        /// <param name="detail">0 = full detail; 1 = lighter hedges, bushes and tree crowns; 2 = the low-detail trees as well.</param>
        public static void BuildWithDetail(Transform root, string type, float x, float z, float rotDeg, int detail)
        {
            if (root == null) return;
            detailNow = detail < 0 ? 0 : detail > 2 ? 2 : detail;
            switch (type)
            {
                case "tree": BuildTree(root, TreeSpeciesAt(x, z), x, z, detail); break;
                case "tree_shade": case "tree_ipe": case "tree_palm": case "tree_mango": case "tree_ornamental": case "tree_pine": case "tree_flamboyant":
                    BuildTree(root, type, x, z, detail); break;
                default:
                    if (!BuildOther(root, type, x, z, rotDeg, detail) && !BuildPark(root, type, x, z) && !BuildAirport(root, type, x, z) && !BuildGarden(root, type, x, z) && !BuildYard(root, type, x, z) && !BuildBeach(root, type, x, z) && !BuildCoach(root, type, x, z)
                        && !BuildSnow(root, type, x, z, detail) && !BuildFarm(root, type, x, z))
                        Prims.Cube(OutdoorModel.Child(root, "Static"), "Prop", new Vector3(0f, 0.3f, 0f), new Vector3(0.6f, 0.6f, 0.6f), Hex("#C9B79C"));
                    break;
            }
        }

        /// <summary>
        /// Tap box of a prop in its local space (what WorldBuilder gives to the BoxCollider of interactable props).
        /// </summary>
        public static void TapBounds(string type, float x, float z, out Vector3 center, out Vector3 size)
        {
            center = new Vector3(0f, 0.75f, 0f); size = new Vector3(1.2f, 1.5f, 1.2f);
            switch (type)
            {
                case "tree": TreeBounds(TreeSpeciesAt(x, z), x, z, out center, out size); break;
                case "tree_shade": case "tree_ipe": case "tree_palm": case "tree_mango": case "tree_ornamental": case "tree_pine": case "tree_flamboyant":
                    TreeBounds(type, x, z, out center, out size); break;
                default: if (!ParkBounds(type, ref center, ref size) && !GardenBounds(type, ref center, ref size) && !YardBounds(type, ref center, ref size) && !BeachBounds(type, ref center, ref size) && !CoachBounds(type, ref center, ref size)
                        && !SnowBounds(type, ref center, ref size) && !FarmBounds(type, ref center, ref size)) OtherBounds(type, x, z, ref center, ref size); break;
            }
        }

        /// <summary>
        /// Moves every "Dynamic" child found under <paramref name="propsRoot"/> (any depth) to <paramref name="dynamicRoot"/>,
        /// keeping world placement, so that the rest can be merged with StaticBatchingUtility. Call it before combining.
        /// </summary>
        public static void ExtractDynamic(Transform propsRoot, Transform dynamicRoot)
        {
            if (propsRoot == null || dynamicRoot == null) return;
            Pending.Clear();
            CollectDynamic(propsRoot);
            for (int i = 0; i < Pending.Count; i++)
            {
                var holder = new GameObject(Pending[i].parent != null ? Pending[i].parent.name : "Dynamic").transform;
                holder.SetParent(dynamicRoot, false);
                holder.position = Pending[i].position;
                holder.rotation = Pending[i].rotation;
                // Children keep their local placement relative to the prop root, which the holder now reproduces.
                while (Pending[i].childCount > 0) Pending[i].GetChild(0).SetParent(holder, false);
                Object.Destroy(Pending[i].gameObject);
            }
            Pending.Clear();
        }

        static readonly List<Transform> Pending = new List<Transform>();

        static void CollectDynamic(Transform t)
        {
            for (int i = 0; i < t.childCount; i++)
            {
                var child = t.GetChild(i);
                if (child.name == "Dynamic") Pending.Add(child);
                else if (child.name != "Static") CollectDynamic(child);
            }
        }

        // ------------------------------------------------------------------ lamps (night lighting hooks)

        /// <summary>A lantern created by a lamp prop: its glass renderer and its (disabled) point light.</summary>
        public struct LampHandle
        {
            public Transform root;
            public MeshRenderer glass;
            public Light light;
        }

        /// <summary>Every lantern built since the last <see cref="ClearRuntime"/>; night lighting switches these on.</summary>
        public static readonly List<LampHandle> Lamps = new List<LampHandle>();

        public static readonly Color LampGlassOff = Hex("#F3EBD2");
        public static readonly Color LampGlassOn = Hex("#FFE27A");

        /// <summary>Last state given to <see cref="SetLampsLit"/> (lanterns built later follow it).</summary>
        public static bool LampsLit { get; private set; }

        static readonly Light[] nearby = new Light[4];
        static readonly float[] distances = new float[4];
        static Vector3 lastFocus;

        // Limit overlapping lights on the same street mesh. Slight hysteresis keeps
        // a moving camera from switching two equally close lamps every frame.
        public static void FocusLamps(Vector3 focus)
        {
            lastFocus = focus;
            if (!LampsLit) return;
            int budget = GraphicsQuality.PropDetail == 0 ? 4 : GraphicsQuality.PropDetail == 1 ? 2 : 0;
            for(int i=0;i<budget;i++) { nearby[i]=null; distances[i]=24*24; }
            foreach(var lamp in Lamps)
            {
                var light=lamp.light;
                if(light==null || !light.gameObject.activeInHierarchy) continue;
                float d=(light.transform.position-focus).sqrMagnitude*(light.enabled?.89f:1);
                int slot=budget;
                while(slot>0 && d<distances[slot-1]) slot--;
                if(slot==budget) continue;
                for(int j=budget-1;j>slot;j--)
                {
                    distances[j]=distances[j-1];
                    nearby[j]=nearby[j-1];
                }
                distances[slot]=d;
                nearby[slot]=light;
            }
            foreach(var lamp in Lamps)
            {
                if(lamp.light==null) continue;
                bool on=false;
                for(int j=0;j<budget;j++) if(lamp.light==nearby[j]) on=true;
                if(lamp.light.enabled!=on) lamp.light.enabled=on;
            }
        }

        public static void SetLampsLit(bool lit)
        {
            LampsLit = lit;
            var material = OutdoorMaterials.For(OutdoorSurface.Lamp, lit ? LampGlassOn : LampGlassOff);
            for (int i = Lamps.Count - 1; i >= 0; i--)
            {
                if (Lamps[i].glass == null) { Lamps.RemoveAt(i); continue; }
                Lamps[i].glass.sharedMaterial = material;
                if (!lit && Lamps[i].light != null) Lamps[i].light.enabled = false;
            }
            if(lit) FocusLamps(lastFocus);
        }

        /// <summary>Forgets runtime handles (lamps, ambient pivots). Call when the world is destroyed.</summary>
        public static void ClearRuntime()
        {
            LampsLit=false;
            System.Array.Clear(nearby,0,nearby.Length);
            Lamps.Clear();
            OutdoorAmbient.Clear();
        }

        // ------------------------------------------------------------------ shared helpers

        static Color Hex(string hex) => MaterialCache.Hex(hex);

        static float H(float x, float z, int salt) => Prims.Hash(x, z, salt);

        static T Pick<T>(T[] options, float h) => options[Mathf.Min(options.Length - 1, (int)(h * options.Length))];

        /// <summary>Small deterministic generator for shaping models (never the game RNG).</summary>
        struct Rng
        {
            uint s;
            public Rng(int seed) { unchecked { s = (uint)seed * 747796405u + 2891336453u; } Next(); }
            public float Next() { unchecked { s = s * 1664525u + 1013904223u; } return (s >> 8) / 16777216f; }
            public float Range(float a, float b) => a + (b - a) * Next();
        }

        static readonly List<Vector3> Pts = new List<Vector3>(48);
        static readonly List<float> Radii = new List<float>(48);
        static readonly List<Vector2> Prof = new List<Vector2>(48);

        static Vector2 V(float x, float y) => new Vector2(x, y);
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        /// <summary>Grass tuft: a few bent blades (double-sided triangles) around a point. Uses the current part.</summary>
        static void Tuft(OutdoorSculpt s, Vector3 at, float height, int blades, ref Rng rng)
        {
            var b = s.Xf();
            for (int i = 0; i < blades; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), lean = rng.Range(0.25f, 0.6f) * height, h = height * rng.Range(0.7f, 1.1f);
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-dir.z, 0f, dir.x) * (height * 0.058f);
                Vector3 foot = at + dir * rng.Range(0f, height * 0.25f);
                var knee=foot+dir*lean*.25f+Vector3.up*h*.71f;
                b.DoubleQuad(foot-side,foot+side,knee+side*.76f,knee-side*.76f);
                b.DoubleTri(knee-side*.76f,knee+side*.76f,foot+dir*lean+Vector3.up*h*(.84f+.21f*Mathf.Sin(a)));
            }
        }

        /// <summary>Small flower facing up: a ring of petals around a centre, on the current frame. Petals and centre use the given tints.</summary>
        static void Daisy(OutdoorSculpt s, Vector3 at, float radius, int petals, OutdoorSurface surface, int petalTint, int centreTint, float tiltDeg, float yawDeg)
        {
            var rot = Quaternion.Euler(0f, yawDeg, 0f) * Quaternion.Euler(tiltDeg, 0f, 0f);
            var b = s.Use(surface, petalTint).Xf(at, rot);
            for (int i = 0; i < petals; i++)
            {
                float a0 = (i - 0.42f) * Mathf.PI * 2f / petals, a1 = (i + 0.42f) * Mathf.PI * 2f / petals, am = i * Mathf.PI * 2f / petals;
                Vector3 p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * (radius * 0.62f), p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)) * (radius * 0.62f);
                Vector3 tip = new Vector3(Mathf.Cos(am), 0.18f, Mathf.Sin(am)) * radius;
                b.FlatQuad(Vector3.zero, p1, tip, p0);   // clockwise seen from above
            }
            s.Use(surface, centreTint).Ball(at + rot * new Vector3(0f, radius * 0.12f, 0f), new Vector3(radius * 0.3f, radius * 0.2f, radius * 0.3f), rot, 1);
        }
    }
}
