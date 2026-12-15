using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>How an end of a lofted surface is closed.</summary>
    public enum CapKind
    {
        /// <summary>Left open (only when the opening is buried inside another solid).</summary>
        None,
        /// <summary>Flat lid with a hard edge (hems, soles, cuffs).</summary>
        Flat,
        /// <summary>Single smooth pole vertex (domes, ellipsoids, rounded limb ends).</summary>
        Apex
    }

    /// <summary>Maps a 2D point of a "sheet" (x right, y up) onto a curved surface; used to lay flat details on bodies and faces.</summary>
    public delegate Vector3 SurfaceFn(float x, float y);

    /// <summary>
    /// Vertical stack of super-elliptic cross-sections (a surface of revolution with independent width, front depth and
    /// back depth per ring). Besides being lofted into a mesh it can be queried, so details such as eyes, buttons or
    /// pockets can be placed exactly on the surface it describes.
    /// </summary>
    public sealed class LoftProfile
    {
        public struct Ring
        {
            public float y, cx, cz, rx, rzF, rzB, n;
        }

        Ring[] keys = new Ring[16];
        public int Count { get; private set; }

        public LoftProfile Clear() { Count = 0; return this; }

        /// <summary>Adds a ring (rings must be added bottom-up). <paramref name="n"/> is the super-ellipse exponent: 2 = ellipse, higher = boxier.</summary>
        public LoftProfile Add(float y, float rx, float rzF, float rzB, float n = 2f, float cx = 0f, float cz = 0f)
        {
            if (Count == keys.Length) System.Array.Resize(ref keys, Count * 2);
            keys[Count++] = new Ring { y = y, cx = cx, cz = cz, rx = rx, rzF = rzF, rzB = rzB, n = n };
            return this;
        }

        public LoftProfile Add(float y, float rx, float rz) => Add(y, rx, rz, rz);

        public Ring Key(int index) => keys[index];
        public void SetKey(int index, Ring ring) => keys[index] = ring;
        public float MinY => keys[0].y;
        public float MaxY => keys[Count - 1].y;

        /// <summary>Grows (or shrinks) every ring outwards by a constant distance: the basis of clothing thickness.</summary>
        public LoftProfile Inflate(float distance)
        {
            for (int i = 0; i < Count; i++)
            {
                keys[i].rx = Mathf.Max(0.001f, keys[i].rx + distance);
                keys[i].rzF = Mathf.Max(0.001f, keys[i].rzF + distance);
                keys[i].rzB = Mathf.Max(0.001f, keys[i].rzB + distance);
            }
            return this;
        }

        public LoftProfile CopyFrom(LoftProfile other)
        {
            Count = 0;
            for (int i = 0; i < other.Count; i++) { var k = other.keys[i]; Add(k.y, k.rx, k.rzF, k.rzB, k.n, k.cx, k.cz); }
            return this;
        }

        /// <summary>Cubic Hermite through b..c with slopes taken per unit of height, so unevenly spaced keys leave no kinks.</summary>
        static float Hm(float a, float b, float c, float d, float ha, float hb, float hc, float t)
        {
            float sb = hb > 1e-6f ? (c - b) / hb : 0f;
            float sa = ha > 1e-6f ? (b - a) / ha : sb;
            float sc = hc > 1e-6f ? (d - c) / hc : sb;
            float m1 = ha > 1e-6f ? (sa * hb + sb * ha) / (ha + hb) : sb;
            float m2 = hc > 1e-6f ? (sb * hc + sc * hb) / (hb + hc) : sb;
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * b + (t3 - 2f * t2 + t) * hb * m1 + (-2f * t3 + 3f * t2) * c + (t3 - t2) * hb * m2;
        }

        /// <summary>Ring at a position in key space (0 = first key, Count-1 = last key), smoothly interpolated.</summary>
        public Ring Sample(float u)
        {
            if (Count == 1) return keys[0];
            u = Mathf.Clamp(u, 0f, Count - 1);
            int i1 = Mathf.Min((int)u, Count - 2);
            float t = u - i1;
            int i0 = Mathf.Max(i1 - 1, 0), i2 = i1 + 1, i3 = Mathf.Min(i1 + 2, Count - 1);
            Ring a = keys[i0], b = keys[i1], c = keys[i2], d = keys[i3];
            float ha = b.y - a.y, hb = c.y - b.y, hc = d.y - c.y;
            Ring r;
            r.y = Mathf.Lerp(b.y, c.y, t);   // heights stay linear so the profile can be inverted exactly
            r.cx = Hm(a.cx, b.cx, c.cx, d.cx, ha, hb, hc, t);
            r.cz = Hm(a.cz, b.cz, c.cz, d.cz, ha, hb, hc, t);
            r.rx = Mathf.Max(0.0005f, Hm(a.rx, b.rx, c.rx, d.rx, ha, hb, hc, t));
            r.rzF = Mathf.Max(0.0005f, Hm(a.rzF, b.rzF, c.rzF, d.rzF, ha, hb, hc, t));
            r.rzB = Mathf.Max(0.0005f, Hm(a.rzB, b.rzB, c.rzB, d.rzB, ha, hb, hc, t));
            r.n = Mathf.Lerp(b.n, c.n, t);
            return r;
        }

        /// <summary>Ring at a given height (clamped to the profile's range).</summary>
        public Ring AtY(float y)
        {
            if (y <= keys[0].y) return keys[0];
            if (y >= keys[Count - 1].y) return keys[Count - 1];
            int i = 0;
            while (i < Count - 2 && keys[i + 1].y < y) i++;
            float span = keys[i + 1].y - keys[i].y;
            float t = span > 1e-6f ? (y - keys[i].y) / span : 0f;
            return Sample(i + t);
        }

        /// <summary>Signed power used by super-ellipses.</summary>
        public static float SPow(float v, float e)
        {
            return v >= 0f ? Mathf.Pow(v, e) : -Mathf.Pow(-v, e);
        }

        /// <summary>Point of a ring at an azimuth (radians; 0 = front/+z, +90° = +x).</summary>
        public static Vector3 PointOn(Ring r, float azimuth)
        {
            float s = Mathf.Sin(azimuth), c = Mathf.Cos(azimuth);
            float e = 2f / r.n;
            return new Vector3(r.cx + r.rx * SPow(s, e), r.y, r.cz + (c >= 0f ? r.rzF : r.rzB) * SPow(c, e));
        }

        public Vector3 Point(float y, float azimuth) => PointOn(AtY(y), azimuth);

        /// <summary>Point of the front (+z) half of the surface above the sheet coordinates (x, y).</summary>
        public Vector3 Front(float x, float y)
        {
            Ring r = AtY(y);
            float u = Mathf.Clamp01(Mathf.Abs(x - r.cx) / r.rx);
            float z = u >= 0.9995f ? 0f : r.rzF * Mathf.Pow(1f - Mathf.Pow(u, r.n), 1f / r.n);
            return new Vector3(x, y, r.cz + z);
        }

        /// <summary>Point of the back (-z) half of the surface. The sheet's x axis is mirrored so +x stays to the viewer's right.</summary>
        public Vector3 Back(float x, float y)
        {
            Ring r = AtY(y);
            float u = Mathf.Clamp01(Mathf.Abs(-x - r.cx) / r.rx);
            float z = u >= 0.9995f ? 0f : r.rzB * Mathf.Pow(1f - Mathf.Pow(u, r.n), 1f / r.n);
            return new Vector3(-x, y, r.cz - z);
        }
    }

    /// <summary>
    /// Accumulates smooth procedural geometry (lofts, capsules, ellipsoids, rounded boxes, tubes and surface details)
    /// into a single mesh. Every part rigidly attached to the same joint goes through one builder, so a joint costs one
    /// renderer. Colours are not materials: each vertex stores the row of a shared palette texture (v) and a shade (u).
    /// Triangles follow Unity's convention (clockwise seen from outside); orientation is derived from the geometry
    /// itself, so mirrored transforms never produce inside-out surfaces.
    /// </summary>
    public sealed class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>(2048);
        public readonly List<Vector3> Normals = new List<Vector3>(2048);
        public readonly List<Vector2> Uvs = new List<Vector2>(2048);
        public readonly List<int> Triangles = new List<int>(8192);
        /// <summary>Bone weights of the vertices bound so far (skinned meshes only); see the Bind methods.</summary>
        public readonly List<BoneWeight> Weights = new List<BoneWeight>(2048);

        Matrix4x4 matrix = Matrix4x4.identity;
        readonly Matrix4x4[] stack = new Matrix4x4[8];
        int depth;

        float rowV = 0.5f / CharPalette.MaxRows;
        float shade = 0.75f, sky = 0.12f;
        bool gradient;
        // Pattern bands (CharPalette.Band) registered for tone rows: a painted row with a band varies along the height.
        readonly int[] bandTone = new int[4], bandFirst = new int[4];
        readonly float[] bandY0 = new float[4], bandSpan = new float[4];
        int bandCount, band = -1;
        float gradY0, gradY1, gradS0, gradS1;
        Vector3 decalOut = Vector3.forward;

        Vector3[] pts = new Vector3[1024];
        Vector3[] tmp = new Vector3[1024];
        readonly LoftProfile scratchProfile = new LoftProfile();

        public int TriangleCount => Triangles.Count / 3;
        public int VertexCount => Vertices.Count;

        public void Clear()
        {
            Vertices.Clear(); Normals.Clear(); Uvs.Clear(); Triangles.Clear(); Weights.Clear();
            matrix = Matrix4x4.identity;
            depth = 0;
            gradient = false;
            bandCount = 0; band = -1;
            shade = 0.75f; sky = 0.12f;
            decalOut = Vector3.forward;
        }

        // ------------------------------------------------------------------ state

        /// <summary>Applies a local transform to everything added until the matching <see cref="Pop"/>.</summary>
        public void Push(Vector3 position, Vector3 eulerDegrees, Vector3 scale)
        {
            stack[depth++] = matrix;
            matrix = matrix * Matrix4x4.TRS(position, Quaternion.Euler(eulerDegrees), scale);
        }

        public void Push(Vector3 position) => Push(position, Vector3.zero, Vector3.one);
        public void Push(Vector3 position, Vector3 eulerDegrees) => Push(position, eulerDegrees, Vector3.one);

        /// <summary>Mirrors left/right (x) around the current origin.</summary>
        public void PushMirror(bool mirror) => Push(Vector3.zero, Vector3.zero, new Vector3(mirror ? -1f : 1f, 1f, 1f));

        public void Pop() { matrix = stack[--depth]; }

        /// <summary>Selects the palette row; <paramref name="baseShade"/> 0.75 shows the authored colour, lower is darker.
        /// <paramref name="skyAmount"/> adds a soft baked top-light (surfaces facing up get lighter, undersides darker).</summary>
        public void Paint(int paletteRow, float baseShade = 0.75f, float skyAmount = 0.12f)
        {
            rowV = CharPalette.RowV(paletteRow);
            shade = baseShade;
            sky = skyAmount;
            gradient = false;
            band = -1;
            for (int i = 0; i < bandCount; i++) if (bandTone[i] == paletteRow) { band = i; break; }
        }

        /// <summary>
        /// From now on, anything painted with <paramref name="toneRow"/> uses the pattern band starting at
        /// <paramref name="firstBandRow"/>, laid along the height from <paramref name="y0"/> (in the builder's output
        /// space) over <paramref name="span"/> metres. Ignored when the band is -1. Cleared by <see cref="Clear"/>.
        /// </summary>
        public void SetBand(int toneRow, int firstBandRow, float y0, float span)
        {
            if (firstBandRow < 0 || bandCount >= bandTone.Length) return;
            for (int i = 0; i < bandCount; i++) if (bandTone[i] == toneRow) return;
            bandTone[bandCount] = toneRow; bandFirst[bandCount] = firstBandRow; bandY0[bandCount] = y0; bandSpan[bandCount] = Mathf.Max(0.01f, span);
            bandCount++;
        }

        float RowAt(Vector3 position)
        {
            if (band < 0) return rowV;
            float t = Mathf.Clamp01((position.y - bandY0[band]) / bandSpan[band]);
            return (bandFirst[band] + t * (CharPalette.BandRows - 1) + 0.5f) / CharPalette.MaxRows;
        }

        /// <summary>Adds a vertical shade ramp (in the builder's output space) on top of the current paint.</summary>
        public void Gradient(float y0, float shadeDelta0, float y1, float shadeDelta1)
        {
            gradient = true;
            gradY0 = y0; gradY1 = y1; gradS0 = shadeDelta0; gradS1 = shadeDelta1;
        }

        /// <summary>
        /// Makes the normals of a ring of vertices horizontal (and re-shades them with the current paint). Two
        /// tubes that end on the same ring then shade identically across the join.
        /// </summary>
        public void LevelRing(int firstVertex, int count)
        {
            for (int v = firstVertex; v < firstVertex + count && v < Vertices.Count; v++)
            {
                Vector3 nr = Normals[v];
                nr.y = 0f;
                if (nr.sqrMagnitude < 1e-10f) continue;
                nr.Normalize();
                Normals[v] = nr;
                Uvs[v] = Uv(Vertices[v], nr, shade);
            }
        }

        /// <summary>Direction (in the current local space) that surface details face; front details use +z, back ones -z.</summary>
        public void DecalFacing(Vector3 localDirection) => decalOut = localDirection;

        /// <summary>Optional extra shade by position (in the builder's output space), for soft tints such as a beard shadow. Null when unused.</summary>
        public System.Func<Vector3, float> ShadeField;

        Vector2 Uv(Vector3 position, Vector3 normal, float shadeValue)
        {
            float s = shadeValue + sky * normal.y;
            if (ShadeField != null) s += ShadeField(position);
            if (gradient) s += Mathf.Lerp(gradS0, gradS1, Mathf.InverseLerp(gradY0, gradY1, position.y));
            return new Vector2(CharPalette.ShadeU(s), RowAt(position));
        }

        int AddVertex(Vector3 position, Vector3 normal)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            Uvs.Add(Uv(position, normal, shade));
            return Vertices.Count - 1;
        }

        int AddVertexFlatShade(Vector3 position, Vector3 normal, float shadeValue)
        {
            Vertices.Add(position);
            Normals.Add(normal);
            Uvs.Add(new Vector2(CharPalette.ShadeU(shadeValue), RowAt(position)));
            return Vertices.Count - 1;
        }

        void Tri(int a, int b, int c) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }

        // ------------------------------------------------------------------ generic grid (the core of every solid)

        /// <summary>Scratch buffer for <see cref="Grid"/>: ring j occupies [j*ringSize, (j+1)*ringSize).</summary>
        public Vector3[] Begin(int rings, int ringSize)
        {
            int need = rings * ringSize;
            if (pts.Length < need) { pts = new Vector3[Mathf.NextPowerOfTwo(need)]; }
            if (tmp.Length < need) { tmp = new Vector3[Mathf.NextPowerOfTwo(need)]; }
            return pts;
        }

        /// <summary>Fills one ring of the scratch buffer with a super-ellipse lying in the plane spanned by two axes.</summary>
        public void SetRing(int ring, int ringSize, Vector3 center, Vector3 axisX, Vector3 axisZ, float rx, float rzF, float rzB, float power = 2f)
        {
            float e = 2f / power;
            int o = ring * ringSize;
            for (int i = 0; i < ringSize; i++)
            {
                float a = i * Mathf.PI * 2f / ringSize;
                float s = Mathf.Sin(a), c = Mathf.Cos(a);
                pts[o + i] = center + axisX * (rx * LoftProfile.SPow(s, e)) + axisZ * ((c >= 0f ? rzF : rzB) * LoftProfile.SPow(c, e));
            }
        }

        /// <summary>
        /// Turns the scratch buffer (closed rings of equal size) into a smooth-shaded tube and closes its ends.
        /// Works for any simple cross-section, convex or not (crescents for hair curtains, D shapes, etc.).
        /// </summary>
        public void Grid(int rings, int n, CapKind start, Vector3 startApex, CapKind end, Vector3 endApex)
        {
            int total = rings * n;
            for (int k = 0; k < total; k++) pts[k] = matrix.MultiplyPoint3x4(pts[k]);
            if (start == CapKind.Apex) startApex = matrix.MultiplyPoint3x4(startApex);
            if (end == CapKind.Apex) endApex = matrix.MultiplyPoint3x4(endApex);

            // Unnormalised normals from the grid tangents and the overall orientation (shoelace sign of the rings).
            float orient = 0f;
            Vector3 firstCenter = Vector3.zero, secondCenter = Vector3.zero, lastCenter = Vector3.zero, beforeLast = Vector3.zero;
            for (int j = 0; j < rings; j++)
            {
                int o = j * n;
                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++) center += pts[o + i];
                center /= n;
                if (j == 0) firstCenter = center;
                if (j == 1) secondCenter = center;
                if (j == rings - 2) beforeLast = center;
                if (j == rings - 1) lastCenter = center;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = pts[o + i];
                    Vector3 tu = pts[o + (i + 1) % n] - pts[o + (i + n - 1) % n];
                    Vector3 prev = j > 0 ? pts[o - n + i] : (start == CapKind.Apex ? startApex : p);
                    Vector3 next = j < rings - 1 ? pts[o + n + i] : (end == CapKind.Apex ? endApex : p);
                    Vector3 c = Vector3.Cross(tu, next - prev);
                    tmp[o + i] = c;
                    orient += Vector3.Dot(c, p - center);
                }
            }
            if (rings == 1) { secondCenter = start == CapKind.Apex ? startApex : firstCenter; beforeLast = end == CapKind.Apex ? endApex : lastCenter; }
            float sign = orient >= 0f ? 1f : -1f;

            int first = Vertices.Count;
            for (int j = 0; j < rings; j++)
            {
                int o = j * n;
                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++) center += pts[o + i];
                center /= n;
                for (int i = 0; i < n; i++)
                {
                    Vector3 c = tmp[o + i] * sign;
                    float m = c.magnitude;
                    Vector3 normal;
                    if (m > 1e-12f) normal = c / m;
                    else
                    {
                        Vector3 radial = pts[o + i] - center;
                        normal = radial.sqrMagnitude > 1e-12f ? radial.normalized : Vector3.up;
                    }
                    AddVertex(pts[o + i], normal);
                }
            }
            for (int j = 0; j < rings - 1; j++)
                for (int i = 0; i < n; i++)
                {
                    int a = first + j * n + i, b = first + j * n + (i + 1) % n, c = a + n, d = b + n;
                    if (sign > 0f) { Tri(a, b, c); Tri(b, d, c); }
                    else { Tri(a, c, b); Tri(b, c, d); }
                }

            Vector3 startOut = firstCenter - secondCenter, endOut = lastCenter - beforeLast;
            if (rings == 1) { startOut = firstCenter - (end == CapKind.Apex ? endApex : firstCenter); endOut = -startOut; }
            if (start == CapKind.Flat) FlatCap(0, n, startOut);
            else if (start == CapKind.Apex) ApexCap(first, n, startApex, startApex - firstCenter, startOut);
            if (end == CapKind.Flat) FlatCap((rings - 1) * n, n, endOut);
            else if (end == CapKind.Apex) ApexCap(first + (rings - 1) * n, n, endApex, endApex - lastCenter, endOut);
        }

        void FlatCap(int scratchOffset, int n, Vector3 outward)
        {
            Vector3 center = Vector3.zero;
            for (int i = 0; i < n; i++) center += pts[scratchOffset + i];
            center /= n;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < n; i++) normal += Vector3.Cross(pts[scratchOffset + i] - center, pts[scratchOffset + (i + 1) % n] - center);
            bool flip = Vector3.Dot(normal, outward) < 0f;
            if (flip) normal = -normal;
            normal = normal.sqrMagnitude > 1e-16f ? normal.normalized : (outward.sqrMagnitude > 1e-12f ? outward.normalized : Vector3.up);
            int c = AddVertex(center, normal);
            int first = Vertices.Count;
            for (int i = 0; i < n; i++) AddVertex(pts[scratchOffset + i], normal);
            for (int i = 0; i < n; i++)
            {
                int a = first + i, b = first + (i + 1) % n;
                if (flip) Tri(c, b, a); else Tri(c, a, b);
            }
        }

        void ApexCap(int ringStart, int n, Vector3 apex, Vector3 apexDirection, Vector3 outward)
        {
            Vector3 normal = apexDirection.sqrMagnitude > 1e-10f ? apexDirection.normalized
                : (outward.sqrMagnitude > 1e-12f ? outward.normalized : Vector3.up);
            int c = AddVertex(apex, normal);
            // Orientation from the fan itself: the summed face normal must point the same way as the apex normal.
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < n; i++)
                sum += Vector3.Cross(Vertices[ringStart + i] - apex, Vertices[ringStart + (i + 1) % n] - apex);
            bool flip = Vector3.Dot(sum, normal) < 0f;
            for (int i = 0; i < n; i++)
            {
                int a = ringStart + i, b = ringStart + (i + 1) % n;
                if (flip) Tri(c, b, a); else Tri(c, a, b);
            }
        }

        // ------------------------------------------------------------------ solids

        /// <summary>
        /// Lofts a profile along local +y. <paramref name="subdivisions"/> rings are generated per key interval.
        /// Apex caps place their pole <paramref name="bottomDome"/> / <paramref name="topDome"/> beyond the end ring.
        /// </summary>
        public void Loft(LoftProfile profile, int radial, int subdivisions, CapKind bottom, CapKind top, float bottomDome = 0f, float topDome = 0f)
        {
            subdivisions = Mathf.Max(1, subdivisions);
            int body = (profile.Count - 1) * subdivisions + 1;
            // Round ends: instead of a cone to the pole, the end ring shrinks along a quarter ellipse (dense meshes only).
            int domeRows = radial >= 16 ? 3 : radial >= 10 ? 2 : 0;
            int lo = bottom == CapKind.Apex && bottomDome > 1e-5f ? domeRows : 0;
            int hi = top == CapKind.Apex && topDome > 1e-5f ? domeRows : 0;
            int rings = body + lo + hi;
            Begin(rings, radial);
            LoftProfile.Ring r0 = profile.Key(0), r1 = profile.Key(profile.Count - 1);
            for (int j = 0; j < rings; j++)
            {
                LoftProfile.Ring r;
                if (j < lo) r = DomeRing(r0, (lo - j) / (float)(lo + 1), -bottomDome);
                else if (j >= lo + body) r = DomeRing(r1, (j - lo - body + 1) / (float)(hi + 1), topDome);
                else r = profile.Sample((j - lo) / (float)subdivisions);
                float e = 2f / r.n;
                int o = j * radial;
                for (int i = 0; i < radial; i++)
                {
                    float a = i * Mathf.PI * 2f / radial;
                    float s = Mathf.Sin(a), c = Mathf.Cos(a);
                    pts[o + i] = new Vector3(r.cx + r.rx * LoftProfile.SPow(s, e), r.y, r.cz + (c >= 0f ? r.rzF : r.rzB) * LoftProfile.SPow(c, e));
                }
            }
            Grid(rings, radial, bottom, new Vector3(r0.cx, r0.y - bottomDome, r0.cz + (r0.rzF - r0.rzB) * 0.5f),
                top, new Vector3(r1.cx, r1.y + topDome, r1.cz + (r1.rzF - r1.rzB) * 0.5f));
        }

        /// <summary>Ring of a rounded end: <paramref name="t"/> runs from 0 at the end ring to 1 at the pole.</summary>
        static LoftProfile.Ring DomeRing(LoftProfile.Ring end, float t, float dome)
        {
            float a = t * Mathf.PI * 0.5f, k = Mathf.Cos(a);
            LoftProfile.Ring r = end;
            r.y = end.y + dome * Mathf.Sin(a);
            r.cz = end.cz + (end.rzF - end.rzB) * 0.5f * (1f - k);
            r.rx = end.rx * k; r.rzF = end.rzF * k; r.rzB = end.rzB * k;
            r.n = Mathf.Lerp(end.n, 2f, t);
            return r;
        }

        /// <summary>Ellipsoid with the given radii.</summary>
        public void Ellipsoid(Vector3 center, Vector3 radii, int radial, int rows)
        {
            rows = Mathf.Max(2, rows);
            int rings = rows - 1;
            Begin(rings, radial);
            for (int j = 0; j < rings; j++)
            {
                float phi = Mathf.PI * (j + 1) / rows;
                float y = -Mathf.Cos(phi), r = Mathf.Sin(phi);
                SetRing(j, radial, center + new Vector3(0f, y * radii.y, 0f), Vector3.right, Vector3.forward, radii.x * r, radii.z * r, radii.z * r);
            }
            Grid(rings, radial, CapKind.Apex, center - new Vector3(0f, radii.y, 0f), CapKind.Apex, center + new Vector3(0f, radii.y, 0f));
        }

        /// <summary>Box with rounded edges and corners (a super-ellipsoid). <paramref name="roundness"/>: 2 = ellipsoid, 6 = soft box, 10 = crisp box.</summary>
        public void RoundedBox(Vector3 center, Vector3 halfSize, float roundness, int radial, int rows)
        {
            rows = Mathf.Max(2, rows);
            int rings = rows - 1;
            float e = 2f / roundness;
            Begin(rings, radial);
            for (int j = 0; j < rings; j++)
            {
                float phi = Mathf.PI * (j + 1) / rows;
                float y = -LoftProfile.SPow(Mathf.Cos(phi), e), r = Mathf.Pow(Mathf.Sin(phi), e);
                SetRing(j, radial, center + new Vector3(0f, y * halfSize.y, 0f), Vector3.right, Vector3.forward, halfSize.x * r, halfSize.z * r, halfSize.z * r, roundness);
            }
            Grid(rings, radial, CapKind.Apex, center - new Vector3(0f, halfSize.y, 0f), CapKind.Apex, center + new Vector3(0f, halfSize.y, 0f));
        }

        static void Basis(Vector3 axis, Vector3 sideHint, out Vector3 side, out Vector3 front)
        {
            side = Vector3.Cross(sideHint, axis);
            if (side.sqrMagnitude < 1e-8f) side = Vector3.Cross(Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right, axis);
            side.Normalize();
            front = Vector3.Cross(axis, side).normalized;
        }

        /// <summary>Capsule between two points with independent end radii (a tapered capsule) and hemispherical ends.</summary>
        public void Capsule(Vector3 p0, Vector3 p1, float r0, float r1, int radial, int capRows = 2, float flatten = 1f)
        {
            Vector3 axis = p1 - p0;
            float len = axis.magnitude;
            if (len < 1e-6f) { Ellipsoid(p0, new Vector3(r0, r0, r0 * flatten), radial, capRows * 2); return; }
            axis /= len;
            Basis(axis, Vector3.forward, out var side, out var front);
            capRows = Mathf.Max(1, capRows);
            int rings = capRows * 2;
            Begin(rings, radial);
            int j = 0;
            for (int k = capRows; k >= 1; k--)
            {
                float a = (k - 1) * Mathf.PI * 0.5f / capRows;       // 0 at the equator
                float rr = r0 * Mathf.Cos(a);
                SetRing(j++, radial, p0 - axis * (r0 * Mathf.Sin(a)), side, front, rr, rr * flatten, rr * flatten);
            }
            for (int k = 1; k <= capRows; k++)
            {
                float a = (k - 1) * Mathf.PI * 0.5f / capRows;
                float rr = r1 * Mathf.Cos(a);
                SetRing(j++, radial, p1 + axis * (r1 * Mathf.Sin(a)), side, front, rr, rr * flatten, rr * flatten);
            }
            Grid(rings, radial, CapKind.Apex, p0 - axis * r0, CapKind.Apex, p1 + axis * r1);
        }

        /// <summary>Surface of revolution around local +y from (height, radius) pairs listed bottom-up.</summary>
        public void Lathe(Vector2[] heightRadius, int count, int radial, CapKind bottom, CapKind top, float bottomDome = 0f, float topDome = 0f, int subdivisions = 1)
        {
            scratchProfile.Clear();
            for (int i = 0; i < count; i++) scratchProfile.Add(heightRadius[i].x, heightRadius[i].y, heightRadius[i].y);
            Loft(scratchProfile, radial, subdivisions, bottom, top, bottomDome, topDome);
        }

        /// <summary>
        /// Sweeps an elliptic cross-section along a path (ponytails, straps, collars, brims). <paramref name="radii"/>
        /// holds (width, thickness) per path point; width lies along cross(up, tangent). <paramref name="leanDegrees"/>
        /// rolls the section around the path.
        /// </summary>
        public void Tube(Vector3[] path, Vector2[] radii, int count, Vector3 up, int radial, CapKind start, CapKind end,
            float power = 2f, float leanDegrees = 0f, float capLength = -1f)
        {
            Begin(count, radial);
            Vector3 prevSide = Vector3.right;
            float lean = leanDegrees * Mathf.Deg2Rad, cl = Mathf.Cos(lean), sl = Mathf.Sin(lean);
            Vector3 firstTangent = Vector3.up, lastTangent = Vector3.up;
            for (int j = 0; j < count; j++)
            {
                Vector3 tangent = path[Mathf.Min(j + 1, count - 1)] - path[Mathf.Max(j - 1, 0)];
                tangent = tangent.sqrMagnitude > 1e-12f ? tangent.normalized : Vector3.up;
                Vector3 side = Vector3.Cross(up, tangent);
                if (side.sqrMagnitude < 1e-6f) side = prevSide; else side.Normalize();
                prevSide = side;
                Vector3 thick = Vector3.Cross(tangent, side).normalized;
                Vector3 s2 = side * cl + thick * sl, t2 = thick * cl - side * sl;
                SetRing(j, radial, path[j], s2, t2, radii[j].x, radii[j].y, radii[j].y, power);
                if (j == 0) firstTangent = tangent;
                lastTangent = tangent;
            }
            float c0 = capLength >= 0f ? capLength : Mathf.Min(radii[0].x, radii[0].y);
            float c1 = capLength >= 0f ? capLength : Mathf.Min(radii[count - 1].x, radii[count - 1].y);
            Grid(count, radial, start, path[0] - firstTangent * c0, end, path[count - 1] + lastTangent * c1);
        }

        // ------------------------------------------------------------------ surface details (decals with real geometry)

        int DecalVertex(SurfaceFn surface, float x, float y, float lift, float shadeValue)
        {
            const float e = 0.002f;
            Vector3 p = matrix.MultiplyPoint3x4(surface(x, y));
            Vector3 px = matrix.MultiplyPoint3x4(surface(x + e, y));
            Vector3 py = matrix.MultiplyPoint3x4(surface(x, y + e));
            Vector3 qx = matrix.MultiplyPoint3x4(surface(x - e, y));
            Vector3 qy = matrix.MultiplyPoint3x4(surface(x, y - e));
            Vector3 hint = matrix.MultiplyVector(decalOut);
            Vector3 normal = Vector3.Cross(px - qx, py - qy);
            if (normal.sqrMagnitude < 1e-16f) normal = hint;
            normal.Normalize();
            if (Vector3.Dot(normal, hint) < 0f) normal = -normal;
            // Keep details from turning edge-on where the surface curls away (rim of a face or chest).
            normal = (normal + hint.normalized * 0.35f).normalized;
            return AddVertexFlatShade(p + normal * lift, normal, shadeValue);
        }

        void DecalTri(int a, int b, int c)
        {
            Vector3 fn = Vector3.Cross(Vertices[b] - Vertices[a], Vertices[c] - Vertices[a]);
            if (Vector3.Dot(fn, Normals[a] + Normals[b] + Normals[c]) >= 0f) Tri(a, b, c); else Tri(a, c, b);
        }

        /// <summary>
        /// Ellipse lying on a surface. <paramref name="bulge"/> raises its centre (lens shape); with two or more rings the
        /// shade can fade from the centre to the rim (soft blush, iris depth).
        /// </summary>
        public void DecalEllipse(SurfaceFn surface, float cx, float cy, float rx, float ry, float rotDegrees, float lift, float bulge,
            int segments, int rings = 1, float centerShade = -1f, float rimShade = -1f)
        {
            if (centerShade < 0f) centerShade = shade;
            if (rimShade < 0f) rimShade = centerShade;
            float rot = rotDegrees * Mathf.Deg2Rad, cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            rings = Mathf.Max(1, rings);
            int center = DecalVertex(surface, cx, cy, lift + bulge, centerShade);
            int prev = -1;
            for (int k = 1; k <= rings; k++)
            {
                float f = k / (float)rings;
                int first = Vertices.Count;
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    float ex = Mathf.Cos(a) * rx * f, ey = Mathf.Sin(a) * ry * f;
                    DecalVertex(surface, cx + ex * cr - ey * sr, cy + ex * sr + ey * cr, lift + bulge * (1f - f * f), Mathf.Lerp(centerShade, rimShade, f));
                }
                for (int i = 0; i < segments; i++)
                {
                    int a = first + i, b = first + (i + 1) % segments;
                    if (k == 1) DecalTri(center, a, b);
                    else { int c = prev + i, d = prev + (i + 1) % segments; DecalTri(c, a, b); DecalTri(c, b, d); }
                }
                prev = first;
            }
        }

        /// <summary>Convex outline filled as a fan around its centroid (eyelids, open mouths, collars, lapels).</summary>
        public void DecalPoly(SurfaceFn surface, Vector2[] outline, int count, float lift, float bulge = 0f)
        {
            Vector2 c = Vector2.zero;
            for (int i = 0; i < count; i++) c += outline[i];
            c /= count;
            int center = DecalVertex(surface, c.x, c.y, lift + bulge, shade);
            int mid = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 m = (outline[i] + c) * 0.5f;
                DecalVertex(surface, m.x, m.y, lift + bulge * 0.75f, shade);
            }
            int rim = Vertices.Count;
            for (int i = 0; i < count; i++) DecalVertex(surface, outline[i].x, outline[i].y, lift, shade);
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                DecalTri(center, mid + i, mid + j);
                DecalTri(mid + i, rim + i, rim + j);
                DecalTri(mid + i, rim + j, mid + j);
            }
        }

        /// <summary>Band following a polyline with a width that goes from <paramref name="w0"/> through <paramref name="wMid"/> to <paramref name="w1"/> (brows, lips, lashes, seams).</summary>
        public void DecalStroke(SurfaceFn surface, Vector2[] points, int count, float w0, float wMid, float w1, float lift)
        {
            int first = Vertices.Count;
            for (int i = 0; i < count; i++)
            {
                Vector2 dir = points[Mathf.Min(i + 1, count - 1)] - points[Mathf.Max(i - 1, 0)];
                dir = dir.sqrMagnitude > 1e-12f ? dir.normalized : Vector2.right;
                var side = new Vector2(-dir.y, dir.x);
                float t = count > 1 ? i / (float)(count - 1) : 0f;
                float w = t < 0.5f ? Mathf.Lerp(w0, wMid, t * 2f) : Mathf.Lerp(wMid, w1, t * 2f - 1f);
                Vector2 a = points[i] + side * (w * 0.5f), b = points[i] - side * (w * 0.5f);
                DecalVertex(surface, a.x, a.y, lift, shade);
                DecalVertex(surface, b.x, b.y, lift, shade);
            }
            for (int i = 0; i < count - 1; i++)
            {
                int a = first + i * 2, b = a + 1, c = a + 2, d = a + 3;
                DecalTri(a, c, b);
                DecalTri(b, c, d);
            }
        }

        /// <summary>Band between two polylines with the same number of points (eyelids, lips, beards). <paramref name="rows"/> subdivides it across.</summary>
        public void DecalStrip(SurfaceFn surface, Vector2[] a, Vector2[] b, int count, float lift, int rows = 2)
        {
            DecalStrip(surface, a, b, count, lift, rows, shade, shade);
        }

        /// <summary>The same band with its shade running from <paramref name="shadeA"/> on the first polyline to <paramref name="shadeB"/> on the second.</summary>
        public void DecalStrip(SurfaceFn surface, Vector2[] a, Vector2[] b, int count, float lift, int rows, float shadeA, float shadeB)
        {
            rows = Mathf.Max(1, rows);
            int first = Vertices.Count, stride = rows + 1;
            for (int i = 0; i < count; i++)
                for (int k = 0; k <= rows; k++)
                {
                    float t = k / (float)rows;
                    Vector2 q = Vector2.LerpUnclamped(a[i], b[i], t);
                    DecalVertex(surface, q.x, q.y, lift, Mathf.Lerp(shadeA, shadeB, t));
                }
            for (int i = 0; i < count - 1; i++)
                for (int k = 0; k < rows; k++)
                {
                    int v0 = first + i * stride + k, v1 = v0 + 1, v2 = v0 + stride, v3 = v2 + 1;
                    DecalTri(v0, v2, v1);
                    DecalTri(v1, v2, v3);
                }
        }

        /// <summary>Straight segment drawn as a stroke.</summary>
        public void DecalLine(SurfaceFn surface, Vector2 from, Vector2 to, float width, float lift, int segments = 2)
        {
            segments = Mathf.Clamp(segments, 1, LineScratch.Length - 1);
            for (int i = 0; i <= segments; i++) LineScratch[i] = Vector2.Lerp(from, to, i / (float)segments);
            DecalStroke(surface, LineScratch, segments + 1, width, width, width, lift);
        }

        static readonly Vector2[] LineScratch = new Vector2[9];

        // ------------------------------------------------------------------ output

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(Vertices);
            m.SetNormals(Normals);
            m.SetUVs(0, Uvs);
            m.SetTriangles(Triangles, 0);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ skinning

        static BoneWeight Two(int a, int b, float wb)
        {
            wb = Mathf.Clamp01(wb);
            var w = new BoneWeight();
            if (wb <= 0.0005f) { w.boneIndex0 = a; w.weight0 = 1f; }
            else if (wb >= 0.9995f) { w.boneIndex0 = b; w.weight0 = 1f; }
            else if (wb > 0.5f) { w.boneIndex0 = b; w.weight0 = wb; w.boneIndex1 = a; w.weight1 = 1f - wb; }
            else { w.boneIndex0 = a; w.weight0 = 1f - wb; w.boneIndex1 = b; w.weight1 = wb; }
            return w;
        }

        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>Everything added since the last Bind call follows one bone rigidly.</summary>
        public void BindRigid(int bone)
        {
            var w = new BoneWeight { boneIndex0 = bone, weight0 = 1f };
            for (int i = Weights.Count; i < Vertices.Count; i++) Weights.Add(w);
        }

        /// <summary>
        /// Everything added since the last Bind call bends at a joint: vertices above <paramref name="jointY"/> follow
        /// <paramref name="upper"/>, those below follow <paramref name="lower"/>, blended over ±<paramref name="half"/> metres.
        /// </summary>
        public void BindJoint(int upper, int lower, float jointY, float half)
        {
            for (int i = Weights.Count; i < Vertices.Count; i++)
                Weights.Add(Two(upper, lower, Smooth((jointY + half - Vertices[i].y) / (2f * half))));
        }

        /// <summary>
        /// Everything added since the last Bind call spans two joints: <paramref name="upper"/> above
        /// <paramref name="upperY"/>, <paramref name="middle"/> between the joints and <paramref name="lower"/> below
        /// <paramref name="lowerY"/>, each blended over ± its half width.
        /// </summary>
        public void BindChain(int upper, int middle, int lower, float upperY, float upperHalf, float lowerY, float lowerHalf)
        {
            for (int i = Weights.Count; i < Vertices.Count; i++)
            {
                float y = Vertices[i].y;
                Weights.Add(y > lowerY + lowerHalf
                    ? Two(upper, middle, Smooth((upperY + upperHalf - y) / (2f * upperHalf)))
                    : Two(middle, lower, Smooth((lowerY + lowerHalf - y) / (2f * lowerHalf))));
            }
        }

        /// <summary>
        /// Skirt: follows the hips at <paramref name="topY"/> and, towards <paramref name="hemY"/>, increasingly the
        /// thigh on its side (up to <paramref name="legShare"/>), so it swings with the legs and bends when sitting.
        /// Above the hips it bends with the waist like the rest of the trunk.
        /// </summary>
        public void BindSkirt(int hips, int thighL, int thighR, int spine, float topY, float hemY, float legShare, float waistY, float half)
        {
            for (int i = Weights.Count; i < Vertices.Count; i++)
            {
                Vector3 p = Vertices[i];
                if (p.y >= topY) { Weights.Add(Two(spine, hips, Smooth((waistY + half - p.y) / (2f * half)))); continue; }
                float leg = legShare * Smooth((topY - p.y) / Mathf.Max(0.01f, topY - hemY));
                float right = Smooth(p.x / 0.16f + 0.5f);
                float wr = leg * right, wl = leg * (1f - right), wh = 1f - leg;
                // Sorted by weight, as Unity expects.
                int b0 = hips, b1 = thighR, b2 = thighL; float w0 = wh, w1 = wr, w2 = wl;
                if (w1 < w2) { int tb = b1; b1 = b2; b2 = tb; float tw = w1; w1 = w2; w2 = tw; }
                if (w0 < w1) { int tb = b0; b0 = b1; b1 = tb; float tw = w0; w0 = w1; w1 = tw; }
                if (w1 < w2) { int tb = b1; b1 = b2; b2 = tb; float tw = w1; w1 = w2; w2 = tw; }
                Weights.Add(new BoneWeight { boneIndex0 = b0, weight0 = w0, boneIndex1 = b1, weight1 = w1, boneIndex2 = b2, weight2 = w2 });
            }
        }

        /// <summary>Skinned mesh: vertices are in the bind pose; unbound vertices follow bone 0.</summary>
        public Mesh ToSkinnedMesh(string name, Matrix4x4[] bindposes)
        {
            BindRigid(0);
            var m = ToMesh(name);
            m.boneWeights = Weights.ToArray();
            m.bindposes = bindposes;
            return m;
        }
    }
}
