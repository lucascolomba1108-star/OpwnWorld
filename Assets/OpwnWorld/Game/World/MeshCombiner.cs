using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>Totals of what a build created, for the debug overlay and for budgeting.</summary>
    public class BuildStats
    {
        /// <summary>Mesh renderers authored by the builders and baked away.</summary>
        public int sourceRenderers;
        /// <summary>Authoring objects removed after baking.</summary>
        public int removedObjects;
        /// <summary>Combined renderers left in the scene and their draw calls (one per sub-mesh).</summary>
        public int renderers, subMeshes;
        public int vertices, triangles;
    }

    /// <summary>
    /// Bakes authored geometry (plain GameObjects made with <see cref="Prims"/>) into a few real meshes:
    /// positions, rotations and scales are applied to the vertices, everything that shares a material becomes one
    /// sub-mesh, and the authoring objects are removed. Colliders, scripts, texts and lights are kept untouched.
    ///
    /// Two things happen to materials while baking:
    ///  - flat colors from <see cref="MaterialCache.Get(Color)"/> are redirected to one <see cref="ColorAtlas"/> material
    ///    (when an atlas is given), so any number of colors costs a single draw call;
    ///  - textured surfaces from <see cref="MaterialCache.Get(Color, SurfaceKind)"/> get new UVs measured in world
    ///    meters (box mapping along the object's own axes), which is what gives every surface the same texel density
    ///    no matter how the unit mesh was scaled. Other materials keep their mesh UVs.
    ///
    /// Usage: <c>Collect(root)</c> any number of times (and/or <c>Add</c> for geometry without objects), then
    /// <c>Build(target, name)</c>. The result is one child of <paramref name="target"/> per shadow setting and chunk.
    /// </summary>
    public sealed class MeshCombiner
    {
        struct Source
        {
            public Mesh mesh;
            public Matrix4x4 world;
            public Material material;
            public bool cast, receive;
        }

        class MeshArrays
        {
            public Vector3[] v, n;
            public Vector2[] uv;
            public int[] t;
            public Vector3 center;
        }

        class Group
        {
            public bool cast, receive;
            public int cx, cz;
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<Material> materials = new List<Material>();
            public readonly List<List<int>> triangles = new List<List<int>>();

            public List<int> Triangles(Material material)
            {
                for (int i = 0; i < materials.Count; i++)
                    if (ReferenceEquals(materials[i], material)) return triangles[i];
                materials.Add(material);
                var list = new List<int>();
                triangles.Add(list);
                return list;
            }
        }

        /// <summary>
        /// Direction the isometric camera looks along (pitch 50, yaw 45, as in IsoCameraRig) and direction the sun's light
        /// travels (rotation 52, 22). ViewDirection is the initial direction only. Orbit changes it during play.
        /// </summary>
        public static readonly Vector3 ViewDirection = Quaternion.Euler(50f, 45f, 0f) * Vector3.forward;
        public static readonly Vector3 SunDirection = Quaternion.Euler(52f, 22f, 0f) * Vector3.forward;
        /// <summary>Faces turned away from the camera by more than this (cosine) are dropped; edge-on faces are kept.</summary>
        const float HiddenMargin = 0.05f;

        readonly ColorAtlas atlas;
        readonly BuildStats stats;
        bool dropHidden, keepUpFacing;
        Vector3 upLocal, toSunLocal;
        int[] keepRemap = new int[0];
        readonly List<Source> sources = new List<Source>();
        readonly Dictionary<Mesh, MeshArrays> arrays = new Dictionary<Mesh, MeshArrays>();
        readonly HashSet<GameObject> taken = new HashSet<GameObject>();
        readonly Dictionary<long, Group> groups = new Dictionary<long, Group>();
        readonly List<Group> groupOrder = new List<Group>();

        // Scratch buffers for box mapping (grown on demand, reused between sources).
        Vector3[] worldPos = new Vector3[0], localPos = new Vector3[0], localNormal = new Vector3[0];
        int[] remap = new int[0], remapStamp = new int[0];
        int stamp;

        /// <param name="atlas">Palette for flat colors, or null to keep one material per color.</param>
        /// <param name="stats">Optional totals to add to.</param>
        public MeshCombiner(ColorAtlas atlas = null, BuildStats stats = null)
        {
            this.atlas = atlas;
            this.stats = stats;
        }

        /// <summary>Number of pieces waiting for <see cref="Build"/>.</summary>
        public int Pending => sources.Count;

        /// <summary>One-call version: bakes everything under <paramref name="root"/> into children of that same root.</summary>
        public static int Bake(Transform root, ColorAtlas atlas, float chunkSize = 0f, BuildStats stats = null)
        {
            var combiner = new MeshCombiner(atlas, stats);
            combiner.Collect(root);
            int made = combiner.Build(root, "Combined", chunkSize);
            if (atlas != null) atlas.Apply();
            return made;
        }

        /// <summary>Adds one mesh instance that has no GameObject (world-space matrix).</summary>
        public void Add(Mesh mesh, Matrix4x4 localToWorld, Material material, bool castShadows = true, bool receiveShadows = true)
        {
            if (mesh == null || material == null) return;
            sources.Add(new Source { mesh = mesh, world = localToWorld, material = material, cast = castShadows, receive = receiveShadows });
        }

        /// <summary>
        /// Takes every active mesh renderer under <paramref name="root"/> (results of earlier bakes and disabled
        /// renderers are skipped) and removes the authoring objects: an object that only carried the mesh is
        /// destroyed, one that also has a collider, a script, a text or a light just loses its mesh components.
        /// The root itself always stays. Returns how many renderers were taken.
        /// </summary>
        public int Collect(Transform root)
        {
            if (root == null) return 0;
            var filters = root.GetComponentsInChildren<MeshFilter>(false);
            int added = 0;
            for (int i = 0; i < filters.Length; i++)
            {
                var f = filters[i];
                var go = f.gameObject;
                if (go.GetComponent<CombinedMesh>() != null) continue;
                var r = go.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || f.sharedMesh == null || r.sharedMaterial == null) continue;
                sources.Add(new Source
                {
                    mesh = f.sharedMesh,
                    world = f.transform.localToWorldMatrix,
                    material = r.sharedMaterial,
                    cast = r.shadowCastingMode != ShadowCastingMode.Off,
                    receive = r.receiveShadows
                });
                r.enabled = false;   // taken: never drawn and never collected again, even before the deferred Destroy runs
                taken.Add(go);
                added++;
            }
            if (added > 0) Prune(root, true);
            taken.Clear();
            if (stats != null) stats.sourceRenderers += added;
            return added;
        }

        /// <summary>Removes baked authoring objects below <paramref name="t"/>. Returns true when the whole subtree may be destroyed by the caller.</summary>
        bool Prune(Transform t, bool isRoot)
        {
            bool removable = !isRoot;
            List<Transform> spare = null;
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var c = t.GetChild(i);
                if (!c.gameObject.activeSelf) { removable = false; continue; }   // hidden on purpose: leave it alone
                if (Prune(c, false))
                {
                    if (spare == null) spare = new List<Transform>();
                    spare.Add(c);
                }
                else removable = false;
            }
            var go = t.gameObject;
            bool wasTaken = taken.Contains(go);
            if (removable && MustKeep(go, wasTaken)) removable = false;
            if (removable) return true;

            if (spare != null)
                for (int i = 0; i < spare.Count; i++)
                {
                    var dead = spare[i].gameObject;
                    dead.SetActive(false);
                    Object.Destroy(dead);
                    if (stats != null) stats.removedObjects += CountTree(spare[i]);
                }
            if (wasTaken)
            {
                var r = go.GetComponent<MeshRenderer>();
                var f = go.GetComponent<MeshFilter>();
                if (r != null) Object.Destroy(r);
                if (f != null) Object.Destroy(f);
            }
            return false;
        }

        static int CountTree(Transform t)
        {
            int n = 1;
            for (int i = 0; i < t.childCount; i++) n += CountTree(t.GetChild(i));
            return n;
        }

        static bool MustKeep(GameObject go, bool wasTaken)
        {
            if (go.GetComponent<Collider>() != null) return true;
            if (go.GetComponent<MonoBehaviour>() != null) return true;
            if (go.GetComponent<TextMesh>() != null) return true;
            if (go.GetComponent<Light>() != null) return true;
            if (!wasTaken && go.GetComponent<Renderer>() != null) return true;   // a renderer this pass did not take
            return false;
        }

        MeshArrays Arrays(Mesh mesh)
        {
            if (arrays.TryGetValue(mesh, out var a)) return a;
            a = new MeshArrays { v = mesh.vertices, n = mesh.normals, uv = mesh.uv, t = mesh.triangles, center = mesh.bounds.center };
            if (a.n == null || a.n.Length != a.v.Length) a.n = null;
            if (a.uv == null || a.uv.Length != a.v.Length) a.uv = null;
            arrays[mesh] = a;
            return a;
        }

        /// <summary>
        /// Creates the combined meshes as children of <paramref name="target"/> (in its local space, so the target may
        /// later move, scale or be hidden as a whole). With <paramref name="chunkSize"/> &gt; 0 the pieces are split into
        /// square map tiles of that size so the camera can cull what is off screen. Returns the renderers created.
        /// </summary>
        public int Build(Transform target, string name, float chunkSize = 0f) => Build(target, name, chunkSize, false);

        /// <summary>
        /// As <see cref="Build(Transform, string, float)"/>; with <paramref name="dropHiddenFaces"/> the opaque lit faces
        /// that can never be seen are left out: turned away from the fixed camera and, for shadow casters, also away
        /// from the sun (back faces are culled by the GPU in both passes anyway, so the picture does not change).
        /// Only for geometry that is never rotated or scaled after baking (not the cutaway walls or the roofs).
        /// </summary>
        public int Build(Transform target, string name, float chunkSize, bool dropHiddenFaces) => Build(target, name, chunkSize, dropHiddenFaces, false);

        /// <summary>
        /// As above. <paramref name="squashed"/>: the group may later be scaled down in Y (cutaway walls, roofs shrinking
        /// away). Such a scale can turn an upward-tilted face towards the camera, so only hidden faces that do not point
        /// up are dropped: those stay hidden at any Y scale.
        /// </summary>
        public int Build(Transform target, string name, float chunkSize, bool dropHiddenFaces, bool squashed)
        {
            keepUpFacing = squashed;
            if (sources.Count == 0 || target == null) { sources.Clear(); return 0; }
            Matrix4x4 toLocal = target.worldToLocalMatrix;
            dropHidden = dropHiddenFaces;
            upLocal = toLocal.MultiplyVector(Vector3.up).normalized;
            toSunLocal = toLocal.MultiplyVector(-SunDirection).normalized;
            groups.Clear();
            groupOrder.Clear();
            for (int i = 0; i < sources.Count; i++)
            {
                var s = sources[i];
                var a = Arrays(s.mesh);
                int cx = 0, cz = 0;
                if (chunkSize > 0f)
                {
                    var c = s.world.MultiplyPoint3x4(a.center);
                    cx = Mathf.FloorToInt(c.x / chunkSize);
                    cz = Mathf.FloorToInt(c.z / chunkSize);
                }
                long key = ((((long)(cx + 8192) << 16) | (long)(cz + 8192)) << 2) | (s.cast ? 1L : 0L) | (s.receive ? 2L : 0L);
                if (!groups.TryGetValue(key, out var g))
                {
                    g = new Group { cast = s.cast, receive = s.receive, cx = cx, cz = cz };
                    groups[key] = g;
                    groupOrder.Add(g);
                }
                Append(g, s, a, toLocal);
            }
            sources.Clear();

            int made = 0;
            for (int i = 0; i < groupOrder.Count; i++)
            {
                var g = groupOrder[i];
                if (g.v.Count == 0) continue;
                string label = name + (chunkSize > 0f ? "_" + g.cx + "_" + g.cz : "") + (g.cast ? "" : "_NoShadow");
                var go = new GameObject(label);
                go.transform.SetParent(target, false);
                var mesh = new Mesh { name = label };
                if (g.v.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(g.v);
                mesh.SetNormals(g.n);
                mesh.SetUVs(0, g.uv);
                mesh.subMeshCount = g.materials.Count;
                int tris = 0;
                for (int m = 0; m < g.materials.Count; m++)
                {
                    mesh.SetTriangles(g.triangles[m], m);
                    tris += g.triangles[m].Count / 3;
                }
                mesh.RecalculateBounds();
                Release(mesh);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = g.materials.ToArray();
                r.shadowCastingMode = g.cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = g.receive;
                var tag = go.AddComponent<CombinedMesh>();
                tag.mesh = mesh;
                tag.triangles = tris;
                tag.vertices = g.v.Count;
                made++;
                if (stats != null)
                {
                    stats.renderers++;
                    stats.subMeshes += g.materials.Count;
                    stats.vertices += g.v.Count;
                    stats.triangles += tris;
                }
            }
            groups.Clear();
            groupOrder.Clear();
            return made;
        }

        /// <summary>Hands the mesh to the GPU and drops the CPU copy (static geometry is never read back). Isolated: optional.</summary>
        static void Release(Mesh mesh)
        {
            try { mesh.UploadMeshData(true); }
            catch { /* keeping a readable copy only costs memory */ }
        }

        void Append(Group g, Source s, MeshArrays a, Matrix4x4 toLocal)
        {
            Material material = s.material;
            bool flat = false, box = false;
            Vector2 flatUv = Vector2.zero;
            float tile = 1f;
            if (MaterialCache.TryGetInfo(material, out var color, out var kind))
            {
                if (kind == SurfaceKind.Flat)
                {
                    if (atlas != null)
                    {
                        material = atlas.Material;
                        flatUv = atlas.Uv(color);
                        flat = true;
                    }
                }
                else
                {
                    tile = ProcTextures.TileMeters(kind);
                    box = tile > 0f;
                }
            }
            var tris = g.Triangles(material);
            Matrix4x4 m = toLocal * s.world;
            // Only materials of this game's lit shader cull back faces; anything else (sprites, glow) is kept whole.
            bool cull = dropHidden && (flat || MaterialCache.TryGetInfo(s.material, out _, out _));

            // Normals go through the cofactor matrix (inverse transpose up to a factor), which keeps them right under non-uniform scale.
            float c00 = m.m11 * m.m22 - m.m12 * m.m21, c01 = m.m12 * m.m20 - m.m10 * m.m22, c02 = m.m10 * m.m21 - m.m11 * m.m20;
            float c10 = m.m02 * m.m21 - m.m01 * m.m22, c11 = m.m00 * m.m22 - m.m02 * m.m20, c12 = m.m01 * m.m20 - m.m00 * m.m21;
            float c20 = m.m01 * m.m12 - m.m02 * m.m11, c21 = m.m02 * m.m10 - m.m00 * m.m12, c22 = m.m00 * m.m11 - m.m01 * m.m10;
            float det = m.m00 * c00 + m.m01 * c01 + m.m02 * c02;
            bool mirrored = det < 0f;
            float sign = mirrored ? -1f : 1f;

            int count = a.v.Length;
            int[] t = a.t;
            if (!box)
            {
                if (!cull)
                {
                    int first = g.v.Count;
                    for (int i = 0; i < count; i++) AddVertex(g, a, i, m, flat, flatUv, c00, c01, c02, c10, c11, c12, c20, c21, c22, sign);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        tris.Add(first + t[i]);
                        if (mirrored) { tris.Add(first + t[i + 2]); tris.Add(first + t[i + 1]); }
                        else { tris.Add(first + t[i + 1]); tris.Add(first + t[i + 2]); }
                    }
                    return;
                }
                // Only the vertices of the faces that stay are copied.
                if (keepRemap.Length < count) keepRemap = new int[count];
                for (int i = 0; i < count; i++) keepRemap[i] = -1;
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    int i0 = t[i], i1 = mirrored ? t[i + 2] : t[i + 1], i2 = mirrored ? t[i + 1] : t[i + 2];
                    if (Hidden(m.MultiplyPoint3x4(a.v[i0]), m.MultiplyPoint3x4(a.v[i1]), m.MultiplyPoint3x4(a.v[i2]), s.cast)) continue;
                    tris.Add(Kept(g, a, i0, m, flat, flatUv, c00, c01, c02, c10, c11, c12, c20, c21, c22, sign));
                    tris.Add(Kept(g, a, i1, m, flat, flatUv, c00, c01, c02, c10, c11, c12, c20, c21, c22, sign));
                    tris.Add(Kept(g, a, i2, m, flat, flatUv, c00, c01, c02, c10, c11, c12, c20, c21, c22, sign));
                }
                return;
            }

            // Box mapping. Each triangle is projected along the object axis its face normal is closest to, and the UVs
            // are world positions (in meters) measured along the other two object axes: axis-aligned neighbours line up
            // seamlessly and rotated objects keep the pattern straight. A vertex shared by faces of different axes is split.
            if (worldPos.Length < count)
            {
                worldPos = new Vector3[count];
                localPos = new Vector3[count];
                localNormal = new Vector3[count];
            }
            if (remap.Length < count * 3)
            {
                remap = new int[count * 3];
                remapStamp = new int[count * 3];
                stamp = 0;
            }
            stamp++;
            Matrix4x4 w = s.world;
            for (int i = 0; i < count; i++)
            {
                worldPos[i] = w.MultiplyPoint3x4(a.v[i]);
                localPos[i] = m.MultiplyPoint3x4(a.v[i]);
                Vector3 nn = a.n != null ? a.n[i] : Vector3.up;
                localNormal[i] = new Vector3((c00 * nn.x + c01 * nn.y + c02 * nn.z) * sign, (c10 * nn.x + c11 * nn.y + c12 * nn.z) * sign, (c20 * nn.x + c21 * nn.y + c22 * nn.z) * sign).normalized;
            }
            Vector3 ax = new Vector3(w.m00, w.m10, w.m20), ay = new Vector3(w.m01, w.m11, w.m21), az = new Vector3(w.m02, w.m12, w.m22);
            ax = ax.sqrMagnitude > 1e-12f ? ax.normalized : Vector3.right;
            ay = ay.sqrMagnitude > 1e-12f ? ay.normalized : Vector3.up;
            az = az.sqrMagnitude > 1e-12f ? az.normalized : Vector3.forward;
            float inv = 1f / tile;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                int i0 = t[i], i1 = t[i + 1], i2 = t[i + 2];
                if (cull && (mirrored ? Hidden(localPos[i0], localPos[i2], localPos[i1], s.cast) : Hidden(localPos[i0], localPos[i1], localPos[i2], s.cast))) continue;
                Vector3 fn = Vector3.Cross(worldPos[i1] - worldPos[i0], worldPos[i2] - worldPos[i0]);
                float fx = Mathf.Abs(Vector3.Dot(fn, ax)), fy = Mathf.Abs(Vector3.Dot(fn, ay)), fz = Mathf.Abs(Vector3.Dot(fn, az));
                int axis = fy >= fx && fy >= fz ? 1 : fx >= fz ? 0 : 2;
                int n0 = Mapped(g, i0, axis, count, ax, ay, az, inv);
                int n1 = Mapped(g, i1, axis, count, ax, ay, az, inv);
                int n2 = Mapped(g, i2, axis, count, ax, ay, az, inv);
                tris.Add(n0);
                if (mirrored) { tris.Add(n2); tris.Add(n1); }
                else { tris.Add(n1); tris.Add(n2); }
            }
        }

        /// <summary>True when a triangle (as drawn, clockwise = front) faces away from the camera and, if it casts shadows, from the sun.</summary>
        bool Hidden(Vector3 p0, Vector3 p1, Vector3 p2, bool castsShadow)
        {
            Vector3 fn = Vector3.Cross(p1 - p0, p2 - p0);
            float len = fn.magnitude;
            if (len < 1e-9f) return false;
            if (keepUpFacing && fn.y > 1e-6f * len) return false;
            // Orbit can reveal any wall. At the lowest pitch (33 degrees), a
            // downward normal is invisible for all azimuths only below -cos(33).
            if (Vector3.Dot(fn, upLocal) > -.90f * len) return false;
            return !castsShadow || Vector3.Dot(fn, toSunLocal) <= -HiddenMargin * len;
        }

        void AddVertex(Group g, MeshArrays a, int i, Matrix4x4 m, bool flat, Vector2 flatUv,
            float c00, float c01, float c02, float c10, float c11, float c12, float c20, float c21, float c22, float sign)
        {
            g.v.Add(m.MultiplyPoint3x4(a.v[i]));
            Vector3 nn = a.n != null ? a.n[i] : Vector3.up;
            g.n.Add(new Vector3((c00 * nn.x + c01 * nn.y + c02 * nn.z) * sign, (c10 * nn.x + c11 * nn.y + c12 * nn.z) * sign, (c20 * nn.x + c21 * nn.y + c22 * nn.z) * sign).normalized);
            g.uv.Add(flat ? flatUv : a.uv != null ? a.uv[i] : Vector2.zero);
        }

        int Kept(Group g, MeshArrays a, int i, Matrix4x4 m, bool flat, Vector2 flatUv,
            float c00, float c01, float c02, float c10, float c11, float c12, float c20, float c21, float c22, float sign)
        {
            if (keepRemap[i] >= 0) return keepRemap[i];
            keepRemap[i] = g.v.Count;
            AddVertex(g, a, i, m, flat, flatUv, c00, c01, c02, c10, c11, c12, c20, c21, c22, sign);
            return keepRemap[i];
        }

        int Mapped(Group g, int vertex, int axis, int count, Vector3 ax, Vector3 ay, Vector3 az, float inv)
        {
            int slot = axis * count + vertex;
            if (remapStamp[slot] == stamp) return remap[slot];
            Vector3 p = worldPos[vertex];
            Vector2 uv;
            if (axis == 1) uv = new Vector2(Vector3.Dot(p, ax), Vector3.Dot(p, az));        // floors, roofs: u along X, v along Z
            else if (axis == 0) uv = new Vector2(Vector3.Dot(p, az), Vector3.Dot(p, ay));   // walls facing X: u along Z, v up
            else uv = new Vector2(Vector3.Dot(p, ax), Vector3.Dot(p, ay));                  // walls facing Z: u along X, v up
            int index = g.v.Count;
            g.v.Add(localPos[vertex]);
            g.n.Add(localNormal[vertex]);
            g.uv.Add(uv * inv);
            remap[slot] = index;
            remapStamp[slot] = stamp;
            return index;
        }
    }
}
