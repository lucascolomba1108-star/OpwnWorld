using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Smooth procedural mesh generators for the outdoors (trees, vehicles, street furniture, ground dressing).
    /// Everything is written into a <see cref="Builder"/>, which applies the current transform while vertices are added,
    /// so many shapes can be baked into one mesh. Conventions match <see cref="Prims"/>: Unity is left-handed, front faces
    /// are clockwise seen from outside and the outward normal of a triangle (a,b,c) is Cross(b - a, c - a).
    /// </summary>
    public static class OutdoorMeshes
    {
        // ------------------------------------------------------------------ builder

        /// <summary>Growable mesh data with a current transform (positions, normals and winding follow it, mirrors included).</summary>
        public sealed class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>(256);
            public readonly List<Vector3> n = new List<Vector3>(256);
            public readonly List<Vector2> uv = new List<Vector2>(256);
            public readonly List<int> t = new List<int>(512);

            Matrix4x4 m = Matrix4x4.identity;
            Vector3 c0 = new Vector3(1f, 0f, 0f), c1 = new Vector3(0f, 1f, 0f), c2 = new Vector3(0f, 0f, 1f);   // rows of the normal matrix
            bool flip, identity = true;

            public int VertexCount => v.Count;
            public int TriangleCount => t.Count / 3;

            /// <summary>Transform applied to everything added from now on.</summary>
            public Matrix4x4 Transform
            {
                get => m;
                set
                {
                    m = value;
                    var r0 = new Vector3(m.m00, m.m01, m.m02);
                    var r1 = new Vector3(m.m10, m.m11, m.m12);
                    var r2 = new Vector3(m.m20, m.m21, m.m22);
                    // Inverse transpose = cofactor matrix / determinant; only the direction matters, so keep the sign.
                    c0 = Vector3.Cross(r1, r2);
                    c1 = Vector3.Cross(r2, r0);
                    c2 = Vector3.Cross(r0, r1);
                    float det = Vector3.Dot(r0, c0);
                    flip = det < 0f;
                    if (flip) { c0 = -c0; c1 = -c1; c2 = -c2; }
                    identity = false;
                }
            }

            public void ResetTransform()
            {
                m = Matrix4x4.identity;
                c0 = new Vector3(1f, 0f, 0f); c1 = new Vector3(0f, 1f, 0f); c2 = new Vector3(0f, 0f, 1f);
                flip = false; identity = true;
            }

            public void Clear()
            {
                v.Clear(); n.Clear(); uv.Clear(); t.Clear();
                ResetTransform();
            }

            public int Vert(Vector3 p, Vector3 normal, Vector2 uv0)
            {
                if (!identity)
                {
                    p = m.MultiplyPoint3x4(p);
                    normal = new Vector3(Vector3.Dot(c0, normal), Vector3.Dot(c1, normal), Vector3.Dot(c2, normal));
                }
                float len = normal.magnitude;
                normal = len > 1e-12f ? normal / len : Vector3.up;
                v.Add(p); n.Add(normal); uv.Add(uv0);
                return v.Count - 1;
            }

            public int Vert(Vector3 p, Vector3 normal) => Vert(p, normal, Vector2.zero);

            /// <summary>Triangle by vertex index, clockwise seen from outside.</summary>
            public void Tri(int a, int b, int c)
            {
                t.Add(a);
                if (flip) { t.Add(c); t.Add(b); } else { t.Add(b); t.Add(c); }
            }

            public void Quad(int a, int b, int c, int d)
            {
                Tri(a, b, c);
                Tri(a, c, d);
            }

            /// <summary>Flat-shaded triangle (own vertices), clockwise seen from outside.</summary>
            public void FlatTri(Vector3 a, Vector3 b, Vector3 c)
            {
                var normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-14f) return;
                int i = Vert(a, normal, new Vector2(0f, 0f));
                Vert(b, normal, new Vector2(0.5f, 1f));
                Vert(c, normal, new Vector2(1f, 0f));
                Tri(i, i + 1, i + 2);
            }

            /// <summary>Flat-shaded quad (own vertices), clockwise seen from outside.</summary>
            public void FlatQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                var normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-14f) normal = Vector3.Cross(c - a, d - a);
                if (normal.sqrMagnitude < 1e-14f) return;
                int i = Vert(a, normal, new Vector2(0f, 0f));
                Vert(b, normal, new Vector2(0f, 1f));
                Vert(c, normal, new Vector2(1f, 1f));
                Vert(d, normal, new Vector2(1f, 0f));
                Quad(i, i + 1, i + 2, i + 3);
            }

            /// <summary>Triangle visible from both sides (leaves, cloth, thin sheets).</summary>
            public void DoubleTri(Vector3 a, Vector3 b, Vector3 c)
            {
                FlatTri(a, b, c);
                FlatTri(a, c, b);
            }

            /// <summary>Quad visible from both sides.</summary>
            public void DoubleQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                FlatQuad(a, b, c, d);
                FlatQuad(a, d, c, b);
            }

            /// <summary>Moves the vertices added since <paramref name="fromVertex"/> along their normals by smooth noise (hedges, rocks).</summary>
            public void Displace(int fromVertex, float amplitude, float frequency, int seed)
            {
                for (int i = fromVertex; i < v.Count; i++)
                    v[i] += n[i] * (amplitude * Lumps(v[i] * frequency, seed));
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(v);
                mesh.SetNormals(n);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // ------------------------------------------------------------------ boxes

        /// <summary>Flat-shaded box centered on the origin.</summary>
        public static void Box(Builder b, Vector3 size)
        {
            float x = size.x * 0.5f, y = size.y * 0.5f, z = size.z * 0.5f;
            Vector3 p000 = new Vector3(-x, -y, -z), p100 = new Vector3(x, -y, -z), p010 = new Vector3(-x, y, -z), p110 = new Vector3(x, y, -z);
            Vector3 p001 = new Vector3(-x, -y, z), p101 = new Vector3(x, -y, z), p011 = new Vector3(-x, y, z), p111 = new Vector3(x, y, z);
            b.FlatQuad(p000, p010, p110, p100);
            b.FlatQuad(p101, p111, p011, p001);
            b.FlatQuad(p001, p011, p010, p000);
            b.FlatQuad(p100, p110, p111, p101);
            b.FlatQuad(p010, p011, p111, p110);
            b.FlatQuad(p001, p000, p100, p101);
        }

        static readonly Vector3[] FaceW = { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, -1, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
        static readonly Vector3[] FaceU = { new Vector3(0, 0, 1), new Vector3(0, 0, 1), new Vector3(1, 0, 0), new Vector3(1, 0, 0), new Vector3(0, 1, 0), new Vector3(0, 1, 0) };

        static float AbsDot(Vector3 a, Vector3 b) => Mathf.Abs(a.x * b.x) + Mathf.Abs(a.y * b.y) + Mathf.Abs(a.z * b.z);

        /// <summary>
        /// Box with rounded edges and corners, smooth-shaded, centered on the origin.
        /// Triangles: 12 * (2 * segments + 1)^2 (108 for one segment, 300 for two).
        /// </summary>
        public static void RoundedBox(Builder b, Vector3 size, float radius, int segments = 1)
        {
            Vector3 h = size * 0.5f;
            float r = Mathf.Min(radius, Mathf.Min(h.x, Mathf.Min(h.y, h.z)));
            if (r <= 0.0005f) { Box(b, size); return; }
            segments = Mathf.Clamp(segments, 1, 6);
            int g = 2 * segments + 2;
            for (int f = 0; f < 6; f++)
            {
                Vector3 W = FaceW[f], U = FaceU[f], V = Vector3.Cross(U, W);
                float hu = AbsDot(h, U) - r, hv = AbsDot(h, V) - r, hw = AbsDot(h, W) - r;
                int first = b.VertexCount;
                for (int i = 0; i < g; i++)
                {
                    float su = i <= segments ? -1f : 1f;
                    float tu = Mathf.Tan((i <= segments ? -45f + 45f * i / segments : 45f * (i - segments - 1) / segments) * Mathf.Deg2Rad);
                    for (int j = 0; j < g; j++)
                    {
                        float sv = j <= segments ? -1f : 1f;
                        float tv = Mathf.Tan((j <= segments ? -45f + 45f * j / segments : 45f * (j - segments - 1) / segments) * Mathf.Deg2Rad);
                        Vector3 dir = (U * tu + V * tv + W).normalized;
                        Vector3 p = U * (su * hu) + V * (sv * hv) + W * hw + dir * r;
                        b.Vert(p, dir, new Vector2(i / (float)(g - 1), j / (float)(g - 1)));
                    }
                }
                for (int i = 0; i < g - 1; i++)
                    for (int j = 0; j < g - 1; j++)
                    {
                        int a = first + i * g + j;
                        b.Quad(a, a + 1, a + g + 1, a + g);
                    }
            }
        }

        // ------------------------------------------------------------------ lathe

        /// <summary>
        /// Revolves a profile of (radius, height) points around the Y axis. Walk the profile with the outside on the right
        /// (bottom-centre outwards, up the outer wall, back in over the top). Corners sharper than
        /// <paramref name="creaseDeg"/> stay hard, the rest is smooth. Points on the axis close the shape.
        /// </summary>
        public static void Lathe(Builder b, IList<Vector2> profile, int sides, float creaseDeg = 35f, float sweepDeg = 360f, bool doubleSided = false)
        {
            int count = profile.Count;
            if (count < 2) return;
            sides = Mathf.Clamp(sides, 3, 64);
            bool closed = count > 2 && (profile[0] - profile[count - 1]).sqrMagnitude < 1e-10f;
            int segs = count - 1;
            float total = 0f;
            for (int k = 0; k < segs; k++) total += (profile[k + 1] - profile[k]).magnitude;
            if (total <= 1e-6f) return;
            float cosCrease = Mathf.Cos(creaseDeg * Mathf.Deg2Rad);
            float sweep = sweepDeg * Mathf.Deg2Rad;
            float run = 0f;
            for (int k = 0; k < segs; k++)
            {
                Vector2 p0 = profile[k], p1 = profile[k + 1];
                float len = (p1 - p0).magnitude;
                if (len < 1e-6f) continue;
                Vector2 nk = SegNormal(p0, p1);
                Vector2 n0 = nk, n1 = nk;
                int prev = k > 0 ? k - 1 : (closed ? segs - 1 : -1);
                int next = k < segs - 1 ? k + 1 : (closed ? 0 : -1);
                if (prev >= 0 && (profile[prev + 1] - profile[prev]).sqrMagnitude > 1e-12f)
                {
                    Vector2 np = SegNormal(profile[prev], profile[prev + 1]);
                    if (Vector2.Dot(np, nk) >= cosCrease) n0 = (np + nk).normalized;
                }
                if (next >= 0 && (profile[next + 1] - profile[next]).sqrMagnitude > 1e-12f)
                {
                    Vector2 nn = SegNormal(profile[next], profile[next + 1]);
                    if (Vector2.Dot(nn, nk) >= cosCrease) n1 = (nn + nk).normalized;
                }
                float v0 = run / total, v1 = (run + len) / total;
                run += len;
                for (int pass = 0; pass < (doubleSided ? 2 : 1); pass++)
                {
                    float sign = pass == 0 ? 1f : -1f;
                    int first = b.VertexCount;
                    for (int j = 0; j <= sides; j++)
                    {
                        float a = sweep * j / sides, c = Mathf.Cos(a), s = Mathf.Sin(a), u = j / (float)sides;
                        b.Vert(new Vector3(p0.x * c, p0.y, p0.x * s), new Vector3(n0.x * c, n0.y, n0.x * s) * sign, new Vector2(u, v0));
                        b.Vert(new Vector3(p1.x * c, p1.y, p1.x * s), new Vector3(n1.x * c, n1.y, n1.x * s) * sign, new Vector2(u, v1));
                    }
                    for (int j = 0; j < sides; j++)
                    {
                        int a0 = first + j * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                        if (pass == 0)
                        {
                            if (p1.x > 1e-5f) b.Tri(a0, b0, b1);
                            if (p0.x > 1e-5f) b.Tri(a0, b1, a1);
                        }
                        else
                        {
                            if (p1.x > 1e-5f) b.Tri(a0, b1, b0);
                            if (p0.x > 1e-5f) b.Tri(a0, a1, b1);
                        }
                    }
                }
            }
        }

        static Vector2 SegNormal(Vector2 p0, Vector2 p1)
        {
            Vector2 d = p1 - p0;
            return new Vector2(d.y, -d.x).normalized;
        }

        static readonly List<Vector2> Scratch2 = new List<Vector2>(32);

        /// <summary>Capped (optionally tapered) cylinder standing on y = 0.</summary>
        public static void Cylinder(Builder b, float bottomRadius, float topRadius, float height, int sides, bool caps = true)
        {
            Scratch2.Clear();
            if (caps) Scratch2.Add(new Vector2(0f, 0f));
            Scratch2.Add(new Vector2(bottomRadius, 0f));
            Scratch2.Add(new Vector2(topRadius, height));
            if (caps) Scratch2.Add(new Vector2(0f, height));
            Lathe(b, Scratch2, sides, 50f);
        }

        /// <summary>Capsule standing on y = 0 (total height includes both domes).</summary>
        public static void Capsule(Builder b, float radius, float height, int sides, int capSegments = 3)
        {
            Scratch2.Clear();
            float body = Mathf.Max(0f, height - 2f * radius);
            for (int i = 0; i <= capSegments; i++)
            {
                float a = -90f + 90f * i / capSegments;
                Scratch2.Add(new Vector2(Mathf.Cos(a * Mathf.Deg2Rad) * radius, radius + Mathf.Sin(a * Mathf.Deg2Rad) * radius));
            }
            for (int i = 0; i <= capSegments; i++)
            {
                float a = 90f * i / capSegments;
                Scratch2.Add(new Vector2(Mathf.Cos(a * Mathf.Deg2Rad) * radius, radius + body + Mathf.Sin(a * Mathf.Deg2Rad) * radius));
            }
            Scratch2[0] = new Vector2(0f, 0f);
            Scratch2[Scratch2.Count - 1] = new Vector2(0f, body + 2f * radius);
            Lathe(b, Scratch2, sides, 80f);
        }

        /// <summary>Torus lying flat (axis = Y), centered on the origin.</summary>
        public static void Torus(Builder b, float ringRadius, float tubeRadius, int sides, int tubeSides, float flatten = 1f)
        {
            Scratch2.Clear();
            for (int i = 0; i <= tubeSides; i++)
            {
                float a = -Mathf.PI * 0.5f + Mathf.PI * 2f * i / tubeSides;
                Scratch2.Add(new Vector2(ringRadius + Mathf.Cos(a) * tubeRadius, Mathf.Sin(a) * tubeRadius * flatten));
            }
            Scratch2[tubeSides] = Scratch2[0];
            Lathe(b, Scratch2, sides, 80f);
        }

        // ------------------------------------------------------------------ tubes

        /// <summary>
        /// Sweeps a circle along a polyline (bent pipes, trunks, branches, wires). Radius goes from
        /// <paramref name="r0"/> to <paramref name="r1"/> unless <paramref name="radii"/> gives one per point.
        /// </summary>
        public static void Tube(Builder b, IList<Vector3> pts, float r0, float r1, int sides, bool caps = true, IList<float> radii = null)
        {
            int count = pts.Count;
            if (count < 2) return;
            sides = Mathf.Clamp(sides, 3, 32);
            float total = 0f;
            for (int i = 0; i < count - 1; i++) total += (pts[i + 1] - pts[i]).magnitude;
            if (total < 1e-6f) return;

            Vector3 tangent = (pts[1] - pts[0]).normalized;
            Vector3 normal = Mathf.Abs(tangent.y) < 0.92f ? Vector3.up : Vector3.right;
            normal = (normal - tangent * Vector3.Dot(normal, tangent)).normalized;
            int first = b.VertexCount;
            float run = 0f;
            Vector3 lastTangent = tangent;
            TubeStart.Clear(); TubeEnd.Clear();
            for (int i = 0; i < count; i++)
            {
                Vector3 tan = i == 0 ? pts[1] - pts[0] : i == count - 1 ? pts[i] - pts[i - 1] : pts[i + 1] - pts[i - 1];
                tan = tan.sqrMagnitude > 1e-12f ? tan.normalized : lastTangent;
                lastTangent = tan;
                normal = normal - tan * Vector3.Dot(normal, tan);
                normal = normal.sqrMagnitude > 1e-10f ? normal.normalized : Perpendicular(tan);
                Vector3 binormal = Vector3.Cross(normal, tan);
                if (i > 0) run += (pts[i] - pts[i - 1]).magnitude;
                float f = run / total;
                float r = radii != null ? radii[i] : Mathf.Lerp(r0, r1, f);
                for (int j = 0; j <= sides; j++)
                {
                    float a = Mathf.PI * 2f * j / sides;
                    Vector3 dir = normal * Mathf.Cos(a) + binormal * Mathf.Sin(a);
                    Vector3 p = pts[i] + dir * r;
                    b.Vert(p, dir, new Vector2(j / (float)sides, f));
                    if (i == 0) TubeStart.Add(p);
                    if (i == count - 1) TubeEnd.Add(p);
                }
            }
            int row = sides + 1;
            for (int i = 0; i < count - 1; i++)
                for (int j = 0; j < sides; j++)
                {
                    int a = first + i * row + j;
                    b.Quad(a, a + row, a + row + 1, a + 1);
                }
            if (!caps) return;
            for (int end = 0; end < 2; end++)
            {
                int i = end == 0 ? 0 : count - 1;
                float r = radii != null ? radii[i] : (end == 0 ? r0 : r1);
                if (r < 1e-4f) continue;
                Vector3 tan = end == 0 ? (pts[0] - pts[1]).normalized : (pts[count - 1] - pts[count - 2]).normalized;
                int center = b.Vert(pts[i], tan, new Vector2(0.5f, 0.5f));
                int ring = b.VertexCount;
                var ringPoints = end == 0 ? TubeStart : TubeEnd;
                for (int j = 0; j <= sides; j++) b.Vert(ringPoints[j], tan, new Vector2(0.5f, 0.5f));
                for (int j = 0; j < sides; j++)
                {
                    if (end == 0) b.Tri(center, ring + j, ring + j + 1);
                    else b.Tri(center, ring + j + 1, ring + j);
                }
            }
        }

        static readonly List<Vector3> TubeStart = new List<Vector3>(33), TubeEnd = new List<Vector3>(33);

        static Vector3 Perpendicular(Vector3 d)
        {
            Vector3 a = Mathf.Abs(d.y) < 0.92f ? Vector3.up : Vector3.right;
            return (a - d * Vector3.Dot(a, d)).normalized;
        }

        static readonly List<Vector3> Scratch3 = new List<Vector3>(32);

        /// <summary>Straight capped rod between two points.</summary>
        public static void Rod(Builder b, Vector3 from, Vector3 to, float r0, float r1, int sides, bool caps = true)
        {
            Scratch3.Clear();
            Scratch3.Add(from); Scratch3.Add(to);
            Tube(b, Scratch3, r0, r1, sides, caps);
        }

        /// <summary>Wire hanging between two points with a parabolic sag (metres at mid-span).</summary>
        public static void Wire(Builder b, Vector3 from, Vector3 to, float sag, float radius, int segments = 8, int sides = 3)
        {
            Scratch3.Clear();
            for (int i = 0; i <= segments; i++)
            {
                float f = i / (float)segments;
                Vector3 p = Vector3.Lerp(from, to, f);
                p.y -= sag * 4f * f * (1f - f);
                Scratch3.Add(p);
            }
            Tube(b, Scratch3, radius, radius, sides, false);
        }

        /// <summary>Points of an arc in the plane spanned by two axes (degrees, counter-clockwise from <paramref name="axisA"/> towards <paramref name="axisB"/>).</summary>
        public static void ArcPoints(List<Vector3> into, Vector3 center, Vector3 axisA, Vector3 axisB, float radius, float fromDeg, float toDeg, int segments)
        {
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)segments) * Mathf.Deg2Rad;
                into.Add(center + (axisA * Mathf.Cos(a) + axisB * Mathf.Sin(a)) * radius);
            }
        }

        /// <summary>Samples a cubic Bezier curve.</summary>
        public static void BezierPoints(List<Vector3> into, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, int segments, bool skipFirst = false)
        {
            for (int i = skipFirst ? 1 : 0; i <= segments; i++)
            {
                float f = i / (float)segments, g = 1f - f;
                into.Add(p0 * (g * g * g) + p1 * (3f * g * g * f) + p2 * (3f * g * f * f) + p3 * (f * f * f));
            }
        }

        // ------------------------------------------------------------------ extrusion

        static readonly List<int> EarIndex = new List<int>(64);

        static float SignedArea(IList<Vector2> poly)
        {
            float a = 0f;
            for (int i = 0, n = poly.Count; i < n; i++)
            {
                Vector2 p = poly[i], q = poly[(i + 1) % n];
                a += p.x * q.y - q.x * p.y;
            }
            return a * 0.5f;
        }

        /// <summary>
        /// Extrudes a closed 2D outline (XY plane, any winding, may be concave) along Z, centered on z = 0.
        /// Outline corners sharper than <paramref name="creaseDeg"/> stay hard; caps are flat.
        /// </summary>
        public static void Extrude(Builder b, IList<Vector2> outline, float depth, float creaseDeg = 30f, bool caps = true)
        {
            int n = outline.Count;
            if (n < 3) return;
            bool ccw = SignedArea(outline) > 0f;
            float h = depth * 0.5f;
            float cosCrease = Mathf.Cos(creaseDeg * Mathf.Deg2Rad);
            float perimeter = 0f;
            for (int i = 0; i < n; i++) perimeter += (Pt(outline, i + 1, ccw) - Pt(outline, i, ccw)).magnitude;
            float run = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector2 p0 = Pt(outline, i, ccw), p1 = Pt(outline, i + 1, ccw);
                float len = (p1 - p0).magnitude;
                if (len < 1e-6f) continue;
                Vector2 nk = SegNormal(p0, p1), n0 = nk, n1 = nk;
                Vector2 pp = Pt(outline, i - 1, ccw), pn = Pt(outline, i + 2, ccw);
                if ((p0 - pp).sqrMagnitude > 1e-12f) { Vector2 np = SegNormal(pp, p0); if (Vector2.Dot(np, nk) >= cosCrease) n0 = (np + nk).normalized; }
                if ((pn - p1).sqrMagnitude > 1e-12f) { Vector2 nn = SegNormal(p1, pn); if (Vector2.Dot(nn, nk) >= cosCrease) n1 = (nn + nk).normalized; }
                float u0 = run / perimeter, u1 = (run + len) / perimeter;
                run += len;
                int a = b.Vert(new Vector3(p0.x, p0.y, -h), new Vector3(n0.x, n0.y, 0f), new Vector2(u0, 0f));
                int bb = b.Vert(new Vector3(p0.x, p0.y, h), new Vector3(n0.x, n0.y, 0f), new Vector2(u0, 1f));
                int c = b.Vert(new Vector3(p1.x, p1.y, h), new Vector3(n1.x, n1.y, 0f), new Vector2(u1, 1f));
                int d = b.Vert(new Vector3(p1.x, p1.y, -h), new Vector3(n1.x, n1.y, 0f), new Vector2(u1, 0f));
                b.Quad(a, d, c, bb);
            }
            if (!caps) return;

            // Ear clipping on the counter-clockwise outline.
            EarIndex.Clear();
            for (int i = 0; i < n; i++) EarIndex.Add(i);
            int front = b.VertexCount;
            for (int i = 0; i < n; i++) { Vector2 p = Pt(outline, i, ccw); b.Vert(new Vector3(p.x, p.y, h), new Vector3(0f, 0f, 1f), p); }
            int back = b.VertexCount;
            for (int i = 0; i < n; i++) { Vector2 p = Pt(outline, i, ccw); b.Vert(new Vector3(p.x, p.y, -h), new Vector3(0f, 0f, -1f), p); }
            int guard = n * n + 8;
            while (EarIndex.Count > 3 && guard-- > 0)
            {
                bool clipped = false;
                int m = EarIndex.Count;
                for (int i = 0; i < m; i++)
                {
                    int ia = EarIndex[(i + m - 1) % m], ib = EarIndex[i], ic = EarIndex[(i + 1) % m];
                    Vector2 pa = Pt(outline, ia, ccw), pb = Pt(outline, ib, ccw), pc = Pt(outline, ic, ccw);
                    float cross = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
                    if (cross <= 1e-9f) continue;                       // reflex or collinear corner
                    bool empty = true;
                    for (int k = 0; k < m && empty; k++)
                    {
                        int ik = EarIndex[k];
                        if (ik == ia || ik == ib || ik == ic) continue;
                        if (InTriangle(Pt(outline, ik, ccw), pa, pb, pc)) empty = false;
                    }
                    if (!empty) continue;
                    b.Tri(front + ia, front + ib, front + ic);
                    b.Tri(back + ia, back + ic, back + ib);
                    EarIndex.RemoveAt(i);
                    clipped = true;
                    break;
                }
                if (!clipped) EarIndex.RemoveAt(0);                     // degenerate outline: drop a vertex and carry on
            }
            if (EarIndex.Count == 3)
            {
                b.Tri(front + EarIndex[0], front + EarIndex[1], front + EarIndex[2]);
                b.Tri(back + EarIndex[0], back + EarIndex[2], back + EarIndex[1]);
            }
        }

        static Vector2 Pt(IList<Vector2> poly, int i, bool ccw)
        {
            int n = poly.Count;
            i = ((i % n) + n) % n;
            return ccw ? poly[i] : poly[n - 1 - i];
        }

        static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
            float d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y);
            float d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < -1e-9f || d2 < -1e-9f || d3 < -1e-9f, pos = d1 > 1e-9f || d2 > 1e-9f || d3 > 1e-9f;
            return !(neg && pos);
        }

        // ------------------------------------------------------------------ loft

        /// <summary>
        /// Skins a sequence of closed rings (all with the same point count) with smooth normals: car bodies, slides, hulls.
        /// The facing is worked out from the rings themselves; ends can be capped flat.
        /// </summary>
        public static void Loft(Builder b, IList<Vector3[]> rings, bool capStart = true, bool capEnd = true)
        {
            int nr = rings.Count;
            if (nr < 2) return;
            int k = rings[0].Length;
            if (k < 3) return;

            // Smooth normals from the welded grid.
            var normals = new Vector3[nr * k];
            for (int i = 0; i < nr - 1; i++)
                for (int j = 0; j < k; j++)
                {
                    int j1 = (j + 1) % k;
                    Vector3 a = rings[i][j], bb = rings[i + 1][j], c = rings[i + 1][j1], d = rings[i][j1];
                    Vector3 fn = Vector3.Cross(bb - a, c - a) + Vector3.Cross(c - a, d - a);
                    normals[i * k + j] += fn; normals[(i + 1) * k + j] += fn; normals[(i + 1) * k + j1] += fn; normals[i * k + j1] += fn;
                }

            // Facing: compare the quad normals with the direction away from the ring centres.
            float outward = 0f;
            for (int i = 0; i < nr; i++)
            {
                Vector3 center = Vector3.zero;
                for (int j = 0; j < k; j++) center += rings[i][j];
                center /= k;
                for (int j = 0; j < k; j++) outward += Vector3.Dot(normals[i * k + j], rings[i][j] - center);
            }
            bool reverse = outward < 0f;
            float sign = reverse ? -1f : 1f;

            int first = b.VertexCount, row = k + 1;
            for (int i = 0; i < nr; i++)
                for (int j = 0; j <= k; j++)
                    b.Vert(rings[i][j % k], normals[i * k + j % k] * sign, new Vector2(j / (float)k, i / (float)(nr - 1)));
            for (int i = 0; i < nr - 1; i++)
                for (int j = 0; j < k; j++)
                {
                    int a = first + i * row + j;
                    if (reverse) b.Quad(a, a + 1, a + row + 1, a + row);
                    else b.Quad(a, a + row, a + row + 1, a + 1);
                }

            for (int end = 0; end < 2; end++)
            {
                if (end == 0 ? !capStart : !capEnd) continue;
                Vector3[] ring = rings[end == 0 ? 0 : nr - 1], other = rings[end == 0 ? 1 : nr - 2];
                Vector3 center = Vector3.zero, otherCenter = Vector3.zero;
                for (int j = 0; j < k; j++) { center += ring[j]; otherCenter += other[j]; }
                center /= k; otherCenter /= k;
                Vector3 capNormal = Vector3.zero;
                for (int j = 0; j < k; j++) capNormal += Vector3.Cross(ring[j] - center, ring[(j + 1) % k] - center);
                if (capNormal.sqrMagnitude < 1e-14f) continue;
                bool capReverse = Vector3.Dot(capNormal, center - otherCenter) < 0f;
                if (capReverse) capNormal = -capNormal;
                int c0 = b.Vert(center, capNormal, new Vector2(0.5f, 0.5f));
                int r0 = b.VertexCount;
                for (int j = 0; j < k; j++) b.Vert(ring[j], capNormal, new Vector2(0.5f, 0.5f));
                for (int j = 0; j < k; j++)
                {
                    int j1 = (j + 1) % k;
                    if (capReverse) b.Tri(c0, r0 + j1, r0 + j);
                    else b.Tri(c0, r0 + j, r0 + j1);
                }
            }
        }

        // ------------------------------------------------------------------ spheres and blobs

        sealed class Geo
        {
            public Vector3[] verts;
            public int[] tris;
        }

        static readonly Dictionary<int, Geo> Geodesics = new Dictionary<int, Geo>();

        /// <summary>Unit geodesic sphere topology: 20 * frequency^2 triangles (1 = icosahedron, 2 = 80, 3 = 180, 4 = 320, 5 = 500...).</summary>
        static Geo Geodesic(int frequency)
        {
            frequency = Mathf.Clamp(frequency, 1, 12);
            if (Geodesics.TryGetValue(frequency, out var geo)) return geo;
            float tt = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] ico =
            {
                new Vector3(-1, tt, 0), new Vector3(1, tt, 0), new Vector3(-1, -tt, 0), new Vector3(1, -tt, 0),
                new Vector3(0, -1, tt), new Vector3(0, 1, tt), new Vector3(0, -1, -tt), new Vector3(0, 1, -tt),
                new Vector3(tt, 0, -1), new Vector3(tt, 0, 1), new Vector3(-tt, 0, -1), new Vector3(-tt, 0, 1)
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var weld = new Dictionary<long, int>();
            int f = frequency;
            var grid = new int[(f + 1) * (f + 1)];
            for (int face = 0; face < 20; face++)
            {
                Vector3 A = ico[faces[face * 3]].normalized, B = ico[faces[face * 3 + 1]].normalized, C = ico[faces[face * 3 + 2]].normalized;
                for (int i = 0; i <= f; i++)
                    for (int j = 0; j <= f - i; j++)
                    {
                        Vector3 p = (A * (f - i - j) + B * i + C * j).normalized;
                        long key = ((long)Mathf.RoundToInt(p.x * 20000f) + 30000L) * 100000L * 100000L + ((long)Mathf.RoundToInt(p.y * 20000f) + 30000L) * 100000L + (Mathf.RoundToInt(p.z * 20000f) + 30000L);
                        if (!weld.TryGetValue(key, out int index)) { index = verts.Count; verts.Add(p); weld[key] = index; }
                        grid[i * (f + 1) + j] = index;
                    }
                for (int i = 0; i < f; i++)
                    for (int j = 0; j < f - i; j++)
                    {
                        AddOutward(verts, tris, grid[i * (f + 1) + j], grid[(i + 1) * (f + 1) + j], grid[i * (f + 1) + j + 1]);
                        if (j < f - i - 1) AddOutward(verts, tris, grid[(i + 1) * (f + 1) + j], grid[(i + 1) * (f + 1) + j + 1], grid[i * (f + 1) + j + 1]);
                    }
            }
            geo = new Geo { verts = verts.ToArray(), tris = tris.ToArray() };
            Geodesics[frequency] = geo;
            return geo;
        }

        static void AddOutward(List<Vector3> verts, List<int> tris, int a, int b, int c)
        {
            Vector3 pa = verts[a], pb = verts[b], pc = verts[c];
            tris.Add(a);
            if (Vector3.Dot(Vector3.Cross(pb - pa, pc - pa), pa + pb + pc) >= 0f) { tris.Add(b); tris.Add(c); }
            else { tris.Add(c); tris.Add(b); }
        }

        static Vector2 SphereUv(Vector3 p) =>
            new Vector2(Mathf.Atan2(p.z, p.x) / (Mathf.PI * 2f) + 0.5f, Mathf.Asin(Mathf.Clamp(p.y, -1f, 1f)) / Mathf.PI + 0.5f);

        /// <summary>Smooth unit sphere (radius 1) with evenly sized triangles; scale it through the builder transform for ellipsoids.</summary>
        public static void Sphere(Builder b, int frequency = 3)
        {
            var geo = Geodesic(frequency);
            int first = b.VertexCount;
            for (int i = 0; i < geo.verts.Length; i++) b.Vert(geo.verts[i], geo.verts[i], SphereUv(geo.verts[i]));
            for (int i = 0; i < geo.tris.Length; i += 3) b.Tri(first + geo.tris[i], first + geo.tris[i + 1], first + geo.tris[i + 2]);
        }

        static readonly List<Vector3> BlobPos = new List<Vector3>(512);
        static readonly List<Vector3> BlobNormal = new List<Vector3>(512);

        /// <summary>
        /// Organic blob: a geodesic sphere pushed in and out by smooth lobes, with smooth normals. For canopies, bushes and rocks.
        /// <paramref name="flatBottom"/> in (0..1] squashes the part below that fraction of the radius (rocks and shrubs sitting on the ground).
        /// </summary>
        public static void Blob(Builder b, int frequency, Vector3 radii, float lumpiness, int seed, float lumpScale = 1f, float flatBottom = 0f)
        {
            var geo = Geodesic(frequency);
            BlobPos.Clear(); BlobNormal.Clear();
            for (int i = 0; i < geo.verts.Length; i++)
            {
                Vector3 d = geo.verts[i];
                float r = 1f + lumpiness * Lumps(d * lumpScale, seed);
                Vector3 p = new Vector3(d.x * radii.x, d.y * radii.y, d.z * radii.z) * r;
                if (flatBottom > 0f)
                {
                    float floor = -radii.y * flatBottom;
                    if (p.y < floor) p.y = floor + (p.y - floor) * 0.12f;
                }
                BlobPos.Add(p);
                BlobNormal.Add(Vector3.zero);
            }
            for (int i = 0; i < geo.tris.Length; i += 3)
            {
                int ia = geo.tris[i], ib = geo.tris[i + 1], ic = geo.tris[i + 2];
                Vector3 fn = Vector3.Cross(BlobPos[ib] - BlobPos[ia], BlobPos[ic] - BlobPos[ia]);
                BlobNormal[ia] += fn; BlobNormal[ib] += fn; BlobNormal[ic] += fn;
            }
            int first = b.VertexCount;
            for (int i = 0; i < BlobPos.Count; i++) b.Vert(BlobPos[i], BlobNormal[i], SphereUv(geo.verts[i]));
            for (int i = 0; i < geo.tris.Length; i += 3) b.Tri(first + geo.tris[i], first + geo.tris[i + 1], first + geo.tris[i + 2]);
        }

        /// <summary>Smooth pseudo-random field in about [-1, 1]: a few soft overlapping lobes plus a slow wave, stable for a seed.</summary>
        public static float Lumps(Vector3 p, int seed)
        {
            unchecked
            {
                uint s = (uint)seed * 747796405u + 2891336453u;
                float sum = 0f, wave = 0f;
                float len = p.magnitude;
                Vector3 d = len > 1e-6f ? p / len : Vector3.up;
                for (int k = 0; k < 9; k++)
                {
                    s = s * 1664525u + 1013904223u; float x = (s >> 8) / 8388608f - 1f;
                    s = s * 1664525u + 1013904223u; float y = (s >> 8) / 8388608f - 1f;
                    s = s * 1664525u + 1013904223u; float z = (s >> 8) / 8388608f - 1f;
                    var dir = new Vector3(x, y, z);
                    float dl = dir.magnitude;
                    if (dl < 1e-4f) continue;
                    dir /= dl;
                    if (k < 7)
                    {
                        // Soft lobe around a random direction (lobes add up, so there are no creases between them).
                        float c = (Vector3.Dot(d, dir) - 0.3f) / 0.7f;
                        if (c > 0f) sum += c * c * (3f - 2f * c) * (0.55f + 0.45f * dl);
                    }
                    else wave += Mathf.Sin(Vector3.Dot(p, dir) * (2.1f + k * 0.4f) + x * 9f) * 0.16f;
                }
                sum = sum / (1f + 0.45f * sum);
                return sum * 1.7f - 0.55f + wave;
            }
        }

        // ------------------------------------------------------------------ flat pieces

        /// <summary>Horizontal disc facing up, centered on the origin.</summary>
        public static void Disc(Builder b, float radius, int sides)
        {
            int center = b.Vert(Vector3.zero, Vector3.up, new Vector2(0.5f, 0.5f));
            int first = b.VertexCount;
            for (int i = 0; i <= sides; i++)
            {
                float a = Mathf.PI * 2f * i / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                b.Vert(new Vector3(c * radius, 0f, s * radius), Vector3.up, new Vector2(0.5f + c * 0.5f, 0.5f + s * 0.5f));
            }
            for (int i = 0; i < sides; i++) b.Tri(center, first + i + 1, first + i);
        }

        /// <summary>Horizontal ring facing up.</summary>
        public static void Ring(Builder b, float innerRadius, float outerRadius, int sides)
        {
            int first = b.VertexCount;
            for (int i = 0; i <= sides; i++)
            {
                float a = Mathf.PI * 2f * i / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                b.Vert(new Vector3(c * innerRadius, 0f, s * innerRadius), Vector3.up, new Vector2(i / (float)sides, 0f));
                b.Vert(new Vector3(c * outerRadius, 0f, s * outerRadius), Vector3.up, new Vector2(i / (float)sides, 1f));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = first + i * 2;
                b.Quad(a, a + 2, a + 3, a + 1);
            }
        }

        /// <summary>Horizontal rectangle facing up, centered on the origin.</summary>
        public static void QuadUp(Builder b, float sizeX, float sizeZ)
        {
            float x = sizeX * 0.5f, z = sizeZ * 0.5f;
            b.FlatQuad(new Vector3(-x, 0f, -z), new Vector3(-x, 0f, z), new Vector3(x, 0f, z), new Vector3(x, 0f, -z));
        }

        /// <summary>
        /// Water surface with ripples (smooth normals): a disc whose height waves with the radius. With <paramref name="spiralArms"/>
        /// the crests wind around the centre, so slowly turning the disc makes them appear to travel.
        /// </summary>
        public static void RippleDisc(Builder b, float radius, int sides, int rings, float waveHeight, int spiralArms = 0)
        {
            int first = b.VertexCount;
            b.Vert(new Vector3(0f, 0f, 0f), Vector3.up, new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
            {
                float f = r / (float)rings, rad = radius * f;
                float fade = r == rings ? 0f : waveHeight * (0.4f + 0.6f * f);
                for (int i = 0; i <= sides; i++)
                {
                    float a = Mathf.PI * 2f * (i % sides) / sides, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    float phase = f * Mathf.PI * rings - spiralArms * a;
                    float slope = -Mathf.Sin(phase) * fade * Mathf.PI * rings / radius;
                    b.Vert(new Vector3(c * rad, Mathf.Cos(phase) * fade, s * rad), new Vector3(-slope * c, 1f, -slope * s), new Vector2(0.5f + c * 0.5f * f, 0.5f + s * 0.5f * f));
                }
            }
            int row = sides + 1;
            for (int i = 0; i < sides; i++) b.Tri(first, first + 1 + i + 1, first + 1 + i);
            for (int r = 0; r < rings - 1; r++)
                for (int i = 0; i < sides; i++)
                {
                    int a = first + 1 + r * row + i;
                    b.Quad(a, a + 1, a + row + 1, a + row);
                }
        }

        // ------------------------------------------------------------------ cached meshes and spawners (Prims style)

        static readonly Dictionary<string, Mesh> Cache = new Dictionary<string, Mesh>();
        static readonly Builder Shared = new Builder();

        /// <summary>Number of meshes generated so far (for diagnostics).</summary>
        public static int CachedMeshCount => Cache.Count;

        static bool TryCached(string key, out Mesh mesh) => Cache.TryGetValue(key, out mesh) && mesh != null;

        static string Q(float f) => Mathf.RoundToInt(f * 1000f).ToString();

        public static Mesh RoundedBoxMesh(Vector3 size, float radius, int segments = 1)
        {
            string key = "rbox|" + Q(size.x) + "|" + Q(size.y) + "|" + Q(size.z) + "|" + Q(radius) + "|" + segments;
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            RoundedBox(Shared, size, radius, segments);
            return Cache[key] = Shared.ToMesh("OutdoorRoundedBox");
        }

        public static Mesh CapsuleMesh(float radius, float height, int sides = 12)
        {
            string key = "capsule|" + Q(radius) + "|" + Q(height) + "|" + sides;
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Capsule(Shared, radius, height, sides);
            return Cache[key] = Shared.ToMesh("OutdoorCapsule");
        }

        public static Mesh TaperedCylinderMesh(float bottomRadius, float topRadius, float height, int sides = 12)
        {
            string key = "taper|" + Q(bottomRadius) + "|" + Q(topRadius) + "|" + Q(height) + "|" + sides;
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Cylinder(Shared, bottomRadius, topRadius, height, sides);
            return Cache[key] = Shared.ToMesh("OutdoorTaperedCylinder");
        }

        public static Mesh SphereMesh(int frequency = 3)
        {
            string key = "sphere|" + frequency;
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Sphere(Shared, frequency);
            return Cache[key] = Shared.ToMesh("OutdoorSphere");
        }

        public static Mesh BlobMesh(int frequency, Vector3 radii, float lumpiness, int seed, float flatBottom = 0f)
        {
            string key = "blob|" + frequency + "|" + Q(radii.x) + "|" + Q(radii.y) + "|" + Q(radii.z) + "|" + Q(lumpiness) + "|" + seed + "|" + Q(flatBottom);
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Blob(Shared, frequency, radii, lumpiness, seed, 1f, flatBottom);
            return Cache[key] = Shared.ToMesh("OutdoorBlob");
        }

        /// <summary>Mesh for a lathe profile; <paramref name="key"/> must identify the profile (the mesh is cached under it).</summary>
        public static Mesh LatheMesh(string key, IList<Vector2> profile, int sides)
        {
            key = "lathe|" + key + "|" + sides;
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Lathe(Shared, profile, sides);
            return Cache[key] = Shared.ToMesh("OutdoorLathe_" + key);
        }

        /// <summary>Mesh for a pipe along a polyline; <paramref name="key"/> must identify the path (the mesh is cached under it).</summary>
        public static Mesh TubeMesh(string key, IList<Vector3> points, float startRadius, float endRadius, int sides = 8)
        {
            key = "tube|" + key + "|" + Q(startRadius) + "|" + Q(endRadius) + "|" + sides;
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Tube(Shared, points, startRadius, endRadius, sides);
            return Cache[key] = Shared.ToMesh("OutdoorTube_" + key);
        }

        /// <summary>Mesh for an extruded outline; <paramref name="key"/> must identify the outline (the mesh is cached under it).</summary>
        public static Mesh ExtrudeMesh(string key, IList<Vector2> outline, float depth)
        {
            key = "extrude|" + key + "|" + Q(depth);
            if (TryCached(key, out var mesh)) return mesh;
            Shared.Clear();
            Extrude(Shared, outline, depth);
            return Cache[key] = Shared.ToMesh("OutdoorExtrude_" + key);
        }

        /// <summary>Renderer for an already built mesh (shared material from <see cref="MaterialCache"/>).</summary>
        public static GameObject Spawn(Transform parent, string name, Mesh mesh, Material material, Vector3 localPosition)
        {
            var go = new GameObject(name);
            var tr = go.transform;
            tr.SetParent(parent, false);
            tr.localPosition = localPosition;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Box with rounded edges; <paramref name="localCenter"/> is its center.</summary>
        public static GameObject RoundedBox(Transform parent, string name, Vector3 localCenter, Vector3 size, float radius, Color color, int segments = 1) =>
            Spawn(parent, name, RoundedBoxMesh(size, radius, segments), MaterialCache.Get(color), localCenter);

        /// <summary>Upright capsule standing on <paramref name="localBase"/>.</summary>
        public static GameObject Capsule(Transform parent, string name, Vector3 localBase, float radius, float height, Color color, int sides = 12) =>
            Spawn(parent, name, CapsuleMesh(radius, height, sides), MaterialCache.Get(color), localBase);

        /// <summary>Upright tapered cylinder standing on <paramref name="localBase"/>.</summary>
        public static GameObject TaperedCylinder(Transform parent, string name, Vector3 localBase, float bottomRadius, float topRadius, float height, Color color, int sides = 12) =>
            Spawn(parent, name, TaperedCylinderMesh(bottomRadius, topRadius, height, sides), MaterialCache.Get(color), localBase);

        /// <summary>Smooth ellipsoid centered at <paramref name="localCenter"/>; <paramref name="size"/> are the diameters.</summary>
        public static GameObject Sphere(Transform parent, string name, Vector3 localCenter, Vector3 size, Color color, int frequency = 3)
        {
            var go = Spawn(parent, name, SphereMesh(frequency), MaterialCache.Get(color), localCenter);
            go.transform.localScale = size * 0.5f;
            return go;
        }

        /// <summary>Organic blob centered at <paramref name="localCenter"/> (canopy puff, bush, rock).</summary>
        public static GameObject Blob(Transform parent, string name, Vector3 localCenter, Vector3 radii, Color color, int seed = 1, int frequency = 3, float lumpiness = 0.22f, float flatBottom = 0f) =>
            Spawn(parent, name, BlobMesh(frequency, radii, lumpiness, seed, flatBottom), MaterialCache.Get(color), localCenter);

        /// <summary>Pipe along a polyline given in the parent's local space.</summary>
        public static GameObject Tube(Transform parent, string name, string key, IList<Vector3> localPoints, float startRadius, float endRadius, Color color, int sides = 8) =>
            Spawn(parent, name, TubeMesh(key, localPoints, startRadius, endRadius, sides), MaterialCache.Get(color), Vector3.zero);

        /// <summary>Profile revolved around the local Y axis at <paramref name="localBase"/>.</summary>
        public static GameObject Lathe(Transform parent, string name, string key, Vector3 localBase, IList<Vector2> profile, Color color, int sides = 16) =>
            Spawn(parent, name, LatheMesh(key, profile, sides), MaterialCache.Get(color), localBase);

        /// <summary>Outline (XY plane) extruded along local Z, centered at <paramref name="localCenter"/>.</summary>
        public static GameObject Extrusion(Transform parent, string name, string key, Vector3 localCenter, IList<Vector2> outline, float depth, Color color) =>
            Spawn(parent, name, ExtrudeMesh(key, outline, depth), MaterialCache.Get(color), localCenter);

        /// <summary>Drops every cached mesh (call when tearing the world down; they are rebuilt on demand).</summary>
        public static void ClearCache()
        {
            foreach (var mesh in Cache.Values) if (mesh != null) Object.Destroy(mesh);
            Cache.Clear();
        }
    }
}
