using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// What makes a park a park: the grand fountain on its round paved court, the bandstand, round rose beds, big
    /// shrubs, reeds for the water's edge and boulders. Round shapes on purpose: they break the grid of the lots.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color CPaveLight = Hex("#E6DECE"), CPaveDark = Hex("#C6BBA6"), CPaveClay = Hex("#C2906B");
        static readonly Color[] GazeboRoofs = { Hex("#4F7F72"), Hex("#A8563F"), Hex("#566B8C") };
        static readonly Color[][] ShrubTones =
        {
            new[] { Hex("#5BAA68"), Hex("#7DC67E"), Hex("#44905A") },
            new[] { Hex("#4E9A5E"), Hex("#6FB873"), Hex("#3A7F4E") },
            new[] { Hex("#6DB56A"), Hex("#93D087"), Hex("#4F9A58") }
        };

        static bool BuildGarden(Transform root, string type, float x, float z)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "fountain_grand":
                    GrandFountainModel().Spawn(root, new[] { CStone, CStoneDark, CWater, CWaterLight, CPaveLight, CPaveDark, CPaveClay });
                    return true;
                case "gazebo":
                    GazeboModel().Spawn(root, new[] { CWhite, Pick(GazeboRoofs, h), CStone, Woods[1], CStoneDark });
                    return true;
                case "rose_bed":
                {
                    var t = Pick(ShrubTones, h2);
                    RoseBedModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { t[0], t[1], t[2], CSoil, CStone, Pick(FlowerColors, h), Pick(FlowerColors, H(x, z, 7)), Hex("#F7D460") }, 1f, h * 360f, h * 5f);
                    return true;
                }
                case "bush_big":
                {
                    var t = Pick(ShrubTones, h2);
                    BigBushModel(h < 0.34f ? 0 : h < 0.67f ? 1 : 2).Spawn(root, new[] { t[0], t[1], t[2], Pick(FlowerColors, H(x, z, 6)), Hex("#F7D460") }, 0.9f + h2 * 0.3f, h * 360f, h * 6f);
                    return true;
                }
                case "reeds":
                    ReedsModel().Spawn(root, new[] { Hex("#6FA95C"), Hex("#4E8A4A"), Hex("#6B4A32") }, 0.9f + h * 0.3f, h2 * 360f, h * 6f);
                    return true;
                case "pond":
                    PondModel().Spawn(root, new[] { Hex("#B9B3A4"), Hex("#9C968A"), Hex("#438E96"), Hex("#5FA862"), Hex("#F29BC1"), Hex("#F7D460"), Hex("#8FB37A") });
                    return true;
                case "rock":
                    RockModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { Hex("#A9A59B"), Hex("#8E8A80"), Hex("#6F9A5B") }, 0.8f + h2 * 0.5f, h * 360f);
                    return true;
            }
            return false;
        }

        static bool GardenBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "fountain_grand": center = new Vector3(0f, 1.5f, 0f); size = new Vector3(5.6f, 3.0f, 5.6f); return true;
                case "gazebo": center = new Vector3(0f, 2.4f, 0f); size = new Vector3(5.4f, 4.8f, 5.4f); return true;
                case "rose_bed": center = new Vector3(0f, 0.4f, 0f); size = new Vector3(2.6f, 0.8f, 2.6f); return true;
                case "bush_big": center = new Vector3(0f, 0.65f, 0f); size = new Vector3(2.0f, 1.3f, 2.0f); return true;
                case "reeds": center = new Vector3(0f, 0.6f, 0f); size = new Vector3(1.2f, 1.2f, 1.2f); return true;
                case "pond": center = new Vector3(0f, 0.1f, 0f); size = new Vector3(11.4f, 0.3f, 7.9f); return true;
                case "rock": center = new Vector3(0f, 0.35f, 0f); size = new Vector3(1.6f, 0.7f, 1.4f); return true;
            }
            return false;
        }

        /// <summary>
        /// Wide fountain with two bowls, a ring of jets and its own round paved court (radius 5.4 m, flat on the lawn).
        /// Palette: 0 stone, 1 darker stone, 2 water, 3 falling water, 4 paving, 5 paving joints and kerb, 6 clay band.
        /// </summary>
        static OutdoorModel GrandFountainModel()
        {
            if (OutdoorModel.TryGet("fountain_grand", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CStone, CStoneDark, CWater, CWaterLight, CPaveLight, CPaveDark, CPaveClay);

            // The court: pale paving, a clay band, a darker kerb and radial joints.
            s.Use(OutdoorSurface.Ground, 4).Disc(V(0f, 0.045f, 0f), 5.4f, 44);
            s.Use(OutdoorSurface.Ground, 6).Ring(V(0f, 0.05f, 0f), 4.25f, 4.5f, 44);
            s.Use(OutdoorSurface.Ground, 5).Ring(V(0f, 0.05f, 0f), 5.16f, 5.4f, 44);
            s.Ring(V(0f, 0.05f, 0f), 3.3f, 3.42f, 44);
            for (int i = 0; i < 16; i++)
            {
                float deg = i * 22.5f, a = deg * Mathf.Deg2Rad;
                s.Flat(V(Mathf.Sin(a) * 3.83f, 0.052f, Mathf.Cos(a) * 3.83f), 0.05f, 0.8f, deg);
                s.Flat(V(Mathf.Sin(a) * 4.83f, 0.052f, Mathf.Cos(a) * 4.83f), 0.05f, 0.64f, deg);
            }

            // Basin with a seating rim.
            s.Use(OutdoorSurface.Stone, 0).Lathe(Vector3.zero, P(0f, 0f, 2.72f, 0f, 2.76f, 0.05f, 2.7f, 0.12f, 2.64f, 0.4f, 2.72f, 0.47f, 2.77f, 0.54f, 2.73f, 0.61f,
                2.5f, 0.61f, 2.46f, 0.55f, 2.44f, 0.22f, 0f, 0.22f), 40);
            // Pedestal, lower bowl, stem, upper bowl, finial.
            s.Use(OutdoorSurface.Stone, 1).Lathe(Vector3.zero, P(0.62f, 0.22f, 0.64f, 0.32f, 0.46f, 0.4f, 0.33f, 0.62f, 0.27f, 1.1f, 0.34f, 1.28f, 0.26f, 1.36f, 0.22f, 1.5f), 16);
            s.Use(OutdoorSurface.Stone, 0).Lathe(Vector3.zero, P(0.22f, 1.48f, 0.5f, 1.52f, 1.15f, 1.7f, 1.3f, 1.84f, 1.27f, 1.9f, 1.15f, 1.86f, 0.5f, 1.68f, 0f, 1.66f), 28);
            s.Use(OutdoorSurface.Stone, 1).Lathe(Vector3.zero, P(0.16f, 1.66f, 0.18f, 1.75f, 0.11f, 1.85f, 0.1f, 2.3f, 0.15f, 2.4f, 0.12f, 2.46f), 12);
            s.Use(OutdoorSurface.Stone, 0).Lathe(Vector3.zero, P(0.1f, 2.44f, 0.25f, 2.47f, 0.6f, 2.58f, 0.68f, 2.68f, 0.66f, 2.72f, 0.58f, 2.69f, 0.25f, 2.57f, 0f, 2.56f), 20);
            s.Use(OutdoorSurface.Stone, 1).Lathe(Vector3.zero, P(0.07f, 2.56f, 0.08f, 2.8f, 0.13f, 2.86f, 0.06f, 2.95f, 0f, 2.96f), 10);

            // Water: the pool ripples; the bowls are still.
            int g = s.Group(V(0f, 0.48f, 0f), OutdoorMotion.CircularWater, 0.01f);
            s.Use(OutdoorSurface.Water, 2, g).Ripple(V(0f, 0.48f, 0f), 2.45f, 40, 7, 0.014f, 4);
            s.Use(OutdoorSurface.Water, 2).Disc(V(0f, 1.855f, 0f), 1.17f, 28);
            s.Disc(V(0f, 2.685f, 0f), 0.6f, 20);
            s.Use(OutdoorSurface.Water, 3).Lathe(Vector3.zero, P(0.03f, 2.95f, 0.055f, 3.3f, 0.03f, 3.58f, 0f, 3.62f), 8);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + 0.2f;
                Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Pts.Clear();
                OutdoorMeshes.BezierPoints(Pts, d * 0.64f + Vector3.up * 2.7f, d * 0.82f + Vector3.up * 2.74f, d * 0.95f + Vector3.up * 2.3f, d * 0.99f + Vector3.up * 1.87f, 5);
                s.Tube(Pts, 0.02f, 0.032f, 4, false);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Pts.Clear();
                OutdoorMeshes.BezierPoints(Pts, d * 1.26f + Vector3.up * 1.88f, d * 1.5f + Vector3.up * 1.92f, d * 1.66f + Vector3.up * 1.2f, d * 1.72f + Vector3.up * 0.5f, 6);
                s.Tube(Pts, 0.024f, 0.04f, 4, false);
            }
            // Jets from the rim, arching inwards.
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + 0.59f;
                Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                s.Use(OutdoorSurface.Stone, 1).Cyl(d * 2.28f + Vector3.up * 0.44f, 0.05f, 0.12f, 6);
                Pts.Clear();
                OutdoorMeshes.BezierPoints(Pts, d * 2.28f + Vector3.up * 0.56f, d * 2.1f + Vector3.up * 1.7f, d * 1.85f + Vector3.up * 1.6f, d * 1.62f + Vector3.up * 0.5f, 7);
                s.Use(OutdoorSurface.Water, 3).Tube(Pts, 0.018f, 0.03f, 4, false);
            }
            for(int j=0;j<8;j++)
            {
                var at=V(Mathf.Cos(j*Mathf.PI/4)*1.86f,0.503f,Mathf.Sin(j*Mathf.PI/4)*1.86f);
                s.Use(OutdoorSurface.Water,3,g).Ring(at,.108f,.135f,14);
                s.Ring(at,.185f,.193f,18);
            }
            return s.Bake("fountain_grand");
        }

        /// <summary>
        /// Octagonal bandstand: stone plinth with steps towards -Z, eight slim posts, railings and a tented roof with a
        /// little lantern. Palette: 0 painted wood, 1 roof, 2 stone, 3 floor boards, 4 dark trim.
        /// </summary>
        static OutdoorModel GazeboModel()
        {
            if (OutdoorModel.TryGet("gazebo", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, GazeboRoofs[0], CStone, Woods[1], CStoneDark);
            var turn = Quaternion.Euler(0f, 22.5f, 0f);     // an edge, not a corner, faces each axis
            s.Use(OutdoorSurface.Stone, 2).Lathe(Vector3.zero, turn, P(0f, 0f, 2.62f, 0f, 2.62f, 0.34f, 2.68f, 0.36f, 2.68f, 0.42f, 0f, 0.42f), 8, 50f);
            s.Use(OutdoorSurface.Wood, 3).Lathe(Vector3.zero, turn, P(0f, 0.42f, 2.56f, 0.42f, 2.56f, 0.46f, 0f, 0.46f), 8, 50f);
            s.Use(OutdoorSurface.Stone, 2);
            s.Box(V(0f, 0.07f, -2.95f), V(1.9f, 0.14f, 0.36f));
            s.Box(V(0f, 0.21f, -2.72f), V(1.9f, 0.14f, 0.36f));
            s.Box(V(0f, 0.34f, -2.5f), V(1.9f, 0.14f, 0.3f));

            const float R = 2.4f;
            var post = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                float a = (22.5f + i * 45f) * Mathf.Deg2Rad;
                post[i] = V(Mathf.Cos(a) * R, 0f, Mathf.Sin(a) * R);
            }
            s.Use(OutdoorSurface.PaintedMetal, 0);
            for (int i = 0; i < 8; i++)
            {
                Vector3 p = post[i], q = post[(i + 1) % 8];
                s.Cyl(p + Vector3.up * 0.46f, 0.11f, 0.14f, 8);
                s.Rod(p + Vector3.up * 0.46f, p + Vector3.up * 3.0f, 0.065f, 8);
                s.Cyl(p + Vector3.up * 2.9f, 0.1f, 0.1f, 8);
                // eaves beam and a little fretwork under it
                s.Rod(p + Vector3.up * 3.02f, q + Vector3.up * 3.02f, 0.07f, 6);
                s.Rod(p + Vector3.up * 2.72f, q + Vector3.up * 2.72f, 0.02f, 4);
                for (int k = 1; k < 8; k++)
                {
                    Vector3 m = Vector3.Lerp(p, q, k / 8f);
                    s.Rod(m + Vector3.up * 2.72f, m + Vector3.up * 3.0f, 0.014f, 4, false);
                }
                s.Rod(p + Vector3.up * 2.45f, Vector3.Lerp(p, q, 0.16f) + Vector3.up * 2.98f, 0.022f, 4);
                s.Rod(q + Vector3.up * 2.45f, Vector3.Lerp(q, p, 0.16f) + Vector3.up * 2.98f, 0.022f, 4);
                // railings, except across the steps (the side that faces -Z)
                Vector3 mid = (p + q) * 0.5f;
                if (mid.z < -2f && Mathf.Abs(mid.x) < 0.4f) continue;
                s.Rod(p + Vector3.up * 1.3f, q + Vector3.up * 1.3f, 0.035f, 6);
                s.Rod(p + Vector3.up * 0.62f, q + Vector3.up * 0.62f, 0.025f, 6);
                for (int k = 1; k < 9; k++)
                {
                    Vector3 m = Vector3.Lerp(p, q, k / 9f);
                    s.Rod(m + Vector3.up * 0.62f, m + Vector3.up * 1.3f, 0.016f, 4, false);
                }
            }
            // Tented roof, soffit, lantern and finial.
            s.Use(OutdoorSurface.PaintedMetal, 1).Lathe(Vector3.zero, turn, P(3.05f, 3.02f, 3.08f, 3.1f, 1.9f, 3.62f, 0.9f, 4.25f, 0.42f, 4.5f, 0f, 4.5f), 8, 20f);
            s.Use(OutdoorSurface.PaintedMetal, 0).Lathe(Vector3.zero, turn, P(0f, 3.06f, 3.05f, 3.02f), 8, 50f, 360f, true);
            s.Lathe(Vector3.zero, turn, P(3.05f, 2.96f, 3.1f, 2.96f, 3.1f, 3.1f, 3.05f, 3.1f), 8, 50f);
            s.Lathe(Vector3.zero, turn, P(0.34f, 4.46f, 0.34f, 4.82f, 0f, 4.82f), 8, 50f);
            s.Use(OutdoorSurface.PaintedMetal, 1).Lathe(Vector3.zero, turn, P(0.52f, 4.8f, 0.54f, 4.85f, 0.2f, 5.12f, 0.04f, 5.3f, 0f, 5.3f), 8, 20f);
            s.Use(OutdoorSurface.Metal, 4).Rod(V(0f, 5.28f, 0f), V(0f, 5.62f, 0f), 0.02f, 5);
            s.Ball(V(0f, 5.66f, 0f), 0.07f, 1);
            return s.Bake("gazebo");
        }

        /// <summary>
        /// Round bed, 2.5 m across: a clipped shrub in the middle and three rings of flowers on mounded soil inside a stone
        /// kerb. Palette: 0 to 2 leaves, 3 soil, 4 kerb, 5 and 6 petals, 7 flower centre.
        /// </summary>
        static OutdoorModel RoseBedModel(int variant)
        {
            // The lightest tier keeps the three rings of colour with fewer flowers in each, no stems under them and a
            // kerb turned with fewer sides.
            bool light = detailNow >= 2;
            string key = "rose_bed_v" + variant + (light ? "_low" : "");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(ShrubTones[0][0], ShrubTones[0][1], ShrubTones[0][2], CSoil, CStone, Hex("#EF6F6C"), Hex("#F5F2EA"), Hex("#F7D460"));
            s.Use(OutdoorSurface.Stone, 4).Torus(V(0f, 0.06f, 0f), Quaternion.identity, 1.25f, 0.075f, light ? 16 : 28, light ? 4 : 5, 1f);
            s.Use(OutdoorSurface.Ground, 3).Lathe(Vector3.zero, P(1.22f, 0.08f, 0.8f, 0.15f, 0f, 0.2f), light ? 14 : 24);
            int g = s.Group(V(0f, 0.2f, 0f), OutdoorMotion.Rustle, 1.0f);
            if (variant == 0)
                Shrub(s, 0, g, V(0f, 0.62f, 0f), V(0.46f, 0.46f, 0.46f), 3, 811, 30, 0.13f);
            else
            {
                // a small standard tree-rose: a stem and a ball of leaves with blooms
                s.Use(OutdoorSurface.Bark, 2, g).Rod(V(0f, 0.18f, 0f), V(0f, 0.95f, 0f), 0.03f, 5);
                Shrub(s, 1, g, V(0f, 1.15f, 0f), V(0.4f, 0.36f, 0.4f), 3, 813, 26, 0.12f);
                var r0 = new Rng(815);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 2.39996f, e = r0.Range(-0.2f, 0.9f);
                    Vector3 at = V(Mathf.Cos(a) * 0.36f * Mathf.Cos(e), 1.15f + 0.36f * Mathf.Sin(e), Mathf.Sin(a) * 0.36f * Mathf.Cos(e));
                    Daisy(s, at, 0.07f, 6, OutdoorSurface.Foliage, 5, 7, r0.Range(-40f, 40f), r0.Range(0f, 360f));
                }
            }
            var rng = new Rng(820 + variant);
            int[] counts = light ? new[] { 7, 10, 13 } : new[] { 9, 14, 19 };
            float[] radii = { 0.56f, 0.84f, 1.08f };
            for (int ring = 0; ring < 3; ring++)
                for (int i = 0; i < counts[ring]; i++)
                {
                    float a = (i + ring * 0.5f) * Mathf.PI * 2f / counts[ring] + rng.Range(-0.08f, 0.08f), r = radii[ring] + rng.Range(-0.04f, 0.04f);
                    float soil = 0.2f - 0.12f * Mathf.Clamp01((r - 0.3f) / 0.92f), top = rng.Range(.145f,.4f) + (2 - ring) * 0.06f;
                    Vector3 foot = V(Mathf.Cos(a) * r, soil, Mathf.Sin(a) * r);
                    s.Use(OutdoorSurface.Foliage, (i + ring) % 3, g).Blob(foot + Vector3.up * 0.07f, V(0.11f, 0.09f, 0.11f), 1, 0.25f, 830 + i + ring * 31);
                    if (!light) s.Use(OutdoorSurface.Foliage, 2, g).Rod(foot, foot + Vector3.up * top, 0.008f, 3, false);
                    Daisy(s, foot + Vector3.up * top, rng.Range(.046f,.111f) * (light ? 1.2f : 1f), light ? 5 : 6, OutdoorSurface.Foliage, ring == 1 ? 6 : 5, 7, rng.Range(-22f, 22f), rng.Range(0f, 360f));
                }
            return s.Bake(key);
        }

        /// <summary>Big rounded shrub, 1.8 m across: plain (0), in bloom (1) or a taller, upright one (2). Palette: 0 to 2 leaves, 3 petals, 4 centre.</summary>
        static OutdoorModel BigBushModel(int variant)
        {
            string key = "bush_big_v" + variant + (detailNow > 0 ? "_low" : "");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            shrubLod = detailNow;
            var s = new OutdoorSculpt().Palette(ShrubTones[0][0], ShrubTones[0][1], ShrubTones[0][2], Hex("#F29BC1"), Hex("#F7D460"));
            int g = s.Group(Vector3.zero, OutdoorMotion.Rustle, 1.4f);
            if (variant == 2)
            {
                Shrub(s, 0, g, V(0f, 0.85f, 0f), V(0.62f, 0.85f, 0.62f), 3, 901, 46, 0.17f);
                Shrub(s, 2, g, V(0.34f, 0.5f, 0.2f), V(0.5f, 0.5f, 0.5f), 3, 903, 22, 0.16f);
                Shrub(s, 1, g, V(-0.3f, 0.45f, -0.26f), V(0.46f, 0.45f, 0.46f), 2, 905, 20, 0.16f);
            }
            else
            {
                Shrub(s, 0, g, V(0f, 0.55f, 0f), V(0.85f, 0.6f, 0.82f), 3, 911 + variant, 54, 0.18f);
                Shrub(s, 2, g, V(0.55f, 0.4f, 0.3f), V(0.52f, 0.42f, 0.5f), 3, 913 + variant, 22, 0.16f);
                Shrub(s, 1, g, V(-0.5f, 0.38f, -0.35f), V(0.5f, 0.4f, 0.5f), 3, 915 + variant, 22, 0.16f);
                Shrub(s, 1, g, V(-0.2f, 0.36f, 0.6f), V(0.42f, 0.36f, 0.4f), 2, 917 + variant, 16, 0.15f);
            }
            if (variant == 1)
            {
                var rng = new Rng(921);
                for (int i = 0; i < 16; i++)
                {
                    float a = i * 2.39996f, e = rng.Range(0.1f, 1.2f);
                    Vector3 at = V(Mathf.Cos(a) * 0.82f * Mathf.Cos(e), 0.55f + 0.6f * Mathf.Sin(e), Mathf.Sin(a) * 0.8f * Mathf.Cos(e));
                    Daisy(s, at, 0.085f, 5, OutdoorSurface.Foliage, 3, 4, rng.Range(-35f, 35f), rng.Range(0f, 360f));
                }
            }
            shrubLod = 0;
            return s.Bake(key);
        }

        /// <summary>Clump of reeds and cattails for the water's edge. Palette: 0 reed, 1 darker reed, 2 cattail head.</summary>
        static OutdoorModel ReedsModel()
        {
            if (OutdoorModel.TryGet("reeds", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#6FA95C"), Hex("#4E8A4A"), Hex("#6B4A32"));
            int g = s.Group(Vector3.zero, OutdoorMotion.Sway, 1.2f);
            var rng = new Rng(951);
            for (int i = 0; i < 9; i++)
            {
                Vector3 at = V(rng.Range(-0.4f, 0.4f), 0f, rng.Range(-0.4f, 0.4f));
                s.Use(OutdoorSurface.Foliage, i % 2, g);
                Tuft(s, at, rng.Range(0.7f, 1.15f), 5, ref rng);
            }
            for (int i = 0; i < 6; i++)
            {
                Vector3 foot = V(rng.Range(-0.35f, 0.35f), 0f, rng.Range(-0.35f, 0.35f));
                Vector3 top = foot + V(rng.Range(-0.12f, 0.12f), rng.Range(1.0f, 1.35f), rng.Range(-0.12f, 0.12f));
                s.Use(OutdoorSurface.Foliage, 1, g).Rod(foot, top, 0.012f, 4, false);
                Vector3 dir = (top - foot).normalized;
                s.Use(OutdoorSurface.Bark, 2, g).Rod(top - dir * 0.26f, top - dir * 0.04f, 0.032f, 6);
            }
            return s.Bake("reeds");
        }

        /// <summary>
        /// Oval pond, about 11.4 x 7.9 m with its bank: a rough stone edge, rippling water, a grassy shelf and water lilies.
        /// Palette: 0 bank stone, 1 darker stone, 2 water, 3 lily pad, 4 lily petals, 5 lily centre, 6 shelf grass.
        /// </summary>
        static OutdoorModel PondModel()
        {
            if (OutdoorModel.TryGet("pond", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#B9B3A4"), Hex("#9C968A"), Hex("#438E96"), Hex("#5FA862"), Hex("#F29BC1"), Hex("#F7D460"), Hex("#8FB37A"));
            const float R = 3.6f, SX = 1.45f;
            // A shared contour keeps the water and raised banks joined during the ripple cycle.
            Vector3 Shore(float a)
            {
                float r=R*(.89f+.064f*Mathf.Sin(3*a)+.052f*Mathf.Cos(5*a)+.023f*Mathf.Sin(9*a));
                return V(Mathf.Cos(a)*r*SX,0,Mathf.Sin(a)*r);
            }
            var rng=new Rng(981);
            int g=s.Group(Vector3.zero,OutdoorMotion.Water,.006f);
            for(int i=0;i<64;i++)
            {
                var a=Shore(i*Mathf.PI/32);
                int nextIndex=(i+1)%64;
                var b=Shore(nextIndex*Mathf.PI/32);
                var water=Vector3.up*.074f;
                var crest=Vector3.up*(.19f+.042f*Mathf.Cos(i*.8f));
                var next=Vector3.up*(.19f+.042f*Mathf.Cos(nextIndex*.8f));
                s.Use(OutdoorSurface.Ground,1).Xf().DoubleTri(V(0,.023f,0),a+V(0,.023f,0),b+V(0,.023f,0));
                s.Use(OutdoorSurface.Water,2,g).Xf().DoubleTri(water,a+water,b+water);
                var edge=s.Use(OutdoorSurface.Ground,6).Xf();
                edge.DoubleQuad(a*.94f,b*.94f,b*1.025f+next,a*1.025f+crest);
                edge.DoubleQuad(a*1.025f+crest,b*1.025f+next,b*1.11f,a*1.11f);
                if(i%11<5)
                {
                    s.Use(OutdoorSurface.Stone,i%2).Blob(a+water,V(.29f,rng.Range(.12f,.32f),.28f),1,.48f,981+i);
                    Tuft(s.Use(OutdoorSurface.Foliage,3),a*1.056f+water,rng.Range(.42f,.84f),8,ref rng);
                }
                if(i%9==0) s.Use(OutdoorSurface.Water,0,g).Ring(a*.69f+water+V(0,.009f,0),.23f,.248f,20);
            }
            for (int i = 0; i < 13; i++)
            {
                float a = i * 2.39996f, r = 0.73f * Mathf.Sqrt((i + 0.7f) / 13.5f), pr = rng.Range(0.16f, 0.27f);
                Vector3 at = V(Mathf.Cos(a) * r * R * SX, 0.09f, Mathf.Sin(a) * r * R);
                if (i % 4 == 3) continue;                       // leave open water
                s.Use(OutdoorSurface.Foliage, 3).Disc(at, pr, 9);
                if (i % 3 == 0) Daisy(s, at + Vector3.up * 0.03f, 0.1f, 7, OutdoorSurface.Foliage, 4, 5, rng.Range(-8f, 8f), rng.Range(0f, 360f));
            }
            return s.Bake("pond");
        }

        /// <summary>Boulders sitting in the grass, with a little moss. Palette: 0 stone, 1 darker stone, 2 moss.</summary>
        static OutdoorModel RockModel(int variant)
        {
            string key = "rock_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#A9A59B"), Hex("#8E8A80"), Hex("#6F9A5B"));
            // Fractured strata with tilted faces and chips at the base.
            for(int j=0;j<5;j++)
            {
                float scale=j==0?1f:.55f-j*.064f;
                var at=j==0?Vector3.zero:V(.54f*Mathf.Cos(j*2.4f),0,.47f*Mathf.Sin(j*2.4f));
                s.Push(at,32*variant+j*57);
                var face=s.Use(OutdoorSurface.Stone,j%2).Xf();
                Vector3 Corner(int i,bool upper)
                {
                    float a=i%8*Mathf.PI/4;
                    float r=(upper?.36f:.54f)+.095f*Mathf.Cos(3*a+j);
                    return V(r*Mathf.Cos(a)+(upper?.081f:0),upper?.42f+.14f*Mathf.Cos(a):-.039f,r*.8f*Mathf.Sin(a))*scale;
                }
                for(int i=0;i<8;i++)
                {
                    var a=Corner(i,true);
                    var b=Corner(i+1,true);
                    face.DoubleQuad(Corner(i,false),Corner(i+1,false),b,a);
                    face.DoubleTri(a,b,V(0,.596f,0)*scale);
                }
                s.Pop();
            }
            var rng=new Rng(967);
            for(int i=0;i<6;i++) Tuft(s.Use(OutdoorSurface.Foliage,2),V(.56f*Mathf.Cos(i),0,.43f*Mathf.Sin(i)),.22f,5,ref rng);
            return s.Bake(key);
        }
    }
}
