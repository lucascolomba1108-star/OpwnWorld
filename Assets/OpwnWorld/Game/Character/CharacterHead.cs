using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    public enum MouthShape { Mood, SmallOpen, WideOpen }

    /// <summary>
    /// Builds the head and the face. The head is one sculpted surface: a skull with a jaw whose front carries real
    /// relief (brow ridge, eye sockets, nose with nostrils, cheekbones, mouth mound, chin), on a grid that is denser
    /// over the face. Hair is a shell with thickness and strand ridges that follows a hairline, plus hanging lengths,
    /// tails, buns and braids. The face (eyes, lids, brows, mouth, blush) is a separate small mesh laid on the same
    /// surface, swapped to blink, talk or change expression.
    /// </summary>
    public static class CharHead
    {
        static readonly MeshBuilder B = new MeshBuilder();
        static readonly LoftProfile Q = new LoftProfile();
        static readonly Vector3[] Path = new Vector3[32];
        static readonly Vector2[] Radii = new Vector2[32];
        static readonly Vector2[] Pts = new Vector2[40], Pts2 = new Vector2[40];
        static readonly float[] Rows = new float[64];
        static readonly Vector2[] E0 = new Vector2[20], E1 = new Vector2[20], E2 = new Vector2[20], E3 = new Vector2[20];

        const float Power = 2.3f;       // super-ellipse exponent of the head's cross-section

        // Shape of the head being built (set by Setup).
        static float ry, rx0, rzF0, rzB0, cheekPow, jaw, hs;
        static float eyeX, eyeY, eyeRx, eyeRy, browY, noseY, mouthY, mouthW, chinY, earY;
        static float noseK, browK, chinK, socketK;

        static void Setup(CharacterSpec s)
        {
            var b = s.body;
            bool kid = s.stage <= AgeStage.PreTeen, female = s.gender == Gender.Female;
            ry = b.headH * 0.5f; rx0 = b.headRx; rzF0 = b.headRzF; rzB0 = b.headRzB;
            cheekPow = b.cheek; jaw = b.jawTaper;
            hs = b.headH / 0.26f;
            eyeY = (kid ? -0.13f : -0.06f) * ry;
            eyeX = (kid ? 0.44f : 0.425f) * rx0;
            eyeRx = (kid ? 0.0242f : 0.0235f) * hs;
            eyeRy = (kid ? 0.0143f : female ? 0.0133f : 0.0126f) * hs;
            browY = eyeY + (kid ? 0.200f : 0.185f) * ry;
            noseY = eyeY - (kid ? 0.27f : 0.33f) * ry;
            mouthY = noseY - (kid ? 0.20f : 0.215f) * ry;
            mouthW = (kid ? 0.021f : female ? 0.024f : 0.026f) * hs;
            chinY = -0.86f * ry;
            earY = eyeY - 0.07f * ry;
            noseK = s.stage == AgeStage.Child ? 0.5f : s.stage == AgeStage.PreTeen ? 0.62f : s.stage == AgeStage.Teen ? 0.84f
                : s.stage == AgeStage.Elder ? 1.1f : 1f;
            if (female) noseK *= 0.86f;
            browK = kid ? 0f : female ? 0.0012f : 0.0034f;
            chinK = kid ? 0.0015f : female ? 0.0022f : 0.0034f;
            socketK = kid ? 0.003f : 0.005f;

            // Width at the cheeks, the angle of the jaw, the chin and its underside; then the same for the front and back.
            float jawW = kid ? 0.91f : female ? 0.83f : 0.89f, chinW = kid ? 0.50f : female ? 0.42f : 0.51f;
            if (s.stage == AgeStage.Teen) { jawW -= 0.02f; chinW -= 0.02f; }
            if (s.build == 2) { jawW += 0.03f; chinW += 0.05f; }
            FaceW[0] = 1f; FaceW[1] = kid ? 1.0f : 0.975f; FaceW[2] = jawW; FaceW[3] = chinW / 0.768f; FaceW[4] = FaceW[3];   // the rounded close (see Ring) brings these down to chinW and to nothing
            float chinF = kid ? 0.86f : female ? 0.88f : 0.91f, czK = kid ? 0.24f : 0.28f;
            chinF = czK + (chinF - czK) / 0.915f;
            FaceF[0] = 1f; FaceF[1] = 0.99f; FaceF[2] = 0.96f; FaceF[3] = chinF; FaceF[4] = chinF - 0.04f;
            FaceB[0] = 1f; FaceB[1] = 0.92f; FaceB[2] = 0.72f; FaceB[3] = 0.42f; FaceB[4] = 0.30f;
            // Towards the chin the cross-section is centred further forward: a rounded chin on a U-shaped jaw,
            // not the bow of a boat.
            float cz = rzF0 * czK;
            FaceC[0] = 0f; FaceC[1] = cz * 0.12f; FaceC[2] = cz * 0.55f; FaceC[3] = cz; FaceC[4] = cz;
        }

        public static Vector3 SkullCenter(BodySpec b)
        {
            return new Vector3(0f, b.neckLen * 0.65f + b.headH * 0.5f - 0.010f, 0.012f * b.headH / 0.26f);
        }

        // ------------------------------------------------------------------ the sculpted surface

        /// <summary>Half-width and front/back depth of the skull at a height above its centre: a rounded cranium over a face with a defined jaw.</summary>
        static void Ring(float y, out float rx, out float rf, out float rb)
        {
            float yy = Mathf.Clamp(y / ry, -0.999f, 0.999f);
            if (yy >= 0f)
            {
                // Cranium: half an ellipsoid.
                float r = Mathf.Sqrt(1f - yy * yy);
                rx = rx0 * r; rf = rzF0 * r; rb = rzB0 * Mathf.Pow(r, 0.95f);
                return;
            }
            // Face: the sides run almost straight down to the angle of the jaw, then the jawline turns in to the
            // chin; the front stays upright and the back tucks in towards the neck.
            // Below the jaw everything closes in a curve, so the chin is rounded from every side.
            float d = -yy, cz = Curve(d, FaceC);
            float tw = Mathf.Clamp01((d - 0.70f) / 0.30f), tf = Mathf.Clamp01((d - 0.78f) / 0.22f);
            float closeW = Mathf.Sqrt(1f - Mathf.Pow(tw, 2.2f)), closeF = Mathf.Sqrt(1f - tf * tf * tf);
            rx = rx0 * Curve(d, FaceW) * closeW;
            rf = cz + (rzF0 * Curve(d, FaceF) - cz) * closeF;
            rb = (rzB0 * Curve(d, FaceB) + cz) * closeF - cz;
        }

        // Profiles of the lower half of the head: values at depths 0, 0.35, 0.60, 0.90 and 1 below the skull centre.
        static readonly float[] FaceAt = { 0f, 0.35f, 0.62f, 0.90f, 1f };
        static readonly float[] FaceW = new float[5], FaceF = new float[5], FaceB = new float[5], FaceC = new float[5];

        /// <summary>Smooth curve through the five profile points (flat at the top, where it meets the cranium).</summary>
        static float Curve(float d, float[] v)
        {
            int i = d < FaceAt[1] ? 0 : d < FaceAt[2] ? 1 : d < FaceAt[3] ? 2 : 3;
            float x0 = FaceAt[i], x1 = FaceAt[i + 1], h = x1 - x0, t = Mathf.Clamp01((d - x0) / h);
            float m0 = i == 0 ? 0f : (v[i + 1] - v[i - 1]) / (FaceAt[i + 1] - FaceAt[i - 1]);
            float m1 = i == 3 ? (v[4] - v[3]) / h : (v[i + 2] - v[i]) / (FaceAt[i + 2] - FaceAt[i]);
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * v[i] + (t3 - 2f * t2 + t) * h * m0 + (-2f * t3 + 3f * t2) * v[i + 1] + (t3 - t2) * h * m1;
        }

        static float G(float d, float sigma) { float t = d / sigma; return Mathf.Exp(-t * t); }
        static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>How far the face stands proud of the plain skull at a point of the front sheet, in metres.</summary>
        static float Relief(float x, float y)
        {
            float ax = Mathf.Abs(x), d = 0f;
            d -= socketK * hs * G(ax - eyeX, 0.026f * hs) * G(y - eyeY, 0.017f * hs);                       // eye sockets
            d += browK * hs * G(y - browY, 0.013f * hs) * (1f - 0.6f * Mathf.Clamp01(ax / rx0));            // brow ridge
            float top = browY - 0.004f * hs;
            if (y <= top)
            {
                // Nose: a ridge that grows from the bridge to the tip and tucks under it.
                float t = Mathf.Clamp01((top - y) / (top - noseY));
                float h = y >= noseY ? Mathf.Lerp(0.0035f, 0.022f, Mathf.Pow(t, 1.3f)) : 0.022f * G(noseY - y, 0.012f * hs);
                float w = Mathf.Lerp(0.0080f, 0.0150f, t * t) * hs;
                d += noseK * hs * h * Mathf.Exp(-Mathf.Pow(ax / w, 2.2f));
            }
            d += noseK * 0.0065f * hs * G(ax - 0.0135f * hs, 0.0070f * hs) * G(y - (noseY - 0.001f * hs), 0.0075f * hs);   // nostril wings
            d += 0.0050f * hs * G(ax, 0.032f * hs) * G(y - mouthY, 0.019f * hs);                              // mouth mound
            d += chinK * hs * G(ax, 0.025f * hs) * G(y - chinY, 0.020f * hs);                                 // chin
            d += 0.0028f * hs * G(ax - 0.052f * hs, 0.024f * hs) * G(y - (eyeY - 0.032f * hs), 0.022f * hs);   // cheekbones
            return d;
        }

        /// <summary>Exponent of the cross-section at a height: squarish over the cranium, rounder from the cheeks down to the chin.</summary>
        static float Pw(float y) { return y >= 0f ? Power : Mathf.Lerp(Power, 1.95f, Smooth(-y / (ry * 0.55f))); }

        /// <summary>Point of the head's surface at an azimuth (0 = facing +z) and a height above the skull centre.</summary>
        static Vector3 Surface(float azimuth, float y)
        {
            Ring(y, out float rx, out float rf, out float rb);
            float s = Mathf.Sin(azimuth), c = Mathf.Cos(azimuth), e = 2f / Pw(y);
            float cz = y < 0f ? Curve(Mathf.Min(0.999f, -y / ry), FaceC) : 0f;
            float px = rx * LoftProfile.SPow(s, e), pz = cz + (c >= 0f ? rf - cz : rb + cz) * LoftProfile.SPow(c, e);
            if (c > 0f) pz += Relief(px, y) * Smooth(c / 0.4f);
            return new Vector3(px, y, pz);
        }

        /// <summary>The same surface addressed by sheet coordinates (x to the right, y up) over the face.</summary>
        static Vector3 Front(float x, float y)
        {
            Ring(y, out float rx, out float rf, out float rb);
            float u = Mathf.Clamp01(Mathf.Abs(x) / rx);
            float pw = Pw(y);
            float zc = u >= 0.9995f ? 0f : Mathf.Pow(1f - Mathf.Pow(u, pw), 1f / pw);
            float c = Mathf.Pow(zc, pw * 0.5f);
            float cz = y < 0f ? Curve(Mathf.Min(0.999f, -y / ry), FaceC) : 0f;
            return new Vector3(x, y, cz + (rf - cz) * zc + Relief(x, y) * Smooth(c / 0.4f));
        }

        /// <summary>Outward direction of the plain skull at a surface point (used to give hair its thickness).</summary>
        static Vector3 Outward(Vector3 p)
        {
            float rz = p.z >= 0f ? rzF0 : rzB0;
            var n = new Vector3(p.x / (rx0 * rx0), p.y / (ry * ry), p.z / (rz * rz));
            return n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
        }

        /// <summary>Columns are packed more tightly over the face than over the back of the head.</summary>
        static float Azimuth(int i, int n)
        {
            float u = i / (float)n;
            return Mathf.PI * 2f * u - 0.36f * Mathf.Sin(Mathf.PI * 2f * u);
        }

        static Vector3 stubbleOrigin;
        static float stubbleDepth;
        static readonly System.Func<Vector3, float> FaceField = FaceShade;

        // Subtle occlusion in the sockets and under the jaw, even without real-time shadows.
        static float FaceShade(Vector3 position)
        {
            var p = position - stubbleOrigin;
            float front = Smooth(p.z / (.045f*hs));
            float socket = G(Mathf.Abs(p.x)-eyeX,.028f*hs)*G(p.y-eyeY,.019f*hs);
            float cheek = G(Mathf.Abs(p.x)-eyeX,.032f*hs)*G(p.y-eyeY+.029f*hs,.021f*hs);
            float shade = front*(.074f*cheek-.112f*socket)-.16f*Smooth((-p.y/ry-.65f)*3);
            return stubbleDepth > 0 ? shade+StubbleShade(position) : shade;
        }

        /// <summary>Beard shadow: darkens the skin over the jaw, chin and upper lip, fading out up the cheeks.</summary>
        static float StubbleShade(Vector3 position)
        {
            Vector3 p = position - stubbleOrigin;
            float at = Mathf.Clamp01(Mathf.Abs(p.x) / rx0);
            float line = Mathf.Lerp(mouthY + 0.012f * hs, earY + 0.012f * hs, Mathf.Pow(at, 1.6f));
            float m = Smooth((line - p.y) / (0.034f * hs)) * Smooth((p.z + 0.030f * hs) / (0.040f * hs));
            m = Mathf.Max(m, 0.85f * G(p.x, 0.034f * hs) * G(p.y - (mouthY + 0.016f * hs), 0.010f * hs));
            return -stubbleDepth * m;
        }

        static void Skull(CharLod lod)
        {
            // Rows: sparse over the chin tip and the cranium, dense between chin and brow.
            int chin = lod.level == 0 ? 6 : lod.fine ? 4 : 2, face = lod.level == 0 ? 27 : lod.fine ? 18 : 9, top = lod.level == 0 ? 7 : lod.fine ? 6 : 4, rows = 0;
            float faceLow = -0.87f, faceHigh = Mathf.Min(0.5f, browY / ry + 0.2f);
            for (int i = 0; i < chin; i++) Rows[rows++] = -Mathf.Cos(Mathf.Lerp(0.10f, Mathf.Acos(-faceLow), i / (float)chin));
            for (int i = 0; i < face; i++) Rows[rows++] = Mathf.Lerp(faceLow, faceHigh, i / (float)face);
            float a0 = Mathf.Acos(-faceHigh);
            for (int i = 0; i <= top; i++) Rows[rows++] = -Mathf.Cos(Mathf.Lerp(a0, Mathf.PI - 0.14f, i / (float)top));
            int n = lod.radHead;
            var pts = B.Begin(rows, n);
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < n; i++) pts[j * n + i] = Surface(Azimuth(i, n), Rows[j] * ry);
            B.Grid(rows, n, CapKind.Apex, new Vector3(0f, -ry, 0f), CapKind.Apex, new Vector3(0f, ry, 0f));
        }

        // ------------------------------------------------------------------ hair

        struct HairStyle
        {
            public float front, temple, side, back;             // hairline height at azimuth 0, 45, 90 and 180 degrees (fractions of the skull's half height)
            public float thTop, thFront, thSide, thBack;       // thickness in metres
            public float curl, curlAz, curlUp;                  // lumps of curly hair: height and counts around / down
            public float ridge;                                 // depth of the strand ridges, as a fraction of the thickness
            public float part;                                  // azimuth of the parting in degrees (0 = none)
            public float sweep;                                 // how much lower the fringe hangs on the side away from the parting
            public float lift;                                  // extra height of the fringe (quiff)

            public float Hairline(float azDeg)
            {
                float a = Mathf.Abs(Mathf.DeltaAngle(0f, azDeg));
                float h;
                if (a < 45f) h = Mathf.Lerp(front, temple, Smooth(a / 45f));
                else if (a < 90f) h = Mathf.Lerp(temple, side, Smooth((a - 45f) / 45f));
                else h = Mathf.Lerp(side, back, Smooth((a - 90f) / 90f));
                if (sweep != 0f && a < 70f) h -= sweep * Smooth(1f - a / 70f) * Smooth(0.5f + Mathf.DeltaAngle(part, azDeg) / 80f);
                return h;
            }

            public float Thickness(float azDeg, float v)
            {
                float a = Mathf.Abs(Mathf.DeltaAngle(0f, azDeg));
                float edge = a < 90f ? Mathf.Lerp(thFront, thSide, Smooth(a / 90f)) : Mathf.Lerp(thSide, thBack, Smooth((a - 90f) / 90f));
                float th = Mathf.Lerp(thTop, edge, Smooth(v));
                if (lift > 0f && a < 60f) th += lift * Smooth(1f - a / 60f) * Smooth(v * 1.4f);
                if (part != 0f) th *= 1f - 0.55f * G(Mathf.DeltaAngle(part, azDeg), 9f) * (1f - v * 0.8f);
                return th;
            }
        }

        /// <summary>Shell of hair from the crown down to the hairline, with a rounded lower edge.</summary>
        static void HairCap(ref HairStyle h, int radial, int rows)
        {
            int rings = rows + 2;
            var pts = B.Begin(rings, radial);
            for (int i = 0; i < radial; i++)
            {
                float az = i * 360f / radial, a = az * Mathf.Deg2Rad;
                float line = h.Hairline(az);
                // Break up the edge at the temples without lowering it over the eyes.
                if(radial>=24 && h.thTop>.009f*hs)
                    line+=.028f*Mathf.Sin(9*a+.6f)+.015f*Mathf.Sin(17*a);
                for (int j = 0; j < rings; j++)
                {
                    // Rings run from the hairline (j = 0, on the scalp) up to just below the crown.
                    float v = j == 0 ? 1f : 1f - (j - 1) / (float)rows;
                    float yy = Mathf.Cos(Mathf.Lerp(0.17f, Mathf.Acos(Mathf.Clamp(line, -0.98f, 0.98f)), v));
                    Vector3 p = Surface(a, yy * ry);
                    float th = j == 0 ? 0.0006f : h.Thickness(az, v) * (j == 1 ? 0.72f : 1f);
                    if (j > 0)
                    {
                        if (h.ridge > 0f) th *= 1f + h.ridge * Smooth(v * 2f) * Mathf.Sin(a * 11f + v * 2.2f + Mathf.Sin(a * 3f) * 1.3f);
                        if (h.curl > 0f) th += h.curl * Mathf.Sin(a * h.curlAz + v * 4f) * Mathf.Sin(v * Mathf.PI * h.curlUp + a * 2f);
                    }
                    if(radial>=40 && j>0 && h.ridge>0)
                    {
                        float flow=a+.28f*v+.12f*Mathf.Sin(a*3+v);
                        th*=1+.083f*Mathf.Sin(19*flow)*Smooth(v*3);
                    }
                    pts[j * radial + i] = p + Outward(p) * Mathf.Max(0.0006f, th);
                }
            }
            B.Grid(rings, radial, CapKind.None, Vector3.zero, CapKind.Apex, new Vector3(0f, ry + Mathf.Max(0.003f, h.thTop), 0f));
        }

        /// <summary>
        /// Hair hanging from the widest part of the head: a crescent-shaped sheet around the back, from
        /// <paramref name="yTop"/> down to <paramref name="yBottom"/> (metres from the skull centre), open at the front.
        /// </summary>
        static void HairCurtain(float yTop, float yBottom, int rings, int arc, float halfTop, float halfBottom, float thick, float flare, float tuck, float wave)
        {
            int n = arc * 2;
            var pts = B.Begin(rings, n);
            for (int j = 0; j < rings; j++)
            {
                float t = j / (float)(rings - 1), y = Mathf.Lerp(yTop, yBottom, t);
                float half = Mathf.Lerp(halfTop, halfBottom, t) * Mathf.Deg2Rad;
                // The hair falls straight from the widest ring instead of following the jaw inwards.
                Ring(Mathf.Max(y, -0.05f * ry), out float rx, out float rf, out float rb);
                float grow = 1f + flare * t - tuck * Smooth((t - 0.7f) / 0.3f);
                float th = thick * (1f - 0.55f * Smooth((t - 0.75f) / 0.25f));
                for (int i = 0; i < arc; i++)
                {
                    float a = Mathf.PI + Mathf.Lerp(-half, half, i / (float)(arc - 1));
                    float s = Mathf.Sin(a), c = Mathf.Cos(a), e = 2f / Power;
                    float edge = Smooth(Mathf.Min(i, arc - 1 - i) / 2f);
                    float rr = grow + (wave > 0f ? wave * Mathf.Sin(a * 9f + t * 3f) * t : 0f);
                    var inner = new Vector3(rx * LoftProfile.SPow(s, e), y, (c >= 0f ? rf : rb) * LoftProfile.SPow(c, e)) * 1f;
                    inner.x *= rr; inner.z *= rr;
                    var dir = new Vector3(inner.x, 0f, inner.z).normalized;
                    pts[j * n + i] = inner + dir * (0.004f + th * Mathf.Lerp(0.35f, 1f, edge));
                    pts[j * n + (n - 1 - i)] = inner + dir * 0.002f;
                }
            }
            B.Grid(rings, n, CapKind.Flat, Vector3.zero, CapKind.Flat, Vector3.zero);
        }

        static void HairTube(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float r0, float r1, int radial, float flat = 1f)
        {
            const int n = 9;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1), u = 1f - t;
                Path[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
                float r = Mathf.Lerp(r0, r1, t) * (1f + 0.25f * Mathf.Sin(t * Mathf.PI));
                Radii[i] = new Vector2(r, r * flat);
            }
            B.Tube(Path, Radii, n, Vector3.right, radial, CapKind.Apex, CapKind.Apex);
        }

        static void AddHair(CharacterSpec s)
        {
            var lod = s.lod; var b = s.body;
            int radial = lod.level == 0 ? 64 : lod.fine ? 26 : 14, rows = lod.level == 0 ? 12 : lod.fine ? 6 : 4;
            float browLine = browY / ry + 0.07f, sc = b.height / 1.8f;
            var h = new HairStyle { ridge = lod.fine ? 0.16f : 0f };
            float cy = SkullCenter(b).y;
            B.Paint(s.hairRow, 0.72f, 0.2f);
            B.Gradient(cy - ry, -0.08f, cy + ry, 0.04f);
            switch (s.hair)
            {
                case HairKind.Bald:
                    // Only a band around the sides and the back.
                    HairBand(lod, 0.30f, -0.50f, 118f, 0.005f * hs);
                    return;
                case HairKind.Receding:
                    h.front = 0.86f; h.temple = 0.90f; h.side = 0.12f; h.back = -0.5f;
                    h.thTop = 0.007f * hs; h.thFront = 0.005f * hs; h.thSide = 0.011f * hs; h.thBack = 0.012f * hs;
                    break;
                case HairKind.Buzz:
                    h.front = 0.64f; h.temple = 0.46f; h.side = 0.12f; h.back = -0.48f;
                    h.thTop = 0.007f * hs; h.thFront = h.thSide = h.thBack = 0.0055f * hs; h.ridge = 0f;
                    break;
                case HairKind.SidePart:
                    h.front = 0.60f; h.temple = 0.40f; h.side = 0.10f; h.back = -0.5f;
                    h.thTop = 0.024f * hs; h.thFront = 0.024f * hs; h.thSide = 0.012f * hs; h.thBack = 0.014f * hs;
                    h.part = -38f; h.sweep = 0.12f;
                    break;
                case HairKind.Quiff:
                    h.front = 0.62f; h.temple = 0.44f; h.side = 0.12f; h.back = -0.48f;
                    h.thTop = 0.030f * hs; h.thFront = 0.026f * hs; h.thSide = 0.008f * hs; h.thBack = 0.010f * hs; h.lift = 0.026f * hs;
                    break;
                case HairKind.Curly:
                    h.front = 0.56f; h.temple = 0.36f; h.side = 0.04f; h.back = -0.5f;
                    h.thTop = 0.034f * hs; h.thFront = 0.028f * hs; h.thSide = 0.028f * hs; h.thBack = 0.030f * hs;
                    h.curl = 0.010f * hs; h.curlAz = 9f; h.curlUp = 3f; h.ridge = 0f;
                    break;
                case HairKind.Afro:
                    h.front = 0.56f; h.temple = 0.32f; h.side = -0.02f; h.back = -0.46f;
                    h.thTop = 0.075f * hs; h.thFront = 0.050f * hs; h.thSide = 0.068f * hs; h.thBack = 0.072f * hs;
                    h.curl = 0.008f * hs; h.curlAz = 12f; h.curlUp = 4f; h.ridge = 0f;
                    break;
                case HairKind.Bowl:
                    h.front = browLine + 0.04f; h.temple = browLine - 0.02f; h.side = -0.04f; h.back = -0.38f;
                    h.thTop = 0.026f * hs; h.thFront = 0.018f * hs; h.thSide = 0.022f * hs; h.thBack = 0.024f * hs;
                    break;
                case HairKind.ShortPerm:
                    h.front = 0.58f; h.temple = 0.32f; h.side = -0.08f; h.back = -0.5f;
                    h.thTop = 0.040f * hs; h.thFront = 0.030f * hs; h.thSide = 0.036f * hs; h.thBack = 0.038f * hs;
                    h.curl = 0.009f * hs; h.curlAz = 8f; h.curlUp = 3f; h.ridge = 0f;
                    break;
                case HairKind.Bob:
                    h.front = 0.54f; h.temple = 0.24f; h.side = -0.10f; h.back = -0.3f;
                    h.thTop = 0.026f * hs; h.thFront = 0.022f * hs; h.thSide = 0.024f * hs; h.thBack = 0.024f * hs;
                    h.part = -28f; h.sweep = 0.14f;
                    break;
                case HairKind.Long:
                    h.front = 0.58f; h.temple = 0.26f; h.side = -0.06f; h.back = -0.3f;
                    h.thTop = 0.026f * hs; h.thFront = 0.020f * hs; h.thSide = 0.024f * hs; h.thBack = 0.026f * hs;
                    h.part = 0.5f;
                    break;
                case HairKind.Braids:
                    h.front = 0.58f; h.temple = 0.32f; h.side = 0.04f; h.back = -0.46f;
                    h.thTop = 0.020f * hs; h.thFront = 0.016f * hs; h.thSide = 0.016f * hs; h.thBack = 0.018f * hs;
                    h.part = 0.5f;
                    break;
                default:
                    // Ponytail, bun, pigtails: hair pulled tight against the head.
                    h.front = 0.62f; h.temple = 0.38f; h.side = 0.10f; h.back = -0.46f;
                    h.thTop = 0.016f * hs; h.thFront = 0.013f * hs; h.thSide = 0.012f * hs; h.thBack = 0.014f * hs;
                    break;
            }
            // Keep the fringe above the brows so the eyes stay visible from the high camera.
            h.front = Mathf.Max(h.front, browLine + 0.03f + Mathf.Abs(h.sweep));
            if (!lod.fine) { h.curl = 0f; h.part = 0f; h.sweep = 0f; }
            if (s.cap) { h.thTop = Mathf.Min(h.thTop, 0.018f * hs); h.thFront = Mathf.Min(h.thFront, 0.016f * hs); h.lift = 0f; h.curl = 0f; }
            // Shade grooves along the sweep. The shared palette carries the
            // variation, without a separate hair material per character.
            if(lod.fine) B.ShadeField = point => {
                float a=Mathf.Atan2(point.x,point.z);
                float v=(point.y-SkullCenter(b).y)/ry;
                float sweep=a+v*.31f+.16f*Mathf.Sin(a*2+v);
                return .073f*Mathf.Sin(sweep*10)+.045f*Mathf.Sin(sweep*17)-.12f*Mathf.Clamp01(-v);
            };
            HairCap(ref h, radial, rows);
            // Follow the actual cap boundary for tapered locks along the temples.
            if (lod.level == 0 && !s.cap && h.thFront > .009f*hs)
            {
                for (int side=-1;side<=1;side+=2)
                for (int i=0;i<6;i++)
                {
                    float az = side*(26+i*10);
                    Vector3 Strand(float t)
                    {
                        float deg = az - side*(1-t)*15;
                        float y = Mathf.Lerp(.94f,h.Hairline(deg),t);
                        var p = Surface(deg*Mathf.Deg2Rad,Mathf.Clamp(y,-.96f,.96f)*ry);
                        return p+Outward(p)*(h.Thickness(deg,t)*.94f);
                    }
                    var end = Strand(1);
                    B.Paint(s.hairRow,i%2==0?.61f:.82f,.09f);
                    HairTube(Strand(.26f),Strand(.56f),Strand(.89f),end-Vector3.up*(.004f*hs),
                        .006f*hs,.0005f*hs,5,.64f);
                }
                B.Paint(s.hairRow,.72f,.2f);
            }
            B.ShadeField=null;

            int arc = lod.level == 0 ? 14 : lod.fine ? 9 : 6, crings = lod.level == 0 ? 8 : lod.fine ? 5 : 3, tube = lod.level == 0 ? 8 : lod.fine ? 6 : 4;
            float rzB = rzB0;
            switch (s.hair)
            {
                case HairKind.Bob:
                    HairCurtain(0.30f * ry, -0.95f * ry, crings, arc, 118f, 110f, 0.024f * hs, 0.05f, 0.10f, 0f);
                    break;
                case HairKind.Long:
                {
                    float bottom = -ry - b.neckLen - (s.stage <= AgeStage.PreTeen ? 0.10f : 0.17f) * sc;
                    HairCurtain(0.30f * ry, bottom, crings + 2, arc, 120f, 84f, 0.026f * hs, 0.10f, 0.04f, lod.fine ? 0.012f : 0f);
                    break;
                }
                case HairKind.Ponytail:
                {
                    var root = new Vector3(0f, 0.38f * ry, -rzB * 0.9f);
                    B.Paint(s.tieHairRow, 0.75f, 0.1f);
                    B.Ellipsoid(root + new Vector3(0f, 0f, -0.012f * hs), new Vector3(0.022f, 0.022f, 0.014f) * hs, tube, 5);
                    B.Paint(s.hairRow, 0.72f, 0.2f);
                    float len = (s.stage <= AgeStage.PreTeen ? 0.16f : 0.24f) * sc;
                    HairTube(root, root + new Vector3(0f, 0.03f * hs, -0.07f * hs), root + new Vector3(0f, -len * 0.5f, -0.10f * hs),
                        root + new Vector3(0f, -len, -0.05f * hs), 0.024f * hs, 0.010f * hs, tube, 0.8f);
                    break;
                }
                case HairKind.Bun:
                {
                    var c = new Vector3(0f, 0.52f * ry, -rzB * 0.84f);
                    B.Ellipsoid(c, new Vector3(0.05f, 0.046f, 0.05f) * hs, lod.fine ? 14 : 6, lod.fine ? 9 : 4);
                    B.Paint(s.tieHairRow, 0.75f, 0.1f);
                    B.Ellipsoid(Vector3.Lerp(c, new Vector3(0f, 0.3f * ry, -rzB * 0.4f), 0.42f), new Vector3(0.03f, 0.014f, 0.03f) * hs, tube, 4);
                    break;
                }
                case HairKind.Pigtails:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var root = new Vector3(side * rx0 * 0.94f, 0.12f * ry, -rzB * 0.32f);
                        B.Paint(s.tieHairRow, 0.75f, 0.1f);
                        B.Ellipsoid(root + new Vector3(side * 0.012f * hs, 0f, 0f), new Vector3(0.014f, 0.02f, 0.02f) * hs, tube, 4);
                        B.Paint(s.hairRow, 0.72f, 0.2f);
                        float len = 0.17f * sc;
                        HairTube(root, root + new Vector3(side * 0.07f * hs, 0.02f * hs, -0.01f * hs), root + new Vector3(side * 0.10f * hs, -len * 0.5f, -0.01f * hs),
                            root + new Vector3(side * 0.07f * hs, -len, 0.01f * hs), 0.022f * hs, 0.009f * hs, tube);
                    }
                    break;
                case HairKind.Braids:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var root = new Vector3(side * rx0 * 0.86f, -0.30f * ry, -rzB * 0.40f);
                        float length = (s.stage <= AgeStage.PreTeen ? 0.17f : 0.26f) * sc;
                        int beads = lod.fine ? 9 : 4;
                        for (int k = 0; k < beads; k++)
                        {
                            float t = (k + 0.5f) / beads, r = Mathf.Lerp(0.019f, 0.012f, t) * hs;
                            var c = root + new Vector3(side * 0.012f * hs * Mathf.Sin(t * 2.4f), -length * t, 0.07f * hs * Smooth(t * 1.6f));
                            B.Ellipsoid(c, new Vector3(r, length / beads * 0.72f, r), tube, 5);
                        }
                        B.Paint(s.tieHairRow, 0.75f, 0.1f);
                        B.Ellipsoid(root + new Vector3(0f, -length - 0.012f * hs, 0.07f * hs), new Vector3(0.013f, 0.012f, 0.013f) * hs, tube, 4);
                        B.Paint(s.hairRow, 0.72f, 0.2f);
                    }
                    break;
            }
        }

        /// <summary>Hair that hugs the scalp in a band around the back of the head (balding).</summary>
        static void HairBand(CharLod lod, float top, float bottom, float half, float thick)
        {
            int arc = lod.level == 0 ? 20 : lod.fine ? 12 : 8, rings = lod.level == 0 ? 7 : lod.fine ? 4 : 3, n = arc * 2;
            var pts = B.Begin(rings, n);
            for (int j = 0; j < rings; j++)
            {
                float t = j / (float)(rings - 1);
                for (int i = 0; i < arc; i++)
                {
                    float u = i / (float)(arc - 1), a = Mathf.PI + Mathf.Lerp(-half, half, u) * Mathf.Deg2Rad;
                    // The band narrows to a point above each ear instead of ending in a square edge.
                    float open = Smooth(Mathf.Min(u, 1f - u) * 3.2f), mid = earY / ry + 0.16f;
                    float y = Mathf.Lerp(Mathf.Lerp(mid, top, open), Mathf.Lerp(mid - 0.04f, bottom, open), t) * ry;
                    Vector3 p = Surface(a, y), o = Outward(p);
                    float th = thick * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 0.9f + 0.05f))) * Mathf.Lerp(0.4f, 1f, Smooth(Mathf.Min(u, 1f - u) * 6f));
                    pts[j * n + i] = p + o * (0.001f + th);
                    pts[j * n + (n - 1 - i)] = p + o * 0.0004f;
                }
            }
            B.Grid(rings, n, CapKind.Flat, Vector3.zero, CapKind.Flat, Vector3.zero);
        }

        // ------------------------------------------------------------------ head

        static MeshKey HeadKey(int part, CharacterSpec s)
        {
            return MeshKey.Begin(part).Add(s.lod.level).Add((int)s.stage).Add((int)s.gender).Add(s.build).Add(s.skinRow).Add(s.hairRow).Add(s.hairBand)
                .Add(s.faceShape).Add(s.browRow).Add(s.irisRow).Add(s.lipRow).Add(s.blushRow);
        }

        public static Mesh Head(CharacterSpec s, out long key)
        {
            key = HeadKey(51, s).Add((int)s.hair).Add((int)s.facialHair).Add(s.glasses).Add(s.glasses ? s.glassesRow : 0).Add(s.cap).Add(s.cap ? s.capRow : 0)
                .Add(s.earrings).Add(s.freckles).Add(s.tieHairRow).Add(s.metalRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            Setup(s);
            bool kid = s.stage <= AgeStage.PreTeen;
            B.Clear();
            float cy = SkullCenter(b).y;
            B.SetBand(s.hairRow, s.hairBand, cy - ry, 2.4f * ry);
            B.Push(SkullCenter(b));
            SurfaceFn front = Front;
            B.DecalFacing(Vector3.forward);

            B.Paint(s.skinRow, 0.75f, 0.04f);
            stubbleOrigin = SkullCenter(b);
            stubbleDepth = s.facialHair == FacialHair.Stubble ? Mathf.Lerp(.40f,.24f,s.hairColor.grayscale) : 0;
            B.ShadeField = FaceField;
            Skull(lod);
            B.ShadeField = null;

            // Ears.
            Ring(earY, out float earRx, out _, out _);
            for (int side = -1; side <= 1; side += 2)
            {
                B.Paint(s.skinRow, 0.73f, 0.06f);
                B.Push(new Vector3(side * earRx * 0.97f, earY, -0.012f * hs), new Vector3(-6f, side * 26f, side * -9f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.010f, 0.030f, 0.019f) * hs, lod.fine ? 10 : 5, lod.fine ? 8 : 3);
                if (lod.fine)
                {
                    B.Paint(s.skinRow, 0.54f, 0f);
                    B.Ellipsoid(new Vector3(side * 0.007f * hs, 0.002f * hs, 0.003f * hs), new Vector3(0.0045f, 0.019f, 0.010f) * hs, 8, 5);
                }
                B.Pop();
                if (s.earrings)
                {
                    B.Paint(s.metalRow, 0.82f, 0.12f);
                    B.Ellipsoid(new Vector3(side * (earRx + 0.005f * hs), earY - 0.034f * hs, -0.010f * hs), new Vector3(0.0075f, 0.0075f, 0.0075f) * hs, 8, 5);
                }
            }

            if (lod.fine)
            {
                // Nostrils.
                B.Paint(s.skinRow, 0.42f, 0f);
                for (int side = -1; side <= 1; side += 2)
                    B.DecalEllipse(front, side * 0.0075f * hs * Mathf.Lerp(0.8f, 1f, noseK), noseY - 0.0085f * hs, 0.0038f * hs, 0.0022f * hs, side * 18f, 0.0008f, 0f, 8);
                if (s.freckles)
                {
                    B.Paint(s.blushRow, 0.9f, 0f);
                    for (int side = -1; side <= 1; side += 2)
                        for (int i = 0; i < 5; i++)
                            B.DecalEllipse(front, side * (0.030f + i * 0.007f) * hs, eyeY - (0.026f + (i % 2) * 0.007f) * hs, 0.0022f * hs, 0.0022f * hs, 0f, 0.0009f, 0f, 6);
                }
                if (s.stage >= AgeStage.MiddleAged)
                {
                    // Lines from the nose to the corners of the mouth; elders also get forehead lines.
                    B.Paint(s.skinRow, 0.6f, 0f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            float t = i / 4f;
                            Pts[i] = new Vector2(side * Mathf.Lerp(0.019f, 0.034f, t) * hs, Mathf.Lerp(noseY - 0.002f * hs, mouthY - 0.004f * hs, t));
                        }
                        B.DecalStroke(front, Pts, 5, 0.0012f * hs, 0.0024f * hs, 0.0012f * hs, 0.0009f);
                    }
                    if (s.stage == AgeStage.Elder)
                        for (int k = 0; k < 2; k++)
                        {
                            float y = browY + (0.024f + k * 0.018f) * hs;
                            for (int i = 0; i < 7; i++) Pts[i] = new Vector2((i - 3) * 0.013f * hs, y + 0.002f * hs * Mathf.Cos((i - 3) * 0.6f));
                            B.DecalStroke(front, Pts, 7, 0.001f * hs, 0.0022f * hs, 0.001f * hs, 0.0009f);
                        }
                }
            }

            // Facial hair.
            if (s.facialHair != FacialHair.None)
            {
                bool stubble = s.facialHair == FacialHair.Stubble;
                int row = stubble ? CharPalette.Blend(s.skin, Color.Lerp(s.skin, s.hairColor, 0.42f)) : s.browRow;
                float shade = stubble ? 0.6f : 0.49f, lift = stubble ? 0.0009f : 0.0032f;
                B.Paint(row, shade, 0f);
                if (s.facialHair == FacialHair.Beard || stubble)
                {
                    // Band along the jaw from ear to ear, closed under the chin.
                    const int n = 25;
                    for (int i = 0; i < n; i++)
                    {
                        float t = (i - (n - 1) * 0.5f) / ((n - 1) * 0.5f), at = Mathf.Abs(t);
                        float yOuter = Mathf.Lerp(-0.965f * ry, earY - 0.01f * hs, Mathf.Pow(at, 1.9f));
                        Ring(yOuter, out float rxo, out _, out _);
                        float xo = Mathf.Sign(t) * Mathf.Min(rxo * 0.985f, rx0 * 0.985f * Mathf.Pow(at, 0.62f));
                        float yInner = Mathf.Lerp(mouthY - 0.016f * hs, eyeY - 0.05f * hs, Mathf.Pow(at, 1.5f));
                        float xi = Mathf.Sign(t) * Mathf.Lerp(0f, rx0 * 0.80f, Mathf.Pow(at, 0.9f));
                        Pts[i] = new Vector2(xo, yOuter);
                        Pts2[i] = new Vector2(Mathf.Abs(xi) > Mathf.Abs(xo) ? xo : xi, Mathf.Max(yInner, yOuter + 0.004f * hs));
                    }
                    if (!stubble) B.DecalStrip(front, Pts, Pts2, n, lift, 5);   // stubble is a tint of the skin itself (see StubbleShade)
                }
                if (s.facialHair == FacialHair.Goatee)
                    B.DecalEllipse(front, 0f, mouthY - 0.034f * hs, 0.022f * hs, 0.022f * hs, 0f, lift, 0.002f * hs, 14, 3);
                if (s.facialHair != FacialHair.Stubble)
                {
                    // Moustache: two tapered strokes from under the nose to past the corners of the mouth.
                    float thick = s.facialHair == FacialHair.Moustache ? 1.2f : 0.9f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int i = 0; i < 6; i++)
                        {
                            float t = i / 5f;
                            Pts[i] = new Vector2(side * Mathf.Lerp(-0.001f * hs, mouthW * 1.12f, t), mouthY + Mathf.Lerp(0.0155f, 0.004f, t * t) * hs);
                        }
                        B.DecalStroke(front, Pts, 6, 0.010f * hs * thick, 0.009f * hs * thick, 0.003f * hs, lift + 0.0004f);
                    }
                }
            }

            AddHair(s);

            if (s.cap)
            {
                // Baseball cap worn backwards (a forward brim would hide the eyes from the game's camera).
                var c = new HairStyle { front = 0.50f, temple = 0.46f, side = 0.40f, back = 0.22f };
                float capTh = 0.034f * hs;
                c.thFront = c.thSide = c.thBack = capTh; c.thTop = capTh;
                B.Paint(s.capRow, 0.75f, 0.16f);
                HairCap(ref c, lod.level == 0 ? 32 : lod.fine ? 20 : 12, lod.level == 0 ? 7 : lod.fine ? 5 : 3);
                B.Push(new Vector3(0f, 0.2f * ry, -(rzB0 * 0.95f + 0.05f * hs)), new Vector3(14f, 0f, 0f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.085f, 0.007f, 0.07f) * hs, lod.fine ? 16 : 6, lod.fine ? 5 : 2);
                B.Pop();
                if (lod.fine) B.Ellipsoid(new Vector3(0f, ry + capTh, 0f), new Vector3(0.012f, 0.006f, 0.012f) * hs, 8, 4);
            }

            if (s.glasses)
            {
                float gz = Front(eyeX, eyeY).z + 0.014f * hs;
                float grx = eyeRx * 1.30f, gry = eyeRy * 1.75f, wire = 0.0030f * hs;
                int seg = lod.fine ? 18 : 7;
                B.Paint(s.glassesRow, 0.7f, 0.1f);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i <= seg; i++)
                    {
                        float a = i * Mathf.PI * 2f / seg;
                        Path[i] = new Vector3(side * eyeX + LoftProfile.SPow(Mathf.Cos(a), 0.8f) * grx, eyeY - 0.001f * hs + LoftProfile.SPow(Mathf.Sin(a), 0.8f) * gry, gz);
                        Radii[i] = new Vector2(wire, wire);
                    }
                    B.Tube(Path, Radii, seg + 1, Vector3.forward, lod.fine ? 5 : 3, CapKind.None, CapKind.None);
                    // Temple arm back to the ear.
                    Path[0] = new Vector3(side * (eyeX + grx), eyeY + 0.004f * hs, gz);
                    Path[1] = new Vector3(side * (earRx + 0.004f * hs), eyeY + 0.006f * hs, gz * 0.35f);
                    Path[2] = new Vector3(side * (earRx + 0.006f * hs), earY + 0.018f * hs, -0.012f * hs);
                    for (int i = 0; i < 3; i++) Radii[i] = new Vector2(wire * 0.9f, wire * 0.9f);
                    B.Tube(Path, Radii, 3, Vector3.up, lod.fine ? 4 : 3, CapKind.Flat, CapKind.Flat);
                }
                Path[0] = new Vector3(-(eyeX - grx), eyeY + 0.005f * hs, gz);
                Path[1] = new Vector3(0f, eyeY + 0.009f * hs, gz + 0.004f * hs);
                Path[2] = new Vector3(eyeX - grx, eyeY + 0.005f * hs, gz);
                for (int i = 0; i < 3; i++) Radii[i] = new Vector2(wire, wire);
                B.Tube(Path, Radii, 3, Vector3.up, lod.fine ? 4 : 3, CapKind.Flat, CapKind.Flat);
            }

            B.Pop();
            return CharMeshCache.Store(key, B.ToMesh("CharHead"));
        }

        // ------------------------------------------------------------------ face

        /// <summary>Upper (sign = 1) or lower (sign = -1) edge of the eye opening at a position across it (-1..1, 1 = outer corner).</summary>
        static float LidY(float u, float sign, float open)
        {
            float arch = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
            float y = sign > 0f ? eyeRy * open * Mathf.Pow(arch, 0.85f) : -eyeRy * 0.70f * Mathf.Pow(arch, 0.9f);
            return y + eyeRy * 0.16f * u;      // the outer corner sits a little higher than the inner one
        }

        /// <summary>
        /// Face for a mood (0 = miserable, 2 = neutral, 4 = delighted), with the eyes open or closed and the mouth in
        /// its resting, half open or wide open shape.
        /// </summary>
        public static Mesh Face(CharacterSpec s, int mood, bool eyesClosed, MouthShape mouth, out long key)
        {
            key = HeadKey(52, s).Add(mood).Add(eyesClosed).Add((int)mouth).Add(s.lipstick).Add(s.whiteRow).Add(s.mouthRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var lod = s.lod;
            Setup(s);
            bool kid = s.stage <= AgeStage.PreTeen, female = s.gender == Gender.Female;
            B.Clear();
            B.Push(SkullCenter(s.body));
            SurfaceFn front = Front;
            B.DecalFacing(Vector3.forward);
            const int n = 11;                                   // points along each lid
            float open = mood == 0 ? 0.74f : mood == 1 ? 0.88f : mood == 4 ? 1.06f : 1f;
            float joy = mood >= 4 ? 0.29f : mood == 3 ? 0.11f : 0f;   // happy eyes: the lower lid rises

            for (int side = -1; side <= 1; side += 2)
            {
                float cx = side * eyeX;
                if (!eyesClosed)
                {
                    // White of the eye.
                    for (int i = 0; i < n; i++)
                    {
                        float u = Mathf.Lerp(-0.975f, 0.975f, i / (float)(n - 1));
                        Pts[i] = new Vector2(cx + side * u * eyeRx, eyeY + LidY(u, 1f, open));
                        Pts2[i] = new Vector2(cx + side * u * eyeRx, eyeY + LidY(u, -1f, open) * (1f - joy * 1.6f));
                    }
                    B.Paint(s.whiteRow, 0.80f, 0f);
                    B.DecalStrip(front, Pts2, Pts, n, 0.0011f, lod.fine ? 3 : 1);

                    // Iris, pupil and highlight. The lids cover what overflows the opening.
                    float ir = eyeRy * 1.04f, ix = cx - side * eyeRx * 0.03f, iy = eyeY + eyeRy * 0.10f;
                    if (lod.fine)
                    {
                        B.Paint(s.darkRow, 0.7f, 0f);
                        B.DecalEllipse(front, ix, iy, ir * 1.09f, ir * 1.09f, 0f, 0.00155f, 0f, 22);
                    }
                    B.Paint(s.irisRow, 1f, 0f);
                    B.DecalEllipse(front, ix, iy, ir, ir, 0f, 0.0019f, 0.0004f, lod.fine ? 20 : 8, lod.fine ? 2 : 1, 1f, 0.12f);
                    B.Paint(s.darkRow, 0.5f, 0f);
                    B.DecalEllipse(front, ix, iy, ir * 0.50f, ir * 0.50f, 0f, 0.0024f, 0f, lod.fine ? 14 : 6);
                    if (lod.fine)
                    {
                        if(lod.level==0)
                        {
                            B.Paint(s.irisRow,.86f,0f);
                            for(int k=0;k<12;k++)
                            {
                                float angle=k*Mathf.PI/6;
                                B.DecalEllipse(front,ix+ir*.715f*Mathf.Cos(angle),iy+ir*.715f*Mathf.Sin(angle),
                                    ir*.123f,ir*.037f,angle,.00232f,0,5);
                            }
                        }
                        B.Paint(s.whiteRow, 0.95f, 0f);
                        B.DecalEllipse(front, ix - ir * 0.42f, iy - ir * 0.35f, ir * 0.10f, ir * 0.10f, 0f, 0.0028f, 0f, 6);
                        B.DecalEllipse(front, ix + eyeRx * 0.16f, iy + ir * 0.36f, ir * 0.24f, ir * 0.24f, 0f, 0.0028f, 0f, 8);
                    }
                }

                // Upper lid: skin from the crease down to the lash line.
                float lidDrop = eyesClosed ? 1f : 0.07f;
                for (int i = 0; i < n; i++)
                {
                    float u = Mathf.Lerp(-1.12f, 1.12f, i / (float)(n - 1)), uc = Mathf.Clamp(u, -1f, 1f);
                    float x = cx + side * u * eyeRx;
                    float upper = LidY(uc, 1f, open), lower = LidY(uc, -1f, open) * (1f - joy * 1.6f);
                    float lash = eyesClosed ? Mathf.Lerp(upper, lower, 0.86f) : upper - eyeRy * lidDrop * Mathf.Sqrt(Mathf.Max(0f, 1f - uc * uc));
                    Pts[i] = new Vector2(x, eyeY + lash);
                    Pts2[i] = new Vector2(x, eyeY + upper + eyeRy * (0.30f + 0.20f * Mathf.Sqrt(Mathf.Max(0f, 1f - uc * uc))));
                }
                B.Paint(s.skinRow, female && s.lipstick ? 0.69f : 0.74f, 0f);
                B.DecalStrip(front, Pts, Pts2, n, 0.0031f, lod.fine ? 2 : 1);
                // Lash line (thicker for women, with a flick at the outer corner).
                B.Paint(s.darkRow, 0.55f, 0f);
                float lw = (female ? 0.0036f : 0.0024f) * hs;
                if (female && !kid) Pts[n - 1] += new Vector2(side * 0.002f * hs, 0.0022f * hs);
                B.DecalStroke(front, Pts, n, lw * 0.5f, lw, lw * (female ? 1.1f : 0.6f), 0.0037f);

                if (!eyesClosed)
                {
                    // Lower lid.
                    for (int i = 0; i < n; i++)
                    {
                        float u = Mathf.Lerp(-1.08f, 1.08f, i / (float)(n - 1)), uc = Mathf.Clamp(u, -1f, 1f);
                        float x = cx + side * u * eyeRx, lower = LidY(uc, -1f, open) * (1f - joy * 1.6f);
                        Pts[i] = new Vector2(x, eyeY + lower + eyeRy * 0.03f);
                        Pts2[i] = new Vector2(x, eyeY + lower - eyeRy * (0.30f + 0.3f * Mathf.Sqrt(Mathf.Max(0f, 1f - uc * uc))));
                    }
                    B.Paint(s.skinRow, 0.745f, 0f);
                    B.DecalStrip(front, Pts2, Pts, n, 0.0031f, lod.fine ? 2 : 1);
                }

                // Brow: its inner end drops when sad, the whole brow lifts when happy.
                float inner = mood == 0 ? 0.0064f : mood == 1 ? 0.0032f : 0f;
                float raise = mood >= 3 ? 0.0026f : 0f;
                if (mouth == MouthShape.WideOpen) raise += side > 0 ? .0035f : .0015f;
                float bw = (kid ? 0.0044f : female ? 0.0049f : 0.0074f) * hs;
                for (int i = 0; i < 7; i++)
                {
                    float t = i / 6f, u = Mathf.Lerp(-1.05f, 1.25f, t);
                    float arch = Mathf.Sin(Mathf.Clamp01(t * 0.9f + 0.05f) * Mathf.PI) * 0.0052f * hs - t * t * 0.0030f * hs;
                    Pts[i] = new Vector2(cx + side * u * eyeRx, browY + arch + (raise + inner * (1f - t) * (1f - t) - inner * 0.5f * t * t) * hs);
                }
                B.Paint(s.browRow, 0.57f, 0f);
                B.DecalStroke(front, Pts, 7, bw * 0.9f, bw, bw * 0.3f, 0.0026f);

                if(lod.fine)
                {
                    // Eyelid fold follows the opening and fades at both corners.
                    for(int k=0;k<9;k++)
                    {
                        float u=k*.20f-.8f;
                        Pts[k]=new Vector2(cx+side*u*eyeRx,eyeY+LidY(u,1f,open)+.0044f*hs);
                    }
                    B.Paint(s.skinRow,.51f,0f);
                    if(!eyesClosed) B.DecalStroke(front,Pts,9,.0003f,.00135f*hs,.0002f,.00365f);
                    if(s.stage>=AgeStage.MiddleAged)
                    {
                        int lines=s.stage==AgeStage.Elder?3:1;
                        for(int k=0;k<lines;k++)
                        {
                            float x=cx+side*eyeRx;
                            Pts[0]=new Vector2(x,eyeY-.001f*k);
                            Pts[1]=new Vector2(x+side*.006f*hs,eyeY+(.002f-.004f*k)*hs);
                            Pts[2]=new Vector2(x+side*.012f*hs,eyeY+(.005f-.007f*k)*hs);
                            B.DecalStroke(front,Pts,3,.0004f,.0013f*hs,.0002f,.0015f);
                        }
                    }
                }

                // Blush.
                float blush = (kid ? 0.55f : female ? 0.36f : 0.14f) + (mood >= 3 ? 0.14f : 0f);
                if (blush > 0.2f)
                {
                    B.Paint(s.blushRow, 0f, 0f);
                    B.DecalEllipse(front, side * 0.046f * hs, eyeY - 0.034f * hs, 0.022f * hs, 0.015f * hs, 0f, 0.0010f, 0f, lod.fine ? 14 : 6, 2, blush * 0.8f, 0f);
                }
            }

            // Mouth.
            float smile = mood == 0 ? -0.9f : mood == 1 ? -0.35f : mood == 2 ? 0.25f : mood == 3 ? 0.7f : 1f;
            float mw = mouthW * (1f + 0.10f * Mathf.Max(0f, smile));
            float gap = mouth == MouthShape.WideOpen ? 0.0135f * hs : mouth == MouthShape.SmallOpen ? 0.0062f * hs : mood >= 4 ? 0.0052f * hs : 0f;
            const int m = 13;
            float lipUp = (kid ? 0.0034f : female ? 0.0050f : 0.0040f) * hs, lipLow = (kid ? 0.0046f : female ? 0.0068f : 0.0054f) * hs;
            // E0: lower edge of the upper lip. E1: upper edge of the lower lip.
            for (int i = 0; i < m; i++)
            {
                float u = Mathf.Lerp(-1f, 1f, i / (float)(m - 1)), arch = 1f - u * u;
                float line = mouthY + smile * 0.0058f * hs * (u * u - 0.35f);
                E0[i] = new Vector2(u * mw, line + gap * 0.42f * arch);
                E1[i] = new Vector2(u * mw, line - gap * 0.58f * arch);
            }
            if (gap > 0f)
            {
                // Inside of the mouth, teeth and tongue.
                B.Paint(s.mouthRow, 0.62f, 0f);
                B.DecalStrip(front, E1, E0, m, 0.0012f, 2);
                float teeth = Mathf.Min(gap * 0.45f, 0.0045f * hs);
                for (int i = 0; i < m; i++)
                {
                    float u = Mathf.Lerp(-0.84f, 0.84f, i / (float)(m - 1)), arch = 1f - u * u;
                    float line = mouthY + smile * 0.0058f * hs * (u * u - 0.35f);
                    E2[i] = new Vector2(u * mw, line + gap * 0.42f * arch + 0.0004f);
                    E3[i] = new Vector2(u * mw, line + gap * 0.42f * arch - teeth * arch);
                }
                B.Paint(s.whiteRow, 0.84f, 0f);
                B.DecalStrip(front, E3, E2, m, 0.0017f, 1);
                if (mouth == MouthShape.WideOpen)
                {
                    B.Paint(s.tongueRow, 0.75f, 0f);
                    B.DecalEllipse(front, 0f, mouthY - smile * 0.002f * hs - gap * 0.36f, mw * 0.46f, gap * 0.24f, 0f, 0.0017f, 0f, 12);
                }
            }
            // Upper lip with a cupid's bow, lower lip fuller in the middle.
            for (int i = 0; i < m; i++)
            {
                float u = Mathf.Lerp(-1f, 1f, i / (float)(m - 1)), arch = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                float bow = 1f - 0.22f * G(u, 0.16f) + 0.10f * G(Mathf.Abs(u) - 0.3f, 0.2f);
                E2[i] = new Vector2(E0[i].x, E0[i].y + lipUp * arch * bow + 0.0003f);
                E3[i] = new Vector2(E1[i].x, E1[i].y - lipLow * Mathf.Pow(arch, 0.8f) - 0.0003f);
            }
            B.Paint(s.lipRow, s.lipstick ? 0.76f : 0.70f, 0f);
            B.DecalStrip(front, E0, E2, m, 0.0021f, lod.fine ? 2 : 1);
            B.Paint(s.lipRow, s.lipstick ? 0.83f : 0.77f, 0f);
            B.DecalStrip(front, E3, E1, m, 0.0021f, lod.fine ? 2 : 1);
            if (gap <= 0f)
            {
                // The line between the lips.
                B.Paint(s.mouthRow, 0.7f, 0f);
                B.DecalStroke(front, E0, m, 0.0008f * hs, 0.0019f * hs, 0.0008f * hs, 0.0026f);
            }

            B.Pop();
            return CharMeshCache.Store(key, B.ToMesh("CharFace"));
        }
    }
}
