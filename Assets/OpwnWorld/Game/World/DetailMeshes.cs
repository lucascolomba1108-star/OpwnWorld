using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// CPU-side mesh data (positions, normals, UVs, triangles). Generators fill one of these once, it is cached,
    /// and it can either be turned into a shared <see cref="Mesh"/> or appended (transformed) into a <see cref="MeshBatch"/>.
    /// </summary>
    public sealed class Geo
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();
        public readonly string name;
        Mesh mesh;

        public Geo(string name) { this.name = name; }

        public int TriangleCount => t.Count / 3;
        public int VertexCount => v.Count;

        /// <summary>Shared mesh built lazily from this data (do not modify it).</summary>
        public Mesh Mesh
        {
            get
            {
                if (mesh != null) return mesh;
                mesh = new Mesh { name = name };
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        public int Vert(Vector3 position, Vector3 normal, Vector2 uv0)
        {
            v.Add(position); n.Add(normal); uv.Add(uv0);
            return v.Count - 1;
        }

        /// <summary>
        /// Adds a triangle, winding it so that its front face (Unity: clockwise, geometric normal = cross(b-a, c-a))
        /// agrees with the vertex normals. Degenerate triangles are dropped.
        /// </summary>
        public void Tri(int a, int b, int c)
        {
            Vector3 pa = v[a], pb = v[b], pc = v[c];
            Vector3 g = Vector3.Cross(pb - pa, pc - pa);
            if (g.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(g, n[a] + n[b] + n[c]) < 0f) { int s = b; b = c; c = s; }
            t.Add(a); t.Add(b); t.Add(c);
        }

        public void Quad(int a, int b, int c, int d) { Tri(a, b, c); Tri(a, c, d); }

        /// <summary>Flat-shaded quad with an explicit normal (corners in loop order, either direction).</summary>
        public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            int i = Vert(a, normal, new Vector2(0, 0));
            Vert(b, normal, new Vector2(0, 1)); Vert(c, normal, new Vector2(1, 1)); Vert(d, normal, new Vector2(1, 0));
            Quad(i, i + 1, i + 2, i + 3);
        }
    }

    /// <summary>
    /// Smooth procedural meshes for detailed furniture and props: rounded boxes, slabs with rounded corners, capsules,
    /// tapered cylinders, tubes, rings, lathed profiles, extruded polygons, cushions, cloth and leaves.
    /// Every generator is cached by its (quantised) parameters. "…Geo" returns the raw data, "…Mesh" the shared mesh,
    /// and the spawners create a GameObject in the same style as <see cref="Prims"/> (positions local to the parent).
    /// Origins: boxes, cushions, spheres and rings are centred; slabs, cylinders, capsules, lathes and extrusions stand
    /// on their base (y = 0 at the bottom).
    /// </summary>
    public static class DetailMeshes
    {
        static readonly Dictionary<string, Geo> Cache = new Dictionary<string, Geo>();
        static readonly StringBuilder KeyBuilder = new StringBuilder(96);
        static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };

        public static int CachedCount => Cache.Count;

        /// <summary>Drops the cache and destroys the shared meshes built from it (call when tearing the world down for good).</summary>
        public static void ClearCache()
        {
            foreach (var g in BuiltMeshes) Object.Destroy(g.Mesh);
            BuiltMeshes.Clear();
            Cache.Clear();
        }

        static readonly HashSet<Geo> BuiltMeshes = new HashSet<Geo>();

        static Mesh MeshOf(Geo g)
        {
            BuiltMeshes.Add(g);
            return g.Mesh;
        }

        // ------------------------------------------------------------------ cache keys

        static int Q(float f) => Mathf.RoundToInt(f * 2000f);

        static StringBuilder Key(string kind)
        {
            KeyBuilder.Length = 0;
            KeyBuilder.Append(kind);
            return KeyBuilder;
        }

        static StringBuilder F(this StringBuilder sb, float f) { sb.Append('|').Append(Q(f)); return sb; }
        static StringBuilder I(this StringBuilder sb, int i) { sb.Append('#').Append(i); return sb; }
        static StringBuilder B(this StringBuilder sb, bool b) { sb.Append(b ? '+' : '-'); return sb; }
        static StringBuilder A(this StringBuilder sb, Vector2[] a)
        {
            sb.Append('[');
            if (a != null) for (int i = 0; i < a.Length; i++) sb.Append(Q(a[i].x)).Append(',').Append(Q(a[i].y)).Append(';');
            return sb.Append(']');
        }
        static StringBuilder A(this StringBuilder sb, Vector3[] a)
        {
            sb.Append('[');
            if (a != null) for (int i = 0; i < a.Length; i++) sb.Append(Q(a[i].x)).Append(',').Append(Q(a[i].y)).Append(',').Append(Q(a[i].z)).Append(';');
            return sb.Append(']');
        }

        static bool TryGet(StringBuilder key, out string k, out Geo g)
        {
            k = key.ToString();
            return Cache.TryGetValue(k, out g);
        }

        static Geo Store(string k, Geo g) { Cache[k] = g; return g; }

        static float Comp(Vector3 p, int axis) => axis == 0 ? p.x : axis == 1 ? p.y : p.z;

        // ------------------------------------------------------------------ unit primitives

        /// <summary>Unit cube centred on the origin, hard edges (12 triangles).</summary>
        public static Geo BoxGeo()
        {
            if (TryGet(Key("box"), out var k, out var g)) return g;
            g = new Geo("OpwnBox");
            AddBoxFaces(g, true, true);
            return Store(k, g);
        }

        /// <summary>Unit cube without its bottom (-Y) and back (+Z) faces (8 triangles): books, products on shelves.</summary>
        public static Geo OpenBoxGeo()
        {
            if (TryGet(Key("obox"), out var k, out var g)) return g;
            g = new Geo("OpwnOpenBox");
            AddBoxFaces(g, false, false);
            return Store(k, g);
        }

        static void AddBoxFaces(Geo g, bool bottom, bool back)
        {
            const float h = 0.5f;
            Vector3 p000 = new Vector3(-h, -h, -h), p100 = new Vector3(h, -h, -h), p010 = new Vector3(-h, h, -h), p110 = new Vector3(h, h, -h);
            Vector3 p001 = new Vector3(-h, -h, h), p101 = new Vector3(h, -h, h), p011 = new Vector3(-h, h, h), p111 = new Vector3(h, h, h);
            g.FlatQuad(p000, p010, p110, p100, Vector3.back);
            if (back) g.FlatQuad(p101, p111, p011, p001, Vector3.forward);
            g.FlatQuad(p001, p011, p010, p000, Vector3.left);
            g.FlatQuad(p100, p110, p111, p101, Vector3.right);
            g.FlatQuad(p010, p011, p111, p110, Vector3.up);
            if (bottom) g.FlatQuad(p001, p000, p100, p101, Vector3.down);
        }

        /// <summary>Inside of an open-topped unit box (4 inner walls and the floor, facing inwards); top rim at y = 0.5.</summary>
        public static Geo BasinGeo()
        {
            if (TryGet(Key("basin"), out var k, out var g)) return g;
            g = new Geo("OpwnBasin");
            const float h = 0.5f;
            Vector3 p000 = new Vector3(-h, -h, -h), p100 = new Vector3(h, -h, -h), p010 = new Vector3(-h, h, -h), p110 = new Vector3(h, h, -h);
            Vector3 p001 = new Vector3(-h, -h, h), p101 = new Vector3(h, -h, h), p011 = new Vector3(-h, h, h), p111 = new Vector3(h, h, h);
            g.FlatQuad(p000, p010, p110, p100, Vector3.forward);
            g.FlatQuad(p101, p111, p011, p001, Vector3.back);
            g.FlatQuad(p001, p011, p010, p000, Vector3.right);
            g.FlatQuad(p100, p110, p111, p101, Vector3.left);
            g.FlatQuad(p001, p000, p100, p101, Vector3.up);
            return Store(k, g);
        }

        /// <summary>
        /// Outer walls and top rim of an open-topped box standing on y = 0 (no top face, no bottom). Pair it with
        /// <see cref="BasinGeo"/> for the inside: crates, trays, planters, drawers.
        /// </summary>
        public static Geo ShellGeo(float sizeX, float height, float sizeZ, float wall)
        {
            if (TryGet(Key("shell").F(sizeX).F(height).F(sizeZ).F(wall), out var k, out var g)) return g;
            g = new Geo("OpwnShell");
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f, ix = Mathf.Max(0f, hx - wall), iz = Mathf.Max(0f, hz - wall), y = height;
            g.FlatQuad(new Vector3(-hx, 0, -hz), new Vector3(-hx, y, -hz), new Vector3(hx, y, -hz), new Vector3(hx, 0, -hz), Vector3.back);
            g.FlatQuad(new Vector3(hx, 0, hz), new Vector3(hx, y, hz), new Vector3(-hx, y, hz), new Vector3(-hx, 0, hz), Vector3.forward);
            g.FlatQuad(new Vector3(-hx, 0, hz), new Vector3(-hx, y, hz), new Vector3(-hx, y, -hz), new Vector3(-hx, 0, -hz), Vector3.left);
            g.FlatQuad(new Vector3(hx, 0, -hz), new Vector3(hx, y, -hz), new Vector3(hx, y, hz), new Vector3(hx, 0, hz), Vector3.right);
            g.FlatQuad(new Vector3(-hx, y, -hz), new Vector3(-ix, y, -iz), new Vector3(ix, y, -iz), new Vector3(hx, y, -hz), Vector3.up);
            g.FlatQuad(new Vector3(hx, y, hz), new Vector3(ix, y, iz), new Vector3(-ix, y, iz), new Vector3(-hx, y, hz), Vector3.up);
            g.FlatQuad(new Vector3(-hx, y, hz), new Vector3(-ix, y, iz), new Vector3(-ix, y, -iz), new Vector3(-hx, y, -hz), Vector3.up);
            g.FlatQuad(new Vector3(hx, y, -hz), new Vector3(ix, y, -iz), new Vector3(ix, y, iz), new Vector3(hx, y, hz), Vector3.up);
            return Store(k, g);
        }

        /// <summary>Smooth unit sphere (diameter 1) centred on the origin.</summary>
        public static Geo SphereGeo(int lon = 14, int lat = 9)
        {
            lon = Mathf.Clamp(lon, 4, 48); lat = Mathf.Clamp(lat, 3, 32);
            if (TryGet(Key("sph").I(lon).I(lat), out var k, out var g)) return g;
            g = new Geo("OpwnSphere" + lon + "x" + lat);
            for (int y = 0; y <= lat; y++)
            {
                float phi = Mathf.PI * y / lat;
                float sy = Mathf.Cos(phi), sr = Mathf.Sin(phi);
                for (int x = 0; x <= lon; x++)
                {
                    float th = Mathf.PI * 2f * x / lon;
                    var p = new Vector3(Mathf.Cos(th) * sr, sy, Mathf.Sin(th) * sr);
                    g.Vert(p * 0.5f, p, new Vector2(x / (float)lon, 1f - y / (float)lat));
                }
            }
            int row = lon + 1;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int a = y * row + x;
                    g.Quad(a, a + 1, a + row + 1, a + row);
                }
            return Store(k, g);
        }

        // ------------------------------------------------------------------ rounded box

        /// <summary>
        /// Box centred on the origin with every edge and corner rounded. <paramref name="segments"/> is the number of
        /// steps per half quarter-arc (1 = soft chamfer with smooth normals, 2-3 = properly round).
        /// </summary>
        public static Geo RoundedBoxGeo(float sizeX, float sizeY, float sizeZ, float radius, int segments = 1)
        {
            segments = Mathf.Clamp(segments, 1, 6);
            radius = Mathf.Clamp(radius, 0f, Mathf.Min(sizeX, Mathf.Min(sizeY, sizeZ)) * 0.5f);
            if (TryGet(Key("rbox").F(sizeX).F(sizeY).F(sizeZ).F(radius).I(segments), out var k, out var g)) return g;
            g = new Geo("OpwnRoundedBox");
            var h = new Vector3(sizeX, sizeY, sizeZ) * 0.5f;
            if (radius < 1e-4f)
            {
                var unit = BoxGeo();
                for (int i = 0; i < unit.v.Count; i++) g.Vert(Vector3.Scale(unit.v[i], h * 2f), unit.n[i], unit.uv[i]);
                g.t.AddRange(unit.t);
                return Store(k, g);
            }
            var inner = h - new Vector3(radius, radius, radius);
            for (int axis = 0; axis < 3; axis++)
                for (int s = -1; s <= 1; s += 2)
                {
                    int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                    var us = Stops(Comp(h, ua), radius, segments);
                    var vs = Stops(Comp(h, va), radius, segments);
                    int nu = us.Count, nv = vs.Count, first = g.v.Count;
                    for (int j = 0; j < nv; j++)
                        for (int i = 0; i < nu; i++)
                        {
                            Vector3 p = Axes[axis] * (s * Comp(h, axis)) + Axes[ua] * us[i] + Axes[va] * vs[j];
                            var c = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
                            Vector3 dir = (p - c).normalized;
                            Vector3 pos = c + dir * radius;
                            g.Vert(pos, dir, new Vector2(Comp(pos, ua) / (Comp(h, ua) * 2f) + 0.5f, Comp(pos, va) / (Comp(h, va) * 2f) + 0.5f));
                        }
                    for (int j = 0; j < nv - 1; j++)
                        for (int i = 0; i < nu - 1; i++)
                        {
                            int a = first + j * nu + i;
                            g.Quad(a, a + 1, a + nu + 1, a + nu);
                        }
                }
            return Store(k, g);
        }

        /// <summary>Grid stops across one face: tangent-spaced over the rounded borders, one span over the flat middle.</summary>
        static List<float> Stops(float half, float r, int k)
        {
            var list = new List<float>(k * 2 + 2);
            float inner = half - r;
            for (int i = 0; i <= k; i++) list.Add(-inner - r * Mathf.Tan((1f - i / (float)k) * Mathf.PI * 0.25f));
            for (int i = inner > 1e-4f ? 0 : 1; i <= k; i++) list.Add(inner + r * Mathf.Tan(i / (float)k * Mathf.PI * 0.25f));
            return list;
        }

        // ------------------------------------------------------------------ extrusions

        /// <summary>Outline of a rectangle with rounded corners in the XZ plane (x, z), with exact outward normals.</summary>
        public static void RoundRectOutline(float sizeX, float sizeZ, float cornerRadius, int cornerSegments, List<Vector2> points, List<Vector2> normals)
        {
            points.Clear(); normals.Clear();
            float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
            float r = Mathf.Clamp(cornerRadius, 0f, Mathf.Min(hx, hz));
            int cs = Mathf.Clamp(cornerSegments, 1, 16);
            for (int c = 0; c < 4; c++)
            {
                float cx = (c == 0 || c == 3 ? 1f : -1f) * (hx - r), cz = (c < 2 ? 1f : -1f) * (hz - r);
                for (int i = 0; i <= cs; i++)
                {
                    float a = (c + i / (float)cs) * Mathf.PI * 0.5f;
                    var nrm = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    points.Add(new Vector2(cx + nrm.x * r, cz + nrm.y * r));
                    normals.Add(nrm);
                }
            }
        }

        /// <summary>
        /// Plate with rounded corners standing on y = 0: plan <paramref name="sizeX"/> x <paramref name="sizeZ"/>, extruded
        /// <paramref name="height"/> upwards, with an optional soft bevel on the top (and bottom) edge. The cheap
        /// workhorse for table tops, appliance bodies, doors and panels.
        /// </summary>
        public static Geo SlabGeo(float sizeX, float height, float sizeZ, float cornerRadius, float bevel = 0f, int cornerSegments = 3,
            int bevelSegments = 1, bool capBottom = false, bool bevelBottom = false)
        {
            float maxR = Mathf.Min(sizeX, sizeZ) * 0.5f;
            cornerRadius = Mathf.Clamp(cornerRadius, 0f, maxR);
            bevel = Mathf.Clamp(bevel, 0f, Mathf.Min(height * (bevelBottom ? 0.5f : 1f), maxR));
            if (TryGet(Key("slab").F(sizeX).F(height).F(sizeZ).F(cornerRadius).F(bevel).I(cornerSegments).I(bevelSegments).B(capBottom).B(bevelBottom), out var k, out var g)) return g;
            if (cornerRadius < 1e-4f)
            {
                float hx = sizeX * 0.5f, hz = sizeZ * 0.5f;
                var rect = new[] { new Vector2(hx, hz), new Vector2(-hx, hz), new Vector2(-hx, -hz), new Vector2(hx, -hz) };
                g = BuildExtrusion("OpwnSlab", rect, null, height, bevel, bevelSegments, capBottom, bevelBottom, 40f);
            }
            else
            {
                var pts = new List<Vector2>(); var nrm = new List<Vector2>();
                RoundRectOutline(sizeX, sizeZ, cornerRadius, cornerSegments, pts, nrm);
                g = BuildExtrusion("OpwnSlab", pts.ToArray(), nrm.ToArray(), height, Mathf.Min(bevel, cornerRadius), bevelSegments, capBottom, bevelBottom, 40f);
            }
            return Store(k, g);
        }

        /// <summary>
        /// Polygon in the XZ plane (x, z), any winding, convex or concave, extruded from y = 0 to <paramref name="height"/>.
        /// Corners sharper than <paramref name="creaseDegrees"/> stay hard, gentler ones are smoothed.
        /// </summary>
        public static Geo ExtrudeGeo(Vector2[] outline, float height, float bevel = 0f, int bevelSegments = 1, bool capBottom = true,
            bool bevelBottom = false, float creaseDegrees = 40f)
        {
            if (TryGet(Key("ext").A(outline).F(height).F(bevel).I(bevelSegments).B(capBottom).B(bevelBottom).F(creaseDegrees), out var k, out var g)) return g;
            return Store(k, BuildExtrusion("OpwnExtrusion", outline, null, height, bevel, bevelSegments, capBottom, bevelBottom, creaseDegrees));
        }

        static float SignedArea(IList<Vector2> p)
        {
            float a = 0f;
            for (int i = 0; i < p.Count; i++) { var q = p[(i + 1) % p.Count]; a += p[i].x * q.y - q.x * p[i].y; }
            return a * 0.5f;
        }

        static Geo BuildExtrusion(string name, Vector2[] outline, Vector2[] normals, float height, float bevel, int bevelSegments,
            bool capBottom, bool bevelBottom, float creaseDegrees)
        {
            var g = new Geo(name);
            int count = outline.Length;
            if (count < 3) return g;
            var pts = new Vector2[count];
            Vector2[] nrm = normals != null ? new Vector2[count] : null;
            bool flip = SignedArea(outline) < 0f;
            for (int i = 0; i < count; i++)
            {
                int src = flip ? count - 1 - i : i;
                pts[i] = outline[src];
                if (nrm != null) nrm[i] = normals[src];
            }

            // Columns: one per smooth outline point, two (same position, different normals) per hard corner.
            var colPoint = new List<Vector2>(); var colNormal = new List<Vector2>(); var colMiter = new List<Vector2>(); var colU = new List<float>();
            var firstCol = new int[count]; var lastCol = new int[count];
            float cosCrease = Mathf.Cos(creaseDegrees * Mathf.Deg2Rad), perimeter = 0f;
            for (int i = 0; i < count; i++) perimeter += (pts[(i + 1) % count] - pts[i]).magnitude;
            float run = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector2 prev = pts[(i + count - 1) % count], cur = pts[i], next = pts[(i + 1) % count];
                Vector2 nIn = EdgeNormal(prev, cur), nOut = EdgeNormal(cur, next);
                float u = perimeter > 0f ? run / perimeter : 0f;
                run += (next - cur).magnitude;
                firstCol[i] = colPoint.Count;
                if (nrm != null)
                {
                    colPoint.Add(cur); colNormal.Add(nrm[i]); colMiter.Add(nrm[i]); colU.Add(u);
                }
                else
                {
                    float dot = Vector2.Dot(nIn, nOut);
                    Vector2 miter = (nIn + nOut) / Mathf.Max(0.35f, 1f + dot);
                    if (dot >= cosCrease)
                    {
                        colPoint.Add(cur); colNormal.Add((nIn + nOut).normalized); colMiter.Add(miter); colU.Add(u);
                    }
                    else
                    {
                        colPoint.Add(cur); colNormal.Add(nIn); colMiter.Add(miter); colU.Add(u);
                        colPoint.Add(cur); colNormal.Add(nOut); colMiter.Add(miter); colU.Add(u);
                    }
                }
                lastCol[i] = colPoint.Count - 1;
            }

            // Rings from bottom to top: (y, inset, tilt of the normal towards +Y in radians).
            var ringY = new List<float>(); var ringInset = new List<float>(); var ringTilt = new List<float>();
            int bs = Mathf.Clamp(bevelSegments, 1, 8);
            bevel = Mathf.Clamp(bevel, 0f, height * (bevelBottom ? 0.5f : 1f));
            bool hasBevel = bevel > 1e-5f;
            if (hasBevel && bevelBottom)
                for (int j = 0; j <= bs; j++)
                {
                    float phi = (-1f + j / (float)bs) * Mathf.PI * 0.5f;
                    ringY.Add(bevel + bevel * Mathf.Sin(phi)); ringInset.Add(bevel * (1f - Mathf.Cos(phi))); ringTilt.Add(phi);
                }
            else { ringY.Add(0f); ringInset.Add(0f); ringTilt.Add(0f); }
            if (hasBevel)
                for (int j = 0; j <= bs; j++)
                {
                    float phi = j / (float)bs * Mathf.PI * 0.5f;
                    ringY.Add(height - bevel + bevel * Mathf.Sin(phi)); ringInset.Add(bevel * (1f - Mathf.Cos(phi))); ringTilt.Add(phi);
                }
            else { ringY.Add(height); ringInset.Add(0f); ringTilt.Add(0f); }

            int cols = colPoint.Count, rings = ringY.Count;
            for (int r = 0; r < rings; r++)
            {
                float cs = Mathf.Cos(ringTilt[r]), sn = Mathf.Sin(ringTilt[r]);
                for (int c = 0; c < cols; c++)
                {
                    Vector2 p = colPoint[c] - colMiter[c] * ringInset[r];
                    g.Vert(new Vector3(p.x, ringY[r], p.y), new Vector3(colNormal[c].x * cs, sn, colNormal[c].y * cs),
                        new Vector2(colU[c], height > 0f ? ringY[r] / height : 0f));
                }
            }
            for (int r = 0; r < rings - 1; r++)
                for (int i = 0; i < count; i++)
                {
                    int a = lastCol[i], b = firstCol[(i + 1) % count];
                    g.Quad(r * cols + a, r * cols + b, (r + 1) * cols + b, (r + 1) * cols + a);
                }

            // Caps.
            var tris = Triangulate(pts);
            Vector2 min = pts[0], max = pts[0];
            for (int i = 1; i < count; i++)
            {
                min = new Vector2(Mathf.Min(min.x, pts[i].x), Mathf.Min(min.y, pts[i].y));
                max = new Vector2(Mathf.Max(max.x, pts[i].x), Mathf.Max(max.y, pts[i].y));
            }
            Vector2 span = new Vector2(Mathf.Max(1e-5f, max.x - min.x), Mathf.Max(1e-5f, max.y - min.y));
            for (int cap = 0; cap < 2; cap++)
            {
                if (cap == 0 && !capBottom) continue;
                int ring = cap == 0 ? 0 : rings - 1;
                Vector3 normal = cap == 0 ? Vector3.down : Vector3.up;
                int first = g.v.Count;
                for (int i = 0; i < count; i++)
                {
                    Vector2 p = pts[i] - colMiter[firstCol[i]] * ringInset[ring];
                    g.Vert(new Vector3(p.x, ringY[ring], p.y), normal, new Vector2((p.x - min.x) / span.x, (p.y - min.y) / span.y));
                }
                for (int i = 0; i < tris.Count; i += 3) g.Tri(first + tris[i], first + tris[i + 1], first + tris[i + 2]);
            }
            return g;
        }

        /// <summary>Outward normal of an edge of a counter-clockwise (positive area) outline.</summary>
        static Vector2 EdgeNormal(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            return len < 1e-7f ? Vector2.zero : new Vector2(d.y / len, -d.x / len);
        }

        /// <summary>Ear clipping for a simple counter-clockwise polygon (falls back to a fan if it gets stuck).</summary>
        static List<int> Triangulate(Vector2[] p)
        {
            var result = new List<int>();
            var idx = new List<int>(p.Length);
            for (int i = 0; i < p.Length; i++) idx.Add(i);
            int guard = p.Length * p.Length + 8;
            while (idx.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = p[ia], b = p[ib], c = p[ic];
                    if (Cross(b - a, c - b) <= 1e-10f) continue;   // reflex or flat corner
                    bool empty = true;
                    for (int j = 0; j < idx.Count && empty; j++)
                    {
                        int q = idx[j];
                        if (q == ia || q == ib || q == ic) continue;
                        if (PointInTriangle(p[q], a, b, c)) empty = false;
                    }
                    if (!empty) continue;
                    result.Add(ia); result.Add(ib); result.Add(ic);
                    idx.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) break;
            }
            for (int i = 1; i + 1 < idx.Count; i++) { result.Add(idx[0]); result.Add(idx[i]); result.Add(idx[i + 1]); }
            return result;
        }

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        static bool PointInTriangle(Vector2 q, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(b - a, q - a), d2 = Cross(c - b, q - b), d3 = Cross(a - c, q - c);
            return d1 > 1e-9f && d2 > 1e-9f && d3 > 1e-9f;
        }

        // ------------------------------------------------------------------ surfaces of revolution

        /// <summary>
        /// Surface of revolution around +Y. The profile is a list of (radius, y) points ordered so that the outside is on
        /// the right: start at the bottom (on the axis for a closed base), go outwards and up, and come back to the axis
        /// (or down the inside, for bowls and shades). Joints sharper than <paramref name="creaseDegrees"/> stay hard.
        /// </summary>
        public static Geo LatheGeo(Vector2[] profile, int sides = 12, float creaseDegrees = 35f)
        {
            sides = Mathf.Clamp(sides, 3, 48);
            if (TryGet(Key("lathe").A(profile).I(sides).F(creaseDegrees), out var k, out var g)) return g;
            g = new Geo("OpwnLathe");
            int count = profile.Length;
            if (count < 2) return Store(k, g);
            float cosCrease = Mathf.Cos(creaseDegrees * Mathf.Deg2Rad), total = 0f;
            for (int i = 0; i + 1 < count; i++) total += (profile[i + 1] - profile[i]).magnitude;
            var ringPoint = new List<Vector2>(); var ringNormal = new List<Vector2>(); var ringV = new List<float>();
            var firstRing = new int[count]; var lastRing = new int[count];
            float run = 0f;
            for (int i = 0; i < count; i++)
            {
                // Segment normal: (dy, -dr) points away from the axis while the profile climbs.
                Vector2 nIn = i > 0 ? SegNormal(profile[i - 1], profile[i]) : Vector2.zero;
                Vector2 nOut = i + 1 < count ? SegNormal(profile[i], profile[i + 1]) : Vector2.zero;
                if (i == 0) nIn = nOut;
                if (i == count - 1) nOut = nIn;
                if (nIn == Vector2.zero) nIn = nOut;
                if (nOut == Vector2.zero) nOut = nIn;
                float vv = total > 0f ? run / total : 0f;
                if (i + 1 < count) run += (profile[i + 1] - profile[i]).magnitude;
                firstRing[i] = ringPoint.Count;
                if (Vector2.Dot(nIn, nOut) >= cosCrease)
                {
                    ringPoint.Add(profile[i]); ringNormal.Add((nIn + nOut).normalized); ringV.Add(vv);
                }
                else
                {
                    ringPoint.Add(profile[i]); ringNormal.Add(nIn); ringV.Add(vv);
                    ringPoint.Add(profile[i]); ringNormal.Add(nOut); ringV.Add(vv);
                }
                lastRing[i] = ringPoint.Count - 1;
            }
            int row = sides + 1;
            for (int r = 0; r < ringPoint.Count; r++)
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    g.Vert(new Vector3(ca * ringPoint[r].x, ringPoint[r].y, sa * ringPoint[r].x),
                        new Vector3(ca * ringNormal[r].x, ringNormal[r].y, sa * ringNormal[r].x), new Vector2(s / (float)sides, ringV[r]));
                }
            for (int i = 0; i + 1 < count; i++)
            {
                int a = lastRing[i] * row, b = firstRing[i + 1] * row;
                for (int s = 0; s < sides; s++) g.Quad(a + s, a + s + 1, b + s + 1, b + s);
            }
            return Store(k, g);
        }

        static Vector2 SegNormal(Vector2 a, Vector2 b)
        {
            Vector2 d = b - a;
            float len = d.magnitude;
            return len < 1e-7f ? Vector2.zero : new Vector2(d.y / len, -d.x / len);
        }

        /// <summary>Upright cylinder or cone frustum standing on y = 0, smooth around, hard caps.</summary>
        public static Geo TaperedCylinderGeo(float radiusBottom, float radiusTop, float height, int sides = 12, bool capBottom = false, bool capTop = true)
        {
            if (TryGet(Key("tcyl").F(radiusBottom).F(radiusTop).F(height).I(sides).B(capBottom).B(capTop), out var k, out var g)) return g;
            var profile = new List<Vector2>(4);
            if (capBottom && radiusBottom > 1e-5f) profile.Add(new Vector2(0f, 0f));
            profile.Add(new Vector2(radiusBottom, 0f));
            profile.Add(new Vector2(radiusTop, height));
            if (capTop && radiusTop > 1e-5f) profile.Add(new Vector2(0f, height));
            return Store(k, LatheGeo(profile.ToArray(), sides, 30f));
        }

        /// <summary>Capsule standing on y = 0 with total <paramref name="height"/> (clamped to at least the diameter).</summary>
        public static Geo CapsuleGeo(float radius, float height, int sides = 10, int capRings = 3)
        {
            height = Mathf.Max(height, radius * 2f);
            capRings = Mathf.Clamp(capRings, 1, 8);
            if (TryGet(Key("caps").F(radius).F(height).I(sides).I(capRings), out var k, out var g)) return g;
            var profile = new List<Vector2>();
            for (int j = 0; j <= capRings; j++)
            {
                float phi = (-1f + j / (float)capRings) * Mathf.PI * 0.5f;
                profile.Add(new Vector2(j == 0 ? 0f : radius * Mathf.Cos(phi), radius + radius * Mathf.Sin(phi)));
            }
            for (int j = height - radius * 2f > 1e-4f ? 0 : 1; j <= capRings; j++)
            {
                float phi = j / (float)capRings * Mathf.PI * 0.5f;
                profile.Add(new Vector2(j == capRings ? 0f : radius * Mathf.Cos(phi), height - radius + radius * Mathf.Sin(phi)));
            }
            return Store(k, LatheGeo(profile.ToArray(), sides, 179f));
        }

        /// <summary>Hollow cylinder (ring with a rectangular section) standing on y = 0.</summary>
        public static Geo PipeGeo(float outerRadius, float innerRadius, float height, int sides = 14)
        {
            if (TryGet(Key("pipe").F(outerRadius).F(innerRadius).F(height).I(sides), out var k, out var g)) return g;
            var profile = new[] { new Vector2(innerRadius, 0f), new Vector2(outerRadius, 0f), new Vector2(outerRadius, height), new Vector2(innerRadius, height), new Vector2(innerRadius, 0f) };
            return Store(k, LatheGeo(profile, sides, 30f));
        }

        /// <summary>Torus (or an arc of one, with flat ends) around +Y, centred on the origin.</summary>
        public static Geo TorusGeo(float ringRadius, float tubeRadius, int ringSegments = 16, int tubeSegments = 8, float arcDegrees = 360f)
        {
            ringSegments = Mathf.Clamp(ringSegments, 3, 64); tubeSegments = Mathf.Clamp(tubeSegments, 3, 24);
            arcDegrees = Mathf.Clamp(arcDegrees, 1f, 360f);
            if (TryGet(Key("torus").F(ringRadius).F(tubeRadius).I(ringSegments).I(tubeSegments).F(arcDegrees), out var k, out var g)) return g;
            g = new Geo("OpwnTorus");
            float arc = arcDegrees * Mathf.Deg2Rad;
            int row = tubeSegments + 1;
            for (int i = 0; i <= ringSegments; i++)
            {
                float a = arc * i / ringSegments;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                for (int j = 0; j <= tubeSegments; j++)
                {
                    float b = Mathf.PI * 2f * j / tubeSegments;
                    var nrm = new Vector3(ca * Mathf.Cos(b), Mathf.Sin(b), sa * Mathf.Cos(b));
                    g.Vert(new Vector3(ca * ringRadius, 0f, sa * ringRadius) + nrm * tubeRadius, nrm, new Vector2(i / (float)ringSegments, j / (float)tubeSegments));
                }
            }
            for (int i = 0; i < ringSegments; i++)
                for (int j = 0; j < tubeSegments; j++)
                {
                    int a = i * row + j;
                    g.Quad(a, a + 1, a + row + 1, a + row);
                }
            if (arcDegrees < 359.5f)
                for (int end = 0; end < 2; end++)
                {
                    float a = end == 0 ? 0f : arc;
                    Vector3 centre = new Vector3(Mathf.Cos(a) * ringRadius, 0f, Mathf.Sin(a) * ringRadius);
                    Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * (end == 0 ? -1f : 1f);
                    int c = g.Vert(centre, tangent, new Vector2(0.5f, 0.5f));
                    int first = g.v.Count;
                    for (int j = 0; j <= tubeSegments; j++)
                    {
                        float b = Mathf.PI * 2f * j / tubeSegments;
                        var radial = new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Sin(a) * Mathf.Cos(b));
                        g.Vert(centre + radial * tubeRadius, tangent, new Vector2(0.5f + Mathf.Cos(b) * 0.5f, 0.5f + Mathf.Sin(b) * 0.5f));
                    }
                    for (int j = 0; j < tubeSegments; j++) g.Tri(c, first + j, first + j + 1);
                }
            return Store(k, g);
        }

        // ------------------------------------------------------------------ tubes along a path

        /// <summary>Replaces every corner of a polyline by a small arc (quadratic fillet) so a tube can follow it smoothly.</summary>
        public static Vector3[] RoundPath(Vector3[] points, float radius, int segments = 4)
        {
            if (points == null || points.Length < 3 || radius <= 0f) return points;
            var result = new List<Vector3> { points[0] };
            for (int i = 1; i + 1 < points.Length; i++)
            {
                Vector3 a = points[i - 1], b = points[i], c = points[i + 1];
                float d = Mathf.Min(radius, Mathf.Min((b - a).magnitude, (c - b).magnitude) * 0.5f);
                Vector3 p0 = b + (a - b).normalized * d, p1 = b + (c - b).normalized * d;
                for (int s = 0; s <= segments; s++)
                {
                    float t = s / (float)segments, u = 1f - t;
                    result.Add(p0 * (u * u) + b * (2f * u * t) + p1 * (t * t));
                }
            }
            result.Add(points[points.Length - 1]);
            return result.ToArray();
        }

        /// <summary>Round tube swept along a path (use <see cref="RoundPath"/> first for bent pipes).</summary>
        public static Geo TubeGeo(Vector3[] path, float radius, int sides = 6, bool caps = true)
        {
            sides = Mathf.Clamp(sides, 3, 24);
            if (TryGet(Key("tube").A(path).F(radius).I(sides).B(caps), out var k, out var g)) return g;
            g = new Geo("OpwnTube");
            int count = path.Length;
            if (count < 2) return Store(k, g);
            int row = sides + 1;
            Vector3 side = Vector3.zero;
            float total = 0f, run = 0f;
            for (int i = 0; i + 1 < count; i++) total += (path[i + 1] - path[i]).magnitude;
            Vector3 firstTangent = Vector3.up, lastTangent = Vector3.up;
            for (int i = 0; i < count; i++)
            {
                Vector3 tangent = ((i + 1 < count ? path[i + 1] : path[i]) - (i > 0 ? path[i - 1] : path[i])).normalized;
                if (i == 0)
                {
                    firstTangent = tangent;
                    side = Vector3.Cross(tangent, Mathf.Abs(tangent.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                }
                else side = (side - tangent * Vector3.Dot(side, tangent)).normalized;
                lastTangent = tangent;
                Vector3 other = Vector3.Cross(tangent, side);
                if (i > 0) run += (path[i] - path[i - 1]).magnitude;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vector3 nrm = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    g.Vert(path[i] + nrm * radius, nrm, new Vector2(s / (float)sides, total > 0f ? run / total : 0f));
                }
            }
            for (int i = 0; i + 1 < count; i++)
                for (int s = 0; s < sides; s++)
                {
                    int a = i * row + s;
                    g.Quad(a, a + 1, a + row + 1, a + row);
                }
            if (caps)
                for (int end = 0; end < 2; end++)
                {
                    int ring = end == 0 ? 0 : (count - 1) * row;
                    Vector3 normal = end == 0 ? -firstTangent : lastTangent;
                    int c = g.Vert(path[end == 0 ? 0 : count - 1], normal, new Vector2(0.5f, 0.5f));
                    int first = g.v.Count;
                    for (int s = 0; s <= sides; s++) g.Vert(g.v[ring + s], normal, new Vector2(0.5f, 0.5f));
                    for (int s = 0; s < sides; s++) g.Tri(c, first + s, first + s + 1);
                }
            return Store(k, g);
        }

        // ------------------------------------------------------------------ soft things

        static float SignedPow(float value, float exponent) => Mathf.Sign(value) * Mathf.Pow(Mathf.Abs(value), exponent);

        /// <summary>
        /// Pillowy rounded box (superquadric) centred on the origin. <paramref name="profile"/> shapes the vertical section
        /// (1 = round like a pillow, 0.3 = boxy seat cushion) and <paramref name="plan"/> the outline seen from above
        /// (1 = ellipse, 0.2 = nearly rectangular).
        /// </summary>
        public static Geo CushionGeo(float sizeX, float sizeY, float sizeZ, float profile = 0.5f, float plan = 0.3f, int lon = 16, int lat = 8)
        {
            profile = Mathf.Clamp(profile, 0.1f, 1.6f); plan = Mathf.Clamp(plan, 0.1f, 1.6f);
            lon = Mathf.Clamp(lon, 8, 48) / 4 * 4; lat = Mathf.Clamp(lat, 4, 24) / 2 * 2;
            if (TryGet(Key("cush").F(sizeX).F(sizeY).F(sizeZ).F(profile).F(plan).I(lon).I(lat), out var k, out var g)) return g;
            g = new Geo("OpwnCushion");
            float a = sizeX * 0.5f, b = sizeY * 0.5f, c = sizeZ * 0.5f;
            for (int y = 0; y <= lat; y++)
            {
                float eta = (-0.5f + y / (float)lat) * Mathf.PI;
                float ce = Mathf.Cos(eta), se = Mathf.Sin(eta);
                if (y == 0 || y == lat) ce = 0f;
                for (int x = 0; x <= lon; x++)
                {
                    float om = x * Mathf.PI * 2f / lon;
                    float co = Mathf.Cos(om), so = Mathf.Sin(om);
                    // Snap the axis crossings so the mesh is exactly symmetric.
                    if (x % (lon / 4) == 0) { if (x / (lon / 4) % 2 == 0) so = 0f; else co = 0f; }
                    var p = new Vector3(a * SignedPow(ce, profile) * SignedPow(co, plan), b * SignedPow(se, profile), c * SignedPow(ce, profile) * SignedPow(so, plan));
                    var nrm = new Vector3(SignedPow(ce, 2f - profile) * SignedPow(co, 2f - plan) / a, SignedPow(se, 2f - profile) / b, SignedPow(ce, 2f - profile) * SignedPow(so, 2f - plan) / c);
                    if (nrm.sqrMagnitude < 1e-12f) nrm = new Vector3(0f, se, 0f);
                    g.Vert(p, nrm.normalized, new Vector2(x / (float)lon, y / (float)lat));
                }
            }
            int row = lon + 1;
            for (int y = 0; y < lat; y++)
                for (int x = 0; x < lon; x++)
                {
                    int i = y * row + x;
                    g.Quad(i, i + 1, i + row + 1, i + row);
                }
            return Store(k, g);
        }

        /// <summary>
        /// Cloth lying on a flat top and hanging over its edges (tablecloth, quilt, towel over a rail). The top is at y = 0,
        /// centred; the skirt hangs <paramref name="drop"/> down with <paramref name="ripples"/> soft folds around it.
        /// Single-sided (seen from outside).
        /// </summary>
        public static Geo DrapeGeo(float sizeX, float sizeZ, float drop, float cornerRadius = 0.05f, int ripples = 10, float rippleDepth = 0.02f,
            float flare = 0.01f, float spacing = 0.09f, int rows = 2)
        {
            rows = Mathf.Clamp(rows, 1, 6);
            if (TryGet(Key("drape").F(sizeX).F(sizeZ).F(drop).F(cornerRadius).I(ripples).F(rippleDepth).F(flare).F(spacing).I(rows), out var k, out var g)) return g;
            g = new Geo("OpwnDrape");
            float edge = Mathf.Min(0.03f, Mathf.Min(sizeX, sizeZ) * 0.2f);
            float cr = Mathf.Clamp(cornerRadius, edge, Mathf.Min(sizeX, sizeZ) * 0.5f);
            var op = new List<Vector2>(); var on = new List<Vector2>();
            RoundRectOutline(sizeX, sizeZ, cr, 5, op, on);
            float perimeter = 0f;
            for (int i = 0; i < op.Count; i++) perimeter += (op[(i + 1) % op.Count] - op[i]).magnitude;
            int m = Mathf.Clamp(Mathf.RoundToInt(perimeter / Mathf.Max(0.02f, spacing)), 12, 96);
            var pts = new Vector2[m]; var nrm = new Vector2[m];
            int seg = 0; float segStart = 0f;
            for (int i = 0; i < m; i++)
            {
                float target = perimeter * i / m;
                float len = (op[(seg + 1) % op.Count] - op[seg]).magnitude;
                while (segStart + len < target && seg < op.Count - 1) { segStart += len; seg++; len = (op[(seg + 1) % op.Count] - op[seg]).magnitude; }
                float f = len > 1e-6f ? Mathf.Clamp01((target - segStart) / len) : 0f;
                pts[i] = Vector2.Lerp(op[seg], op[(seg + 1) % op.Count], f);
                nrm[i] = Vector2.Lerp(on[seg], on[(seg + 1) % on.Count], f).normalized;
            }

            // Top: centre fan to an inset ring (flat), then a soft rolled edge down to the skirt.
            int centre = g.Vert(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f));
            int innerRing = g.v.Count;
            for (int i = 0; i < m; i++)
            {
                Vector2 p = pts[i] - nrm[i] * edge;
                g.Vert(new Vector3(p.x, 0f, p.y), Vector3.up, new Vector2(p.x / sizeX + 0.5f, p.y / sizeZ + 0.5f));
            }
            for (int i = 0; i < m; i++) g.Tri(centre, innerRing + i, innerRing + (i + 1) % m);

            var grid = new Vector3[rows + 1, m];
            for (int r = 0; r <= rows; r++)
                for (int i = 0; i < m; i++)
                {
                    float d = r / (float)rows;
                    float wave = 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 2f * ripples * i / m + 0.7f);
                    float hem = 1f + 0.05f * Mathf.Sin(Mathf.PI * 2f * (ripples + 3) * i / m + 1.9f);
                    Vector2 p = pts[i] + nrm[i] * (d * flare + d * rippleDepth * wave);
                    grid[r, i] = new Vector3(p.x, -edge * 0.4f - (drop - edge * 0.4f) * d * hem, p.y);
                }
            int skirt = g.v.Count;
            for (int r = 0; r <= rows; r++)
                for (int i = 0; i < m; i++)
                {
                    Vector3 outward = new Vector3(nrm[i].x, 0f, nrm[i].y);
                    Vector3 nn;
                    if (r == 0) nn = (outward + Vector3.up).normalized;
                    else
                    {
                        Vector3 along = grid[r, (i + 1) % m] - grid[r, (i + m - 1) % m];
                        Vector3 down = grid[Mathf.Min(rows, r + 1), i] - grid[r - 1, i];
                        nn = Vector3.Cross(along, down).normalized;
                        if (Vector3.Dot(nn, outward) < 0f) nn = -nn;
                    }
                    g.Vert(grid[r, i], nn, new Vector2(i / (float)m, 1f - r / (float)rows));
                }
            for (int i = 0; i < m; i++)
            {
                int j = (i + 1) % m;
                g.Quad(innerRing + i, innerRing + j, skirt + j, skirt + i);
                for (int r = 0; r < rows; r++) g.Quad(skirt + r * m + i, skirt + r * m + j, skirt + (r + 1) * m + j, skirt + (r + 1) * m + i);
            }
            return Store(k, g);
        }

        /// <summary>
        /// Hanging cloth with vertical folds (curtain, towel, garment): spans x in [-width/2, width/2], hangs from y = 0 down
        /// to -height, folds move along z. <paramref name="gather"/> (0..1) narrows the bottom like a tied curtain. Double-sided.
        /// </summary>
        public static Geo ClothGeo(float width, float height, int folds = 4, float foldDepth = 0.03f, float gather = 0f, int rows = 3)
        {
            folds = Mathf.Clamp(folds, 1, 16); rows = Mathf.Clamp(rows, 1, 8);
            if (TryGet(Key("cloth").F(width).F(height).I(folds).F(foldDepth).F(gather).I(rows), out var k, out var g)) return g;
            g = new Geo("OpwnCloth");
            int cols = folds * 4;
            var grid = new Vector3[rows + 1, cols + 1];
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= cols; c++)
                {
                    float u = c / (float)cols, d = r / (float)rows;
                    float narrow = 1f - gather * Mathf.Sin(d * Mathf.PI * 0.5f) * 0.6f;
                    float amp = foldDepth * (0.55f + 0.45f * d);
                    grid[r, c] = new Vector3((u - 0.5f) * width * narrow, -height * d, amp * Mathf.Sin(u * folds * Mathf.PI * 2f));
                }
            for (int side = 0; side < 2; side++)
            {
                int first = g.v.Count;
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= cols; c++)
                    {
                        Vector3 along = grid[r, Mathf.Min(cols, c + 1)] - grid[r, Mathf.Max(0, c - 1)];
                        Vector3 down = grid[Mathf.Min(rows, r + 1), c] - grid[Mathf.Max(0, r - 1), c];
                        Vector3 nn = Vector3.Cross(along, down).normalized;
                        if (nn.z > 0f) nn = -nn;            // side 0 faces -z (the front)
                        if (side == 1) nn = -nn;
                        g.Vert(grid[r, c], nn, new Vector2(c / (float)cols, 1f - r / (float)rows));
                    }
                int row = cols + 1;
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int a = first + r * row + c;
                        g.Quad(a, a + 1, a + row + 1, a + row);
                    }
            }
            return Store(k, g);
        }

        /// <summary>
        /// Leaf growing from the origin along +Z: pointed tip, folded along the midrib and arching
        /// (<paramref name="arch"/> = rise then droop, as a fraction of the length). Double-sided.
        /// </summary>
        public static Geo LeafGeo(float length, float width, float arch = 0.25f, float fold = 0.25f, int segments = 4)
        {
            segments = Mathf.Clamp(segments, 2, 10);
            if (TryGet(Key("leaf").F(length).F(width).F(arch).F(fold).I(segments), out var k, out var g)) return g;
            g = new Geo("OpwnLeaf");
            var grid = new Vector3[segments + 1, 3];
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float half = width * 0.5f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)), 0.8f) + (i == 0 ? width * 0.06f : 0f);
                if (i == segments) half = 0f;
                float y = length * arch * (1.6f * t - 2.2f * t * t);
                float z = length * t * (1f - 0.12f * arch * t);
                grid[i, 0] = new Vector3(-half, y + half * fold, z);
                grid[i, 1] = new Vector3(0f, y, z);
                grid[i, 2] = new Vector3(half, y + half * fold, z);
            }
            for (int side = 0; side < 2; side++)
            {
                int first = g.v.Count;
                for (int i = 0; i <= segments; i++)
                    for (int c = 0; c < 3; c++)
                    {
                        Vector3 along = grid[Mathf.Min(segments, i + 1), c] - grid[Mathf.Max(0, i - 1), c];
                        Vector3 across = grid[i, Mathf.Min(2, c + 1)] - grid[i, Mathf.Max(0, c - 1)];
                        if (across.sqrMagnitude < 1e-10f) across = Vector3.right;
                        Vector3 nn = Vector3.Cross(along, across).normalized;
                        if (nn.y < 0f) nn = -nn;
                        if (side == 1) nn = -nn;
                        g.Vert(grid[i, c], nn, new Vector2(c * 0.5f, i / (float)segments));
                    }
                for (int i = 0; i < segments; i++)
                    for (int c = 0; c < 2; c++)
                    {
                        int a = first + i * 3 + c;
                        g.Quad(a, a + 1, a + 4, a + 3);
                    }
            }
            return Store(k, g);
        }

        // ------------------------------------------------------------------ shared meshes

        public static Mesh BoxMesh => MeshOf(BoxGeo());
        public static Mesh SphereMesh(int lon = 14, int lat = 9) => MeshOf(SphereGeo(lon, lat));
        public static Mesh RoundedBoxMesh(Vector3 size, float radius, int segments = 1) => MeshOf(RoundedBoxGeo(size.x, size.y, size.z, radius, segments));
        public static Mesh SlabMesh(Vector3 size, float cornerRadius, float bevel = 0f, int cornerSegments = 3) => MeshOf(SlabGeo(size.x, size.y, size.z, cornerRadius, bevel, cornerSegments, 1, true));
        public static Mesh ExtrudedPolygonMesh(Vector2[] outline, float height, float bevel = 0f) => MeshOf(ExtrudeGeo(outline, height, bevel));
        public static Mesh LatheMesh(Vector2[] profile, int sides = 12, float creaseDegrees = 35f) => MeshOf(LatheGeo(profile, sides, creaseDegrees));
        public static Mesh TaperedCylinderMesh(float radiusBottom, float radiusTop, float height, int sides = 12) => MeshOf(TaperedCylinderGeo(radiusBottom, radiusTop, height, sides, true, true));
        public static Mesh CapsuleMesh(float radius, float height, int sides = 10) => MeshOf(CapsuleGeo(radius, height, sides));
        public static Mesh PipeMesh(float outerRadius, float innerRadius, float height, int sides = 14) => MeshOf(PipeGeo(outerRadius, innerRadius, height, sides));
        public static Mesh TorusMesh(float ringRadius, float tubeRadius, int ringSegments = 16, int tubeSegments = 8, float arcDegrees = 360f) => MeshOf(TorusGeo(ringRadius, tubeRadius, ringSegments, tubeSegments, arcDegrees));
        public static Mesh TubeMesh(Vector3[] path, float radius, int sides = 6) => MeshOf(TubeGeo(path, radius, sides));
        public static Mesh CushionMesh(Vector3 size, float profile = 0.5f, float plan = 0.3f) => MeshOf(CushionGeo(size.x, size.y, size.z, profile, plan));
        public static Mesh DrapeMesh(float sizeX, float sizeZ, float drop, float cornerRadius = 0.05f, int ripples = 10, float rippleDepth = 0.02f) => MeshOf(DrapeGeo(sizeX, sizeZ, drop, cornerRadius, ripples, rippleDepth));
        public static Mesh ClothMesh(float width, float height, int folds = 4, float foldDepth = 0.03f, float gather = 0f) => MeshOf(ClothGeo(width, height, folds, foldDepth, gather));
        public static Mesh LeafMesh(float length, float width, float arch = 0.25f, float fold = 0.25f) => MeshOf(LeafGeo(length, width, arch, fold));

        // ------------------------------------------------------------------ spawners (same style as Prims)

        static GameObject Spawn(Transform parent, string name, Mesh mesh, Color color, Vector3 localPosition)
        {
            var go = new GameObject(name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = MaterialCache.Get(color);
            return go;
        }

        /// <summary>Box with rounded edges, centred on <paramref name="localCenter"/>.</summary>
        public static GameObject RoundedBox(Transform parent, string name, Vector3 localCenter, Vector3 size, float radius, Color color, int segments = 1)
            => Spawn(parent, name, RoundedBoxMesh(size, radius, segments), color, localCenter);

        /// <summary>Plate with rounded corners and a soft top edge, standing on <paramref name="localBase"/>.</summary>
        public static GameObject Slab(Transform parent, string name, Vector3 localBase, Vector3 size, float cornerRadius, float bevel, Color color)
            => Spawn(parent, name, SlabMesh(size, cornerRadius, bevel), color, localBase);

        /// <summary>Capsule standing on <paramref name="localBase"/>.</summary>
        public static GameObject Capsule(Transform parent, string name, Vector3 localBase, float radius, float height, Color color, int sides = 10)
            => Spawn(parent, name, CapsuleMesh(radius, height, sides), color, localBase);

        /// <summary>Smooth cylinder / cone frustum standing on <paramref name="localBase"/>.</summary>
        public static GameObject TaperedCylinder(Transform parent, string name, Vector3 localBase, float radiusBottom, float radiusTop, float height, Color color, int sides = 12)
            => Spawn(parent, name, TaperedCylinderMesh(radiusBottom, radiusTop, height, sides), color, localBase);

        /// <summary>Hollow cylinder standing on <paramref name="localBase"/>.</summary>
        public static GameObject Pipe(Transform parent, string name, Vector3 localBase, float outerRadius, float innerRadius, float height, Color color, int sides = 14)
            => Spawn(parent, name, PipeMesh(outerRadius, innerRadius, height, sides), color, localBase);

        /// <summary>Ring lying flat (axis +Y), centred on <paramref name="localCenter"/>.</summary>
        public static GameObject Ring(Transform parent, string name, Vector3 localCenter, float ringRadius, float tubeRadius, Color color, float arcDegrees = 360f)
            => Spawn(parent, name, TorusMesh(ringRadius, tubeRadius, 16, 8, arcDegrees), color, localCenter);

        /// <summary>Tube following a path given in the parent's local space.</summary>
        public static GameObject Tube(Transform parent, string name, Vector3[] localPath, float radius, Color color, int sides = 6)
            => Spawn(parent, name, TubeMesh(localPath, radius, sides), color, Vector3.zero);

        /// <summary>Surface of revolution (see <see cref="LatheGeo"/> for the profile convention) standing on <paramref name="localBase"/>.</summary>
        public static GameObject Lathe(Transform parent, string name, Vector3 localBase, Vector2[] profile, Color color, int sides = 12)
            => Spawn(parent, name, LatheMesh(profile, sides), color, localBase);

        /// <summary>Polygon in XZ extruded upwards from <paramref name="localBase"/>.</summary>
        public static GameObject ExtrudedPolygon(Transform parent, string name, Vector3 localBase, Vector2[] outline, float height, float bevel, Color color)
            => Spawn(parent, name, ExtrudedPolygonMesh(outline, height, bevel), color, localBase);

        /// <summary>Pillowy rounded box centred on <paramref name="localCenter"/>.</summary>
        public static GameObject Cushion(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color, float profile = 0.5f, float plan = 0.3f)
            => Spawn(parent, name, CushionMesh(size, profile, plan), color, localCenter);

        /// <summary>Cloth lying on a top (at <paramref name="localTopCenter"/>) and hanging over its edges.</summary>
        public static GameObject Drape(Transform parent, string name, Vector3 localTopCenter, float sizeX, float sizeZ, float drop, Color color, float cornerRadius = 0.05f, int ripples = 10)
            => Spawn(parent, name, DrapeMesh(sizeX, sizeZ, drop, cornerRadius, ripples), color, localTopCenter);

        /// <summary>Hanging cloth with vertical folds; <paramref name="localTopCenter"/> is the middle of its top edge.</summary>
        public static GameObject Cloth(Transform parent, string name, Vector3 localTopCenter, float width, float height, Color color, int folds = 4, float foldDepth = 0.03f, float gather = 0f)
            => Spawn(parent, name, ClothMesh(width, height, folds, foldDepth, gather), color, localTopCenter);

        /// <summary>Smooth ellipsoid centred on <paramref name="localCenter"/>; <paramref name="size"/> are the diameters.</summary>
        public static GameObject Sphere(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color)
        {
            var go = Spawn(parent, name, SphereMesh(), color, localCenter);
            go.transform.localScale = size;
            return go;
        }
    }
}
