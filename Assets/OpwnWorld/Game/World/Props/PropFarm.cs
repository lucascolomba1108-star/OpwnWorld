using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The town in the country: grain silos, the wind pump over the well, a tractor, round bales, the scarecrow in the
    /// field, timber fencing in four-metre panels (along X), cattle, the water trough and the stalls of the market.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color CGalvanized = Hex("#B9C2C9"), CGalvanizedDark = Hex("#8C979F"), CHay = Hex("#DDB95A"), CHayDark = Hex("#B99340"), CStraw = Hex("#E6C977");
        static readonly Color[] TractorPaints = { Hex("#3E8E4A"), Hex("#C8443A"), Hex("#2F74C0"), Hex("#E08A2B") };
        static readonly Color[][] CowCoats =
        {
            new[] { Hex("#F4F1EA"), Hex("#2E2A2B") }, new[] { Hex("#F4F1EA"), Hex("#8A5A3C") }, new[] { Hex("#9A6A44"), Hex("#F1E9DC") }, new[] { Hex("#3A3232"), Hex("#F4F1EA") }
        };
        static readonly Color[] StallAwnings = { Hex("#C8443A"), Hex("#3E8E4A"), Hex("#2F74C0"), Hex("#E0A52E") };

        static bool BuildFarm(Transform root, string type, float x, float z)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "silo":
                    SiloModel().Spawn(root, new[] { CGalvanized, CGalvanizedDark, CMetalDark, Hex("#C8443A") }, 0.94f + 0.14f * h, h2 * 360f);
                    return true;
                case "windmill":
                    WindPumpModel().Spawn(root, new[] { CGalvanizedDark, CGalvanized, Hex("#C8443A"), CStoneDark, Hex("#6FAFC2"), Woods[1] }, 1f, 0f, h * 6f);
                    return true;
                case "tractor":
                    TractorModel().Spawn(root, new[] { Pick(TractorPaints, h), CRubber, Hex("#F2C230"), CMetalDark, CGlass, Hex("#2B2B30"), Hex("#FFF1B8") });
                    return true;
                case "hay_bale":
                    HayBaleModel().Spawn(root, new[] { h < 0.5f ? CHay : Hex("#D2AE52"), CHayDark, Hex("#EADFC6") });
                    return true;
                case "scarecrow":
                    ScarecrowModel().Spawn(root, new[] { Woods[1], Pick(SkiPaints, h), Hex("#4A6A8E"), CStraw, Hex("#D9C29A"), Hex("#8A6B45") }, 1f, 160f + h * 40f);
                    return true;
                case "fence_wood":
                    FenceWoodModel().Spawn(root, new[] { Hex("#A9855E"), Hex("#93714D") });
                    return true;
                case "cow":
                {
                    var coat = Pick(CowCoats, h);
                    CowModel(h2 < 0.3f ? 1 : 0).Spawn(root, new[] { coat[0], coat[1], Hex("#E9B7A8"), Hex("#2B2626"), Hex("#E9E0C8") }, 0.92f + 0.16f * h2, 0f, h * 6f);
                    return true;
                }
                case "water_trough":
                    TroughModel().Spawn(root, new[] { CGalvanized, CGalvanizedDark, Hex("#6FAFC2") });
                    return true;
                case "market_stall":
                    StallModel().Spawn(root, new[] { Woods[1], Pick(StallAwnings, h), CWhite, Hex("#D9442F"), Hex("#E8A33C"), Hex("#6FAE4F"), Hex("#8A5A3C") });
                    return true;
            }
            return false;
        }

        static bool FarmBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "silo": center = new Vector3(0f, 4.2f, 0f); size = new Vector3(3.4f, 8.4f, 3.4f); return true;
                case "windmill": center = new Vector3(0f, 4.5f, 0f); size = new Vector3(3.0f, 9.0f, 3.0f); return true;
                case "tractor": center = new Vector3(0f, 1.3f, 0f); size = new Vector3(2.2f, 2.6f, 3.8f); return true;
                case "hay_bale": center = new Vector3(0f, 0.62f, 0f); size = new Vector3(1.4f, 1.25f, 1.4f); return true;
                case "scarecrow": center = new Vector3(0f, 1.1f, 0f); size = new Vector3(1.8f, 2.2f, 0.6f); return true;
                case "fence_wood": center = new Vector3(0f, 0.6f, 0f); size = new Vector3(4.0f, 1.2f, 0.3f); return true;
                case "cow": center = new Vector3(0f, 0.8f, 0f); size = new Vector3(1.0f, 1.6f, 2.4f); return true;
                case "water_trough": center = new Vector3(0f, 0.35f, 0f); size = new Vector3(2.2f, 0.7f, 0.9f); return true;
                case "market_stall": center = new Vector3(0f, 1.3f, 0f); size = new Vector3(3.2f, 2.6f, 2.2f); return true;
            }
            return false;
        }

        /// <summary>A grain silo of corrugated steel with a conical cap, a ladder in its cage and the filler pipe. Palette: 0 steel, 1 seams, 2 dark, 3 cap band.</summary>
        static OutdoorModel SiloModel()
        {
            if (OutdoorModel.TryGet("silo", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CGalvanized, CGalvanizedDark, CMetalDark, Hex("#C8443A"));
            const float r = 1.5f, body = 6.2f;
            s.Use(OutdoorSurface.Stone, 1).Cyl(V(0f, 0f, 0f), r + 0.12f, 0.22f, 20);
            s.Use(OutdoorSurface.PaintedMetal, 0).Cyl(V(0f, 0.22f, 0f), r, body, 20);
            s.Lathe(V(0f, body + 0.22f, 0f), P(r + 0.1f, -0.04f, r + 0.1f, 0.02f, 0.3f, 1.2f, 0.3f, 1.42f, 0f, 1.46f), 20, 40f);
            s.Use(OutdoorSurface.PaintedMetal, 1);
            for (float y = 0.9f; y < body; y += 0.85f) s.Lathe(V(0f, y, 0f), P(r + 0.015f, 0f, r + 0.03f, 0.03f, r + 0.015f, 0.06f), 20, 80f);
            s.Use(OutdoorSurface.PaintedMetal, 3).Lathe(V(0f, body + 0.1f, 0f), P(r + 0.02f, 0f, r + 0.02f, 0.14f), 20, 80f);
            // The ladder with its safety hoops, and the hatch at the foot.
            s.Use(OutdoorSurface.Metal, 2);
            for (int k = -1; k <= 1; k += 2) s.Rod(V(k * 0.2f, 0.3f, -r - 0.08f), V(k * 0.2f, body + 0.3f, -r - 0.08f), 0.018f, 4);
            for (float y = 0.6f; y < body + 0.2f; y += 0.4f) s.Rod(V(-0.2f, y, -r - 0.08f), V(0.2f, y, -r - 0.08f), 0.012f, 4, false);
            for (float y = 2.6f; y < body + 0.3f; y += 1.1f) s.Torus(V(0f, y, -r - 0.34f), Quaternion.identity, 0.34f, 0.012f, 10, 4);
            s.RBox(V(0.9f, 0.9f, -Mathf.Sqrt(r * r - 0.81f) - 0.02f), V(0.6f, 0.9f, 0.06f), 0.03f, Quaternion.Euler(0f, -37f, 0f));
            s.Pipe(0.07f, 6, 2, V(r * 0.72f, 0.25f, r * 0.72f + 0.25f), V(r * 0.72f + 0.1f, body + 0.9f, r * 0.72f + 0.1f), V(0.5f, body + 1.5f, 0.5f), V(0f, body + 1.62f, 0f));
            return s.Bake("silo");
        }

        /// <summary>
        /// The wind pump: a lattice tower over the well with its wheel of blades and tail vane, and the tank it fills.
        /// Palette: 0 steel, 1 blades, 2 vane tip, 3 stone, 4 water, 5 timber.
        /// </summary>
        static OutdoorModel WindPumpModel()
        {
            if (OutdoorModel.TryGet("windmill", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CGalvanizedDark, CGalvanized, Hex("#C8443A"), CStoneDark, Hex("#6FAFC2"), Woods[1]);
            const float top = 7.2f, foot = 1.0f, head = 0.16f;
            s.Use(OutdoorSurface.Metal, 0);
            for (int i = 0; i < 4; i++)
            {
                float sx = i % 2 == 0 ? -1f : 1f, sz = i < 2 ? -1f : 1f;
                s.Rod(V(sx * foot, 0f, sz * foot), V(sx * head, top, sz * head), 0.035f, 5);
            }
            // Girts and cross braces on each face, level by level.
            const int levels = 4;
            for (int l = 0; l < levels; l++)
            {
                float y0 = top * l / levels, y1 = top * (l + 1) / levels;
                float w0 = Mathf.Lerp(foot, head, l / (float)levels), w1 = Mathf.Lerp(foot, head, (l + 1) / (float)levels);
                for (int f = 0; f < 4; f++)
                {
                    var q = Quaternion.Euler(0f, f * 90f, 0f);
                    s.Rod(q * V(-w1, y1, -w1), q * V(w1, y1, -w1), 0.02f, 4, false);
                    s.Rod(q * V(-w0, y0, -w0), q * V(w1, y1, -w1), 0.014f, 4, false);
                    s.Rod(q * V(w0, y0, -w0), q * V(-w1, y1, -w1), 0.014f, 4, false);
                }
            }
            s.RBox(V(0f, top - 0.9f, 0f), V(0.9f, 0.05f, 0.9f), 0.01f);                                   // the working platform
            // The wheel faces -Z; the vane trails behind.
            int g = s.Group(V(0f, top + 0.25f, 0f), OutdoorMotion.Sway, 0.6f);
            s.Use(OutdoorSurface.Metal, 0, g).Drum(V(0f, top + 0.25f, -0.2f), Vector3.forward, 0.12f, 0.5f, 8);
            s.Torus(V(0f, top + 0.25f, -0.46f), OutdoorSculpt.Along(Vector3.forward), 1.25f, 0.02f, 20, 4);
            s.Torus(V(0f, top + 0.25f, -0.46f), OutdoorSculpt.Along(Vector3.forward), 0.5f, 0.016f, 14, 4);
            s.Use(OutdoorSurface.PaintedMetal, 1, g);
            const int blades = 16;
            for (int i = 0; i < blades; i++)
            {
                float a = i * 360f / blades;
                var q = Quaternion.Euler(0f, 0f, a);
                s.Box(q * V(0f, 0.86f, 0f) + V(0f, top + 0.25f, -0.46f), V(0.3f, 0.86f, 0.012f), q * Quaternion.Euler(0f, 24f, 0f));
            }
            s.Use(OutdoorSurface.Metal, 0, g).Rod(V(0f, top + 0.25f, 0f), V(0f, top + 0.25f, 1.7f), 0.02f, 4);
            s.Use(OutdoorSurface.PaintedMetal, 1, g).Extrude(V(0f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f),
                new[] { V(-1.2f, top + 0.25f), V(-1.95f, top + 0.75f), V(-2.3f, top + 0.75f), V(-2.3f, top - 0.25f), V(-1.95f, top - 0.25f) }, 0.016f);
            s.Use(OutdoorSurface.PaintedMetal, 2, g).Box(V(0f, top + 0.25f, 2.24f), V(0.02f, 1.0f, 0.12f));
            // The well head and the round tank beside it.
            s.Use(OutdoorSurface.Metal, 0).Rod(V(0f, 0f, 0f), V(0f, top, 0f), 0.02f, 4);
            s.Use(OutdoorSurface.Stone, 3).Cyl(V(0f, 0f, 0f), 0.34f, 0.3f, 10);
            s.Use(OutdoorSurface.PaintedMetal, 1).Lathe(V(1.9f, 0f, 0.6f), P(0.85f, 0f, 0.85f, 0.8f, 0.8f, 0.8f, 0.8f, 0.1f, 0f, 0.1f), 16, 60f);
            s.Use(OutdoorSurface.Water, 4).Disc(V(1.9f, 0.68f, 0.6f), 0.8f, 16);
            s.Use(OutdoorSurface.Metal, 0).Pipe(0.03f, 5, 2, V(0.2f, 0.3f, 0.06f), V(0.7f, 0.95f, 0.22f), V(1.2f, 0.95f, 0.38f));
            return s.Bake("windmill");
        }

        /// <summary>
        /// A farm tractor (front to +Z): tall ribbed rear wheels, small front ones, the bonnet with its exhaust stack and
        /// an open cab under a roof. Palette: 0 paint, 1 rubber, 2 wheel centre, 3 dark, 4 glass, 5 seat, 6 lamp.
        /// </summary>
        internal static OutdoorModel GrainBin()=>SiloModel();
        internal static OutdoorModel Bale()=>HayBaleModel();

        internal static OutdoorModel TractorModel(bool articulated=false)
        {
            string key=articulated?"tractor_drive":"tractor";
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(TractorPaints[0], CRubber, Hex("#F2C230"), CMetalDark, CGlass, Hex("#2B2B30"), Hex("#FFF1B8"), Hex("#E34224"));
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.RBox(V(0f, 1.18f, 0.85f), V(0.78f, 0.62f, 1.7f), 0.1f, 2);                                 // bonnet
            s.RBox(V(0f, 0.95f, -0.45f), V(0.9f, 0.5f, 1.1f), 0.08f);                                     // transmission and platform
            for (int k = -1; k <= 1; k += 2) s.RBox(V(k * 0.74f, 1.42f, -0.72f), V(0.5f, 0.07f, 1.3f), 0.03f, Quaternion.Euler(-8f, 0f, 0f));   // mudguards
            s.RBox(V(0f, 2.5f, -0.6f), V(1.5f, 0.09f, 1.5f), 0.04f);                                      // cab roof
            s.Use(OutdoorSurface.Metal, 3);
            foreach (float cz in new[] { -1.22f, 0.05f })
                for (int k = -1; k <= 1; k += 2) s.Rod(V(k * 0.62f, 1.45f, cz), V(k * 0.66f, 2.48f, cz + (cz > 0f ? -0.1f : 0.06f)), 0.03f, 5);
            s.Box(V(0f, 1.18f, 1.71f), V(0.6f, 0.46f, 0.02f));                                            // radiator grille
            s.RBox(V(0f, 0.62f, 1.4f), V(0.5f, 0.2f, 0.6f), 0.04f);                                       // front axle beam
            s.Rod(V(0.26f, 1.48f, 1.0f), V(0.26f, 2.3f, 1.0f), 0.04f, 6);                                 // exhaust stack
            s.Rod(V(0.26f, 2.3f, 1.0f), V(0.26f, 2.42f, 0.94f), 0.05f, 6);
            if(!articulated)
            {
                s.Rod(V(0f, 1.3f, -0.1f), V(0f, 1.62f, -0.34f), 0.02f, 5);                                    // steering column
                s.Torus(V(0f, 1.64f, -0.36f), Quaternion.Euler(-52f, 0f, 0f), 0.17f, 0.018f, 12, 4);
                s.RBox(V(0f, 0.72f, -1.5f), V(0.3f, 0.08f, 0.4f), 0.02f);                                     // drawbar
                s.Use(OutdoorSurface.Fabric, 5);
                s.RBox(V(0f, 1.3f, -0.8f), V(0.5f, 0.1f, 0.46f), 0.04f);
                s.RBox(V(0f, 1.56f, -1.02f), V(0.5f, 0.46f, 0.09f), 0.04f, Quaternion.Euler(-10f, 0f, 0f));
            }
            else
            {
                for(int i=-2;i<=2;i++)
                    s.Use(OutdoorSurface.PaintedMetal,0).Box(V(i*.24f,2.552f,-.6f),V(.083f,.024f,1.27f));
                foreach(int side in new[]{-1,1})
                {
                    s.Use(OutdoorSurface.Metal,3).Box(V(side*.73f,1.38f,-1.4f),V(.41f,.18f,.13f));
                    s.Use(OutdoorSurface.Lamp,7).RBox(V(side*.73f,1.38f,-1.49f),V(.29f,.11f,.06f),.021f);
                    s.Use(OutdoorSurface.Metal,3).Rod(V(side*.63f,2.3f,0),V(side*.98f,2.18f,0),.021f);
                    s.RBox(V(side*.99f,2.12f,0),V(.18f,.25f,.056f),.025f);
                    s.Use(OutdoorSurface.Glass,4).Box(V(side*.99f,2.12f,-.041f),V(.14f,.21f,.017f));
                    s.Use(OutdoorSurface.Metal,3).Box(V(side*.65f,.71f,.37f),V(.4f,.045f,.31f));
                }
                s.Use(OutdoorSurface.Lamp,2).Cyl(V(.52f,2.55f,-1.07f),.083f,.132f,10);
                s.Use(OutdoorSurface.PaintedMetal,0).RBox(V(0,1.16f,-1.09f),V(.92f,.45f,.24f),.048f);
                s.Use(OutdoorSurface.Lamp,6).Box(V(0,1.19f,-1.23f),V(.34f,.13f,.02f));
            }
            s.Use(OutdoorSurface.Glass, 4).Box(V(0f, 1.95f, 0.0f), V(1.2f, 0.9f, 0.02f), Quaternion.Euler(-6f, 0f, 0f));
            s.Use(OutdoorSurface.Lamp, 6);
            for (int k = -1; k <= 1; k += 2) s.Ball(V(k * 0.26f, 1.36f, 1.71f), V(0.07f, 0.07f, 0.03f), 1);
            for (int k = -1; k <= 1; k += 2)
            {
                // Rear wheel with its lugs, then the front one.
                Vector3 rear = V(k * 0.78f, 0.78f, -0.72f), front = V(k * 0.6f, 0.44f, 1.4f);
                int backWheel=articulated?s.Group(rear,OutdoorMotion.None,0):0;
                int frontWheel=articulated?s.Group(front,OutdoorMotion.None,0):0;
                s.Use(OutdoorSurface.Rubber, 1,backWheel).Torus(rear, OutdoorSculpt.Along(Vector3.right), 0.54f, 0.24f, 18, 7, 1.25f);
                for (int i = 0; i < 14; i++)
                {
                    var q = Quaternion.Euler(i * 360f / 14f, 0f, 0f);
                    s.Box(rear + q * V(0f, 0.76f, 0f), V(0.44f, 0.06f, 0.09f), q * Quaternion.Euler(0f, k * 22f, 0f));
                }
                s.Use(OutdoorSurface.PaintedMetal, 2,backWheel).Drum(rear + Vector3.right * (k * 0.05f), Vector3.right, 0.36f, 0.3f, 14);
                s.Use(OutdoorSurface.Metal, 3,backWheel).Drum(rear + Vector3.right * (k * 0.2f), Vector3.right, 0.1f, 0.06f, 8);
                s.Use(OutdoorSurface.Rubber, 1,frontWheel).Torus(front, OutdoorSculpt.Along(Vector3.right), 0.3f, 0.14f, 14, 6, 1.15f);
                s.Use(OutdoorSurface.PaintedMetal, 2,frontWheel).Drum(front + Vector3.right * (k * 0.03f), Vector3.right, 0.2f, 0.18f, 12);
            }
            return s.Bake(key);
        }

        /// <summary>A round bale lying on its side, bound with twine. Palette: 0 hay, 1 hay in shade, 2 twine.</summary>
        static OutdoorModel HayBaleModel()
        {
            if (OutdoorModel.TryGet("hay_bale", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CHay, CHayDark, Hex("#EADFC6"));
            const float r = 0.62f, len = 1.25f;
            s.Use(OutdoorSurface.Ground, 0).Lathe(V(-len * 0.5f, r, 0f), OutdoorSculpt.Along(Vector3.right),
                P(0f, 0f, r * 0.9f, 0f, r, 0.07f, r, len - 0.07f, r * 0.9f, len, 0f, len), 16, 50f);
            s.Use(OutdoorSurface.Ground, 1);
            for (int k = -1; k <= 1; k += 2)
                for (int ring = 1; ring <= 3; ring++) s.Torus(V(k * (len * 0.5f + 0.002f), r, 0f), OutdoorSculpt.Along(Vector3.right), r * ring * 0.26f, 0.012f, 14, 3);
            s.Use(OutdoorSurface.Fabric, 2);
            foreach (float x in new[] { -0.34f, 0f, 0.34f }) s.Torus(V(x, r, 0f), OutdoorSculpt.Along(Vector3.right), r + 0.004f, 0.008f, 16, 3);
            return s.Bake("hay_bale");
        }

        /// <summary>The scarecrow: a cross of poles in an old shirt, straw at the cuffs, a sack for a head and a hat. Palette: 0 pole, 1 shirt, 2 trousers, 3 straw, 4 sack, 5 hat.</summary>
        static OutdoorModel ScarecrowModel()
        {
            if (OutdoorModel.TryGet("scarecrow", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[1], SkiPaints[0], Hex("#4A6A8E"), CStraw, Hex("#D9C29A"), Hex("#8A6B45"));
            s.Use(OutdoorSurface.Wood, 0).Rod(V(0f, 0f, 0f), V(0f, 1.9f, 0f), 0.035f, 6);
            s.Rod(V(-0.85f, 1.45f, 0f), V(0.85f, 1.45f, 0f), 0.03f, 6);
            int g = s.Group(V(0f, 1.5f, 0f), OutdoorMotion.Sway, 1.0f);
            s.Use(OutdoorSurface.Fabric, 1, g);
            s.RBox(V(0f, 1.18f, 0f), V(0.5f, 0.7f, 0.24f), 0.08f, 2);
            for (int k = -1; k <= 1; k += 2) s.RBox(V(k * 0.5f, 1.43f, 0f), V(0.56f, 0.2f, 0.2f), 0.07f, Quaternion.Euler(0f, 0f, -k * 6f), 2);
            s.Use(OutdoorSurface.Fabric, 2, g);
            for (int k = -1; k <= 1; k += 2) s.RBox(V(k * 0.13f, 0.6f, 0f), V(0.2f, 0.56f, 0.2f), 0.06f);
            s.Use(OutdoorSurface.Ground, 3, g);
            var rng = new Rng(91);
            for (int k = -1; k <= 1; k += 2)
            {
                Tuft(s, V(k * 0.8f, 1.43f, 0f) , 0.22f, 6, ref rng);
                s.Cone(V(k * 0.13f, 0.14f, 0f), 0.14f, 0.07f, 0.2f, 6);
            }
            s.Cone(V(0f, 1.5f, 0f), 0.16f, 0.1f, 0.08f, 8);
            s.Use(OutdoorSurface.Fabric, 4, g).Ball(V(0f, 1.74f, 0f), V(0.17f, 0.19f, 0.17f), 2);
            s.Use(OutdoorSurface.Stone, 0, g);
            for (int k = -1; k <= 1; k += 2) s.Ball(V(k * 0.06f, 1.77f, -0.15f), 0.022f, 1);
            s.Use(OutdoorSurface.Ground, 5, g).Lathe(V(0f, 1.86f, 0f), P(0.38f, 0f, 0.36f, 0.02f, 0.17f, 0.04f, 0.14f, 0.2f, 0f, 0.24f), 12, 50f);
            return s.Bake("scarecrow");
        }

        /// <summary>Four metres of post-and-rail fence (along X): posts at the start and the middle, three rails. Palette: 0 timber, 1 weathered timber.</summary>
        static OutdoorModel FenceWoodModel()
        {
            if (OutdoorModel.TryGet("fence_wood", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#A9855E"), Hex("#93714D"));
            s.Use(OutdoorSurface.Wood, 1);
            foreach (float x in new[] { -2f, 0f })
            {
                s.RBox(V(x, 0.62f, 0f), V(0.13f, 1.24f, 0.13f), 0.02f);
                s.Cone(V(x, 1.24f, 0f), 0.09f, 0.02f, 0.07f, 4);
            }
            s.Use(OutdoorSurface.Wood, 0);
            for (int r = 0; r < 3; r++) s.RBox(V(0f, 0.34f + r * 0.36f, -0.075f), V(4.0f, 0.12f, 0.035f), 0.012f, Quaternion.Euler(0f, 0f, (r - 1) * 0.5f));
            return s.Bake("fence_wood");
        }

        /// <summary>
        /// A cow (head to +Z), standing or with its head down grazing. Patches of the second colour over the coat.
        /// Palette: 0 coat, 1 patches, 2 muzzle and udder, 3 hooves and eyes, 4 horn.
        /// </summary>
        static OutdoorModel CowModel(int pose)
        {
            string key = "cow_p" + pose;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CowCoats[0][0], CowCoats[0][1], Hex("#E9B7A8"), Hex("#2B2626"), Hex("#E9E0C8"));
            s.Use(OutdoorSurface.Fabric, 0);
            s.Blob(V(0f, 1.0f, 0f), V(0.36f, 0.36f, 0.86f), 2, 0.06f, 3);                                  // barrel
            s.Ball(V(0f, 1.1f, -0.62f), V(0.33f, 0.33f, 0.36f), 2);                                         // hindquarters
            s.Ball(V(0f, 1.1f, 0.6f), V(0.31f, 0.34f, 0.34f), 2);                                           // shoulders
            // Neck and head: level, or lowered to the grass.
            Vector3 neck0 = V(0f, 1.18f, 0.78f), headAt = pose == 0 ? V(0f, 1.36f, 1.22f) : V(0f, 0.42f, 1.16f);
            s.Rod(neck0, headAt, 0.2f, 0.15f, 8);
            var headRot = Quaternion.Euler(pose == 0 ? 18f : 62f, 0f, 0f);
            s.Ball(headAt + headRot * V(0f, 0f, 0.14f), V(0.15f, 0.16f, 0.27f), headRot, 2);
            s.Use(OutdoorSurface.Fabric, 2).Ball(headAt + headRot * V(0f, -0.02f, 0.36f), V(0.12f, 0.1f, 0.1f), headRot, 1);
            s.Ball(V(0f, 0.68f, -0.42f), V(0.15f, 0.11f, 0.17f), 1);                                         // udder
            s.Use(OutdoorSurface.Fabric, 0);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Ball(headAt + headRot * V(k * 0.19f, 0.07f, 0f), V(0.09f, 0.035f, 0.05f), headRot * Quaternion.Euler(0f, 0f, k * 20f), 1);   // ears
                s.Rod(V(k * 0.2f, 0.95f, 0.58f), V(k * 0.2f, 0.1f, 0.6f), 0.085f, 0.055f, 6);               // legs
                s.Rod(V(k * 0.21f, 0.95f, -0.62f), V(k * 0.21f, 0.1f, -0.66f), 0.09f, 0.055f, 6);
            }
            s.Rod(V(0f, 1.28f, -0.95f), V(0f, 0.5f, -1.04f), 0.025f, 0.018f, 5);                            // tail
            s.Use(OutdoorSurface.Fabric, 1);
            s.Ball(V(0f, 0.42f, -1.05f), V(0.04f, 0.1f, 0.04f), 1);
            s.Blob(V(0.2f, 1.12f, 0.16f), V(0.2f, 0.25f, 0.32f), 1, 0.3f, 7);                                // patches, just proud of the coat
            s.Blob(V(-0.19f, 1.14f, -0.42f), V(0.2f, 0.24f, 0.3f), 1, 0.3f, 9);
            s.Blob(V(0f, 1.3f, 0.46f), V(0.22f, 0.12f, 0.2f), 1, 0.3f, 11);
            s.Ball(headAt + headRot * V(0.08f, 0.09f, 0.12f), V(0.09f, 0.07f, 0.13f), headRot, 1);
            s.Use(OutdoorSurface.Stone, 3);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Cyl(V(k * 0.2f, 0f, 0.6f), 0.065f, 0.1f, 6);
                s.Cyl(V(k * 0.21f, 0f, -0.66f), 0.065f, 0.1f, 6);
                s.Ball(headAt + headRot * V(k * 0.125f, 0.05f, 0.2f), 0.022f, 1);
            }
            s.Use(OutdoorSurface.Stone, 4);
            for (int k = -1; k <= 1; k += 2)
                s.Rod(headAt + headRot * V(k * 0.1f, 0.13f, 0.02f), headAt + headRot * V(k * 0.2f, 0.24f, 0.06f), 0.03f, 0.008f, 5);
            return s.Bake(key);
        }

        /// <summary>A galvanized water trough (along X). Palette: 0 steel, 1 rim, 2 water.</summary>
        static OutdoorModel TroughModel()
        {
            if (OutdoorModel.TryGet("water_trough", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CGalvanized, CGalvanizedDark, Hex("#6FAFC2"));
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, 0.3f, 0f), V(2.0f, 0.58f, 0.74f), 0.16f, 2);
            s.Use(OutdoorSurface.PaintedMetal, 1).RBox(V(0f, 0.585f, 0f), V(2.06f, 0.05f, 0.8f), 0.02f);
            s.Use(OutdoorSurface.Water, 2).Flat(V(0f, 0.615f, 0f), 1.84f, 0.6f);
            return s.Bake("water_trough");
        }

        /// <summary>
        /// A market stall (the counter faces -Z): a timber table under a striped awning, with crates of apples, oranges
        /// and greens and a few pumpkins by the leg. Palette: 0 timber, 1 awning, 2 white, 3 red, 4 orange, 5 green, 6 crate.
        /// </summary>
        static OutdoorModel StallModel()
        {
            if (OutdoorModel.TryGet("market_stall", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[1], StallAwnings[0], CWhite, Hex("#D9442F"), Hex("#E8A33C"), Hex("#6FAE4F"), Hex("#8A5A3C"));
            const float w = 2.8f, d = 1.3f;
            s.Use(OutdoorSurface.Wood, 0);
            for (int k = -1; k <= 1; k += 2)
            {
                s.RBox(V(k * (w * 0.5f - 0.06f), 1.1f, d * 0.5f - 0.06f), V(0.09f, 2.2f, 0.09f), 0.015f);
                s.RBox(V(k * (w * 0.5f - 0.06f), 0.95f, -d * 0.5f + 0.06f), V(0.09f, 1.9f, 0.09f), 0.015f);
            }
            s.RBox(V(0f, 0.86f, 0f), V(w, 0.06f, d), 0.015f);
            s.RBox(V(0f, 0.5f, -d * 0.5f + 0.03f), V(w - 0.1f, 0.66f, 0.03f), 0.01f);
            // Awning: red and white stripes sloping to the front, with a scalloped valance.
            var slope = Quaternion.Euler(-11f, 0f, 0f);
            int stripes = 8;
            for (int i = 0; i < stripes; i++)
            {
                float x = -w * 0.5f - 0.1f + (i + 0.5f) * (w + 0.2f) / stripes;
                s.Use(OutdoorSurface.Fabric, i % 2 == 0 ? 1 : 2);
                s.Box(V(x, 2.08f, -0.05f), V((w + 0.2f) / stripes, 0.03f, d + 0.5f), slope);
                s.Box(V(x, 1.85f, -d * 0.5f - 0.29f), V((w + 0.2f) / stripes, 0.2f, 0.02f));
            }
            // Crates tilted towards the customer.
            var tip = Quaternion.Euler(-14f, 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.9f + i * 0.9f;
                s.Use(OutdoorSurface.Wood, 6).RBox(V(x, 1.0f, -0.1f), V(0.78f, 0.2f, 0.8f), 0.02f, tip);
                s.Use(OutdoorSurface.Plastic, 3 + i);
                for (int a = 0; a < 3; a++)
                    for (int b = 0; b < 3; b++)
                        s.Ball(V(x - 0.24f + a * 0.24f, 1.12f + b * 0.058f, -0.34f + b * 0.24f), i == 2 ? V(0.13f, 0.07f, 0.12f) : V(0.1f, 0.1f, 0.1f), 1);
            }
            s.Use(OutdoorSurface.Plastic, 4);
            s.Ball(V(-1.0f, 0.2f, -0.95f), V(0.24f, 0.2f, 0.24f), 2);
            s.Ball(V(-0.56f, 0.15f, -1.02f), V(0.18f, 0.15f, 0.18f), 2);
            s.Use(OutdoorSurface.Wood, 6).RBox(V(0.9f, 0.16f, -0.98f), V(0.6f, 0.32f, 0.45f), 0.02f);
            return s.Bake("market_stall");
        }
    }
}
