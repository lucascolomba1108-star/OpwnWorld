using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The seaside: the lighthouse at the head of the pier, the lifeguards' hut on stilts, sailing and fishing boats,
    /// thatched kiosks, a rack of surfboards, the beach volleyball net and the buoys out in the bay.
    /// Boats and buoys float: their waterline is at <see cref="WorldBuilder.SeaLevel"/>, below the ground they are placed
    /// on. Boats lie along X with the bow to +X.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color[] HullPaints = { Hex("#2F5F9A"), Hex("#C8443A"), Hex("#2F8F86"), Hex("#E0A52E"), Hex("#3E4A5E") };
        static readonly Color[] BoardPaints = { Hex("#F2C230"), Hex("#2FA3B0"), Hex("#E8795B"), Hex("#F4F1E6"), Hex("#3E9A62"), Hex("#D9567A") };
        static readonly Color CThatch = Hex("#D8B66A"), CThatchDark = Hex("#B8934A"), CSail = Hex("#FBF7EC"), CBuoyRed = Hex("#D9442F"), CNet = Hex("#3F7A6A");
        const float Sea = WorldBuilder.SeaLevel;

        static bool BuildBeach(Transform root, string type, float x, float z)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "lighthouse":
                    LighthouseModel().Spawn(root, new[] { CWhite, CBuoyRed, CStoneDark, CGlass, CMetalDark, LampGlassOn });
                    return true;
                case "lifeguard_tower":
                    LifeguardModel().Spawn(root, new[] { Hex("#F4EFE2"), CBuoyRed, Woods[1], CMetal, Hex("#F2C230") });
                    return true;
                case "sailboat":
                    SailboatModel().Spawn(root, new[] { CWhite, Pick(HullPaints, h), Woods[0], CSail, CMetal }, 1f, 0f, h * 6f);
                    return true;
                case "fishing_boat":
                    FishingBoatModel().Spawn(root, new[] { Pick(HullPaints, h2), CWhite, Woods[1], CNet, CGlass, Hex("#E8612C") }, 1f, 0f, h * 6f);
                    return true;
                case "beach_kiosk":
                    KioskModel().Spawn(root, new[] { Woods[1], CThatch, CThatchDark, Pick(BoardPaints, h), CMetal, CWhite });
                    return true;
                case "surf_rack":
                    SurfRackModel().Spawn(root, new[] { Woods[1], Pick(BoardPaints, h), Pick(BoardPaints, h + 0.21f), Pick(BoardPaints, h + 0.43f), Pick(BoardPaints, h + 0.67f), CWhite });
                    return true;
                case "volley_net":
                    VolleyModel().Spawn(root, new[] { Woods[2], CNetWhite, Hex("#2F74C0"), Hex("#F2C230") });
                    return true;
                case "buoy":
                    BuoyModel().Spawn(root, new[] { h < 0.5f ? CBuoyRed : Hex("#3E9A62"), CWhite, CMetalDark, LampGlassOn }, 1f, h * 360f, h * 6f);
                    return true;
            }
            return false;
        }

        static bool BeachBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "lighthouse": center = new Vector3(0f, 6.5f, 0f); size = new Vector3(3.2f, 13f, 3.2f); return true;
                case "lifeguard_tower": center = new Vector3(0f, 1.9f, 0f); size = new Vector3(2.6f, 3.8f, 3.4f); return true;
                case "sailboat": center = new Vector3(0f, 2.6f, 0f); size = new Vector3(5.2f, 6.2f, 1.8f); return true;
                case "fishing_boat": center = new Vector3(0f, 0.8f, 0f); size = new Vector3(4.2f, 2.4f, 1.7f); return true;
                case "beach_kiosk": center = new Vector3(0f, 1.7f, 0f); size = new Vector3(4.2f, 3.4f, 4.2f); return true;
                case "surf_rack": center = new Vector3(0f, 1.1f, 0f); size = new Vector3(3.4f, 2.2f, 1.0f); return true;
                case "volley_net": center = new Vector3(0f, 1.2f, 0f); size = new Vector3(1.0f, 2.4f, 7.6f); return true;
                case "buoy": center = new Vector3(0f, 0.4f, 0f); size = new Vector3(1.0f, 1.8f, 1.0f); return true;
            }
            return false;
        }

        /// <summary>White tower with two red bands, a railed gallery and the lantern. Palette: 0 white, 1 red, 2 stone, 3 glass, 4 iron, 5 lamp.</summary>
        static OutdoorModel LighthouseModel()
        {
            if (OutdoorModel.TryGet("lighthouse", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, CBuoyRed, CStoneDark, CGlass, CMetalDark, LampGlassOn);
            s.Use(OutdoorSurface.Stone, 2).Lathe(Vector3.zero, P(0f, 0f, 1.6f, 0f, 1.6f, 0.55f, 1.42f, 0.8f, 0f, 0.8f), 20);
            // The shaft tapers from 1.3 m to 0.82 m of radius over 9.4 m, in four bands.
            float R(float y) => Mathf.Lerp(1.3f, 0.82f, (y - 0.8f) / 9.4f);
            float[] cuts = { 0.8f, 3.2f, 5.5f, 7.9f, 10.2f };
            for (int k = 0; k < 4; k++)
                s.Use(OutdoorSurface.Stone, k % 2 == 0 ? 0 : 1).Lathe(Vector3.zero, P(R(cuts[k]), cuts[k], R(cuts[k + 1]), cuts[k + 1]), 20);
            s.Use(OutdoorSurface.Wood, 4).RBox(V(0f, 1.75f, -1.24f), V(0.8f, 1.8f, 0.14f), 0.03f);                       // the door, facing the pier
            s.Use(OutdoorSurface.Stone, 2).RBox(V(0f, 0.86f, -1.5f), V(1.2f, 0.12f, 0.5f), 0.03f);
            for (int k = 0; k < 3; k++)
            {
                float y = 4.2f + k * 2.3f, r = R(y);
                s.Use(OutdoorSurface.Glass, 3).Box(V(0f, y, -r + 0.02f), V(0.42f, 0.7f, 0.1f));
                s.Use(OutdoorSurface.Stone, 2).Box(V(0f, y - 0.4f, -r - 0.02f), V(0.56f, 0.07f, 0.14f));
            }
            // Gallery, railing, lantern room and roof.
            s.Use(OutdoorSurface.Stone, 2).Lathe(Vector3.zero, P(0.82f, 10.2f, 1.35f, 10.32f, 1.35f, 10.46f, 0f, 10.46f), 20);
            s.Use(OutdoorSurface.Metal, 4);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f;
                s.Rod(V(Mathf.Cos(a) * 1.28f, 10.46f, Mathf.Sin(a) * 1.28f), V(Mathf.Cos(a) * 1.28f, 11.3f, Mathf.Sin(a) * 1.28f), 0.025f, 4);
            }
            s.Torus(V(0f, 11.3f, 0f), Quaternion.identity, 1.28f, 0.03f, 20, 4);
            s.Torus(V(0f, 10.9f, 0f), Quaternion.identity, 1.28f, 0.02f, 20, 4);
            s.Use(OutdoorSurface.Stone, 0).Cyl(V(0f, 10.46f, 0f), 0.72f, 0.35f, 16);
            s.Use(OutdoorSurface.Glass, 3).Cyl(V(0f, 10.81f, 0f), 0.68f, 1.25f, 16);
            s.Use(OutdoorSurface.Metal, 4);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                s.Rod(V(Mathf.Cos(a) * 0.69f, 10.81f, Mathf.Sin(a) * 0.69f), V(Mathf.Cos(a) * 0.69f, 12.06f, Mathf.Sin(a) * 0.69f), 0.03f, 4);
            }
            s.Use(OutdoorSurface.Lamp, 5).Ball(V(0f, 11.45f, 0f), V(0.3f, 0.42f, 0.3f));
            s.Use(OutdoorSurface.PaintedMetal, 1).Lathe(Vector3.zero, P(0.95f, 12.06f, 0.9f, 12.16f, 0.12f, 12.95f, 0f, 12.95f), 16);
            s.Use(OutdoorSurface.Metal, 4).Ball(V(0f, 13.05f, 0f), 0.13f);
            s.Rod(V(0f, 13.1f, 0f), V(0f, 13.7f, 0f), 0.02f, 4);
            return s.Bake("lighthouse");
        }

        /// <summary>Lifeguards' hut on stilts with a ramp to the sand, a flag and a ring buoy. Palette: 0 painted boards, 1 red, 2 timber, 3 metal, 4 flag.</summary>
        static OutdoorModel LifeguardModel()
        {
            if (OutdoorModel.TryGet("lifeguard_tower", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#F4EFE2"), CBuoyRed, Woods[1], CMetal, Hex("#F2C230"));
            s.Use(OutdoorSurface.Wood, 2);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    s.Rod(V(sx * 1.05f, 0f, sz * 1.05f), V(sx * 0.95f, 1.6f, sz * 0.95f), 0.07f, 6);
                    s.Rod(V(sx * 1.02f, 0.5f, sz * 1.02f), V(-sx * 0.97f, 1.4f, sz * 0.97f), 0.035f, 4);     // cross braces
                }
            s.Box(V(0f, 1.65f, -0.1f), V(2.3f, 0.1f, 2.6f));                                                  // the platform, with a porch in front
            // The ramp down to the sand, with cleats.
            s.Box(V(0f, 0.82f, -2.25f), V(0.9f, 0.06f, 2.6f), Quaternion.Euler(-39f, 0f, 0f));
            for (int k = 0; k < 6; k++) s.Box(V(0f, 0.25f + k * 0.27f, -2.95f + k * 0.33f), V(0.9f, 0.04f, 0.05f), Quaternion.Euler(-39f, 0f, 0f));
            // The hut.
            s.Use(OutdoorSurface.Wood, 0).Box(V(0f, 2.5f, 0.3f), V(2.0f, 1.6f, 1.7f));
            s.Use(OutdoorSurface.PaintedMetal, 1).Box(V(0f, 2.15f, -0.56f), V(2.02f, 0.9f, 0.04f));           // red board under the window
            s.Use(OutdoorSurface.Glass, 3).Box(V(0f, 2.9f, -0.56f), V(1.5f, 0.55f, 0.03f));
            s.Use(OutdoorSurface.Wood, 0).Box(V(0f, 2.9f, -0.57f), V(0.06f, 0.55f, 0.04f));
            s.Use(OutdoorSurface.PaintedMetal, 1).Box(V(0f, 3.42f, 0.05f), V(2.5f, 0.08f, 2.8f), Quaternion.Euler(8f, 0f, 0f));   // the roof oversails the porch
            // Railing round the porch.
            s.Use(OutdoorSurface.Wood, 0);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                s.Box(V(sx * 1.1f, 2.15f, -0.95f), V(0.07f, 0.9f, 0.07f));
                s.Box(V(sx * 1.1f, 2.15f, -1.35f), V(0.07f, 0.9f, 0.07f));
                s.Box(V(sx * 1.1f, 2.56f, -0.95f), V(0.06f, 0.07f, 0.9f));
                s.Box(V(sx * 0.8f, 2.56f, -1.36f), V(0.66f, 0.07f, 0.06f));
            }
            // Ring buoy on the wall and the flag.
            s.Use(OutdoorSurface.Plastic, 1).Torus(V(0.72f, 2.2f, -0.6f), Quaternion.Euler(90f, 0f, 0f), 0.2f, 0.06f, 12, 6);
            s.Use(OutdoorSurface.Metal, 3).Rod(V(-1.0f, 3.3f, 0.9f), V(-1.0f, 4.6f, 0.9f), 0.02f, 4);
            int g = s.Group(V(-1.0f, 4.4f, 0.9f), OutdoorMotion.Flutter, 5f);
            s.Use(OutdoorSurface.Fabric, 4, g).Box(V(0.28f, 0f, 0f), V(0.56f, 0.36f, 0.015f));
            return s.Bake("lifeguard_tower");
        }

        /// <summary>Sloop with main sail and jib set, rocking on the swell. Palette: 0 white, 1 hull paint, 2 deck, 3 sail, 4 metal.</summary>
        static OutdoorModel SailboatModel()
        {
            if (OutdoorModel.TryGet("sailboat", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, HullPaints[0], Woods[0], CSail, CMetal);
            int g = s.Group(V(0f, Sea, 0f), OutdoorMotion.Sway, 1.6f);
            s.Use(OutdoorSurface.PaintedMetal, 1, g);
            float top = Sea + 0.86f;
            s.Ball(V(0f, Sea + 0.3f, 0f), V(2.4f, 0.62f, 0.72f), 3);
            s.Use(OutdoorSurface.PaintedMetal, 0, g).Ball(V(0f, Sea + 0.62f, 0f), V(2.41f, 0.24f, 0.735f), 3);
            s.Use(OutdoorSurface.Wood, 2, g).Ball(V(0f, Sea + 0.8f, 0f), V(2.23f, 0.08f, 0.65f), 3);
            s.Use(OutdoorSurface.PaintedMetal, 0, g).RBox(V(-0.25f, top + 0.16f, 0f), V(1.5f, 0.36f, 0.8f), 0.1f, 2);       // cabin
            s.Use(OutdoorSurface.Glass, 4, g);
            for (int side = -1; side <= 1; side += 2)
                for (int k = 0; k < 2; k++) s.Box(V(-0.55f + k * 0.6f, top + 0.2f, side * 0.405f), V(0.36f, 0.14f, 0.02f));
            s.Use(OutdoorSurface.Metal, 4, g);
            s.Rod(V(0.45f, top, 0f), V(0.45f, top + 5.4f, 0f), 0.035f, 0.02f, 6);                                         // mast
            s.Rod(V(0.45f, top + 0.75f, 0f), V(-1.95f, top + 0.7f, 0f), 0.025f, 5);                                       // boom
            s.Rod(V(0.45f, top + 5.3f, 0f), V(2.3f, top + 0.05f, 0f), 0.008f, 3);                                         // forestay
            s.Rod(V(0.45f, top + 5.3f, 0f), V(-2.25f, top + 0.05f, 0f), 0.008f, 3);
            s.Rod(V(-1.9f, top - 0.05f, 0f), V(-1.9f, top + 0.5f, 0f), 0.015f, 4);                                        // tiller post
            s.Use(OutdoorSurface.Fabric, 3, g);
            s.Extrude(V(0f, 0f, 0f), Quaternion.identity, new[] { new Vector2(0.38f, top + 0.85f), new Vector2(-1.85f, top + 0.85f), new Vector2(0.38f, top + 5.15f) }, 0.025f);
            s.Extrude(V(0f, 0f, 0.02f), Quaternion.identity, new[] { new Vector2(0.6f, top + 0.5f), new Vector2(2.1f, top + 0.35f), new Vector2(0.55f, top + 4.6f) }, 0.02f);
            return s.Bake("sailboat");
        }

        /// <summary>Open wooden boat with a wheelhouse, nets, crates and floats. Palette: 0 hull paint, 1 white, 2 timber, 3 net, 4 glass, 5 floats.</summary>
        static OutdoorModel FishingBoatModel()
        {
            if (OutdoorModel.TryGet("fishing_boat", out var model)) return model;
            var s = new OutdoorSculpt().Palette(HullPaints[1], CWhite, Woods[1], CNet, CGlass, Hex("#E8612C"));
            int g = s.Group(V(0f, Sea, 0f), OutdoorMotion.Sway, 2.2f);
            float top = Sea + 0.86f;
            s.Use(OutdoorSurface.PaintedMetal, 0, g).Ball(V(0f, Sea + 0.3f, 0f), V(1.9f, 0.62f, 0.75f), 3);
            s.Use(OutdoorSurface.PaintedMetal, 1, g).Ball(V(0f, Sea + 0.62f, 0f), V(1.91f, 0.24f, 0.765f), 3);
            s.Use(OutdoorSurface.Wood, 2, g).Ball(V(0f, Sea + 0.8f, 0f), V(1.76f, 0.08f, 0.68f), 3);
            // Wheelhouse aft.
            s.Use(OutdoorSurface.PaintedMetal, 1, g).RBox(V(-0.85f, top + 0.5f, 0f), V(0.9f, 1.0f, 0.85f), 0.05f);
            s.Use(OutdoorSurface.PaintedMetal, 0, g).RBox(V(-0.85f, top + 1.04f, 0f), V(1.1f, 0.08f, 1.0f), 0.03f);
            s.Use(OutdoorSurface.Glass, 4, g).Box(V(-0.39f, top + 0.68f, 0f), V(0.02f, 0.34f, 0.62f));
            for (int side = -1; side <= 1; side += 2) s.Box(V(-0.85f, top + 0.68f, side * 0.43f), V(0.5f, 0.3f, 0.02f));
            // Mast with a boom, a pile of net, two crates and floats along the gunwale.
            s.Use(OutdoorSurface.Wood, 2, g).Rod(V(0.35f, top, 0f), V(0.35f, top + 2.1f, 0f), 0.04f, 6);
            s.Rod(V(0.35f, top + 1.5f, 0f), V(1.5f, top + 1.9f, 0f), 0.025f, 5);
            s.Use(OutdoorSurface.Fabric, 3, g).Blob(V(1.05f, top + 0.1f, 0.05f), V(0.42f, 0.2f, 0.34f), 2, 0.3f, 1411, 0.3f);
            s.Use(OutdoorSurface.Wood, 2, g).Box(V(0.2f, top + 0.14f, 0.28f), V(0.4f, 0.26f, 0.3f));
            s.Box(V(0.22f, top + 0.14f, -0.26f), V(0.4f, 0.26f, 0.3f), Quaternion.Euler(0f, 14f, 0f));
            s.Use(OutdoorSurface.Plastic, 5, g);
            for (int k = 0; k < 4; k++) s.Ball(V(-0.3f + k * 0.45f, Sea + 0.72f, 0.7f - Mathf.Abs(k - 1.5f) * 0.03f), 0.1f, 1);
            for(int side=-1;side<=1;side+=2)
            {
                for(int j=0;j<5;j++)
                {
                    float x=-1.22f+.6f*j;
                    float z=side*(.678f-.126f*x*x);
                    s.Use(OutdoorSurface.Metal,1,g).Rod(V(x,Sea+.724f,z),V(x,Sea+1.105f,z),.018f,5);
                    if(j!=0) s.Rod(V(x-.6f,Sea+1.105f,side*(.678f-.126f*(x-.6f)*(x-.6f))),V(x,Sea+1.105f,z),.015f,5);
                }
                s.Use(OutdoorSurface.Plastic,5,g).Torus(V(-.86f,top+.294f,side*.443f),Quaternion.Euler(90,0,0),.154f,.045f,16,6);
            }
            for(int j=0;j<3;j++) s.Use(OutdoorSurface.Wood,2,g).Torus(V(1.22f,top+.028f+j*.026f,0),Quaternion.identity,.168f,.018f,18,4);
            return s.Bake("fishing_boat");
        }

        /// <summary>Round thatched kiosk: a counter, six posts, a two-tier palm roof, stools and a painted board. Palette: 0 timber, 1 thatch, 2 dark thatch, 3 paint, 4 metal, 5 white.</summary>
        static OutdoorModel KioskModel()
        {
            if (OutdoorModel.TryGet("beach_kiosk", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[1], CThatch, CThatchDark, BoardPaints[1], CMetal, CWhite);
            s.Use(OutdoorSurface.Wood, 0).Lathe(Vector3.zero, P(1.25f, 0f, 1.25f, 1.0f, 1.42f, 1.0f, 1.42f, 1.08f, 1.05f, 1.08f, 1.05f, 0f), 16, 30f);
            s.Use(OutdoorSurface.PaintedMetal, 3).Lathe(Vector3.zero, P(1.27f, 0.2f, 1.27f, 0.8f), 16);
            s.Use(OutdoorSurface.Wood, 0);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + 0.5f;
                s.Rod(V(Mathf.Cos(a) * 1.3f, 1.0f, Mathf.Sin(a) * 1.3f), V(Mathf.Cos(a) * 1.3f, 2.3f, Mathf.Sin(a) * 1.3f), 0.06f, 6);
            }
            s.Rod(V(0f, 0f, 0f), V(0f, 3.5f, 0f), 0.07f, 6);
            s.Use(OutdoorSurface.Foliage, 2).Lathe(Vector3.zero, Quaternion.identity, P(2.15f, 2.02f, 1.2f, 2.7f, 1.18f, 2.62f, 2.1f, 1.96f), 18, 50f, 360f, true);
            s.Use(OutdoorSurface.Foliage, 1).Lathe(Vector3.zero, P(1.45f, 2.55f, 0.1f, 3.55f, 0f, 3.55f), 18, 50f);
            // Bottles on the counter, stools on the sand and the board with the day's prices.
            s.Use(OutdoorSurface.Glass, 5);
            for (int k = 0; k < 4; k++) s.Cyl(V(-0.5f + k * 0.33f, 1.08f, -1.18f + Mathf.Abs(k - 1.5f) * 0.05f), 0.045f, 0.24f, 6);
            for (int k = -1; k <= 1; k++)
            {
                float a = -Mathf.PI / 2f + k * 0.62f;
                var p = V(Mathf.Cos(a) * 1.95f, 0f, Mathf.Sin(a) * 1.95f);
                s.Use(OutdoorSurface.Metal, 4).Rod(p, p + V(0f, 0.7f, 0f), 0.03f, 5);
                s.Use(OutdoorSurface.Wood, 0).Cyl(p + V(0f, 0.7f, 0f), 0.19f, 0.06f, 10);
            }
            s.Use(OutdoorSurface.Wood, 0).Box(V(1.75f, 0.7f, -1.3f), V(0.06f, 1.4f, 0.06f));
            s.Use(OutdoorSurface.PaintedMetal, 3).Box(V(1.75f, 1.15f, -1.34f), V(0.7f, 0.5f, 0.04f));
            s.Use(OutdoorSurface.PaintedMetal, 5);
            for (int k = 0; k < 3; k++) s.Box(V(1.75f, 1.28f - k * 0.13f, -1.365f), V(0.5f - k * 0.08f, 0.035f, 0.01f));
            var rng=new Rng(304);
            for(int j=0;j<60;j++)
            {
                float a=j*Mathf.PI/30;
                var dir=V(Mathf.Cos(a),0,Mathf.Sin(a));
                s.Use(OutdoorSurface.Foliage,1+j%2).Rod(dir*1.19f+V(0,2.72f,0),dir*2.19f+V(0,rng.Range(1.83f,2.03f),0),.048f,.02f,3,false);
                s.Rod(dir*.11f+V(0,3.55f,0),dir*1.48f+V(0,2.53f,0),.026f,.041f,3,false);
                if(j%4==0) s.Use(OutdoorSurface.Wood,0).Rod(dir*1.266f+V(0,.08f,0),dir*1.266f+V(0,1,0),.034f,5);
            }
            return s.Bake("beach_kiosk");
        }

        /// <summary>Timber rack with five surfboards leaning on it. Palette: 0 timber, 1-4 boards, 5 stripe.</summary>
        static OutdoorModel SurfRackModel()
        {
            if (OutdoorModel.TryGet("surf_rack", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[1], BoardPaints[0], BoardPaints[1], BoardPaints[2], BoardPaints[3], CWhite);
            s.Use(OutdoorSurface.Wood, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(V(side * 1.5f, 0.7f, 0.15f), V(0.09f, 1.4f, 0.09f));
                s.Box(V(side * 1.5f, 0.05f, 0f), V(0.09f, 0.1f, 0.8f));
            }
            s.Box(V(0f, 1.3f, 0.15f), V(3.1f, 0.08f, 0.08f));
            s.Box(V(0f, 0.3f, 0.1f), V(3.1f, 0.06f, 0.06f));
            for (int k = 0; k < 5; k++)
            {
                float x = -1.2f + k * 0.6f, len = 0.95f + (k % 3) * 0.1f;
                var lean = Quaternion.Euler(-11f, 0f, (k - 2) * 1.5f);
                s.Use(OutdoorSurface.Plastic, 1 + k % 4).Ball(V(x, len + 0.03f, -0.07f), V(0.25f, len, 0.035f), lean, 2);
                s.Use(OutdoorSurface.Plastic, 5).Box(V(x, len + 0.03f, -0.105f), V(0.035f, len * 1.7f, 0.012f), lean);
            }
            return s.Bake("surf_rack");
        }

        /// <summary>Beach volleyball: two posts, the net across (along Z), rope lines pegged in the sand and a ball. Palette: 0 timber, 1 net, 2 tape, 3 ball.</summary>
        static OutdoorModel VolleyModel()
        {
            if (OutdoorModel.TryGet("volley_net", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[2], CNetWhite, Hex("#2F74C0"), Hex("#F2C230"));
            s.Use(OutdoorSurface.Wood, 0);
            for (int side = -1; side <= 1; side += 2) s.Rod(V(0f, 0f, side * 3.5f), V(0f, 2.5f, side * 3.5f), 0.06f, 8);
            s.Use(OutdoorSurface.Fabric, 2).Box(V(0f, 2.4f, 0f), V(0.03f, 0.07f, 7.0f));
            s.Box(V(0f, 1.5f, 0f), V(0.03f, 0.05f, 7.0f));
            s.Use(OutdoorSurface.Fabric, 1);
            for (int k = 0; k <= 28; k++) s.Box(V(0f, 1.95f, -3.5f + k * 0.25f), V(0.012f, 0.86f, 0.012f));
            for (int k = 1; k < 4; k++) s.Box(V(0f, 1.5f + k * 0.225f, 0f), V(0.012f, 0.012f, 7.0f));
            // The court: 12 x 6 of sand marked with blue tape.
            s.Use(OutdoorSurface.Fabric, 2);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(V(side * 6f, 0.045f, 0f), V(0.06f, 0.012f, 6.0f));
                s.Box(V(0f, 0.045f, side * 3f), V(12.0f, 0.012f, 0.06f));
            }
            s.Use(OutdoorSurface.Plastic, 3).Ball(V(2.3f, 0.14f, 1.1f), 0.11f, 2);
            return s.Bake("volley_net");
        }

        /// <summary>Channel buoy bobbing on the water with a light on top. Palette: 0 paint, 1 white band, 2 iron, 3 lamp.</summary>
        static OutdoorModel BuoyModel()
        {
            if (OutdoorModel.TryGet("buoy", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CBuoyRed, CWhite, CMetalDark, LampGlassOn);
            int g = s.Group(V(0f, Sea, 0f), OutdoorMotion.Sway, 5f);
            s.Use(OutdoorSurface.PaintedMetal, 0, g).Lathe(V(0f, Sea, 0f), P(0f, -0.2f, 0.45f, -0.12f, 0.48f, 0.12f, 0.3f, 0.3f, 0.2f, 0.75f, 0f, 0.75f), 12);
            s.Use(OutdoorSurface.PaintedMetal, 1, g).Lathe(V(0f, Sea, 0f), P(0.31f, 0.3f, 0.26f, 0.5f), 12);
            s.Use(OutdoorSurface.Metal, 2, g);
            for (int i = 0; i < 3; i++)
            {
                float a = i * Mathf.PI * 2f / 3f;
                s.Rod(V(Mathf.Cos(a) * 0.18f, Sea + 0.75f, Mathf.Sin(a) * 0.18f), V(0f, Sea + 1.35f, 0f), 0.015f, 4);
            }
            s.Use(OutdoorSurface.Lamp, 3, g).Ball(V(0f, Sea + 1.4f, 0f), 0.08f, 1);
            for(int j=0;j<3;j++)
                s.Use(OutdoorSurface.Metal,2,g).Torus(V(0,Sea+.024f+.047f*j,0),Quaternion.identity,.476f,.013f,22,4);
            for(int j=0;j<10;j++)
                s.Use(OutdoorSurface.Metal,2,g).Ball(V(.359f*Mathf.Cos(.6283f*j),Sea+.246f,.359f*Mathf.Sin(.6283f*j)),.023f,1);
            s.Torus(V(0,Sea+.762f,0),Quaternion.identity,.202f,.023f,16,5);
            return s.Bake("buoy");
        }
    }
}
