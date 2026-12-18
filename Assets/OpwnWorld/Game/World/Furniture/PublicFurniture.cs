using UnityEngine;
using static OpwnWorld.Game.Kit;
using static OpwnWorld.Game.Surfaces;

namespace OpwnWorld.Game
{
    /// <summary>Commercial and public furniture: gym, bar, games, stage, salon, hospital, machines, shop fittings, cinema and lockers.</summary>
    public static partial class FurnitureBuilder
    {
        /// <summary>Wheel with a fork, standing on the floor under <paramref name="p"/> (the fork top).</summary>
        static void Caster(Kit k, Vector3 p, float r, Material fork, Material wheel)
        {
            k.Cyl(V(p.x, p.y - r * 2f, p.z), r * 0.42f, r * 2f, fork, 6);
            k.Rod(V(p.x - r * 0.28f, p.y - r, p.z), V(p.x + r * 0.28f, p.y - r, p.z), r, wheel, 8);
        }

        /// <summary>Dumbbell lying or standing: bar plus two hexagonal heads. Axis along X of the current frame.</summary>
        static void Dumbbell(Kit k, Vector3 p, float weight, Material head, Material bar)
        {
            float r = 0.03f + weight * 0.012f;
            k.Rod(p + V(-0.075f, 0f, 0f), p + V(0.075f, 0f, 0f), 0.012f, bar, 6);
            for (int s = -1; s <= 1; s += 2)
                k.Rod(p + V(s * 0.065f, 0f, 0f), p + V(s * 0.105f, 0f, 0f), r, head, 6);
        }

        // ------------------------------------------------------------------ gym

        static void Treadmill(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float W = Mathf.Min(c.S - Margin * 2f, 0.86f), Lz = Mathf.Min(c.L - Margin * 2f, 1.86f), hz = Lz * 0.5f, hx = W * 0.5f;
                Material frame = Plastic(Pal.Iron), black = Plastic(Pal.Black), rail = Plastic(Pal.Steel), chrome = Metal(Pal.Chrome);
                Material shell = Plastic(k.Pick(new[] { Pal.Black, Pal.Iron, Pal.White }, 1)), accent = Plastic(c.accent), belt = Plastic(Pal.Rubber);
                float deckLen = Lz - 0.32f, zd = -hz + deckLen * 0.5f, deckTop = 0.2f;
                // Deck with side rails, belt, rollers.
                k.Slab(V(0f, 0.09f, zd), W - 0.06f, 0.11f, deckLen, 0.03f, 0.012f, shell);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.Slab(V(sx * (hx - 0.09f), deckTop - 0.005f, zd), 0.1f, 0.03f, deckLen - 0.02f, 0.02f, 0.008f, rail);
                    for (int i = 0; i < 6; i++) k.BoxAt(V(sx * (hx - 0.09f), deckTop + 0.012f, -hz + 0.2f + i * (deckLen - 0.4f) / 5f), 0.07f, 0.004f, 0.02f, black);
                }
                k.Slab(V(0f, deckTop - 0.005f, zd), W - 0.32f, 0.02f, deckLen - 0.04f, 0.02f, 0.006f, belt);
                for (int i = 0; i < 12; i++) k.BoxAt(V(0f, deckTop + 0.0165f, -hz + 0.08f + i * (deckLen - 0.16f) / 11f), W - 0.34f, 0.002f, 0.012f, Plastic(Pal.Iron));
                k.Rod(V(-hx + 0.19f, deckTop - 0.01f, -hz + 0.02f), V(hx - 0.19f, deckTop - 0.01f, -hz + 0.02f), 0.025f, black, 8);
                k.Rod(V(-hx + 0.19f, 0.03f, -hz + 0.1f), V(hx - 0.19f, 0.03f, -hz + 0.1f), 0.022f, black, 6);
                for (int sx = -1; sx <= 1; sx += 2) k.Cyl(V(sx * (hx - 0.12f), 0f, -hz + 0.1f), 0.02f, 0.05f, Plastic(Pal.Rubber), 6);
                for (int sx = -1; sx <= 1; sx += 2) k.Cyl(V(sx * (hx - 0.12f), 0f, hz - 0.5f), 0.02f, 0.05f, Plastic(Pal.Rubber), 6);
                // Motor hood.
                float hzc = hz - 0.2f;
                k.RBox(V(0f, 0.08f, hzc), W - 0.02f, 0.4f, 0.42f, 0.05f, shell, 2);
                k.BoxAt(V(0f, 0.16f, hzc - 0.212f), W - 0.2f, 0.05f, 0.004f, accent);
                for (int i = 0; i < 4; i++) k.BoxAt(V(0f, 0.3f + i * 0.03f, hzc - 0.212f), W * 0.5f, 0.012f, 0.004f, Plastic(Pal.Iron));
                // Uprights and handrails.
                float pz = hz - 0.36f;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float x = sx * (hx - 0.06f);
                    k.Rod(V(x, 0.3f, pz + 0.1f), V(x, 1.08f, pz - 0.05f), 0.026f, frame, 8, 0.022f);
                    k.Tube(0.017f, chrome, 0.1f, V(x, 1.0f, pz - 0.04f), V(x * 1.0f, 0.97f, pz - 0.36f), V(x * 1.02f, 0.9f, pz - 0.62f), V(x, 0.52f, pz - 0.66f));
                    k.Pill(V(x, 0.97f, pz - 0.28f), V(x * 1.01f, 0.93f, pz - 0.52f), 0.024f, Plastic(Pal.Rubber), 8);
                }
                k.Rod(V(-hx + 0.06f, 1.02f, pz - 0.015f), V(hx - 0.06f, 1.02f, pz - 0.015f), 0.016f, frame, 6);
                // Console: slanted display, buttons, heart-rate grips, tray and bottle.
                float cy = 1.06f;
                using (k.At(V(0f, cy, pz - 0.02f), Pitch(24f)))
                {
                    k.RBox(V(0f, -0.02f, 0f), W - 0.1f, 0.3f, 0.1f, 0.03f, shell, 2);
                    k.BoxAt(V(0f, 0.13f, -0.052f), W * 0.5f, 0.2f, 0.004f, Glow(Pal.Screen));
                    k.BoxAt(V(-W * 0.06f, 0.15f, -0.055f), W * 0.3f, 0.1f, 0.003f, Glow(Pal.ScreenGlow));
                    k.BoxAt(V(W * 0.12f, 0.12f, -0.055f), W * 0.16f, 0.03f, 0.003f, Glow(Pal.Green));
                    for (int i = 0; i < 5; i++) k.Cyl(V(-W * 0.3f + i * W * 0.15f, 0.015f, -0.052f), 0.016f, 0.008f, i == 4 ? Plastic(Pal.Red) : Plastic(Pal.Steel), 8, -1f, ToFront);
                    k.Cyl(V(-W * 0.38f, 0.17f, -0.052f), 0.02f, 0.01f, Plastic(Pal.Teal), 8, -1f, ToFront);
                    k.Cyl(V(W * 0.38f, 0.17f, -0.052f), 0.02f, 0.01f, Plastic(Pal.Orange), 8, -1f, ToFront);
                }
                k.Slab(V(0f, cy + 0.12f, pz + 0.07f), W - 0.2f, 0.02f, 0.14f, 0.03f, 0.006f, shell, Pitch(-10f), 2);
                Props.Bottle(k, V(hx - 0.2f, cy + 0.145f, pz + 0.09f), 0.032f, 0.2f, Plastic(Pal.Teal), Plastic(Pal.White), 8);
                k.Cloth(V(-W * 0.12f, cy + 0.25f, pz + 0.01f), 0.22f, 0.28f, Fabric(Pal.Paper), 2, 0.015f);
                // Safety clip on a cord.
                k.RBox(V(0.06f, cy - 0.1f, pz - 0.07f), 0.04f, 0.03f, 0.03f, 0.008f, Plastic(Pal.Red));
                k.Tube(0.003f, Plastic(Pal.Black), 0.03f, V(0.06f, cy - 0.1f, pz - 0.07f), V(0.1f, cy - 0.2f, pz - 0.14f), V(0.06f, cy - 0.32f, pz - 0.16f));
            }
        }

        static void WeightRack(Kit k, Ctx c, float x, float w, int salt)
        {
            Material steel = Metal(Pal.Iron), black = Plastic(Pal.Black), chrome = Metal(Pal.Chrome);
            float zc = c.S * 0.5f - Margin - 0.2f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                k.Slab(V(x + sx * (w * 0.5f - 0.04f), 0f, zc), 0.07f, 0.06f, 0.36f, 0.02f, 0.006f, steel);
                k.Box(V(x + sx * (w * 0.5f - 0.04f), 0.06f, zc), 0.045f, 0.78f, 0.045f, steel);
            }
            for (int t = 0; t < 2; t++)
            {
                float y = 0.28f + t * 0.3f;
                k.RBox(V(x, y, zc), w - 0.05f, 0.025f, 0.34f, 0.01f, steel);
                k.Box(V(x, y + 0.025f, zc + 0.15f), w - 0.05f, 0.04f, 0.01f, steel);
                int n = Mathf.Max(3, Mathf.FloorToInt((w - 0.2f) / 0.2f));
                for (int i = 0; i < n; i++)
                {
                    float dx = x - (w - 0.2f) * 0.5f + (i + 0.5f) * (w - 0.2f) / n;
                    float weight = t * n + i;
                    Color head = i % 2 == 0 ? Pal.Black : Pal.Iron;
                    Dumbbell(k, V(dx, y + 0.025f + 0.03f + weight * 0.006f, zc - 0.06f), 1f + (weight % 4f), Metal(head), chrome);
                    using (k.At(V(dx, y + 0.025f + 0.04f, zc + 0.08f)))
                        Dumbbell(k, V(0f, 0f, 0f), 1f + (weight % 4f), Metal(head), chrome);
                }
            }
        }

        static void Weights(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f;
                Material steel = Metal(Pal.Iron), black = Plastic(Pal.Black), chrome = Metal(Pal.Chrome), pad = Fabric(k.Pick(new[] { Pal.Black, Pal.Red, Pal.Blue }, 1));
                Material plate = Metal(Pal.Black);
                bool bench = X > 1.3f;
                float rackX = bench ? X * 0.5f - 0.5f : 0f, benchX = -X * 0.5f + 0.5f;
                WeightRack(k, c, rackX, bench ? 0.86f : Mathf.Min(X, 0.9f), 3);
                if (bench)
                {
                    // Flat bench with barbell uprights and a loaded bar.
                    float bz = 0.0f;
                    k.RBox(V(benchX, 0.4f, bz), 0.3f, 0.08f, 0.9f, 0.03f, pad, 2);
                    k.Box(V(benchX, 0.0f, bz), 0.5f, 0.03f, 0.05f, steel);
                    k.Box(V(benchX, 0.0f, bz - 0.34f), 0.5f, 0.03f, 0.05f, steel);
                    k.Box(V(benchX, 0.0f, bz + 0.34f), 0.5f, 0.03f, 0.05f, steel);
                    k.Box(V(benchX - 0.0f, 0.03f, bz - 0.34f), 0.05f, 0.37f, 0.05f, steel);
                    k.Box(V(benchX - 0.0f, 0.03f, bz + 0.34f), 0.05f, 0.37f, 0.05f, steel);
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        float z = bz + sz * 0.17f - 0.0f;
                        k.Box(V(benchX - 0.34f, 0f, z), 0.06f, 1.1f, 0.06f, steel);
                        k.Box(V(benchX + 0.34f, 0f, z), 0.06f, 1.1f, 0.06f, steel);
                        k.Box(V(benchX - 0.34f, 0f, z), 0.18f, 0.03f, 0.06f, steel);
                        k.Box(V(benchX + 0.34f, 0f, z), 0.18f, 0.03f, 0.06f, steel);
                    }
                    float by = 1.04f;
                    k.Rod(V(benchX - 0.5f, by, bz), V(benchX + 0.5f, by, bz), 0.014f, chrome, 6);
                    // The bar is shown racked, with plates on both ends.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float px = benchX + s * 0.4f;
                        k.Rod(V(px, by, bz), V(px + s * 0.04f, by, bz), 0.12f, plate, 12);
                        k.Rod(V(px + s * 0.04f, by, bz), V(px + s * 0.07f, by, bz), 0.1f, Metal(Pal.Iron), 12);
                        k.Rod(V(px + s * 0.07f, by, bz), V(px + s * 0.1f, by, bz), 0.07f, Metal(Pal.Red), 10);
                    }
                    // Plate tree, kettlebell and mat.
                    float tx = benchX + 0.0f, tz = bz + 0.4f;
                    Vector3 kp = V(benchX + 0.55f, 0f, -0.3f);
                    k.Lathe(kp, Prof(0f, 0f, 0.09f, 0f, 0.1f, 0.05f, 0.07f, 0.17f, 0.0f, 0.17f), Metal(Pal.Black), 10);
                    k.Torus(kp + V(0f, 0.15f, 0f), 0.05f, 0.012f, Metal(Pal.Black), ToFront, 360f, 10, 5);
                    k.Torus(kp + V(0f, 0.22f, 0f), 0.04f, 0.01f, Metal(Pal.Black), Upright, 180f, 8, 4);
                    k.shadows = false;
                    k.Slab(V(benchX + 0.05f, 0f, -0.22f), 0.5f, 0.012f, 0.4f, 0.03f, 0.004f, Fabric(Pal.Teal), Yaw(6f));
                    k.shadows = true;
                }
                // Stacked plates and a towel.
                float sx2 = bench ? 0.1f : -X * 0.5f + 0.18f;
                for (int i = 0; i < 4; i++) k.Rod(V(sx2 - 0.0f, 0.02f + i * 0.032f, -0.28f), V(sx2 + 0.0f, 0.04f + i * 0.032f, -0.28f), 0.14f - i * 0.012f, plate, 12);
                k.Rod(V(sx2, 0.0f, -0.28f), V(sx2, 0.18f, -0.28f), 0.012f, Metal(Pal.Chrome), 6);
                k.Cushion(V(sx2 + 0.28f, 0f, -0.3f), 0.28f, 0.04f, 0.2f, Fabric(Pal.Paper), 0.5f, 0.3f, Yaw(10f), 8, 4);
                Props.Bottle(k, V(sx2 + 0.26f, 0.04f, -0.3f), 0.03f, 0.2f, Plastic(Pal.Teal), Plastic(Pal.White), 8);
            }
        }

        static void ExerciseBike(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float hz = Mathf.Min(c.L - Margin * 2f, 1.0f) * 0.5f;
                Material frame = Metal(k.Pick(new[] { Pal.Iron, Pal.Black, Pal.White }, 1)), accent = Plastic(c.accent), black = Plastic(Pal.Black), chrome = Metal(Pal.Chrome), rub = Plastic(Pal.Rubber);
                float fz = hz - 0.3f;
                float hubY = 0.4f, hubZ = fz;
                // Stabilisers and feet.
                k.RBox(V(0f, 0.02f, hz - 0.12f), 0.58f, 0.045f, 0.07f, 0.02f, frame);
                k.RBox(V(0f, 0.02f, -hz + 0.12f), 0.5f, 0.045f, 0.07f, 0.02f, frame);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.RBox(V(sx * 0.27f, 0f, hz - 0.12f), 0.07f, 0.03f, 0.1f, 0.012f, rub);
                    k.RBox(V(sx * 0.23f, 0f, -hz + 0.12f), 0.07f, 0.03f, 0.1f, 0.012f, rub);
                }
                // Main beams.
                k.Rod(V(0f, 0.06f, hz - 0.12f), V(0f, hubY, hubZ), 0.03f, frame, 8, 0.03f);
                k.Rod(V(0f, hubY, hubZ), V(0f, 0.5f, -hz + 0.28f), 0.03f, frame, 8);
                k.Rod(V(0f, 0.06f, -hz + 0.12f), V(0f, 0.5f, -hz + 0.28f), 0.026f, frame, 8);
                // Flywheel housing and brake knob.
                k.Rod(V(-0.055f, hubY, hubZ), V(0.055f, hubY, hubZ), 0.22f, accent, 18);
                k.Rod(V(-0.06f, hubY, hubZ), V(0.06f, hubY, hubZ), 0.12f, Plastic(Pal.Shade(c.accent, 0.8f)), 14);
                k.Rod(V(-0.07f, hubY, hubZ), V(0.07f, hubY, hubZ), 0.03f, chrome, 8);
                k.Cyl(V(0f, hubY + 0.2f, hubZ + 0.04f), 0.03f, 0.05f, Plastic(Pal.Red), 8);
                // Cranks and pedals.
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float up = sx > 0 ? 1f : -1f;
                    Vector3 hub = V(sx * 0.085f, hubY, hubZ), pedal = V(sx * 0.15f, hubY - up * 0.17f, hubZ + up * 0.02f);
                    k.Rod(hub, V(sx * 0.085f, pedal.y, pedal.z), 0.014f, chrome, 6);
                    k.RBox(pedal + V(0f, 0f, 0f), 0.09f, 0.03f, 0.14f, 0.008f, black, 1);
                    k.Box(pedal + V(0f, 0.03f, 0.06f), 0.08f, 0.04f, 0.015f, black);
                    k.Rod(V(sx * 0.085f, pedal.y, pedal.z), V(sx * 0.12f, pedal.y, pedal.z), 0.01f, chrome, 5);
                }
                // Seat post and saddle.
                float sy = 0.98f;
                k.Rod(V(0f, 0.5f, -hz + 0.28f), V(0f, sy, -hz + 0.2f), 0.024f, chrome, 8);
                k.Cyl(V(0f, 0.5f, -hz + 0.28f), 0.036f, 0.04f, black, 8);
                k.Rod(V(0f, sy, -hz + 0.2f), V(0f, sy + 0.04f, -hz + 0.22f), 0.012f, chrome, 6);
                k.Cushion(V(0f, sy + 0.04f, -hz + 0.2f), 0.26f, 0.08f, 0.17f, rub, 0.5f, 0.4f, default, 12, 5);
                k.Cushion(V(0f, sy + 0.04f, -hz + 0.34f), 0.12f, 0.06f, 0.14f, rub, 0.5f, 0.4f, default, 8, 4);
                // Handlebar stem, bars, grips and console.
                float hy = 1.08f, hzz = hz - 0.34f;
                k.Rod(V(0f, hubY + 0.1f, hubZ + 0.02f), V(0f, hy, hzz), 0.026f, frame, 8, 0.02f);
                k.Tube(0.015f, chrome, 0.07f, V(-0.22f, hy - 0.06f, hzz + 0.2f), V(-0.2f, hy, hzz + 0.02f), V(0.2f, hy, hzz + 0.02f), V(0.22f, hy - 0.06f, hzz + 0.2f));
                k.Pill(V(-0.22f, hy - 0.05f, hzz + 0.15f), V(-0.22f, hy - 0.06f, hzz + 0.25f), 0.022f, rub, 8);
                k.Pill(V(0.22f, hy - 0.05f, hzz + 0.15f), V(0.22f, hy - 0.06f, hzz + 0.25f), 0.022f, rub, 8);
                using (k.At(V(0f, hy + 0.02f, hzz - 0.0f), Pitch(30f)))
                {
                    k.RBox(V(0f, 0.0f, 0f), 0.24f, 0.17f, 0.06f, 0.02f, black);
                    k.BoxAt(V(0f, 0.09f, -0.032f), 0.19f, 0.11f, 0.004f, Glow(Pal.Screen));
                    k.BoxAt(V(-0.03f, 0.1f, -0.035f), 0.1f, 0.05f, 0.003f, Glow(Pal.Green));
                    k.BoxAt(V(0.05f, 0.075f, -0.035f), 0.04f, 0.03f, 0.003f, Glow(Pal.Orange));
                }
                // Bottle cage and a towel over the bars.
                Props.Bottle(k, V(0f, 0.56f, hzz - 0.05f) + V(0f, 0f, -0.0f), 0.032f, 0.22f, Plastic(Pal.Blue), Plastic(Pal.White), 8);
                k.Cloth(V(0.12f, hy + 0.012f, hzz + 0.03f), 0.22f, 0.3f, Fabric(Pal.Paper), 2, 0.02f, 0f, Yaw(90f));
            }
        }

        static void YogaMat(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float W = Mathf.Min(c.S - Margin * 2f - 0.16f, 0.66f), Lz = Mathf.Min(c.L - Margin * 2f, 1.84f), hz = Lz * 0.5f;
                Color matC = k.Pick(new[] { Pal.Purple, Pal.Teal, Pal.Green, Pal.Pink, Pal.Blue }, 1);
                Material mat = Plastic(matC), light = Plastic(Soft(matC, 0.5f)), dark = Plastic(Pal.Shade(matC, 0.78f));
                k.shadows = false;
                float mx = -0.04f;
                k.Slab(V(mx, 0f, -0.06f), W, 0.014f, Lz - 0.34f, 0.025f, 0.005f, mat, default, 3);
                k.BoxAt(V(mx, 0.0145f, -0.06f), 0.008f, 0.002f, Lz - 0.4f, light);
                for (int i = 0; i < 5; i++) k.BoxAt(V(mx, 0.0145f, -0.06f - (Lz - 0.4f) * 0.4f + i * (Lz - 0.4f) * 0.2f), W - 0.1f, 0.002f, 0.006f, light);
                k.Slab(V(mx, 0.0145f, -0.06f - (Lz - 0.34f) * 0.5f + 0.04f), W - 0.06f, 0.002f, 0.02f, 0.008f, 0.001f, dark);
                k.shadows = true;
                // Rolled spare mat at the head, strap around it.
                float ry = 0.075f;
                Vector3 r0 = V(mx + W * 0.5f, ry, hz - 0.1f), r1 = V(mx - W * 0.5f, ry, hz - 0.1f);
                k.Rod(r0, r1, 0.072f, Plastic(Pal.Mix(matC, Pal.Cream, 0.3f)), 14);
                k.Rod(r0 + V(0.002f, 0f, 0f), r0 + V(0.004f, 0f, 0f), 0.04f, dark, 10);
                k.Rod(V(mx + W * 0.16f, ry, hz - 0.1f), V(mx + W * 0.2f, ry, hz - 0.1f), 0.078f, Fabric(Pal.Cream), 14);
                // Round meditation cushion, blocks, a water bottle and hand weights.
                float bx = mx + W * 0.5f + 0.1f;
                if (bx + 0.1f < c.S * 0.5f)
                {
                    k.Cushion(V(bx, 0f, 0.24f), 0.2f, 0.1f, 0.2f, Fabric(k.Pick(Pal.Fabrics, 4)), 0.5f, 1f, default, 12, 5);
                    k.Cyl(V(bx, 0.095f, 0.24f), 0.012f, 0.012f, Fabric(Pal.Cream), 6);
                    Props.Bottle(k, V(bx, 0f, -0.1f), 0.032f, 0.22f, Plastic(Pal.Teal), Plastic(Pal.White), 8);
                    k.RBox(V(bx, 0f, -0.34f), 0.1f, 0.06f, 0.2f, 0.012f, Fabric(Pal.Paper), 1, Yaw(8f));
                }
                for (int i = 0; i < 2; i++)
                    k.RBox(V(mx - W * 0.5f - 0.13f, 0f, -hz + 0.4f + i * 0.2f), 0.12f, 0.1f, 0.2f, 0.018f, Plastic(k.Pick(Pal.Accents, 6)), 1, Yaw(i * 10f));
                // Candle and a small folded towel on the mat.
                k.Cushion(V(mx, 0.014f, -hz + 0.25f), 0.3f, 0.05f, 0.2f, Fabric(Pal.Paper), 0.6f, 0.3f, Yaw(4f), 8, 4);
                k.Cyl(V(mx - W * 0.5f - 0.1f, 0f, 0.3f), 0.04f, 0.07f, Ceramic(Pal.Cream), 8);
                k.Ball(V(mx - W * 0.5f - 0.1f, 0.095f, 0.3f), 0.018f, 0.04f, 0.018f, Glow(Pal.Warm), 5, 3);
            }
        }

        // ------------------------------------------------------------------ bar and games

        static void BarCounter(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, hz = c.S * 0.5f - Margin, zf = -hz;
                float CZ = Mathf.Min(0.56f, c.S * 0.58f), zc = zf + CZ * 0.5f;
                Color woodC = k.Pick(new[] { Pal.Walnut, Pal.Dark, Pal.Oak }, 1);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.78f)), brass = Metal(Pal.Brass), leather = Fabric(k.Pick(new[] { Hex("#7A2E2E"), Hex("#2E3D5E"), Hex("#2F5E48"), Hex("#4A3426") }, 2)), chrome = Metal(Pal.Chrome);
                float topY = 1.02f;
                k.Box(V(0f, 0f, zc + 0.03f), X - 0.06f, 0.09f, CZ - 0.08f, wood2);
                k.Slab(V(0f, 0.09f, zc), X, topY - 0.09f, CZ, 0.02f, 0f, wood);
                int bays = Mathf.Max(2, Mathf.RoundToInt(X / 0.42f));
                float bw = X / bays;
                for (int i = 0; i < bays; i++)
                {
                    float x = -X * 0.5f + (i + 0.5f) * bw;
                    k.Panel(V(x, 0.5f, zf), bw - 0.05f, 0.72f, 0.02f, 0.015f, 0.006f, wood2, 2);
                    k.Panel(V(x, 0.5f, zf - 0.02f), bw - 0.16f, 0.58f, 0.008f, 0.012f, 0.003f, leather, 2);
                    for (int j = 0; j < 2; j++)
                        for (int m = 0; m < 2; m++)
                            k.Ball(V(x - (bw - 0.24f) * 0.5f * (m == 0 ? 1f : -1f) * 0.9f, 0.5f + (j - 0.5f) * 0.36f, zf - 0.03f), 0.016f, brass, 5, 3);
                }
                // Padded rail, top, brass foot rail.
                k.Slab(V(0f, topY, zc + 0.02f), X + 0.04f, 0.045f, CZ + 0.08f, 0.04f, 0.015f, wood);
                k.RBox(V(0f, topY - 0.01f, zf - 0.08f), X + 0.02f, 0.045f, 0.1f, 0.022f, leather, 1);
                float ry = 0.18f;
                k.Pill(V(-X * 0.5f + 0.06f, ry, zf - 0.1f), V(X * 0.5f - 0.06f, ry, zf - 0.1f), 0.019f, brass, 8);
                for (int i = 0; i <= bays; i++)
                {
                    float x = Mathf.Clamp(-X * 0.5f + i * bw, -X * 0.5f + 0.1f, X * 0.5f - 0.1f);
                    k.Rod(V(x, ry, zf - 0.1f), V(x, 0.0f, zf - 0.1f), 0.011f, brass, 6, -1f, false, false);
                    k.Rod(V(x, ry, zf - 0.1f), V(x, ry + 0.01f, zf), 0.011f, brass, 6, -1f, false, false);
                    k.Cyl(V(x, 0f, zf - 0.1f), 0.04f, 0.012f, brass, 8);
                }
                // On the bar.
                float y = topY + 0.045f;
                float tx = -X * 0.5f + X * 0.5f;
                if (X > 1.3f)
                {
                    // Tap tower with three handles and a drip tray.
                    k.RBox(V(0f, y, zc), 0.4f, 0.02f, 0.24f, 0.01f, chrome);
                    k.Cyl(V(0f, y + 0.02f, zc + 0.02f), 0.035f, 0.26f, chrome, 10, 0.028f);
                    k.RBox(V(0f, y + 0.27f, zc + 0.02f), 0.26f, 0.06f, 0.06f, 0.02f, chrome);
                    for (int i = -1; i <= 1; i++)
                    {
                        Color hc = new[] { Pal.Red, Pal.Yellow, Pal.Teal }[i + 1];
                        k.Rod(V(i * 0.09f, y + 0.3f, zc + 0.02f), V(i * 0.09f, y + 0.46f, zc + 0.02f), 0.012f, Plastic(hc), 6, 0.018f);
                        k.Pill(V(i * 0.09f, y + 0.26f, zc - 0.015f), V(i * 0.09f, y + 0.2f, zc - 0.07f), 0.01f, chrome, 6);
                    }
                    for (int i = 0; i < 6; i++) k.BoxAt(V(-0.15f + i * 0.06f, y + 0.0215f, zc - 0.1f), 0.04f, 0.003f, 0.2f, Metal(Pal.Steel));
                }
                // Glasses of beer, cocktails and snacks.
                int pints = Mathf.Max(2, Mathf.FloorToInt(X / 0.6f));
                for (int i = 0; i < pints; i++)
                {
                    float x = -X * 0.5f + 0.25f + i * (X - 0.5f) / Mathf.Max(1, pints - 1) + (i % 2) * 0.05f;
                    if (X > 1.3f && Mathf.Abs(x) < 0.3f) x += x < 0 ? -0.3f : 0.3f;
                    float z = zc - 0.05f + (i % 3 - 1) * 0.05f;
                    int kind = k.Int(300 + i, 3);
                    Props.Plate(k, V(x, y, z), 0.05f, Paper(Pal.Cream));
                    if (kind == 0)
                    {
                        k.Cyl(V(x, y + 0.012f, z), 0.04f, 0.14f, Glass(Pal.GlassBlue, 0.4f), 10, 0.034f);
                        k.Cyl(V(x, y + 0.016f, z), 0.034f, 0.095f, Glow(Hex("#E8A33C")), 10, 0.03f);
                        k.Cyl(V(x, y + 0.11f, z), 0.034f, 0.03f, Food(Pal.Paper), 10, 0.036f);
                    }
                    else if (kind == 1)
                    {
                        k.Lathe(V(x, y + 0.012f, z), Prof(0f, 0f, 0.025f, 0f, 0.005f, 0.01f, 0.006f, 0.08f, 0.055f, 0.14f, 0.05f, 0.14f, 0.004f, 0.09f), Glass(Pal.GlassBlue, 0.5f), 10, default, 50f);
                        k.Ball(V(x, y + 0.14f, z), 0.075f, 0.01f, 0.075f, Glow(k.Pick(new[] { Pal.Pink, Pal.Orange, Pal.Green }, 310 + i)), 8, 3);
                        k.Rod(V(x + 0.015f, y + 0.06f, z), V(x + 0.045f, y + 0.19f, z - 0.01f), 0.004f, Plastic(Pal.Red), 4);
                    }
                    else
                    {
                        k.Cyl(V(x, y + 0.012f, z), 0.03f, 0.1f, Glass(Pal.GlassBlue, 0.4f), 10);
                        k.Cyl(V(x, y + 0.012f, z), 0.026f, 0.06f, Glow(Hex("#C9C23A")), 10);
                        k.Ball(V(x + 0.03f, y + 0.1f, z), 0.04f, Food(Pal.Fruits[2]), 6, 4);
                    }
                }
                Props.Bowl(k, V(X * 0.5f - 0.5f, y, zc - 0.08f), 0.075f, Ceramic(Pal.White));
                for (int i = 0; i < 8; i++) k.Ball(V(X * 0.5f - 0.5f + Mathf.Cos(i * 2.1f) * 0.035f, y + 0.045f + (i % 3) * 0.01f, zc - 0.08f + Mathf.Sin(i * 2.1f) * 0.035f), 0.028f, Food(Hex("#D9A35C")), 5, 3);
                Props.Register(k, V(X * 0.5f - 0.2f, y, zc + 0.1f), 180f, 4);
                // Back bar: low cabinet, mirror and lit shelves of bottles.
                if (c.S > 0.8f)
                {
                    float bD = Mathf.Min(0.3f, hz * 2f - CZ - 0.14f), bzc = hz - bD * 0.5f - 0.01f, bzf = bzc - bD * 0.5f;
                    k.Slab(V(0f, 0f, bzc), X, 0.9f, bD, 0.015f, 0.006f, wood);
                    for (int i = 0; i < bays; i++)
                    {
                        float x = -X * 0.5f + (i + 0.5f) * bw;
                        k.Panel(V(x, 0.46f, bzf), bw - 0.04f, 0.78f, 0.016f, 0.012f, 0.005f, wood2, 2);
                        Props.Handle(k, V(x - 0.08f, 0.62f, bzf - 0.016f), V(x + 0.08f, 0.62f, bzf - 0.016f), 0.02f, brass, 0.006f);
                    }
                    k.Slab(V(0f, 0.9f, bzc), X + 0.03f, 0.035f, bD + 0.03f, 0.012f, 0.008f, Ceramic(Hex("#3D4148")));
                    k.Box(V(0f, 0.935f, hz - 0.012f), X, 1.0f, 0.02f, Wood(Pal.Shade(woodC, 0.6f)));
                    k.BoxAt(V(0f, 1.46f, hz - 0.024f), X - 0.1f, 0.78f, 0.004f, SolidGlass(Pal.Mirror));
                    int shelves = 3;
                    for (int s = 0; s < shelves; s++)
                    {
                        float sy = 1.1f + s * 0.26f;
                        k.Slab(V(0f, sy, bzc + 0.03f), X - 0.06f, 0.016f, bD - 0.08f, 0.006f, 0.004f, Glass(Pal.GlassBlue, 0.55f));
                        k.BoxAt(V(0f, sy + 0.01f, bzf + 0.045f), X - 0.08f, 0.006f, 0.01f, Glow(Pal.Warm));
                        int nb = Mathf.Max(3, Mathf.RoundToInt((X - 0.2f) / 0.15f));
                        for (int i = 0; i < nb; i++)
                        {
                            int salt = 400 + s * 40 + i;
                            float x = -X * 0.5f + 0.1f + i * (X - 0.2f) / (nb - 1);
                            float h = k.Range(salt, 0.18f, 0.26f), r = k.Range(salt + 1, 0.026f, 0.035f);
                            Color bc = k.Pick(new[] { Hex("#3F7F55"), Hex("#C98B2E"), Hex("#8A3D3D"), Hex("#E8E4D0"), Hex("#3E6FA8"), Hex("#6B4A2A"), Hex("#CFE8F2") }, salt + 2);
                            Props.Bottle(k, V(x, sy + 0.016f, bzc + 0.03f + (i % 2) * 0.02f), r, h, Glass(bc, 0.85f), Metal(i % 3 == 0 ? Pal.Brass : Pal.Black), 6);
                            if (i % 4 == 1) k.BoxAt(V(x, sy + 0.016f + h * 0.32f, bzc + 0.03f + (i % 2) * 0.02f - r - 0.002f), r * 1.2f, h * 0.22f, 0.003f, Paper(Pal.Paper));
                        }
                    }
                    k.Box(V(0f, 1.9f, hz - 0.1f), X, 0.04f, 0.1f, wood2);
                    k.BoxAt(V(0f, 1.895f, hz - 0.15f), X - 0.1f, 0.01f, 0.004f, Glow(Pal.Warm));
                }
            }
        }

        static void BarStool(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(c.L));
                float cell = c.L / n;
                Color seatC = k.Pick(new[] { Hex("#7A2E2E"), Hex("#2E3D5E"), Hex("#2F5E48"), Pal.Red, Pal.Teal, Pal.Yellow }, 1);
                Color frameC = k.Pick(new[] { Pal.Black, Pal.Brass, Pal.Chrome }, 2);
                bool back = k.Chance(3, 0.4f);
                for (int i = 0; i < n; i++)
                {
                    float x = (i - (n - 1) * 0.5f) * cell, yaw = k.Range(10 + i, -25f, 25f);
                    Material frame = Metal(frameC), seat = Fabric(i % 2 == 0 ? seatC : Pal.Shade(seatC, 0.9f)), rub = Plastic(Pal.Rubber);
                    using (k.At(V(x, 0f, 0.0f), yaw))
                    {
                        float sh = 0.72f;
                        for (int j = 0; j < 4; j++)
                        {
                            float a = (j * 90f + 45f) * Mathf.Deg2Rad;
                            Vector3 dir = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                            k.Rod(dir * 0.14f + V(0f, sh - 0.03f, 0f), dir * 0.22f, 0.013f, frame, 6, 0.011f, false, false);
                            k.Cyl(dir * 0.22f, 0.015f, 0.012f, rub, 6);
                        }
                        k.Torus(V(0f, 0.25f, 0f), 0.186f, 0.009f, frame, default, 360f, 16, 4);
                        k.Cyl(V(0f, sh - 0.045f, 0f), 0.16f, 0.025f, frame, 14);
                        k.Cushion(V(0f, sh - 0.02f, 0f), 0.36f, 0.075f, 0.36f, seat, 0.5f, 1f, default, 16, 5);
                        k.Torus(V(0f, sh - 0.015f, 0f), 0.176f, 0.004f, Fabric(Pal.Shade(seatC, 0.7f)), default, 360f, 16, 3);
                        if (back)
                        {
                            k.Tube(0.011f, frame, 0.04f, V(-0.12f, sh - 0.02f, 0.15f), V(-0.14f, sh + 0.2f, 0.18f), V(0.14f, sh + 0.2f, 0.18f), V(0.12f, sh - 0.02f, 0.15f));
                            k.CushionAt(V(0f, sh + 0.14f, 0.19f), 0.3f, 0.1f, 0.05f, seat, 0.5f, 0.4f);
                        }
                    }
                }
            }
        }

        static void PoolTable(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float tw = Mathf.Min(c.L - Margin * 2f, 2.6f, (c.S - Margin * 2f) * 2f), td = tw * 0.5f;
                float top = 0.8f, rail = 0.1f * Mathf.Min(1f, tw / 2.4f) + 0.04f;
                Color feltC = k.Pick(new[] { Hex("#2F7D4E"), Hex("#2E6E8E"), Hex("#8A2F3A") }, 1);
                Material felt = Fabric(feltC), feltD = Fabric(Pal.Shade(feltC, 0.82f)), wood = Wood(k.Pick(new[] { Pal.Walnut, Pal.Dark }, 2)), wood2 = Wood(Pal.Shade(Pal.Dark, 0.8f)), black = Plastic(Pal.Black), brass = Metal(Pal.Brass);
                float hx = tw * 0.5f, hz = td * 0.5f;
                // Legs and body.
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 p = V(sx * (hx - 0.18f), 0f, sz * (hz - 0.14f));
                        k.Lathe(p, Prof(0f, 0f, 0.1f, 0f, 0.11f, 0.03f, 0.075f, 0.08f, 0.06f, 0.25f, 0.085f, 0.45f, 0.1f, 0.6f, 0.095f, top - 0.2f), wood2, 12, default, 50f);
                    }
                k.Slab(V(0f, top - 0.24f, 0f), tw - 0.1f, 0.2f, td - 0.1f, 0.02f, 0.008f, wood);
                k.Slab(V(0f, top - 0.2f, 0f), tw, 0.05f, td, 0.03f, 0.012f, wood2);
                // Rails, cushions, felt.
                float pz = td - rail * 2f, px = tw - rail * 2f;
                k.RBox(V(0f, top - 0.15f, -hz + rail * 0.5f), tw, 0.15f, rail, 0.03f, wood, 2);
                k.RBox(V(0f, top - 0.15f, hz - rail * 0.5f), tw, 0.15f, rail, 0.03f, wood, 2);
                k.RBox(V(-hx + rail * 0.5f, top - 0.15f, 0f), rail, 0.15f, td - rail * 0.6f, 0.03f, wood, 2);
                k.RBox(V(hx - rail * 0.5f, top - 0.15f, 0f), rail, 0.15f, td - rail * 0.6f, 0.03f, wood, 2);
                k.Box(V(0f, top - 0.07f, 0f), px, 0.07f, pz, felt);
                float cu = 0.045f;
                k.Box(V(0f, top - 0.01f, -hz + rail + cu * 0.5f - 0.01f), px - 0.16f, 0.04f, cu, feltD);
                k.Box(V(0f, top - 0.01f, hz - rail - cu * 0.5f + 0.01f), px - 0.16f, 0.04f, cu, feltD);
                k.Box(V(-hx + rail + cu * 0.5f - 0.01f, top - 0.01f, 0f), cu, 0.04f, pz - 0.16f, feltD);
                k.Box(V(hx - rail - cu * 0.5f + 0.01f, top - 0.01f, 0f), cu, 0.04f, pz - 0.16f, feltD);
                // Pockets and rail diamonds.
                float pr = Mathf.Max(0.045f, tw * 0.025f);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    for (int sz = -1; sz <= 1; sz += 2) k.Cyl(V(sx * (px * 0.5f - 0.005f), top + 0.002f, sz * (pz * 0.5f - 0.005f)), pr, 0.01f, black, 10);
                    k.Cyl(V(0f, top + 0.002f, sx * (pz * 0.5f + 0.005f)), pr * 0.9f, 0.01f, black, 10);
                }
                for (int i = 1; i < 8; i++)
                {
                    if (i == 4) continue;
                    float x = -hx + rail + (tw - rail * 2f) * i / 8f;
                    k.Box(V(x, top - 0.0f, -hz + rail * 0.55f), 0.014f, 0.004f, 0.014f, brass, Yaw(45f));
                    k.Box(V(x, top - 0.0f, hz - rail * 0.55f), 0.014f, 0.004f, 0.014f, brass, Yaw(45f));
                }
                for (int i = 1; i < 4; i++)
                {
                    float z = -hz + rail + (td - rail * 2f) * i / 4f;
                    k.Box(V(-hx + rail * 0.55f, top - 0.0f, z), 0.014f, 0.004f, 0.014f, brass, Yaw(45f));
                    k.Box(V(hx - rail * 0.55f, top - 0.0f, z), 0.014f, 0.004f, 0.014f, brass, Yaw(45f));
                }
                // Balls: a racked triangle, the cue ball, a cue and chalk.
                float br = 0.0285f * Mathf.Clamp(tw / 2.54f, 0.75f, 1f), by = top + br;
                Color[] bcol = { Pal.Yellow, Pal.Blue, Pal.Red, Pal.Purple, Pal.Orange, Pal.Green, Hex("#8A2F3A") };
                float ax = hx * 0.38f;
                int idx = 0;
                for (int row = 0; row < 5; row++)
                    for (int j = 0; j <= row; j++)
                    {
                        float bx = ax + row * br * 1.75f, bz = (j - row * 0.5f) * br * 2.02f;
                        int id = idx++;
                        Color bc = id == 4 ? Pal.Black : bcol[id % 7];
                        k.Ball(V(bx, by, bz), br * 2f, Plastic(bc), 8, 5);
                        if (id > 7) k.Ball(V(bx, by, bz), br * 2.02f, br * 0.8f, br * 2.02f, Plastic(Pal.White), 8, 3);
                    }
                k.Ball(V(-hx * 0.4f, by, 0.1f), br * 2f, Plastic(Pal.White), 8, 5);
                float cz = hz - rail + 0.0f;
                k.Rod(V(-hx * 0.8f, by + 0.003f, -0.2f), V(-hx * 0.2f, by + 0.003f, 0.05f), 0.007f, Wood(Pal.Honey), 6, 0.0045f);
                k.Box(V(-hx * 0.5f, top - 0.0f, hz - rail * 0.5f - 0.0f), 0.04f, 0.04f, 0.04f, Plastic(Pal.Teal), Yaw(30f));
                for (int i = 0; i < 2; i++)
                {
                    float zz = -hz + rail * 0.5f + 0.0f;
                    k.Rod(V(-hx + 0.3f + i * 0.0f, top + 0.012f + 0.0f, zz + i * 0.0f), V(hx * 0.7f, top + 0.012f, zz), 0.0075f - i * 0.0005f, Wood(i == 0 ? Pal.Honey : Pal.Walnut), 6, 0.0045f);
                    k.Rod(V(-hx + 0.3f, top + 0.012f, zz), V(-hx + 0.3f + 0.4f, top + 0.012f, zz), 0.0085f - i * 0.0005f, Wood(Pal.Dark), 6);
                }
            }
        }

        static void Arcade(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f - 0.3f, 0.66f);
            float zb = c.d * 0.5f - Margin;
            Color artC = c.accent, cab = k.Pick(new[] { Pal.Black, Hex("#2E3D5E"), Hex("#5E2E5E"), Hex("#3D4148") }, 1);
            Material body = Plastic(cab), art = Plastic(artC), dark = Plastic(Pal.Rubber), chrome = Metal(Pal.Chrome);
            float zB = zb - 0.0f;
            Vector2[] side =
            {
                new Vector2(-0.3f, 0f), new Vector2(0.44f, 0f), new Vector2(0.44f, 1.82f), new Vector2(0.02f, 1.82f),
                new Vector2(0.02f, 1.62f), new Vector2(0.14f, 1.32f), new Vector2(0.06f, 1.12f), new Vector2(-0.3f, 1.0f),
            };
            using (k.At(V(0f, 0f, zb - 0.44f)))
            {
                // Side panels with painted stripes.
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.PolyX(V(sx > 0 ? W * 0.5f - 0.03f : -W * 0.5f, 0f, 0f), side, 0.03f, 0.006f, body);
                    float xs = sx * (W * 0.5f + 0.0015f);
                    k.BoxAt(V(xs, 0.5f, 0.1f), 0.004f, 0.62f, 0.5f, art, Roll(0f));
                    k.BoxAt(V(xs, 1.5f, 0.2f), 0.004f, 0.3f, 0.34f, Plastic(Pal.Yellow));
                    k.Ball(V(xs, 1.1f, 0.2f), 0.005f, 0.2f, 0.2f, Plastic(Pal.Paper), 8, 4);
                }
                k.Box(V(0f, 0f, 0.4f), W - 0.06f, 1.82f, 0.03f, body);
                // Kick plate and coin door.
                k.Box(V(0f, 0.0f, -0.285f), W - 0.06f, 0.08f, 0.03f, dark);
                k.Box(V(0f, 0.08f, -0.285f), W - 0.06f, 0.82f, 0.02f, body);
                k.Panel(V(0f, 0.38f, -0.295f), 0.26f, 0.3f, 0.012f, 0.012f, 0.004f, Metal(Pal.Steel), 2);
                for (int i = -1; i <= 1; i += 2)
                {
                    k.BoxAt(V(i * 0.06f, 0.46f, -0.309f), 0.045f, 0.075f, 0.004f, Glow(Pal.Red));
                    k.BoxAt(V(i * 0.06f, 0.46f, -0.312f), 0.006f, 0.04f, 0.003f, Plastic(Pal.Black));
                    k.BoxAt(V(i * 0.06f, 0.3f, -0.309f), 0.05f, 0.04f, 0.004f, Plastic(Pal.Black));
                }
                // Control panel: joysticks, buttons, start buttons.
                using (k.At(V(0f, 0.96f, -0.14f), Pitch(8f)))
                {
                    k.Slab(V(0f, 0f, 0f), W - 0.04f, 0.04f, 0.34f, 0.02f, 0.008f, art);
                    k.BoxAt(V(0f, 0.0405f, 0f), W - 0.1f, 0.002f, 0.28f, Plastic(Pal.Black));
                    for (int j = 0; j < 2; j++)
                    {
                        float x = (j == 0 ? -1f : 1f) * W * 0.28f;
                        k.Cyl(V(x, 0.04f, -0.06f), 0.03f, 0.01f, chrome, 10);
                        k.Rod(V(x, 0.05f, -0.06f), V(x + 0.005f, 0.14f, -0.06f), 0.007f, chrome, 6);
                        k.Ball(V(x + 0.005f, 0.15f, -0.06f), 0.05f, Plastic(j == 0 ? Pal.Red : Pal.Blue), 10, 6);
                        for (int b = 0; b < 3; b++)
                            k.Cyl(V(x + (j == 0 ? 0.08f : -0.08f) + (b - 1) * 0.0f + (b % 3) * 0.04f * (j == 0 ? 1f : -1f), 0.04f, -0.05f - (b % 2) * 0.045f), 0.016f, 0.012f, Plastic(Pal.Accents[(b * 2 + j * 3 + 1) % 8]), 8);
                    }
                    k.Cyl(V(-0.06f, 0.04f, 0.1f), 0.013f, 0.008f, Plastic(Pal.Green), 8);
                    k.Cyl(V(0.06f, 0.04f, 0.1f), 0.013f, 0.008f, Plastic(Pal.Orange), 8);
                }
                // Screen: bezel, glass, little invaders.
                using (k.At(V(0f, 1.32f, 0.1f), Pitch(-12f)))
                {
                    k.Panel(V(0f, 0.18f, 0f), W - 0.1f, 0.5f, 0.02f, 0.01f, 0.004f, Plastic(Pal.Black), 2);
                    k.BoxAt(V(0f, 0.18f, -0.0215f), W - 0.2f, 0.38f, 0.004f, Glow(Hex("#10141C")));
                    float sw = W - 0.22f;
                    for (int r = 0; r < 3; r++)
                        for (int i = 0; i < 5; i++)
                        {
                            Color gc = r == 0 ? Pal.Red : r == 1 ? Pal.Green : Pal.ScreenGlow;
                            k.BoxAt(V(-sw * 0.38f + i * sw * 0.19f, 0.31f - r * 0.06f, -0.025f), 0.04f, 0.028f, 0.003f, Glow(gc));
                            k.BoxAt(V(-sw * 0.38f + i * sw * 0.19f, 0.32f - r * 0.06f, -0.0255f), 0.056f, 0.01f, 0.003f, Glow(gc));
                        }
                    k.BoxAt(V(0f, 0.04f, -0.025f), 0.05f, 0.025f, 0.003f, Glow(Pal.Yellow));
                    k.BoxAt(V(0f, 0.065f, -0.025f), 0.012f, 0.025f, 0.003f, Glow(Pal.Yellow));
                    k.BoxAt(V(-sw * 0.3f, 0.12f, -0.025f), 0.06f, 0.02f, 0.003f, Glow(Pal.Orange));
                    k.BoxAt(V(sw * 0.2f, 0.17f, -0.025f), 0.004f, 0.03f, 0.003f, Glow(Pal.Paper));
                }
                // Marquee with a glowing title, and a speaker grille.
                k.Box(V(0f, 1.68f, -0.02f), W - 0.06f, 0.14f, 0.38f, body);
                k.Panel(V(0f, 1.755f, -0.2f), W - 0.08f, 0.14f, 0.012f, 0.01f, 0.004f, art, 2);
                k.BoxAt(V(0f, 1.755f, -0.2145f), W - 0.14f, 0.1f, 0.003f, Glow(Pal.Mix(artC, Pal.White, 0.55f)));
                k.Text("ARCADE", V(0f, 1.755f, -0.22f), 0.075f, Pal.Shade(artC, 0.45f));
            }
        }

        static void Stage(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, Z = c.S - Margin * 2f, H = 0.4f, hz = Z * 0.5f, zf = -hz;
                Color accC = c.accent;
                Material deck = Wood(Pal.Shade(Pal.Walnut, 0.75f)), front = Plastic(Pal.Shade(Pal.Black, 1.1f)), trim = Metal(Pal.Brass);
                Material curtain = Fabric(k.Pick(new[] { Hex("#8A2F3A"), Hex("#2E3D5E"), Hex("#5E2E5E"), Hex("#2F5E48") }, 1));
                // Platform with a lit front edge.
                k.Slab(V(0f, 0f, 0f), X, H, Z, 0.04f, 0.01f, front);
                k.Slab(V(0f, H, 0f), X + 0.02f, 0.03f, Z + 0.02f, 0.04f, 0.01f, deck);
                k.BoxAt(V(0f, H * 0.5f, zf - 0.003f), X - 0.1f, 0.03f, 0.006f, Glow(Pal.Mix(accC, Pal.White, 0.3f)));
                k.BoxAt(V(0f, H - 0.04f, zf - 0.003f), X - 0.1f, 0.012f, 0.006f, trim);
                float y = H + 0.03f;
                for (int i = 1; i < 6; i++) k.BoxAt(V(-X * 0.5f + X * i / 6f, y + 0.001f, 0f), 0.006f, 0.002f, Z - 0.1f, Wood(Pal.Walnut));
                // Steps at the front left.
                if (X > 2.5f)
                    for (int i = 0; i < 2; i++)
                        k.Slab(V(-X * 0.5f + 0.35f, i * 0.2f, zf - 0.17f + i * 0.17f), 0.6f, 0.2f, 0.34f - i * 0.0f, 0.02f, 0.008f, i == 0 ? Plastic(Pal.Iron) : front);
                // Backdrop: velvet curtain with folds, valance and side legs.
                float cb = hz - 0.08f, ch = 1.75f;
                int panels = Mathf.Max(2, Mathf.RoundToInt(X / 0.7f));
                float pw = (X - 0.1f) / panels;
                for (int i = 0; i < panels; i++)
                    k.Cloth(V(-X * 0.5f + 0.05f + (i + 0.5f) * pw, y + ch, cb), pw + 0.03f, ch, i % 2 == 0 ? curtain : Fabric(Pal.Shade(Pal.Mix(Hex("#8A2F3A"), Pal.Black, 0.1f), 1f)), 4, 0.05f, 0.04f);
                k.Pill(V(-X * 0.5f + 0.05f, y + ch + 0.02f, cb + 0.0f), V(X * 0.5f - 0.05f, y + ch + 0.02f, cb + 0.0f), 0.03f, trim, 8);
                for (int i = 0; i < panels * 2; i++)
                    k.Ball(V(-X * 0.5f + 0.1f + i * (X - 0.2f) / (panels * 2 - 1), y + ch - 0.05f, cb - 0.03f), 0.12f, 0.16f, 0.07f, curtain, 8, 5);
                // Lighting bar with spotlights.
                float ly = y + ch + 0.22f;
                k.Rod(V(-X * 0.5f + 0.1f, y, hz - 0.12f), V(-X * 0.5f + 0.1f, ly, hz - 0.12f), 0.025f, Metal(Pal.Iron), 8);
                k.Rod(V(X * 0.5f - 0.1f, y, hz - 0.12f), V(X * 0.5f - 0.1f, ly, hz - 0.12f), 0.025f, Metal(Pal.Iron), 8);
                k.Rod(V(-X * 0.5f + 0.1f, ly, hz - 0.12f), V(X * 0.5f - 0.1f, ly, hz - 0.12f), 0.02f, Metal(Pal.Steel), 8);
                int nl = Mathf.Max(2, Mathf.RoundToInt(X / 0.9f));
                Color[] gels = { Pal.Warm, Pal.Pink, Pal.ScreenGlow, Pal.Orange };
                for (int i = 0; i < nl; i++)
                {
                    float x = -X * 0.5f + 0.35f + i * (X - 0.7f) / Mathf.Max(1, nl - 1);
                    using (k.At(V(x, ly - 0.02f, hz - 0.14f), Pitch(-35f)))
                    {
                        k.Cyl(V(0f, -0.2f, 0f), 0.06f, 0.2f, Metal(Pal.Black), 8, 0.075f);
                        k.Cyl(V(0f, -0.2f, 0f), 0.062f, 0.01f, Glow(gels[i % 4]), 8);
                        k.Torus(V(0f, -0.04f, 0f), 0.04f, 0.007f, Metal(Pal.Steel), Roll(90f), 180f, 6, 3);
                    }
                }
                // Instruments and gear.
                float mx = (X > 2.5f ? -X * 0.14f : 0f);
                // Mic stand with a cable.
                k.Cyl(V(mx, y, zf + 0.5f), 0.1f, 0.012f, Metal(Pal.Iron), 10);
                k.Rod(V(mx, y + 0.012f, zf + 0.5f), V(mx, y + 1.3f, zf + 0.5f), 0.008f, Metal(Pal.Black), 5);
                k.Rod(V(mx, y + 1.3f, zf + 0.5f), V(mx, y + 1.36f, zf + 0.47f), 0.008f, Metal(Pal.Black), 5);
                k.Ball(V(mx, y + 1.4f, zf + 0.45f), 0.06f, Metal(Pal.Steel), 8, 6);
                k.Lathe(V(mx, y + 1.34f, zf + 0.47f), Prof(0f, 0f, 0.015f, 0f, 0.02f, 0.05f), Metal(Pal.Black), 6, Pitch(-30f));
                k.Tube(0.004f, Plastic(Pal.Black), 0.08f, V(mx, y + 0.02f, zf + 0.5f), V(mx + 0.2f, y + 0.005f, zf + 0.35f), V(mx + 0.4f, y + 0.005f, zf + 0.7f));
                // Floor wedge monitors on the lip.
                for (int i = -1; i <= 1; i += 2)
                    k.PolyX(V(mx + i * 0.55f - 0.2f, y, zf + 0.12f), new[] { new Vector2(0f, 0f), new Vector2(0.34f, 0f), new Vector2(0.34f, 0.12f), new Vector2(0.05f, 0.3f), new Vector2(0f, 0.3f) }, 0.4f, 0.01f, Plastic(Pal.Black));
                // Speaker stacks at the sides.
                for (int s = -1; s <= 1; s += 2)
                {
                    float sx = s * (X * 0.5f - 0.3f);
                    k.RBox(V(sx, y, hz - 0.45f), 0.5f, 0.7f, 0.4f, 0.02f, Plastic(Pal.Black), 1);
                    k.Cyl(V(sx, y + 0.22f, hz - 0.45f - 0.2f), 0.14f, 0.01f, Plastic(Pal.Iron), 12, -1f, ToFront);
                    k.Cyl(V(sx, y + 0.5f, hz - 0.45f - 0.2f), 0.07f, 0.01f, Plastic(Pal.Iron), 10, -1f, ToFront);
                    k.Ball(V(sx, y + 0.22f, hz - 0.45f - 0.206f), 0.07f, Plastic(Pal.Black), 6, 4);
                    k.RBox(V(sx, y + 0.7f, hz - 0.45f), 0.46f, 0.3f, 0.36f, 0.02f, Plastic(Pal.Black), 1);
                    k.Cyl(V(sx, y + 0.85f, hz - 0.45f - 0.18f), 0.1f, 0.01f, Plastic(Pal.Iron), 10, -1f, ToFront);
                }
                if (X > 2.5f)
                {
                    // Drum kit on a rug at the back right.
                    float dx = X * 0.5f - 1.0f, dz = hz - 0.65f;
                    k.shadows = false;
                    k.Slab(V(dx, y, dz), 1.2f, 0.01f, 1.0f, 0.03f, 0.003f, Fabric(Pal.Shade(accC, 0.5f)));
                    k.shadows = true;
                    float by = y + 0.01f;
                    Material shell = Plastic(Pal.Red), skin = Plastic(Pal.Paper), steel = Metal(Pal.Steel), gold = Metal(Pal.Brass);
                    k.Rod(V(dx, by + 0.24f, dz - 0.16f), V(dx, by + 0.24f, dz + 0.04f), 0.23f, shell, 14);
                    k.Rod(V(dx, by + 0.24f, dz - 0.162f), V(dx, by + 0.24f, dz - 0.17f), 0.2f, skin, 14);
                    for (int s = -1; s <= 1; s += 2) k.Rod(V(dx + s * 0.22f, by + 0.02f, dz - 0.26f), V(dx + s * 0.22f, by + 0.28f, dz - 0.1f), 0.01f, steel, 5);
                    k.Rod(V(dx - 0.28f, by + 0.58f, dz - 0.08f), V(dx - 0.28f, by + 0.68f, dz - 0.08f), 0.008f, steel, 5);
                    Vector3[] tom = { V(dx - 0.18f, by + 0.7f, dz + 0.12f), V(dx + 0.18f, by + 0.7f, dz + 0.12f) };
                    foreach (var tp in tom)
                    {
                        k.Rod(tp - V(0f, 0.0f, 0f) + V(0f, -0.06f, 0f), tp + V(0f, 0.06f, 0f), 0.095f, shell, 12);
                        k.Rod(tp + V(0f, 0.06f, 0f), tp + V(0f, 0.064f, 0f), 0.085f, skin, 12);
                        k.Rod(tp + V(0f, -0.06f, 0f), tp + V(0f, -0.3f, 0.0f), 0.008f, steel, 5);
                    }
                    Vector3 sn = V(dx - 0.42f, by + 0.5f, dz - 0.2f);
                    k.Rod(sn + V(0f, -0.045f, 0f), sn + V(0f, 0.045f, 0f), 0.13f, steel, 14);
                    k.Rod(sn + V(0f, 0.045f, 0f), sn + V(0f, 0.049f, 0f), 0.115f, skin, 14);
                    k.Rod(sn + V(0f, -0.045f, 0f), sn + V(0f, -0.5f, 0f), 0.008f, steel, 5);
                    Vector3 ft = V(dx + 0.4f, by + 0.34f, dz + 0.1f);
                    k.Rod(ft + V(0f, -0.16f, 0f), ft + V(0f, 0.12f, 0f), 0.17f, shell, 14);
                    k.Rod(ft + V(0f, 0.12f, 0f), ft + V(0f, 0.124f, 0f), 0.155f, skin, 14);
                    // Cymbals on stands and a hi-hat.
                    Vector3[] cy = { V(dx - 0.5f, by + 0.98f, dz + 0.16f), V(dx + 0.5f, by + 1.02f, dz + 0.24f), V(dx - 0.65f, by + 0.78f, dz - 0.34f) };
                    for (int i = 0; i < cy.Length; i++)
                    {
                        k.Rod(V(cy[i].x, by, cy[i].z), cy[i], 0.008f, steel, 5);
                        k.Rod(cy[i] - V(0f, 0.01f, 0f), cy[i] + V(0f, 0.012f, 0f), i == 2 ? 0.13f : 0.17f, gold, 14, 0.04f);
                        k.Ball(cy[i] + V(0f, 0.014f, 0f), 0.025f, gold, 6, 3);
                    }
                    k.Cyl(V(dx, by, dz - 0.5f), 0.12f, 0.01f, steel, 8);
                    k.Cyl(V(dx, by, dz - 0.46f), 0.1f, 0.012f, steel, 8);
                    k.Lathe(V(dx + 0.05f, by, dz - 0.7f), Prof(0f, 0f, 0.14f, 0f, 0.135f, 0.045f, 0.1f, 0.05f, 0f, 0.05f), Fabric(Pal.Iron), 10);
                    k.Cyl(V(dx + 0.05f, by + 0.05f, dz - 0.7f), 0.14f, 0.28f - 0.0f, Fabric(Pal.Iron), 10, 0.13f);
                    k.Cushion(V(dx + 0.05f, by + 0.32f, dz - 0.7f), 0.3f, 0.06f, 0.3f, Fabric(Pal.Black), 0.5f, 1f, default, 12, 4);
                    // Keyboard on an X stand and a guitar on a stand.
                    float kx = -X * 0.5f + 1.1f, kz = hz - 0.5f;
                    k.Rod(V(kx - 0.4f, y, kz - 0.18f), V(kx + 0.4f, y + 0.72f, kz + 0.18f), 0.012f, steel, 5);
                    k.Rod(V(kx + 0.4f, y, kz - 0.18f), V(kx - 0.4f, y + 0.72f, kz + 0.18f), 0.012f, steel, 5);
                    k.RBox(V(kx, y + 0.72f, kz), 1.0f, 0.06f, 0.3f, 0.015f, Plastic(Pal.Black));
                    for (int i = 0; i < 14; i++) k.BoxAt(V(kx - 0.45f + i * 0.0692f, y + 0.785f, kz - 0.06f), 0.062f, 0.012f, 0.14f, Plastic(Pal.White));
                    for (int i = 0; i < 14; i++) if (i % 7 != 2 && i % 7 != 6) k.BoxAt(V(kx - 0.45f + i * 0.0692f + 0.0346f, y + 0.797f, kz - 0.02f), 0.032f, 0.012f, 0.08f, Plastic(Pal.Black));
                }
                else
                {
                    // Smaller stage: just an amp and a guitar leaning on it.
                    float ax = X * 0.5f - 0.7f;
                    k.RBox(V(ax, y, hz - 0.35f), 0.5f, 0.42f, 0.25f, 0.02f, Plastic(Pal.Black), 1);
                    k.BoxAt(V(ax, y + 0.2f, hz - 0.35f - 0.127f), 0.44f, 0.3f, 0.006f, Fabric(Pal.Mix(Pal.Black, Pal.Brass, 0.3f)));
                }
                // Guitar leaning on a stand near the front.
                float gx = X * 0.5f - 0.3f, gz = zf + 0.5f;
                k.Rod(V(gx, y, gz), V(gx - 0.12f, y + 0.3f, gz + 0.12f), 0.008f, Metal(Pal.Steel), 5);
                using (k.At(V(gx, y + 0.1f, gz), Yaw(20f)))
                {
                    k.Ball(V(0f, 0.28f, 0f), 0.3f, 0.34f, 0.07f, Wood(Pal.Honey), 12, 7);
                    k.Ball(V(0f, 0.52f, 0f), 0.22f, 0.24f, 0.07f, Wood(Pal.Honey), 12, 7);
                    k.Cyl(V(0f, 0.28f, -0.036f), 0.05f, 0.003f, Plastic(Pal.Black), 10, -1f, ToFront);
                    k.Rod(V(0f, 0.6f, 0f), V(0f, 1.05f, 0f), 0.02f, Wood(Pal.Dark), 6, 0.016f);
                    k.RBox(V(0f, 1.06f, 0f), 0.06f, 0.14f, 0.025f, 0.01f, Wood(Pal.Dark));
                }
            }
        }

        // ------------------------------------------------------------------ salon, health

        static void SalonChair(Kit k, Ctx c)
        {
            Color seatC = k.Pick(new[] { Hex("#7A2E2E"), Pal.Black, Hex("#2E3D5E"), Pal.Teal, Pal.Pink }, 1);
            Material pad = Fabric(seatC), padD = Fabric(Pal.Shade(seatC, 0.8f)), chrome = Metal(Pal.Chrome), base_ = Metal(Pal.Black);
            float cx = c.w > 1.4f ? -0.1f : -0.12f;
            using (k.At(V(cx, 0f, 0.04f), k.Range(5, -12f, 12f)))
            {
                // Round base, pump and collar.
                k.Lathe(V(0f, 0f, 0f), Prof(0f, 0f, 0.27f, 0f, 0.3f, 0.02f, 0.28f, 0.05f, 0.18f, 0.09f, 0.1f, 0.14f, 0.0f, 0.14f), base_, 18, default, 50f);
                k.Torus(V(0f, 0.04f, 0f), 0.285f, 0.012f, chrome, default, 360f, 20, 4);
                k.Cyl(V(0f, 0.14f, 0f), 0.065f, 0.2f, chrome, 10, 0.05f);
                k.Cyl(V(0f, 0.34f, 0f), 0.04f, 0.14f, chrome, 10);
                k.Cyl(V(0f, 0.36f, 0f), 0.08f, 0.04f, base_, 10);
                // Seat shell and cushion.
                k.RBox(V(0f, 0.43f, 0.0f), 0.5f, 0.05f, 0.5f, 0.02f, base_);
                k.Cushion(V(0f, 0.47f, 0.0f), 0.56f, 0.12f, 0.52f, pad, 0.5f, 0.25f, default, 14, 6);
                // Back, headrest.
                using (k.At(V(0f, 0.55f, 0.24f), Pitch(-10f)))
                {
                    k.CushionAt(V(0f, 0.3f, 0.03f), 0.5f, 0.64f, 0.12f, pad, 0.5f, 0.2f, default, 14, 6);
                    k.RBoxAt(V(0f, 0.3f, 0.1f), 0.38f, 0.5f, 0.04f, 0.02f, base_);
                    k.Cushion(V(0f, 0.61f, 0.02f), 0.3f, 0.2f, 0.1f, padD, 0.5f, 0.3f, default, 12, 5);
                    k.Rod(V(0f, 0.58f, 0.05f), V(0f, 0.66f, 0.05f), 0.013f, chrome, 6);
                }
                // Arms.
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float ax = sx * 0.31f;
                    k.Tube(0.014f, chrome, 0.06f, V(ax * 0.95f, 0.5f, 0.16f), V(ax, 0.66f, 0.16f), V(ax, 0.68f, -0.0f), V(ax, 0.66f, -0.14f));
                    k.RBox(V(ax, 0.68f, -0.04f), 0.07f, 0.05f, 0.34f, 0.022f, base_, 1);
                    k.RBox(V(ax * 0.97f, 0.56f, 0.16f), 0.05f, 0.14f, 0.06f, 0.02f, base_);
                }
                // Footrest.
                k.Rod(V(0f, 0.38f, -0.24f), V(0f, 0.18f, -0.4f), 0.02f, chrome, 8);
                k.RBox(V(0f, 0.12f, -0.4f), 0.4f, 0.04f, 0.18f, 0.02f, chrome, 1, Pitch(-14f));
                k.RBox(V(0f, 0.15f, -0.4f), 0.36f, 0.015f, 0.14f, 0.007f, Plastic(Pal.Rubber), 1, Pitch(-14f));
                // Cape draped over the arm.
                k.Cloth(V(0.2f, 0.7f, -0.03f), 0.34f, 0.35f, Fabric(Pal.Paper), 3, 0.03f, 0.1f, Yaw(90f));
            }
            // Trolley with tools, to the right.
            float tx = Mathf.Min(c.w * 0.5f - Margin - 0.14f, 0.34f), tz = 0.06f;
            Material tmet = Metal(Pal.Steel), trubber = Plastic(Pal.Rubber);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    k.Cyl(V(tx + sx * 0.1f, 0.05f, tz + sz * 0.15f), 0.011f, 0.78f, tmet, 6);
                    k.Rod(V(tx + sx * 0.1f - 0.012f, 0.025f, tz + sz * 0.15f), V(tx + sx * 0.1f + 0.012f, 0.025f, tz + sz * 0.15f), 0.025f, trubber, 8);
                }
            for (int i = 0; i < 3; i++) k.RBox(V(tx, 0.28f + i * 0.28f, tz), 0.26f, 0.02f, 0.36f, 0.01f, Plastic(i == 2 ? Pal.White : Pal.Cream));
            float ty = 0.84f;
            // Top: dryer, spray bottle, combs, scissors, a roller.
            k.Lathe(V(tx + 0.0f, ty, tz + 0.06f), Prof(0f, 0f, 0.035f, 0f, 0.04f, 0.04f, 0.045f, 0.12f, 0f, 0.13f), Plastic(Pal.Pink), 8, Roll(90f) * Quaternion.identity);
            k.Rod(V(tx - 0.03f, ty + 0.04f, tz + 0.1f), V(tx - 0.08f, ty + 0.0f, tz + 0.1f), 0.012f, Plastic(Pal.Pink), 6);
            Props.Bottle(k, V(tx + 0.07f, ty, tz - 0.06f), 0.03f, 0.17f, Plastic(Pal.Blue), Plastic(Pal.White), 8);
            k.RBox(V(tx - 0.04f, ty, tz - 0.08f), 0.12f, 0.008f, 0.03f, 0.004f, Plastic(Pal.Black), 1, Yaw(20f));
            k.Pill(V(tx - 0.05f, ty + 0.01f, tz + 0.01f), V(tx + 0.03f, ty + 0.01f, tz + 0.03f), 0.004f, Metal(Pal.Chrome), 4);
            k.Torus(V(tx + 0.0f, ty + 0.012f, tz + 0.05f), 0.015f, 0.0035f, Metal(Pal.Chrome), default, 360f, 8, 3);
            for (int i = 0; i < 3; i++) k.Cyl(V(tx + 0.06f - i * 0.04f, ty, tz + 0.1f), 0.014f, 0.04f, Plastic(Pal.Accents[(i * 3) % 8]), 6);
            // Second shelf: towels and a jar of combs.
            k.Cushion(V(tx, 0.56f + 0.02f, tz - 0.03f), 0.22f, 0.07f, 0.28f, Fabric(Pal.Paper), 0.6f, 0.3f, default, 8, 4);
            k.Cushion(V(tx, 0.56f + 0.09f, tz - 0.03f), 0.2f, 0.05f, 0.26f, Fabric(Pal.Teal), 0.6f, 0.3f, default, 8, 4);
        }

        static void HospitalBed(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float W = Mathf.Min(c.S - Margin * 2f - 0.14f, 0.9f), Lz = Mathf.Min(c.L - Margin * 2f, 2.0f), hz = Lz * 0.5f, hx = W * 0.5f;
                float bx = -0.04f;
                Material steel = Metal(Pal.Steel), chrome = Metal(Pal.Chrome), white = Plastic(Pal.White), grey = Plastic(Pal.Iron), pad = Fabric(Hex("#CFE3EA")), sheet = Fabric(Pal.White);
                Color blanketC = k.Pick(new[] { Pal.Teal, Pal.Blue, Pal.Green }, 1);
                using (k.At(V(bx, 0f, 0f)))
                {
                    // Base: column, casters, frame.
                    k.RBox(V(0f, 0.17f, 0f), W - 0.1f, 0.05f, Lz - 0.16f, 0.02f, grey);
                    k.RBox(V(0f, 0.11f, 0f), 0.4f, 0.1f, Lz * 0.4f, 0.03f, steel);
                    k.RBox(V(0f, 0.04f, 0f), W - 0.2f, 0.06f, 0.16f, 0.02f, grey);
                    for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                            Caster(k, V(sx * (hx - 0.1f), 0.1f, sz * (hz - 0.14f)), 0.05f, steel, Plastic(Pal.Rubber));
                    // Mattress platform in three parts: foot, middle, raised head.
                    float py = 0.4f;
                    k.RBox(V(0f, py - 0.03f, -0.1f), W - 0.06f, 0.04f, Lz - 0.62f - 0.0f, 0.015f, steel);
                    k.RBox(V(0f, py, -0.1f), W - 0.1f, 0.12f, Lz - 0.7f, 0.04f, pad, 2);
                    float hzp = hz - 0.58f;
                    using (k.At(V(0f, py + 0.0f, hzp), Pitch(-28f)))
                    {
                        k.RBox(V(0f, -0.03f, 0.3f), W - 0.06f, 0.04f, 0.6f, 0.015f, steel);
                        k.RBox(V(0f, 0.0f, 0.3f), W - 0.1f, 0.12f, 0.6f, 0.04f, pad, 2);
                        k.Cushion(V(0f, 0.12f, 0.43f), 0.5f, 0.1f, 0.3f, Fabric(Pal.White), 1f, 0.4f, default, 12, 5);
                    }
                    // Sheet and blanket.
                    k.Drape(V(0f, py + 0.12f, -0.34f), W - 0.1f, 0.88f, 0.14f, Fabric(Soft(blanketC, 0.25f)), 0.05f, 12, 0.012f, 0.008f, default, 0.1f);
                                                            // Head and foot boards.
                    k.RBox(V(0f, 0.3f, hz - 0.03f), W - 0.04f, 0.58f, 0.045f, 0.02f, white, 2);
                    k.Panel(V(0f, 0.6f, hz - 0.052f), W - 0.2f, 0.2f, 0.01f, 0.03f, 0.004f, Plastic(Pal.Mix(blanketC, Pal.White, 0.5f)), 2);
                    k.RBox(V(0f, 0.3f, -hz + 0.03f), W - 0.04f, 0.44f, 0.045f, 0.02f, white, 2);
                    k.Panel(V(0f, 0.57f, -hz + 0.052f), W - 0.2f, 0.14f, 0.01f, 0.03f, 0.004f, Plastic(Pal.Mix(blanketC, Pal.White, 0.5f)), 2);
                    // Side rails: two bars per side with posts and a control box.
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        float x = sx * (hx - 0.03f);
                        k.Rod(V(x, py - 0.02f, hz - 0.15f), V(x, py + 0.38f, hz - 0.15f), 0.014f, chrome, 6);
                        k.Rod(V(x, py - 0.02f, 0.05f), V(x, py + 0.38f, 0.05f), 0.014f, chrome, 6);
                        k.Rod(V(x, py - 0.02f, -hz + 0.25f), V(x, py + 0.3f, -hz + 0.25f), 0.014f, chrome, 6);
                        k.Pill(V(x, py + 0.38f, hz - 0.15f), V(x, py + 0.38f, 0.05f), 0.016f, chrome, 6);
                        k.Pill(V(x, py + 0.24f, hz - 0.15f), V(x, py + 0.24f, 0.05f), 0.014f, chrome, 6);
                        k.Pill(V(x, py + 0.3f, 0.05f), V(x, py + 0.3f, -hz + 0.25f), 0.016f, chrome, 6);
                        k.Pill(V(x, py + 0.17f, 0.05f), V(x, py + 0.17f, -hz + 0.25f), 0.014f, chrome, 6);
                    }
                    k.RBox(V(hx + 0.012f, py + 0.4f, hz - 0.1f), 0.03f, 0.05f, 0.1f, 0.01f, Plastic(Pal.Blue));
                    k.BoxAt(V(hx + 0.0275f, py + 0.425f, hz - 0.1f), 0.003f, 0.025f, 0.06f, Glow(Pal.Green));
                    // Chart on the foot board.
                    k.Box(V(0.1f, 0.7f, -hz + 0.0f), 0.2f, 0.26f, 0.015f, Plastic(Pal.Iron));
                    k.BoxAt(V(0.1f, 0.84f, -hz - 0.0f), 0.16f, 0.22f, 0.003f, Paper(Pal.Paper));
                    k.BoxAt(V(0.1f, 0.96f, -hz - 0.01f), 0.07f, 0.016f, 0.012f, Metal(Pal.Steel));
                }
                // IV pole on the side: star base on casters, hooks, bag and drip line to the bed.
                float ix = bx + hx + 0.07f, iz = hz - 0.35f;
                for (int i = 0; i < 5; i++)
                {
                    float a = (i * 72f + 18f) * Mathf.Deg2Rad;
                    Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    k.Rod(V(ix, 0.08f, iz), V(ix, 0.06f, iz) + d * 0.1f, 0.012f, steel, 5, 0.01f, false, false);
                    Caster(k, V(ix, 0.045f, iz) + d * 0.1f, 0.022f, steel, Plastic(Pal.Rubber));
                }
                k.Rod(V(ix, 0.08f, iz), V(ix, 1.78f, iz), 0.012f, chrome, 6);
                k.Cyl(V(ix, 1.2f, iz), 0.02f, 0.06f, grey, 8);
                for (int i = 0; i < 3; i++)
                {
                    float a = i * 120f * Mathf.Deg2Rad;
                    k.Pill(V(ix, 1.78f, iz), V(ix + Mathf.Cos(a) * 0.1f, 1.78f - 0.0f, iz + Mathf.Sin(a) * 0.1f), 0.007f, chrome, 5);
                    k.Rod(V(ix + Mathf.Cos(a) * 0.1f, 1.78f, iz + Mathf.Sin(a) * 0.1f), V(ix + Mathf.Cos(a) * 0.1f, 1.74f, iz + Mathf.Sin(a) * 0.1f), 0.004f, chrome, 4);
                }
                k.CushionAt(V(ix + 0.1f, 1.56f, iz), 0.13f, 0.3f, 0.06f, Glass(Pal.GlassBlue, 0.6f), 0.8f, 0.5f, default, 8, 6);
                k.CushionAt(V(ix + 0.1f, 1.5f, iz), 0.115f, 0.16f, 0.05f, Glow(Hex("#E8F3F0")), 0.8f, 0.5f, default, 8, 4);
                k.CushionAt(V(ix - 0.1f, 1.56f, iz), 0.12f, 0.26f, 0.06f, Glass(Pal.GlassBlue, 0.6f), 0.8f, 0.5f, default, 8, 6);
                k.Rod(V(ix + 0.1f, 1.4f, iz), V(ix + 0.1f, 1.3f, iz), 0.012f, Plastic(Pal.White), 6);
                k.Tube(0.004f, Plastic(Pal.White), 0.15f, V(ix + 0.1f, 1.3f, iz), V(ix + 0.08f, 0.9f, iz - 0.1f), V(bx + hx - 0.1f, 0.62f, iz - 0.3f));
            }
        }

        static void ExamTable(Kit k, Ctx c)
        {
            using (BedFrame(k, c))
            {
                float W = Mathf.Min(c.S - Margin * 2f - 0.34f, 0.64f), Lz = Mathf.Min(c.L - Margin * 2f, 1.84f), hz = Lz * 0.5f, hx = W * 0.5f;
                float bx = c.S * 0.5f - Margin - 0.02f - hx;
                bx = -(c.S * 0.5f - Margin - hx) + 0.0f; // table against the left side, stool on the right
                bx = Mathf.Max(-0.5f + Margin + hx, -0.12f);
                Color vinyl = k.Pick(new[] { Hex("#2F7D7A"), Hex("#2E5E8E"), Hex("#5C6B8A"), Hex("#8A5E8A") }, 1);
                Material pad = Plastic(vinyl), steel = Metal(Pal.Steel), white = Plastic(Pal.White), chrome = Metal(Pal.Chrome), drawer = Plastic(Pal.Appliance);
                using (k.At(V(bx, 0f, 0f)))
                {
                    // Base cabinet with drawers.
                    k.Slab(V(0f, 0f, 0f), W - 0.1f, 0.07f, Lz - 0.4f, 0.03f, 0.01f, Plastic(Pal.Iron));
                    k.Slab(V(0f, 0.07f, 0.0f), W - 0.14f, 0.3f, Lz - 0.46f, 0.03f, 0.01f, white);
                    for (int i = 0; i < 3; i++) Props.Front(k, V(0f, 0.12f + i * 0.1f, -(Lz - 0.46f) * 0.5f), W - 0.2f, 0.085f, drawer, chrome, 0, 0.012f);
                    // Table top: back raised, seat, leg end.
                    float ty = 0.5f;
                    k.RBox(V(0f, ty - 0.1f, -0.04f), W - 0.1f, 0.1f, Lz - 0.5f, 0.03f, steel);
                    k.RBox(V(0f, ty - 0.01f, -0.06f), W, 0.1f, Lz * 0.5f, 0.045f, pad, 2);
                    using (k.At(V(0f, ty + 0.0f, 0.2f), Pitch(-22f)))
                    {
                        k.RBox(V(0f, -0.01f, 0.28f), W, 0.1f, 0.56f, 0.045f, pad, 2);
                    }
                    k.RBox(V(0f, ty - 0.01f, -hz + 0.24f), W, 0.1f, 0.34f, 0.045f, pad, 2);
                    // Paper sheet from a roll at the head, with a crinkle.
                    k.Box(V(0f, ty + 0.0905f, -0.06f), W - 0.06f, 0.003f, Lz * 0.5f - 0.04f, Paper(Pal.Paper));
                    k.Box(V(0f, ty + 0.0905f, -hz + 0.24f), W - 0.06f, 0.003f, 0.3f, Paper(Pal.Paper));
                    using (k.At(V(0f, ty + 0.0f, 0.2f), Pitch(-22f)))
                        k.Box(V(0f, 0.0905f, 0.28f), W - 0.06f, 0.003f, 0.52f, Paper(Pal.Paper));
                    k.Rod(V(-hx + 0.03f, ty + 0.5f, hz - 0.12f), V(hx - 0.03f, ty + 0.5f, hz - 0.12f), 0.045f, Paper(Pal.Paper), 10);
                    k.Rod(V(-hx + 0.02f, ty + 0.5f, hz - 0.12f), V(-hx + 0.0f, ty + 0.5f, hz - 0.12f), 0.022f, Plastic(Pal.Iron), 6);
                    k.Rod(V(hx - 0.02f, ty + 0.5f, hz - 0.12f), V(hx - 0.0f, ty + 0.5f, hz - 0.12f), 0.022f, Plastic(Pal.Iron), 6);
                    // Pillow, an instruments tray at the foot, a clipboard and stethoscope.
                    k.Cushion(V(0f, ty + 0.44f, hz - 0.16f), 0.34f, 0.07f, 0.2f, Fabric(Pal.Cream), 1f, 0.4f, Pitch(-22f), 10, 4);
                    k.Box(V(0.05f, ty + 0.0905f, -hz + 0.2f), 0.2f, 0.012f, 0.26f, Plastic(Pal.Iron), Yaw(8f));
                    k.Box(V(0.05f, ty + 0.1025f, -hz + 0.2f), 0.18f, 0.003f, 0.24f, Paper(Pal.Paper), Yaw(8f));
                    k.Pill(V(-0.06f, ty + 0.1f, -hz + 0.14f), V(-0.03f, ty + 0.1f, -hz + 0.28f), 0.004f, Plastic(Pal.Blue), 4);
                    k.Torus(V(-0.12f, ty + 0.11f, -hz + 0.38f), 0.05f, 0.005f, Plastic(Pal.Black), default, 330f, 10, 4);
                    k.Ball(V(-0.08f, ty + 0.108f, -hz + 0.4f), 0.04f, 0.012f, 0.04f, Metal(Pal.Chrome), 8, 4);
                    // Step stool pulled out at the foot.
                    k.RBox(V(0f, 0f, -hz - 0.0f + 0.04f), 0.4f, 0.22f, 0.2f, 0.03f, Plastic(Pal.Steel));
                    k.Slab(V(0f, 0.22f, -hz + 0.04f), 0.4f, 0.015f, 0.2f, 0.03f, 0.005f, Plastic(Pal.Rubber));
                }
                // Rolling doctor's stool beside the table.
                float sxp = Mathf.Min(bx + hx + 0.2f, c.S * 0.5f - Margin - 0.17f);
                using (k.At(V(sxp, 0f, 0.12f), 20f))
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float a = (i * 72f + 18f) * Mathf.Deg2Rad;
                        Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        k.Rod(V(0f, 0.12f, 0f), d * 0.16f + V(0f, 0.06f, 0f), 0.012f, steel, 5, 0.01f, false, false);
                        Caster(k, d * 0.16f + V(0f, 0.045f, 0f), 0.022f, steel, Plastic(Pal.Rubber));
                    }
                    k.Cyl(V(0f, 0.1f, 0f), 0.02f, 0.28f, chrome, 8);
                    k.Cushion(V(0f, 0.38f, 0f), 0.3f, 0.07f, 0.3f, pad, 0.5f, 1f, default, 14, 4);
                }
            }
        }

        // ------------------------------------------------------------------ machines

        static void Atm(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f, 0.68f), hz = Mathf.Min(c.d - Margin * 2f, 0.6f) * 0.5f, zb = c.d * 0.5f - Margin;
            float zc = zb - hz;
            Color bodyC = k.Pick(new[] { Hex("#D9DCE2"), Hex("#2E3D5E"), Pal.Black, Hex("#5E6B7A") }, 1);
            Material body = Metal(bodyC), dark = Plastic(Pal.Black), chrome = Metal(Pal.Chrome), glow = Glow(Pal.ScreenGlow), accent = Plastic(c.accent);
            using (k.At(V(0f, 0f, zc)))
            {
                k.Slab(V(0f, 0f, 0f), W + 0.04f, 0.05f, hz * 2f + 0.04f, 0.02f, 0.01f, Plastic(Pal.Iron));
                // Body.
                k.Slab(V(0f, 0.05f, 0.0f), W, 1.52f, hz * 2f, 0.025f, 0.01f, body);
                k.Slab(V(0f, 1.57f, 0.0f), W + 0.02f, 0.12f, hz * 2f + 0.03f, 0.03f, 0.012f, accent);
                k.BoxAt(V(0f, 1.63f, -hz - 0.0165f), W - 0.1f, 0.07f, 0.003f, Glow(Pal.Mix(c.accent, Pal.White, 0.55f)));
                k.Text("ATM", V(0f, 1.63f, -hz - 0.02f), 0.06f, Pal.Shade(c.accent, 0.4f));
                k.Ball(V(0f, 1.74f, 0f), 0.09f, 0.04f, 0.09f, Glow(Pal.Warm), 8, 4);
                float zf = -hz;
                // Screen with bezel and side keys.
                k.Panel(V(0f, 1.28f, zf), W - 0.12f, 0.36f, 0.02f, 0.02f, 0.006f, dark, 2);
                k.BoxAt(V(0f, 1.28f, zf - 0.0215f), W - 0.26f, 0.26f, 0.003f, Glow(Hex("#1D4E89")));
                k.BoxAt(V(0f, 1.36f, zf - 0.024f), W - 0.34f, 0.04f, 0.003f, Glow(Pal.Paper));
                for (int r = 0; r < 3; r++)
                    for (int s = -1; s <= 1; s += 2)
                        k.BoxAt(V(s * (W * 0.5f - 0.17f), 1.22f - r * 0.05f + 0.04f, zf - 0.024f), 0.1f, 0.03f, 0.003f, Glow(r == 2 ? Pal.Yellow : Pal.ScreenGlow));
                for (int s = -1; s <= 1; s += 2)
                    for (int r = 0; r < 3; r++)
                        k.BoxAt(V(s * (W * 0.5f - 0.04f), 1.2f + r * 0.06f, zf - 0.016f), 0.018f, 0.03f, 0.008f, Plastic(Pal.Steel));
                // Keypad shelf, card reader, camera.
                using (k.At(V(0f, 1.02f, zf - 0.02f), Pitch(-12f)))
                {
                    k.RBox(V(0f, 0f, 0f), W - 0.06f, 0.035f, 0.17f, 0.012f, Metal(Pal.Steel));
                    for (int i = 0; i < 3; i++)
                        for (int j = 0; j < 4; j++)
                            k.BoxAt(V(-0.1f + i * 0.054f, 0.0215f, -0.06f + j * 0.04f), 0.044f, 0.01f, 0.03f, Plastic(j == 3 && i == 2 ? Pal.Green : j == 3 && i == 0 ? Pal.Red : Pal.Black));
                    for (int j = 0; j < 4; j++) k.BoxAt(V(0.12f, 0.0215f, -0.06f + j * 0.04f), 0.044f, 0.01f, 0.03f, Plastic(j == 0 ? Pal.Yellow : Pal.Steel));
                }
                k.RBox(V(-W * 0.3f, 1.1f, zf - 0.015f), 0.13f, 0.1f, 0.012f, 0.008f, Plastic(Pal.Iron));
                k.BoxAt(V(-W * 0.3f, 1.12f, zf - 0.027f), 0.09f, 0.008f, 0.003f, Plastic(Pal.Black));
                k.BoxAt(V(-W * 0.3f, 1.135f, zf - 0.029f), 0.09f, 0.004f, 0.003f, Glow(Pal.Green));
                k.RBox(V(W * 0.28f, 1.1f, zf - 0.015f), 0.14f, 0.07f, 0.012f, 0.008f, Plastic(Pal.Iron));
                k.BoxAt(V(W * 0.28f, 1.1f, zf - 0.027f), 0.1f, 0.01f, 0.003f, Plastic(Pal.Black));
                // Cash dispenser with a lit slot, receipt printer and envelope slot.
                k.Panel(V(0f, 0.82f, zf), W - 0.14f, 0.14f, 0.02f, 0.012f, 0.005f, Plastic(Pal.Iron), 2);
                k.BoxAt(V(0f, 0.82f, zf - 0.0215f), W - 0.24f, 0.05f, 0.003f, Plastic(Pal.Black));
                k.BoxAt(V(0f, 0.87f, zf - 0.0235f), W - 0.24f, 0.006f, 0.003f, Glow(Pal.Green));
                k.BoxAt(V(-W * 0.2f, 0.66f, zf - 0.012f), 0.14f, 0.025f, 0.004f, Plastic(Pal.Black));
                k.BoxAt(V(W * 0.2f, 0.66f, zf - 0.012f), 0.1f, 0.02f, 0.004f, Plastic(Pal.Black));
                k.BoxAt(V(0f, 0.7f, zf - 0.0115f), 0.12f, 0.012f, 0.003f, Paper(Pal.Paper));
                k.Cyl(V(0f, 1.55f, zf - 0.0f), 0.014f, 0.02f, dark, 8, -1f, ToFront);
                k.Ball(V(0f, 1.554f, zf - 0.02f), 0.02f, dark, 6, 4);
                // Sticker, a small plaque and a lanyard pen.
                k.BoxAt(V(-W * 0.3f, 0.45f, zf - 0.0015f), 0.12f, 0.16f, 0.003f, Paper(Pal.Yellow), Roll(4f));
                k.BoxAt(V(W * 0.2f, 0.4f, zf - 0.0015f), 0.18f, 0.1f, 0.003f, Paper(Pal.Paper));
            }
            // Rubber floor mat.
            k.shadows = false;
            k.Slab(V(0f, 0f, c.d * 0.5f - Margin - 0.45f), 0.8f, 0.008f, 0.7f, 0.04f, 0.003f, Plastic(Pal.Iron));
            k.shadows = true;
        }

        static void VendingMachine(Kit k, Ctx c)
        {
            float W = Mathf.Min(c.w - Margin * 2f, 0.86f), D = Mathf.Min(c.d - Margin * 2f, 0.78f), H = 1.85f, zc = c.d * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
            Color bodyC = c.accent;
            Color[] bodies = { Pal.Red, Pal.Blue, Pal.Teal, Pal.Green, Pal.Orange };
            bodyC = Pal.Shade(k.Pick(bodies, 1), 0.85f);
            Material body = Plastic(bodyC), bodyD = Plastic(Pal.Shade(bodyC, 0.78f)), dark = Plastic(Pal.Black), chrome = Metal(Pal.Chrome), glass = Glass(Pal.GlassBlue, 0.18f), light = Glow(Pal.Paper);
            k.Box(V(0f, 0f, zc), W - 0.08f, 0.06f, D - 0.1f, dark);
            // Keep the solid cabinet behind the trays and the control strip flush.
            k.Slab(V(0f,.06f,zc+.086f),W,H-.06f,D-.172f,.04f,.015f,body);
            k.Box(V(0,.06f,zf+.09f),W,.428f,.18f,body);
            k.Box(V(W*.5f-.13f,.48f,zf+.09f),.26f,H-.48f,.18f,body);
            k.Box(V(-W*.5f+.024f,.48f,zf+.09f),.048f,H-.48f,.18f,body);
            k.Box(V(0,H-.236f,zf+.09f),W,.236f,.18f,body);
            // Header with glowing sign.
            float hy = H - 0.2f;
            k.Panel(V(0f, hy + 0.1f, zf), W - 0.06f, 0.2f, 0.03f, 0.02f, 0.008f, Plastic(Pal.Paper), 2);
            k.BoxAt(V(0f, hy + 0.1f, zf - 0.0315f), W - 0.14f, 0.12f, 0.003f, light);
            k.Text("BEBIDAS", V(0f, hy + 0.1f, zf - 0.034f), 0.075f, Pal.Shade(bodyC, 0.8f));
            k.Cyl(V(-W * 0.36f, hy + 0.1f, zf - 0.034f), 0.04f, 0.003f, Plastic(bodyC), 10, -1f, ToFront);
            // Window with trays of products.
            float wx0 = -W * 0.5f + 0.06f, wx1 = W * 0.5f - 0.27f, ww = wx1 - wx0, wcx = (wx0 + wx1) * 0.5f, wy0 = 0.5f, wy1 = hy - 0.04f;
            k.Panel(V(wcx, (wy0 + wy1) * 0.5f, zf+.163f), ww + 0.04f, wy1 - wy0 + 0.04f, 0.02f, 0.02f, 0.006f, dark, 2);
            k.BoxAt(V(wcx, (wy0 + wy1) * 0.5f, zf + .13f), ww, wy1 - wy0, 0.01f, Glow(Hex("#E8EEF2")));
            int rows = 5;
            float rh = (wy1 - wy0) / rows;
            for (int r = 0; r < rows; r++)
            {
                float y = wy0 + r * rh + 0.02f;
                k.Slab(V(wcx, y - 0.015f, zf + D * 0.5f * 0.5f), ww, 0.012f, D * 0.5f - 0.02f, 0.006f, 0.003f, Metal(Pal.Steel), Pitch(-3f), 2);
                int n = Mathf.Max(3, Mathf.FloorToInt(ww / 0.115f));
                float step = ww / n;
                int kind = r == 0 || r == 3 ? 0 : r == 1 ? 1 : r == 2 ? 2 : 3;
                kind = (kind + k.Int(500 + r, 1)) % 4;
                for (int i = 0; i < n; i++)
                {
                    float x = wx0 + (i + 0.5f) * step, z = zf + 0.1f;
                    int salt = 520 + r * 17 + i;
                    Color pc = Pal.Accents[(r * 3 + i * 2 + k.Int(salt, 3)) % 8];
                    if (kind == 0) Props.Can(k, V(x, y, z), 0.032f, rh * 0.62f, Metal(pc), chrome, 7);
                    else if (kind == 1) Props.Bottle(k, V(x, y, z), 0.032f, rh * 0.8f, Plastic(Pal.Mix(pc, Pal.White, 0.3f)), Plastic(Pal.White), 7);
                    else if (kind == 2) k.OBox(V(x, y, z), step - 0.02f, rh * 0.45f, 0.06f, Paper(pc));
                    else Props.Bag(k, V(x, y, z), step - 0.03f, rh * 0.58f, 0.05f, Plastic(pc), Paper(Pal.Paper));
                    if (i % 2 == 0) k.Torus(V(x, y + 0.004f, z + 0.1f), 0.018f, 0.0035f, Metal(Pal.Steel), default, 360f, 8, 3);
                }
                k.BoxAt(V(wcx, y - 0.025f, zf - 0.005f), ww - 0.04f, 0.022f, 0.004f, Paper(Pal.Paper));
                for (int i = 0; i < Mathf.Min(n, 5); i++)
                    k.BoxAt(V(wx0 + (i + 0.5f) * ww / Mathf.Min(n, 5), y - 0.025f, zf - 0.008f), 0.03f, 0.014f, 0.003f, Plastic(Pal.Yellow));
            }
            k.BoxAt(V(wcx, (wy0 + wy1) * 0.5f, zf - 0.001f), ww + 0.01f, wy1 - wy0 + 0.01f, 0.004f, glass);
            // Control column: display, keypad, coin and note slots, card reader.
            float cx = W * 0.5f - 0.13f;
            k.Panel(V(cx, 1.12f, zf), 0.2f, 1.04f, 0.015f, 0.015f, 0.005f, bodyD, 2);
            k.BoxAt(V(cx, 1.5f, zf - 0.0165f), 0.14f, 0.07f, 0.003f, Glow(Pal.Screen));
            k.BoxAt(V(cx - 0.015f, 1.5f, zf - 0.019f), 0.08f, 0.03f, 0.003f, Glow(Pal.Red));
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 4; j++)
                    k.BoxAt(V(cx - 0.05f + i * 0.05f, 1.38f - j * 0.045f, zf - 0.0195f), 0.04f, 0.032f, 0.008f, Plastic(Pal.Steel));
            k.BoxAt(V(cx, 1.12f, zf - 0.0185f), 0.12f, 0.1f, 0.006f, Plastic(Pal.Black));
            k.BoxAt(V(cx - 0.02f, 1.12f, zf - 0.022f), 0.07f, 0.01f, 0.003f, Glow(Pal.Green));
            k.BoxAt(V(cx + 0.05f, 1.12f, zf - 0.022f), 0.012f, 0.05f, 0.003f, Plastic(Pal.Steel));
            k.BoxAt(V(cx, 0.96f, zf - 0.0185f), 0.1f, 0.06f, 0.006f, Plastic(Pal.Iron));
            k.BoxAt(V(cx, 0.96f, zf - 0.022f), 0.07f, 0.008f, 0.003f, Plastic(Pal.Black));
            k.Cyl(V(cx - 0.05f, 0.83f, zf - 0.0185f), 0.022f, 0.01f, chrome, 10, -1f, ToFront);
            k.BoxAt(V(cx - 0.05f, 0.83f, zf - 0.0265f), 0.004f, 0.026f, 0.003f, Plastic(Pal.Black));
            k.BoxAt(V(cx + 0.05f, 0.83f, zf - 0.0225f), 0.04f, 0.05f, 0.008f, Plastic(Pal.Red));
            // Delivery bay with a flap and a pushed-in drink.
            k.Panel(V(0f, 0.28f, zf), W - 0.2f, 0.3f, 0.018f, 0.025f, 0.006f, dark, 2);
            k.BoxAt(V(0f, 0.3f, zf - 0.0195f), W - 0.28f, 0.2f, 0.004f, Plastic(Pal.Iron));
            using (k.At(V(0f, 0.4f, zf - 0.02f), Pitch(20f)))
                k.RBoxAt(V(0f, -0.1f, -0.0f), W - 0.3f, 0.2f, 0.012f, 0.008f, Glass(Pal.GlassBlue, 0.45f));
            k.Cyl(V(-W * 0.18f, 0.2f, zf + 0.06f), 0.034f, 0.12f, Metal(Pal.Red), 8, 0.032f, Roll(90f));
            Props.Handle(k, V(-W * 0.3f, 0.43f, zf - 0.019f), V(W * 0.3f, 0.43f, zf - 0.019f), 0.012f, chrome, 0.006f);
            // Side stripes and lamp bar.
            for (int s = -1; s <= 1; s += 2)
                k.BoxAt(V(s * (W * 0.5f + 0.0015f), 1.1f, zc), 0.004f, 1.0f, D * 0.5f, Plastic(Pal.Mix(bodyC, Pal.White, 0.4f)));
        }

        static void DisplayCase(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = Mathf.Min(c.L - Margin * 2f, 2.0f), D = Mathf.Min(c.S - Margin * 2f, 0.62f), zc = c.S * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
                bool sweet = c.Eatery || c.place == "bakery" || c.place == "cafe" || c.place == "pizzeria" || c.place == "ice_cream";
                int theme = sweet ? 1 : c.place == "electronics_store" ? 2 : k.Chance(1, 0.15f) ? 2 : 0;
                Color woodC = theme == 1 ? Pal.White : k.Pick(new[] { Pal.Walnut, Pal.Dark, Pal.Black, Pal.Oak }, 2);
                Material wood = Wood(woodC), wood2 = Wood(Pal.Shade(woodC, 0.82f)), chrome = Metal(Pal.Chrome), brass = Metal(Pal.Brass);
                Material glass = Glass(Pal.GlassBlue, 0.2f), glassF = Glass(Pal.GlassBlue, 0.32f);
                float by = 0.78f;
                k.Box(V(0f, 0f, zc + 0.02f), X - 0.06f, 0.07f, D - 0.06f, wood2);
                k.Slab(V(0f, 0.07f, zc), X, by - 0.07f, D, 0.02f, 0f, wood);
                int n = Mathf.Max(1, Mathf.RoundToInt(X / 0.5f));
                for (int i = 0; i < n; i++)
                    k.Panel(V(-X * 0.5f + (i + 0.5f) * X / n, 0.43f, zf), X / n - 0.04f, 0.6f, 0.014f, 0.015f, 0.005f, wood2, 2);
                k.BoxAt(V(0f, 0.72f, zf - 0.004f), X - 0.06f, 0.012f, 0.006f, brass);
                k.Slab(V(0f, by, zc), X + 0.03f, 0.035f, D + 0.04f, 0.02f, 0.008f, wood);
                // Glass case.
                float gy = by + 0.035f, gh = 0.33f, gw = X - 0.06f, gd = D - 0.1f, gz = zc;
                Color lining = theme == 0 ? Hex("#1F2433") : theme == 1 ? Pal.Paper : Hex("#2B3440");
                k.Slab(V(0f, gy, gz), gw, 0.014f, gd, 0.012f, 0.004f, Fabric(lining));
                k.BoxAt(V(0f, gy + gh * 0.5f, gz + gd * 0.5f - 0.003f), gw, gh, 0.006f, theme == 0 ? SolidGlass(Hex("#1F2433")) : glassF);
                k.BoxAt(V(0f, gy + gh * 0.5f, gz - gd * 0.5f + 0.002f), gw, gh, 0.005f, glass);
                k.BoxAt(V(0f, gy + gh, gz), gw, 0.006f, gd, glassF);
                for (int s = -1; s <= 1; s += 2)
                {
                    k.BoxAt(V(s * (gw * 0.5f - 0.003f), gy + gh * 0.5f, gz), 0.006f, gh, gd, glass);
                    for (int t = -1; t <= 1; t += 2) k.Rod(V(s * (gw * 0.5f), gy, gz + t * gd * 0.5f), V(s * (gw * 0.5f), gy + gh + 0.01f, gz + t * gd * 0.5f), 0.008f, chrome, 5);
                }
                k.Pill(V(-gw * 0.5f, gy + gh + 0.01f, gz - gd * 0.5f), V(gw * 0.5f, gy + gh + 0.01f, gz - gd * 0.5f), 0.008f, chrome, 5);
                k.Pill(V(-gw * 0.5f, gy + gh + 0.01f, gz + gd * 0.5f), V(gw * 0.5f, gy + gh + 0.01f, gz + gd * 0.5f), 0.008f, chrome, 5);
                k.Slab(V(0f, gy + 0.17f, gz + 0.03f), gw - 0.04f, 0.008f, gd - 0.06f, 0.008f, 0.003f, Glass(Pal.GlassBlue, 0.4f));
                k.BoxAt(V(0f, gy + gh - 0.01f, gz - gd * 0.5f + 0.03f), gw - 0.1f, 0.006f, 0.012f, Glow(Pal.Warm));
                // Contents.
                int cols = Mathf.Max(2, Mathf.FloorToInt(gw / 0.2f));
                for (int tier = 0; tier < 2; tier++)
                {
                    float ty = gy + 0.014f + tier * 0.158f;
                    for (int i = 0; i < cols; i++)
                    {
                        float x = -gw * 0.5f + (i + 0.5f) * gw / cols, z = gz + (tier == 0 ? -0.04f : 0.05f);
                        int salt = 600 + tier * 30 + i;
                        if (theme == 0)
                        {
                            if (tier == 0)
                            {
                                // Velvet neck forms with necklaces.
                                k.Lathe(V(x, ty, z), Prof(0f, 0f, 0.04f, 0f, 0.03f, 0.04f, 0.04f, 0.1f, 0.02f, 0.14f, 0f, 0.14f), Fabric(Hex("#3A2A44")), 8);
                                k.Torus(V(x, ty + 0.1f, z), 0.045f, 0.004f, Metal(i % 2 == 0 ? Pal.Brass : Pal.Chrome), default, 360f, 12, 3);
                                k.Ball(V(x, ty + 0.055f, z - 0.045f), 0.022f, Glow(k.Pick(new[] { Pal.ScreenGlow, Pal.Red, Pal.Green }, salt)), 6, 4);
                            }
                            else
                            {
                                // Ring cushions and watches.
                                k.Cushion(V(x, ty, z), 0.12f, 0.035f, 0.09f, Fabric(Hex("#7A2E2E")), 0.6f, 0.6f, default, 8, 4);
                                k.Torus(V(x - 0.02f, ty + 0.045f, z), 0.011f, 0.003f, Metal(Pal.Brass), ToFront, 360f, 8, 3);
                                k.Torus(V(x + 0.025f, ty + 0.045f, z), 0.011f, 0.003f, Metal(Pal.Chrome), ToFront, 360f, 8, 3);
                                k.Ball(V(x + 0.025f, ty + 0.057f, z - 0.0f), 0.012f, Glow(Pal.ScreenGlow), 5, 3);
                            }
                        }
                        else if (theme == 1)
                        {
                            if (tier == 0)
                            {
                                Props.Plate(k, V(x, ty, z), 0.085f, Ceramic(Pal.White));
                                if (i % 3 == 0) { k.Cyl(V(x, ty + 0.013f, z), 0.06f, 0.06f, Food(Hex("#F5E1C8")), 12); k.Ball(V(x, ty + 0.085f, z), 0.04f, Food(Pal.Red), 6, 4); k.Cyl(V(x, ty + 0.025f, z), 0.062f, 0.012f, Food(Pal.Pink), 12); }
                                else if (i % 3 == 1) { k.Ball(V(x, ty + 0.05f, z), 0.12f, 0.08f, 0.07f, Food(Hex("#D9A35C")), 10, 5, Yaw(20f)); k.Ball(V(x, ty + 0.085f, z), 0.04f, Food(Hex("#F5E1C8")), 6, 4); }
                                else { for (int j = 0; j < 3; j++) k.Ball(V(x - 0.03f + j * 0.03f, ty + 0.028f, z + (j % 2) * 0.02f), 0.045f, 0.035f, 0.045f, Food(Hex("#E0B070")), 8, 4); }
                            }
                            else
                            {
                                // Cakes under little domes.
                                k.Cyl(V(x, ty, z), 0.075f, 0.01f, Ceramic(Pal.White), 12);
                                k.Cyl(V(x, ty + 0.01f, z), 0.06f, 0.05f, Food(i % 2 == 0 ? Hex("#8B5A3C") : Pal.Pink), 12);
                                k.Cyl(V(x, ty + 0.06f, z), 0.062f, 0.006f, Food(Pal.Paper), 12);
                                k.Ball(V(x, ty + 0.07f, z), 0.035f, Food(Pal.Red), 6, 4);
                                k.Ball(V(x, ty + 0.06f, z), 0.15f, 0.12f, 0.15f, Glass(Pal.GlassBlue, 0.3f), 10, 5);
                            }
                        }
                        else
                        {
                            // Phones, tablets and headphones.
                            if (tier == 0)
                            {
                                using (k.At(V(x, ty, z), 10f))
                                {
                                    k.RBox(V(0f, 0.03f, 0f), 0.07f, 0.007f, 0.14f, 0.008f, Plastic(Pal.Black), 1, Pitch(-62f));
                                    k.BoxAt(V(0f, 0.034f, -0.005f), 0.06f, 0.001f, 0.12f, Glow(Hex("#5C8DD6")), Pitch(-62f));
                                    k.Box(V(0f, 0f, 0.04f), 0.05f, 0.03f, 0.03f, Plastic(Pal.Steel));
                                }
                            }
                            else
                            {
                                k.Torus(V(x, ty + 0.06f, z), 0.05f, 0.007f, Plastic(Pal.Black), ToFront, 190f, 12, 4);
                                for (int s = -1; s <= 1; s += 2) k.Cyl(V(x + s * 0.05f, ty + 0.02f, z), 0.028f, 0.04f, Plastic(Pal.Iron), 8, -1f, Roll(90f * s));
                            }
                        }
                        // Price tag.
                        k.BoxAt(V(x, ty + 0.002f, z - 0.075f), 0.04f, 0.002f, 0.025f, Paper(Pal.Paper), Yaw(k.Range(salt, -10f, 10f)));
                    }
                }
                // Scale or register on top beside, and a sign.
                float tx = X * 0.5f - 0.17f;
                if (c.Eatery || theme == 1) k.Cushion(V(-X * 0.5f + 0.2f, gy + gh + 0.012f, zc), 0.18f, 0.1f, 0.12f, Paper(Pal.Cream), 0.5f, 0.5f, Yaw(8f));
                k.BoxAt(V(X * 0.5f - 0.17f, gy + gh + 0.07f, zc), 0.12f, 0.08f, 0.012f, Paper(Pal.Paper), Pitch(-15f));
            }
        }

        static void ClothesRack(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, hx = X * 0.5f - 0.12f, ry = 1.55f;
                Material metal = Metal(Pal.Chrome), black = Metal(Pal.Black), wheel = Plastic(Pal.Rubber);
                // Two T-bases with casters, uprights and a top rail.
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    float x = sx * hx;
                    k.Pill(V(x, 0.08f, -0.3f), V(x, 0.08f, 0.3f), 0.014f, metal, 6);
                    for (int sz = -1; sz <= 1; sz += 2) Caster(k, V(x, 0.07f, sz * 0.3f), 0.035f, black, wheel);
                    k.Rod(V(x, 0.08f, 0f), V(x, ry, 0f), 0.014f, metal, 6);
                    k.Cyl(V(x, 0.7f, 0f), 0.02f, 0.04f, black, 8);
                    k.Ball(V(x, ry + 0.01f, 0f), 0.04f, metal, 6, 4);
                }
                k.Rod(V(-hx, ry, 0f), V(hx, ry, 0f), 0.012f, metal, 6);
                k.Rod(V(-hx, 0.4f, 0f), V(hx, 0.4f, 0f), 0.009f, metal, 6);
                // Garments on hangers, angled a little so they fan.
                int count = Mathf.Max(6, Mathf.FloorToInt((hx * 2f - 0.1f) / 0.11f));
                for (int i = 0; i < count; i++)
                {
                    float x = -hx + 0.07f + (hx * 2f - 0.14f) * i / (count - 1);
                    int salt = 700 + i * 7;
                    int kind = k.Int(salt, 5);
                    Color col = i % 3 == 2 ? k.Pick(Pal.Accents, salt + 1) : k.Pick(Pal.Fabrics, salt + 2);
                    float yaw = 90f + k.Range(salt + 3, -28f, 28f);
                    using (k.At(V(x, 0f, 0f), yaw - 90f))
                    {
                        // Hanger: hook and shoulders.
                        k.Torus(V(0f, ry + 0.02f, 0f), 0.014f, 0.0025f, Metal(Pal.Steel), Upright, 270f, 8, 3);
                        k.Rod(V(0f, ry - 0.005f, 0f), V(0f, ry - 0.03f, 0f), 0.0025f, Metal(Pal.Steel), 4);
                        k.Pill(V(-0.2f, ry - 0.06f, 0f), V(0f, ry - 0.03f, 0f), 0.004f, Wood(Pal.Honey), 4);
                        k.Pill(V(0.2f, ry - 0.06f, 0f), V(0f, ry - 0.03f, 0f), 0.004f, Wood(Pal.Honey), 4);
                        float top = ry - 0.04f;
                        if (kind == 0 || kind == 1)
                        {
                            // Shirt or blouse with sleeves.
                            float len = kind == 0 ? 0.62f : 0.5f;
                            using (k.At(V(0f, 0f, 0f), 90f))
                            {
                                k.Cloth(V(0f, top, 0f), 0.38f, len, Fabric(col), 3, 0.025f, 0.08f);
                                for (int s = -1; s <= 1; s += 2)
                                    k.RBoxAt(V(0f, top - 0.08f, s * 0.2f), 0.02f, 0.2f, 0.09f, 0.008f, Fabric(col), 1, Rot(s * 22f, 0f, 0f));
                                k.BoxAt(V(0f, top - 0.012f, 0f), 0.02f, 0.022f, 0.1f, Fabric(Pal.Shade(col, 0.8f)));
                            }
                        }
                        else if (kind == 2)
                        {
                            // Dress with a flared skirt.
                            using (k.At(V(0f, 0f, 0f), 90f))
                            {
                                k.Cloth(V(0f, top, 0f), 0.34f, 1.0f, Fabric(col), 4, 0.04f, 0.0f);
                                k.BoxAt(V(0f, top - 0.38f, 0.0f), 0.018f, 0.04f, 0.28f, Fabric(Pal.Shade(col, 0.7f)));
                            }
                        }
                        else if (kind == 3)
                        {
                            // Jacket, thicker.
                            using (k.At(V(0f, 0f, 0f), 90f))
                            {
                                k.Cloth(V(0f, top, 0f), 0.44f, 0.7f, Fabric(Pal.Shade(col, 0.82f)), 3, 0.04f, 0.0f);
                                for (int s = -1; s <= 1; s += 2)
                                    k.RBoxAt(V(0f, top - 0.2f, s * 0.24f), 0.045f, 0.4f, 0.1f, 0.014f, Fabric(Pal.Shade(col, 0.82f)));
                                k.BoxAt(V(0f, top - 0.04f, 0f), 0.04f, 0.04f, 0.18f, Fabric(Pal.Shade(col, 0.65f)));
                            }
                        }
                        else
                        {
                            // Trousers folded over the bar.
                            using (k.At(V(0f, 0f, 0f), 90f))
                                for (int s = -1; s <= 1; s += 2)
                                    k.Cloth(V(0f, top + 0.02f, s * 0.09f), 0.016f, 0.7f, Fabric(Pal.Shade(Pal.Blue, k.Range(salt + 6, 0.5f, 0.9f))), 1, 0.02f, 0f, Yaw(90f));
                        }
                    }
                }
                // Bottom shelf with folded stacks and shoes.
                k.RBox(V(0f, 0.24f, 0.0f), X - 0.24f, 0.015f, 0.4f, 0.01f, Wood(Pal.Pine));
                int stacks = Mathf.Max(2, Mathf.RoundToInt((X - 0.4f) / 0.4f));
                for (int i = 0; i < stacks; i++)
                {
                    float x = -hx + 0.28f + i * (hx * 2f - 0.56f) / Mathf.Max(1, stacks - 1);
                    int h = 2 + k.Int(720 + i, 3);
                    for (int j = 0; j < h; j++) k.RBox(V(x, 0.255f + j * 0.04f, 0f), 0.3f, 0.04f, 0.26f, 0.014f, Fabric(k.Pick(Pal.Fabrics, 730 + i * 5 + j)), 1, Yaw(k.Range(740 + i * 5 + j, -5f, 5f)));
                }
                for (int i = 0; i < 2; i++)
                {
                    using (k.At(V(hx - 0.2f - i * 0.12f, 0.255f, 0.0f), 80f + i * 10f))
                    {
                        k.RBox(V(0f, 0.0f, 0f), 0.09f, 0.07f, 0.24f, 0.03f, Fabric(i == 0 ? Pal.Red : Pal.Black));
                        k.Box(V(0f, 0f, 0f), 0.095f, 0.012f, 0.25f, Plastic(Pal.White));
                    }
                }
                // Sale tag on the rail.
                k.BoxAt(V(hx - 0.1f, ry - 0.14f, 0f), 0.09f, 0.14f, 0.004f, Paper(Pal.Yellow), Yaw(90f) * Roll(6f));
                k.Rod(V(hx - 0.1f, ry - 0.07f, 0f), V(hx - 0.1f, ry - 0.0f, 0f), 0.002f, Paper(Pal.Black), 3);
            }
        }

        // ------------------------------------------------------------------ cinema, lockers

        static void CinemaSeat(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                int n = Mathf.Max(1, Mathf.RoundToInt(c.L));
                float cell = c.L / n, sw = Mathf.Min(cell - 0.12f, 0.5f);
                Color velvet = k.Pick(new[] { Hex("#8A2F3A"), Hex("#7A2E2E"), Hex("#2E3D5E"), Hex("#5E2E5E") }, 1);
                Material pad = Fabric(velvet), padD = Fabric(Pal.Shade(velvet, 0.78f)), iron = Metal(Pal.Black), arm = Plastic(Pal.Shade(velvet, 0.6f)), chrome = Metal(Pal.Chrome);
                float zc = 0.0f;
                for (int i = 0; i < n; i++)
                {
                    float x = (i - (n - 1) * 0.5f) * cell;
                    // Floor pedestal and rear support.
                    k.Cyl(V(x, 0f, zc + 0.16f), 0.1f, 0.03f, iron, 10);
                    k.Slab(V(x, 0.03f, zc + 0.16f), 0.1f, 0.4f, 0.07f, 0.02f, 0.008f, iron);
                    k.Box(V(x, 0.0f, zc - 0.2f), 0.5f, 0.0f + 0.03f, 0.05f, iron);
                    k.Rod(V(x, 0.03f, zc - 0.2f), V(x, 0.3f, zc + 0.14f), 0.02f, iron, 6);
                    // Seat (down), back, headrest.
                    k.RBox(V(x, 0.38f, zc), sw, 0.05f, 0.46f, 0.02f, padD, 1, Pitch(-4f));
                    k.Cushion(V(x, 0.42f, zc - 0.02f), sw - 0.02f, 0.1f, 0.44f, pad, 0.5f, 0.3f, Pitch(-4f), 12, 5);
                    using (k.At(V(x, 0.45f, zc + 0.24f), Pitch(-9f)))
                    {
                        k.RBoxAt(V(0f, 0.3f, 0.0f), sw - 0.02f, 0.62f, 0.07f, 0.03f, padD, 2);
                        k.CushionAt(V(0f, 0.3f, -0.045f), sw - 0.06f, 0.56f, 0.08f, pad, 0.5f, 0.25f, default, 12, 6);
                        k.Cushion(V(0f, 0.55f, -0.065f), sw * 0.6f, 0.2f, 0.06f, padD, 0.6f, 0.3f, default, 10, 4);
                    }
                    k.BoxAt(V(x, 0.65f, zc + 0.18f - 0.083f), 0.07f, 0.035f, 0.003f, Metal(Pal.Brass));
                    // Armrests between seats and at the ends, with cup holders.
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float ax = x + s * (sw * 0.5f + 0.03f);
                        if (i > 0 || s > 0 || n == 1 || true)
                        {
                            k.RBox(V(ax, 0.58f, zc + 0.02f), 0.06f, 0.05f, 0.44f, 0.02f, arm);
                            k.Box(V(ax, 0.3f, zc + 0.2f), 0.04f, 0.28f, 0.04f, iron);
                            k.Box(V(ax, 0.3f, zc - 0.14f), 0.04f, 0.28f, 0.04f, iron);
                        }
                    }
                    if (i % 2 == 0)
                    {
                        float ax = x + sw * 0.5f + 0.03f;
                        k.Cyl(V(ax, 0.585f, zc - 0.14f), 0.034f, 0.002f, Plastic(Pal.Black), 10);
                        k.Torus(V(ax, 0.6f, zc - 0.14f), 0.036f, 0.004f, Metal(Pal.Steel), default, 360f, 10, 3);
                    }
                }
                // A soda cup and a striped popcorn bucket.
                float cx = (0 - (n - 1) * 0.5f) * cell + sw * 0.5f + 0.03f;
                k.Lathe(V(cx, 0.585f, zc - 0.14f), Prof(0f, 0f, 0.03f, 0f, 0.04f, 0.17f, 0.0f, 0.17f), Paper(Pal.Red), 10);
                k.Cyl(V(cx, 0.755f, zc - 0.14f), 0.042f, 0.012f, Plastic(Pal.White), 10);
                k.Rod(V(cx, 0.76f, zc - 0.14f), V(cx + 0.015f, 0.88f, zc - 0.13f), 0.004f, Plastic(Pal.Yellow), 4);
                float bx = n > 1 ? (1 - (n - 1) * 0.5f) * cell : 0f;
                Vector3 bp = V(bx, 0.47f, zc - 0.05f);
                k.Lathe(bp, Prof(0f, 0f, 0.06f, 0f, 0.1f, 0.2f, 0.0f, 0.2f), Paper(Pal.Red), 12);
                for (int i = 0; i < 6; i++)
                {
                    float a = i * 60f * Mathf.Deg2Rad;
                    k.BoxAt(bp + V(Mathf.Cos(a) * 0.082f, 0.1f, Mathf.Sin(a) * 0.082f), 0.04f, 0.2f, 0.004f, Paper(Pal.Paper), Yaw(-i * 60f + 90f) * Roll(0f));
                }
                for (int i = 0; i < 9; i++)
                    k.Ball(bp + V(Mathf.Cos(i * 2.4f) * 0.05f * Mathf.Sqrt(i / 9f + 0.2f), 0.2f + (i % 3) * 0.015f, Mathf.Sin(i * 2.4f) * 0.05f * Mathf.Sqrt(i / 9f + 0.2f)), 0.04f, Food(i % 3 == 0 ? Pal.Warm : Pal.Paper), 6, 4);
            }
        }

        static void CinemaScreen(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, zb = c.S * 0.5f - Margin - 0.04f;
                float sw = Mathf.Max(0.6f, X - 0.2f - Mathf.Min(0.9f, X * 0.28f)), sh = Mathf.Min(sw * 0.45f, 2.1f), sy = 0.42f;
                Material black = Plastic(Pal.Black), curtain = Fabric(k.Pick(new[] { Hex("#8A2F3A"), Hex("#2E3D5E"), Hex("#5E2E5E") }, 1)), curtainD = Fabric(Pal.Shade(Hex("#8A2F3A"), 0.8f)), trim = Metal(Pal.Brass);
                // Low platform, frame and screen.
                k.Slab(V(0f, 0f, zb - 0.28f), X, 0.1f, 0.62f, 0.03f, 0.01f, Plastic(Pal.Iron));
                k.BoxAt(V(0f, 0.05f, zb - 0.28f - 0.31f), X - 0.1f, 0.012f, 0.004f, Glow(Pal.Warm));
                k.Slab(V(0f, 0.1f, zb - 0.16f), X - 0.2f, 0.02f, 0.46f, 0.02f, 0.006f, Wood(Pal.Shade(Pal.Walnut, 0.6f)));
                float cy = sy + sh * 0.5f;
                k.Panel(V(0f, cy, zb), sw + 0.16f, sh + 0.16f, 0.06f, 0.03f, 0.01f, black, 2);
                k.BoxAt(V(0f, cy, zb - 0.0615f), sw, sh, 0.004f, Glow(Pal.Paper));
                // Projected picture (varies with the seed).
                int pic = k.Int(1, 3);
                float z = zb - 0.0645f;
                if (pic == 0)
                {
                    k.BoxAt(V(0f, cy + sh * 0.22f, z), sw, sh * 0.56f, 0.002f, Glow(Hex("#F2A65A")));
                    k.BoxAt(V(0f, cy + sh * 0.42f, z - 0.001f), sw, sh * 0.16f, 0.002f, Glow(Hex("#C56B7A")));
                    k.Cyl(V(sw * 0.15f, cy + sh * 0.0f, z - 0.002f), sh * 0.11f, 0.002f, Glow(Pal.Yellow), 14, -1f, ToFront);
                    k.BoxAt(V(0f, cy - sh * 0.3f, z - 0.003f), sw, sh * 0.4f, 0.002f, Glow(Hex("#3E4F6E")));
                    k.BoxAt(V(-sw * 0.25f, cy - sh * 0.2f, z - 0.004f), sw * 0.5f, sh * 0.2f, 0.002f, Glow(Hex("#2E3A52")), Roll(6f));
                }
                else if (pic == 1)
                {
                    k.BoxAt(V(0f, cy, z), sw, sh, 0.002f, Glow(Hex("#10162B")));
                    for (int i = 0; i < 14; i++) k.BoxAt(V(k.Range(800 + i, -sw * 0.45f, sw * 0.45f), cy + k.Range(820 + i, -sh * 0.4f, sh * 0.42f), z - 0.002f), 0.025f, 0.025f, 0.002f, Glow(Pal.Paper));
                    k.Cyl(V(-sw * 0.18f, cy + sh * 0.0f, z - 0.002f), sh * 0.22f, 0.002f, Glow(Pal.Teal), 16, -1f, ToFront);
                    k.Cyl(V(-sw * 0.18f + sh * 0.05f, cy + sh * 0.02f, z - 0.003f), sh * 0.12f, 0.002f, Glow(Pal.Blue), 12, -1f, ToFront);
                    k.Torus(V(-sw * 0.18f, cy, z - 0.004f), sh * 0.32f, 0.01f, Glow(Pal.Mix(Pal.Orange, Pal.White, 0.3f)), ToFront * Roll(0f), 360f, 20, 3);
                    k.Cyl(V(sw * 0.25f, cy - sh * 0.15f, z - 0.003f), sh * 0.07f, 0.002f, Glow(Pal.Orange), 10, -1f, ToFront);
                }
                else
                {
                    k.BoxAt(V(0f, cy, z), sw, sh, 0.002f, Glow(Hex("#1F2433")));
                    k.BoxAt(V(0f, cy + sh * 0.1f, z - 0.002f), sw * 0.6f, sh * 0.3f, 0.002f, Glow(Pal.Yellow));
                    k.BoxAt(V(0f, cy - sh * 0.2f, z - 0.002f), sw * 0.45f, sh * 0.08f, 0.002f, Glow(Pal.Paper));
                    k.Text("NOW SHOWING", V(0f, cy + sh * 0.1f, z - 0.005f), sh * 0.1f, Pal.Black);
                }
                // Curtains at both sides and a swag valance.
                float cw = Mathf.Min(0.9f, (X - sw) * 0.5f - 0.04f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float cx = s * (X * 0.5f - cw * 0.5f - 0.02f);
                    k.Cloth(V(cx - cw * 0.2f, sy + sh + 0.35f, zb - 0.04f), cw * 0.6f, sh + 0.35f, curtain, 4, 0.06f, s * 0.12f);
                    k.Cloth(V(cx + cw * 0.2f, sy + sh + 0.35f, zb - 0.07f), cw * 0.6f, sh + 0.35f, curtainD, 4, 0.06f, s * 0.12f);
                    k.Cloth(V(cx, sy + sh + 0.35f, zb - 0.12f), cw * 0.5f, 0.8f, curtain, 3, 0.05f, 0.5f * s);
                }
                float vy = sy + sh + 0.3f;
                k.Pill(V(-X * 0.5f + 0.04f, vy + 0.3f, zb - 0.04f), V(X * 0.5f - 0.04f, vy + 0.3f, zb - 0.04f), 0.03f, trim, 8);
                int swags = Mathf.Max(3, Mathf.RoundToInt(X / 0.5f));
                for (int i = 0; i < swags; i++)
                {
                    float x = -X * 0.5f + 0.04f + (i + 0.5f) * (X - 0.08f) / swags;
                    k.Ball(V(x, vy + 0.18f, zb - 0.07f), (X - 0.08f) / swags + 0.04f, 0.3f, 0.12f, i % 2 == 0 ? curtain : curtainD, 10, 6);
                    k.Ball(V(x + (X - 0.08f) / swags * 0.5f, vy + 0.18f, zb - 0.1f), 0.05f, 0.05f, 0.05f, trim, 5, 3);
                }
                // Speakers on the platform and a row of red lamps.
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * (X * 0.5f - 0.2f);
                    k.RBox(V(x, 0.12f, zb - 0.14f), 0.22f, 0.5f, 0.2f, 0.02f, black, 1);
                    k.Cyl(V(x, 0.3f, zb - 0.14f - 0.1f), 0.08f, 0.008f, Plastic(Pal.Iron), 10, -1f, ToFront);
                    k.Cyl(V(x, 0.5f, zb - 0.14f - 0.1f), 0.04f, 0.008f, Plastic(Pal.Iron), 8, -1f, ToFront);
                }
            }
        }

        static void Locker(Kit k, Ctx c)
        {
            using (LongFrame(k, c))
            {
                float X = c.L - Margin * 2f, D = Mathf.Min(c.S - Margin * 2f, 0.5f), H = 1.85f;
                float zc = c.S * 0.5f - Margin - D * 0.5f, zf = zc - D * 0.5f;
                int n = Mathf.Max(2, Mathf.RoundToInt(X / 0.33f));
                float lw = X / n;
                Color[] cols = { Hex("#3E6FA8"), Hex("#5E9E6B"), Hex("#C8553D"), Hex("#8A93A0"), Hex("#E0B24A") };
                Color lc = k.Pick(cols, 1);
                Material body = Metal(lc), bodyD = Metal(Pal.Shade(lc, 0.75f)), vent = Metal(Pal.Shade(lc, 0.35f)), steel = Metal(Pal.Steel), dark = Plastic(Pal.Black);
                int open = k.Chance(2, 0.7f) ? k.Int(3, n) : -1;
                k.Box(V(0f, 0f, zc), X - 0.02f, 0.1f, D - 0.04f, bodyD);
                for (int i = 0; i < n; i++)
                {
                    float x = -X * 0.5f + (i + 0.5f) * lw;
                    // Carcass: back, sides, top and a dark interior.
                    k.Box(V(x, 0.1f, zc + D * 0.5f - 0.01f), lw - 0.004f, H - 0.1f, 0.012f, bodyD);
                    k.Box(V(x - lw * 0.5f + 0.008f, 0.1f, zc), 0.016f, H - 0.1f, D, body);
                    if (i == n - 1) k.Box(V(x + lw * 0.5f - 0.008f, 0.1f, zc), 0.016f, H - 0.1f, D, body);
                    k.Box(V(x, 0.1f, zc), lw - 0.016f, 0.012f, D - 0.01f, bodyD);
                    k.Box(V(x, H - 0.0f - 0.012f, zc), lw - 0.016f, 0.012f, D - 0.01f, bodyD);
                    k.Box(V(x, 0.1f + 0.012f, zc), lw - 0.04f, H - 0.12f - 0.012f, D - 0.04f, Plastic(Pal.Mix(lc, Pal.Black, 0.82f)));
                    k.Box(V(x, 1.4f, zc + 0.02f), lw - 0.05f, 0.012f, D - 0.06f, steel);
                    if (i == open)
                    {
                        // Contents of the open locker: hanging jacket, bag on the shelf, shoes.
                        k.Rod(V(x - lw * 0.4f, 1.7f, zc + 0.02f), V(x + lw * 0.4f, 1.7f, zc + 0.02f), 0.006f, steel, 4);
                        k.Cloth(V(x, 1.68f, zc + 0.02f), lw * 0.62f, 0.6f, Fabric(k.Pick(Pal.Accents, 5)), 3, 0.04f, 0.1f, Yaw(70f));
                        k.RBox(V(x, 1.412f, zc + 0.02f), lw - 0.1f, 0.2f, D - 0.14f, 0.05f, Fabric(Pal.Iron), 2);
                        k.Torus(V(x, 1.62f, zc + 0.04f), 0.06f, 0.008f, Fabric(Pal.Shade(Pal.Iron, 0.7f)), default, 180f, 8, 3);
                        for (int s = 0; s < 2; s++) k.RBox(V(x - 0.06f + s * 0.12f, 0.112f, zc - 0.02f), 0.08f, 0.07f, 0.22f, 0.03f, Fabric(s == 0 ? Pal.White : Pal.Red), 1, Yaw(s * 12f));
                        // Door swung open about its left hinge.
                        using (k.At(V(x - lw * 0.5f + 0.01f, 0f, zf - 0.004f), Yaw(-105f)))
                        {
                            k.Panel(V(lw * 0.5f - 0.01f, 0.97f, 0f), lw - 0.012f, H - 0.14f, 0.018f, 0.01f, 0.004f, body, 2);
                            for (int v = 0; v < 3; v++) k.BoxAt(V(lw * 0.5f - 0.01f, 1.6f + v * 0.03f, -0.0195f), lw * 0.5f, 0.012f, 0.004f, vent);
                        }
                        continue;
                    }
                    // Door with louvres, latch, number plate.
                    k.Panel(V(x, 0.97f, zf), lw - 0.012f, H - 0.14f, 0.018f, 0.01f, 0.004f, body, 2);
                    for (int v = 0; v < 3; v++)
                    {
                        k.BoxAt(V(x, 1.7f + v * 0.03f, zf - 0.0195f), lw * 0.5f, 0.012f, 0.004f, vent);
                        k.BoxAt(V(x, 0.28f + v * 0.03f, zf - 0.0195f), lw * 0.5f, 0.012f, 0.004f, vent);
                    }
                    k.RBoxAt(V(x, 1.0f, zf - 0.024f), 0.05f, 0.1f, 0.012f, 0.008f, steel);
                    k.BoxAt(V(x, 0.99f, zf - 0.032f), 0.014f, 0.04f, 0.004f, dark);
                    k.BoxAt(V(x, 1.25f, zf - 0.021f), 0.07f, 0.04f, 0.003f, Paper(Pal.White));
                    k.Text((i + 1 + k.Int(4, 40) * 3).ToString(), V(x, 1.25f, zf - 0.0235f), 0.03f, Pal.Black);
                }
                // Sloped top.
                k.PolyX(V(-X * 0.5f, H, zc - D * 0.5f), new[] { new Vector2(0f, 0f), new Vector2(D, 0f), new Vector2(D, 0.1f), new Vector2(0f, 0.03f) }, X, 0.004f, bodyD);
                // Bench in front when there is room: wooden slats on steel ends.
                if (c.S > 0.8f)
                {
                    float bz = zf - 0.0f - 0.0f;
                    float bd = Mathf.Min(0.3f, c.S - D - Margin * 2f - 0.02f);
                    if (bd > 0.18f)
                    {
                        float bzc = -c.S * 0.5f + Margin + bd * 0.5f, bx = X - 0.2f;
                        for (int i = 0; i < 3; i++) k.RBox(V(0f, 0.41f, bzc - bd * 0.5f + (i + 0.5f) * bd / 3f), bx, 0.03f, bd / 3f - 0.01f, 0.01f, Wood(Pal.Honey));
                        for (int s = -1; s <= 1; s += 2)
                        {
                            k.Box(V(s * (bx * 0.5f - 0.06f), 0f, bzc), 0.04f, 0.41f, bd - 0.04f, steel);
                            k.Box(V(s * (bx * 0.5f - 0.06f), 0f, bzc), 0.04f, 0.02f, bd, steel);
                        }
                        // A gym bag and sneakers on the bench.
                        k.RBox(V(-bx * 0.3f, 0.44f, bzc), 0.5f, 0.2f, 0.24f, 0.07f, Fabric(Pal.Blue), 2);
                        k.Pill(V(-bx * 0.3f - 0.14f, 0.66f, bzc), V(-bx * 0.3f + 0.14f, 0.66f, bzc), 0.014f, Fabric(Pal.Shade(Pal.Blue, 0.7f)), 5);
                        k.Torus(V(-bx * 0.3f, 0.64f, bzc), 0.12f, 0.008f, Fabric(Pal.Shade(Pal.Blue, 0.7f)), Upright, 180f, 8, 3);
                        k.Cushion(V(bx * 0.3f, 0.44f, bzc), 0.28f, 0.04f, 0.2f, Fabric(Pal.Paper), 0.5f, 0.3f, Yaw(6f), 8, 4);
                    }
                }
            }
        }
    }
}
