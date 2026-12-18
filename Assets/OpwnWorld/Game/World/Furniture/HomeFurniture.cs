using UnityEngine;
using static OpwnWorld.Game.Kit;
using static OpwnWorld.Game.Surfaces;

namespace OpwnWorld.Game
{
    /// <summary>Household furniture and appliances: nursery, computer, TV, wardrobe, kitchen and bathroom fixtures, laundry, pets and toys.</summary>
    public static partial class FurnitureBuilder
    {
        static Color Soft(Color c, float t = 0.45f) => Pal.Mix(c, Pal.White, t);

        // ------------------------------------------------------------------ nursery and play

        static void Crib(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float W = Mathf.Min(c.S - Margin * 2f, 0.9f), Lz = Mathf.Min(c.L - Margin * 2f, 1.55f), hz = Lz * 0.5f, hx = W * 0.5f;
                Color woodC = k.Pick(new[] { Pal.White, Pal.Pine, Hex("#CFE3DA"), Pal.Cream }, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.88f)), chrome = Metal(Pal.Chrome);
                Color tint = k.Pick(new[] { Pal.Blue, Pal.Pink, Pal.Yellow, Pal.Green, Pal.Teal }, 2);
                Material fab = Fabric(Soft(tint)), linen = Fabric(Pal.Linen);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        float ph = sz > 0 ? 1.04f : 0.94f, px = sx * (hx - 0.03f), pz = sz * (hz - 0.03f);
                        k.Cyl(V(px, 0f, pz), 0.024f, ph, wood2, 8);
                        k.Ball(V(px, ph + 0.012f, pz), 0.058f, wood2, 8, 5);
                        k.Ball(V(px, 0.02f, pz), 0.05f, Plastic(Pal.Rubber), 6, 4);
                    }
                // Rails: side rails with spindles, a foot end with spindles, a solid head.
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float px = sx * (hx - 0.03f);
                    k.Pill(V(px, 0.9f, -hz + 0.03f), V(px, 0.9f, hz - 0.03f), 0.018f, wood, 6);
                    k.Pill(V(px, 0.19f, -hz + 0.03f), V(px, 0.19f, hz - 0.03f), 0.016f, wood, 6);
                    int n = Mathf.RoundToInt((Lz - 0.12f) / 0.085f);
                    for (int i = 0; i <= n; i++)
                        k.Cyl(V(px, 0.2f, -hz + 0.06f + (Lz - 0.12f) * i / n), 0.008f, 0.7f, wood2, 5);
                }
                k.Pill(V(-hx + 0.03f, 0.84f, -hz + 0.03f), V(hx - 0.03f, 0.84f, -hz + 0.03f), 0.018f, wood, 6);
                k.Pill(V(-hx + 0.03f, 0.19f, -hz + 0.03f), V(hx - 0.03f, 0.19f, -hz + 0.03f), 0.016f, wood, 6);
                int nx = Mathf.RoundToInt((W - 0.12f) / 0.085f);
                for (int i = 0; i <= nx; i++)
                    k.Cyl(V(-hx + 0.06f + (W - 0.12f) * i / nx, 0.2f, -hz + 0.03f), 0.008f, 0.64f, wood2, 5);
                k.RBox(V(0f, 0.16f, hz - 0.035f), W - 0.06f, 0.83f, 0.03f, 0.012f, wood);
                k.Panel(V(0f, 0.62f, hz - 0.052f), W - 0.2f, 0.5f, 0.012f, 0.05f, 0.005f, wood2, 3);
                k.Pill(V(-hx + 0.03f, 0.98f, hz - 0.03f), V(hx - 0.03f, 0.98f, hz - 0.03f), 0.018f, wood, 6);
                // Mattress, sheet, blanket, pillow, toys.
                k.Slab(V(0f, 0.25f, 0f), W - 0.06f, 0.03f, Lz - 0.06f, 0.02f, 0.008f, wood);
                k.RBox(V(0f, 0.28f, 0f), W - 0.1f, 0.1f, Lz - 0.1f, 0.035f, linen, 2);
                k.Drape(V(0f, 0.38f, -0.1f), W - 0.12f, Lz * 0.55f, 0.05f, fab, 0.04f, 10, 0.01f, 0.006f, default, 0.1f);
                k.Cushion(V(0f, 0.38f, hz - 0.2f), 0.34f, 0.07f, 0.24f, Fabric(Pal.Cream), 1f, 0.4f, Yaw(k.Range(3, -6f, 6f)));
                Props.Teddy(k, V(0.15f, 0.39f, -0.12f), 200f, 0.22f, Hex("#C89A6A"));
                k.Cushion(V(-0.2f, 0.385f, -0.3f), 0.14f, 0.05f, 0.1f, Fabric(Pal.Yellow), 0.8f, 0.5f, Yaw(30f), 8, 4);
                // Mobile over the head end.
                float mx = hx - 0.03f, mz = hz - 0.03f;
                k.Tube(0.008f, chrome, 0.08f, V(mx, 1.05f, mz), V(mx, 1.32f, mz), V(0f, 1.32f, mz), V(0f, 1.32f, mz - 0.28f));
                k.Torus(V(0f, 1.3f, mz - 0.28f), 0.13f, 0.006f, Plastic(Pal.Cream), default, 360f, 14, 4);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f * Mathf.Deg2Rad + 0.4f;
                    Vector3 p = V(Mathf.Cos(a) * 0.13f, 1.3f, mz - 0.28f + Mathf.Sin(a) * 0.13f);
                    k.Rod(p, p + V(0f, -0.17f - (i % 2) * 0.04f, 0f), 0.0025f, Plastic(Pal.White), 4);
                    Color col = Pal.Accents[(i * 2 + k.Int(4, 4)) % 8];
                    if (i % 2 == 0) k.Ball(p + V(0f, -0.2f - (i % 2) * 0.04f, 0f), 0.065f, 0.065f, 0.03f, Plastic(col), 8, 5);
                    else k.Ball(p + V(0f, -0.22f, 0f), 0.055f, Plastic(col), 8, 5);
                }
            }
        }

        static void ToyBox(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f, 0.7f), D = Mathf.Min(c.d - Margin * 2f - 0.2f, 0.42f), H = 0.42f;
            float zc = c.d * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
            Color boxC = k.Pick(new[] { Pal.Blue, Pal.Red, Pal.Teal, Pal.Green, Pal.Yellow }, 1);
            Material box = Wood(boxC), trim = Wood(Pal.Shade(boxC, 0.82f)), inside = Wood(Pal.Pine), white = Plastic(Pal.White);
            k.RBox(V(0f, 0f, zc), W, 0.05f, D, 0.01f, trim);
            k.Shell(V(0f, 0.05f, zc), W - 0.02f, H - 0.05f, D - 0.02f, 0.025f, box);
            k.Basin(V(0f, H - 0.005f, zc), W - 0.07f, H - 0.1f, D - 0.07f, inside);
            // Painted band, stars and a handle at each end.
            k.BoxAt(V(0f, H * 0.5f, zf - 0.003f), W - 0.04f, 0.07f, 0.004f, Plastic(Pal.Yellow));
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = V((i - 1) * W * 0.28f, H * 0.5f, zf - 0.007f);
                k.Cyl(p, 0.028f, 0.004f, Plastic(i == 1 ? Pal.Red : Pal.White), 5, -1f, ToFront);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                k.Torus(V(sx * (W * 0.5f + 0.003f), H * 0.62f, zc), 0.04f, 0.007f, Metal(Pal.Brass), Roll(sx * 90f) * ToFront, 180f, 8, 4);
            // Open lid hinged at the back.
            using (k.At(V(0f, H, zc + D * 0.5f), Pitch(112f)))
            {
                k.RBoxAt(V(0f, 0.015f, -D * 0.5f), W + 0.02f, 0.03f, D + 0.02f, 0.01f, trim);
                k.RBoxAt(V(0f, 0.032f, -D * 0.5f), W - 0.06f, 0.012f, D - 0.06f, 0.006f, box);
            }
            // Contents.
            Props.Teddy(k, V(-W * 0.12f, H - 0.18f, zc + 0.02f), 170f, 0.34f, Hex("#C89A6A"));
            k.Ball(V(W * 0.24f, H - 0.04f, zc - 0.03f), 0.16f, Plastic(Pal.Red), 10, 6);
            k.Cyl(V(W * 0.24f, H - 0.04f, zc - 0.03f), 0.081f, 0.003f, Plastic(Pal.White), 10);
            k.Box(V(W * 0.04f, H - 0.12f, zc - 0.06f), 0.1f, 0.1f, 0.1f, Wood(Pal.Yellow), Yaw(20f));
            k.Box(V(-W * 0.3f, H - 0.12f, zc - 0.08f), 0.09f, 0.09f, 0.09f, Wood(Pal.Pink), Yaw(-12f));
            // Spilled blocks, a car and a stacked tower on the floor.
            float fz = zf - 0.1f;
            Color[] bc = { Pal.Red, Pal.Blue, Pal.Yellow, Pal.Green, Pal.Orange };
            for (int i = 0; i < 3; i++)
                k.RBox(V(-W * 0.4f + i * 0.001f, i * 0.09f, fz - 0.02f), 0.09f, 0.09f, 0.09f, 0.008f, Wood(bc[(i + k.Int(5, 5)) % 5]), 1, Yaw(i * 14f));
            k.RBox(V(-W * 0.4f + 0.13f, 0f, fz + 0.02f), 0.09f, 0.09f, 0.09f, 0.008f, Wood(bc[3]), 1, Yaw(30f));
            Vector3 cp = V(W * 0.3f, 0f, fz);
            using (k.At(cp, 25f))
            {
                k.RBox(V(0f, 0.025f, 0f), 0.22f, 0.05f, 0.1f, 0.015f, Plastic(Pal.Orange));
                k.RBox(V(-0.02f, 0.07f, 0f), 0.12f, 0.045f, 0.09f, 0.015f, Plastic(Pal.Orange));
                k.BoxAt(V(-0.02f, 0.09f, -0.047f), 0.09f, 0.03f, 0.004f, Glass(Pal.GlassBlue, 0.6f));
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        k.Cyl(V(sx * 0.07f, 0.02f, sz * 0.055f), 0.02f, 0.016f, Plastic(Pal.Rubber), 8, -1f, Roll(90f));
            }
            k.Torus(V(W * 0.05f, 0.012f, fz + 0.04f), 0.06f, 0.012f, Plastic(Pal.Pink), default, 360f, 12, 5);
        }

        static void PetBed(Kit k, Ctx c)
        {
            float r = Mathf.Min(Mathf.Min(c.w, c.d) * 0.5f - Margin - 0.06f, 0.38f);
            Vector3 bc = V(-0.06f, 0f, 0.08f);
            Color fabC = k.Pick(new[] { Pal.Fabrics[0], Pal.Fabrics[2], Pal.Fabrics[5], Pal.Fabrics[7], Pal.Fabrics[9] }, 1);
            Material bolster = Fabric(fabC), pad = Fabric(Pal.Mix(fabC, Pal.Cream, 0.5f)), under = Fabric(Pal.Shade(fabC, 0.8f));
            using (k.At(bc))
            {
                k.Cyl(V(0f, 0f, 0f), r, 0.04f, under, 16, r - 0.02f);
                k.Torus(V(0f, 0.11f, 0f), r - 0.08f, 0.1f, bolster, default, 360f, 20, 8);
                k.Torus(V(0,.139f,0),r+.015f,.006f,pad,default,360,32,4);
                k.Cushion(V(0f, 0.035f, 0f), (r - 0.12f) * 2f, 0.07f, (r - 0.12f) * 2f, pad, 0.9f, 0.9f, default, 14, 5);
                // A small blanket folded over the rim.
                k.Drape(V(0f, 0.09f, r * 0.28f), r * 0.9f, r * 0.55f, 0.05f, Fabric(Pal.Cream), 0.05f, 6, 0.008f, 0.004f, Yaw(20f), 0.09f);
                if (k.Chance(2, 0.6f)) SleepingDog(k, V(-0.02f, 0.08f, -0.02f), r);
                else SleepingCat(k, V(-0.02f, 0.08f, -0.02f), r);
            }
            // Bowls on a mat, a bone and a ball.
            float bx = Mathf.Min(c.w * 0.5f - Margin - 0.12f, 0.34f);
            k.shadows = false;
            k.Slab(V(bx - 0.02f, 0f, -0.3f), 0.2f, 0.01f, 0.36f, 0.03f, 0.003f, Fabric(Pal.Shade(Pal.Orange, 0.9f)));
            k.shadows = true;
            Props.Bowl(k, V(bx - 0.02f, 0.01f, -0.22f), 0.075f, Metal(Pal.Steel));
            k.Cyl(V(bx - 0.02f, 0.045f, -0.22f), 0.052f, 0.005f, Food(Hex("#8B5A3C")), 10);
            for (int i = 0; i < 5; i++) k.Ball(V(bx - 0.02f + Mathf.Cos(i * 1.3f) * 0.025f, 0.058f, -0.22f + Mathf.Sin(i * 1.3f) * 0.025f), 0.03f, Food(Hex("#A06A40")), 5, 3);
            Props.Bowl(k, V(bx - 0.02f, 0.01f, -0.38f), 0.075f, Metal(Pal.Steel));
            k.Cyl(V(bx - 0.02f, 0.046f, -0.38f), 0.056f, 0.004f, Glass(Pal.GlassBlue, 0.7f), 10);
            using (k.At(V(0.18f, 0f, -0.38f), 40f))
            {
                k.Pill(V(-0.06f, 0.025f, 0f), V(0.06f, 0.025f, 0f), 0.011f, Plastic(Pal.Cream), 6);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.Ball(V(sx * 0.07f, 0.025f, 0.012f), 0.028f, Plastic(Pal.Cream), 6, 4);
                    k.Ball(V(sx * 0.07f, 0.025f, -0.012f), 0.028f, Plastic(Pal.Cream), 6, 4);
                }
            }
            k.Ball(V(-0.3f, 0.03f, -0.36f), 0.07f, Plastic(Pal.Green), 8, 5);
        }

        static void SleepingDog(Kit k, Vector3 p, float r)
        {
            Color fur = k.Pick(new[] { Hex("#C89A6A"), Hex("#8A6A4E"), Hex("#E8D8B8"), Hex("#4A4540") }, 11);
            Material m = Fabric(fur), light = Fabric(Pal.Mix(fur, Pal.Cream, 0.5f)), dark = Fabric(Pal.Shade(fur, 0.7f));
            float s = r * 2f * 0.5f;
            using (k.At(p, k.Range(12, -30f, 30f)))
            {
                k.Ball(V(0f, 0.08f, 0.02f), s * 0.75f, 0.2f, s * 0.58f, m, 10, 6);
                k.Ball(V(-s * 0.12f, 0.12f, 0.03f), s * 0.36f, 0.12f, s * 0.35f, light, 8, 5);
                k.Ball(V(s * 0.34f, 0.095f, -s * 0.13f), 0.16f, 0.14f, 0.15f, m, 8, 6);
                k.Ball(V(s * 0.46f, 0.075f, -s * 0.13f), 0.085f, 0.06f, 0.07f, light, 8, 5);
                k.Ball(V(s * 0.5f, 0.087f, -s * 0.13f), 0.03f, Plastic(Pal.Black), 5, 3);
                k.Ball(V(s * 0.32f, 0.16f, -s * 0.03f), 0.06f, 0.1f, 0.04f, dark, 6, 4, Roll(20f));
                k.Ball(V(s * 0.32f, 0.16f, -s * 0.23f), 0.06f, 0.1f, 0.04f, dark, 6, 4, Roll(-20f));
                k.Ball(V(s * 0.26f, 0.045f, -s * 0.28f), 0.1f, 0.05f, 0.05f, light, 6, 4);
                k.Pill(V(-s * 0.3f, 0.07f, s * 0.15f), V(-s * 0.1f, 0.05f, s * 0.38f), 0.026f, m, 6);
            }
        }

        static void SleepingCat(Kit k, Vector3 p, float r)
        {
            Color fur = k.Pick(new[] { Hex("#D9A55C"), Hex("#9AA0A8"), Hex("#3D4148"), Hex("#F5F2EA") }, 13);
            Material m = Fabric(fur), light = Fabric(Pal.Mix(fur, Pal.Cream, 0.55f)), dark = Fabric(Pal.Shade(fur, 0.72f));
            float s = r;
            using (k.At(p, k.Range(14, -40f, 40f)))
            {
                k.Ball(V(0f, 0.09f, 0f), s * 1.0f, 0.2f, s * 0.9f, m, 12, 7);
                k.Ball(V(s * 0.3f, 0.1f, -s * 0.2f), 0.15f, 0.13f, 0.14f, m, 8, 6);
                k.Ball(V(s * 0.37f, 0.085f, -s * 0.2f), 0.06f, 0.04f, 0.05f, light, 6, 4);
                for (int sz = -1; sz <= 1; sz += 2)
                    k.Poly(V(s * 0.26f, 0.15f, -s * 0.2f + sz * 0.055f), new[] { new Vector2(-0.025f, -0.02f), new Vector2(0.025f, -0.02f), new Vector2(0f, 0.04f) }, 0.012f, 0f, dark);
                k.Torus(V(0f, 0.04f, 0f), s * 0.42f, 0.03f, dark, default, 220f, 12, 5);
                k.Ball(V(-s * 0.1f, 0.2f, s * 0.1f), 0.07f, 0.03f, 0.08f, light, 6, 4);
            }
        }

        // ------------------------------------------------------------------ electronics and living room

        static void Computer(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f, 0.92f), D = 0.5f, zd = c.d * 0.5f - Margin - D * 0.5f, zf = zd - D * 0.5f, hx = W * 0.5f;
            Color woodC = k.Pick(Pal.Woods, 1);
            Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f)), brass = Metal(Pal.Brass), black = Plastic(Pal.Black);
            k.Slab(V(0f, 0.72f, zd), W, 0.035f, D, 0.025f, 0.01f, wood);
            k.Box(V(-hx + 0.02f, 0f, zd), 0.035f, 0.72f, D - 0.04f, wood2);
            k.Box(V(0.1f, 0.25f, zd + D * 0.5f - 0.02f), W - 0.46f, 0.4f, 0.015f, wood2);
            float px = hx - 0.15f;
            k.RBox(V(px, 0.03f, zd), 0.3f, 0.69f, D - 0.04f, 0.012f, wood2);
            for (int i = 0; i < 3; i++) Props.Front(k, V(px, 0.17f + i * 0.17f, zf + 0.02f), 0.26f, 0.15f, wood, brass, 1, 0.014f);
            // Tower under the desk, with a glowing strip.
            Vector3 tp = V(-hx + 0.2f, 0.02f, zd + 0.02f);
            k.RBox(tp, 0.2f, 0.42f, 0.36f, 0.012f, Plastic(Pal.Black));
            k.BoxAt(tp + V(0f, 0.3f, -0.182f), 0.15f, 0.03f, 0.004f, Plastic(Pal.Iron));
            k.BoxAt(tp + V(0f, 0.22f, -0.182f), 0.15f, 0.012f, 0.004f, Plastic(Pal.Iron));
            k.Cyl(tp + V(0.06f, 0.13f, -0.176f), 0.014f, 0.01f, Metal(Pal.Chrome), 8, -1f, ToFront);
            k.BoxAt(tp + V(-0.06f, 0.13f, -0.182f), 0.012f, 0.012f, 0.004f, Glow(Pal.Green));
            k.BoxAt(tp + V(0f, 0.04f, -0.182f), 0.15f, 0.006f, 0.004f, Glow(k.Pick(new[] { Pal.Purple, Pal.ScreenGlow, Pal.Pink }, 3)));
            float y = 0.755f;
            Props.Monitor(k, V(0.02f, y, zd + 0.09f), 0f, 0.46f, black, 3);
            Props.Keyboard(k, V(0.02f, y, zd - 0.12f), 0f, Plastic(Pal.Cream));
            k.Slab(V(0.27f, y, zd - 0.1f), 0.2f, 0.004f, 0.18f, 0.02f, 0.002f, Fabric(Pal.Iron));
            k.RBox(V(0.27f, y + 0.004f, zd - 0.1f), 0.06f, 0.028f, 0.1f, 0.014f, Plastic(Pal.Black));
            for (int sx = -1; sx <= 1; sx += 2)
                k.RBox(V(0.02f + sx * 0.31f, y, zd + 0.15f), 0.08f, 0.17f, 0.09f, 0.015f, Plastic(Pal.Iron));
            // Headset hung on the monitor, a mug and a notebook with a pen.
            k.Torus(V(-0.26f, y + 0.24f, zd + 0.02f), 0.06f, 0.008f, black, ToFront, 200f, 10, 4);
            Props.Mug(k, V(-0.3f, y, zd - 0.05f), Ceramic(k.Pick(Pal.Accents, 6)), 160f);
            k.Box(V(-0.12f, y, zd - 0.18f), 0.15f, 0.012f, 0.2f, Paper(k.Pick(Pal.Books, 5)), Yaw(14f));
            k.Box(V(-0.12f, y + 0.012f, zd - 0.18f), 0.14f, 0.003f, 0.19f, Paper(Pal.Paper), Yaw(14f));
            k.Pill(V(-0.05f, y + 0.019f, zd - 0.2f), V(-0.01f, y + 0.019f, zd - 0.14f), 0.004f, Plastic(Pal.Blue), 5);
            k.Box(V(hx - 0.2f, y, zd + 0.17f), 0.06f, 0.06f, 0.06f, Paper(Pal.Yellow), Yaw(12f));
            // Chair, turned to face the desk.
            Props.OfficeChair(k, V(0.08f, 0f, zf - 0.18f), 180f + k.Range(5, -14f, 14f), Fabric(k.Pick(Pal.Fabrics, 7)), Plastic(Pal.Iron));
        }

        static void Tv(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = Mathf.Min(c.L - Margin * 2f, 1.8f), D = Mathf.Min(c.S - Margin * 2f - 0.1f, 0.44f), zc = c.S * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
                Color woodC = k.Pick(Pal.Woods, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.82f)), brass = Metal(Pal.Brass), black = Plastic(Pal.Black);
                float yb = 0.17f, hb = 0.3f, top = yb + hb;
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        k.Rod(V(sx * (X * 0.5f - 0.1f), yb + 0.01f, zc + sz * (D * 0.5f - 0.07f)), V(sx * (X * 0.5f - 0.06f), 0f, zc + sz * (D * 0.5f - 0.04f)), 0.022f, wood2, 7, 0.014f, false, false);
                k.Slab(V(0f, yb, zc), X, hb, D, 0.02f, 0.01f, wood);
                // Cubby with a console in the middle, doors at the sides.
                float cw = Mathf.Min(0.6f, X * 0.38f), dw = (X - cw - 0.1f) * 0.5f;
                k.Box(V(0f, yb + 0.03f, zf - 0.002f), cw, hb - 0.08f, 0.01f, Plastic(Pal.Rubber));
                k.RBox(V(0f, yb + 0.05f, zc), 0.34f, 0.045f, 0.24f, 0.012f, Plastic(Pal.Black));
                k.BoxAt(V(0.1f, yb + 0.075f, zc - 0.121f), 0.1f, 0.004f, 0.003f, Glow(Pal.ScreenGlow));
                k.RBox(V(0.0f, yb + 0.05f, zc - 0.17f), 0.07f, 0.02f, 0.045f, 0.01f, Plastic(Pal.White), 1, Yaw(-8f));
                k.RBox(V(-0.1f, yb + 0.05f, zc - 0.17f), 0.07f, 0.02f, 0.045f, 0.01f, Plastic(Pal.Iron), 1, Yaw(10f));
                for (int sx = -1; sx <= 1; sx += 2)
                    Props.Front(k, V(sx * (cw * 0.5f + 0.05f + dw * 0.5f), yb + hb * 0.5f, zf), dw - 0.01f, hb - 0.03f, wood2, brass, 1, 0.014f);
                // TV on a slim neck foot.
                float tw = Mathf.Min(X * 0.86f, 1.35f), th = tw * 0.56f, y0 = top + 0.07f;
                k.Slab(V(0f, top, zc), 0.4f, 0.012f, 0.19f, 0.03f, 0.004f, black);
                k.Box(V(0f, top + 0.012f, zc + 0.01f), 0.07f, 0.06f, 0.03f, black);
                k.Panel(V(0f, y0 + th * 0.5f, zc + 0.03f), tw, th, 0.032f, 0.012f, 0.006f, black, 2);
                float zs = zc + 0.03f - 0.0325f;
                k.BoxAt(V(0f, y0 + th * 0.5f, zs), tw - 0.035f, th - 0.035f, 0.002f, Glow(Pal.Screen));
                int show = k.Int(4, 4);
                float sw = tw - 0.06f, sh = th - 0.06f;
                if (show == 0)
                {
                    k.BoxAt(V(0f, y0 + th * 0.5f, zs - 0.002f), sw, sh, 0.002f, Glow(Hex("#8CC8EE")));
                    k.BoxAt(V(-sw * 0.15f, y0 + th * 0.5f - sh * 0.32f, zs - 0.004f), sw * 0.7f, sh * 0.34f, 0.002f, Glow(Pal.Leaves[1]));
                    k.BoxAt(V(sw * 0.2f, y0 + th * 0.5f - sh * 0.36f, zs - 0.005f), sw * 0.6f, sh * 0.26f, 0.002f, Glow(Pal.Leaves[2]));
                    k.Cyl(V(sw * 0.22f, y0 + th * 0.5f + sh * 0.2f, zs - 0.004f), sh * 0.1f, 0.002f, Glow(Pal.Yellow), 10, -1f, ToFront);
                }
                else if (show == 1)
                {
                    k.BoxAt(V(0f, y0 + th * 0.5f, zs - 0.002f), sw, sh, 0.002f, Glow(Hex("#4C9A55")));
                    for (int i = 0; i < 4; i++) k.BoxAt(V(-sw * 0.375f + i * sw * 0.25f, y0 + th * 0.5f, zs - 0.004f), sw * 0.125f, sh, 0.002f, Glow(Hex("#5AAE63")));
                    k.BoxAt(V(0f, y0 + th * 0.5f, zs - 0.006f), 0.008f, sh, 0.002f, Glow(Pal.Paper));
                    k.Torus(V(0f, y0 + th * 0.5f, zs - 0.007f), sh * 0.17f, 0.004f, Glow(Pal.Paper), ToFront, 360f, 14, 4);
                }
                else if (show == 2)
                {
                    Color[] bars = { Pal.Paper, Pal.Yellow, Pal.Teal, Pal.Green, Pal.Pink, Pal.Red, Pal.Blue };
                    for (int i = 0; i < 7; i++) k.BoxAt(V(-sw * 0.5f + (i + 0.5f) * sw / 7f, y0 + th * 0.5f, zs - 0.002f), sw / 7f, sh, 0.002f, Glow(bars[i]));
                }
                else
                {
                    k.BoxAt(V(0f, y0 + th * 0.5f, zs - 0.002f), sw, sh, 0.002f, Glow(Hex("#274B7A")));
                    k.BoxAt(V(0f, y0 + th * 0.5f - sh * 0.38f, zs - 0.004f), sw, sh * 0.2f, 0.002f, Glow(Pal.Red));
                    k.BoxAt(V(-sw * 0.22f, y0 + th * 0.5f + sh * 0.05f, zs - 0.004f), sw * 0.4f, sh * 0.5f, 0.002f, Glow(Hex("#E8C9A8")));
                    k.BoxAt(V(sw * 0.2f, y0 + th * 0.5f + sh * 0.08f, zs - 0.004f), sw * 0.32f, sh * 0.03f, 0.002f, Glow(Pal.Paper));
                    k.BoxAt(V(sw * 0.2f, y0 + th * 0.5f - sh * 0.02f, zs - 0.004f), sw * 0.32f, sh * 0.03f, 0.002f, Glow(Pal.Paper));
                }
                k.BoxAt(V(tw * 0.5f - 0.04f, y0 + 0.012f, zs - 0.001f), 0.012f, 0.004f, 0.002f, Glow(Pal.Green));
                // Soundbar, loudspeakers, plant and remote.
                if (X > 1.2)
                {
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        float sxp = sx * (X * 0.5f - 0.1f);
                        k.RBox(V(sxp, top, zc), 0.13f, 0.62f, 0.14f, 0.02f, wood2);
                        k.Cyl(V(sxp, top + 0.43f, zf - 0.002f), 0.04f, 0.008f, Plastic(Pal.Rubber), 10, -1f, ToFront);
                        k.Cyl(V(sxp, top + 0.2f, zf - 0.002f), 0.05f, 0.008f, Plastic(Pal.Rubber), 10, -1f, ToFront);
                        k.Ball(V(sxp, top + 0.43f, zf - 0.007f), 0.026f, Plastic(Pal.Iron), 6, 4);
                    }
                    Props.Plant(k, V(X * 0.5f - 0.28f, top, zc), 0.3f, k.Chance(6, 0.5f) ? 1 : 3, 7, 0.9f);
                }
                k.RBox(V(-tw * 0.5f - 0.1f, top, zf + 0.05f), 0.05f, 0.015f, 0.17f, 0.007f, black, 1, Yaw(14f));
                Props.BookStack(k, V(tw * 0.5f + 0.2f, top, zc), 12, 8f);
            }
        }

        static void Wardrobe(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = Mathf.Min(c.L - Margin * 2f, 2.0f), D = Mathf.Min(c.S - Margin * 2f, 0.62f), H = 1.95f, zc = c.S * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
                Color woodC = k.Pick(new[] { Pal.Oak, Pal.Walnut, Pal.White, Pal.Ash, Pal.Honey }, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.84f)), brass = Metal(k.Chance(2, 0.5f) ? Pal.Brass : Pal.Chrome);
                k.Box(V(0f, 0f, zc + 0.01f), X - 0.06f, 0.08f, D - 0.06f, wood2);
                k.Slab(V(0f, 0.08f, zc), X, H - 0.14f, D, 0.02f, 0.008f, wood);
                k.Slab(V(0f, H - 0.06f, zc), X + 0.04f, 0.06f, D + 0.03f, 0.02f, 0.012f, wood2);
                k.Slab(V(0f, H - 0.075f, zc), X + 0.012f, 0.02f, D + 0.01f, 0.02f, 0.006f, wood);
                int n = Mathf.Max(2, Mathf.RoundToInt(X / 0.5f));
                if (n % 2 == 1) n++;
                float dw = X / n, dTop = H - 0.1f, dBot = 0.42f;
                bool mirror = X > 1.2f && k.Chance(3, 0.6f);
                int mi = n / 2 - 1 + (k.Chance(4, 0.5f) ? 1 : 0);
                for (int i = 0; i < n; i++)
                {
                    float x = -X * 0.5f + (i + 0.5f) * dw;
                    float dh = dTop - dBot - 0.01f, cy = dBot + 0.005f + dh * 0.5f;
                    k.Panel(V(x, cy, zf), dw - 0.012f, dh, 0.02f, 0.012f, 0.006f, wood, 2);
                    for(int j=-1;j<=1;j+=2)
                        k.BoxAt(V(x+j*(dw*.5f-.038f),cy,zf-.022f),.012f,dh-.085f,.009f,wood2);
                    if (mirror && i == mi)
                    {
                        k.Panel(V(x, cy, zf - 0.02f), dw - 0.1f, dh - 0.12f, 0.006f, 0.008f, 0.002f, SolidGlass(Pal.Mirror), 1);
                        k.BoxAt(V(x - dw * 0.1f, cy + dh * 0.15f, zf - 0.0275f), 0.025f, dh * 0.4f, 0.002f, Glow(Pal.White), Roll(15f));
                    }
                    else k.Panel(V(x, cy, zf - 0.02f), dw - 0.12f, dh - 0.16f, 0.008f, 0.01f, 0.003f, wood2, 2);
                    float hx = (i % 2 == 0 ? 1f : -1f) * (dw * 0.5f - 0.05f);
                    Props.Handle(k, V(x + hx, cy - 0.12f, zf - 0.02f), V(x + hx, cy + 0.12f, zf - 0.02f), 0.024f, brass, 0.008f);
                }
                int dn = Mathf.Max(1, n / 2);
                for (int i = 0; i < dn; i++)
                {
                    float w = X / dn, x = -X * 0.5f + (i + 0.5f) * w;
                    Props.Front(k, V(x, 0.08f + (dBot - 0.08f) * 0.5f, zf), w - 0.012f, dBot - 0.1f, wood, brass, 0, 0.02f);
                }
                // On top: suitcase, boxes, a folded blanket and a hat.
                float y = H;
                float sw = Mathf.Min(0.58f, X * 0.4f);
                k.RBox(V(-X * 0.5f + sw * 0.5f + 0.1f, y, zc), sw, 0.2f, 0.36f, 0.04f, Fabric(k.Pick(Pal.Fabrics, 8)), 2);
                k.Box(V(-X * 0.5f + sw * 0.5f + 0.1f, y + 0.2f, zc - 0.1f), 0.12f, 0.012f, 0.02f, Metal(Pal.Steel));
                k.Cyl(V(-X * 0.5f + sw * 0.5f + 0.1f, y + 0.06f, zc - 0.18f), 0.01f, 0.01f, Metal(Pal.Brass), 6, -1f, ToFront);
                Props.StorageBox(k, V(X * 0.5f - 0.3f, y, zc), 0.34f, 0.2f, 0.3f, Pal.Cardboard, 6f, true);
                Props.StorageBox(k, V(X * 0.5f - 0.3f, y + 0.2f, zc), 0.28f, 0.16f, 0.24f, Pal.Shade(Pal.Cardboard, 0.9f), -12f, true);
                k.Lathe(V(0f, y, zc), Prof(0f, 0f, 0.14f, 0f, 0.14f, 0.012f, 0.075f, 0.02f, 0.07f, 0.09f, 0f, 0.09f), Fabric(k.Pick(Pal.Fabrics, 11)), 12);
            }
        }

        static void Mirror(Kit k, Ctx c)
        {
            float W = Mathf.Min(Mathf.Min(c.w, c.d) - Margin * 2f - 0.12f, 0.62f), H = 1.62f, zb = c.d * 0.5f - Margin - 0.22f;
            Color woodC = k.Pick(new[] { Pal.Walnut, Pal.Oak, Pal.Honey, Pal.White, Pal.Dark }, 1);
            Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.82f)), brass = Metal(Pal.Brass);
            // Legs (hidden behind the frame).
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float x = sx * (W * 0.5f - 0.02f);
                k.Rod(V(x, 1.0f, zb + 0.03f), V(x * 1.3f, 0f, zb + 0.34f), 0.018f, wood2, 6, 0.014f, false, false);
                k.Rod(V(sx * (W * 0.5f + 0.045f), 0.85f, zb - 0.04f), V(sx * (W * 0.5f + 0.045f), 0f, zb - 0.1f), 0.018f, wood2, 6, 0.016f, false, false);
                k.Cyl(V(sx * (W * 0.5f + 0.045f), 0.85f, zb - 0.04f), 0.03f, 0.04f, brass, 8, -1f, Roll(90f) * Quaternion.identity);
            }
            k.Slab(V(0f, 0f, zb - 0.1f), W + 0.18f, 0.03f, 0.1f, 0.03f, 0.008f, wood2, default, 2);
            using (k.At(V(0f, 0.06f, zb), Pitch(7f)))
            {
                float cy = H * 0.5f + 0.03f;
                k.Panel(V(0f, cy, 0f), W, H, 0.05f, W * 0.5f, 0.014f, wood, 5);
                k.Panel(V(0f, cy, -0.0485f), W - 0.1f, H - 0.1f, 0.01f, W * 0.5f - 0.05f, 0.003f, MaterialCache.Get(Pal.Mirror,SurfaceKind.Glass), 5);
                for(int j=-1;j<=1;j+=2)
                    k.Cyl(V(j*W*.5f,cy,0),.033f,.045f,brass,12,-1f,Roll(j*90));
                k.BoxAt(V(-W * 0.18f, cy + H * 0.14f, -0.0605f), 0.03f, H * 0.34f, 0.002f, Glow(Pal.White), Roll(14f));
                k.BoxAt(V(-W * 0.08f, cy + H * 0.1f, -0.0605f), 0.012f, H * 0.2f, 0.002f, Glow(Pal.White), Roll(14f));
                // A scarf over one side and a hat on the top.
                k.Cloth(V(W * 0.2f, cy + H * 0.5f - 0.04f, -0.05f), 0.1f, 0.5f, Fabric(k.Pick(Pal.Accents, 4)), 2, 0.02f, 0.2f);
                k.Pill(V(W * 0.1f, cy + H * 0.5f - 0.025f, -0.045f), V(W * 0.3f, cy + H * 0.5f - 0.025f, -0.045f), 0.022f, Fabric(k.Pick(Pal.Accents, 4)), 6);
            }
            // Pouf and shoes in front.
            k.Cyl(V(0.22f, 0f, -0.12f), 0.15f, 0.3f, Fabric(k.Pick(Pal.Fabrics, 6)), 12, 0.13f);
            k.Cushion(V(0.22f, 0.3f, -0.12f), 0.3f, 0.04f, 0.3f, Fabric(k.Pick(Pal.Fabrics, 6)), 1f, 0.9f);
            for (int i = 0; i < 2; i++)
            {
                using (k.At(V(-0.22f + i * 0.09f, 0f, -0.28f), 10f - i * 8f))
                {
                    k.RBox(V(0f, 0.01f, 0f), 0.075f, 0.05f, 0.19f, 0.022f, Fabric(Pal.Red));
                    k.Box(V(0f, 0f, 0f), 0.08f, 0.012f, 0.2f, Plastic(Pal.White));
                    k.RBox(V(0f, 0.04f, -0.02f), 0.065f, 0.03f, 0.1f, 0.014f, Fabric(Pal.Paper));
                }
            }
        }

        // ------------------------------------------------------------------ kitchen

        static void KitchenSink(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = Mathf.Min(c.L - Margin * 2f, 1.9f), D = Mathf.Min(c.S - Margin * 2f, 0.62f), zc = c.S * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f, zb = zc + D * 0.5f;
                Color woodC = k.Pick(new[] { Pal.White, Pal.Cream, Pal.Oak, Hex("#CFE3DA"), Pal.Teal }, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.85f)), chrome = Metal(Pal.Chrome), steel = Metal(Pal.Steel);
                Material top = Ceramic(k.Pick(new[] { Hex("#D9DCE2"), Pal.Cream, Hex("#8A8F98") }, 2));
                float ty = 0.86f;
                k.Box(V(0f, 0f, zc + 0.02f), X - 0.06f, 0.08f, D - 0.06f, wood2);
                k.Slab(V(0f, 0.08f, zc), X, ty - 0.08f, D, 0.015f, 0f, wood);
                int n = Mathf.Max(1, Mathf.RoundToInt(X / 0.5f));
                for (int i = 0; i < n; i++)
                {
                    float w = X / n, x = -X * 0.5f + (i + 0.5f) * w;
                    Props.Front(k, V(x, 0.08f + (ty - 0.08f) * 0.5f - 0.02f, zf), w - 0.012f, ty - 0.14f, wood, chrome, 2, 0.02f);
                }
                // Sink position: right side when there is a drainboard.
                bool board = X > 1.3f;
                float sw = board ? Mathf.Min(0.8f, X * 0.42f) : X - 0.2f, sd = Mathf.Min(0.4f, D - 0.18f);
                float sx = board ? X * 0.5f - sw * 0.5f - 0.04f : 0f, sz = zc - 0.01f;
                float x0 = sx - sw * 0.5f, x1 = sx + sw * 0.5f, z0 = sz - sd * 0.5f, z1 = sz + sd * 0.5f;
                float th = 0.04f;
                k.Slab(V((-X * 0.5f + x0) * 0.5f, ty, zc), x0 + X * 0.5f, th, D + 0.03f, 0.012f, 0.006f, top);
                k.Slab(V((x1 + X * 0.5f) * 0.5f, ty, zc), X * 0.5f - x1, th, D + 0.03f, 0.012f, 0.006f, top);
                k.Slab(V(sx, ty, (zf - 0.015f + z0) * 0.5f), sw, th, z0 - zf + 0.015f, 0.01f, 0.006f, top);
                k.Slab(V(sx, ty, (z1 + zb + 0.015f) * 0.5f), sw, th, zb + 0.015f - z1, 0.01f, 0.006f, top);
                float by = ty + th - 0.004f;
                k.Basin(V(sx, by, sz), sw - 0.04f, 0.17f, sd - 0.04f, steel);
                k.Cyl(V(sx, by - 0.168f, sz), 0.035f, 0.004f, Metal(Pal.Iron), 8);
                if (sw > 0.6f) k.Box(V(sx, by - 0.17f, sz), 0.02f, 0.17f, sd - 0.04f, steel);
                k.Slab(V(sx, by + 0.002f, sz), sw + 0.01f, 0.004f, sd + 0.01f, 0.01f, 0.002f, steel);
                // Tall faucet, mixer lever and dish soap.
                float fy = ty + th;
                float fx = sx, fz = zb - 0.08f;
                k.Cyl(V(fx, fy, fz), 0.03f, 0.05f, chrome, 8, 0.024f);
                k.Tube(0.014f, chrome, 0.07f, V(fx, fy + 0.05f, fz), V(fx, fy + 0.3f, fz), V(fx, fy + 0.34f, fz - 0.02f), V(fx, fy + 0.34f, fz - 0.2f), V(fx, fy + 0.28f, fz - 0.2f));
                k.Pill(V(fx + 0.025f, fy + 0.07f, fz), V(fx + 0.1f, fy + 0.12f, fz), 0.009f, chrome, 6);
                Props.Bottle(k, V(sx + sw * 0.5f - 0.05f, fy, fz + 0.01f), 0.03f, 0.17f, Plastic(Pal.Green), Plastic(Pal.White), 8);
                k.RBox(V(sx - sw * 0.5f + 0.06f, fy, sz + 0.1f), 0.07f, 0.025f, 0.045f, 0.01f, Food(Pal.Yellow), 1, Yaw(20f));
                // Left side: drainboard with a rack of plates and glasses, a plant and a towel.
                if (board)
                {
                    float rx = (-X * 0.5f + x0) * 0.5f - 0.05f, rz = zc + 0.02f;
                    k.Box(V(rx, fy, rz), 0.42f, 0.01f, 0.3f, steel);
                    for (int i = 0; i < 5; i++) k.Cyl(V(rx - 0.16f + i * 0.08f, fy + 0.01f, rz - 0.02f), 0.14f, 0.003f, Ceramic(i % 2 == 0 ? Pal.White : Pal.Cream), 12, -1f, ToFront);
                    k.Pill(V(rx - 0.19f, fy + 0.012f, rz - 0.1f), V(rx + 0.19f, fy + 0.012f, rz - 0.1f), 0.004f, steel, 4);
                    k.Pill(V(rx - 0.19f, fy + 0.012f, rz + 0.08f), V(rx + 0.19f, fy + 0.012f, rz + 0.08f), 0.004f, steel, 4);
                    k.Cyl(V(rx + 0.14f, fy + 0.012f, rz + 0.14f), 0.026f, 0.1f, Glass(Pal.GlassBlue, 0.5f), 8, 0.03f);
                    k.Cyl(V(rx + 0.07f, fy + 0.012f, rz + 0.14f), 0.026f, 0.1f, Glass(Pal.GlassBlue, 0.5f), 8, 0.03f);
                    Props.Plant(k, V(-X * 0.5f + 0.16f, fy, zb - 0.14f), 0.3f, 0, 31, 0.8f);
                    k.Cloth(V(-X * 0.5f + 0.2f, ty - 0.1f, zf - 0.045f), 0.18f, 0.3f, Fabric(k.Pick(Pal.Fabrics, 5)), 2, 0.012f);
                    k.Pill(V(-X * 0.5f + 0.1f, ty - 0.08f, zf - 0.04f), V(-X * 0.5f + 0.3f, ty - 0.08f, zf - 0.04f), 0.01f, chrome, 5);
                }
                // Tiled splashback with a window sill shelf.
                Material tile = Ceramic(k.Pick(new[] { Pal.Tile, Pal.White, Hex("#F0D9B5"), Hex("#CFE3DA") }, 5));
                k.Box(V(0f, fy, zb - 0.01f), X, 0.55f, 0.025f, tile);
                for (int i = 1; i < 3; i++) k.BoxAt(V(0f, fy + i * 0.18f, zb - 0.0235f), X, 0.006f, 0.002f, Ceramic(Pal.Steel));
            }
        }

        static void Microwave(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f, 0.84f), D = Mathf.Min(c.d - Margin * 2f, 0.6f), zc = c.d * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
            Color woodC = k.Pick(new[] { Pal.White, Pal.Cream, Pal.Oak, Hex("#CFE3DA") }, 1);
            Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.85f)), chrome = Metal(Pal.Chrome), top = Ceramic(Hex("#D9DCE2"));
            k.Box(V(0f, 0f, zc + 0.01f), W - 0.06f, 0.07f, D - 0.06f, wood2);
            k.Slab(V(0f, 0.07f, zc), W, 0.74f, D, 0.015f, 0f, wood);
            Props.Front(k, V(0f, 0.6f, zf), W - 0.02f, 0.2f, wood, chrome, 0, 0.02f);
            Props.Front(k, V(-W * 0.25f, 0.27f, zf), W * 0.5f - 0.02f, 0.5f, wood, chrome, 2, 0.02f);
            Props.Front(k, V(W * 0.25f, 0.27f, zf), W * 0.5f - 0.02f, 0.5f, wood, chrome, 3, 0.02f);
            k.Slab(V(0f, 0.81f, zc - 0.01f), W + 0.02f, 0.04f, D + 0.03f, 0.012f, 0.006f, top);
            float y = 0.85f, mw = 0.52f, mh = 0.3f, md = 0.38f, mz = zc + 0.03f, mzf = mz - md * 0.5f;
            Color bodyC = k.Pick(new[] { Pal.Steel, Pal.Appliance, Pal.Black, Pal.Cream }, 2);
            Material body = Metal(bodyC), dark = Plastic(Pal.Black);
            for (int sx = -1; sx <= 1; sx += 2) k.Cyl(V(sx * (mw * 0.5f - 0.04f), y, mz), 0.018f, 0.012f, Plastic(Pal.Rubber), 6);
            k.Slab(V(0f, y + 0.012f, mz), mw, mh - 0.012f, md, 0.02f, 0.01f, body);
            float dw = mw - 0.17f;
            k.Panel(V(-0.065f, y + 0.012f + mh * 0.5f - 0.006f, mzf), dw, mh - 0.04f, 0.022f, 0.012f, 0.006f, body, 2);
            k.BoxAt(V(-0.065f, y + mh * 0.5f + 0.006f, mzf - 0.0235f), dw - 0.07f, mh - 0.11f, 0.003f, SolidGlass(Hex("#2A2F36")));
            k.BoxAt(V(-0.065f, y + mh * 0.5f + 0.006f, mzf - 0.026f), dw - 0.12f, mh - 0.16f, 0.002f, Glow(Pal.Shade(Pal.Orange, 0.45f)));
            k.Cyl(V(-0.065f, y + 0.045f + 0.012f, mzf - 0.0275f), 0.06f, 0.004f, Glass(Pal.GlassBlue, 0.4f), 12, -1f, ToFront * Quaternion.identity);
            Props.Handle(k, V(-0.065f - dw * 0.5f + 0.02f, y + mh * 0.5f - 0.07f, mzf - 0.021f), V(-0.065f - dw * 0.5f + 0.02f, y + mh * 0.5f + 0.09f, mzf - 0.021f), 0.022f, chrome, 0.007f);
            // Control strip.
            float cx = mw * 0.5f - 0.04f;
            k.Panel(V(cx - 0.0f, y + 0.012f + (mh - 0.012f) * 0.5f, mzf), 0.075f, mh - 0.04f, 0.012f, 0.008f, 0.004f, Plastic(Pal.Iron), 1);
            k.BoxAt(V(cx, y + mh - 0.06f, mzf - 0.0135f), 0.055f, 0.026f, 0.002f, Glow(Pal.Black));
            k.BoxAt(V(cx, y + mh - 0.06f, mzf - 0.0155f), 0.04f, 0.014f, 0.002f, Glow(Pal.Green));
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                    k.BoxAt(V(cx - 0.014f + j * 0.028f, y + mh - 0.1f - i * 0.03f, mzf - 0.0145f), 0.022f, 0.02f, 0.003f, Plastic(Pal.Steel));
            Props.Knob(k, V(cx, y + 0.05f, mzf - 0.012f), 0.022f, Plastic(Pal.Steel));
            // Beside it: bread box with a loaf, toaster, fruit and a mug.
            float tx = -W * 0.5f + 0.0f;
            k.RBox(V(W * 0.5f - 0.14f, 0.85f, zc - 0.1f), 0.16f, 0.11f, 0.12f, 0.025f, Metal(Pal.Red));
            k.Box(V(W * 0.5f - 0.14f, 0.96f, zc - 0.1f - 0.025f), 0.1f, 0.008f, 0.02f, Metal(Pal.Chrome));
            for (int sx = -1; sx <= 1; sx += 2) k.Box(V(W * 0.5f - 0.14f + sx * 0.03f, 0.955f, zc - 0.1f), 0.04f, 0.012f, 0.1f, Food(Hex("#E0B070")));
            Props.FruitBowl(k, V(-W * 0.5f + 0.13f, 0.85f, zf + 0.16f), 0.075f, 5);
            Props.Mug(k, V(-W * 0.5f + 0.12f, 0.85f, zc + 0.14f), Ceramic(k.Pick(Pal.Accents, 3)), 110f);
        }

        // ------------------------------------------------------------------ bathroom

        static void Toilet(Kit k, Ctx c)
        {
            float cx = 0f;
            Color seatC = k.Chance(1, 0.5f) ? Pal.White : Pal.Cream;
            Material white = Ceramic(Pal.White), chrome = Metal(Pal.Chrome), seat = Plastic(seatC);
            float zb = c.d * 0.5f - Margin;
            float tz = zb - 0.1f;
            // Pedestal and oval bowl.
            k.LatheScaled(V(cx, 0f, tz - 0.3f), Prof(0f, 0f, 0.1f, 0f, 0.12f, 0.1f, 0.2f, 0.22f, 0.215f, 0.36f, 0.19f, 0.405f, 0.15f, 0.405f, 0f, 0.25f), new Vector3(0.9f, 1f, 1.32f), white, 16, default);
            k.LatheScaled(V(cx, 0.4f, tz - 0.3f), Prof(0.135f, 0f, 0.21f, 0f, 0.215f, 0.012f, 0.21f, 0.026f, 0.135f, 0.026f), new Vector3(0.9f, 1f, 1.32f), seat, 16);
            // Water and inner bowl.
            k.LatheScaled(V(cx, 0.375f, tz - 0.3f), Prof(0f, 0f, 0.13f, 0f, 0.14f, 0.02f, 0f, 0.03f), new Vector3(0.9f, 1f, 1.2f), Glass(Pal.GlassBlue, 0.7f), 14);
            // Tank, lid, button.
            k.RBox(V(cx, 0.1f, tz), 0.4f, 0.64f, 0.18f, 0.03f, white, 2);
            k.Slab(V(cx, 0.74f, tz), 0.43f, 0.03f, 0.2f, 0.04f, 0.01f, white);
            k.Cyl(V(cx - 0.08f, 0.77f, tz), 0.028f, 0.012f, chrome, 10);
            k.Cyl(V(cx + 0.08f, 0.77f, tz), 0.02f, 0.012f, chrome, 10);
            // Seat lid: open and leaning on the tank, or closed.
            if (k.Chance(2, 0.5f))
            {
                using (k.At(V(cx, 0.43f, tz - 0.12f), Pitch(100f)))
                    k.LatheScaled(V(0f, 0f, 0f), Prof(0f, 0f, 0.215f, 0f, 0.215f, 0.014f, 0f, 0.022f), new Vector3(0.9f, 1f, 1.32f), seat, 16, default);
            }
            else k.LatheScaled(V(cx, 0.426f, tz - 0.3f), Prof(0f, 0f, 0.215f, 0f, 0.215f, 0.014f, 0f, 0.024f), new Vector3(0.9f, 1f, 1.32f), seat, 16);
            // Hinges, toilet paper stand and brush.
            for (int sx = -1; sx <= 1; sx += 2) k.Cyl(V(cx + sx * 0.12f, 0.43f, tz - 0.1f), 0.015f, 0.025f, chrome, 6);
            float px = -0.34f, pz = zb - 0.06f;
            if (c.w > 0.9f)
            {
                k.Cyl(V(px, 0f, pz), 0.07f, 0.012f, chrome, 10);
                k.Rod(V(px, 0.012f, pz), V(px, 0.62f, pz), 0.01f, chrome, 6);
                k.Cyl(V(px, 0.3f, pz), 0.055f, 0.1f, Paper(Pal.White), 10, -1f, default);
                k.Pipe(V(px, 0.3f, pz), 0.058f, 0.02f, 0.1f, Paper(Pal.Cream), 10);
                k.Ball(V(px, 0.64f, pz), 0.03f, chrome, 6, 4);
                Vector3 bp = V(0.34f, 0f, zb - 0.12f);
                k.Lathe(bp, Prof(0f, 0f, 0.06f, 0f, 0.065f, 0.18f, 0.055f, 0.2f), Plastic(Pal.Teal), 10, default, 50f);
                k.Rod(bp + V(0f, 0.04f, 0f), bp + V(0.0f, 0.34f, -0.01f), 0.007f, Plastic(Pal.White), 5);
                k.Ball(bp + V(0f, 0.36f, -0.01f), 0.07f, Plastic(Pal.Pink), 6, 4);
            }
            // Mat in front.
            k.shadows = false;
            k.Slab(V(cx, 0f, tz - 0.55f), 0.5f, 0.012f, 0.28f, 0.1f, 0.004f, Fabric(k.Pick(Pal.Fabrics, 4)), default, 4);
            k.shadows = true;
        }

        static void BathSink(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f, 0.84f), D = Mathf.Min(c.d - Margin * 2f, 0.5f), zc = c.d * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f, zb = zc + D * 0.5f;
            Color woodC = k.Pick(new[] { Pal.White, Pal.Oak, Pal.Walnut, Pal.Ash }, 1);
            Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.85f)), chrome = Metal(Pal.Chrome), ceramic = Ceramic(Pal.White);
            k.Box(V(0f, 0f, zc + 0.01f), W - 0.06f, 0.08f, D - 0.06f, wood2);
            k.Slab(V(0f, 0.08f, zc), W, 0.72f, D, 0.015f, 0f, wood);
            Props.Front(k, V(-W * 0.25f, 0.45f, zf), W * 0.5f - 0.014f, 0.62f, wood, chrome, 2, 0.018f);
            Props.Front(k, V(W * 0.25f, 0.45f, zf), W * 0.5f - 0.014f, 0.62f, wood, chrome, 3, 0.018f);
            k.Slab(V(0f, 0.8f, zc - 0.005f), W + 0.04f, 0.04f, D + 0.03f, 0.012f, 0.006f, Ceramic(k.Pick(new[] { Pal.Cream, Hex("#D9DCE2"), Pal.White }, 2)));
            float y = 0.84f;
            // Vessel bowl.
            k.Lathe(V(0f, y, zc - 0.02f), Prof(0f, 0f, 0.07f, 0f, 0.13f, 0.03f, 0.19f, 0.1f, 0.2f, 0.135f, 0.185f, 0.135f, 0.17f, 0.1f, 0.06f, 0.05f, 0f, 0.045f), ceramic, 16, default, 50f);
            k.Cyl(V(0f, y + 0.05f, zc - 0.02f), 0.025f, 0.004f, chrome, 8);
            // Faucet and handles.
            float fz = zb - 0.07f;
            k.Cyl(V(0f, y, fz), 0.028f, 0.03f, chrome, 8);
            k.Tube(0.012f, chrome, 0.06f, V(0f, y + 0.03f, fz), V(0f, y + 0.26f, fz), V(0f, y + 0.27f, fz - 0.05f), V(0f, y + 0.25f, fz - 0.15f));
            k.Pill(V(0.03f, y + 0.07f, fz), V(0.09f, y + 0.1f, fz), 0.008f, chrome, 6);
            // Tall mirror on the back with a shelf.
            float my = 1.2f, mh = 0.62f;
            k.Panel(V(0f, my + mh * 0.5f, zb), W - 0.04f, mh, 0.03f, 0.04f, 0.01f, wood, 3);
            k.Panel(V(0f, my + mh * 0.5f, zb - 0.03f), W - 0.1f, mh - 0.07f, 0.006f, 0.03f, 0.002f, SolidGlass(Pal.Mirror), 3);
            k.BoxAt(V(-W * 0.2f, my + mh * 0.6f, zb - 0.0365f), 0.025f, mh * 0.5f, 0.002f, Glow(Pal.White), Roll(14f));
            k.Slab(V(0f, my - 0.03f, zb - 0.07f), W - 0.1f, 0.025f, 0.12f, 0.02f, 0.006f, Glass(Pal.GlassBlue, 0.45f));
            // Things on the counter.
            Props.Mug(k, V(W * 0.5f - 0.1f, y, zc + 0.05f), Ceramic(Pal.Teal), 0f, 0.8f);
            k.Rod(V(W * 0.5f - 0.1f, y + 0.04f, zc + 0.05f), V(W * 0.5f - 0.09f, y + 0.15f, zc + 0.06f), 0.006f, Plastic(Pal.Pink), 5);
            k.Rod(V(W * 0.5f - 0.1f, y + 0.04f, zc + 0.05f), V(W * 0.5f - 0.115f, y + 0.14f, zc + 0.04f), 0.006f, Plastic(Pal.Blue), 5);
            Props.Bottle(k, V(-W * 0.5f + 0.1f, y, zc + 0.1f), 0.03f, 0.15f, Plastic(Pal.Yellow), Metal(Pal.Chrome), 8);
            k.RBox(V(-W * 0.5f + 0.17f, y, zc - 0.06f), 0.09f, 0.02f, 0.06f, 0.012f, Plastic(Pal.Green), 1, Yaw(14f));
            k.RBox(V(-W * 0.5f + 0.2f, y, zc + 0.14f), 0.16f, 0.07f, 0.1f, 0.02f, Fabric(Pal.Paper));
            k.RBox(V(-W * 0.5f + 0.2f, y + 0.07f, zc + 0.14f), 0.15f, 0.06f, 0.09f, 0.02f, Fabric(Pal.Pink));
            // Towel on a ring beside the cabinet.
            k.Torus(V(W * 0.5f + 0.0f, 0.55f, zf + 0.02f), 0.05f, 0.006f, chrome, Roll(90f) * ToFront * Quaternion.identity, 360f, 10, 4);
        }

        static void Bathtub(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = Mathf.Min(c.L - Margin * 2f, 1.78f), Z = Mathf.Min(c.S - Margin * 2f, 0.82f), zc = c.S * 0.5f - Margin - Z * 0.5f, H = 0.58f, t = 0.075f;
                Material white = Ceramic(Pal.White), chrome = Metal(Pal.Chrome);
                // Feet.
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                        k.Cyl(V(sx * (X * 0.5f - 0.1f), 0f, zc + sz * (Z * 0.5f - 0.1f)), 0.03f, 0.08f, chrome, 8, 0.045f);
                float hx = X * 0.5f, hz = Z * 0.5f;
                k.RBox(V(0f, 0.07f, zc - hz + t * 0.5f), X, H - 0.07f, t, 0.03f, white, 2);
                k.RBox(V(0f, 0.07f, zc + hz - t * 0.5f), X, H - 0.07f, t, 0.03f, white, 2);
                k.RBox(V(-hx + t * 0.5f, 0.07f, zc), t, H - 0.07f, Z - 0.02f, 0.03f, white, 2);
                k.RBox(V(hx - t * 0.5f, 0.07f, zc), t, H - 0.07f, Z - 0.02f, 0.03f, white, 2);
                k.RBox(V(0f, 0.07f, zc), X - t, 0.06f, Z - t, 0.02f, white);
                k.Basin(V(0f, H - 0.012f, zc), X - t * 2f + 0.012f, H - 0.12f, Z - t * 2f + 0.012f, Ceramic(Hex("#EEF4F6")));
                // Water, foam and toys.
                float wy = H - 0.14f;
                k.BoxAt(V(0f, wy, zc), X - t * 2f - 0.01f, 0.004f, Z - t * 2f - 0.01f, Glass(Pal.GlassBlue, 0.55f));
                for (int i = 0; i < 9; i++)
                {
                    float fx = k.Range(60 + i, -hx + 0.3f, hx - 0.28f), fz = zc + k.Range(80 + i, -hz + 0.2f, hz - 0.2f), fs = k.Range(100 + i, 0.07f, 0.15f);
                    k.Ball(V(fx, wy + fs * 0.1f, fz), fs, fs * 0.55f, fs, Plastic(Pal.White), 8, 4);
                }
                Vector3 dp = V(hx * 0.3f, wy + 0.03f, zc - 0.05f);
                k.Ball(dp, 0.09f, 0.07f, 0.075f, Plastic(Pal.Yellow), 8, 5);
                k.Ball(dp + V(0.05f, 0.05f, 0f), 0.055f, Plastic(Pal.Yellow), 8, 5);
                k.Ball(dp + V(0.085f, 0.05f, 0f), 0.025f, 0.012f, 0.025f, Plastic(Pal.Orange), 6, 3);
                // Rim: soft roll around the top.
                float ry = H - 0.005f;
                k.Pill(V(-hx + 0.035f, ry, zc - hz + 0.035f), V(hx - 0.035f, ry, zc - hz + 0.035f), 0.03f, white, 8);
                k.Pill(V(-hx + 0.035f, ry, zc + hz - 0.035f), V(hx - 0.035f, ry, zc + hz - 0.035f), 0.03f, white, 8);
                k.Pill(V(-hx + 0.035f, ry, zc - hz + 0.035f), V(-hx + 0.035f, ry, zc + hz - 0.035f), 0.03f, white, 8);
                k.Pill(V(hx - 0.035f, ry, zc - hz + 0.035f), V(hx - 0.035f, ry, zc + hz - 0.035f), 0.03f, white, 8);
                // Faucet at the left end, with two handles, and a hand shower on a hook.
                float fx0 = -hx + 0.035f;
                k.Cyl(V(fx0 + 0.0f, H, zc + hz - 0.045f), 0.03f, 0.02f, chrome, 8);
                k.Tube(0.014f, chrome, 0.05f, V(fx0 + 0.015f, H + 0.02f, zc + hz - 0.045f), V(fx0 + 0.015f, H + 0.2f, zc + hz - 0.045f), V(fx0 + 0.1f, H + 0.22f, zc + hz - 0.12f), V(fx0 + 0.1f, H + 0.17f, zc + hz - 0.2f));
                for (int sx = -1; sx <= 1; sx += 2) k.Cyl(V(fx0 + sx * 0.14f + 0.015f, H, zc + hz - 0.045f), 0.02f, 0.05f, chrome, 6);
                // Things on the back rim: bottles, soap and a folded towel.
                float bx = hx - 0.3f;
                Props.Bottle(k, V(bx, H + 0.025f, zc + hz - 0.04f), 0.032f, 0.19f, Plastic(Pal.Purple), Plastic(Pal.White));
                Props.Bottle(k, V(bx + 0.08f, H + 0.025f, zc + hz - 0.04f), 0.028f, 0.15f, Plastic(Pal.Green), Plastic(Pal.White));
                k.RBox(V(bx - 0.12f, H + 0.025f, zc + hz - 0.04f), 0.09f, 0.03f, 0.06f, 0.012f, Plastic(Pal.Pink), 1, Yaw(10f));
                k.Cushion(V(0.1f, H + 0.02f, zc + hz - 0.04f), 0.3f, 0.08f, 0.09f, Fabric(k.Pick(Pal.Fabrics, 3)), 0.5f, 0.3f);
            }
        }

        static void Washer(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f - 0.3f, 0.64f), D = Mathf.Min(c.d - Margin * 2f, 0.6f), zc = c.d * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f, H = 0.88f;
            float cx = -c.w * 0.5f + Margin + W * 0.5f + 0.02f;
            Color bodyC = k.Pick(new[] { Pal.Appliance, Pal.Steel, Pal.Cream }, 1);
            Material body = Metal(bodyC), chrome = Metal(Pal.Chrome), dark = Plastic(Pal.Black);
            using (k.At(V(cx, 0f, 0f)))
            {
                for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) k.Cyl(V(sx * (W * 0.5f - 0.05f), 0f, zc + sz * (D * 0.5f - 0.05f)), 0.025f, 0.03f, Plastic(Pal.Rubber), 6);
                k.Slab(V(0f, 0.03f, zc), W, H - 0.03f, D, 0.03f, 0.015f, body);
                float cy = 0.4f;
                // Door: chrome ring, glass window, clothes inside.
                k.Cyl(V(0f, cy, zf + 0.002f), 0.205f, 0.012f, Metal(Pal.Rubber), 18, -1f, ToFront);
                k.Cyl(V(0f, cy, zf + 0.004f), 0.2f, 0.03f, Plastic(Pal.Iron), 20, -1f, ToFront);
                k.Cyl(V(0f, cy, zf - 0.02f), 0.17f, 0.012f, Glass(Pal.GlassBlue, 0.4f), 20, -1f, ToFront);
                k.Torus(V(0f, cy, zf - 0.0235f), 0.185f, 0.016f, chrome, Upright, 360f, 22, 6);
                k.Cyl(V(0f, cy, zf + 0.025f), 0.15f, 0.03f, Plastic(Pal.Rubber), 16, -1f, ToFront);
                Color[] cl = { Pal.Pink, Pal.Blue, Pal.Paper, Pal.Yellow };
                for (int i = 0; i < 4; i++)
                    k.Ball(V(-0.06f + (i % 2) * 0.1f, cy - 0.05f + (i / 2) * 0.1f, zf + 0.05f - i * 0.004f), 0.1f, 0.08f, 0.04f, Fabric(cl[(i + k.Int(2, 4)) % 4]), 8, 5);
                k.BoxAt(V(0.0f, cy + 0.17f, zf - 0.0235f), 0.02f, 0.012f, 0.004f, Metal(Pal.Steel));
                // Control panel above the door: drawer, dial, display and buttons.
                float py = 0.75f;
                k.RBoxAt(V(0f, py, zf - 0.004f), W - 0.04f, 0.19f, 0.012f, 0.012f, Plastic(Pal.Shade(bodyC, 0.93f)));
                k.RBoxAt(V(-W * 0.26f, py, zf - 0.012f), W * 0.3f, 0.1f, 0.012f, 0.008f, Plastic(Pal.Paper));
                k.Pill(V(-W * 0.34f, py, zf - 0.02f), V(-W * 0.18f, py, zf - 0.02f), 0.004f, Metal(Pal.Steel), 4);
                k.Cyl(V(W * 0.08f, py, zf - 0.007f), 0.052f, 0.02f, Plastic(Pal.Steel), 14, -1f, ToFront);
                k.BoxAt(V(W * 0.08f, py + 0.03f, zf - 0.029f), 0.008f, 0.03f, 0.002f, Plastic(Pal.Red));
                k.BoxAt(V(W * 0.31f, py + 0.03f, zf - 0.011f), 0.1f, 0.05f, 0.003f, Glow(Pal.Screen));
                k.BoxAt(V(W * 0.31f, py + 0.03f, zf - 0.013f), 0.07f, 0.025f, 0.002f, Glow(Pal.ScreenGlow));
                for (int i = 0; i < 3; i++) k.Cyl(V(W * 0.24f + i * 0.04f, py - 0.04f, zf - 0.007f), 0.012f, 0.008f, Plastic(Pal.Steel), 8, -1f, ToFront);
                // On top: detergent, softener, a folded towel and a sock.
                float ty = H;
                Props.Bottle(k, V(-W * 0.3f, ty, zc + 0.08f), 0.05f, 0.26f, Plastic(Pal.Blue), Plastic(Pal.White), 10);
                k.BoxAt(V(-W * 0.3f, ty + 0.1f, zc + 0.08f - 0.0505f), 0.07f, 0.1f, 0.003f, Paper(Pal.Paper));
                Props.Bottle(k, V(-W * 0.12f, ty, zc + 0.12f), 0.04f, 0.22f, Plastic(Pal.Pink), Plastic(Pal.White), 10);
                k.RBox(V(W * 0.2f, ty, zc), 0.3f, 0.04f, 0.25f, 0.015f, Fabric(Pal.Teal), 1, Yaw(8f));
                k.RBox(V(W * 0.2f, ty + 0.04f, zc), 0.27f, 0.04f, 0.22f, 0.015f, Fabric(Pal.Paper), 1, Yaw(-4f));
                k.RBox(V(W * 0.2f, ty + 0.08f, zc), 0.24f, 0.035f, 0.2f, 0.015f, Fabric(Pal.Pink), 1, Yaw(6f));
            }
            // Laundry basket on the floor beside it.
            float bx = cx + W * 0.5f + 0.2f;
            Vector3 bp = V(Mathf.Min(bx, c.w * 0.5f - Margin - 0.17f), 0f, zc - 0.05f);
            k.Lathe(bp, Prof(0f, 0f, 0.13f, 0f, 0.16f, 0.3f, 0.17f, 0.3f, 0.15f, 0.28f, 0.13f, 0.03f), Plastic(Hex("#C9A77C")), 14, default, 50f);
            k.Torus(bp + V(0f, 0.3f, 0f), 0.165f, 0.01f, Plastic(Hex("#B08A5C")), default, 360f, 16, 4);
            for (int i = 0; i < 4; i++)
                k.Cushion(bp + V(Mathf.Cos(i * 1.7f) * 0.06f, 0.26f + (i % 2) * 0.03f, Mathf.Sin(i * 1.7f) * 0.06f), 0.16f, 0.07f, 0.12f, Fabric(Pal.Fabrics[(i * 3 + 1) % 10]), 0.7f, 0.5f, Yaw(i * 50f), 8, 4);
        }

        static void Clothesline(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, hx = X * 0.5f - 0.1f, ly = 1.78f;
                Material pole = Metal(Pal.Iron), base_ = Metal(Pal.Steel);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float x = sx * hx;
                    k.Cyl(V(x, 0f, 0f), 0.15f, 0.035f, Plastic(Pal.Rubber), 12, 0.13f);
                    k.Cyl(V(x, 0.035f, 0f), 0.028f, 1.88f, pole, 8, 0.022f);
                    k.RBox(V(x, 1.7f, 0f), 0.03f, 0.1f, 0.52f, 0.01f, pole);
                    k.Ball(V(x, 1.93f, 0f), 0.05f, base_, 8, 5);
                    for (int i = 0; i < 3; i++) k.Cyl(V(x, 1.7f + 0.1f, -0.2f + i * 0.2f), 0.012f, 0.03f, base_, 6);
                }
                Material line = Fabric(Pal.Cream);
                float[] zs = { -0.2f, 0f, 0.2f };
                for (int li = 0; li < 3; li++)
                {
                    float z = zs[li], y = ly + 0.04f;
                    k.Tube(0.004f, line, 0.3f, V(-hx, y, z), V(0f, y - 0.05f, z), V(hx, y, z));
                }
                // Washing on the front line and the middle one.
                for (int li = 0; li < 2; li++)
                {
                    float z = zs[li], x = -hx + 0.16f, yl = ly + 0.0f;
                    int i = 0;
                    while (x < hx - 0.2f && i < 10)
                    {
                        int kind = k.Int(200 + li * 17 + i, 5);
                        Color col = k.Pick(Pal.Fabrics, 210 + li * 11 + i);
                        float sag = -0.05f * (1f - Mathf.Pow(x / hx, 2f)) - 0.0f;
                        float top = yl + 0.045f + sag;
                        if (kind == 0 || kind == 1)
                        {
                            float w = 0.4f;
                            k.Cloth(V(x + w * 0.5f, top, z), w * 0.8f, 0.62f, Fabric(col), 3, 0.025f, 0.15f);
                            for (int sx = -1; sx <= 1; sx += 2)
                                k.RBoxAt(V(x + w * 0.5f + sx * w * 0.5f, top - 0.1f, z), 0.17f, 0.075f, 0.02f, 0.02f, Fabric(col), 1, Roll(sx * -30f));
                            x += w + 0.1f;
                        }
                        else if (kind == 2)
                        {
                            k.Cloth(V(x + 0.25f, top, z), 0.5f, 0.85f, Fabric(Pal.Mix(col, Pal.White, 0.4f)), 4, 0.03f, 0f);
                            k.BoxAt(V(x + 0.25f, top - 0.74f, z - 0.006f), 0.5f, 0.05f, 0.004f, Fabric(Pal.Shade(col, 0.9f)));
                            x += 0.6f;
                        }
                        else if (kind == 3)
                        {
                            for (int sx = 0; sx < 2; sx++) k.Cloth(V(x + 0.09f + sx * 0.19f, top, z), 0.16f, 0.62f, Fabric(Pal.Shade(Pal.Blue, 0.75f + sx * 0.08f)), 2, 0.012f, 0f);
                            x += 0.46f;
                        }
                        else
                        {
                            for (int sx = 0; sx < 2; sx++) k.Cloth(V(x + 0.05f + sx * 0.12f, top, z), 0.07f, 0.15f, Fabric(Pal.Mix(col, Pal.White, 0.5f)), 1, 0.005f, 0f);
                            x += 0.3f;
                        }
                        // Pegs.
                        k.RBox(V(x - 0.1f, top - 0.04f, z - 0.006f), 0.016f, 0.045f, 0.02f, 0.005f, Plastic(Pal.Accents[(i * 3) % 8]));
                        i++;
                    }
                }
                // Basket with the next load, a peg bag on the pole.
                float bx = -hx + 0.34f;
                k.Lathe(V(bx, 0f, 0.0f), Prof(0f, 0f, 0.15f, 0f, 0.19f, 0.3f, 0.2f, 0.3f, 0.18f, 0.27f, 0.15f, 0.03f), Plastic(Pal.Teal), 14, default, 50f);
                for (int i = 0; i < 4; i++)
                    k.Cushion(V(bx + Mathf.Cos(i * 1.7f) * 0.07f, 0.27f + (i % 2) * 0.03f, Mathf.Sin(i * 1.7f) * 0.07f), 0.2f, 0.08f, 0.15f, Fabric(Pal.Fabrics[(i * 3 + 2) % 10]), 0.7f, 0.5f, Yaw(i * 50f), 8, 4);
                k.Cushion(V(-hx + 0.08f, 1.2f, -0.05f), 0.1f, 0.18f, 0.07f, Fabric(Pal.Red), 0.5f, 0.5f, default, 8, 4);
            }
        }

        static void TrashBin(Kit k, Ctx c)
        {
            Material dark = Plastic(Pal.Iron), steel = Metal(Pal.Steel), bag = Plastic(Pal.Black);
            // Round bin with a pedal.
            Color binC = k.Pick(new[] { Pal.Steel, Pal.Cream, Pal.Teal, Pal.Green }, 1);
            Material bin = Metal(binC);
            Vector3 b1 = V(-0.2f, 0f, 0.1f);
            k.Lathe(b1, Prof(0f, 0f, 0.15f, 0f, 0.15f, 0.04f, 0.185f, 0.62f, 0.19f, 0.64f, 0.0f, 0.64f), bin, 16, default, 40f);
            k.Lathe(b1 + V(0f, 0.64f, 0f), Prof(0.195f, 0f, 0.19f, 0.03f, 0.14f, 0.07f, 0.05f, 0.09f, 0f, 0.092f), dark, 16, default, 50f);
            k.Ball(b1 + V(0f, 0.74f, 0f), 0.05f, steel, 6, 4);
            k.Box(b1 + V(-0.05f, 0.02f, -0.23f), 0.1f, 0.02f, 0.08f, dark);
            k.Rod(b1 + V(0f, 0.06f, -0.16f), b1 + V(0f, 0.03f, -0.22f), 0.008f, steel, 5);
            for (int i = 0; i < 2; i++) k.Torus(b1 + V(0f, 0.3f + i * 0.2f, 0f), 0.173f + i * 0.005f, 0.004f, steel, default, 360f, 16, 3);
            k.Box(b1 + V(-0.07f, 0.4f, -0.186f), 0.14f, 0.12f, 0.004f, Paper(Pal.Paper));
            // Recycling bin with a triangular arrows sign.
            Vector3 b2 = V(0.2f, 0f, 0.06f);
            Material blue = Plastic(Pal.Blue), blueD = Plastic(Pal.Shade(Pal.Blue, 0.82f));
            k.RBox(b2 + V(0f, 0.04f, 0f), 0.34f, 0.58f, 0.3f, 0.03f, blue, 2);
            k.RBox(b2, 0.31f, 0.05f, 0.27f, 0.012f, dark);
            k.RBox(b2 + V(0f, 0.62f, 0f), 0.37f, 0.045f, 0.33f, 0.02f, blueD);
            k.Box(b2 + V(0f, 0.665f, 0.02f), 0.2f, 0.01f, 0.12f, Plastic(Pal.Black));
            k.Torus(b2 + V(0f, 0.34f, -0.152f), 0.07f, 0.011f, Plastic(Pal.White), Upright, 360f, 3, 4);
            for (int i = 0; i < 2; i++) k.Cyl(b2 + V(0.12f + 0f, 0.02f, -0.1f + i * 0.2f), 0.025f, 0.02f, Plastic(Pal.Rubber), 6);
            // Loose bag, a flattened can, paper balls.
            Vector3 b3 = V(0.0f, 0f, -0.3f);
            k.Cushion(b3, 0.28f, 0.3f, 0.24f, bag, 0.7f, 0.6f, Yaw(12f), 10, 6);
            k.Ball(b3 + V(0.03f, 0.32f, 0f), 0.06f, bag, 6, 4);
            k.Ball(b3 + V(0f, 0.3f, 0.0f), 0.05f, bag, 5, 3);
            k.Cyl(V(-0.3f, 0f, -0.3f), 0.03f, 0.01f, Metal(Pal.Red), 8, -1f, Roll(90f));
            k.Ball(V(-0.08f, 0.025f, -0.38f), 0.07f, Paper(Pal.Paper), 6, 4);
            k.Ball(V(0.26f, 0.025f, -0.35f), 0.06f, Paper(Pal.Cream), 6, 4);
        }
    }
}
