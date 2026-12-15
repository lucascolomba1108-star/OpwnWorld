using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>What the face shows on top of the mood: eyes open or shut, and the mouth shape used while talking or eating.</summary>
    public enum MouthShape { Mood, SmallOpen, WideOpen }

    /// <summary>
    /// Builds the head (skull with jaw and cheeks, ears, nose, hair, facial hair, glasses, cap, earrings) and the face
    /// (eyes with whites, iris, pupil, highlight and lids, brows, mouth, blush). The face is a separate small mesh that
    /// is swapped to change expression or blink; its features are real geometry laid on the skull's surface, so they
    /// stay crisp at any zoom.
    /// </summary>
    public static class CharHeadMeshes
    {
        static readonly MeshBuilder B = new MeshBuilder();
        static readonly LoftProfile Skull = new LoftProfile(), Q = new LoftProfile();
        static readonly Vector3[] Path = new Vector3[24];
        static readonly Vector2[] Radii = new Vector2[24];
        static readonly Vector2[] Pts = new Vector2[32], Pts2 = new Vector2[32];

        const int PartHead = 20, PartFace = 21;
        const int SkullKeys = 8;

        /// <summary>Skull centre in head-joint space.</summary>
        public static Vector3 SkullCenter(BodySpec b)
        {
            return new Vector3(0f, b.neckLen * 0.65f + b.headH * 0.5f - 0.012f, 0.014f * b.headH / 0.33f);
        }

        /// <summary>Fills the skull profile (centred on the skull): an egg with fuller cheeks, a tapered jaw and a rounder back.</summary>
        public static void SkullProfile(BodySpec b, LoftProfile p)
        {
            float ry = b.headH * 0.5f;
            p.Clear();
            for (int k = 1; k <= SkullKeys; k++)
            {
                float phi = Mathf.PI * k / (SkullKeys + 1);
                float yy = -Mathf.Cos(phi), r = Mathf.Sin(phi), low = Mathf.Max(0f, -yy);
                float rx = b.headRx * (low > 0f ? Mathf.Pow(r, b.cheek) : r) * (1f - b.jawTaper * Mathf.Pow(low, 1.6f));
                float rf = b.headRzF * (low > 0f ? Mathf.Pow(r, 0.62f) : r) * (1f - 0.04f * low);
                float rb = b.headRzB * (low > 0f ? r * (1f - 0.2f * low * low) : Mathf.Pow(r, 0.95f));
                p.Add(yy * ry, rx, rf, rb, 2.3f);
            }
        }

        // Face layout, relative to the skull centre.
        struct FaceLayout
        {
            public float hs, ry, ex, ey, erx, ery, browY, noseY, mouthY, mouthW, cheekX, cheekY, earY;

            public static FaceLayout For(CharacterSpec s)
            {
                var b = s.body;
                bool kid = s.stage <= AgeStage.PreTeen, female = s.gender == Gender.Female;
                FaceLayout f;
                f.hs = b.headH / 0.33f;
                f.ry = b.headH * 0.5f;
                float eyeScale = kid ? 1.14f : s.stage == AgeStage.Teen ? 1.06f : female ? 1.04f : 0.96f;
                if (s.stage == AgeStage.Elder) eyeScale *= 0.94f;
                f.ey = (kid ? -0.19f : -0.11f) * f.ry;
                f.ex = b.headRx * 0.385f;
                f.erx = b.headRx * 0.195f * eyeScale;
                f.ery = f.erx * 1.28f;
                f.browY = f.ey + f.ery + 0.017f * f.hs;
                f.noseY = f.ey - f.ery - 0.02f * f.hs;
                f.mouthY = (kid ? -0.64f : -0.62f) * f.ry;
                f.mouthW = b.headRx * (kid ? 0.24f : 0.27f);
                f.cheekX = b.headRx * 0.6f;
                f.cheekY = f.mouthY + 0.035f * f.hs;
                f.earY = f.ey - 0.012f * f.hs;
                return f;
            }
        }

        // ------------------------------------------------------------------ hair shells

        struct HairShape
        {
            public float front, temple, ear, back;             // hairline heights (fraction of the skull's half height)
            public float thFront, thSide, thBack, thTop;       // thickness of the shell
            public float bump, bumpAz, bumpUp;                 // curls / clumps
            public float asym, partAz, fringeSweep;            // side part
            public float topCut;                               // below 1: the crown is bare above this height (horseshoe)

            public float Hairline(float az)
            {
                float a = Mathf.Abs(Mathf.DeltaAngle(0f, az * Mathf.Rad2Deg));
                float h;
                if (a < 50f) h = Mathf.Lerp(front, temple, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(28f, 50f, a)));
                else if (a < 84f) h = Mathf.Lerp(temple, ear, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(50f, 84f, a)));
                else if (a < 118f) h = ear;
                else h = Mathf.Lerp(ear, back, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(118f, 160f, a)));
                if (fringeSweep != 0f && a < 60f) h -= fringeSweep * Mathf.Sin(az) * (1f - a / 60f) * 0.5f + Mathf.Abs(fringeSweep) * 0.25f * (1f - a / 60f);
                return h;
            }

            public float Thickness(float az, float up)
            {
                float a = Mathf.Abs(Mathf.DeltaAngle(0f, az * Mathf.Rad2Deg));
                float baseTh = a < 90f ? Mathf.Lerp(thFront, thSide, a / 90f) : Mathf.Lerp(thSide, thBack, (a - 90f) / 90f);
                float th = Mathf.Lerp(baseTh, thTop, Mathf.SmoothStep(0f, 1f, up));
                th *= 0.5f + 0.5f * Mathf.SmoothStep(0f, 0.28f, up);            // rounded rim
                if (asym != 0f) th *= 1f + asym * Mathf.Sin(az) * Mathf.SmoothStep(0.1f, 0.6f, up);
                if (partAz != 0f)
                {
                    float d = Mathf.DeltaAngle(partAz, az * Mathf.Rad2Deg) / 16f;
                    th *= 1f - 0.55f * Mathf.Exp(-d * d) * Mathf.SmoothStep(0.25f, 0.6f, up);
                }
                if (bump > 0f) th += bump * (0.5f + 0.5f * Mathf.Sin(az * bumpAz + up * 5f)) * Mathf.Sin(Mathf.Clamp01(up * 1.1f) * Mathf.PI * bumpUp) * Mathf.SmoothStep(0f, 0.2f, up);
                return th;
            }
        }

        static Vector3 SkullPoint(float yy, float az, float ry)
        {
            return LoftProfile.PointOn(Skull.AtY(yy * ry), az);
        }

        static Vector3 Outward(Vector3 p, float ry)
        {
            var d = new Vector3(p.x, (p.y + ry * 0.15f) * 0.9f, p.z);
            return d.sqrMagnitude > 1e-10f ? d.normalized : Vector3.up;
        }

        /// <summary>Shell of hair hugging the skull from the hairline up to the crown.</summary>
        static void HairCap(ref HairShape h, float ry, int radial, int rows)
        {
            bool open = h.topCut < 0.999f;
            int rings = rows + 1;
            var pts = B.Begin(rings, radial);
            for (int i = 0; i < radial; i++)
            {
                float az = i * Mathf.PI * 2f / radial;
                float line = Mathf.Clamp(h.Hairline(az), -0.9f, 0.93f);
                // Ring 0 is the rim, sunk into the skull, so the edge of the shell reads as thickness.
                Vector3 rim = SkullPoint(line, az, ry);
                pts[i] = rim - Outward(rim, ry) * 0.004f;
                float phi0 = Mathf.Acos(-line), phi1 = Mathf.Acos(-(open ? h.topCut : 0.975f));
                for (int j = 1; j <= rows; j++)
                {
                    float up = (j - 1) / (float)(rows - 1);
                    float yy = -Mathf.Cos(Mathf.Lerp(phi0, phi1, up));
                    Vector3 p = SkullPoint(yy, az, ry);
                    float th = Mathf.Max(0.003f, h.Thickness(az, up));
                    if (open && j == rows) th = -0.004f;
                    pts[j * radial + i] = p + Outward(p, ry) * th;
                }
            }
            if (open) B.Grid(rings, radial, CapKind.None, Vector3.zero, CapKind.None, Vector3.zero);
            else B.Grid(rings, radial, CapKind.None, Vector3.zero, CapKind.Apex, new Vector3(0f, ry + Mathf.Max(0.003f, h.Thickness(0f, 1f)), 0f));
        }

        /// <summary>
        /// Curtain of hair hanging around the back and sides of the head: a crescent cross-section lofted downwards.
        /// Angles are half-widths measured from the back of the head.
        /// </summary>
        static void HairCurtain(float ry, float yTop, float yBottom, int rings, int arc, float halfAngleTop, float halfAngleBottom,
            float thickness, float flare, float backShift, float curl, float strands)
        {
            int n = arc * 2;
            var pts = B.Begin(rings, n);
            float yRef = -0.12f * ry;
            for (int j = 0; j < rings; j++)
            {
                float t = j / (float)(rings - 1);
                float y = Mathf.Lerp(yTop, yBottom, t);
                float ha = Mathf.Lerp(halfAngleTop, halfAngleBottom, t) * Mathf.Deg2Rad;
                var ring = Skull.AtY(Mathf.Max(y, yRef));
                float scale = 1f + flare * t * t - curl * Mathf.SmoothStep(0.7f, 1f, t);
                float th = thickness * Mathf.Lerp(1f, 0.55f, Mathf.SmoothStep(0.6f, 1f, t));
                float below = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(yRef, yRef - 0.5f * ry, y));
                for (int i = 0; i < arc; i++)
                {
                    float az = Mathf.PI - ha + 2f * ha * i / (arc - 1);
                    Vector3 p = LoftProfile.PointOn(ring, az);
                    float len = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                    float dx = len > 1e-5f ? p.x / len : 0f, dz = len > 1e-5f ? p.z / len : -1f;
                    float edge = Mathf.Sin(Mathf.PI * i / (arc - 1));           // 0 at the tips of the crescent
                    float outer = len * scale + th * (0.35f + 0.65f * edge) + strands * Mathf.Sin(az * 11f) * edge;
                    float inner = Mathf.Lerp(len * scale - 0.008f, len * scale - th * 0.5f, below);
                    float zc = -backShift * t * t;
                    pts[j * n + i] = new Vector3(dx * outer, y, dz * outer + zc);
                    pts[j * n + (n - 1 - i)] = new Vector3(dx * inner, y, dz * inner + zc);
                }
            }
            B.Grid(rings, n, CapKind.Flat, Vector3.zero, CapKind.Flat, Vector3.zero);
        }

        static void HairTube(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float r0, float r1, int radial, float flat = 1f)
        {
            // Cubic Bezier strand with a tapering radius.
            const int n = 7;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1), u = 1f - t;
                Path[i] = a * (u * u * u) + b * (3f * u * u * t) + c * (3f * u * t * t) + d * (t * t * t);
                float r = Mathf.Lerp(r0, r1, t) * (0.75f + 0.25f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 1.4f)));
                Radii[i] = new Vector2(r, r * flat);
            }
            B.Tube(Path, Radii, n, Vector3.right, radial, CapKind.Apex, CapKind.Apex);
        }

        static void AddHair(CharacterSpec s, ref FaceLayout f)
        {
            var lod = s.lod;
            float ry = f.ry, hs = f.hs;
            int radial = lod.radHead, rows = lod.fine ? 7 : 4;
            var b = s.body;
            float rzB = b.headRzB, rx = b.headRx;
            float browLine = (f.browY + 0.012f * hs) / ry;         // hair never comes below this at the front
            var h = new HairShape { topCut = 1f, bumpAz = 7f, bumpUp = 2f };
            B.Paint(s.hairRow, 0.72f, 0.2f);
            B.Gradient(-ry, -0.08f, ry, 0.04f);
            switch (s.hair)
            {
                case HairKind.Bald:
                    // Only a band around the back and the sides.
                    h.front = 0.1f; h.temple = 0.1f; h.ear = 0.12f; h.back = -0.5f; h.topCut = 0.5f;
                    h.thFront = 0.0005f; h.thSide = 0.008f * hs; h.thBack = 0.01f * hs; h.thTop = 0.008f * hs;
                    HairCurtain(ry, 0.42f * ry, -0.5f * ry, lod.fine ? 5 : 3, lod.fine ? 10 : 5, 112f, 104f, 0.009f * hs, 0f, 0f, 0f, 0f);
                    return;
                case HairKind.Receding:
                    h.front = 0.86f; h.temple = 0.9f; h.ear = 0.14f; h.back = -0.5f;
                    h.thFront = 0.006f * hs; h.thSide = 0.011f * hs; h.thBack = 0.012f * hs; h.thTop = 0.008f * hs;
                    break;
                case HairKind.Buzz:
                    h.front = 0.62f; h.temple = 0.42f; h.ear = 0.14f; h.back = -0.48f;
                    h.thFront = h.thSide = h.thBack = 0.006f * hs; h.thTop = 0.008f * hs;
                    break;
                case HairKind.SidePart:
                    h.front = 0.60f; h.temple = 0.36f; h.ear = 0.12f; h.back = -0.5f;
                    h.thFront = 0.022f * hs; h.thSide = 0.012f * hs; h.thBack = 0.014f * hs; h.thTop = 0.026f * hs;
                    h.asym = 0.35f; h.partAz = -42f; h.fringeSweep = 0.14f;
                    break;
                case HairKind.Quiff:
                    h.front = 0.62f; h.temple = 0.4f; h.ear = 0.14f; h.back = -0.48f;
                    h.thFront = 0.04f * hs; h.thSide = 0.008f * hs; h.thBack = 0.01f * hs; h.thTop = 0.036f * hs;
                    h.bump = 0.008f * hs; h.bumpAz = 5f; h.bumpUp = 1f;
                    break;
                case HairKind.Curly:
                    h.front = 0.56f; h.temple = 0.34f; h.ear = 0.08f; h.back = -0.5f;
                    h.thFront = 0.026f * hs; h.thSide = 0.026f * hs; h.thBack = 0.028f * hs; h.thTop = 0.034f * hs;
                    h.bump = 0.014f * hs; h.bumpAz = 9f; h.bumpUp = 3f;
                    break;
                case HairKind.Afro:
                    h.front = 0.56f; h.temple = 0.3f; h.ear = 0.0f; h.back = -0.46f;
                    h.thFront = 0.05f * hs; h.thSide = 0.07f * hs; h.thBack = 0.075f * hs; h.thTop = 0.078f * hs;
                    h.bump = 0.012f * hs; h.bumpAz = 11f; h.bumpUp = 4f;
                    break;
                case HairKind.Bowl:
                    h.front = browLine + 0.06f; h.temple = browLine - 0.02f; h.ear = -0.02f; h.back = -0.36f;
                    h.thFront = 0.018f * hs; h.thSide = 0.022f * hs; h.thBack = 0.024f * hs; h.thTop = 0.026f * hs;
                    break;
                case HairKind.ShortPerm:
                    h.front = 0.58f; h.temple = 0.3f; h.ear = -0.06f; h.back = -0.5f;
                    h.thFront = 0.03f * hs; h.thSide = 0.036f * hs; h.thBack = 0.038f * hs; h.thTop = 0.04f * hs;
                    h.bump = 0.012f * hs; h.bumpAz = 8f; h.bumpUp = 3f;
                    break;
                case HairKind.Bob:
                    h.front = 0.52f; h.temple = 0.2f; h.ear = -0.1f; h.back = -0.3f;
                    h.thFront = 0.022f * hs; h.thSide = 0.024f * hs; h.thBack = 0.024f * hs; h.thTop = 0.028f * hs;
                    h.asym = 0.2f; h.partAz = -30f; h.fringeSweep = 0.16f;
                    break;
                case HairKind.Long:
                    h.front = 0.56f; h.temple = 0.24f; h.ear = -0.05f; h.back = -0.3f;
                    h.thFront = 0.02f * hs; h.thSide = 0.022f * hs; h.thBack = 0.024f * hs; h.thTop = 0.026f * hs;
                    h.partAz = 0.01f; h.fringeSweep = 0f;
                    break;
                case HairKind.Braids:
                    h.front = 0.56f; h.temple = 0.3f; h.ear = 0.05f; h.back = -0.46f;
                    h.thFront = 0.016f * hs; h.thSide = 0.016f * hs; h.thBack = 0.018f * hs; h.thTop = 0.02f * hs;
                    h.partAz = 0.01f;
                    break;
                default:
                    // Ponytail, bun, pigtails: hair pulled tight against the head.
                    h.front = 0.6f; h.temple = 0.36f; h.ear = 0.1f; h.back = -0.46f;
                    h.thFront = 0.014f * hs; h.thSide = 0.012f * hs; h.thBack = 0.014f * hs; h.thTop = 0.016f * hs;
                    break;
            }
            // Keep the fringe above the brows so the eyes stay visible from the high camera.
            h.front = Mathf.Max(h.front, browLine + 0.05f + Mathf.Abs(h.fringeSweep) * 0.75f);
            h.thFront = Mathf.Min(h.thFront, 0.045f * hs);
            if (!lod.fine) { h.bump = 0f; h.partAz = 0f; }
            if (s.cap) { h.thTop = Mathf.Min(h.thTop, 0.02f * hs); h.thFront = Mathf.Min(h.thFront, 0.02f * hs); h.bump = 0f; }
            HairCap(ref h, ry, radial, rows);

            int arc = lod.fine ? 10 : 5, crings = lod.fine ? 6 : 3;
            int tube = lod.fine ? 7 : 4;
            float sc = b.height / 1.8f;
            switch (s.hair)
            {
                case HairKind.Bob:
                    HairCurtain(ry, 0.3f * ry, -0.92f * ry, crings, arc, 116f, 108f, 0.03f * hs, 0.06f, 0.0f, 0.14f, lod.fine ? 0.0025f : 0f);
                    break;
                case HairKind.Long:
                {
                    float bottom = -ry - b.neckLen - (s.stage <= AgeStage.PreTeen ? 0.09f : 0.15f) * sc;
                    HairCurtain(ry, 0.3f * ry, bottom, crings + 1, arc, 118f, 78f, 0.028f * hs, 0.04f, 0.035f * hs, 0.05f, lod.fine ? 0.003f : 0f);
                    break;
                }
                case HairKind.Ponytail:
                {
                    Vector3 root = new Vector3(0f, 0.42f * ry, -rzB * 0.9f);
                    float len = (s.gender == Gender.Male ? 0.12f : 0.2f) * hs;
                    B.Paint(s.tieHairRow, 0.75f, 0.14f);
                    B.Ellipsoid(root + new Vector3(0f, 0f, -0.012f * hs), new Vector3(0.022f, 0.022f, 0.014f) * hs, tube, 4);
                    B.Paint(s.hairRow, 0.72f, 0.2f);
                    HairTube(root, root + new Vector3(0f, 0.03f * hs, -0.07f * hs), root + new Vector3(0f, -len * 0.5f, -0.1f * hs),
                        root + new Vector3(0f, -len, -0.06f * hs), 0.03f * hs, 0.016f * hs, tube + 1, 0.8f);
                    break;
                }
                case HairKind.Bun:
                {
                    bool elder = s.stage == AgeStage.Elder;
                    Vector3 c = elder ? new Vector3(0f, 0.2f * ry, -rzB * 1.02f) : new Vector3(0f, 0.86f * ry, -rzB * 0.55f);
                    B.Ellipsoid(c, new Vector3(0.05f, 0.046f, 0.05f) * hs, lod.fine ? 10 : 6, lod.fine ? 7 : 4);
                    B.Paint(s.tieHairRow, 0.75f, 0.14f);
                    B.Ellipsoid(Vector3.Lerp(c, new Vector3(0f, 0.3f * ry, -rzB * 0.4f), 0.42f), new Vector3(0.03f, 0.014f, 0.03f) * hs, tube, 4);
                    break;
                }
                case HairKind.Pigtails:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Vector3 root = new Vector3(side * rx * 0.93f, 0.3f * ry, -rzB * 0.3f);
                        B.Paint(s.tieHairRow, 0.75f, 0.14f);
                        B.Ellipsoid(root + new Vector3(side * 0.012f * hs, 0f, 0f), new Vector3(0.014f, 0.02f, 0.02f) * hs, tube, 4);
                        B.Paint(s.hairRow, 0.72f, 0.2f);
                        HairTube(root, root + new Vector3(side * 0.07f * hs, 0.02f * hs, -0.01f * hs), root + new Vector3(side * 0.1f * hs, -0.06f * hs, -0.01f * hs),
                            root + new Vector3(side * 0.085f * hs, -0.13f * hs, 0f), 0.03f * hs, 0.014f * hs, tube);
                    }
                    break;
                case HairKind.Braids:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Each braid is a chain of plump segments falling in front of the shoulder.
                        int beads = lod.fine ? 6 : 3;
                        float length = (s.stage <= AgeStage.PreTeen ? 0.2f : 0.3f) * hs;
                        Vector3 root = new Vector3(side * rx * 0.86f, -0.28f * ry, -rzB * 0.18f);
                        for (int i = 0; i < beads; i++)
                        {
                            float t = i / (float)(beads - 1);
                            Vector3 c = root + new Vector3(side * 0.014f * hs * Mathf.Sin(t * Mathf.PI), -length * t, 0.05f * hs * Mathf.SmoothStep(0f, 1f, t));
                            float r = Mathf.Lerp(0.024f, 0.015f, t) * hs;
                            B.Ellipsoid(c, new Vector3(r, length / beads * 0.72f, r), tube, 4);
                        }
                        B.Paint(s.tieHairRow, 0.75f, 0.14f);
                        B.Ellipsoid(root + new Vector3(0f, -length - 0.012f * hs, 0.05f * hs), new Vector3(0.013f, 0.012f, 0.013f) * hs, tube, 4);
                        B.Paint(s.hairRow, 0.72f, 0.2f);
                    }
                    break;
                case HairKind.Quiff:
                    if (lod.fine && !s.cap)
                        HairTube(new Vector3(-0.03f * hs, 0.72f * ry, 0.6f * b.headRzF), new Vector3(0f, 1.12f * ry, 0.74f * b.headRzF),
                            new Vector3(0.03f * hs, 1.2f * ry, 0.3f * b.headRzF), new Vector3(0.02f * hs, 1.02f * ry, -0.1f * b.headRzF), 0.05f * hs, 0.03f * hs, tube + 1, 0.7f);
                    break;
            }
        }

        // ------------------------------------------------------------------ head

        static MeshKey HeadKey(int part, CharacterSpec s)
        {
            return MeshKey.Begin(part).Add(s.lod.level).Add((int)s.stage).Add((int)s.gender).Add(s.build).Add(s.skinRow).Add(s.hairRow).Add(s.browRow).Add(s.hairBand);
        }

        public static Mesh Head(CharacterSpec s, out long key)
        {
            key = HeadKey(PartHead, s).Add((int)s.hair).Add((int)s.facialHair).Add(s.glasses).Add(s.glasses ? s.glassesRow : 0).Add(s.cap).Add(s.cap ? s.capRow : 0)
                .Add(s.earrings).Add(s.freckles).Add(s.tieHairRow).Add(s.metalRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            var f = FaceLayout.For(s);
            float hs = f.hs, ry = f.ry;
            bool female = s.gender == Gender.Female, kid = s.stage <= AgeStage.PreTeen;
            B.Clear();
            B.SetBand(s.hairRow, s.hairBand, 0.05f, 0.33f);
            SkullProfile(b, Skull);
            B.Push(SkullCenter(b));

            // Skull.
            B.Paint(s.skinRow, 0.75f, 0.09f);
            B.Gradient(-ry, -0.05f, -ry * 0.4f, 0f);
            B.Loft(Skull, lod.radHead, lod.sub, CapKind.Apex, CapKind.Apex, ry * 0.055f, ry * 0.06f);

            // Ears.
            float earX = Skull.AtY(f.earY).rx * 0.97f;
            for (int side = -1; side <= 1; side += 2)
            {
                B.Paint(s.skinRow, 0.72f, 0.06f);
                B.Push(new Vector3(side * earX, f.earY, -0.014f * hs), new Vector3(0f, side * 24f, side * -8f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.013f, 0.036f, 0.023f) * hs, lod.fine ? 8 : 5, lod.fine ? 6 : 3);
                if (lod.fine)
                {
                    B.Paint(s.skinRow, 0.5f, 0f);
                    B.Ellipsoid(new Vector3(side * 0.009f * hs, 0.002f * hs, 0.003f * hs), new Vector3(0.006f, 0.022f, 0.012f) * hs, 6, 4);
                }
                B.Pop();
                if (s.earrings)
                {
                    B.Paint(s.metalRow, 0.82f, 0.12f);
                    B.Ellipsoid(new Vector3(side * (earX + 0.006f * hs), f.earY - 0.04f * hs, -0.012f * hs), new Vector3(0.0085f, 0.0085f, 0.0085f) * hs, 6, 4);
                }
            }

            // Nose.
            {
                Vector3 n = Skull.Front(0f, f.noseY);
                float size = kid ? 0.82f : female ? 0.9f : 1.08f;
                if (s.stage == AgeStage.Elder) size *= 1.1f;
                B.Paint(s.skinRow, 0.73f, 0.14f);
                B.Push(n + new Vector3(0f, 0.004f * hs, 0.001f), new Vector3(-12f, 0f, 0f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.017f, 0.021f, 0.019f) * (hs * size), lod.fine ? 8 : 5, lod.fine ? 6 : 3);
                B.Pop();
            }

            SurfaceFn front = Skull.Front;
            B.DecalFacing(Vector3.forward);
            if (lod.fine)
            {
                if (s.freckles)
                {
                    B.Paint(s.skinRow, 0.5f, 0f);
                    for (int side = -1; side <= 1; side += 2)
                        for (int i = 0; i < 3; i++)
                            B.DecalEllipse(front, side * (f.cheekX - 0.02f * hs + i * 0.013f * hs), f.cheekY + 0.012f * hs + (i % 2) * 0.008f * hs, 0.003f * hs, 0.003f * hs, 0f, 0.0018f, 0f, 5);
                }
                if (s.stage >= AgeStage.MiddleAged)
                {
                    // Age lines: nasolabial folds, and a forehead line for elders.
                    B.Paint(s.skinRow, s.stage == AgeStage.Elder ? 0.5f : 0.6f, 0f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Pts[0] = new Vector2(side * 0.024f * hs, f.noseY + 0.004f * hs);
                        Pts[1] = new Vector2(side * 0.037f * hs, (f.noseY + f.mouthY) * 0.5f);
                        Pts[2] = new Vector2(side * (f.mouthW + 0.012f * hs), f.mouthY + 0.004f * hs);
                        B.DecalStroke(front, Pts, 3, 0.002f * hs, 0.0034f * hs, 0.002f * hs, 0.0016f);
                    }
                    if (s.stage == AgeStage.Elder)
                    {
                        for (int k = 0; k < 2; k++)
                        {
                            float y = f.browY + (0.03f + k * 0.022f) * hs;
                            for (int i = 0; i < 5; i++) Pts[i] = new Vector2((i - 2) * 0.02f * hs, y + 0.003f * hs * Mathf.Cos((i - 2) * 0.8f));
                            B.DecalStroke(front, Pts, 5, 0.0015f * hs, 0.003f * hs, 0.0015f * hs, 0.0016f);
                        }
                    }
                }
            }

            // Facial hair.
            if (s.facialHair != FacialHair.None)
            {
                bool stubble = s.facialHair == FacialHair.Stubble;
                int row = stubble ? CharPalette.Blend(s.skin, Color.Lerp(s.skin, s.hairColor, 0.55f)) : s.browRow;
                float shade = stubble ? 0.55f : 0.74f;
                if (s.facialHair == FacialHair.Beard || stubble)
                {
                    // Band along the jaw from ear to ear.
                    const int n = 11;
                    for (int i = 0; i < n; i++)
                    {
                        float t = (i - (n - 1) * 0.5f) / ((n - 1) * 0.5f), at = Mathf.Abs(t);
                        float y = Mathf.Lerp(-0.9f * ry, f.ey - 0.03f * hs, Mathf.Pow(at, 1.7f));
                        float x = Mathf.Sign(t) * Skull.AtY(y).rx * 0.9f * Mathf.Pow(at, 0.75f);
                        float halfW = Mathf.Lerp(0.034f, 0.016f, at) * hs;
                        Vector2 inward = new Vector2(-Mathf.Sign(t) * at, 1f - at).normalized;
                        Pts[i] = new Vector2(x, y) - inward * halfW * 0.15f;
                        Pts2[i] = new Vector2(x, y) + inward * halfW * 1.6f;
                    }
                    B.Paint(row, shade, 0f);
                    B.DecalStrip(front, Pts, Pts2, n, stubble ? 0.0017f : 0.004f);
                }
                if (s.facialHair == FacialHair.Goatee || s.facialHair == FacialHair.Beard)
                {
                    B.Paint(row, shade, 0f);
                    B.DecalEllipse(front, 0f, f.mouthY - 0.034f * hs, 0.03f * hs, 0.024f * hs, 0f, 0.004f, 0.004f * hs, 10, 2);
                }
                {
                    // Moustache: two tapering strokes under the nose.
                    float lift = stubble ? 0.0017f : 0.0042f;
                    float thick = stubble ? 0.9f : s.facialHair == FacialHair.Moustache ? 1.25f : 1f;
                    B.Paint(row, shade, 0f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Pts[0] = new Vector2(side * -0.002f * hs, f.mouthY + 0.021f * hs);
                        Pts[1] = new Vector2(side * f.mouthW * 0.55f, f.mouthY + 0.017f * hs);
                        Pts[2] = new Vector2(side * (f.mouthW * 1.12f), f.mouthY + 0.004f * hs);
                        B.DecalStroke(front, Pts, 3, 0.012f * hs * thick, 0.011f * hs * thick, 0.004f * hs, lift);
                    }
                }
            }

            AddHair(s, ref f);

            if (s.cap)
            {
                // Baseball cap worn backwards (a forward brim would hide the eyes from the game's camera).
                var c = new HairShape { topCut = 1f, front = 0.5f, temple = 0.46f, ear = 0.4f, back = 0.2f };
                float capTh = 0.034f * hs;
                c.thFront = c.thSide = c.thBack = capTh; c.thTop = capTh;
                B.Paint(s.capRow, 0.75f, 0.16f);
                HairCap(ref c, ry, lod.radHead, lod.fine ? 5 : 3);
                B.Push(new Vector3(0f, 0.2f * ry, -(b.headRzB * 0.95f + 0.05f * hs)), new Vector3(14f, 0f, 0f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.085f, 0.007f, 0.07f) * hs, lod.fine ? 12 : 6, lod.fine ? 4 : 2);
                B.Pop();
                if (lod.fine) B.Ellipsoid(new Vector3(0f, ry + capTh, 0f), new Vector3(0.012f, 0.006f, 0.012f) * hs, 6, 4);
            }

            if (s.glasses)
            {
                float gz = Skull.Front(f.ex, f.ey).z + 0.013f * hs;
                float grx = f.erx * 1.38f, gry = f.ery * 1.12f, wire = 0.0036f * hs;
                int seg = lod.fine ? 12 : 7;
                B.Paint(s.glassesRow, 0.7f, 0.1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i * Mathf.PI * 2f / seg;
                        Path[i] = new Vector3(side * f.ex + Mathf.Cos(a) * grx, f.ey + Mathf.Sin(a) * gry, gz);
                        Radii[i] = new Vector2(wire, wire);
                    }
                    B.Tube(Path, Radii, seg + 1, Vector3.forward, lod.fine ? 5 : 3, CapKind.None, CapKind.None);
                    // Temple arm back to the ear.
                    Path[0] = new Vector3(side * (f.ex + grx), f.ey + 0.004f * hs, gz);
                    Path[1] = new Vector3(side * (earX + 0.004f * hs), f.ey + 0.006f * hs, gz * 0.35f);
                    Path[2] = new Vector3(side * (earX + 0.006f * hs), f.earY + 0.02f * hs, -0.012f * hs);
                    for (int i = 0; i < 3; i++) Radii[i] = new Vector2(wire * 0.9f, wire * 0.9f);
                    B.Tube(Path, Radii, 3, Vector3.up, lod.fine ? 4 : 3, CapKind.Flat, CapKind.Flat);
                }
                Path[0] = new Vector3(-(f.ex - grx), f.ey + 0.006f * hs, gz);
                Path[1] = new Vector3(0f, f.ey + 0.011f * hs, gz + 0.003f * hs);
                Path[2] = new Vector3(f.ex - grx, f.ey + 0.006f * hs, gz);
                for (int i = 0; i < 3; i++) Radii[i] = new Vector2(wire, wire);
                B.Tube(Path, Radii, 3, Vector3.up, lod.fine ? 4 : 3, CapKind.Flat, CapKind.Flat);
            }

            B.Pop();
            return CharMeshCache.Store(key, B.ToMesh("CharHead"));
        }

        // ------------------------------------------------------------------ face

        /// <summary>
        /// Face for a mood level (0 = miserable .. 4 = delighted), eyes open or shut, and an optional mouth override.
        /// </summary>
        public static Mesh Face(CharacterSpec s, int mood, bool eyesClosed, MouthShape mouth, out long key)
        {
            key = HeadKey(PartFace, s).Add(mood).Add(eyesClosed).Add((int)mouth).Add(s.irisRow).Add(s.blushRow).Add(s.lipRow).Add(s.lipstick).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            var f = FaceLayout.For(s);
            float hs = f.hs;
            bool female = s.gender == Gender.Female, kid = s.stage <= AgeStage.PreTeen;
            mood = Mathf.Clamp(mood, 0, 4);

            // Expression parameters per mood level.
            float browInner, browOuter, browLift, lid, lowerLid, curve, blush, widen;
            switch (mood)
            {
                case 0: browInner = 0.011f; browOuter = -0.005f; browLift = -0.001f; lid = 0.40f; lowerLid = 0f; curve = -1f; blush = 0.12f; widen = 0.86f; break;
                case 1: browInner = 0.006f; browOuter = -0.002f; browLift = 0f; lid = 0.26f; lowerLid = 0f; curve = -0.5f; blush = 0.3f; widen = 0.92f; break;
                case 2: browInner = 0f; browOuter = 0f; browLift = 0f; lid = 0.13f; lowerLid = 0f; curve = 0.38f; blush = 0.5f; widen = 1f; break;
                case 3: browInner = 0f; browOuter = 0.001f; browLift = 0.003f; lid = 0.10f; lowerLid = 0.14f; curve = 0.85f; blush = 0.75f; widen = 1.1f; break;
                default: browInner = 0.002f; browOuter = 0.002f; browLift = 0.006f; lid = 0.14f; lowerLid = 0.30f; curve = 1f; blush = 1f; widen = 1.16f; break;
            }
            if (s.stage == AgeStage.Elder) lid += 0.08f;

            B.Clear();
            SkullProfile(b, Skull);
            B.Push(SkullCenter(b));
            SurfaceFn front = Skull.Front;
            B.DecalFacing(Vector3.forward);
            int seg = lod.fine ? 16 : 8;

            for (int side = -1; side <= 1; side += 2)
            {
                float ex = side * f.ex, ey = f.ey, erx = f.erx, ery = f.ery;
                if (!eyesClosed)
                {
                    // White, iris (darker towards the rim), pupil and highlight, stacked a fraction of a millimetre apart.
                    B.Paint(s.whiteRow, 0.76f, 0f);
                    B.DecalEllipse(front, ex, ey, erx, ery, 0f, 0.0012f, 0.002f, seg, lod.fine ? 2 : 1, 0.78f, 0.66f);
                    float ir = erx * 0.66f, ix = ex - side * erx * 0.08f, iy = ey - ery * 0.1f;
                    B.Paint(s.irisRow, 0.8f, 0f);
                    B.DecalEllipse(front, ix, iy, ir, ir * 1.14f, 0f, 0.0038f, 0.0006f, lod.fine ? 14 : 7, lod.fine ? 2 : 1, 1f, 0.15f);
                    B.Paint(s.darkRow, 0.5f, 0f);
                    B.DecalEllipse(front, ix, iy, ir * 0.52f, ir * 0.6f, 0f, 0.0048f, 0f, lod.fine ? 10 : 6);
                    if (lod.fine)
                    {
                        B.Paint(s.whiteRow, 1f, 0f);
                        B.DecalEllipse(front, ix + erx * 0.2f, iy + ery * 0.24f, ir * 0.27f, ir * 0.3f, 0f, 0.0056f, 0f, 6);
                    }
                }

                // Upper lid: a strip between the top of the eye socket and the lid's edge.
                float closed = eyesClosed ? 1f : lid;
                const int n = 9;
                float edgeC = ey + ery * (1f - 2f * closed);
                if (eyesClosed) edgeC = ey - ery * 0.3f;
                for (int i = 0; i < n; i++)
                {
                    float u = -1f + 2f * i / (n - 1);
                    float a = Mathf.Acos(Mathf.Clamp(-u, -1f, 1f));
                    float x = ex + u * erx * 1.08f;
                    Pts[i] = new Vector2(ex + Mathf.Cos(Mathf.PI - a) * erx * 1.1f, ey + Mathf.Sin(a) * ery * 1.1f);
                    float edge = Mathf.Lerp(edgeC, ey, u * u);
                    if (eyesClosed && mood >= 3) edge = ey - ery * 0.12f + ery * 0.34f * (1f - u * u);     // happy closed eyes arch upwards
                    Pts2[i] = new Vector2(x, edge);
                }
                B.Paint(s.skinRow, 0.69f, 0f);
                B.DecalStrip(front, Pts, Pts2, n, 0.0064f);
                // Lash line.
                B.Paint(s.darkRow, 0.55f, 0f);
                float lash = (female ? 0.0068f : 0.0052f) * hs * (lod.fine ? 1f : 1.3f);
                B.DecalStroke(front, Pts2, n, lash * 0.6f, lash, lash * (female ? 1.1f : 0.7f), 0.0072f);

                if (lowerLid > 0f && !eyesClosed)
                {
                    // Cheeks pushing the lower lid up in a smile.
                    for (int i = 0; i < n; i++)
                    {
                        float u = -1f + 2f * i / (n - 1);
                        float a = Mathf.Acos(Mathf.Clamp(-u, -1f, 1f));
                        Pts[i] = new Vector2(ex + Mathf.Cos(Mathf.PI - a) * erx * 1.1f, ey - Mathf.Sin(a) * ery * 1.1f);
                        Pts2[i] = new Vector2(ex + u * erx * 1.08f, Mathf.Lerp(ey - ery * (1f - 2f * lowerLid), ey, u * u));
                    }
                    B.Paint(s.skinRow, 0.72f, 0f);
                    B.DecalStrip(front, Pts, Pts2, n, 0.0064f);
                }

                // Brow.
                {
                    const int bn = 6;
                    float bw = (kid ? 0.0072f : female ? 0.0074f : 0.0105f) * hs;
                    for (int i = 0; i < bn; i++)
                    {
                        float u = -1f + 2f * i / (bn - 1);          // -1 inner (towards the nose) .. +1 outer
                        float x = ex + side * u * erx * 1.25f + side * erx * 0.08f;
                        float y = f.browY + browLift * hs + 0.006f * hs * (1f - u * u)
                            + browInner * hs * Mathf.Clamp01(-u) * Mathf.Clamp01(-u) + browOuter * hs * Mathf.Clamp01(u);
                        Pts[i] = new Vector2(x, y);
                    }
                    B.Paint(s.browRow, 0.7f, 0f);
                    B.DecalStroke(front, Pts, bn, bw * 0.9f, bw, bw * 0.4f, 0.003f);
                }

                // Blush.
                if (blush > 0.05f)
                {
                    B.Paint(s.blushRow, 0f, 0f);
                    B.DecalEllipse(front, side * f.cheekX, f.cheekY + (mood >= 3 ? 0.004f * hs : 0f), 0.03f * hs, 0.021f * hs, 0f, 0.0012f, 0f,
                        lod.fine ? 12 : 6, 2, blush * (kid ? 0.95f : 0.75f), 0f);
                }
            }

            // Mouth.
            float mw = f.mouthW * widen, my = f.mouthY, mh = 0.013f * hs;
            const int mn = 9;
            if (mouth == MouthShape.Mood && mood < 4)
            {
                if (lod.fine)
                {
                    // Lips: a soft shape under the line of the mouth.
                    float upper = (s.lipstick ? 0.0065f : 0.0035f) * hs, lower = (s.lipstick ? 0.0095f : 0.0065f) * hs;
                    for (int i = 0; i < mn; i++)
                    {
                        float u = -1f + 2f * i / (mn - 1);
                        float y = my + curve * mh * (u * u - 0.5f);
                        float bow = Mathf.Pow(Mathf.Clamp01(1f - u * u), 0.7f);
                        Pts[i] = new Vector2(u * mw * 0.94f, y + upper * bow);
                        Pts2[i] = new Vector2(u * mw * 0.94f, y - lower * bow);
                    }
                    B.Paint(s.lipRow, 0.75f, 0f);
                    B.DecalStrip(front, Pts, Pts2, mn, 0.0022f);
                }
                for (int i = 0; i < mn; i++)
                {
                    float u = -1f + 2f * i / (mn - 1);
                    Pts[i] = new Vector2(u * mw, my + curve * mh * (u * u - 0.5f));
                }
                B.Paint(s.mouthRow, 0.6f, 0f);
                float lw = (lod.fine ? 0.0058f : 0.0075f) * hs;
                B.DecalStroke(front, Pts, mn, lw * 0.55f, lw, lw * 0.55f, 0.0032f);
            }
            else
            {
                // Open mouth: wide smile, or the shapes used while talking / eating.
                float depth, topCurve;
                bool teeth, tongue;
                if (mouth == MouthShape.SmallOpen) { mw *= 0.5f; depth = 0.016f * hs; topCurve = 0.2f; teeth = false; tongue = false; }
                else if (mouth == MouthShape.WideOpen) { mw *= 0.68f; depth = 0.03f * hs; topCurve = 0.3f; teeth = true; tongue = true; }
                else { depth = 0.027f * hs; topCurve = 1f; teeth = true; tongue = true; }
                for (int i = 0; i < mn; i++)
                {
                    float u = -1f + 2f * i / (mn - 1);
                    float top = my + topCurve * mh * (u * u - 0.35f) + (mouth == MouthShape.Mood ? 0f : 0.004f * hs * (1f - u * u));
                    float open = Mathf.Pow(Mathf.Clamp01(1f - u * u), 0.75f);
                    Pts[i] = new Vector2(u * mw, top);
                    Pts2[i] = new Vector2(u * mw, top - depth * open);
                }
                B.Paint(s.mouthRow, 0.55f, 0f);
                B.DecalStrip(front, Pts, Pts2, mn, 0.0028f);
                if (teeth)
                {
                    for (int i = 0; i < mn; i++)
                    {
                        float u = -1f + 2f * i / (mn - 1);
                        float open = Mathf.Pow(Mathf.Clamp01(1f - u * u), 0.75f);
                        Pts2[i] = new Vector2(Pts[i].x * 0.9f, Pts[i].y - Mathf.Min(depth * open, 0.008f * hs * open));
                        Pts[i] = new Vector2(Pts[i].x * 0.9f, Pts[i].y);
                    }
                    B.Paint(s.whiteRow, 0.78f, 0f);
                    B.DecalStrip(front, Pts, Pts2, mn, 0.0036f);
                }
                if (tongue && lod.fine)
                {
                    B.Paint(s.tongueRow, 0.75f, 0f);
                    B.DecalEllipse(front, 0f, my - depth * 0.78f + (mouth == MouthShape.Mood ? -0.35f * mh : 0f), mw * 0.42f, depth * 0.2f, 0f, 0.0036f, 0f, 8);
                }
            }

            B.Pop();
            return CharMeshCache.Store(key, B.ToMesh("CharFace"));
        }
    }
}
