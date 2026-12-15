using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Builds the body of a character, one mesh per joint: pelvis, torso (with neck, collar and what is worn on the
    /// back), upper arms, forearms with hands, thighs, shins and shoes. Clothing is modelled as its own layer with
    /// thickness (hems, sleeves, cuffs and belts stand proud of what is underneath) and flat details (buttons,
    /// pockets, prints, lapels) are laid on the cloth surface. Meshes are cached by the parameters that shape them.
    /// </summary>
    public static class CharBodyMeshes
    {
        static readonly MeshBuilder B = new MeshBuilder();
        static readonly LoftProfile P = new LoftProfile(), Q = new LoftProfile();
        static readonly Vector3[] Path = new Vector3[16];
        static readonly Vector2[] Radii = new Vector2[16];
        static readonly Vector2[] Pts = new Vector2[24], Pts2 = new Vector2[24];

        const int PartTorso = 1, PartPelvis = 2, PartUpperArm = 3, PartForearm = 4, PartThigh = 5, PartShin = 6, PartFoot = 7;

        static MeshKey BodyKey(int part, CharacterSpec s)
        {
            return MeshKey.Begin(part).Add(s.lod.level).Add((int)s.stage).Add((int)s.gender).Add(s.build).Add(s.topBand).Add(s.bottomBand);
        }

        static float TopThickness(TopKind top)
        {
            switch (top)
            {
                case TopKind.Hoodie: return 0.018f;
                case TopKind.Blazer: return 0.014f;
                case TopKind.Scrubs: case TopKind.Pajama: return 0.010f;
                case TopKind.DressTop: return 0.006f;
                default: return 0.008f;
            }
        }

        static bool LongLegs(CharacterSpec s) => s.bottom == BottomKind.Trousers || s.bottom == BottomKind.Jeans;
        static bool SkirtLike(CharacterSpec s) => s.bottom == BottomKind.Skirt || s.bottom == BottomKind.Dress;

        // ------------------------------------------------------------------ torso

        static void TorsoProfile(CharacterSpec s, LoftProfile p, out float hemY)
        {
            var b = s.body;
            float sc = b.height / 1.8f, T = b.torsoLen;
            float hem;
            if (s.tucked) hem = 0.012f;
            else if (s.top == TopKind.Blazer) hem = 0.105f * sc;
            else if (s.top == TopKind.Hoodie) hem = 0.085f * sc;
            else if (s.top == TopKind.DressTop) hem = 0.03f * sc;
            else hem = 0.07f * sc;
            hem = Mathf.Min(hem, b.waistUp + b.thighR * 0.5f);
            hemY = -hem;
            float k = Mathf.Clamp01(hem / (b.waistUp + 0.02f));
            p.Clear();
            p.Add(hemY, Mathf.Lerp(b.waistRx, b.hipRx, k * 0.9f), Mathf.Lerp(b.waistRz, b.hipRz, k * 0.8f) + b.belly * 0.8f, Mathf.Lerp(b.waistRz, b.hipRz * 1.05f, k * 0.9f), 2.5f);
            p.Add(T * 0.07f, b.waistRx, b.waistRz + b.belly, b.waistRz, 2.5f);
            float mid = Mathf.Lerp(b.waistRz, b.chestRz, 0.6f);
            p.Add(T * 0.34f, Mathf.Lerp(b.waistRx, b.chestRx, 0.62f), mid + b.belly * 0.5f + b.bust * 0.4f, mid, 2.5f);
            p.Add(T * 0.60f, b.chestRx, b.chestRz + b.bust, b.chestRz * 0.97f, 2.4f);
            p.Add(b.shoulderY, b.shoulderHalf * 0.97f, b.chestRz * 0.84f + b.bust * 0.3f, b.chestRz * 0.9f, 2.3f);
            p.Add(T - 0.02f * sc, b.shoulderHalf * 0.6f, b.chestRz * 0.62f, b.chestRz * 0.68f, 2.1f);
            p.Add(T + 0.008f * sc, b.neckR * 1.3f, b.neckR * 1.25f, b.neckR * 1.25f, 2f);
            p.Inflate(TopThickness(s.top));
        }

        public static Mesh Torso(CharacterSpec s, bool carrying, out long key)
        {
            bool pack = s.backpack && carrying;
            key = BodyKey(PartTorso, s).Add((int)s.top).Add(s.tucked).Add(s.print).Add(s.topRow).Add(s.topTrimRow).Add(s.skinRow)
                .Add(s.shirtRow).Add(s.tieRow).Add(pack).Add(pack ? s.bagRow : 0).Add(s.whiteRow).Add(s.darkRow).Add((int)s.outfit).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, T = b.torsoLen;
            bool female = s.gender == Gender.Female;
            B.Clear();
            TorsoProfile(s, P, out float hemY);
            SurfaceFn front = P.Front, back = P.Back;

            B.SetBand(s.topRow, s.topBand, hemY, 0.6f);
            B.SetBand(s.bottomRow, s.bottomBand, hemY - 0.3f, 0.6f);
            B.Paint(s.topRow, 0.75f, 0.10f);
            B.Gradient(hemY, -0.07f, T * 0.45f, 0f);
            B.Loft(P, lod.radTorso, lod.sub, CapKind.Flat, CapKind.Flat);

            // Neck.
            B.Paint(s.skinRow, 0.72f, 0.06f);
            Q.Clear();
            Q.Add(T - 0.03f * sc, b.neckR * 1.12f, b.neckR * 1.1f);
            Q.Add(T + b.neckLen * 0.5f, b.neckR, b.neckR);
            Q.Add(T + b.neckLen + 0.05f * sc, b.neckR * 0.96f, b.neckR * 0.96f);
            B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.None);

            bool collar = s.top == TopKind.Polo || s.top == TopKind.Shirt || s.top == TopKind.Pajama || s.top == TopKind.Blazer;
            bool vNeck = s.top == TopKind.Scrubs || s.top == TopKind.DressTop || s.top == TopKind.Blazer;
            if (collar)
            {
                // Collar: a band wrapped around the neck, open at the front, leaning outwards.
                int n = lod.fine ? 11 : 7;
                float r = b.neckR + 0.02f * sc + (s.top == TopKind.Blazer ? 0.004f : 0f);
                for (int i = 0; i < n; i++)
                {
                    float az = Mathf.Lerp(24f, 336f, i / (float)(n - 1)) * Mathf.Deg2Rad;
                    float frontness = Mathf.Pow(Mathf.Abs(Mathf.Cos(az * 0.5f)), 3f);
                    Path[i] = new Vector3(Mathf.Sin(az) * r, T + 0.014f * sc - 0.016f * sc * frontness, Mathf.Cos(az) * r * 1.02f);
                    Radii[i] = new Vector2(0.007f * sc, (0.019f + 0.012f * frontness) * sc);
                }
                B.Paint(s.top == TopKind.Blazer ? s.shirtRow : (s.outfit == OutfitKind.SchoolUniform ? s.topTrimRow : s.topRow), 0.8f, 0.08f);
                B.Tube(Path, Radii, n, Vector3.up, lod.fine ? 6 : 4, CapKind.Apex, CapKind.Apex, 2f, -28f);
            }
            else
            {
                // Ribbed crew neck.
                Q.Clear();
                float rib = s.top == TopKind.Hoodie ? 0.012f : 0.004f;
                Q.Add(T - 0.006f * sc, b.neckR + 0.032f * sc + rib, b.neckR + 0.03f * sc + rib);
                Q.Add(T + 0.010f * sc, b.neckR + 0.022f * sc + rib, b.neckR + 0.021f * sc + rib);
                Q.Add(T + 0.018f * sc, b.neckR + 0.009f * sc, b.neckR + 0.009f * sc);
                B.Paint(s.top == TopKind.Hoodie ? s.topRow : s.topTrimRow, 0.72f, 0.08f);
                B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.Flat);
            }

            const float lift = 0.0035f;
            B.DecalFacing(Vector3.forward);
            if (vNeck)
            {
                bool blazer = s.top == TopKind.Blazer;
                float w = (blazer ? 0.055f : 0.042f) * sc, d = (blazer ? 0.15f : 0.075f) * sc, y0 = T - 0.012f * sc;
                // Opening of the neckline: skin, or the shirt worn under a blazer.
                Pts[0] = new Vector2(-w, y0); Pts[1] = new Vector2(-w * 0.5f, y0 - d * 0.5f); Pts[2] = new Vector2(0f, y0 - d);
                Pts[3] = new Vector2(w * 0.5f, y0 - d * 0.5f); Pts[4] = new Vector2(w, y0); Pts[5] = new Vector2(0f, y0 + 0.006f * sc);
                B.Paint(blazer ? s.shirtRow : s.skinRow, blazer ? 0.8f : 0.7f, 0f);
                B.DecalPoly(front, Pts, 6, lift);
                if (lod.fine || blazer)
                {
                    // Lapels / neckline trim.
                    B.Paint(s.topTrimRow, 0.7f, 0f);
                    float lw = blazer ? 0.026f * sc : 0.009f * sc;
                    B.DecalLine(front, new Vector2(-w - lw * 0.3f, y0 + 0.004f), new Vector2(0f, y0 - d - lw * 0.2f), lw, lift + 0.0012f, 4);
                    B.DecalLine(front, new Vector2(w + lw * 0.3f, y0 + 0.004f), new Vector2(0f, y0 - d - lw * 0.2f), lw, lift + 0.0012f, 4);
                }
                if (blazer && !female)
                {
                    // Tie.
                    float tw = 0.014f * sc;
                    Pts[0] = new Vector2(-tw * 0.7f, y0 - 0.004f); Pts[1] = new Vector2(-tw, y0 - d * 0.75f); Pts[2] = new Vector2(0f, y0 - d * 0.97f);
                    Pts[3] = new Vector2(tw, y0 - d * 0.75f); Pts[4] = new Vector2(tw * 0.7f, y0 - 0.004f);
                    B.Paint(s.tieRow, 0.75f, 0f);
                    B.DecalPoly(front, Pts, 5, lift + 0.0008f, 0.002f);
                }
                if (blazer && lod.fine)
                {
                    B.Paint(s.darkRow, 0.6f, 0f);
                    B.DecalEllipse(front, 0f, y0 - d - 0.03f * sc, 0.008f * sc, 0.008f * sc, 0f, lift, 0.003f, 7);
                    B.DecalEllipse(front, 0f, y0 - d - 0.075f * sc, 0.008f * sc, 0.008f * sc, 0f, lift, 0.003f, 7);
                }
            }

            if (s.top == TopKind.Polo || s.top == TopKind.Shirt || s.top == TopKind.Pajama)
            {
                // Placket and buttons.
                float y0 = T - 0.03f * sc, len = s.top == TopKind.Polo ? 0.085f * sc : (y0 - hemY - 0.01f);
                B.Paint(s.topRow, 0.64f, 0f);
                B.DecalLine(front, new Vector2(0f, y0), new Vector2(0f, y0 - len), 0.02f * sc, lift, lod.fine ? 6 : 3);
                if (lod.fine)
                {
                    int buttons = s.top == TopKind.Polo ? 2 : 4;
                    B.Paint(s.top == TopKind.Pajama ? s.topTrimRow : s.whiteRow, 0.78f, 0f);
                    for (int i = 0; i < buttons; i++)
                    {
                        float y = y0 - len * (i + 0.5f) / buttons;
                        B.DecalEllipse(front, 0f, y, 0.0065f * sc, 0.0065f * sc, 0f, lift + 0.001f, 0.0025f, 6);
                    }
                    {
                        // Chest pocket on the wearer's left.
                        float px = -b.chestRx * 0.5f, py = T * 0.62f, pw = 0.03f * sc, ph = 0.034f * sc;
                        Pts[0] = new Vector2(px - pw, py + ph); Pts[1] = new Vector2(px - pw, py - ph * 0.7f); Pts[2] = new Vector2(px, py - ph);
                        Pts[3] = new Vector2(px + pw, py - ph * 0.7f); Pts[4] = new Vector2(px + pw, py + ph);
                        B.Paint(s.topRow, 0.66f, 0f);
                        B.DecalPoly(front, Pts, 5, lift);
                    }
                }
            }
            else if (s.top == TopKind.Scrubs && lod.fine)
            {
                float px = -b.chestRx * 0.48f, py = T * 0.6f, pw = 0.034f * sc, ph = 0.036f * sc;
                Pts[0] = new Vector2(px - pw, py + ph); Pts[1] = new Vector2(px - pw, py - ph); Pts[2] = new Vector2(px + pw, py - ph); Pts[3] = new Vector2(px + pw, py + ph);
                B.Paint(s.topRow, 0.64f, 0f);
                B.DecalPoly(front, Pts, 4, lift);
            }
            else if (s.top == TopKind.Hoodie)
            {
                // Hood resting on the upper back, kangaroo pocket and drawstrings.
                B.Paint(s.topRow, 0.7f, 0.12f);
                B.Push(new Vector3(0f, T - 0.012f * sc, -(b.chestRz * 0.62f + 0.03f * sc)), new Vector3(-24f, 0f, 0f));
                B.Ellipsoid(Vector3.zero, new Vector3(0.1f * sc, 0.05f * sc, 0.058f * sc), lod.radLimb, lod.fine ? 6 : 4);
                B.Pop();
                float y1 = T * 0.30f, y0 = Mathf.Max(hemY + 0.03f * sc, T * 0.04f), w0 = b.waistRx * 0.62f, w1 = b.waistRx * 0.42f;
                Pts[0] = new Vector2(-w0, y0); Pts[1] = new Vector2(w0, y0); Pts[2] = new Vector2(w1, y1); Pts[3] = new Vector2(-w1, y1);
                B.Paint(s.topRow, 0.66f, 0f);
                B.DecalPoly(front, Pts, 4, lift);
                if (lod.fine)
                {
                    B.Paint(s.whiteRow, 0.74f, 0f);
                    B.DecalLine(front, new Vector2(-0.022f * sc, T - 0.02f * sc), new Vector2(-0.026f * sc, T - 0.1f * sc), 0.006f * sc, lift, 3);
                    B.DecalLine(front, new Vector2(0.022f * sc, T - 0.02f * sc), new Vector2(0.026f * sc, T - 0.085f * sc), 0.006f * sc, lift, 3);
                }
            }

            if (s.top == TopKind.TShirt && s.print != 0)
            {
                float py = T * 0.56f, r = 0.048f * sc;
                B.Paint(s.print == 4 ? s.topTrimRow : s.whiteRow, 0.76f, 0f);
                if (s.print == 1) B.DecalEllipse(front, 0f, py, r, r, 0f, lift, 0f, lod.fine ? 14 : 8);
                else if (s.print == 2)
                {
                    for (int i = 0; i < 10; i++)
                    {
                        float a = (90f + i * 36f) * Mathf.Deg2Rad, rr = i % 2 == 0 ? r * 1.15f : r * 0.5f;
                        Pts[i] = new Vector2(Mathf.Cos(a) * rr, py + Mathf.Sin(a) * rr);
                    }
                    B.DecalPoly(front, Pts, 10, lift);
                }
                else if (s.print == 3)
                {
                    // Heart outline.
                    for (int i = 0; i < 14; i++)
                    {
                        float a = i * Mathf.PI * 2f / 14f, sn = Mathf.Sin(a);
                        float hx = 16f * sn * sn * sn, hy = 13f * Mathf.Cos(a) - 5f * Mathf.Cos(2f * a) - 2f * Mathf.Cos(3f * a) - Mathf.Cos(4f * a);
                        Pts[i] = new Vector2(hx * r / 15f, py + (hy + 2.5f) * r / 15f);
                    }
                    B.DecalPoly(front, Pts, 14, lift);
                }
                else
                {
                    // Band around the chest.
                    Q.Clear();
                    for (int i = 0; i < 3; i++)
                    {
                        var ring = P.AtY(py - 0.03f * sc + i * 0.03f * sc);
                        Q.Add(ring.y, ring.rx + 0.002f, ring.rzF + 0.002f, ring.rzB + 0.002f, ring.n, ring.cx, ring.cz);
                    }
                    B.Paint(s.topTrimRow, 0.76f, 0.10f);
                    B.Loft(Q, lod.radTorso, 1, CapKind.None, CapKind.None);
                }
            }

            if (s.top == TopKind.DressTop)
            {
                // Sash at the waist.
                Q.Clear();
                for (int i = 0; i < 2; i++)
                {
                    var ring = P.AtY(T * 0.06f + i * 0.028f * sc);
                    Q.Add(ring.y, ring.rx + 0.004f, ring.rzF + 0.004f, ring.rzB + 0.004f, ring.n, ring.cx, ring.cz);
                }
                B.Paint(s.topTrimRow, 0.74f, 0.10f);
                B.Loft(Q, lod.radTorso, 1, CapKind.Flat, CapKind.Flat);
            }

            if (pack)
            {
                float th = TopThickness(s.top);
                float bz = -(b.chestRz + th + 0.048f * sc), by = T * 0.47f;
                B.Paint(s.bagRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(0f, by, bz), new Vector3(0.108f * sc, 0.135f * sc, 0.055f * sc), 5f, lod.fine ? 12 : 8, lod.fine ? 8 : 5);
                B.Paint(s.bagTrimRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(0f, by - 0.045f * sc, bz - 0.05f * sc), new Vector3(0.075f * sc, 0.06f * sc, 0.022f * sc), 5f, lod.fine ? 10 : 6, lod.fine ? 6 : 4);
                // Straps over the shoulders.
                B.Paint(s.bagTrimRow, 0.72f, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    float x0 = side * b.shoulderHalf * 0.62f, x1 = side * b.chestRx * 0.78f;
                    B.DecalFacing(Vector3.forward);
                    B.DecalLine(front, new Vector2(x0, T - 0.03f * sc), new Vector2(x1, T * 0.3f), 0.024f * sc, lift + 0.002f, lod.fine ? 5 : 3);
                    B.DecalFacing(Vector3.back);
                    B.DecalLine(back, new Vector2(-x0, T - 0.03f * sc), new Vector2(-x0, T * 0.62f), 0.024f * sc, lift + 0.002f, 2);
                }
                B.DecalFacing(Vector3.forward);
            }
            return CharMeshCache.Store(key, B.ToMesh("CharTorso"));
        }

        // ------------------------------------------------------------------ pelvis

        public static Mesh Pelvis(CharacterSpec s, out long key)
        {
            key = BodyKey(PartPelvis, s).Add((int)s.bottom).Add(s.belt).Add(s.bottomRow).Add(s.bottomTrimRow).Add(s.beltRow).Add(s.metalRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f;
            float crotch = -b.thighR * 0.95f;
            B.Clear();
            B.SetBand(s.bottomRow, s.bottomBand, -0.45f, 0.6f);
            B.SetBand(s.topRow, s.topBand, -0.25f, 0.6f);
            P.Clear();
            P.Add(crotch, b.hipRx * 0.60f, b.hipRz * 0.62f, b.hipRz * 0.66f, 2.3f);
            P.Add(crotch * 0.45f, b.hipRx * 0.95f, b.hipRz * 0.94f, b.hipRz * 1.0f, 2.4f);
            P.Add(0.015f, b.hipRx, b.hipRz, b.hipRz * 1.07f, 2.5f);
            P.Add(b.waistUp * 0.6f, Mathf.Lerp(b.hipRx, b.waistRx, 0.65f), Mathf.Lerp(b.hipRz, b.waistRz, 0.65f) + b.belly * 0.7f, Mathf.Lerp(b.hipRz, b.waistRz, 0.65f), 2.5f);
            P.Add(b.waistUp + 0.03f * sc, b.waistRx, b.waistRz + b.belly, b.waistRz, 2.5f);
            P.Inflate(0.006f);
            B.Paint(s.bottomRow, 0.74f, 0.10f);
            B.Loft(P, lod.radTorso, lod.sub, CapKind.Apex, CapKind.Flat, 0.02f * sc);

            SurfaceFn front = P.Front, back = P.Back;
            if (s.belt)
            {
                float y0 = b.waistUp * 0.72f;
                Q.Clear();
                for (int i = 0; i < 2; i++)
                {
                    var ring = P.AtY(y0 + i * 0.03f * sc);
                    Q.Add(ring.y, ring.rx + 0.005f, ring.rzF + 0.005f, ring.rzB + 0.005f, ring.n, ring.cx, ring.cz);
                }
                B.Paint(s.beltRow, 0.75f, 0.10f);
                B.Loft(Q, lod.radTorso, 1, CapKind.Flat, CapKind.Flat);
                if (lod.fine)
                {
                    Vector3 c = P.Front(0f, y0 + 0.015f * sc);
                    B.Paint(s.metalRow, 0.8f, 0.10f);
                    B.RoundedBox(c + new Vector3(0f, 0f, 0.006f), new Vector3(0.017f * sc, 0.014f * sc, 0.005f), 5f, 8, 4);
                }
            }
            if (lod.fine && !SkirtLike(s))
            {
                // Front pocket openings and back pockets.
                B.Paint(s.bottomTrimRow, 0.7f, 0f);
                B.DecalFacing(Vector3.forward);
                for (int side = -1; side <= 1; side += 2)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float t = i / 4f;
                        Pts[i] = new Vector2(side * Mathf.Lerp(b.hipRx * 0.5f, b.hipRx * 0.9f, t), Mathf.Lerp(b.waistUp * 0.62f, b.waistUp * 0.12f, t * t));
                    }
                    B.DecalStroke(front, Pts, 5, 0.006f, 0.006f, 0.006f, 0.003f);
                }
                B.DecalFacing(Vector3.back);
                for (int side = -1; side <= 1; side += 2)
                {
                    float px = side * b.hipRx * 0.45f, py = b.waistUp * 0.2f, pw = 0.036f * sc, ph = 0.04f * sc;
                    Pts[0] = new Vector2(px - pw, py + ph); Pts[1] = new Vector2(px - pw, py - ph * 0.6f); Pts[2] = new Vector2(px, py - ph);
                    Pts[3] = new Vector2(px + pw, py - ph * 0.6f); Pts[4] = new Vector2(px + pw, py + ph);
                    B.DecalPoly(back, Pts, 5, 0.003f);
                }
                B.DecalFacing(Vector3.forward);
            }
            return CharMeshCache.Store(key, B.ToMesh("CharPelvis"));
        }

        // ------------------------------------------------------------------ arms

        public static Mesh UpperArm(CharacterSpec s, out long key)
        {
            key = BodyKey(PartUpperArm, s).Add((int)s.top).Add(s.longSleeves).Add(s.topRow).Add(s.topTrimRow).Add(s.skinRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            float U = b.upperArm, th = TopThickness(s.top);
            B.Clear();
            B.SetBand(s.topRow, s.topBand, -0.45f, 0.6f);
            P.Clear();
            P.Add(-U - b.elbowR * 0.3f, b.elbowR * 0.8f, b.elbowR * 0.8f);
            P.Add(-U, b.elbowR, b.elbowR);
            P.Add(-U * 0.5f, Mathf.Lerp(b.elbowR, b.armR, 0.65f), Mathf.Lerp(b.elbowR, b.armR, 0.7f));
            P.Add(-U * 0.12f, b.armR * 1.05f, b.armR * 1.05f);
            P.Add(b.armR * 0.3f, b.armR * 0.98f, b.armR * 0.98f);
            if (s.longSleeves)
            {
                P.Inflate(th);
                B.Paint(s.topRow, 0.75f, 0.10f);
                B.Loft(P, lod.radLimb, lod.sub, CapKind.Apex, CapKind.Apex, b.elbowR * 0.45f, b.armR * 0.75f);
            }
            else
            {
                B.Paint(s.skinRow, 0.74f, 0.08f);
                B.Loft(P, lod.radLimb, lod.sub, CapKind.Apex, CapKind.Apex, b.elbowR * 0.45f, b.armR * 0.75f);
                // Short sleeve: a wider shell over the shoulder that ends in an open hem.
                float cut = s.top == TopKind.DressTop ? 0.34f : 0.52f;
                Q.Clear();
                var r0 = P.AtY(-U * cut);
                Q.Add(-U * cut, r0.rx + th + 0.008f, r0.rzF + th + 0.008f);
                Q.Add(-U * cut * 0.5f, b.armR * 1.03f + th + 0.004f, b.armR * 1.03f + th + 0.004f);
                Q.Add(b.armR * 0.3f, b.armR * 0.98f + th + 0.002f, b.armR * 0.98f + th + 0.002f);
                B.Paint(s.topRow, 0.75f, 0.10f);
                B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Apex, 0f, b.armR * 0.8f);
                if (lod.fine && s.top == TopKind.Polo)
                {
                    Q.Clear();
                    Q.Add(-U * cut - 0.001f, r0.rx + th + 0.011f, r0.rzF + th + 0.011f);
                    Q.Add(-U * cut + 0.016f, r0.rx + th + 0.011f, r0.rzF + th + 0.011f);
                    B.Paint(s.topTrimRow, 0.75f, 0.10f);
                    B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Flat);
                }
            }
            return CharMeshCache.Store(key, B.ToMesh("CharUpperArm"));
        }

        /// <summary>Forearm and hand. <paramref name="side"/>: -1 = left, +1 = right. The right hand may carry a bag.</summary>
        public static Mesh Forearm(CharacterSpec s, int side, bool carrying, out long key)
        {
            CarryKind carry = carrying && side > 0 ? s.carry : CarryKind.None;
            key = BodyKey(PartForearm, s).Add(side).Add((int)s.top).Add(s.longSleeves).Add(s.topRow).Add(s.topTrimRow).Add(s.skinRow).Add(s.shirtRow)
                .Add((int)carry).Add(carry != CarryKind.None ? s.bagRow : 0).Add(s.metalRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            float F = b.foreArm, th = TopThickness(s.top), sc = b.height / 1.8f;
            B.Clear();
            B.SetBand(s.topRow, s.topBand, -0.45f, 0.6f);
            P.Clear();
            P.Add(-F, b.wristR * 0.86f, b.wristR * 1.05f);
            P.Add(-F * 0.42f, Mathf.Lerp(b.wristR, b.elbowR, 0.85f), Mathf.Lerp(b.wristR, b.elbowR, 0.9f));
            P.Add(-0.012f, b.elbowR, b.elbowR);
            if (s.longSleeves)
            {
                P.Inflate(th);
                B.Paint(s.topRow, 0.75f, 0.10f);
                B.Loft(P, lod.radLimb, lod.sub, CapKind.Flat, CapKind.Apex, 0f, b.elbowR * 0.7f);
                // Cuff.
                var w = P.Key(0);
                Q.Clear();
                Q.Add(-F - 0.004f, w.rx + 0.004f, w.rzF + 0.004f);
                Q.Add(-F + 0.024f * sc, w.rx + 0.005f, w.rzF + 0.005f);
                B.Paint(s.top == TopKind.Blazer ? s.shirtRow : s.topTrimRow, 0.76f, 0.10f);
                B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Flat);
            }
            else
            {
                B.Paint(s.skinRow, 0.74f, 0.08f);
                B.Loft(P, lod.radLimb, lod.sub, CapKind.None, CapKind.Apex, 0f, b.elbowR * 0.7f);
            }

            // Hand: a mitten with slightly curled fingers plus a thumb pointing forwards.
            B.PushMirror(side < 0);
            float hw = b.handW, hl = b.hand;
            Q.Clear();
            Q.Add(-F - hl, hw * 0.26f, hw * 0.50f, hw * 0.50f, 2.6f, -0.012f * sc);
            Q.Add(-F - hl * 0.62f, hw * 0.36f, hw * 0.88f, hw * 0.84f, 2.6f, -0.006f * sc);
            Q.Add(-F - hl * 0.26f, hw * 0.40f, hw * 0.92f, hw * 0.88f, 2.6f, -0.002f * sc);
            Q.Add(-F + 0.008f, b.wristR * 0.84f, b.wristR * 1.02f, b.wristR * 1.02f, 2.2f);
            B.Paint(s.skinRow, 0.74f, 0.08f);
            B.Loft(Q, lod.fine ? 10 : 6, lod.sub, CapKind.Apex, CapKind.None, hw * 0.22f);
            if (lod.fine)
                B.Capsule(new Vector3(-0.002f, -F - hl * 0.2f, hw * 0.72f), new Vector3(-0.009f * sc, -F - hl * 0.62f, hw * 1.22f), hw * 0.27f, hw * 0.21f, 6, 1);

            if (carry == CarryKind.Briefcase)
            {
                float top = -F - hl * 0.72f - 0.035f * sc;
                Path[0] = new Vector3(0f, top, -0.04f * sc); Path[1] = new Vector3(0f, top + 0.034f * sc, -0.028f * sc);
                Path[2] = new Vector3(0f, top + 0.034f * sc, 0.028f * sc); Path[3] = new Vector3(0f, top, 0.04f * sc);
                for (int i = 0; i < 4; i++) Radii[i] = new Vector2(0.006f * sc, 0.006f * sc);
                B.Paint(s.darkRow, 0.7f, 0.10f);
                B.Tube(Path, Radii, 4, Vector3.right, 5, CapKind.Flat, CapKind.Flat);
                B.Paint(s.bagRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(0f, top - 0.105f * sc, 0f), new Vector3(0.036f * sc, 0.11f * sc, 0.165f * sc), 7f, lod.fine ? 12 : 8, lod.fine ? 8 : 5);
                B.Paint(s.metalRow, 0.8f, 0.10f);
                B.RoundedBox(new Vector3(0.036f * sc, top - 0.03f * sc, 0f), new Vector3(0.005f, 0.012f * sc, 0.02f * sc), 5f, 6, 4);
            }
            else if (carry == CarryKind.Handbag)
            {
                float grip = -F - hl * 0.7f, top = grip - 0.12f * sc;
                for (int k = -1; k <= 1; k += 2)
                {
                    Path[0] = new Vector3(0f, top, k * 0.06f * sc); Path[1] = new Vector3(0f, top + 0.07f * sc, k * 0.045f * sc); Path[2] = new Vector3(0f, grip + 0.004f, k * 0.004f);
                    for (int i = 0; i < 3; i++) Radii[i] = new Vector2(0.005f * sc, 0.005f * sc);
                    B.Paint(s.bagTrimRow, 0.72f, 0.10f);
                    B.Tube(Path, Radii, 3, Vector3.right, 5, CapKind.Flat, CapKind.Apex);
                }
                B.Paint(s.bagRow, 0.75f, 0.14f);
                B.RoundedBox(new Vector3(0f, top - 0.07f * sc, 0f), new Vector3(0.04f * sc, 0.078f * sc, 0.105f * sc), 4.5f, lod.fine ? 12 : 8, lod.fine ? 8 : 5);
                B.Paint(s.metalRow, 0.8f, 0.10f);
                B.RoundedBox(new Vector3(0.04f * sc, top - 0.03f * sc, 0f), new Vector3(0.005f, 0.01f * sc, 0.014f * sc), 5f, 6, 4);
            }
            B.Pop();
            return CharMeshCache.Store(key, B.ToMesh("CharForearm"));
        }

        // ------------------------------------------------------------------ legs

        /// <summary>Thigh. Skirts and dresses are split in two halves that ride on the thighs, so they follow sitting and walking.</summary>
        public static Mesh Thigh(CharacterSpec s, int side, out long key)
        {
            bool skirt = SkirtLike(s);
            key = BodyKey(PartThigh, s).Add(skirt ? side : 0).Add((int)s.bottom).Add(s.skirtLen).Add(s.bottomRow).Add(s.bottomTrimRow).Add(s.skinRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            float L = b.thighLen, sc = b.height / 1.8f;
            bool longLegs = LongLegs(s);
            B.Clear();
            B.SetBand(s.bottomRow, s.bottomBand, -0.45f, 0.6f);
            P.Clear();
            P.Add(-L - b.kneeR * 0.35f, b.kneeR * 0.82f, b.kneeR * 0.86f, b.kneeR * 0.8f);
            P.Add(-L, b.kneeR, b.kneeR * 1.03f, b.kneeR * 0.98f);
            P.Add(-L * 0.55f, Mathf.Lerp(b.kneeR, b.thighR, 0.6f), Mathf.Lerp(b.kneeR, b.thighR, 0.62f), Mathf.Lerp(b.kneeR, b.thighR, 0.62f));
            P.Add(-L * 0.12f, b.thighR, b.thighR, b.thighR * 1.04f);
            P.Add(b.thighR * 0.35f, b.thighR * 0.86f, b.thighR * 0.86f, b.thighR * 0.9f);
            if (longLegs)
            {
                P.Inflate(s.bottom == BottomKind.Jeans ? 0.007f : 0.010f);
                B.Paint(s.bottomRow, 0.74f, 0.10f);
            }
            else B.Paint(s.skinRow, 0.74f, 0.08f);
            B.Loft(P, lod.radLimb, lod.sub, CapKind.Apex, CapKind.Apex, b.kneeR * 0.4f, b.thighR * 0.5f);

            if (s.bottom == BottomKind.Shorts)
            {
                float len = L * (s.stage <= AgeStage.PreTeen ? 0.6f : 0.72f);
                Q.Clear();
                var r0 = P.AtY(-len);
                Q.Add(-len, r0.rx + 0.022f * sc, r0.rzF + 0.022f * sc, r0.rzB + 0.022f * sc);
                Q.Add(-len * 0.5f, Mathf.Lerp(r0.rx, b.thighR, 0.6f) + 0.016f * sc, Mathf.Lerp(r0.rzF, b.thighR, 0.6f) + 0.016f * sc, Mathf.Lerp(r0.rzB, b.thighR, 0.6f) + 0.016f * sc);
                Q.Add(b.thighR * 0.3f, b.thighR * 0.9f + 0.01f, b.thighR * 0.9f + 0.01f, b.thighR * 0.94f + 0.01f);
                B.Paint(s.bottomRow, 0.74f, 0.10f);
                B.Gradient(-len, -0.06f, -len + 0.03f, 0f);
                B.Loft(Q, lod.radLimb, lod.sub, CapKind.Flat, CapKind.Apex, 0f, b.thighR * 0.5f);
            }
            else if (skirt)
            {
                // Built for the right leg (the body centre is at x = -hipHalf) and mirrored for the left one.
                B.PushMirror(side < 0);
                float len = s.skirtLen * L;
                float flare = s.stage == AgeStage.Elder ? 1.12f : 1.24f;
                Q.Clear();
                for (int i = 0; i < 4; i++)
                {
                    float t = 1f - i / 3f;                 // 1 at the hem, 0 at the waist
                    float y = Mathf.Lerp(0.035f * sc, -len, t);
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    float R = Mathf.Lerp(b.hipRx + 0.012f, b.hipRx * flare + 0.02f * sc, e);
                    float D = Mathf.Lerp(b.hipRz + 0.012f, b.hipRz * (flare + 0.08f) + 0.016f * sc, e);
                    Q.Add(y, R * 0.5f + 0.008f, D, D * 1.03f, 3.2f, R * 0.5f - b.hipHalf - 0.006f);
                }
                B.Paint(s.bottomRow, 0.74f, 0.10f);
                B.Gradient(-len, -0.08f, -len * 0.5f, 0f);
                B.Loft(Q, lod.radLimb + 2, lod.sub, CapKind.Flat, CapKind.Apex, 0f, 0.012f);
                B.Pop();
            }
            return CharMeshCache.Store(key, B.ToMesh("CharThigh"));
        }

        /// <summary>Shin. At the cheap level of detail the shoe is part of this mesh (no ankle joint).</summary>
        public static Mesh Shin(CharacterSpec s, out long key)
        {
            key = BodyKey(PartShin, s).Add((int)s.bottom).Add(s.socks).Add((int)s.shoes).Add(s.bottomRow).Add(s.bottomTrimRow).Add(s.skinRow)
                .Add(s.sockRow).Add(s.shoeRow).Add(s.soleRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;

            var b = s.body; var lod = s.lod;
            float S = b.shinLen, sc = b.height / 1.8f;
            bool longLegs = LongLegs(s);
            B.Clear();
            B.SetBand(s.bottomRow, s.bottomBand, -0.45f, 0.6f);
            P.Clear();
            P.Add(-S - 0.012f * sc, b.ankleR * 0.95f, b.ankleR * 0.95f, b.ankleR * 0.98f);
            P.Add(-S * 0.86f, b.ankleR, b.ankleR * 0.95f, b.ankleR * 1.05f);
            P.Add(-S * 0.55f, Mathf.Lerp(b.ankleR, b.calfR, 0.75f), Mathf.Lerp(b.ankleR, b.calfR, 0.7f) * 0.92f, Mathf.Lerp(b.ankleR, b.calfR, 0.8f) * 1.08f);
            P.Add(-S * 0.28f, b.calfR, b.calfR * 0.92f, b.calfR * 1.12f);
            P.Add(-0.02f * sc, b.kneeR * 0.98f, b.kneeR * 1.02f, b.kneeR * 0.98f);
            bool bareAnkle = s.shoes == ShoeKind.Flat || s.shoes == ShoeKind.Slipper || !s.socks;
            if (longLegs)
            {
                // Bare ankle or sock showing under the hem.
                Q.Clear();
                Q.Add(-S - 0.012f * sc, b.ankleR * 0.96f, b.ankleR * 0.96f);
                Q.Add(-S + 0.06f * sc, b.ankleR * 1.0f, b.ankleR * 1.0f);
                B.Paint(bareAnkle ? s.skinRow : s.sockRow, 0.74f, 0.08f);
                B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.None);

                float hem = -S + 0.04f * sc;
                float loose = s.bottom == BottomKind.Jeans ? 0.008f : 0.012f;
                var h = P.AtY(hem);
                Q.Clear();
                Q.Add(hem, h.rx + loose + 0.008f, h.rzF + loose + 0.012f, h.rzB + loose + 0.006f);
                for (int i = 2; i < P.Count; i++) { var k = P.Key(i); Q.Add(k.y, k.rx + loose, k.rzF + loose, k.rzB + loose); }
                B.Paint(s.bottomRow, 0.74f, 0.10f);
                B.Gradient(hem, -0.07f, hem + 0.08f, 0f);
                B.Loft(Q, lod.radLimb, lod.sub, CapKind.Flat, CapKind.Apex, 0f, b.kneeR * 0.75f);
                if (lod.fine && s.bottom == BottomKind.Jeans)
                {
                    // Rolled cuff.
                    var c0 = Q.Key(0);
                    Q.Clear();
                    Q.Add(hem - 0.002f, c0.rx + 0.006f, c0.rzF + 0.006f, c0.rzB + 0.006f);
                    Q.Add(hem + 0.032f * sc, c0.rx + 0.004f, c0.rzF + 0.002f, c0.rzB + 0.005f);
                    B.Paint(s.bottomTrimRow, 0.75f, 0.10f);
                    B.Loft(Q, lod.radLimb, 1, CapKind.Flat, CapKind.Flat);
                }
            }
            else
            {
                B.Paint(s.skinRow, 0.74f, 0.08f);
                B.Loft(P, lod.radLimb, lod.sub, CapKind.None, CapKind.Apex, 0f, b.kneeR * 0.75f);
                if (!bareAnkle)
                {
                    float top = -S + (s.stage <= AgeStage.PreTeen || s.outfit == OutfitKind.SchoolUniform ? 0.11f : 0.075f) * sc;
                    var a = P.AtY(top);
                    Q.Clear();
                    Q.Add(-S - 0.012f * sc, b.ankleR + 0.004f, b.ankleR + 0.004f);
                    Q.Add(top, a.rx + 0.005f, a.rzF + 0.005f, a.rzB + 0.005f);
                    B.Paint(s.sockRow, 0.74f, 0.08f);
                    B.Loft(Q, lod.radLimb, 1, CapKind.None, CapKind.Flat);
                }
            }
            if (!lod.fine)
            {
                B.Push(new Vector3(0f, -S, 0f));
                AddShoe(B, s);
                B.Pop();
            }
            return CharMeshCache.Store(key, B.ToMesh("CharShin"));
        }

        public static Mesh Foot(CharacterSpec s, out long key)
        {
            key = BodyKey(PartFoot, s).Add((int)s.shoes).Add(s.shoeRow).Add(s.soleRow).Add(s.skinRow).Value;
            var cached = CharMeshCache.Acquire(key);
            if (cached != null) return cached;
            B.Clear();
            AddShoe(B, s);
            return CharMeshCache.Store(key, B.ToMesh("CharFoot"));
        }

        /// <summary>Shoe in ankle space: the sole rests at y = -ankleH, the toe points to +z.</summary>
        static void AddShoe(MeshBuilder m, CharacterSpec s)
        {
            var b = s.body; var lod = s.lod;
            float sc = b.height / 1.8f, Lf = b.footLen, w = b.footW;
            float soleT = (s.shoes == ShoeKind.Sneaker ? 0.022f : s.shoes == ShoeKind.Slipper ? 0.012f : 0.013f) * sc;
            float hScale = s.shoes == ShoeKind.Sneaker ? 1f : s.shoes == ShoeKind.Dress ? 0.86f : s.shoes == ShoeKind.Flat ? 0.5f : 0.9f;
            float wScale = s.shoes == ShoeKind.Slipper ? 1.12f : s.shoes == ShoeKind.Dress ? 0.94f : 1f;
            int radial = lod.fine ? 12 : 6;
            float ground = -b.ankleH;

            // Sole (the loft's +y is turned towards the toe, its front faces the ground).
            m.Push(new Vector3(0f, ground + soleT * 0.5f, 0f), new Vector3(90f, 0f, 0f));
            Q.Clear();
            Q.Add(-0.27f * Lf, w * 0.72f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(-0.12f * Lf, w * 0.90f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(0.25f * Lf, w * 1.02f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(0.54f * Lf, w * 1.0f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            Q.Add(0.69f * Lf, w * 0.70f * wScale, soleT * 0.5f, soleT * 0.5f, 3.5f);
            m.Paint(s.shoes == ShoeKind.Sneaker ? s.soleRow : s.shoeRow, s.shoes == ShoeKind.Sneaker ? 0.75f : 0.5f, 0.10f);
            m.Loft(Q, radial, 1, CapKind.Apex, CapKind.Apex, 0.012f * sc, 0.014f * sc);
            m.Pop();

            if (s.shoes == ShoeKind.Dress && lod.fine)
            {
                m.Paint(s.shoeRow, 0.45f, 0.10f);
                m.RoundedBox(new Vector3(0f, ground + soleT * 0.5f - 0.001f, -0.17f * Lf), new Vector3(w * 0.78f, soleT * 0.5f + 0.004f * sc, 0.1f * Lf), 5f, 8, 4);
            }

            // Upper.
            m.Push(new Vector3(0f, ground + soleT, 0f), new Vector3(90f, 0f, 0f));
            Q.Clear();
            float low = 0.004f;
            Q.Add(-0.26f * Lf, w * 0.68f * wScale, low, 0.054f * sc * hScale, 2.3f);
            Q.Add(-0.10f * Lf, w * 0.85f * wScale, low, 0.062f * sc * hScale, 2.3f);
            Q.Add(0.12f * Lf, w * 0.93f * wScale, low, 0.058f * sc * hScale, 2.3f);
            Q.Add(0.36f * Lf, w * 0.97f * wScale, low, 0.042f * sc * Mathf.Lerp(hScale, 1f, 0.5f), 2.3f);
            Q.Add(0.56f * Lf, w * 0.90f * wScale, low, 0.032f * sc * Mathf.Lerp(hScale, 1f, 0.5f), 2.3f);
            Q.Add(0.67f * Lf, w * 0.64f * wScale, low, 0.022f * sc, 2.3f);
            m.Paint(s.shoeRow, 0.75f, 0.14f);
            m.Loft(Q, radial, lod.fine ? 2 : 1, CapKind.Apex, CapKind.Apex, 0.012f * sc, 0.012f * sc);
            m.Pop();

            if (s.shoes == ShoeKind.Flat)
            {
                // Top of the foot showing in a low-cut shoe.
                m.Paint(s.skinRow, 0.74f, 0.08f);
                m.Ellipsoid(new Vector3(0f, ground + soleT + 0.026f * sc, 0.1f * Lf), new Vector3(w * 0.78f, 0.03f * sc, 0.26f * Lf), lod.fine ? 8 : 5, lod.fine ? 5 : 3);
            }
            else if (s.shoes == ShoeKind.Sneaker && lod.fine)
            {
                // Toe bumper and tongue/laces.
                m.Paint(s.soleRow, 0.76f, 0.12f);
                m.Ellipsoid(new Vector3(0f, ground + soleT + 0.010f * sc, 0.6f * Lf), new Vector3(w * 0.74f, 0.018f * sc, 0.085f * Lf), 8, 4);
                m.Push(new Vector3(0f, ground + soleT + 0.05f * sc, 0.17f * Lf), new Vector3(24f, 0f, 0f));
                m.Ellipsoid(Vector3.zero, new Vector3(w * 0.42f, 0.01f * sc, 0.13f * Lf), 8, 4);
                m.Pop();
            }
            else if (s.shoes == ShoeKind.Slipper && lod.fine)
            {
                m.Paint(s.whiteRow, 0.74f, 0.12f);
                m.Ellipsoid(new Vector3(0f, ground + soleT + 0.042f * sc, 0.2f * Lf), new Vector3(w * 0.5f, 0.014f * sc, 0.07f * Lf), 8, 4);
            }
        }
    }
}
