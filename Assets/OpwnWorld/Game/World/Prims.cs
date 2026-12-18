using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Procedural building blocks. Meshes are generated once and shared, so no primitive assets,
    /// prefabs or GameObject.CreatePrimitive (which depends on collider classes surviving code stripping) are needed.
    /// All positions are local to the given parent. Builders author geometry as plain GameObjects with these helpers;
    /// static geometry is then baked into a few combined meshes by <see cref="MeshCombiner"/>.
    /// </summary>
    public static class Prims
    {
        static Mesh cube, sphere, bead, gable, quad, disc;
        static readonly Dictionary<int, Mesh> Cylinders = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> Cones = new Dictionary<int, Mesh>();
        static readonly Dictionary<long, Mesh> RoundedBoxes = new Dictionary<long, Mesh>();
        static Font font;
        static bool fontSearched;
        static Material worldTextMaterial;

        // ------------------------------------------------------------------ spawning

        public static GameObject Empty(Transform parent, string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go;
        }

        static GameObject Spawn(Transform parent, string name, Mesh mesh, Material material, Vector3 localCenter, Vector3 scale)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localCenter;
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Any mesh with any material and a full local transform (for shapes the other helpers do not cover).</summary>
        public static GameObject MeshObject(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition, Quaternion localRotation, Vector3 localScale)
        {
            var go = Spawn(parent, name, mesh, material, localPosition, localScale);
            go.transform.localRotation = localRotation;
            return go;
        }

        /// <summary>Axis-aligned box. <paramref name="localCenter"/> is the center of the box.</summary>
        public static GameObject Cube(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color, bool collider = false)
        {
            var go = Spawn(parent, name, CubeMesh, MaterialCache.Get(color), localCenter, size);
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Box with an explicit material (e.g. a textured one from <see cref="MaterialCache.Get(Color, SurfaceKind)"/>).</summary>
        public static GameObject Cube(Transform parent, string name, Vector3 localCenter, Vector3 size, Material material)
        {
            return Spawn(parent, name, CubeMesh, material, localCenter, size);
        }

        /// <summary>
        /// Box whose edges and corners are rounded with <paramref name="radius"/> (meters, smooth-shaded).
        /// <paramref name="segments"/> = 1 gives a soft chamfer (108 triangles), 2 a rounder edge (300 triangles).
        /// The mesh is built at its real size (the object keeps scale 1) and cached by size.
        /// </summary>
        public static GameObject RoundedCube(Transform parent, string name, Vector3 localCenter, Vector3 size, float radius, Material material, int segments = 1)
        {
            return Spawn(parent, name, RoundedBoxMesh(size, radius, segments), material, localCenter, Vector3.one);
        }

        public static GameObject RoundedCube(Transform parent, string name, Vector3 localCenter, Vector3 size, float radius, Color color, int segments = 1)
        {
            return RoundedCube(parent, name, localCenter, size, radius, MaterialCache.Get(color), segments);
        }

        /// <summary>Upright cylinder with an explicit material.</summary>
        public static GameObject Cylinder(Transform parent, string name, Vector3 localCenter, float diameter, float height, Material material, int sides = 12)
        {
            return Spawn(parent, name, CylinderMesh(sides), material, localCenter, new Vector3(diameter, height, diameter));
        }

        /// <summary>Upright cylinder centered at <paramref name="localCenter"/>.</summary>
        public static GameObject Cylinder(Transform parent, string name, Vector3 localCenter, float diameter, float height, Color color, bool collider = false, int sides = 10)
        {
            var go = Spawn(parent, name, CylinderMesh(sides), MaterialCache.Get(color), localCenter, new Vector3(diameter, height, diameter));
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Low-poly ellipsoid centered at <paramref name="localCenter"/>; <paramref name="size"/> are the diameters.</summary>
        /// <summary>A leafy ball (potted plant, roof shrub): the full sphere on the high tier, the lighter one below it.</summary>
        public static GameObject Ball(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color)
        {
            return Spawn(parent, name, GraphicsQuality.PropDetail > 0 ? BeadMesh : SphereMesh, MaterialCache.Get(color), localCenter, size);
        }

        /// <summary>A small ball (door knob, lantern bulb, float, flower head): the sphere at a third of the triangles.</summary>
        public static GameObject Bead(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color)
        {
            return Spawn(parent, name, BeadMesh, MaterialCache.Get(color), localCenter, size);
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color, bool collider = false)
        {
            var go = Spawn(parent, name, SphereMesh, MaterialCache.Get(color), localCenter, size);
            if (collider) go.AddComponent<SphereCollider>();
            return go;
        }

        /// <summary>Cone standing on <paramref name="localBaseCenter"/> (center of its base).</summary>
        public static GameObject Cone(Transform parent, string name, Vector3 localBaseCenter, float diameter, float height, Color color, int sides = 7)
        {
            return Spawn(parent, name, ConeMesh(sides), MaterialCache.Get(color), localBaseCenter, new Vector3(diameter, height, diameter));
        }

        /// <summary>Triangular-prism roof sitting on <paramref name="localBaseCenter"/> (center of its base rectangle).</summary>
        public static GameObject GableRoof(Transform parent, string name, Vector3 localBaseCenter, float sizeX, float sizeZ, float height, bool ridgeAlongX, Color color)
        {
            var go = Spawn(parent, name, GableMesh, MaterialCache.Get(color), localBaseCenter,
                ridgeAlongX ? new Vector3(sizeX, height, sizeZ) : new Vector3(sizeZ, height, sizeX));
            if (!ridgeAlongX) go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            return go;
        }

        /// <summary>Triangular-prism roof with an explicit material.</summary>
        public static GameObject GableRoof(Transform parent, string name, Vector3 localBaseCenter, float sizeX, float sizeZ, float height, bool ridgeAlongX, Material material)
        {
            var go = Spawn(parent, name, GableMesh, material, localBaseCenter,
                ridgeAlongX ? new Vector3(sizeX, height, sizeZ) : new Vector3(sizeZ, height, sizeX));
            if (!ridgeAlongX) go.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            return go;
        }

        /// <summary>Horizontal rectangle facing up.</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 localCenter, float sizeX, float sizeZ, Color color)
        {
            return Spawn(parent, name, QuadMesh, MaterialCache.Get(color), localCenter, new Vector3(sizeX, 1f, sizeZ));
        }

        /// <summary>Horizontal rectangle facing up with an explicit material; never casts shadows.</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 localCenter, float sizeX, float sizeZ, Material material)
        {
            var go = Spawn(parent, name, QuadMesh, material, localCenter, new Vector3(sizeX, 1f, sizeZ));
            go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        /// <summary>Horizontal disc facing up, with radial UVs (used for blob shadows and water).</summary>
        public static GameObject Disc(Transform parent, string name, Vector3 localCenter, float diameter, Material material)
        {
            var go = Spawn(parent, name, DiscMesh, material, localCenter, new Vector3(diameter, 1f, diameter));
            var r = go.GetComponent<MeshRenderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>World-space text. <paramref name="height"/> is the approximate line height in meters.
        /// Returns null when no font is available on the device.</summary>
        public static TextMesh Text(Transform parent, string name, string text, Vector3 localPosition, Quaternion localRotation, float height, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool depthTested = true)
        {
            var f = DefaultFont;
            if (f == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = localRotation;
            var tm = go.AddComponent<TextMesh>();
            tm.font = f;
            tm.fontSize = 64;
            tm.characterSize = height * 10f / 64f;
            tm.anchor = anchor;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.text = text;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = depthTested ? WorldTextMaterial : f.material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return tm;
        }

        /// <summary>Built-in runtime font, or an OS font as fallback. May be null on exotic platforms.</summary>
        public static Font DefaultFont
        {
            get
            {
                if (fontSearched) return font;
                fontSearched = true;
                font=Resources.Load<Font>("Fonts/DejaVuSans");
                if(font!=null) return font;
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { font = null; }
                if (font == null)
                {
                    try { font = Font.CreateDynamicFontFromOSFont(new[] { "Roboto", "Noto Sans", "Helvetica Neue", "Helvetica", "Arial", "DejaVu Sans", "Liberation Sans" }, 32); }
                    catch { font = null; }
                }
                return font;
            }
        }

        /// <summary>Font material that respects depth (the stock font material draws through geometry).</summary>
        static Material WorldTextMaterial
        {
            get
            {
                if (worldTextMaterial != null) return worldTextMaterial;
                var f = DefaultFont;
                if (f == null) return null;
                worldTextMaterial = new Material(f.material) { name = "OpwnWorldText" };
                // Unity's font shader ignores depth; ours (Resources/Shaders/OpwnText3D) tests it. If it is missing or
                // unsupported on the device the signs still show, just drawn on top of everything.
                var depthTested = Resources.Load<Shader>("Shaders/OpwnText3D");
                if (depthTested != null && depthTested.isSupported) worldTextMaterial.shader = depthTested;
                return worldTextMaterial;
            }
        }

        // ------------------------------------------------------------------ batching

        /// <summary>
        /// Bakes every mesh under <paramref name="root"/> into a few combined meshes (one sub-mesh per material) and removes
        /// the source objects; colliders, scripts and texts are kept. See <see cref="MeshCombiner"/>.
        /// </summary>
        public static void CombineStatic(GameObject root)
        {
            if (root != null) MeshCombiner.Bake(root.transform, null);
        }

        public static void SetShadows(GameObject root, bool cast, bool receive)
        {
            var list = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < list.Length; i++)
            {
                list[i].shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                list[i].receiveShadows = receive;
            }
        }

        /// <summary>Stable pseudo-random value in [0,1) from a position, for visual variety without consuming game RNG.</summary>
        public static float Hash(float x, float z, int salt = 0)
        {
            unchecked
            {
                int h = Mathf.RoundToInt(x * 12.9898f * 37f) * 73856093 ^ Mathf.RoundToInt(z * 78.233f * 17f) * 19349663 ^ salt * 83492791;
                h ^= h >> 13; h *= 1274126177; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        // ------------------------------------------------------------------ meshes

        public static Mesh CubeMesh => cube != null ? cube : (cube = BuildCube());
        public static Mesh SphereMesh => sphere != null ? sphere : (sphere = BuildSphere(16, 10));
        public static Mesh BeadMesh => bead != null ? bead : (bead = BuildSphere(9, 6));
        public static Mesh GableMesh => gable != null ? gable : (gable = BuildGable());
        public static Mesh QuadMesh => quad != null ? quad : (quad = BuildQuad());
        public static Mesh DiscMesh => disc != null ? disc : (disc = BuildDisc(16));

        public static Mesh CylinderMesh(int sides)
        {
            sides = Mathf.Clamp(sides, 3, 32);
            if (Cylinders.TryGetValue(sides, out var m) && m != null) return m;
            m = BuildCylinder(sides);
            Cylinders[sides] = m;
            return m;
        }

        public static Mesh ConeMesh(int sides)
        {
            sides = Mathf.Clamp(sides, 3, 32);
            if (Cones.TryGetValue(sides, out var m) && m != null) return m;
            m = BuildCone(sides);
            Cones[sides] = m;
            return m;
        }

        /// <summary>Shared rounded-box mesh for a size (quantized to millimeters), built on first use.</summary>
        public static Mesh RoundedBoxMesh(Vector3 size, float radius, int segments = 1)
        {
            segments = Mathf.Clamp(segments, 1, 4);
            long sx = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.x) * 1000f), 1, 65535), sy = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.y) * 1000f), 1, 65535);
            long sz = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(size.z) * 1000f), 1, 65535), r = Mathf.Clamp(Mathf.RoundToInt(radius * 1000f), 0, 4095);
            long key = sx | (sy << 16) | (sz << 32) | (r << 48) | ((long)segments << 60);
            if (RoundedBoxes.TryGetValue(key, out var m) && m != null) return m;
            // A fine bevel (most of the trim, sills, slabs and furniture edges in the game) needs no arc: one smooth-shaded
            // strip per edge reads the same at a fraction of the triangles (44 instead of 108).
            m = segments == 1 && r <= ChamferMax ? BuildChamferBox(new Vector3(sx, sy, sz) * 0.001f, r * 0.001f)
                : BuildRoundedBox(new Vector3(sx, sy, sz) * 0.001f, r * 0.001f, segments);
            RoundedBoxes[key] = m;
            return m;
        }

        /// <summary>Number of shared meshes owned by this class (never destroy them individually).</summary>
        public static int SharedMeshCount => 6 + Cylinders.Count + Cones.Count + RoundedBoxes.Count;

        /// <summary>Destroys every cached mesh (only when nothing uses them anymore, e.g. on a full teardown).</summary>
        public static void ClearMeshCache()
        {
            foreach (var m in RoundedBoxes.Values) if (m != null) Object.Destroy(m);
            RoundedBoxes.Clear();
        }

        class MeshData
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> t = new List<int>();

            /// <summary>Flat-shaded quad; vertices in clockwise order seen from outside.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = v.Count;
                var normal = Vector3.Cross(b - a, c - a).normalized;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0, 1)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(1, 0));
                t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = v.Count;
                var normal = Vector3.Cross(b - a, c - a).normalized;
                v.Add(a); v.Add(b); v.Add(c);
                n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0.5f, 1)); uv.Add(new Vector2(1, 0));
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(v);
                m.SetNormals(n);
                m.SetUVs(0, uv);
                m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh BuildCube()
        {
            var d = new MeshData();
            const float h = 0.5f;
            Vector3 p000 = new Vector3(-h, -h, -h), p100 = new Vector3(h, -h, -h), p010 = new Vector3(-h, h, -h), p110 = new Vector3(h, h, -h);
            Vector3 p001 = new Vector3(-h, -h, h), p101 = new Vector3(h, -h, h), p011 = new Vector3(-h, h, h), p111 = new Vector3(h, h, h);
            d.Quad(p000, p010, p110, p100); // south (-z)
            d.Quad(p101, p111, p011, p001); // north (+z)
            d.Quad(p001, p011, p010, p000); // west (-x)
            d.Quad(p100, p110, p111, p101); // east (+x)
            d.Quad(p010, p011, p111, p110); // top
            d.Quad(p001, p000, p100, p101); // bottom
            return d.ToMesh("OpwnCube");
        }

        static Mesh BuildQuad()
        {
            var d = new MeshData();
            const float h = 0.5f;
            d.Quad(new Vector3(-h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h), new Vector3(h, 0, -h));
            return d.ToMesh("OpwnQuad");
        }

        static Mesh BuildGable()
        {
            // Base on y=0 spanning [-0.5,0.5] in x and z; ridge along X at y=1, z=0.
            var d = new MeshData();
            const float h = 0.5f;
            Vector3 a = new Vector3(-h, 0, -h), b = new Vector3(h, 0, -h), c = new Vector3(h, 0, h), e = new Vector3(-h, 0, h);
            Vector3 r0 = new Vector3(-h, 1, 0), r1 = new Vector3(h, 1, 0);
            d.Quad(a, r0, r1, b);   // south slope
            d.Quad(c, r1, r0, e);   // north slope
            d.Tri(e, r0, a);        // west gable
            d.Tri(b, r1, c);        // east gable
            d.Quad(e, a, b, c);     // underside
            return d.ToMesh("OpwnGable");
        }

        static Mesh BuildCylinder(int sides)
        {
            // Smooth-shaded side (radial normals), flat caps.
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const float r = 0.5f, h = 0.5f;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * r, -h, s * r)); n.Add(new Vector3(c, 0f, s)); uv.Add(new Vector2(i / (float)sides, 0f));
                v.Add(new Vector3(c * r, h, s * r)); n.Add(new Vector3(c, 0f, s)); uv.Add(new Vector2(i / (float)sides, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int b0 = i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                t.Add(b0); t.Add(t0); t.Add(t1); t.Add(b0); t.Add(t1); t.Add(b1);
            }
            for (int cap = 0; cap < 2; cap++)
            {
                float y = cap == 0 ? h : -h;
                var normal = cap == 0 ? Vector3.up : Vector3.down;
                int center = v.Count;
                v.Add(new Vector3(0f, y, 0f)); n.Add(normal); uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    v.Add(new Vector3(c * r, y, s * r)); n.Add(normal); uv.Add(new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int p0 = center + 1 + i, p1 = p0 + 1;
                    if (cap == 0) { t.Add(center); t.Add(p1); t.Add(p0); }
                    else { t.Add(center); t.Add(p0); t.Add(p1); }
                }
            }
            var m = new Mesh { name = "OpwnCylinder" + sides };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildCone(int sides)
        {
            // Smooth-shaded side (the apex is repeated per segment so every face keeps a sensible normal), flat base.
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const float r = 0.5f;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides, am = (a0 + a1) * 0.5f;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), b1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                int k = v.Count;
                v.Add(new Vector3(0, 1, 0)); n.Add(new Vector3(Mathf.Cos(am), r, Mathf.Sin(am)).normalized); uv.Add(new Vector2(0.5f, 1f));
                v.Add(b1); n.Add(new Vector3(Mathf.Cos(a1), r, Mathf.Sin(a1)).normalized); uv.Add(new Vector2(1f, 0f));
                v.Add(b0); n.Add(new Vector3(Mathf.Cos(a0), r, Mathf.Sin(a0)).normalized); uv.Add(new Vector2(0f, 0f));
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
                k = v.Count;
                v.Add(Vector3.zero); n.Add(Vector3.down); uv.Add(new Vector2(0.5f, 0.5f));
                v.Add(b0); n.Add(Vector3.down); uv.Add(new Vector2(0f, 0f));
                v.Add(b1); n.Add(Vector3.down); uv.Add(new Vector2(1f, 0f));
                t.Add(k); t.Add(k + 1); t.Add(k + 2);
            }
            var m = new Mesh { name = "OpwnCone" + sides };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static float GetAxis(Vector3 v, int axis) => axis == 0 ? v.x : axis == 1 ? v.y : v.z;

        static Vector3 SetAxis(Vector3 v, int axis, float value)
        {
            if (axis == 0) v.x = value; else if (axis == 1) v.y = value; else v.z = value;
            return v;
        }

        /// <summary>Coordinates of the grid lines of one axis of a rounded box: the bevel zone is sampled by angle.</summary>
        static float[] BevelTable(float half, float r, int seg)
        {
            var table = new float[seg * 2 + 2];
            float inner = half - r;
            for (int k = 0; k <= seg; k++)
            {
                float off = k == 0 ? 0f : r * Mathf.Tan(k / (float)seg * Mathf.PI * 0.25f);
                table[seg - k] = -inner - off;
                table[seg + 1 + k] = inner + off;
            }
            return table;
        }

        /// <summary>Largest radius, in millimetres, drawn as a plain bevel (see <see cref="RoundedBoxMesh"/>).</summary>
        const int ChamferMax = 60;

        /// <summary>
        /// A box with bevelled edges at the lowest cost: 24 vertices (the four corners of each flat face, carrying the
        /// face normal) and 44 triangles (6 faces, 12 edge strips, 8 corner triangles). The normals blend across the
        /// strips, so the edge shades as if it were round.
        /// </summary>
        static Mesh BuildChamferBox(Vector3 size, float r)
        {
            var half = size * 0.5f;
            r = Mathf.Max(0f, Mathf.Min(r, Mathf.Min(half.x, Mathf.Min(half.y, half.z))));
            var v = new List<Vector3>(24);
            var n = new List<Vector3>(24);
            var uv = new List<Vector2>(24);
            var t = new List<int>(132);
            // Index of the vertex of face (axis, side) nearest the box corner (cx, cy, cz), each -1 or +1.
            int Index(int axis, int cx, int cy, int cz)
            {
                int side = (axis == 0 ? cx : axis == 1 ? cy : cz) > 0 ? 0 : 1;
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                int su = (ua == 0 ? cx : ua == 1 ? cy : cz) > 0 ? 1 : 0, sv = (va == 0 ? cx : va == 1 ? cy : cz) > 0 ? 1 : 0;
                return (axis * 2 + side) * 4 + sv * 2 + su;
            }
            void Tri(int a, int b, int c)
            {
                // Wound so that the face looks away from the centre of the box.
                var cross = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
                if (Vector3.Dot(cross, v[a] + v[b] + v[c]) >= 0f) { t.Add(a); t.Add(b); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); }
            }
            for (int axis = 0; axis < 3; axis++)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                for (int side = 0; side < 2; side++)
                {
                    float sign = side == 0 ? 1f : -1f;
                    for (int sv = 0; sv < 2; sv++)
                        for (int su = 0; su < 2; su++)
                        {
                            float pu = (su == 1 ? 1f : -1f) * (GetAxis(half, ua) - r), pv = (sv == 1 ? 1f : -1f) * (GetAxis(half, va) - r);
                            v.Add(SetAxis(SetAxis(SetAxis(Vector3.zero, axis, sign * GetAxis(half, axis)), ua, pu), va, pv));
                            n.Add(SetAxis(Vector3.zero, axis, sign));
                            uv.Add(new Vector2(pu, pv));
                        }
                    int s0 = (axis * 2 + side) * 4;
                    Tri(s0, s0 + 1, s0 + 3); Tri(s0, s0 + 3, s0 + 2);
                }
            }
            if (r > 0f)
            {
                // Edge strips: for each pair of axes, the four edges that run along the third.
                for (int along = 0; along < 3; along++)
                {
                    int a1 = (along + 1) % 3, a2 = (along + 2) % 3;
                    for (int s1 = -1; s1 <= 1; s1 += 2)
                        for (int s2 = -1; s2 <= 1; s2 += 2)
                        {
                            var lo = new int[3]; var hi = new int[3];
                            lo[along] = -1; hi[along] = 1; lo[a1] = hi[a1] = s1; lo[a2] = hi[a2] = s2;
                            int p = Index(a1, lo[0], lo[1], lo[2]), q = Index(a1, hi[0], hi[1], hi[2]);
                            int p2 = Index(a2, lo[0], lo[1], lo[2]), q2 = Index(a2, hi[0], hi[1], hi[2]);
                            Tri(p, q, q2); Tri(p, q2, p2);
                        }
                }
                for (int cx = -1; cx <= 1; cx += 2)
                    for (int cy = -1; cy <= 1; cy += 2)
                        for (int cz = -1; cz <= 1; cz += 2)
                            Tri(Index(0, cx, cy, cz), Index(1, cx, cy, cz), Index(2, cx, cy, cz));
            }
            var m = new Mesh { name = "OpwnChamferBox" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildRoundedBox(Vector3 size, float r, int seg)
        {
            var half = size * 0.5f;
            r = Mathf.Max(0f, Mathf.Min(r, Mathf.Min(half.x, Mathf.Min(half.y, half.z))));
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float[][] tables = { BevelTable(half.x, r, seg), BevelTable(half.y, r, seg), BevelTable(half.z, r, seg) };
            int count = seg * 2 + 2;
            for (int axis = 0; axis < 3; axis++)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;   // u x v = +axis
                for (int side = 0; side < 2; side++)
                {
                    float sign = side == 0 ? 1f : -1f;
                    int start = v.Count;
                    for (int j = 0; j < count; j++)
                        for (int i = 0; i < count; i++)
                        {
                            var raw = SetAxis(SetAxis(SetAxis(Vector3.zero, axis, sign * GetAxis(half, axis)), ua, tables[ua][i]), va, tables[va][j]);
                            // Push the cube point onto the rounded surface: nearest point of the inner box plus the radius.
                            var core = new Vector3(Mathf.Clamp(raw.x, -(half.x - r), half.x - r), Mathf.Clamp(raw.y, -(half.y - r), half.y - r), Mathf.Clamp(raw.z, -(half.z - r), half.z - r));
                            var dir = raw - core;
                            Vector3 normal = Vector3.zero;
                            if (dir.sqrMagnitude > 1e-12f) normal = dir.normalized; else normal = SetAxis(normal, axis, sign);
                            v.Add(core + normal * r);
                            n.Add(normal);
                            uv.Add(new Vector2(GetAxis(raw, ua), GetAxis(raw, va)));
                        }
                    for (int j = 0; j < count - 1; j++)
                        for (int i = 0; i < count - 1; i++)
                        {
                            int a = start + j * count + i, b = a + 1, c = a + count + 1, d = a + count;
                            if (side == 0) { t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
                            else { t.Add(a); t.Add(c); t.Add(b); t.Add(a); t.Add(d); t.Add(c); }
                        }
                }
            }
            var m = new Mesh { name = "OpwnRoundedBox" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildDisc(int sides)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            v.Add(Vector3.zero); n.Add(Vector3.up); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float c = Mathf.Cos(a), s = Mathf.Sin(a);
                v.Add(new Vector3(c * 0.5f, 0, s * 0.5f));
                n.Add(Vector3.up);
                uv.Add(new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f));
            }
            for (int i = 1; i <= sides; i++) { t.Add(0); t.Add(i + 1); t.Add(i); }
            var m = new Mesh { name = "OpwnDisc" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildSphere(int lon, int lat)
        {
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int y = 0; y <= lat; y++)
            {
                float phi = Mathf.PI * y / lat;
                float sy = Mathf.Cos(phi), sr = Mathf.Sin(phi);
                for (int x = 0; x <= lon; x++)
                {
                    float theta = Mathf.PI * 2f * x / lon;
                    var p = new Vector3(Mathf.Cos(theta) * sr, sy, Mathf.Sin(theta) * sr);
                    v.Add(p * 0.5f);
                    n.Add(p);
                    uv.Add(new Vector2(x / (float)lon, 1f - y / (float)lat));
                }
            }
            int row = lon + 1;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * row + x, b = a + 1, c = a + row, e = c + 1;
                    if (y > 0) { t.Add(a); t.Add(b); t.Add(c); }
                    if (y < lat - 1) { t.Add(b); t.Add(e); t.Add(c); }
                }
            var m = new Mesh { name = "OpwnSphere" };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
