using UnityEngine;
using static OpwnWorld.Game.Kit;
using static OpwnWorld.Game.Surfaces;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Small reusable pieces shared by the furniture and by the room decoration: chairs, books, plants, tableware,
    /// screens, lamps, handles, products. Everything is added to the current frame of the given <see cref="Kit"/>;
    /// a piece that has a front faces -Z before its yaw is applied.
    /// </summary>
    internal static class Props
    {
        // ------------------------------------------------------------------ seating

        /// <summary>Dining chair standing on <paramref name="pos"/>. Style: 0 curved back, 1 slats, 2 ladder back.</summary>
        public static void Chair(Kit k, Vector3 pos, float yaw, Material wood, Material pad, int style, float scale = 1f)
        {
            using (k.At(pos, yaw))
            {
                float s = scale, sh = 0.43f * s, half = 0.155f * s;
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.Rod(V(sx * half, sh, -half), V(sx * (half + 0.012f), 0f, -half - 0.012f), 0.019f * s, wood, 6, 0.013f * s, false, false);
                    k.Rod(V(sx * half, sh, half), V(sx * (half + 0.012f), 0f, half + 0.02f), 0.019f * s, wood, 6, 0.013f * s, false, false);
                    k.Rod(V(sx * half, sh, half), V(sx * half, 0.86f * s, half + 0.05f * s), 0.017f * s, wood, 6, 0.014f * s, false, true);
                }
                k.Slab(V(0f, sh - 0.015f, 0f), 0.37f * s, 0.035f, 0.37f * s, 0.05f * s, 0.012f, wood, default, 2);
                if (pad != null) k.Cushion(V(0f, sh + 0.018f, -0.005f), 0.32f * s, 0.04f, 0.31f * s, pad, 0.7f, 0.3f, default, 12, 4);
                var lean = Pitch(7f);
                if (style == 0)
                    k.RBoxAt(V(0f, 0.73f * s, half + 0.037f * s), 0.34f * s, 0.2f * s, 0.028f, 0.012f, wood, 1, lean);
                else if (style == 1)
                {
                    k.RBoxAt(V(0f, 0.82f * s, half + 0.046f * s), 0.34f * s, 0.05f, 0.03f, 0.012f, wood, 1, lean);
                    for (int i = -1; i <= 1; i++) k.BoxAt(V(i * 0.085f * s, 0.63f * s, half + 0.026f * s), 0.045f * s, 0.34f * s, 0.014f, wood, lean);
                }
                else
                {
                    k.RBoxAt(V(0f, 0.81f * s, half + 0.045f * s), 0.33f * s, 0.06f, 0.026f, 0.011f, wood, 1, lean);
                    k.RBoxAt(V(0f, 0.66f * s, half + 0.028f * s), 0.32f * s, 0.05f, 0.022f, 0.01f, wood, 1, lean);
                }
            }
        }

        /// <summary>Round stool with splayed legs and a foot ring.</summary>
        public static void Stool(Kit k, Vector3 pos, Material seat, Material legs, float height = 0.45f, float radius = 0.135f)
        {
            using (k.At(pos))
            {
                float h = height, r = radius;
                k.Lathe(V(0f, h - 0.045f, 0f), Prof(0f, 0f, r * 0.9f, 0f, r, 0.014f, r * 0.96f, 0.038f, r * 0.7f, 0.045f, 0f, 0.045f), seat, 12, default, 50f);
                for (int i = 0; i < 4; i++)
                {
                    float a = (i * 90f + 45f) * Mathf.Deg2Rad;
                    Vector3 dir = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    k.Rod(dir * (r * 0.6f) + V(0f, h - 0.04f, 0f), dir * (r * 0.98f), 0.014f, legs, 6, 0.011f, false, false);
                }
                k.Torus(V(0f, h * 0.36f, 0f), r * 0.83f, 0.007f, legs, default, 360f, 12, 4);
            }
        }

        /// <summary>Swivel office chair on a five-star base.</summary>
        public static void OfficeChair(Kit k, Vector3 pos, float yaw, Material fabric, Material frame)
        {
            using (k.At(pos, yaw))
            {
                for (int i = 0; i < 5; i++)
                {
                    float a = (i * 72f + 18f) * Mathf.Deg2Rad;
                    Vector3 dir = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    k.Rod(V(0f, 0.085f, 0f), dir * 0.25f + V(0f, 0.05f, 0f), 0.02f, frame, 5, 0.013f, false, true);
                    k.Ball(dir * 0.25f + V(0f, 0.025f, 0f), 0.05f, Plastic(Pal.Rubber), 6, 4);
                }
                k.Cyl(V(0f, 0.07f, 0f), 0.03f, 0.05f, frame, 8);
                k.Cyl(V(0f, 0.1f, 0f), 0.018f, 0.3f, Metal(Pal.Chrome), 8);
                k.Box(V(0f, 0.39f, 0f), 0.2f, 0.025f, 0.2f, frame);
                k.Cushion(V(0f, 0.41f, 0f), 0.44f, 0.085f, 0.42f, fabric, 0.5f, 0.32f);
                k.Rod(V(0f, 0.41f, 0.17f), V(0f, 0.66f, 0.235f), 0.016f, frame, 6);
                k.CushionAt(V(0f, 0.74f, 0.235f), 0.4f, 0.07f, 0.44f, fabric, 0.55f, 0.36f, Pitch(-82f));
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.Tube(0.011f, frame, 0.04f, V(sx * 0.2f, 0.43f, 0.08f), V(sx * 0.245f, 0.5f, 0.08f), V(sx * 0.245f, 0.6f, 0.06f));
                    k.Slab(V(sx * 0.245f, 0.6f, -0.01f), 0.05f, 0.022f, 0.2f, 0.02f, 0.008f, frame, default, 2);
                }
            }
        }

        // ------------------------------------------------------------------ books and boxes

        /// <summary>
        /// Row of upright books standing on y, from x0 to x1, spines towards -Z with their fronts on
        /// <paramref name="zFront"/>. Sizes and colours vary; some lean, some lie in a stack.
        /// </summary>
        public static void BookRow(Kit k, float x0, float x1, float y, float zFront, float maxHeight, float depth, int salt, float fill = 1f)
        {
            float x = x0;
            int i = 0;
            float end = x0 + (x1 - x0) * Mathf.Clamp01(fill);
            while (x < end - 0.03f && i < 200)
            {
                int s = salt * 131 + i * 17;
                float t = k.Range(s, 0.03f, 0.062f), h = maxHeight * k.Range(s + 1, 0.62f, 1f), d = depth * k.Range(s + 2, 0.78f, 1f);
                var mat = Paper(k.Pick(Pal.Books, s + 3));
                float roll = k.Rnd(s + 4);
                if (roll < 0.07f && x + 0.16f < end)
                {
                    // Small lying stack.
                    int n = 2 + k.Int(s + 5, 3);
                    float yy = y;
                    for (int j = 0; j < n; j++)
                    {
                        float th = k.Range(s + 6 + j, 0.022f, 0.04f), len = k.Range(s + 9 + j, 0.11f, 0.15f);
                        k.OBox(V(x + 0.08f, yy, zFront + d * 0.5f), len, th, d * k.Range(s + 12 + j, 0.85f, 1f), Paper(k.Pick(Pal.Books, s + 20 + j)), Yaw(k.Range(s + 15 + j, -6f, 6f)));
                        yy += th;
                    }
                    x += 0.17f;
                }
                else if (roll < 0.16f && x + t + h * 0.26f < end)
                {
                    // Leaning book.
                    float lean = 15f;
                    k.OBox(V(x + h * Mathf.Sin(lean * Mathf.Deg2Rad) + t * 0.5f, y, zFront + d * 0.5f), t, h, d, mat, Roll(lean));
                    x += t + h * 0.27f;
                }
                else
                {
                    if (x + t > end) break;
                    k.OBox(V(x + t * 0.5f, y, zFront + d * 0.5f), t - 0.003f, h, d, mat);
                    x += t;
                }
                i++;
            }
        }

        /// <summary>Stack of two to four lying books.</summary>
        public static void BookStack(Kit k, Vector3 pos, int salt, float yaw = 0f)
        {
            int n = 2 + k.Int(salt, 3);
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float th = k.Range(salt + 3 + i, 0.022f, 0.038f);
                k.Box(pos + V(0f, y, 0f), k.Range(salt + 7 + i, 0.15f, 0.2f), th, k.Range(salt + 11 + i, 0.11f, 0.14f), Paper(k.Pick(Pal.Books, salt + 15 + i)), Yaw(yaw + k.Range(salt + 19 + i, -12f, 12f)));
                y += th;
            }
        }

        /// <summary>Cardboard or storage box with a lid line and a label.</summary>
        public static void StorageBox(Kit k, Vector3 pos, float sx, float h, float sz, Color color, float yaw = 0f, bool lite = false)
        {
            using (k.At(pos, yaw))
            {
                if (lite)
                {
                    k.OBox(V(0f, 0f, 0f), sx, h * 0.74f, sz, Paper(color));
                    k.OBox(V(0f, h * 0.72f, 0f), sx + 0.012f, h * 0.28f, sz + 0.012f, Paper(Pal.Shade(color, 0.9f)));
                }
                else
                {
                    k.RBox(V(0f, 0f, 0f), sx, h, sz, 0.012f, Paper(color));
                    k.RBox(V(0f, h * 0.72f, 0f), sx + 0.012f, h * 0.3f, sz + 0.012f, 0.012f, Paper(Pal.Shade(color, 0.9f)));
                }
                k.BoxAt(V(0f, h * 0.38f, -sz * 0.5f - 0.002f), sx * 0.4f, h * 0.24f, 0.004f, Paper(Pal.Paper));
            }
        }

        // ------------------------------------------------------------------ plants

        static Vector2[] PotProfile(float r, float h, int style)
        {
            if (style == 1) return Prof(0f, 0f, r * 0.55f, 0f, r * 0.98f, h * 0.3f, r, h * 0.7f, r * 0.86f, h, r * 0.76f, h, r * 0.74f, h - 0.012f, 0f, h - 0.012f);
            if (style == 2) return Prof(0f, 0f, r * 0.9f, 0f, r * 0.9f, h, r * 0.8f, h, r * 0.78f, h - 0.012f, 0f, h - 0.012f);
            return Prof(0f, 0f, r * 0.7f, 0f, r * 0.96f, h * 0.84f, r * 1.06f, h * 0.86f, r * 1.06f, h, r * 0.92f, h, r * 0.9f, h - 0.012f, 0f, h - 0.012f);
        }

        /// <summary>
        /// Potted plant standing on <paramref name="pos"/>. <paramref name="height"/> is the total height.
        /// Style: 0 leafy rosette, 1 snake plant, 2 little tree, 3 cactus, 4 big round leaves, -1 picks from the seed.
        /// </summary>
        public static void Plant(Kit k, Vector3 pos, float height, int style, int salt, float potScale = 1f)
        {
            if (style < 0) style = k.Int(salt + 1, 5);
            using (k.At(pos, k.Range(salt + 2, 0f, 360f)))
            {
                float potH = Mathf.Clamp(height * 0.28f, 0.07f, 0.34f) * potScale, potR = Mathf.Clamp(height * 0.17f, 0.045f, 0.2f) * potScale;
                int potStyle = k.Int(salt + 3, 3);
                Color potColor = k.Pick(Pal.Pots, salt + 4);
                var pot = Ceramic(potColor);
                int sides = height > 0.5f ? 12 : 9;
                if (height > 0.45f) k.Cyl(V(0f, 0f, 0f), potR * 0.95f, 0.012f, Ceramic(Pal.Shade(potColor, 0.88f)), sides);
                k.Lathe(V(0f, height > 0.45f ? 0.012f : 0f, 0f), PotProfile(potR, potH, potStyle), pot, sides, default, 40f);
                float top = potH + (height > 0.45f ? 0.012f : 0f);
                k.Cyl(V(0f, top - 0.02f, 0f), potR * (potStyle == 0 ? 0.9f : 0.76f), 0.01f, Ceramic(Pal.Soil), sides);
                Color g1 = k.Pick(Pal.Leaves, salt + 5), g2 = k.Pick(Pal.Leaves, salt + 6);
                Material l1 = Leaf(g1), l2 = Leaf(g2);
                float grow = height - top;
                var basePos = V(0f, top - 0.012f, 0f);
                if (style == 0)
                {
                    int n = height > 0.5f ? 11 : 8;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 137.5f, up = Mathf.Lerp(78f, 28f, i / (float)(n - 1));
                        float len = grow * Mathf.Lerp(0.95f, 0.7f, i / (float)(n - 1)) / Mathf.Max(0.45f, Mathf.Sin(up * Mathf.Deg2Rad));
                        len = Mathf.Min(len, grow * 1.15f);
                        k.Leaf(basePos, len, len * 0.3f, i % 2 == 0 ? l1 : l2, Rot(-up, a, 0f), 0.22f, 0.3f);
                    }
                }
                else if (style == 1)
                {
                    int n = 7;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * 137.5f, len = grow * k.Range(salt + 20 + i, 0.6f, 1f);
                        Vector3 off = V(Mathf.Cos(a * Mathf.Deg2Rad), 0f, Mathf.Sin(a * Mathf.Deg2Rad)) * potR * 0.3f;
                        k.Leaf(basePos + off, len, Mathf.Max(0.035f, potR * 0.55f), i % 2 == 0 ? l1 : l2, Rot(-k.Range(salt + 30 + i, 74f, 88f), a, 0f), 0.04f, 0.18f);
                    }
                }
                else if (style == 2)
                {
                    float trunk = grow * 0.5f;
                    k.Rod(basePos, basePos + V(0.01f, trunk, 0f), potR * 0.14f, Wood(Pal.Dark), 6, potR * 0.1f, false, false);
                    float cr = grow * 0.34f;
                    Vector3 c = basePos + V(0f, trunk + cr * 0.55f, 0f);
                    k.Ball(c, cr * 2f, cr * 1.7f, cr * 2f, l1, 10, 6);
                    k.Ball(c + V(cr * 0.55f, cr * 0.45f, cr * 0.2f), cr * 1.25f, cr * 1.1f, cr * 1.25f, l2, 8, 5);
                    k.Ball(c + V(-cr * 0.5f, cr * 0.3f, -cr * 0.35f), cr * 1.2f, cr * 1.05f, cr * 1.2f, l2, 8, 5);
                    k.Ball(c + V(-cr * 0.1f, cr * 0.75f, cr * 0.3f), cr * 1.1f, cr, cr * 1.1f, l1, 8, 5);
                }
                else if (style == 3)
                {
                    float br = Mathf.Min(potR * 0.5f, grow * 0.22f);
                    k.Capsule(basePos, br, grow, l1, 10);
                    Vector3 e1 = basePos + V(br * 2.2f, grow * 0.42f, 0f), e2 = basePos + V(-br * 2f, grow * 0.3f, 0f);
                    k.Pill(basePos + V(0f, grow * 0.38f, 0f), e1, br * 0.62f, l1);
                    k.Pill(e1, e1 + V(0f, grow * 0.3f, 0f), br * 0.62f, l1);
                    k.Pill(basePos + V(0f, grow * 0.26f, 0f), e2, br * 0.55f, l2);
                    k.Pill(e2, e2 + V(0f, grow * 0.22f, 0f), br * 0.55f, l2);
                    k.Ball(basePos + V(0f, grow + br * 0.2f, 0f), br * 0.9f, Leaf(Pal.Pink), 6, 4);
                }
                else
                {
                    int n = 6;
                    for (int i = 0; i < n; i++)
                    {
                        float a = (i * 137.5f + 20f) * Mathf.Deg2Rad, reach = potR * k.Range(salt + 40 + i, 1.1f, 1.9f), hh = grow * k.Range(salt + 50 + i, 0.45f, 0.82f);
                        Vector3 tip = basePos + V(Mathf.Cos(a) * reach, hh, Mathf.Sin(a) * reach);
                        k.Rod(basePos, tip, 0.008f, l2, 5, 0.006f, false, false);
                        float len = grow * 0.42f;
                        float yawDeg = 90f - a * Mathf.Rad2Deg;
                        k.Leaf(tip - V(Mathf.Cos(a), 0f, Mathf.Sin(a)) * len * 0.25f, len, len * 0.85f, i % 2 == 0 ? l1 : l2, Rot(-18f, yawDeg, 0f), 0.12f, 0.18f);
                    }
                }
            }
        }

        /// <summary>Vase with a few flowers.</summary>
        public static void Vase(Kit k, Vector3 pos, float height, int salt)
        {
            using (k.At(pos))
            {
                float h = height * 0.5f, r = height * 0.13f;
                var vase = Ceramic(k.Pick(Pal.Pots, salt));
                k.Lathe(V(0f, 0f, 0f), Prof(0f, 0f, r * 0.7f, 0f, r, h * 0.35f, r * 0.5f, h * 0.8f, r * 0.62f, h, r * 0.45f, h, 0f, h - 0.01f), vase, 10);
                Color petal = k.Pick(Pal.Accents, salt + 1);
                for (int i = 0; i < 3; i++)
                {
                    float a = (i * 120f + k.Range(salt + 2, 0f, 90f)) * Mathf.Deg2Rad;
                    Vector3 tip = V(Mathf.Cos(a) * height * 0.16f, height * k.Range(salt + 3 + i, 0.82f, 1f), Mathf.Sin(a) * height * 0.16f);
                    k.Rod(V(0f, h - 0.01f, 0f), tip, 0.004f, Leaf(Pal.Leaves[2]), 4, -1f, false, false);
                    k.Ball(tip, height * 0.16f, height * 0.12f, height * 0.16f, Leaf(i == 1 ? Pal.Yellow : petal), 8, 5);
                    k.Ball(tip + V(0f, height * 0.03f, 0f), height * 0.06f, Leaf(Pal.Honey), 6, 4);
                }
            }
        }

        // ------------------------------------------------------------------ tableware and food

        public static void Plate(Kit k, Vector3 pos, float r, Material m)
        {
            k.Lathe(pos, Prof(0f, 0f, r * 0.55f, 0f, r, 0.013f, r, 0.019f, r * 0.6f, 0.008f, 0f, 0.008f), m, 10, default, 50f);
        }

        public static void Bowl(Kit k, Vector3 pos, float r, Material m)
        {
            k.Lathe(pos, Prof(0f, 0f, r * 0.42f, 0f, r * 0.85f, r * 0.3f, r, r * 0.6f, r * 0.92f, r * 0.6f, r * 0.74f, r * 0.28f, r * 0.34f, 0.014f, 0f, 0.014f), m, 12, default, 50f);
        }

        /// <summary>Bowl heaped with fruit.</summary>
        public static void FruitBowl(Kit k, Vector3 pos, float r, int salt)
        {
            Bowl(k, pos, r, Ceramic(k.Pick(Pal.Pots, salt)));
            float fr = r * 0.62f;
            for (int i = 0; i < 4; i++)
            {
                float a = (i * 90f + 30f) * Mathf.Deg2Rad;
                Vector3 p = pos + (i == 3 ? V(0f, r * 0.62f, 0f) : V(Mathf.Cos(a) * r * 0.42f, r * 0.42f, Mathf.Sin(a) * r * 0.42f));
                k.Ball(p, fr, fr * 0.94f, fr, Food(Pal.Fruits[(salt + i) % 4]), 8, 5);
            }
        }

        /// <summary>Mug with a handle (towards +X before yaw).</summary>
        public static void Mug(Kit k, Vector3 pos, Material m, float yaw = 0f, float scale = 1f)
        {
            using (k.At(pos, yaw))
            {
                float r = 0.036f * scale, h = 0.085f * scale;
                k.Lathe(V(0f, 0f, 0f), Prof(0f, 0f, r * 0.9f, 0f, r, h, r * 0.86f, h, r * 0.8f, 0.012f, 0f, 0.012f), m, 8, default, 50f);
                k.Torus(V(r, h * 0.52f, 0f), h * 0.27f, 0.006f * scale, m, Quaternion.Euler(0f, 0f, -90f) * ToFront, 180f, 5, 4);
            }
        }

        /// <summary>Place setting: plate, cutlery and a glass. The diner sits towards -Z of the yaw.</summary>
        public static void PlaceSetting(Kit k, Vector3 pos, float yaw, Material plate, Material glass)
        {
            using (k.At(pos, yaw))
            {
                Plate(k, V(0f, 0f, 0f), 0.1f, plate);
                var steel = Metal(Pal.Chrome);
                k.Box(V(-0.125f, 0f, 0f), 0.012f, 0.004f, 0.13f, steel);
                k.Box(V(0.125f, 0f, 0f), 0.012f, 0.004f, 0.13f, steel);
                k.Cyl(V(0.1f, 0f, 0.11f), 0.024f, 0.07f, glass, 8, 0.028f);
            }
        }

        public static void Bottle(Kit k, Vector3 pos, float r, float h, Material body, Material cap, int sides = 8)
        {
            k.Lathe(pos, Prof(0f, 0f, r, 0f, r, h * 0.56f, r * 0.4f, h * 0.78f, r * 0.4f, h * 0.92f), body, sides, default, 30f);
            k.Cyl(pos + V(0f, h * 0.92f, 0f), r * 0.46f, h * 0.08f, cap, sides);
        }

        public static void Can(Kit k, Vector3 pos, float r, float h, Material body, Material lid, int sides = 8)
        {
            k.Cyl(pos, r, h - 0.006f, body, sides);
            k.Cyl(pos + V(0f, h - 0.006f, 0f), r * 0.9f, 0.006f, lid, sides);
        }

        public static void Jar(Kit k, Vector3 pos, float r, float h, Material body, Material lid, int sides = 10)
        {
            k.Lathe(pos, Prof(0f, 0f, r * 0.9f, 0f, r, h * 0.12f, r, h * 0.7f, r * 0.74f, h * 0.84f, r * 0.74f, h * 0.88f), body, sides, default, 40f);
            k.Cyl(pos + V(0f, h * 0.86f, 0f), r * 0.8f, h * 0.1f, lid, sides);
            k.Ball(pos + V(0f, h * 0.99f, 0f), r * 0.42f, lid, 6, 4);
        }

        /// <summary>Soft pack standing up (chips, flour, rice).</summary>
        public static void Bag(Kit k, Vector3 pos, float w, float h, float d, Material m, Material band)
        {
            k.CushionAt(pos + V(0f, h * 0.5f, 0f), w, d, h, m, 0.8f, 0.35f, ToFront, 8, 4);
            if (band != null) k.BoxAt(pos + V(0f, h * 0.55f, -d * 0.5f + 0.004f), w * 0.6f, h * 0.22f, 0.006f, band);
        }

        /// <summary>Cooking pot with two handles and a lid.</summary>
        public static void Pot(Kit k, Vector3 pos, float r, float h, Material body, Material knob, bool lid = true)
        {
            k.Lathe(pos, Prof(0f, 0f, r * 0.92f, 0f, r, 0.012f, r, h, r * 0.92f, h, r * 0.9f, h * 0.5f, 0f, h * 0.5f), body, 12, default, 40f);
            for (int sx = -1; sx <= 1; sx += 2)
                k.Torus(pos + V(sx * r, h * 0.78f, 0f), r * 0.24f, 0.007f, knob, Yaw(sx > 0 ? 90f : -90f), 180f, 5, 4);
            if (!lid) return;
            k.Lathe(pos + V(0f, h, 0f), Prof(r * 1.02f, 0f, r * 0.9f, r * 0.12f, r * 0.45f, r * 0.24f, 0f, r * 0.27f), body, 12, default, 60f);
            k.Ball(pos + V(0f, h + r * 0.32f, 0f), r * 0.3f, r * 0.24f, r * 0.3f, knob, 6, 4);
        }

        // ------------------------------------------------------------------ electronics and lights

        /// <summary>Flat monitor on a foot, screen towards the front.</summary>
        public static void Monitor(Kit k, Vector3 pos, float yaw, float width, Material shell, int salt)
        {
            using (k.At(pos, yaw))
            {
                float w = width, h = width * 0.58f, y0 = 0.11f;
                k.Slab(V(0f, 0f, 0.03f), w * 0.42f, 0.012f, 0.14f, 0.03f, 0.005f, shell, default, 2);
                k.Box(V(0f, 0.012f, 0.05f), 0.045f, y0 + h * 0.4f, 0.022f, shell);
                k.Panel(V(0f, y0 + h * 0.5f, 0.045f), w, h, 0.024f, 0.014f, 0.006f, shell, 2);
                k.BoxAt(V(0f, y0 + h * 0.5f, 0.02f), w - 0.03f, h - 0.03f, 0.002f, Glow(Pal.Screen));
                Color ui = k.Pick(new[] { Pal.ScreenGlow, Pal.Green, Pal.Orange, Pal.Paper }, salt);
                k.BoxAt(V(-w * 0.14f, y0 + h * 0.56f, 0.0185f), w * 0.5f, h * 0.5f, 0.002f, Glow(ui));
                k.BoxAt(V(w * 0.28f, y0 + h * 0.62f, 0.0185f), w * 0.22f, h * 0.36f, 0.002f, Glow(Pal.Paper));
                k.BoxAt(V(0f, y0 + h * 0.16f, 0.0185f), w * 0.8f, h * 0.06f, 0.002f, Glow(Pal.Iron));
            }
        }

        /// <summary>Open laptop, screen towards the front (the user sits at -Z).</summary>
        public static void Laptop(Kit k, Vector3 pos, float yaw, Material shell, int salt)
        {
            using (k.At(pos, yaw))
            {
                k.Slab(V(0f, 0f, 0f), 0.31f, 0.014f, 0.21f, 0.018f, 0.004f, shell, default, 2);
                k.Box(V(0f, 0.014f, 0.015f), 0.26f, 0.002f, 0.1f, Plastic(Pal.Black));
                k.Box(V(0f, 0.014f, -0.065f), 0.09f, 0.002f, 0.05f, Plastic(Pal.Steel));
                using (k.At(V(0f, 0.014f, 0.105f), Pitch(-72f)))
                {
                    k.Slab(V(0f, 0f, 0.105f), 0.31f, 0.009f, 0.21f, 0.018f, 0.003f, shell, default, 2);
                    k.Box(V(0f, 0.009f, 0.105f), 0.28f, 0.001f, 0.18f, Glow(Pal.Screen));
                    k.Box(V(-0.03f, 0.01f, 0.11f), 0.17f, 0.001f, 0.12f, Glow(k.Pick(new[] { Pal.ScreenGlow, Pal.Green, Pal.Pink }, salt)));
                }
            }
        }

        public static void Keyboard(Kit k, Vector3 pos, float yaw, Material shell)
        {
            using (k.At(pos, yaw))
            {
                k.Slab(V(0f, 0f, 0f), 0.3f, 0.014f, 0.1f, 0.012f, 0.004f, shell, default, 2);
                k.Box(V(0f, 0.014f, 0f), 0.27f, 0.003f, 0.075f, Plastic(Pal.Black));
            }
        }

        /// <summary>Desk lamp with a bent arm; the shade points to -Z of the yaw.</summary>
        public static void DeskLamp(Kit k, Vector3 pos, float yaw, Material color)
        {
            using (k.At(pos, yaw))
            {
                k.Lathe(V(0f, 0f, 0f), Prof(0f, 0f, 0.06f, 0f, 0.06f, 0.008f, 0.045f, 0.016f, 0f, 0.016f), color, 10, default, 50f);
                k.Tube(0.007f, Metal(Pal.Chrome), 0.05f, V(0f, 0.014f, 0f), V(0f, 0.24f, 0.03f), V(0f, 0.33f, -0.09f));
                using (k.At(V(0f, 0.33f, -0.09f), Pitch(-38f)))
                {
                    k.Lathe(V(0f, -0.075f, 0f), Prof(0.068f, 0f, 0.022f, 0.075f, 0f, 0.075f), color, 10, default, 40f);
                    k.Lathe(V(0f, -0.075f, 0f), Prof(0f, 0.07f, 0.018f, 0.07f, 0.064f, 0f), Glow(Pal.Warm), 10, default, 40f);
                    k.Ball(V(0f, -0.05f, 0f), 0.04f, Glow(Pal.Warm), 6, 4);
                }
            }
        }

        // ------------------------------------------------------------------ hardware

        /// <summary>Bar handle standing <paramref name="off"/> out of a front face, between two points on that face.</summary>
        public static void Handle(Kit k, Vector3 a, Vector3 b, float off, Material m, float r = 0.009f)
        {
            Vector3 o = V(0f, 0f, -off);
            k.Pill(a + o, b + o, r, m, 6);
            k.Rod(Vector3.Lerp(a, b, 0.15f), Vector3.Lerp(a, b, 0.15f) + o, r * 0.8f, m, 5, -1f, false, false);
            k.Rod(Vector3.Lerp(a, b, 0.85f), Vector3.Lerp(a, b, 0.85f) + o, r * 0.8f, m, 5, -1f, false, false);
        }

        /// <summary>Round knob on a front face.</summary>
        public static void Knob(Kit k, Vector3 pos, float r, Material m)
        {
            k.Cyl(pos, r * 0.5f, r * 0.7f, m, 6, -1f, ToFront);
            k.Ball(pos + V(0f, 0f, -r), r * 2f, r * 2f, r * 1.3f, m, 8, 4);
        }

        /// <summary>Drawer or door front with a soft edge and a handle, on a vertical face looking to the front.</summary>
        public static void Front(Kit k, Vector3 c, float sx, float sy, Material m, Material handle, int handleStyle = 0, float thick = 0.018f)
        {
            k.Panel(c, sx, sy, thick, 0.012f, 0.006f, m, 2);
            Vector3 f = c + V(0f, 0f, -thick);
            if (handleStyle == 0) Handle(k, f + V(-sx * 0.18f, sy * 0.28f, 0f), f + V(sx * 0.18f, sy * 0.28f, 0f), 0.022f, handle, 0.007f);
            else if (handleStyle == 1) Knob(k, f + V(0f, sy * 0.2f, 0f), 0.012f, handle);
            else if (handleStyle == 2) Handle(k, f + V(sx * 0.36f, -sy * 0.18f, 0f), f + V(sx * 0.36f, sy * 0.18f, 0f), 0.022f, handle, 0.007f);
            else if (handleStyle == 3) Handle(k, f + V(-sx * 0.36f, -sy * 0.18f, 0f), f + V(-sx * 0.36f, sy * 0.18f, 0f), 0.022f, handle, 0.007f);
        }

        /// <summary>Four short legs under a piece of the given plan size.</summary>
        public static void Feet(Kit k, float sx, float sz, float h, Material m, float r = 0.022f, float inset = 0.06f, float zOff = 0f)
        {
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    k.Cyl(V(ix * (sx * 0.5f - inset), 0f, zOff + iz * (sz * 0.5f - inset)), r * 0.7f, h, m, 6, r);
        }

        /// <summary>Cash register: body, sloped keys, little screen and a paper roll. Operator at +Z.</summary>
        public static void Register(Kit k, Vector3 pos, float yaw, int salt)
        {
            using (k.At(pos, yaw))
            {
                var body = Plastic(k.Pick(new[] { Pal.Iron, Pal.Black, Pal.Cream, Pal.Red }, salt));
                k.RBox(V(0f, 0f, 0f), 0.3f, 0.09f, 0.3f, 0.015f, body);
                k.BoxAt(V(0f, 0.045f, -0.151f), 0.24f, 0.05f, 0.004f, Plastic(Pal.Steel));
                k.RBoxAt(V(0f, 0.125f, 0.05f), 0.28f, 0.03f, 0.2f, 0.012f, body, 1, Pitch(18f));
                k.BoxAt(V(0f, 0.146f, 0.05f), 0.22f, 0.006f, 0.14f, Plastic(Pal.Paper), Pitch(18f));
                k.Box(V(0f, 0.09f, -0.09f), 0.26f, 0.1f, 0.09f, body);
                k.BoxAt(V(0f, 0.15f, -0.136f), 0.18f, 0.055f, 0.004f, Glow(Pal.Screen));
                k.BoxAt(V(-0.02f, 0.152f, -0.139f), 0.09f, 0.022f, 0.003f, Glow(Pal.Green));
                k.Cyl(V(0.09f, 0.19f, -0.09f), 0.03f, 0.04f, Paper(Pal.Paper), 8, -1f, Roll(90f));
            }
        }

        // ------------------------------------------------------------------ toys

        public static void Teddy(Kit k, Vector3 pos, float yaw, float size, Color fur)
        {
            using (k.At(pos, yaw))
            {
                float s = size;
                Material m = Fabric(fur), light = Fabric(Pal.Mix(fur, Pal.Cream, 0.55f));
                k.Ball(V(0f, s * 0.3f, 0f), s * 0.5f, s * 0.56f, s * 0.44f, m, 10, 6);
                k.Ball(V(0f, s * 0.31f, -s * 0.17f), s * 0.3f, s * 0.34f, s * 0.14f, light, 8, 5);
                k.Ball(V(0f, s * 0.72f, 0f), s * 0.44f, s * 0.4f, s * 0.4f, m, 10, 6);
                k.Ball(V(0f, s * 0.67f, -s * 0.17f), s * 0.2f, s * 0.15f, s * 0.14f, light, 8, 5);
                k.Ball(V(0f, s * 0.7f, -s * 0.24f), s * 0.06f, Plastic(Pal.Black), 6, 4);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    k.Ball(V(sx * s * 0.17f, s * 0.92f, 0f), s * 0.17f, s * 0.17f, s * 0.1f, m, 8, 5);
                    k.Ball(V(sx * s * 0.08f, s * 0.78f, -s * 0.18f), s * 0.045f, Plastic(Pal.Black), 6, 4);
                    k.Ball(V(sx * s * 0.27f, s * 0.4f, -s * 0.06f), s * 0.18f, s * 0.3f, s * 0.18f, m, 8, 5, Roll(sx * 28f));
                    k.Ball(V(sx * s * 0.16f, s * 0.08f, -s * 0.16f), s * 0.2f, s * 0.17f, s * 0.3f, m, 8, 5);
                }
            }
        }

        // ------------------------------------------------------------------ wall pieces (also used by the room decoration)

        /// <summary>Round wall clock; <paramref name="c"/> is its centre on the wall plane, it faces the front.</summary>
        public static void Clock(Kit k, Vector3 c, float r, Color rim, int salt)
        {
            k.Cyl(c, r, 0.03f, Plastic(rim), 16, -1f, ToFront);
            k.Cyl(c + V(0f, 0f, -0.026f), r * 0.86f, 0.008f, Paper(Pal.Paper), 16, -1f, ToFront);
            var dark = Plastic(Pal.Black);
            for (int i = 0; i < 12; i += 3)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                k.BoxAt(c + V(Mathf.Sin(a) * r * 0.7f, Mathf.Cos(a) * r * 0.7f, -0.036f), r * 0.07f, r * 0.16f, 0.003f, dark, Roll(-i * 30f));
            }
            float hour = k.Range(salt, 0f, 360f), minute = k.Range(salt + 1, 0f, 360f);
            k.BoxAt(c + Roll(-hour) * V(0f, r * 0.2f, 0f) + V(0f, 0f, -0.037f), r * 0.08f, r * 0.44f, 0.003f, dark, Roll(-hour));
            k.BoxAt(c + Roll(-minute) * V(0f, r * 0.3f, 0f) + V(0f, 0f, -0.039f), r * 0.05f, r * 0.62f, 0.003f, Plastic(Pal.Red), Roll(-minute));
            k.Cyl(c + V(0f, 0f, -0.036f), r * 0.07f, 0.006f, dark, 8, -1f, ToFront);
        }

        /// <summary>Framed picture on a wall (centre on the wall plane, facing the front). The art is picked from the seed.</summary>
        public static void Picture(Kit k, Vector3 c, float w, float h, Color frame, int salt)
        {
            k.Panel(c, w, h, 0.024f, 0.008f, 0.007f, Wood(frame), 2);
            float iw = w - 0.07f, ih = h - 0.07f, z = c.z - 0.0245f;
            k.BoxAt(V(c.x, c.y, z), iw, ih, 0.002f, Paper(Pal.Paper));
            int art = k.Int(salt, 4);
            float aw = iw - 0.04f, ah = ih - 0.04f;
            Color a1 = k.Pick(Pal.Accents, salt + 1), a2 = k.Pick(Pal.Accents, salt + 2), a3 = k.Pick(Pal.Fabrics, salt + 3);
            if (art == 0)
            {
                // Landscape: sky, sun, two hills.
                k.BoxAt(V(c.x, c.y, z - 0.002f), aw, ah, 0.002f, Paper(MaterialCache.Hex("#CFE8F2")));
                k.Cyl(V(c.x + aw * 0.2f, c.y + ah * 0.18f, z - 0.003f), Mathf.Min(aw, ah) * 0.13f, 0.002f, Paper(Pal.Yellow), 10, -1f, ToFront);
                k.BoxAt(V(c.x - aw * 0.15f, c.y - ah * 0.3f, z - 0.004f), aw * 0.7f, ah * 0.4f, 0.002f, Paper(Pal.Leaves[1]));
                k.BoxAt(V(c.x + aw * 0.2f, c.y - ah * 0.36f, z - 0.005f), aw * 0.6f, ah * 0.28f, 0.002f, Paper(Pal.Leaves[2]));
            }
            else if (art == 1)
            {
                // Abstract colour blocks.
                k.BoxAt(V(c.x - aw * 0.2f, c.y + ah * 0.1f, z - 0.002f), aw * 0.55f, ah * 0.75f, 0.002f, Paper(a1));
                k.BoxAt(V(c.x + aw * 0.22f, c.y - ah * 0.15f, z - 0.003f), aw * 0.45f, ah * 0.6f, 0.002f, Paper(a2));
                k.Cyl(V(c.x + aw * 0.1f, c.y + ah * 0.2f, z - 0.004f), Mathf.Min(aw, ah) * 0.2f, 0.002f, Paper(a3), 12, -1f, ToFront);
            }
            else if (art == 2)
            {
                // Portrait.
                k.BoxAt(V(c.x, c.y, z - 0.002f), aw, ah, 0.002f, Paper(a3));
                k.Cyl(V(c.x, c.y + ah * 0.12f, z - 0.003f), Mathf.Min(aw, ah) * 0.2f, 0.002f, Paper(MaterialCache.Hex("#F0C8A8")), 12, -1f, ToFront);
                k.RBoxAt(V(c.x, c.y - ah * 0.34f, z - 0.004f), aw * 0.6f, ah * 0.36f, 0.003f, 0.0014f, Paper(a1));
            }
            else
            {
                // Stripes.
                for (int i = 0; i < 4; i++)
                    k.BoxAt(V(c.x, c.y + ah * (0.375f - i * 0.25f), z - 0.002f), aw, ah * 0.2f, 0.002f, Paper(i % 2 == 0 ? a1 : a2));
            }
        }
    }
}
