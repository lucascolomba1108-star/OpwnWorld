using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Procedural low-poly building blocks. Meshes are generated once and shared, so no primitive assets,
    /// prefabs or GameObject.CreatePrimitive (which depends on collider classes surviving code stripping) are needed.
    /// All positions are local to the given parent.
    /// </summary>
    public static class Prims
    {
        static Mesh cube, sphere, gable, quad, disc;
        static readonly Dictionary<int, Mesh> Cylinders = new Dictionary<int, Mesh>();
        static readonly Dictionary<int, Mesh> Cones = new Dictionary<int, Mesh>();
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

        /// <summary>Axis-aligned box. <paramref name="localCenter"/> is the center of the box.</summary>
        public static GameObject Cube(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color, bool collider = false)
        {
            var go = Spawn(parent, name, CubeMesh, MaterialCache.Get(color), localCenter, size);
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Upright cylinder centered at <paramref name="localCenter"/>.</summary>
        public static GameObject Cylinder(Transform parent, string name, Vector3 localCenter, float diameter, float height, Color color, bool collider = false, int sides = 10)
        {
            var go = Spawn(parent, name, CylinderMesh(sides), MaterialCache.Get(color), localCenter, new Vector3(diameter, height, diameter));
            if (collider) go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Low-poly ellipsoid centered at <paramref name="localCenter"/>; <paramref name="size"/> are the diameters.</summary>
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

        /// <summary>Horizontal rectangle facing up.</summary>
        public static GameObject Quad(Transform parent, string name, Vector3 localCenter, float sizeX, float sizeZ, Color color)
        {
            return Spawn(parent, name, QuadMesh, MaterialCache.Get(color), localCenter, new Vector3(sizeX, 1f, sizeZ));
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

        /// <summary>Merges every mesh under <paramref name="root"/> into static batches. Nothing under it may move afterwards.</summary>
        public static void CombineStatic(GameObject root)
        {
            if (root != null) StaticBatchingUtility.Combine(root);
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
        public static Mesh SphereMesh => sphere != null ? sphere : (sphere = BuildSphere(10, 7));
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
            var d = new MeshData();
            const float r = 0.5f, h = 0.5f;
            var top = new Vector3(0, h, 0);
            var bottom = new Vector3(0, -h, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * r, -h, Mathf.Sin(a0) * r), b1 = new Vector3(Mathf.Cos(a1) * r, -h, Mathf.Sin(a1) * r);
                Vector3 t0 = new Vector3(b0.x, h, b0.z), t1 = new Vector3(b1.x, h, b1.z);
                d.Quad(b0, t0, t1, b1);
                d.Tri(top, t1, t0);
                d.Tri(bottom, b0, b1);
            }
            return d.ToMesh("OpwnCylinder" + sides);
        }

        static Mesh BuildCone(int sides)
        {
            var d = new MeshData();
            const float r = 0.5f;
            var apex = new Vector3(0, 1, 0);
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r), b1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                d.Tri(apex, b1, b0);
                d.Tri(Vector3.zero, b0, b1);
            }
            return d.ToMesh("OpwnCone" + sides);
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
