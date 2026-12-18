using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Handle to everything WorldBuilder created: lookups for buildings, interactables and bounds.</summary>
    public class WorldView
    {
        internal readonly Dictionary<BuildingDef,int> roofVariants=new Dictionary<BuildingDef,int>();

        internal void AssignRoofs()
        {
            // Greedy colouring in stable layout order, independent of chunk load order.
            foreach(var b in layout.buildings)
            {
                if(b.roofType!="flat" || b.floors>1 || b.style=="mall") continue;
                int excluded=0;
                foreach(var pair in roofVariants)
                {
                    var other=pair.Key;
                    int dx=System.Math.Max(b.x-other.x-other.w,other.x-b.x-b.w);
                    int dz=System.Math.Max(b.z-other.z-other.d,other.z-b.z-b.d);
                    if((dx<0 && dz<=7) || (dz<0 && dx<=7)) excluded|=1<<pair.Value;
                }
                int variant=(int)(Rng.StableHash(b.placeId)&int.MaxValue)%6;
                for(int n=0;n<6 && (excluded&(1<<variant))!=0;n++) variant=(variant+1)%6;
                roofVariants.Add(b,variant);
            }
        }

        public System.Collections.Generic.Dictionary<string,int> paint;
        public Transform root;
        /// <summary>Geometry that never moves (baked into combined meshes) plus the collider-only objects of furniture and props.</summary>
        public Transform staticRoot;
        /// <summary>Geometry that animates (cutaway walls, roofs) and building roots with their colliders.</summary>
        public Transform dynamicRoot;
        public readonly Dictionary<string, BuildingView> buildings = new Dictionary<string, BuildingView>();
        public readonly List<BuildingView> buildingList = new List<BuildingView>();
        /// <summary>Every tappable thing created by the builder.</summary>
        public readonly List<Interactable> interactables = new List<Interactable>();
        public readonly List<Interactable> placeInteractables = new List<Interactable>();
        public readonly List<Interactable> objectInteractables = new List<Interactable>();
        /// <summary>Open-air places (plaza, bus stop...): placeId -> rect in world XZ.</summary>
        public readonly Dictionary<string, Rect> areas = new Dictionary<string, Rect>();
        /// <summary>Playable map bounds: x in [0,width], z in [0,depth].</summary>
        public Bounds bounds;
        public Collider groundCollider;
        /// <summary>What the build created (renderers, triangles...), for the debug overlay and for budgeting.</summary>
        public readonly BuildStats stats = new BuildStats();

        /// <summary>Layout and content this world is built from.</summary>
        public WorldLayoutDef layout;
        public ContentDatabase content;
        /// <summary>Buildings rebuilt from newer data than the layout's (see WorldBuilder.RebuildBuilding).</summary>
        public readonly Dictionary<string, BuildingDef> rebuilt = new Dictionary<string, BuildingDef>();
        /// <summary>Which zone owns each cell (WorldBuilder's own data, kept for building chunks later).</summary>
        internal object groundGrid;

        // ------------------------------------------------------------------ chunks

        /// <summary>One square piece of the world that is built and released as a whole.</summary>
        public sealed class Chunk
        {
            public int cx, cz;
            /// <summary>False while it is still being built over several frames.</summary>
            public bool ready;
            public readonly List<GameObject> roots = new List<GameObject>();
            public readonly List<string> buildings = new List<string>();
        }

        readonly Dictionary<long, Chunk> chunks = new Dictionary<long, Chunk>();
        int chunkX0, chunkZ0, chunkX1, chunkZ1;
        float chunkSize = 28f;

        public float ChunkSize => chunkSize;
        public int ChunkCount => chunks.Count;
        public IEnumerable<Chunk> Chunks => chunks.Values;
        /// <summary>Set by the streamer that keeps this world around the player (null when everything is built at once).</summary>
        public WorldStreamer streamer;

        static long Key(int cx, int cz) => ((long)(cx + 1000000) << 32) | (uint)(cz + 1000000);

        /// <summary>Covers [x0, x1] x [z0, z1] (meters) with chunks of the given size.</summary>
        public void SetChunkRange(float x0, float z0, float x1, float z1, float size)
        {
            chunkSize = size;
            chunkX0 = Mathf.FloorToInt(x0 / size); chunkZ0 = Mathf.FloorToInt(z0 / size);
            chunkX1 = Mathf.FloorToInt((x1 - 0.001f) / size); chunkZ1 = Mathf.FloorToInt((z1 - 0.001f) / size);
        }

        public bool ChunkExists(int cx, int cz) => cx >= chunkX0 && cx <= chunkX1 && cz >= chunkZ0 && cz <= chunkZ1;
        public void ChunkAt(float x, float z, out int cx, out int cz) { cx = Mathf.FloorToInt(x / chunkSize); cz = Mathf.FloorToInt(z / chunkSize); }
        public Chunk GetChunk(int cx, int cz) => chunks.TryGetValue(Key(cx, cz), out var c) ? c : null;

        public void ForEachChunk(System.Action<int, int> action)
        {
            for (int cz = chunkZ0; cz <= chunkZ1; cz++)
                for (int cx = chunkX0; cx <= chunkX1; cx++) action(cx, cz);
        }

        /// <summary>Registers a chunk being built (null when it exists already or is outside the map).</summary>
        public Chunk AddChunk(int cx, int cz)
        {
            if (!ChunkExists(cx, cz) || chunks.ContainsKey(Key(cx, cz))) return null;
            var c = new Chunk { cx = cx, cz = cz };
            chunks[Key(cx, cz)] = c;
            return c;
        }

        public Chunk RemoveChunk(int cx, int cz)
        {
            if (!chunks.TryGetValue(Key(cx, cz), out var c)) return null;
            chunks.Remove(Key(cx, cz));
            return c;
        }

        /// <summary>Builds the chunk under a point right now if it is missing (and finishes it if it is half built).</summary>
        public void EnsureChunkAt(float x, float z)
        {
            ChunkAt(x, z, out int cx, out int cz);
            if (streamer != null) { streamer.BuildNow(cx, cz); return; }
            if (GetChunk(cx, cz) == null) WorldBuilder.BuildChunkNow(this, cx, cz);
        }

        /// <summary>
        /// The view of a building, building its chunk first if it is not there (a building far from the camera may not
        /// exist in 3D). False when the layout has no such building.
        /// </summary>
        public bool TryGetBuilding(string placeId, out BuildingView building)
        {
            if (buildings.TryGetValue(placeId ?? "", out building)) return true;
            if (layout == null) return false;
            foreach (var b in layout.buildings)
                if (b.placeId == placeId)
                {
                    EnsureChunkAt(b.x + b.w * 0.5f, b.z + b.d * 0.5f);
                    return buildings.TryGetValue(placeId, out building);
                }
            return false;
        }

        Dictionary<string, Vector2> placeCenters;

        /// <summary>
        /// True when a place (building or open-air area) is within <paramref name="radius"/> of the streamed focus, i.e.
        /// people there are worth showing. Always true when the world is not streamed or the place is unknown.
        /// </summary>
        public bool IsNearPlace(string placeId, float radius)
        {
            if (streamer == null || layout == null || string.IsNullOrEmpty(placeId)) return true;
            if (placeCenters == null)
            {
                placeCenters = new Dictionary<string, Vector2>();
                foreach (var b in layout.buildings) placeCenters[b.placeId] = new Vector2(b.x + b.w * 0.5f, b.z + b.d * 0.5f);
                foreach (var a in layout.areas) placeCenters[a.placeId] = new Vector2(a.x + a.w * 0.5f, a.z + a.d * 0.5f);
            }
            return !placeCenters.TryGetValue(placeId, out var c) || streamer.IsNear(c.x, c.y, radius);
        }

        /// <summary>Drops the night overlays under a root that is about to be destroyed.</summary>
        public void ForgetGlowUnder(Transform root)
        {
            glowRoots.RemoveAll(g => g == null || g.transform.IsChildOf(root));
        }

        Material glowMaterial, glowSoftMaterial;
        readonly List<GameObject> glowRoots = new List<GameObject>();
        float night = -1f;

        /// <summary>Unlit material shared by this world's night overlays (null when unavailable).</summary>
        public Material GlowMaterial => glowMaterial;
        /// <summary>Same with a soft round falloff, for pools of light on the ground (null when unavailable).</summary>
        public Material GlowSoftMaterial => glowSoftMaterial;
        public void SetGlow(Material material, Material soft) { glowMaterial = material; glowSoftMaterial = soft; }
        public void AddGlow(GameObject root)
        {
            if (root == null) return;
            glowRoots.Add(root);
            root.SetActive(night > 0.02f);
        }

        /// <summary>Current night amount (0 = day, 1 = full night).</summary>
        public float Night => Mathf.Max(0f, night);

        /// <summary>
        /// Turns the lights on: 0 = day (window and lamp overlays hidden, nothing drawn), 1 = full night (overlays
        /// fully visible). Cheap to call every frame: it only acts when the value changed noticeably.
        /// </summary>
        public void SetNight(float amount01)
        {
            amount01 = Mathf.Clamp01(amount01);
            if (Mathf.Abs(amount01 - night) < 0.01f && (amount01 > 0f) == (night > 0f)) return;
            night = amount01;
            if (glowMaterial != null) glowMaterial.color = new Color(glowMaterial.color.r, glowMaterial.color.g, glowMaterial.color.b, amount01 * 0.92f);
            if (glowSoftMaterial != null) glowSoftMaterial.color = new Color(glowSoftMaterial.color.r, glowSoftMaterial.color.g, glowSoftMaterial.color.b, amount01 * 0.42f);
            bool on = amount01 > 0.02f && glowMaterial != null;
            for (int i = 0; i < glowRoots.Count; i++)
                if (glowRoots[i] != null && glowRoots[i].activeSelf != on) glowRoots[i].SetActive(on);
        }

        int groundWidth, groundDepth;
        float[] groundTops;

        /// <summary>Stores the height of the ground surface of every map cell (set by the builder).</summary>
        public void SetGround(int width, int depth, float[] tops)
        {
            groundWidth = width;
            groundDepth = depth;
            groundTops = tops;
        }

        /// <summary>
        /// Height of the walkable surface at a point: 0.02 on roads, 0.03 on yards and dirt, 0.07 on the plaza,
        /// 0.08 on sidewalks, 0 on plain grass. Feet can be placed on it instead of using a fixed offset.
        /// </summary>
        public float GroundHeight(float x, float z)
        {
            int cx = Mathf.FloorToInt(x), cz = Mathf.FloorToInt(z);
            if (groundTops == null || cx < 0 || cz < 0 || cx >= groundWidth || cz >= groundDepth) return 0f;
            return groundTops[cz * groundWidth + cx];
        }

        /// <summary>Building whose interior contains the point, or null. Inset 0.5 = inside the wall lines.</summary>
        public BuildingView BuildingAt(Vector3 worldPos, float inset = 0.5f)
        {
            for (int i = 0; i < buildingList.Count; i++)
                if (buildingList[i].Contains(worldPos, inset)) return buildingList[i];
            return null;
        }

        /// <summary>Place id of the building footprint or open-air area containing the point, or null.</summary>
        public string PlaceIdAt(Vector3 worldPos)
        {
            var b = BuildingAt(worldPos, 0f);
            if (b != null) return b.placeId;
            var p = new Vector2(worldPos.x, worldPos.z);
            foreach (var kv in areas)
                if (kv.Value.Contains(p)) return kv.Key;
            return null;
        }

        /// <summary>First object interactable of a type in a place (optionally a specific id), or null.</summary>
        public Interactable FindObject(string placeId, string objectType, string objectId = null)
        {
            for (int i = 0; i < objectInteractables.Count; i++)
            {
                var it = objectInteractables[i];
                if (it.placeId != placeId || it.objectType != objectType) continue;
                if (!string.IsNullOrEmpty(objectId) && it.objectId != objectId) continue;
                return it;
            }
            return null;
        }

        public Interactable FindPlace(string placeId)
        {
            for (int i = 0; i < placeInteractables.Count; i++)
                if (placeInteractables[i].placeId == placeId) return placeInteractables[i];
            return null;
        }

        /// <summary>Lowers the walls of the building containing the point and restores all others. Returns that building (or null).</summary>
        public BuildingView UpdateCutaway(Vector3 playerWorldPos)
        {
            var inside = BuildingAt(playerWorldPos);
            for (int i = 0; i < buildingList.Count; i++)
            {
                var b = buildingList[i];
                bool on = b == inside;
                if (b.Cutaway != on) b.SetCutaway(on);
            }
            return inside;
        }

        // Static scenery stays in combined meshes. Index only tall silhouettes once,
        // so neither orbiting nor framing two people requires scanning every prop.
        const float SightCell=20f;
        readonly Dictionary<(int,int),List<(Vector3 top,float radius)>> sightLines =
            new Dictionary<(int,int),List<(Vector3,float)>>();

        internal void IndexSightLines(WorldLayoutDef map)
        {
            sightLines.Clear();
            foreach(var prop in map.props)
            {
                if(prop.type!="silo" && prop.type!="tree" && !(prop.type?.StartsWith("tree_",System.StringComparison.Ordinal)??false)) continue;
                PropBuilder.TapBounds(prop.type,prop.x,prop.z,out var center,out var size);
                var top=new Vector3(prop.x,GroundHeight(prop.x,prop.z)+center.y+size.y*.5f,prop.z);
                var cell=(Mathf.FloorToInt(top.x/SightCell),Mathf.FloorToInt(top.z/SightCell));
                if(!sightLines.TryGetValue(cell,out var list)) sightLines[cell]=list=new List<(Vector3,float)>();
                list.Add((top,.5f*Mathf.Max(size.x,size.z)));
            }
        }

        float ScenerySlope(Vector3 focus,Vector3 direction)
        {
            if(sightLines.Count==0) return 0;
            int x=Mathf.FloorToInt(focus.x/SightCell), z=Mathf.FloorToInt(focus.z/SightCell);
            float slope=0;
            for(int i=x-1;i<=x+1;i++)
            for(int j=z-1;j<=z+1;j++)
            {
                if(!sightLines.TryGetValue((i,j),out var props)) continue;
                foreach(var prop in props)
                {
                    var d=prop.top-focus;
                    float along=d.x*direction.x+d.z*direction.z;
                    if(along<=0 || along>=SightCell || d.y<=0) continue;
                    float side=Mathf.Abs(d.x*direction.z-d.z*direction.x);
                    if(side>prop.radius+.5f) continue;
                    float reach=Mathf.Sqrt(Mathf.Max(0,prop.radius*prop.radius-side*side));
                    float edge=Mathf.Clamp01((prop.radius+.5f-side)*2);
                    slope=Mathf.Max(slope,edge*d.y/Mathf.Max(.5f,along-reach));
                }
            }
            return slope;
        }

        public float StreetPitch(Vector3 feet,float yaw)
        {
            float angle=yaw*Mathf.Deg2Rad;
            var direction=new Vector3(-Mathf.Sin(angle),0,-Mathf.Cos(angle));
            var torso=feet+Vector3.up*.82f;
            float slope=ScenerySlope(torso,direction);
            foreach(var building in buildingList)
                if(building!=null) slope=Mathf.Max(slope,building.WallSlope(torso,direction));
            return Mathf.Min(78f,(float)System.Math.Atan(slope)*Mathf.Rad2Deg);
        }

        static readonly Vector3[] OcclusionProbes =
        {
            new Vector3(0f, 0.9f, 0f), new Vector3(2.5f, 0.9f, 0f), new Vector3(-2.5f, 0.9f, 0f),
            new Vector3(0f, 0.9f, 2.5f), new Vector3(0f, 0.9f, -2.5f)
        };

        /// <summary>
        /// Makes every tall building that stands between the camera and the focus point (the player and a small area
        /// around it) see-through, and restores the others. Cheap: a few ray/box tests per tall building.
        /// </summary>
        public void UpdateOcclusion(Vector3 focus, Vector3 toCamera)
        {
            for (int i = 0; i < buildingList.Count; i++)
            {
                var b = buildingList[i];
                if (b == null) continue;
                if (b.Cutaway) b.FaceCamera(toCamera);
                bool hide = false;
                if (!b.Cutaway)
                    for (int k = 0; k < (b.Tall ? OcclusionProbes.Length : 1) && !hide; k++)
                        hide = b.Occludes(focus + OcclusionProbes[k], toCamera);
                if (b.Ghost != hide) b.SetGhost(hide);
            }
        }
    }
}
