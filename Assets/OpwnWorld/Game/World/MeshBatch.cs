using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Accumulates many small parts (cached <see cref="Geo"/> data, each with its own position, rotation and scale) and
    /// turns them into one mesh per material. A detailed piece of furniture is made of 50-300 parts; merging keeps it at
    /// a handful of renderers instead of hundreds of GameObjects.
    /// </summary>
    public sealed class MeshBatch
    {
        sealed class Group
        {
            public Material material;
            public bool shadows;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();
        }

        static readonly List<Mesh> Built = new List<Mesh>();

        readonly Dictionary<Material, Group> lit = new Dictionary<Material, Group>();
        readonly Dictionary<Material, Group> unlit = new Dictionary<Material, Group>();
        readonly List<Group> groups = new List<Group>();

        public int TriangleCount { get; private set; }
        public int PartCount { get; private set; }
        /// <summary>Extents of everything added so far, in the batch's own space.</summary>
        public Vector3 Min { get; private set; } = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        public Vector3 Max { get; private set; } = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        public int GroupCount => groups.Count;

        /// <summary>Number of merged meshes alive (created by <see cref="Flush"/> and not yet destroyed).</summary>
        public static int BuiltMeshCount => Built.Count;

        /// <summary>Destroys every merged mesh created so far (call together with destroying the world).</summary>
        public static void DestroyBuiltMeshes()
        {
            for (int i = 0; i < Built.Count; i++) if (Built[i] != null) Object.Destroy(Built[i]);
            Built.Clear();
        }

        /// <summary>Appends a part. Vertices become position + rotation * (scale * v); normals are corrected for the scale.</summary>
        public void Add(Geo geo, Material material, Vector3 position, Quaternion rotation, Vector3 scale, bool castShadows = true)
        {
            if (geo == null || material == null || geo.t.Count == 0) return;
            var map = castShadows ? lit : unlit;
            if (!map.TryGetValue(material, out var g))
            {
                g = new Group { material = material, shadows = castShadows };
                map[material] = g;
                groups.Add(g);
            }
            // Project grain along the longer side in board space before rotating the part.
            bool wood=MaterialCache.TryGetInfo(material,out _,out var surface) && surface==SurfaceKind.Wood;
            int first = g.v.Count;
            bool uniform = Mathf.Approximately(scale.x, scale.y) && Mathf.Approximately(scale.y, scale.z);
            var inv = new Vector3(SafeInverse(scale.x), SafeInverse(scale.y), SafeInverse(scale.z));
            Vector3 min = Min, max = Max;
            for (int i = 0; i < geo.v.Count; i++)
            {
                Vector3 p = position + rotation * Vector3.Scale(geo.v[i], scale);
                Vector3 nn = uniform ? geo.n[i] : Vector3.Scale(geo.n[i], inv).normalized;
                g.v.Add(p);
                g.n.Add(rotation * nn);
                if(wood)
                {
                    var pos=Vector3.Scale(geo.v[i],scale);
                    float ax=Mathf.Abs(nn.x),ay=Mathf.Abs(nn.y),az=Mathf.Abs(nn.z);
                    bool side=ax>ay && ax>az, top=!side && ay>az;
                    float u=side?pos.z:pos.x,v=top?pos.z:pos.y;
                    float w=side?scale.z:scale.x,h=top?scale.z:scale.y;
                    g.uv.Add(Mathf.Abs(w)>Mathf.Abs(h)?new Vector2(u,v):new Vector2(v,u));
                }
                else g.uv.Add(geo.uv[i]);
                if (p.x < min.x) min.x = p.x; if (p.y < min.y) min.y = p.y; if (p.z < min.z) min.z = p.z;
                if (p.x > max.x) max.x = p.x; if (p.y > max.y) max.y = p.y; if (p.z > max.z) max.z = p.z;
            }
            Min = min; Max = max;
            // A mirrored part (odd number of negative scale factors) needs its winding reversed.
            bool mirrored = scale.x * scale.y * scale.z < 0f;
            for (int i = 0; i < geo.t.Count; i += 3)
            {
                g.t.Add(first + geo.t[i]);
                g.t.Add(first + geo.t[mirrored ? i + 2 : i + 1]);
                g.t.Add(first + geo.t[mirrored ? i + 1 : i + 2]);
            }
            TriangleCount += geo.t.Count / 3;
            PartCount++;
        }

        static float SafeInverse(float s) => Mathf.Abs(s) < 1e-6f ? 0f : 1f / s;

        /// <summary>Creates one child renderer per material under <paramref name="parent"/> and empties the batch.</summary>
        public void Flush(Transform parent, string name = "mesh")
        {
            for (int i = 0; i < groups.Count; i++)
            {
                var g = groups[i];
                if (g.t.Count == 0) continue;
                var mesh = new Mesh { name = name + "_" + i };
                if (g.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(g.v);
                mesh.SetNormals(g.n);
                mesh.SetUVs(0, g.uv);
                mesh.SetTriangles(g.t, 0);
                mesh.RecalculateBounds();
                Built.Add(mesh);

                var go = new GameObject(name + "_" + i);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = g.material;
                if (!g.shadows) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            groups.Clear(); lit.Clear(); unlit.Clear();
            TriangleCount = 0; PartCount = 0;
        }
    }
}
