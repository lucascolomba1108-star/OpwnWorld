using UnityEngine;
using static OpwnWorld.Game.Kit;
using static OpwnWorld.Game.Surfaces;

namespace OpwnWorld.Game
{
    /// <summary>The furniture models. Every builder works in metres, with the floor at y = 0 and the front at -Z.</summary>
    public static partial class FurnitureBuilder
    {
        static Color Hex(string hex) => MaterialCache.Hex(hex);

        // ------------------------------------------------------------------ shared pieces

        static void TableLamp(Kit k, Vector3 pos, float h, Color shade)
        {
            k.Lathe(pos, Prof(0f, 0f, 0.055f, 0f, 0.055f, 0.01f, 0.02f, 0.03f, 0.014f, h * 0.55f), Ceramic(Pal.Cream), 10, default, 50f);
            float y = h * 0.52f, sh = h * 0.48f;
            k.Lathe(pos + V(0f, y, 0f), Prof(0.09f, 0f, 0.06f, sh), Fabric(shade), 12);
            k.Lathe(pos + V(0f, y, 0f), Prof(0.057f, sh, 0.087f, 0f), Glow(Pal.Warm), 12);
            k.Cyl(pos + V(0f, y + sh - 0.02f, 0f), 0.056f, 0.004f, Glow(Pal.Warm), 12);
        }

        static void NightstandBody(Kit k, Vector3 pos, float w, float d, Material wood, Material wood2, int salt)
        {
            using (k.At(pos))
            {
                Props.Feet(k, w, d, 0.1f, wood2, 0.022f, 0.05f);
                k.Box(V(0,.425f,0),w+.012f,.012f,d+.012f,Metal(Pal.Brass));
                k.Slab(V(0f, 0.1f, 0f), w, 0.36f, d, 0.025f, 0.012f, wood);
                Props.Front(k, V(0f, 0.36f, -d * 0.5f), w - 0.05f, 0.14f, wood2, Metal(Pal.Brass), 1);
                Props.Front(k, V(0f, 0.2f, -d * 0.5f), w - 0.05f, 0.14f, wood2, Metal(Pal.Brass), 1);
                TableLamp(k, V(-w * 0.14f, 0.46f, d * 0.12f), 0.34f, k.Pick(Pal.Fabrics, salt));
                Props.BookStack(k, V(w * 0.2f, 0.46f, -d * 0.12f), salt + 3, 12f);
            }
        }

        static void SofaBody(Kit k, float X, float Z, float zc, Color fabricC, float backH, int salt)
        {
            Material fab = Fabric(fabricC), dark = Fabric(Pal.Shade(fabricC, 0.86f)), light = Fabric(Pal.Shade(fabricC, 1.08f));
            Material wood = Wood(k.Pick(Pal.Woods, salt));
            using (k.At(V(0f, 0f, zc)))
            {
                Props.Feet(k, X, Z, 0.09f, wood, 0.03f, 0.08f);
                float aw = 0.17f, iw = X - aw * 2f;
                k.RBox(V(0f, 0.09f, 0f), X, 0.2f, Z, 0.05f, dark);
                for (int sx = -1; sx <= 1; sx += 2) k.RBox(V(sx * (X * 0.5f - aw * 0.5f), 0.09f, 0f), aw, 0.5f, Z, 0.075f, fab, 2);
                k.RBox(V(0f, 0.25f, Z * 0.5f - 0.1f), iw + 0.04f, backH - 0.25f, 0.2f, 0.08f, fab, 2);
                int n = Mathf.Max(1, Mathf.RoundToInt(iw / 0.7f));
                float cw = iw / n;
                for (int i = 0; i < n; i++)
                {
                    float x = (i - (n - 1) * 0.5f) * cw;
                    k.Cushion(V(x, 0.28f, -0.09f), cw - 0.012f, 0.15f, Z - 0.22f, light, 0.4f, 0.22f);
                    var seam=Fabric(Pal.Shade(fabricC,.78f));
                    k.Rod(V(x-cw*.43f,.349f,-Z*.5f+.014f),V(x+cw*.43f,.349f,-Z*.5f+.014f),.007f,seam,5);
                    for(int j=-1;j<=1;j+=2)
                        k.Ball(V(x+j*cw*.185f,.61f,Z*.5f-.341f),.033f,seam,7,4);
                    k.CushionAt(V(x, 0.6f, Z * 0.5f - 0.27f), cw - 0.03f, 0.13f, 0.34f, light, 0.6f, 0.3f, Pitch(-78f));
                }
                k.CushionAt(V(-iw * 0.5f + 0.16f, 0.53f, -0.04f), 0.3f, 0.1f, 0.3f, Fabric(k.Pick(Pal.Accents, salt + 1)), 1f, 0.5f, Rot(-62f, 24f, 0f));
                if (n > 1) k.CushionAt(V(iw * 0.5f - 0.17f, 0.52f, -0.02f), 0.28f, 0.1f, 0.28f, Fabric(k.Pick(Pal.Fabrics, salt + 2)), 1f, 0.5f, Rot(-62f, -20f, 0f));
                if (k.Chance(salt + 3, 0.6f))
                    k.Drape(V(X * 0.5f - aw * 0.5f, 0.595f, 0.02f), aw + 0.015f, 0.36f, 0.2f, Fabric(k.Pick(Pal.Fabrics, salt + 4)), 0.05f, 6, 0.008f, 0.004f, default, 0.07f);
            }
        }

        /// <summary>Table top on four tapered legs with an apron; centred on the frame origin.</summary>
        static void TableFrame(Kit k, float tx, float tz, float h, Material top, Material legs, bool round)
        {
            if (round)
            {
                float r = tx * 0.5f;
                k.Lathe(V(0f, h - 0.04f, 0f), Prof(0f, 0f, r - 0.012f, 0f, r, 0.012f, r, 0.028f, r - 0.012f, 0.04f, 0f, 0.04f), top, 20, default, 50f);
                k.Lathe(V(0f, 0f, 0f), Prof(0f, 0f, r * 0.55f, 0f, r * 0.55f, 0.012f, 0.05f, 0.045f, 0.035f, h * 0.45f, 0.04f, h - 0.1f, 0.1f, h - 0.04f), legs, 12, default, 50f);
                return;
            }
            k.Slab(V(0f, h - 0.04f, 0f), tx, 0.04f, tz, 0.035f, 0.012f, top);
            float lx = tx * 0.5f - 0.06f, lz = tz * 0.5f - 0.06f;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    k.Rod(V(sx * lx, h - 0.04f, sz * lz), V(sx * lx, 0f, sz * lz), 0.026f, legs, 8, 0.017f, false, false);
            k.Box(V(0f, h - 0.11f, -lz), lx * 2f, 0.07f, 0.02f, legs); k.Box(V(0f, h - 0.11f, lz), lx * 2f, 0.07f, 0.02f, legs);
            k.Box(V(-lx, h - 0.11f, 0f), 0.02f, 0.07f, lz * 2f, legs); k.Box(V(lx, h - 0.11f, 0f), 0.02f, 0.07f, lz * 2f, legs);
        }

        // ------------------------------------------------------------------ bedroom and living room

        static void Bed(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float WX = c.S - Margin * 2f, LZ = c.L - Margin * 2f, hz = LZ * 0.5f;
                bool wide = WX > 1.3f;
                float bw = wide ? Mathf.Min(WX - 0.46f, 1.6f) : WX - 0.03f;
                float bx = wide ? -WX * 0.5f + bw * 0.5f + 0.015f : 0f;
                Color woodC = k.Pick(Pal.Woods, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f));
                Color quiltC = c.owner == "player" ? Pal.Blue : k.Pick(Pal.Fabrics, 2);
                Material quilt = Fabric(quiltC), linen = Fabric(Pal.Linen), cream = Fabric(Pal.Cream);
                using (k.At(V(bx, 0f, 0f)))
                {
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            k.Cyl(V(sx * (bw * 0.5f - 0.07f), 0f, sz * (hz - 0.08f)), 0.028f, 0.1f, wood2, 8, 0.038f);
                    k.Slab(V(0f, 0.1f, 0f), bw, 0.17f, LZ - 0.04f, 0.04f, 0.015f, wood);
                    float hbZ = hz - 0.04f;
                    int head = k.Int(3, 3);
                    if (head == 0) k.RBox(V(0f, 0.1f, hbZ), bw, 0.82f, 0.07f, 0.035f, wood2, 2);
                    else if (head == 1)
                    {
                        k.RBox(V(0f, 0.1f, hbZ), bw, 0.8f, 0.06f, 0.03f, wood2);
                        int n = wide ? 3 : 2;
                        float pw = (bw - 0.1f) / n;
                        for (int i = 0; i < n; i++)
                            k.CushionAt(V((i - (n - 1) * 0.5f) * pw, 0.64f, hbZ - 0.05f), pw - 0.02f, 0.07f, 0.42f, Fabric(Pal.Shade(quiltC, 0.85f)), 0.5f, 0.3f, ToFront);
                    }
                    else
                    {
                        k.RBox(V(0f, 0.8f, hbZ), bw, 0.08f, 0.06f, 0.03f, wood2);
                        for (int sx = -1; sx <= 1; sx += 2) k.Cyl(V(sx * (bw * 0.5f - 0.03f), 0.1f, hbZ), 0.03f, 0.74f, wood2, 8);
                        int n = Mathf.Max(3, Mathf.RoundToInt(bw / 0.11f));
                        for (int i = 1; i < n; i++) k.Cyl(V(-bw * 0.5f + bw * i / n, 0.27f, hbZ), 0.012f, 0.55f, wood2, 6);
                    }
                    k.RBox(V(0f, 0.1f, -hz + 0.03f), bw, 0.3f, 0.05f, 0.025f, wood2);

                    float mw = bw - 0.07f, ml = LZ - 0.16f;
                    k.RBox(V(0f, 0.27f, -0.005f), mw, 0.17f, ml, 0.06f, linen);
                    float ql = ml * 0.64f, qz = -ml * 0.5f + ql * 0.5f - 0.012f;
                    k.Drape(V(0f, 0.452f, qz), bw - 0.05f, ql, 0.13f, quilt, 0.06f, 14, 0.012f, 0.008f, default, 0.12f);
                    for(int j=-1;j<=1;j+=2)
                    {
                        k.Box(V(j*(mw*.5f-.064f),.455f,qz),.013f,.004f,ql-.045f,cream);
                        for(int i=0;i<6;i++)
                            k.Box(V(j*(mw*.5f-.099f),.456f,qz+ql*(i-2.5f)/7),.034f,.003f,.034f,cream,Yaw(45));
                    }
                    k.RBoxAt(V(0f, 0.468f, qz + ql * 0.5f - 0.06f), bw - 0.06f, 0.036f, 0.15f, 0.017f, linen);
                    k.Box(V(0f, 0.4525f, qz - ql * 0.2f), bw - 0.12f, 0.003f, 0.07f, Fabric(Pal.Shade(quiltC, 1.14f)));
                    k.Box(V(0f, 0.4525f, qz - ql * 0.32f), bw - 0.12f, 0.003f, 0.025f, Fabric(Pal.Shade(quiltC, 0.86f)));

                    int pillows = wide ? 2 : 1;
                    float pw2 = wide ? (mw - 0.1f) * 0.5f : Mathf.Min(0.6f, mw - 0.14f);
                    for (int i = 0; i < pillows; i++)
                    {
                        float x = (i - (pillows - 1) * 0.5f) * (pw2 + 0.05f);
                        k.Cushion(V(x, 0.44f, ml * 0.5f - 0.2f), pw2, 0.11f, 0.34f, cream, 1f, 0.4f, Yaw(i == 0 ? 4f : -5f));
                    }
                    k.CushionAt(V(mw * 0.12f, 0.53f, ml * 0.5f - 0.42f), 0.27f, 0.1f, 0.27f, Fabric(k.Pick(Pal.Accents, 5)), 1f, 0.5f, Rot(-58f, 14f, 0f));
                    if (c.owner == "player") Props.Teddy(k, V(-mw * 0.2f, 0.455f, qz + ql * 0.18f), 190f, 0.2f, Hex("#C89A6A"));
                    else
                    {
                        k.RBox(V(0f, 0.455f, -ml * 0.5f + 0.2f), mw * 0.8f, 0.05f, 0.24f, 0.022f, Fabric(k.Pick(Pal.Fabrics, 7)));
                        Props.BookStack(k, V(mw * 0.2f, 0.455f, qz + ql * 0.15f), 9, 20f);
                    }
                }
                if (wide)
                {
                    float left = bx + bw * 0.5f + 0.03f, nw = WX * 0.5f - left;
                    if (nw > 0.3f)
                    {
                        NightstandBody(k, V(left + nw * 0.5f, 0f, hz - 0.24f), Mathf.Min(nw, 0.44f), 0.4f, wood, wood2, 11);
                        k.Slab(V(left + nw * 0.5f, 0f, hz - 1.0f), Mathf.Min(nw, 0.4f), 0.012f, 0.7f, 0.05f, 0.004f, Fabric(k.Pick(Pal.Fabrics, 12)));
                        for (int i = 0; i < 2; i++)
                            k.Cushion(V(left + nw * 0.5f - 0.06f + i * 0.12f, 0.012f, hz - 0.92f), 0.09f, 0.05f, 0.2f, Fabric(Pal.Pink), 0.8f, 0.6f, Yaw(i == 0 ? -6f : 8f), 8, 4);
                    }
                }
            }
        }

        static void Nightstand(Kit k, Ctx c)
        {
            Color woodC = k.Pick(Pal.Woods, 1);
            NightstandBody(k, V(0f, 0f, c.d * 0.5f - Margin - 0.24f), Mathf.Min(c.w - 0.3f, 0.56f), 0.44f, Wood(woodC), Wood(Pal.Shade(woodC, 0.84f)), 3);
        }

        static Color Upholstery(Kit k, Ctx c, int salt)
        {
            if (c.Medical) return Hex("#447A80");
            if (c.place=="library" || c.place=="bookstore") return Hex("#38655B");
            if (c.place=="palace" || c.place=="jewelry" || c.place=="hotel")
                return salt==1 ? Hex("#B38C5D") : Hex("#E1C69D");
            if (c.place=="parliament" || c.place=="courthouse") return Hex("#75353F");
            if (c.Office || c.place=="central_bank") return Hex("#34465B");
            if (c.place=="venue") return Hex("#853448");
            return k.Pick(Pal.Fabrics, salt);
        }

        static void Sofa(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, Z = Mathf.Min(c.S - Margin * 2f, 0.92f);
                SofaBody(k, X, Z, c.S * 0.5f - Margin - Z * 0.5f, Upholstery(k,c,1), 0.82f, 2);
            }
        }

        static void Armchair(Kit k, Ctx c)
        {
            float X = Mathf.Min(c.w - Margin * 2f, 0.88f), Z = Mathf.Min(c.d - Margin * 2f, 0.88f);
            SofaBody(k, X, Z, c.d * 0.5f - Margin - Z * 0.5f, Upholstery(k,c,4), 0.95f, 6);
        }

        static void DiningChair(Kit k, Ctx c)
        {
            Color woodC = k.Pick(Pal.Woods, 1);
            bool matched = c.place=="parliament" || c.place=="courthouse" || c.Medical || c.Office;
            Props.Chair(k, V(0f, 0f, 0.04f), 0f, Wood(matched ? Hex("#614634") : woodC),
                Fabric(Upholstery(k,c,2)), matched ? 1 : k.Int(3, 3), 1.08f);
        }

        static void Table_(Kit k, Ctx c)
        {
            if (c.School) { TeacherDesk(k, c); return; }
            using (LongFrame(k, c))
            {
                float L = c.L, S = c.S;
                Color woodC = k.Pick(Pal.Woods, 1);
                Material top = Wood(woodC), legs = Wood(Pal.Shade(woodC, 0.85f));
                Color chairC = k.Chance(2, 0.4f) ? k.Pick(Pal.Accents, 3) : Pal.Shade(woodC, 0.92f);
                Material chairWood = Wood(chairC), pad = Fabric(k.Pick(Pal.Fabrics, 4));
                Material plate = Ceramic(Pal.White), glass = Ceramic(Pal.GlassBlue);
                int style = k.Int(5, 3);
                if (c.place=="library" || c.place=="bookstore" || c.Office || c.place=="palace" || c.place=="coworking")
                {
                    float width = L-.18f;
                    TableFrame(k, width, .76f, .75f, top, legs, false);
                    k.Box(V(0,.75f,0),.45f,.018f,.3f,Fabric(Pal.Red));
                    for (int sign=-1;sign<=1;sign+=2)
                    {
                        k.Box(V(sign*.105f,.768f,0),.2f,.018f,.28f,Paper(Pal.Paper));
                        for (int row=0;row<5;row++)
                            k.Box(V(sign*.105f,.786f,row*.035f-.07f),.15f,.002f,.007f,Paper(Pal.GlassBlue));
                    }
                    if (width>1.1f)
                    {
                        Props.BookStack(k,V(.41f,.75f,.05f),8,12f);
                        TableLamp(k,V(-.4f,.75f,.15f),.4f,Pal.GlassBlue);
                    }
                    else Props.Mug(k,V(.27f,.75f,.2f),plate);
                    return;
                }
                if (L < 1.5f)
                {
                    bool round = c.Eatery || k.Chance(6, 0.5f);
                    TableFrame(k, 0.6f, 0.6f, 0.74f, top, legs, round);
                    Props.Stool(k, V(-0.28f, 0f, -0.28f), pad, chairWood);
                    Props.Stool(k, V(0.28f, 0f, 0.28f), pad, chairWood);
                    if (c.Eatery) k.Drape(V(0f, 0.742f, 0f), 0.62f, 0.62f, 0.16f, Fabric(k.Chance(7, 0.5f) ? Pal.Red : Pal.White), 0.31f, 8, 0.012f, 0.006f, default, 0.07f);
                    float y = c.Eatery ? 0.746f : 0.74f;
                    Props.PlaceSetting(k, V(-0.13f, y, -0.13f), 45f, plate, glass);
                    Props.PlaceSetting(k, V(0.13f, y, 0.13f), 225f, plate, glass);
                    if (style == 0) Props.Vase(k, V(0.1f, y, -0.12f), 0.22f, 8); else Props.FruitBowl(k, V(0.11f, y, -0.12f), 0.07f, 8);
                    return;
                }
                bool big = S >= 1.5f;
                float tx = big ? L - 1.0f : L - 0.84f, tz = big ? S - 1.0f : Mathf.Min(S - 0.24f, 0.74f);
                bool roundBig = big && Mathf.Abs(tx - tz) < 0.05f;
                TableFrame(k, tx, tz, 0.75f, top, legs, roundBig);
                float cy = 0.75f;
                float ex = L * 0.5f - Margin - 0.2f;
                Props.Chair(k, V(-ex, 0f, 0f), -90f, chairWood, pad, style);
                Props.Chair(k, V(ex, 0f, 0f), 90f, chairWood, pad, style);
                Props.PlaceSetting(k, V(-tx * 0.5f + 0.17f, cy, 0f), -90f, plate, glass);
                Props.PlaceSetting(k, V(tx * 0.5f - 0.17f, cy, 0f), 90f, plate, glass);
                if (big)
                {
                    int n = roundBig ? 1 : Mathf.Max(1, Mathf.FloorToInt(tx / 0.6f));
                    float ez = S * 0.5f - Margin - 0.2f;
                    for (int i = 0; i < n; i++)
                    {
                        float x = (i - (n - 1) * 0.5f) * (tx / n);
                        Props.Chair(k, V(x, 0f, -ez), 180f, chairWood, pad, style);
                        Props.Chair(k, V(x, 0f, ez), 0f, chairWood, pad, style);
                        Props.PlaceSetting(k, V(x, cy, -tz * 0.5f + 0.17f), 180f, plate, glass);
                        Props.PlaceSetting(k, V(x, cy, tz * 0.5f - 0.17f), 0f, plate, glass);
                    }
                }
                if (k.Chance(9, 0.5f))
                    k.Slab(V(0f, cy, 0f), Mathf.Min(0.7f, tx * 0.5f), 0.004f, Mathf.Min(0.26f, tz * 0.4f), 0.02f, 0.001f, Fabric(k.Pick(Pal.Fabrics, 10)));
                if (style == 0) Props.Vase(k, V(0f, cy + 0.004f, 0f), 0.3f, 11); else Props.FruitBowl(k, V(0f, cy + 0.004f, 0f), 0.11f, 11);
            }
        }

        static void TeacherDesk(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = Mathf.Min(c.L - 0.36f, 1.7f), dz = -0.12f;
                Color woodC = k.Pick(Pal.Woods, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f));
                k.Slab(V(0f, 0.7f, dz), X, 0.04f, 0.6f, 0.03f, 0.012f, wood);
                for(int j=-1;j<=1;j+=2)
                    k.Box(V(j*(X*.5f-.05f),.026f,dz),.049f,.052f,.54f,Metal(Pal.Iron));
                k.Box(V(0,.693f,dz-.299f),X-.045f,.014f,.008f,Metal(Pal.Brass));
                k.Box(V(0f, 0.1f, dz - 0.26f), X - 0.08f, 0.6f, 0.025f, wood2);
                for (int sx = -1; sx <= 1; sx += 2) k.Box(V(sx * (X * 0.5f - 0.05f), 0f, dz), 0.035f, 0.7f, 0.52f, wood2);
                k.Panel(V(0f, 0.42f, dz - 0.2725f), X - 0.3f, 0.36f, 0.012f, 0.02f, 0.005f, wood, 2);
                float y = 0.74f;
                Props.BookStack(k, V(-X * 0.5f + 0.2f, y, dz + 0.05f), 2, 10f);
                k.Ball(V(-X * 0.5f + 0.2f, y + 0.14f, dz + 0.05f), 0.075f, Food(Pal.Fruits[1]), 8, 5);
                Props.Mug(k, V(X * 0.5f - 0.14f, y, dz + 0.16f), Ceramic(k.Pick(Pal.Accents, 3)), 40f);
                for (int i = 0; i < 3; i++)
                    k.Rod(V(X * 0.5f - 0.14f, y + 0.04f, dz + 0.16f), V(X * 0.5f - 0.15f + i * 0.02f, y + 0.17f, dz + 0.15f + i * 0.012f), 0.004f, Plastic(Pal.Accents[(i * 3 + 2) % 8]), 4);
                for (int i = 0; i < 3; i++) k.Box(V(0.08f + i * 0.012f, y + i * 0.004f, dz - 0.05f), 0.21f, 0.004f, 0.29f, Paper(Pal.Paper), Yaw(-8f + i * 9f));
                if (X > 1.2f)
                {
                    Props.Laptop(k, V(-0.22f, y, dz + 0.02f), 180f, Plastic(Pal.Steel), 5);
                    k.PolyX(V(X * 0.5f - 0.52f, y, dz - 0.2f), new[] { new Vector2(-0.035f, 0f), new Vector2(0.035f, 0f), new Vector2(0f, 0.06f) }, 0.24f, 0f, Metal(Pal.Brass));
                }
                Props.Chair(k, V(0f, 0f, c.S * 0.5f - Margin - 0.23f), 0f, wood2, Fabric(k.Pick(Pal.Fabrics, 6)), k.Int(7, 3));
            }
        }

        static void Desk(Kit k, Ctx c)
        {
            if (c.School || c.raw.Contains("school") || c.raw.Contains("student")) { SchoolDesk(k, c); return; }
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, zd = c.S * 0.5f - Margin - 0.25f;
                Color woodC = k.Pick(Pal.Woods, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f)), brass = Metal(Pal.Brass);
                k.Slab(V(0f, 0.71f, zd), X, 0.035f, 0.5f, 0.025f, 0.01f, wood);
                float px = -X * 0.5f + 0.18f;
                k.RBox(V(px, 0.03f, zd), 0.32f, 0.68f, 0.46f, 0.015f, wood2);
                for (int i = 0; i < 3; i++) Props.Front(k, V(px, 0.15f + i * 0.215f, zd - 0.23f), 0.28f, 0.19f, wood, brass, 0);
                k.Box(V(X * 0.5f - 0.03f, 0f, zd), 0.035f, 0.71f, 0.46f, wood2);
                k.Box(V(0.14f, 0.3f, zd + 0.22f), X - 0.4f, 0.38f, 0.02f, wood2);
                float y = 0.745f;
                if (k.Chance(2, 0.5f)) Props.Laptop(k, V(0.1f, y, zd - 0.04f), 180f, Plastic(Pal.Steel), 3);
                else
                {
                    Props.Monitor(k, V(0.1f, y, zd + 0.1f), 0f, 0.42f, Plastic(Pal.Black), 3);
                    Props.Keyboard(k, V(0.1f, y, zd - 0.13f), 0f, Plastic(Pal.Cream));
                }
                Props.DeskLamp(k, V(-X * 0.5f + 0.12f, y, zd + 0.13f), 200f, Metal(k.Pick(Pal.Accents, 4)));
                Props.BookStack(k, V(X * 0.5f - 0.14f, y, zd + 0.12f), 5, 80f);
                Props.Mug(k, V(-X * 0.5f + 0.3f, y, zd - 0.12f), Ceramic(k.Pick(Pal.Accents, 6)), 200f);
                Props.Chair(k, V(0.1f, 0f, -c.S * 0.5f + Margin + 0.26f), 180f, wood2, Fabric(k.Pick(Pal.Fabrics, 7)), k.Int(8, 3), 0.95f);
            }
        }

        static void SchoolDesk(Kit k, Ctx c)
        {
            Material tube = Metal(k.Chance(1, 0.5f) ? Pal.Iron : Pal.Steel), topM = Wood(Pal.Pine);
            Color seatC = k.Pick(Pal.Accents, 2);
            Material seat = Plastic(seatC);
            k.Slab(V(0f, 0.66f, 0.17f), 0.6f, 0.028f, 0.42f, 0.03f, 0.008f, topM);
            k.Box(V(0f, 0.53f, 0.19f), 0.5f, 0.012f, 0.32f, tube);
            k.OBox(V(-0.08f, 0.542f, 0.19f), 0.2f, 0.03f, 0.26f, Paper(k.Pick(Pal.Books, 3)), Yaw(180f));
            k.OBox(V(0.13f, 0.542f, 0.19f), 0.17f, 0.045f, 0.24f, Paper(k.Pick(Pal.Books, 4)), Yaw(180f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = sx * 0.27f;
                k.Tube(0.014f, tube, 0.06f, V(x, 0.66f, 0.33f), V(x, 0.02f, 0.36f), V(x, 0.02f, -0.38f));
                k.Rod(V(x, 0.02f, -0.2f), V(sx * 0.16f, 0.42f, -0.2f), 0.013f, tube, 6, -1f, false, false);
                k.Rod(V(x, 0.53f, 0.05f), V(x, 0.66f, 0.05f), 0.012f, tube, 6, -1f, false, false);
                k.Rod(V(sx * 0.13f, 0.43f, -0.35f), V(sx * 0.13f, 0.78f, -0.4f), 0.012f, tube, 6, -1f, false, true);
            }
            k.Slab(V(0f, 0.42f, -0.2f), 0.36f, 0.03f, 0.34f, 0.05f, 0.01f, seat, default, 2);
            k.RBoxAt(V(0f, 0.7f, -0.385f), 0.34f, 0.17f, 0.026f, 0.012f, seat, 1, Pitch(-7f));
            float y = 0.688f;
            k.Box(V(-0.08f, y, 0.16f), 0.17f, 0.008f, 0.23f, Paper(k.Pick(Pal.Books, 5)), Yaw(k.Range(6, -12f, 12f)));
            k.Box(V(-0.08f, y + 0.008f, 0.16f), 0.15f, 0.003f, 0.21f, Paper(Pal.Paper), Yaw(k.Range(6, -12f, 12f)));
            k.Pill(V(0.1f, y + 0.006f, 0.08f), V(0.2f, y + 0.006f, 0.13f), 0.005f, Plastic(Pal.Yellow), 5);
            k.RBox(V(0.14f, y, 0.26f), 0.16f, 0.03f, 0.06f, 0.012f, Fabric(k.Pick(Pal.Accents, 7)));
            if (k.Chance(8, 0.75f))
            {
                // School bag on the floor, leaning on the chair.
                float bx = (k.Chance(9, 0.5f) ? 1f : -1f) * 0.36f;
                Color bag = k.Pick(Pal.Accents, 10);
                k.Cushion(V(bx, 0f, -0.16f), 0.13f, 0.3f, 0.24f, Fabric(bag), 0.5f, 0.4f, default, 8, 6);
                k.Cushion(V(bx, 0.03f, -0.3f), 0.1f, 0.15f, 0.06f, Fabric(Pal.Shade(bag, 0.85f)), 0.6f, 0.4f, default, 8, 4);
                k.Torus(V(bx, 0.3f, -0.16f), 0.035f, 0.008f, Fabric(Pal.Shade(bag, 0.7f)), Yaw(90f) * ToFront, 180f, 6, 4);
            }
        }

        static void Bookshelf(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, H = 1.86f, dp = 0.34f, zc = c.S * 0.5f - Margin - dp * 0.5f;
                Color woodC = k.Pick(new[] { Pal.Walnut, Pal.Oak, Pal.Dark, Pal.White }, 1);
                Material wood = Wood(woodC), back = Wood(Pal.Shade(woodC, 0.8f));
                k.Box(V(0f, 0f, zc + 0.01f), X - 0.03f, 0.08f, dp - 0.04f, back);
                k.Box(V(0f, 0.08f, zc + dp * 0.5f - 0.008f), X - 0.02f, H - 0.1f, 0.014f, back);
                k.Slab(V(0f, H - 0.035f, zc), X, 0.035f, dp, 0.012f, 0.01f, wood);
                int bays = Mathf.Max(1, Mathf.RoundToInt(X / 0.95f));
                float bw = X / bays;
                for (int i = 0; i <= bays; i++)
                {
                    float x = -X * 0.5f + i * bw;
                    x = Mathf.Clamp(x, -X * 0.5f + 0.0125f, X * 0.5f - 0.0125f);
                    k.Box(V(x, 0f, zc), 0.025f, H - 0.03f, dp - 0.005f, wood);
                }
                float[] ys = { 0.08f, 0.47f, 0.84f, 1.19f, 1.52f };
                float zFront = zc - dp * 0.5f + 0.03f;
                for (int s = 0; s < ys.Length; s++)
                {
                    k.Box(V(0f, ys[s] - 0.022f, zc), X - 0.03f, 0.022f, dp - 0.01f, wood);
                    float gap = (s + 1 < ys.Length ? ys[s + 1] : H - 0.03f) - ys[s] - 0.03f;
                    for (int b = 0; b < bays; b++)
                    {
                        float x0 = -X * 0.5f + b * bw + 0.02f, x1 = x0 + bw - 0.04f;
                        int salt = 10 + s * 7 + b * 31, kind = k.Int(salt, 6);
                        if (s == 0 && kind < 3)
                        {
                            int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 0.32f));
                            for (int i = 0; i < n; i++)
                                Props.StorageBox(k, V(x0 + (i + 0.5f) * (x1 - x0) / n, ys[s], zc - 0.01f), (x1 - x0) / n - 0.04f, gap * 0.72f, dp - 0.1f, k.Pick(Pal.Fabrics, salt + i), 0f, true);
                        }
                        else if (kind == 5 && x1 - x0 > 0.5f)
                        {
                            float mid = x0 + (x1 - x0) * 0.6f;
                            Props.BookRow(k, x0, mid, ys[s], zFront, gap, dp - 0.1f, salt);
                            Props.Plant(k, V(mid + (x1 - mid) * 0.5f, ys[s], zc), Mathf.Min(gap * 0.95f, 0.3f), k.Chance(salt + 1, 0.5f) ? 1 : 3, salt + 2);
                        }
                        else if (kind == 4 && x1 - x0 > 0.5f)
                        {
                            float mid = x0 + (x1 - x0) * 0.55f;
                            Props.BookRow(k, x0, mid, ys[s], zFront, gap, dp - 0.1f, salt);
                            if (c.School) k.Ball(V(mid + 0.16f, ys[s] + 0.13f, zc), 0.2f, Plastic(Pal.Teal), 12, 8);
                            else Props.Vase(k, V(mid + 0.16f, ys[s], zc), Mathf.Min(gap * 0.9f, 0.28f), salt + 3);
                            if (c.School) k.Lathe(V(mid + 0.16f, ys[s], zc), Prof(0f, 0f, 0.07f, 0f, 0.06f, 0.012f, 0.015f, 0.022f, 0.012f, 0.04f), Wood(Pal.Dark), 10);
                        }
                        else Props.BookRow(k, x0, x1, ys[s], zFront, gap, dp - 0.1f, salt, k.Range(salt + 4, 0.72f, 1f));
                    }
                }
                Props.Plant(k, V(-X * 0.5f + 0.2f, H, zc), 0.3f, 1, 90);
                Props.StorageBox(k, V(X * 0.5f - 0.24f, H, zc), 0.3f, 0.16f, 0.24f, Pal.Cardboard, 0f, true);
                if (X > 1.4f) Props.BookStack(k, V(0f, H, zc), 91, 15f);
            }
        }

        static void Rug(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f - 0.14f, Z = c.S - Margin * 2f - 0.04f;
                Color a = k.Pick(Pal.Fabrics, 1), b = k.Pick(Pal.Fabrics, 2), cream = Pal.Cream;
                k.shadows = false;
                k.Slab(V(0f, 0f, 0f), X, 0.012f, Z, 0.06f, 0.004f, Fabric(a), default, 4);
                k.Slab(V(0f, 0.012f, 0f), X - 0.18f, 0.003f, Z - 0.18f, 0.04f, 0.001f, Fabric(cream), default, 3);
                k.Slab(V(0f, 0.015f, 0f), X - 0.3f, 0.002f, Z - 0.3f, 0.03f, 0.001f, Fabric(b), default, 3);
                k.Slab(V(0f, 0.017f, 0f), Mathf.Min(X, Z) * 0.34f, 0.002f, Mathf.Min(X, Z) * 0.34f, 0.01f, 0.001f, Fabric(cream), Yaw(45f), 1);
                if (GraphicsQuality.PropDetail != 2)
                {
                    float motif = Mathf.Min(X,Z);
                    k.Box(V(0,.019f,0),motif*.23f,.002f,motif*.23f,Fabric(a),Yaw(45));
                    k.Box(V(0,.021f,0),motif*.11f,.002f,motif*.11f,Fabric(cream),Yaw(45));
                    if (X > Z*1.35f)
                        for (int end=-1;end<=1;end+=2)
                            for (int j=-1;j<=1;j++)
                                k.Box(V(end*(X*.5f-.27f),.017f,j*(Z-.36f)*.31f),
                                    .105f,.002f,.105f,Fabric(cream),Yaw(45));
                }
                int n = Mathf.Max(4, Mathf.RoundToInt(Z / 0.07f));
                for(int j=-1;j<=1;j+=2)
                    for(int i=-4;i<=4;i++)
                        k.Box(V(X*i*.093f,.0175f,j*(Z*.5f-.119f)),.028f,.002f,.028f,Fabric(a),Yaw(45));
                for (int i = 0; i < n; i++)
                    for (int sx = -1; sx <= 1; sx += 2)
                        k.Box(V(sx * (X * 0.5f + 0.03f), 0f, -Z * 0.5f + 0.05f + (Z - 0.1f) * i / (n - 1)), 0.07f, 0.005f, 0.014f, Fabric(cream));
                k.shadows = true;
            }
        }

        static void PlantPot(Kit k, Ctx c)
        {
            // Only the upright styles: the leaves must stay inside the footprint.
            Props.Plant(k, V(0f, 0f, 0.03f), k.Range(4, 1.0f, 1.28f), k.Chance(2, 0.5f) ? 1 : 2, 5, 1.1f);
            // Watering can next to it.
            Material can = Metal(k.Pick(Pal.Accents, 6));
            Vector3 p = V(-0.26f, 0f, -0.28f);
            k.Lathe(p, Prof(0f, 0f, 0.07f, 0f, 0.07f, 0.14f, 0.055f, 0.16f, 0f, 0.16f), can, 10);
            k.Rod(p + V(0.05f, 0.05f, 0f), p + V(0.19f, 0.16f, 0f), 0.014f, can, 6, 0.009f);
            k.Torus(p + V(-0.07f, 0.09f, 0f), 0.05f, 0.008f, can, Quaternion.Euler(0f, 0f, 90f) * ToFront, 180f, 6, 4);
        }

        static void FloorLamp(Kit k, Ctx c)
        {
            Material metal = Metal(k.Pick(new[] { Pal.Black, Pal.Brass, Pal.Steel }, 1));
            Color shadeC = k.Pick(new[] { Pal.Cream, Pal.Linen, Pal.Fabrics[3], Pal.Fabrics[1] }, 2);
            k.Lathe(V(0f, 0f, 0f), Prof(0f, 0f, 0.16f, 0f, 0.16f, 0.012f, 0.05f, 0.035f, 0f, 0.035f), metal, 14, default, 50f);
            if (k.Chance(3, 0.5f))
            {
                k.Cyl(V(0f, 0.03f, 0f), 0.012f, 1.34f, metal, 8);
                k.Lathe(V(0f, 1.36f, 0f), Prof(0.2f, 0f, 0.14f, 0.27f), Fabric(shadeC), 16);
                k.Lathe(V(0f, 1.36f, 0f), Prof(0.136f, 0.27f, 0.196f, 0f), Glow(Pal.Warm), 16);
                k.Cyl(V(0f, 1.59f, 0f), 0.135f, 0.004f, Glow(Pal.Warm), 16);
                k.Rod(V(0.06f, 1.4f, 0f), V(0.06f, 1.24f, 0f), 0.003f, metal, 4);
                k.Ball(V(0.06f, 1.23f, 0f), 0.022f, metal, 6, 4);
            }
            else
            {
                k.Tube(0.013f, metal, 0.3f, V(0f, 0.03f, 0.1f), V(0f, 1.62f, 0.1f), V(0f, 1.62f, -0.26f), V(0f, 1.5f, -0.26f));
                k.Lathe(V(0f, 1.36f, -0.26f), Prof(0.15f, 0f, 0.13f, 0.08f, 0.06f, 0.14f, 0f, 0.15f), Metal(shadeC), 14);
                k.Lathe(V(0f, 1.36f, -0.26f), Prof(0f, 0.14f, 0.055f, 0.13f, 0.125f, 0.075f, 0.145f, 0f), Glow(Pal.Warm), 14);
                k.Ball(V(0f, 1.4f, -0.26f), 0.07f, Glow(Pal.Warm), 8, 5);
            }
        }

        static void Crates(Kit k, Ctx c)
        {
            float s = Mathf.Min(Mathf.Min(c.w, c.d) - 0.3f, 0.6f);
            Material wood = Wood(Pal.Pine), dark = Wood(Pal.Oak);
            k.Crate(V(-0.06f, 0f, 0.08f), s, s * 0.75f, s, 0.03f, wood, dark);
            for(int j=-1;j<=1;j+=2)
            {
                k.Box(V(-.06f+j*s*.429f,.012f,.08f-s*.5f-.019f),.056f,s*.71f,.021f,wood);
                for(int i=0;i<3;i++) k.Ball(V(-.06f+j*s*.429f,.075f+s*.25f*i,.08f-s*.03f-s*.5f),.018f,Metal(Pal.Iron),6,4);
            }
            for (int i = 0; i < 3; i++) k.Box(V(-0.06f, 0.04f + i * s * 0.25f, 0.08f - s * 0.5f - 0.006f), s + 0.012f, s * 0.14f, 0.012f, dark);
            Props.StorageBox(k, V(0.2f, 0f, -0.26f), 0.3f, 0.22f, 0.24f, Pal.Cardboard, k.Range(1, -20f, 20f));
            k.Cushion(V(-0.06f, s * 0.6f, 0.08f), s * 0.7f, 0.2f, s * 0.6f, Fabric(Pal.Ash), 0.8f, 0.5f);
        }

        // ------------------------------------------------------------------ kitchen and bathroom

        static void Fridge(Kit k, Ctx c)
        {
            float bw = Mathf.Min(c.w - Margin * 2f, 0.72f), bd = Mathf.Min(c.d - Margin * 2f, 0.66f), H = 1.78f;
            float zc = c.d * 0.5f - Margin - bd * 0.5f;
            Color bodyC = k.Pick(new[] { Pal.Appliance, Pal.Cream, Hex("#CFE3DA"), Pal.Steel, Hex("#E9B7A6") }, 1);
            Material body = Metal(bodyC), dark = Plastic(Pal.Iron), chrome = Metal(Pal.Chrome);
            float zBody = zc + 0.03f, dBody = bd - 0.06f, zf = zBody - dBody * 0.5f;
            Props.Feet(k, bw, dBody, 0.03f, Plastic(Pal.Rubber), 0.022f, 0.07f, zBody);
            k.Slab(V(0f, 0.03f, zBody), bw, H - 0.03f, dBody, 0.035f, 0.02f, body);
            k.Box(V(0f, 0.05f, zf - 0.005f), bw - 0.03f, H - 0.09f, 0.012f, dark);
            bool topFreezer = k.Chance(2, 0.6f);
            float y0 = 0.06f, y1 = H - 0.02f, split = topFreezer ? y1 - 0.52f : y0 + 0.5f, zd = zf - 0.011f;
            k.Panel(V(0f, (y0 + split - 0.01f) * 0.5f, zd), bw, split - 0.01f - y0, 0.048f, 0.03f, 0.012f, body);
            k.Panel(V(0f, (split + 0.01f + y1) * 0.5f, zd), bw, y1 - split - 0.01f, 0.048f, 0.03f, 0.012f, body);
            float zFace = zd - 0.048f, side = k.Chance(3, 0.5f) ? 1f : -1f, hx = side * (bw * 0.5f - 0.07f);
            Props.Handle(k, V(hx, split + 0.06f, zFace), V(hx, Mathf.Min(y1 - 0.06f, split + 0.46f), zFace), 0.03f, chrome, 0.011f);
            Props.Handle(k, V(hx, Mathf.Max(y0 + 0.08f, split - 0.46f), zFace), V(hx, split - 0.06f, zFace), 0.03f, chrome, 0.011f);
            // Magnets, a note and a drawing on the bigger door.
            float my = topFreezer ? split - 0.3f : split + 0.45f, mx = -side * bw * 0.12f;
            k.BoxAt(V(mx, my, zFace - 0.002f), 0.13f, 0.16f, 0.003f, Paper(Pal.Paper), Roll(k.Range(4, -6f, 6f)));
            k.BoxAt(V(mx - 0.02f, my - 0.02f, zFace - 0.004f), 0.05f, 0.05f, 0.002f, Paper(k.Pick(Pal.Accents, 5)));
            k.Cyl(V(mx + 0.025f, my + 0.02f, zFace - 0.004f), 0.022f, 0.002f, Paper(Pal.Yellow), 8, -1f, ToFront);
            k.Cyl(V(mx, my + 0.07f, zFace - 0.003f), 0.014f, 0.008f, Plastic(Pal.Red), 8, -1f, ToFront);
            k.BoxAt(V(mx + 0.02f, my - 0.2f, zFace - 0.002f), 0.07f, 0.07f, 0.003f, Paper(Pal.Yellow), Roll(8f));
            for (int i = 0; i < 3; i++)
                k.Cyl(V(mx - 0.1f + i * 0.09f, my + 0.16f + (i % 2) * 0.04f, zFace), 0.015f, 0.008f, Plastic(Pal.Accents[(i * 3 + k.Int(6, 8)) % 8]), 8, -1f, ToFront);
            k.BoxAt(V(-hx, y1 - 0.07f, zFace - 0.002f), 0.08f, 0.02f, 0.004f, chrome);
            k.Cloth(V(hx, split - 0.2f, zFace - 0.045f), 0.12f, 0.26f, Fabric(k.Pick(Pal.Fabrics, 7)), 2, 0.008f);
            // On top.
            int topKind = k.Int(8, 3);
            if (topKind == 0)
            {
                k.Box(V(-0.14f, H, zBody), 0.16f, 0.26f, 0.07f, Paper(Pal.Orange), Yaw(12f));
                k.Box(V(0.02f, H, zBody + 0.04f), 0.15f, 0.22f, 0.06f, Paper(Pal.Teal), Yaw(-6f));
                Props.Jar(k, V(0.2f, H, zBody - 0.05f), 0.05f, 0.14f, Ceramic(Pal.Cream), Wood(Pal.Oak));
            }
            else if (topKind == 1)
            {
                k.Crate(V(0f, H, zBody), 0.4f, 0.1f, 0.3f, 0.015f, Wood(Pal.Honey), Wood(Pal.Oak));
                for (int i = 0; i < 4; i++) k.Ball(V(-0.12f + i * 0.08f, H + 0.09f, zBody + (i % 2) * 0.06f - 0.03f), 0.09f, Food(Pal.Fruits[i % 4]), 8, 5);
            }
            else
            {
                Props.Plant(k, V(-0.12f, H, zBody), 0.3f, 0, 9);
                Props.StorageBox(k, V(0.14f, H, zBody), 0.24f, 0.14f, 0.2f, Pal.Cardboard, 8f);
            }
        }

        static void Stove(Kit k, Ctx c)
        {
            float bw = Mathf.Min(c.w - Margin * 2f, 0.8f), bd = 0.62f, zr = c.d * 0.5f - Margin - 0.015f, zc = zr - 0.015f - bd * 0.5f;
            Color bodyC = k.Pick(new[] { Pal.Appliance, Pal.Cream, Pal.Steel, Hex("#3D4148") }, 1);
            Material body = Metal(bodyC), dark = Metal(Pal.Black), chrome = Metal(Pal.Chrome), steel = Metal(Pal.Steel);
            float zf = zc - bd * 0.5f;
            k.Box(V(0f, 0f, zc + 0.02f), bw - 0.04f, 0.08f, bd - 0.06f, dark);
            k.Slab(V(0f, 0.08f, zc), bw, 0.78f, bd, 0.02f, 0f, body);
            k.Slab(V(0f, 0.86f, zc), bw, 0.03f, bd, 0.02f, 0.008f, dark);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = V(sx * 0.19f, 0.89f, zc + sz * 0.15f);
                    k.Cyl(p, 0.08f, 0.006f, Metal(Pal.Rubber), 10);
                    k.Cyl(p, 0.035f, 0.014f, steel, 8);
                    k.Box(p + V(0f, 0.006f, 0f), 0.17f, 0.01f, 0.012f, Metal(Pal.Iron));
                    k.Box(p + V(0f, 0.006f, 0f), 0.012f, 0.01f, 0.17f, Metal(Pal.Iron));
                }
            k.RBoxAt(V(0f, 0.82f, zf - 0.012f), bw, 0.08f, 0.03f, 0.012f, body);
            for (int i = 0; i < 5; i++)
            {
                Vector3 p = V((i - 2) * bw * 0.19f, 0.82f, zf - 0.027f);
                k.Cyl(p, 0.021f, 0.022f, i == 2 ? Plastic(Pal.Red) : chrome, 8, -1f, ToFront);
                k.BoxAt(p + V(0f, 0.008f, -0.023f), 0.006f, 0.02f, 0.002f, dark);
            }
            k.Panel(V(0f, 0.43f, zf), bw - 0.06f, 0.58f, 0.025f, 0.02f, 0.008f, body);
            k.BoxAt(V(0f, 0.4f, zf - 0.026f), bw - 0.22f, 0.3f, 0.003f, SolidGlass(Hex("#2E3440")));
            k.BoxAt(V(0f, 0.31f, zf - 0.028f), bw - 0.32f, 0.05f, 0.002f, Glow(Pal.Orange));
            Props.Handle(k, V(-bw * 0.32f, 0.64f, zf - 0.025f), V(bw * 0.32f, 0.64f, zf - 0.025f), 0.035f, chrome, 0.01f);
            Props.Pot(k, V(0.19f, 0.904f, zc + 0.15f), 0.1f, 0.11f, Metal(k.Pick(new[] { Pal.Steel, Pal.Red, Pal.Teal, Pal.Yellow }, 2)), Plastic(Pal.Black));
            if (k.Chance(3, 0.5f))
            {
                // Frying pan with an egg.
                Vector3 p = V(-0.19f, 0.904f, zc - 0.15f);
                k.Lathe(p, Prof(0f, 0f, 0.085f, 0f, 0.1f, 0.03f, 0.094f, 0.03f, 0.08f, 0.008f, 0f, 0.008f), dark, 12, default, 50f);
                k.Rod(p + V(-0.09f, 0.025f, -0.02f), p + V(-0.2f, 0.04f, -0.1f), 0.011f, Plastic(Pal.Black), 6);
                k.Cyl(p + V(0f, 0.008f, 0f), 0.045f, 0.004f, Food(Pal.White), 8);
                k.Ball(p + V(0.005f, 0.014f, 0f), 0.035f, 0.02f, 0.035f, Food(Pal.Yellow), 8, 4);
            }
            else
            {
                // Kettle.
                Vector3 p = V(-0.19f, 0.904f, zc + 0.15f);
                Material kettle = Metal(k.Pick(Pal.Accents, 4));
                k.Lathe(p, Prof(0f, 0f, 0.085f, 0f, 0.09f, 0.04f, 0.06f, 0.12f, 0.03f, 0.14f, 0f, 0.14f), kettle, 12);
                k.Ball(p + V(0f, 0.15f, 0f), 0.03f, Plastic(Pal.Black), 6, 4);
                k.Rod(p + V(0.07f, 0.06f, 0f), p + V(0.14f, 0.12f, 0f), 0.014f, kettle, 6, 0.009f);
                k.Torus(p + V(0f, 0.12f, 0f), 0.065f, 0.008f, Plastic(Pal.Black), ToFront, 180f, 8, 4);
            }
            // Splashback with a utensil rail and the hood above.
            Material tile = Ceramic(k.Pick(new[] { Pal.Tile, Pal.White, Hex("#F0D9B5"), Hex("#CFE3DA") }, 5));
            k.Box(V(0f, 0.86f, zr), bw, 1.0f, 0.03f, tile);
            for (int i = 1; i < 4; i++) k.BoxAt(V(0f, 0.86f + i * 0.18f, zr - 0.0155f), bw, 0.006f, 0.002f, Ceramic(Pal.Steel));
            k.Pill(V(-bw * 0.36f, 1.34f, zr - 0.04f), V(bw * 0.36f, 1.34f, zr - 0.04f), 0.008f, chrome, 6);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * bw * 0.22f;
                k.Rod(V(x, 1.335f, zr - 0.04f), V(x, 1.15f, zr - 0.04f), 0.006f, i == 1 ? Wood(Pal.Oak) : chrome, 5);
                if (i == 0) k.Ball(V(x, 1.13f, zr - 0.045f), 0.07f, 0.05f, 0.04f, chrome, 8, 4);
                else if (i == 1) k.BoxAt(V(x, 1.11f, zr - 0.04f), 0.06f, 0.09f, 0.01f, Wood(Pal.Oak));
                else k.Capsule(V(x, 1.06f, zr - 0.04f), 0.028f, 0.1f, chrome, 6);
            }
            k.PolyX(V(-bw * 0.5f, 1.62f, zr - 0.015f), new[] { new Vector2(0f, 0f), new Vector2(-0.42f, 0f), new Vector2(-0.42f, 0.045f), new Vector2(-0.15f, 0.2f), new Vector2(0f, 0.2f) }, bw, 0f, steel);
            k.BoxAt(V(0f, 1.618f, zr - 0.22f), bw - 0.2f, 0.004f, 0.2f, Glow(Pal.Warm));
            k.Box(V(0f, 1.82f, zr - 0.095f), 0.24f, 0.11f, 0.16f, steel);
        }

        static void Shower(Kit k, Ctx c)
        {
            float s = Mathf.Min(c.w, c.d) - Margin * 2f, h = s * 0.5f;
            Material ceramic = Ceramic(Pal.White), tile = Ceramic(k.Pick(new[] { Pal.Tile, Hex("#CFE3DA"), Hex("#E6D5F0"), Pal.TileLight }, 1));
            Material chrome = Metal(Pal.Chrome), glass = Glass(Pal.GlassBlue, 0.28f);
            Color accent = k.Pick(Pal.Accents, 2);
            k.Slab(V(0f, 0f, 0f), s, 0.07f, s, 0.05f, 0.015f, ceramic);
            k.Slab(V(-0.015f, 0.07f, -0.015f), s - 0.12f, 0.004f, s - 0.12f, 0.04f, 0.002f, Ceramic(Pal.TileLight));
            k.Cyl(V(0f, 0.074f, 0f), 0.035f, 0.003f, chrome, 10);
            k.Box(V(0f, 0.07f, h - 0.015f), s, 1.93f, 0.03f, tile);
            k.Box(V(h - 0.015f, 0.07f, -0.015f), 0.03f, 1.93f, s - 0.03f, tile);
            k.BoxAt(V(0f, 1.3f, h - 0.031f), s, 0.08f, 0.004f, Ceramic(accent));
            k.BoxAt(V(h - 0.031f, 1.3f, -0.015f), 0.004f, 0.08f, s - 0.03f, Ceramic(accent));
            // Glass on the two sides facing the camera, with a chrome frame.
            float g = h - 0.012f;
            for(int j=0;j<3;j++)
                k.BoxAt(V(-g*.46f+j*.044f,1.39f,-g-.012f),.012f,.56f-j*.116f,.004f,Glass(Pal.White,.46f),Roll(-18));
            for(int i=0;i<2;i++) k.BoxAt(V(-g,.49f+i*1.08f,-g),.053f,.118f,.047f,Metal(Pal.Iron));
            k.Rod(V(-g, 0.07f, -g), V(-g, 2.0f, -g), 0.012f, chrome, 6);
            k.Pill(V(-g, 2.0f, -g), V(-g, 2.0f, h - 0.03f), 0.012f, chrome, 6);
            k.Pill(V(-g, 2.0f, -g), V(h - 0.03f, 2.0f, -g), 0.012f, chrome, 6);
            k.BoxAt(V(-g, 1.03f, 0f), 0.006f, 1.9f, s - 0.05f, glass);
            k.BoxAt(V(s * 0.24f, 1.03f, -g), s * 0.5f, 1.9f, 0.006f, glass);
            k.BoxAt(V(-s * 0.25f, 1.03f, -g + 0.012f), s * 0.46f, 1.9f, 0.006f, glass);
            Props.Handle(k, V(-s * 0.06f, 0.95f, -g + 0.008f), V(-s * 0.06f, 1.2f, -g + 0.008f), 0.03f, chrome, 0.008f);
            // Riser, head, mixer.
            float px = h - 0.2f, pz = h - 0.05f;
            k.Tube(0.012f, chrome, 0.07f, V(px, 1.05f, pz), V(px, 1.96f, pz), V(px, 1.96f, pz - 0.26f), V(px, 1.9f, pz - 0.26f));
            k.Lathe(V(px, 1.865f, pz - 0.26f), Prof(0f, 0f, 0.09f, 0f, 0.095f, 0.012f, 0.03f, 0.035f, 0f, 0.035f), chrome, 12, default, 50f);
            k.Cyl(V(px, 1.05f, h - 0.03f), 0.04f, 0.03f, chrome, 10, -1f, ToFront);
            k.Pill(V(px, 1.05f, h - 0.07f), V(px - 0.07f, 1.08f, h - 0.07f), 0.009f, chrome, 6);
            // Corner shelf with bottles, and a towel over the glass.
            k.Slab(V(-h + 0.2f, 1.02f, h - 0.1f), 0.3f, 0.012f, 0.14f, 0.03f, 0.004f, chrome, default, 2);
            Props.Bottle(k, V(-h + 0.12f, 1.032f, h - 0.1f), 0.03f, 0.16f, Plastic(Pal.Pink), Plastic(Pal.White));
            Props.Bottle(k, V(-h + 0.2f, 1.032f, h - 0.09f), 0.026f, 0.13f, Plastic(Pal.Teal), Plastic(Pal.White));
            k.RBox(V(-h + 0.29f, 1.032f, h - 0.1f), 0.07f, 0.025f, 0.05f, 0.01f, Plastic(Pal.Yellow));
            k.Drape(V(-g, 2.014f, h * 0.3f), 0.04f, 0.3f, 0.42f, Fabric(k.Pick(Pal.Fabrics, 3)), 0.02f, 4, 0.004f, 0.002f, default, 0.05f);
        }

        // ------------------------------------------------------------------ shops and school

        static void Product(Kit k, int kind, float x, float y, float z, float w, int salt, bool lite)
        {
            Color a = k.Pick(Pal.Accents, salt), b = k.Pick(Pal.Accents, salt + 1);
            if (lite || kind == 0)
            {
                float h = k.Range(salt + 2, 0.18f, 0.27f);
                int n = Mathf.Max(1, Mathf.FloorToInt(w / 0.13f));
                float step = w / n;
                for(int i=0;i<n;i++)
                {
                    float cx=x+(i+.5f)*step, ph=h*(1-.095f*(i%3));
                    k.OBox(V(cx,y,z+.045f),step-.012f,ph,.08f,Paper(i%3==2?b:a));
                    if(lite) continue;
                    k.BoxAt(V(cx,y+ph*.62f,z+.003f),step-.018f,ph*.22f,.005f,Paper(Pal.Paper));
                    k.BoxAt(V(cx,y+ph*.27f,z+.003f),step*.45f,.014f,.005f,Paper(b));
                }
            }
            else if (kind == 1)
            {
                int n = Mathf.Max(1, Mathf.FloorToInt(w / 0.09f));
                float step = w / n;
                for (int i = 0; i < n; i++) k.Cyl(V(x + (i + 0.5f) * step, y, z + 0.045f), 0.036f, 0.1f, Metal(i % 2 == 0 ? a : b), 6);
                for (int i = 0; i + 1 < n; i += 2) k.Cyl(V(x + (i + 1f) * step, y + 0.1f, z + 0.045f), 0.036f, 0.1f, Metal(b), 6);
            }
            else if (kind == 2)
            {
                int n = Mathf.Max(1, Mathf.FloorToInt(w / 0.12f));
                float step = w / n, h = k.Range(salt + 2, 0.22f, 0.3f);
                for (int i = 0; i < n; i++) Props.Bottle(k, V(x + (i + 0.5f) * step, y, z + 0.05f), 0.038f, h, Plastic(i % 2 == 0 ? a : b), Plastic(Pal.White), 6);
            }
            else if (kind == 3)
            {
                int n = Mathf.Max(1, Mathf.FloorToInt(w / 0.19f));
                float step = w / n;
                for (int i = 0; i < n; i++) Props.Bag(k, V(x + (i + 0.5f) * step, y, z + 0.05f), step - 0.02f, 0.22f, 0.08f, Plastic(i % 2 == 0 ? a : b), null);
            }
            else
            {
                int n = Mathf.Max(1, Mathf.FloorToInt(w / 0.13f));
                float step = w / n;
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = V(x + (i + 0.5f) * step, y, z + 0.05f);
                    k.Lathe(p, Prof(0f, 0f, 0.042f, 0f, 0.042f, 0.09f, 0.03f, 0.11f), Food(i % 2 == 0 ? a : b), 6, default, 40f);
                    k.Cyl(p + V(0f, 0.11f, 0f), 0.033f, 0.02f, Metal(Pal.Brass), 6);
                }
            }
        }

        static void Gondola(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, Z = Mathf.Min(c.S - Margin * 2f, 0.84f), hz = Z * 0.5f;
                if (c.place=="farm" || c.place=="warehouse")
                {
                    var wood = Wood(Hex("#AB7845"));
                    var frame = Metal(Hex("#394543"));
                    for (int i=-1; i<=1; i+=2)
                        for (int j=-1; j<=1; j+=2)
                            k.Box(V(i*(X/2-.04f),0,j*(hz-.04f)),.07f,1.56f,.07f,frame);
                    int count = Mathf.Max(1,(int)(X/.45f));
                    for (int row=0; row<3; row++)
                    {
                        float height = .1f + row*.49f;
                        k.Box(V(0,height,0),X,.055f,Z,wood);
                        for (int j=0; j<count; j++)
                        {
                            float cx = ((j+.5f)/count-.5f)*(X-.18f);
                            var pos = V(cx,height+.055f,0);
                            if (c.place=="farm" && row!=1)
                                Props.Bag(k,pos,.36f,.39f,.42f,Fabric(row==0?Pal.Cream:Hex("#C99F6C")),Fabric(Hex("#466644")));
                            else
                            {
                                k.Box(pos,.36f,.3f,.56f,Paper(Pal.Cardboard));
                                k.BoxAt(pos+V(0,.15f,0),.06f,.304f,.563f,Paper(Pal.Cream));
                            }
                        }
                    }
                    return;
                }
                Material baseM = Metal(Hex("#8E99A8")), panel = Metal(Hex("#D7DEE6")), board = Metal(Hex("#EEF1F5")), post = Metal(Pal.Iron);
                k.Slab(V(0f, 0f, 0f), X, 0.14f, Z, 0.02f, 0.01f, baseM);
                k.Box(V(0f, 0.14f, 0f), X - 0.02f, 1.36f, 0.03f, panel);
                int posts = Mathf.Max(1, Mathf.RoundToInt(X / 1.0f));
                for (int i = 0; i <= posts; i++) k.Box(V(Mathf.Clamp(-X * 0.5f + X * i / posts, -X * 0.5f + 0.02f, X * 0.5f - 0.02f), 0.14f, 0f), 0.035f, 1.4f, 0.06f, post);
                float[] ys = { 0.14f, 0.58f, 1.0f };
                float[] depth = { hz - 0.03f, hz - 0.1f, hz - 0.16f };
                Color stripC = k.Pick(new[] { Pal.Yellow, Pal.White, Pal.Red }, 1);
                for (int side = -1; side <= 1; side += 2)
                    using (k.At(Vector3.zero, side < 0 ? 0f : 180f))
                        for (int t = 0; t < 3; t++)
                        {
                            float zEdge = -0.015f - depth[t];
                            if (t > 0) k.Box(V(0f, ys[t] - 0.02f, -0.015f - depth[t] * 0.5f), X - 0.05f, 0.02f, depth[t], board);
                            k.Box(V(0f, ys[t] - 0.04f, zEdge - 0.003f), X - 0.05f, 0.04f, 0.008f, Plastic(stripC));
                            bool lite = side > 0;
                            if (lite && t < 2)
                            {
                                // Far side, lower tiers: hidden from the camera, keep it to plain blocks.
                                int nb = Mathf.Max(1, Mathf.RoundToInt(X / 0.6f));
                                for (int i = 0; i < nb; i++)
                                    k.OBox(V(-X * 0.5f + (i + 0.5f) * X / nb, ys[t], zEdge + 0.07f), X / nb - 0.06f, 0.2f, 0.1f, Paper(k.Pick(Pal.Accents, 40 + t * 9 + i)));
                                continue;
                            }
                            int sections = Mathf.Max(1, Mathf.RoundToInt(X / 0.64f));
                            float sw = (X - 0.08f) / sections;
                            for (int i = 0; i < sections; i++)
                            {
                                int salt = 100 + (side + 1) * 500 + t * 37 + i * 11;
                                float x0 = -X * 0.5f + 0.04f + i * sw;
                                int roll = k.Int(salt, 20);
                                int kind = roll < 12 ? 0 : roll < 14 ? 1 : roll < 16 ? 2 : roll < 18 ? 3 : 4;
                                Product(k, kind, x0 + 0.015f, ys[t], zEdge + 0.012f, sw - 0.03f, salt + 1, lite);
                                if (!lite) k.BoxAt(V(x0 + sw * 0.5f, ys[t] - 0.02f, zEdge - 0.008f), 0.07f, 0.03f, 0.003f, Paper(i % 4 == 1 ? Pal.Red : Pal.Paper));
                            }
                        }
                k.Slab(V(0f, 1.5f, 0f), X, 0.03f, 0.12f, 0.02f, 0.008f, baseM);
            }
        }

        static void Checkout(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, CZ = Mathf.Min(c.S - 0.3f, 0.62f), zc = 0.1f, zf = zc - CZ * 0.5f, zb = zc + CZ * 0.5f;
                Material body = Metal(Hex("#E7E2D8")), steel = Metal(Pal.Steel), chrome = Metal(Pal.Chrome), dark = Plastic(Pal.Black);
                k.Box(V(0f, 0f, zc), X - 0.06f, 0.07f, CZ - 0.06f, Plastic(Pal.Iron));
                k.Slab(V(0f, 0.07f, zc), X, 0.75f, CZ, 0.03f, 0f, body);
                k.BoxAt(V(0f, 0.5f, zf - 0.003f), X - 0.1f, 0.07f, 0.006f, Plastic(c.accent));
                k.Slab(V(0f, 0.82f, zc), X, 0.03f, CZ, 0.03f, 0.008f, steel);
                // Belt with goods.
                float b0 = -X * 0.5f + 0.06f, b1 = X * 0.08f, bl = b1 - b0, bz = zc - 0.03f, bwid = CZ - 0.22f, y = 0.85f;
                k.Slab(V((b0 + b1) * 0.5f, y, bz), bl, 0.012f, bwid, 0.012f, 0.003f, Plastic(Pal.Rubber));
                k.Pill(V(b0, y + 0.03f, bz - bwid * 0.5f - 0.02f), V(b1, y + 0.03f, bz - bwid * 0.5f - 0.02f), 0.012f, chrome, 6);
                k.Pill(V(b0, y + 0.03f, bz + bwid * 0.5f + 0.02f), V(b1, y + 0.03f, bz + bwid * 0.5f + 0.02f), 0.012f, chrome, 6);
                float gy = y + 0.012f;
                k.RBox(V(b0 + bl * 0.42f, gy, bz), 0.03f, 0.03f, bwid - 0.04f, 0.01f, Plastic(Pal.Yellow), 1, Yaw(6f));
                k.Box(V(b0 + bl * 0.6f, gy, bz + 0.04f), 0.13f, 0.2f, 0.06f, Paper(k.Pick(Pal.Accents, 1)), Yaw(70f));
                Props.Can(k, V(b0 + bl * 0.75f, gy, bz - 0.08f), 0.035f, 0.1f, Metal(k.Pick(Pal.Accents, 2)), chrome);
                Props.Can(k, V(b0 + bl * 0.82f, gy, bz + 0.07f), 0.035f, 0.1f, Metal(k.Pick(Pal.Accents, 3)), chrome);
                Props.Bottle(k, V(b0 + bl * 0.9f, gy, bz - 0.02f), 0.036f, 0.26f, Plastic(Pal.Green), Plastic(Pal.White));
                Props.Bag(k, V(b0 + bl * 0.2f, gy, bz), 0.16f, 0.22f, 0.08f, Plastic(k.Pick(Pal.Accents, 4)), Paper(Pal.Paper));
                k.Ball(V(b0 + bl * 0.3f, gy + 0.04f, bz - 0.1f), 0.08f, Food(Pal.Fruits[0]), 8, 5);
                // Scanner, screen, card machine.
                float sx = b1 + 0.17f;
                k.Box(V(sx, 0.85f, zc - 0.02f), 0.22f, 0.004f, 0.26f, SolidGlass(Pal.Screen));
                k.BoxAt(V(sx, 0.856f, zc - 0.02f), 0.16f, 0.002f, 0.012f, Glow(Pal.Red));
                k.RBox(V(sx, 0.85f, zb - 0.07f), 0.22f, 0.26f, 0.07f, 0.02f, Plastic(Pal.Iron));
                k.BoxAt(V(sx, 0.99f, zb - 0.107f), 0.14f, 0.12f, 0.004f, SolidGlass(Pal.Screen));
                float rx = sx + 0.3f;
                k.Cyl(V(rx, 0.85f, zb - 0.1f), 0.016f, 0.3f, Plastic(Pal.Black), 6);
                k.Panel(V(rx, 1.22f, zb - 0.08f), 0.3f, 0.22f, 0.03f, 0.014f, 0.006f, dark, 2);
                k.BoxAt(V(rx, 1.22f, zb - 0.111f), 0.26f, 0.18f, 0.002f, Glow(Pal.ScreenGlow));
                k.BoxAt(V(rx - 0.03f, 1.25f, zb - 0.113f), 0.14f, 0.05f, 0.002f, Glow(Pal.Paper));
                Props.Keyboard(k, V(rx, 0.85f, zc + 0.04f), 180f, Plastic(Pal.Cream));
                k.Rod(V(sx + 0.12f, 0.85f, zf + 0.07f), V(sx + 0.12f, 1.0f, zf + 0.07f), 0.01f, dark, 6);
                k.RBoxAt(V(sx + 0.12f, 1.02f, zf + 0.06f), 0.08f, 0.03f, 0.13f, 0.012f, dark, 1, Pitch(-35f));
                k.BoxAt(V(sx + 0.12f, 1.05f, zf + 0.075f), 0.06f, 0.003f, 0.04f, Glow(Pal.Green), Pitch(-35f));
                // Bagging end with a full paper bag, and the lane light.
                float ex = X * 0.5f - 0.2f;
                k.Cushion(V(ex, 0.85f, zc - 0.05f), 0.24f, 0.3f, 0.18f, Paper(Pal.Cardboard), 0.35f, 0.25f, Yaw(8f), 8, 6);
                k.Pill(V(ex - 0.04f, 1.12f, zc - 0.06f), V(ex + 0.06f, 1.26f, zc - 0.04f), 0.026f, Food(Hex("#E0B070")), 6);
                k.Ball(V(ex + 0.05f, 1.17f, zc - 0.09f), 0.1f, Food(Pal.Leaves[1]), 8, 5);
                k.Tube(0.008f, chrome, 0.04f, V(ex - 0.16f, 0.85f, zb - 0.06f), V(ex - 0.16f, 1.1f, zb - 0.06f), V(ex + 0.12f, 1.1f, zb - 0.06f), V(ex + 0.12f, 0.85f, zb - 0.06f));
                k.Cloth(V(ex - 0.02f, 1.1f, zb - 0.07f), 0.22f, 0.22f, Plastic(Pal.Paper), 3, 0.012f);
                float lx = X * 0.5f - 0.05f, lz = zb - 0.05f;
                k.Rod(V(lx, 0.85f, lz), V(lx, 1.74f, lz), 0.014f, chrome, 6);
                k.RBox(V(lx - 0.09f, 1.7f, lz), 0.26f, 0.2f, 0.07f, 0.03f, Glow(c.accent));
                k.Text((1 + k.Int(5, 6)).ToString(), V(lx - 0.09f, 1.8f, lz - 0.04f), 0.15f, Color.white);
                // Impulse rack on the customers' side.
                k.Box(V(b0 + bl * 0.5f, 0.55f, zf - 0.05f), bl * 0.7f, 0.012f, 0.09f, steel);
                for (int i = 0; i < 6; i++)
                    k.OBox(V(b0 + bl * 0.5f - bl * 0.3f + i * bl * 0.12f, 0.562f, zf - 0.05f), bl * 0.1f, 0.07f, 0.06f, Paper(Pal.Accents[(i * 3 + k.Int(6, 8)) % 8]));
            }
        }

        static void Counter(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, CZ = Mathf.Min(c.S - 0.34f, 0.6f), zc = 0.1f, zf = zc - CZ * 0.5f;
                Color woodC = k.Pick(Pal.Woods, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f)), topM = Ceramic(k.Pick(new[] { Pal.Cream, Pal.White, Hex("#D9DCE2") }, 2));
                k.Box(V(0f, 0f, zc + 0.02f), X - 0.06f, 0.08f, CZ - 0.06f, wood2);
                k.Slab(V(0f, 0.08f, zc), X, 0.84f, CZ, 0.03f, 0f, wood);
                int slats = Mathf.Max(3, Mathf.RoundToInt(X / 0.16f));
                for (int i = 0; i < slats; i++) k.Panel(V(-X * 0.5f + (i + 0.5f) * X / slats, 0.5f, zf), X / slats - 0.03f, 0.7f, 0.012f, 0.01f, 0.005f, wood2, 1);
                k.BoxAt(V(0f, 0.87f, zf - 0.014f), X - 0.06f, 0.035f, 0.004f, Plastic(c.accent));
                k.Slab(V(0f, 0.92f, zc - 0.015f), X, 0.04f, CZ + 0.03f, 0.03f, 0.012f, topM);
                float y = 0.96f;
                if (c.place=="home")
                {
                    k.Slab(V(-.18f,y,zc),.35f,.025f,.26f,.025f,.006f,wood2);
                    Props.FruitBowl(k,V(.22f,y,zc),.14f,8);
                    return;
                }
                if (c.Office || c.Medical || c.School || c.place=="farm" || c.place=="library" ||
                    c.place=="hotel" || c.place=="palace" || c.place=="parliament" || c.place=="police" ||
                    c.place=="courthouse" || c.place=="city_hall" || c.place=="central_bank" ||
                    c.place=="airport" || c.place=="bus_terminal" || c.place=="condominium")
                {
                    var shell = Plastic(Pal.Black);
                    Props.Monitor(k,V(-.19f*X,y,zc-.1f),180f,.46f,shell,9);
                    Props.Keyboard(k,V(-.19f*X,y,zc+.14f),180f,shell);
                    k.Box(V(.22f*X,y,zc),.22f,.018f,.28f,Paper(Pal.Paper));
                    k.Box(V(.22f*X,y+.018f,zc),.012f,.01f,.17f,Plastic(Pal.Black));
                    return;
                }
                // Glass display case on the left half.
                float gx0 = -X * 0.5f + 0.05f, gx1 = Mathf.Max(gx0 + 0.3f, -0.06f), gw = gx1 - gx0, gcx = (gx0 + gx1) * 0.5f, gd = CZ - 0.14f, gh = 0.32f;
                Material glass = Glass(Pal.GlassBlue, 0.25f), chrome = Metal(Pal.Chrome);
                k.Slab(V(gcx, y, zc), gw, 0.02f, gd, 0.02f, 0.005f, chrome);
                k.Slab(V(gcx, y + 0.17f, zc + 0.03f), gw - 0.04f, 0.008f, gd - 0.1f, 0.01f, 0.002f, Glass(Pal.GlassBlue, 0.35f));
                for (int i = 0; i < 2; i++)
                {
                    float yy = y + 0.02f + i * 0.158f;
                    int n = Mathf.Max(2, Mathf.FloorToInt(gw / 0.13f));
                    for (int j = 0; j < n; j++)
                    {
                        Vector3 p = V(gx0 + (j + 0.5f) * gw / n, yy, zc + (i == 0 ? -0.03f : 0.03f));
                        int salt = 20 + i * 10 + j;
                        if (c.Eatery || k.Chance(3, 0.5f))
                        {
                            int food = k.Int(salt, 3);
                            if (food == 0) { k.Cyl(p, 0.045f, 0.05f, Food(k.Pick(new[] { Pal.Pink, Hex("#8B5A3C"), Pal.Cream }, salt + 1)), 10); k.Ball(p + V(0f, 0.06f, 0f), 0.025f, Food(Pal.Red), 6, 4); }
                            else if (food == 1) k.Torus(p + V(0f, 0.018f, 0f), 0.03f, 0.018f, Food(k.Pick(new[] { Pal.Pink, Hex("#8B5A3C"), Pal.Yellow }, salt + 1)), default, 360f, 10, 5);
                            else k.Ball(p + V(0f, 0.025f, 0f), 0.1f, 0.05f, 0.06f, Food(Hex("#E0A050")), 8, 5);
                        }
                        else
                        {
                            if (k.Chance(salt, 0.5f)) k.RBox(p, 0.08f, 0.06f, 0.06f, 0.01f, Paper(k.Pick(Pal.Accents, salt + 1)));
                            else Props.Bottle(k, p, 0.022f, 0.1f, Ceramic(k.Pick(Pal.Accents, salt + 1)), Metal(Pal.Brass), 6);
                        }
                    }
                }
                k.BoxAt(V(gcx, y + gh * 0.5f + 0.02f, zc - gd * 0.5f + 0.003f), gw - 0.01f, gh, 0.006f, glass);
                k.BoxAt(V(gcx, y + gh + 0.02f, zc), gw - 0.01f, 0.006f, gd, glass);
                k.BoxAt(V(gx0 + 0.003f, y + gh * 0.5f + 0.02f, zc), 0.006f, gh, gd, glass);
                k.BoxAt(V(gx1 - 0.003f, y + gh * 0.5f + 0.02f, zc), 0.006f, gh, gd, glass);
                for (int sx = 0; sx < 2; sx++) k.Rod(V(sx == 0 ? gx0 : gx1, y + 0.02f, zc - gd * 0.5f), V(sx == 0 ? gx0 : gx1, y + gh + 0.022f, zc - gd * 0.5f), 0.007f, chrome, 5);
                k.Pill(V(gx0, y + gh + 0.022f, zc - gd * 0.5f), V(gx1, y + gh + 0.022f, zc - gd * 0.5f), 0.007f, chrome, 5);
                // Register, jars, and a scale or a coffee machine on the right half.
                float rx0 = gx1 + 0.06f, rx1 = X * 0.5f - 0.05f, rw = rx1 - rx0;
                Props.Register(k, V(rx1 - 0.18f, y, zc + 0.03f), 0f, 4);
                if (rw > 0.62f)
                {
                    Props.Jar(k, V(rx0 + 0.07f, y, zc + 0.12f), 0.055f, 0.17f, Food(k.Pick(Pal.Accents, 5)), Metal(Pal.Brass));
                    Props.Jar(k, V(rx0 + 0.19f, y, zc + 0.13f), 0.05f, 0.14f, Food(k.Pick(Pal.Accents, 6)), Metal(Pal.Brass));
                    k.Lathe(V(rx0 + 0.1f, y, zc - 0.14f), Prof(0f, 0f, 0.04f, 0f, 0.036f, 0.02f, 0.01f, 0.036f, 0f, 0.038f), Metal(Pal.Brass), 10);
                }
                if (rw > 0.95f)
                {
                    float mx = rx0 + 0.42f;
                    if (c.Eatery)
                    {
                        k.RBox(V(mx, y, zc + 0.06f), 0.26f, 0.3f, 0.26f, 0.03f, Metal(Pal.Red), 2);
                        k.Box(V(mx, y + 0.1f, zc - 0.09f), 0.2f, 0.012f, 0.1f, Metal(Pal.Chrome));
                        k.Cyl(V(mx, y + 0.19f, zc - 0.1f), 0.02f, 0.05f, Metal(Pal.Chrome), 8);
                        Props.Mug(k, V(mx, y + 0.112f, zc - 0.1f), Ceramic(Pal.White), 90f, 0.8f);
                        for (int i = 0; i < 3; i++) k.Lathe(V(mx - 0.07f + i * 0.07f, y + 0.3f, zc + 0.08f), Prof(0f, 0f, 0.022f, 0f, 0.03f, 0.05f, 0.026f, 0.05f, 0f, 0.012f), Ceramic(Pal.White), 8);
                    }
                    else
                    {
                        k.RBox(V(mx, y, zc + 0.04f), 0.24f, 0.07f, 0.26f, 0.02f, Metal(Pal.Steel));
                        k.Lathe(V(mx, y + 0.09f, zc + 0.02f), Prof(0f, 0f, 0.1f, 0f, 0.11f, 0.012f, 0.1f, 0.012f, 0f, 0.006f), Metal(Pal.Chrome), 12);
                        k.Cyl(V(mx, y + 0.07f, zc + 0.02f), 0.012f, 0.02f, Metal(Pal.Chrome), 6);
                        k.Box(V(mx, y + 0.07f, zc + 0.15f), 0.2f, 0.1f, 0.03f, Metal(Pal.Steel), Pitch(-15f));
                        k.Ball(V(mx - 0.02f, y + 0.14f, zc + 0.02f), 0.08f, Food(Pal.Fruits[1]), 8, 5);
                    }
                }
            }
        }

        static void Board(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, FZ = c.S - Margin * 2f, zb = c.S * 0.5f - Margin - 0.045f;
                Color woodC = k.Pick(new[] { Pal.Oak, Pal.Walnut, Pal.Honey }, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f));
                // Low teacher's platform under the board.
                k.Slab(V(0f, 0f, 0f), X, 0.06f, FZ, 0.03f, 0.012f, Wood(Pal.Pine));
                k.BoxAt(V(0f, 0.03f, -FZ * 0.5f - 0.001f), X - 0.08f, 0.03f, 0.004f, wood2);
                float bw = X - 0.1f, by = 1.52f;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float px = sx * (bw * 0.5f - 0.1f);
                    k.Box(V(px, 0.06f, zb + 0.02f), 0.05f, 2.0f, 0.04f, wood2);
                    k.Slab(V(px, 0.06f, zb - 0.13f), 0.07f, 0.03f, 0.3f, 0.02f, 0.008f, wood2, default, 2);
                }
                k.Panel(V(0f, by, zb), bw, 1.14f, 0.04f, 0.02f, 0.01f, wood);
                float zs = zb - 0.042f;
                Color green = k.Chance(2, 0.75f) ? Pal.Board : Hex("#39424E");
                k.BoxAt(V(0f, by, zs), bw - 0.12f, 1.02f, 0.004f, Paper(green));
                k.Slab(V(0f, by - 0.6f, zb - 0.09f), bw - 0.2f, 0.02f, 0.1f, 0.01f, 0.004f, wood);
                Color[] chalks = { Pal.Paper, Pal.Yellow, Pal.Pink, Pal.ScreenGlow };
                for (int i = 0; i < 4; i++)
                    k.Pill(V(-bw * 0.3f + i * 0.09f, by - 0.572f, zb - 0.1f), V(-bw * 0.3f + i * 0.09f + 0.055f, by - 0.572f, zb - 0.09f + (i % 2) * 0.02f), 0.007f, Paper(chalks[i]), 5);
                k.RBox(V(bw * 0.28f, by - 0.58f, zb - 0.095f), 0.12f, 0.035f, 0.05f, 0.01f, wood2);
                k.Box(V(bw * 0.28f, by - 0.585f, zb - 0.095f), 0.11f, 0.008f, 0.045f, Fabric(Pal.Iron));
                // Chalk writing: lines of text, a triangle, a circle and a sun.
                Material chalk = Paper(Pal.Mix(green, Pal.Paper, 0.8f)), chalkY = Paper(Pal.Mix(green, Pal.Yellow, 0.85f));
                float zm = zs - 0.003f, left = -bw * 0.5f + 0.16f, usable = bw - 0.32f;
                for (int row = 0; row < 4; row++)
                {
                    float x = left, yy = by + 0.32f - row * 0.1f, end = left + usable * 0.52f;
                    int i = 0;
                    while (x < end && i < 12)
                    {
                        float len = k.Range(30 + row * 13 + i, 0.07f, 0.2f);
                        if (x + len > end) len = end - x;
                        if (len > 0.03f) k.BoxAt(V(x + len * 0.5f, yy, zm), len, 0.018f, 0.002f, row == 0 ? chalkY : chalk);
                        x += len + 0.04f; i++;
                    }
                }
                float dx = left + usable * 0.74f, dy = by + 0.14f;
                k.BoxAt(V(dx, dy - 0.12f, zm), 0.3f, 0.014f, 0.002f, chalk);
                k.BoxAt(V(dx - 0.075f, dy + 0.01f, zm), 0.3f, 0.014f, 0.002f, chalk, Roll(60f));
                k.BoxAt(V(dx + 0.075f, dy + 0.01f, zm), 0.3f, 0.014f, 0.002f, chalk, Roll(-60f));
                k.Torus(V(dx + usable * 0.17f, by - 0.22f, zm), 0.09f, 0.007f, chalkY, ToFront, 360f, 16, 4);
                k.Text("2 + 2 = 4", V(left + usable * 0.25f, by - 0.25f, zm - 0.004f), 0.13f, Pal.Mix(green, Pal.Paper, 0.85f));
                // Notes held by magnets, a roll-up map on top, a pointer and a plant on the platform.
                for (int i = 0; i < 2; i++)
                {
                    Vector3 p = V(bw * 0.5f - 0.2f - i * 0.2f, by + 0.33f - i * 0.05f, zm);
                    k.BoxAt(p, 0.15f, 0.2f, 0.003f, Paper(i == 0 ? Pal.Paper : Pal.Yellow), Roll(i == 0 ? 4f : -6f));
                    k.Cyl(p + V(0f, 0.075f, -0.002f), 0.015f, 0.008f, Plastic(Pal.Accents[(i * 5 + 1) % 8]), 8, -1f, ToFront);
                }
                k.Pill(V(-bw * 0.42f, by + 0.6f, zb - 0.03f), V(bw * 0.42f, by + 0.6f, zb - 0.03f), 0.028f, Paper(Pal.Cream), 8);
                k.Rod(V(bw * 0.3f, by + 0.58f, zb - 0.05f), V(bw * 0.3f, by + 0.44f, zb - 0.05f), 0.003f, Paper(Pal.Iron), 4);
                k.Rod(V(-bw * 0.5f + 0.04f, 0.06f, zb - 0.2f), V(-bw * 0.5f + 0.02f, 1.0f, zb - 0.06f), 0.008f, Wood(Pal.Honey), 5);
                if (X > 1.6f) Props.Plant(k, V(X * 0.5f - 0.3f, 0.06f, -FZ * 0.5f + 0.3f), 0.6f, 1, 60);
            }
        }
    }
}
