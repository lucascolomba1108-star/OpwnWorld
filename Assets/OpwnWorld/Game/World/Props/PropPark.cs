using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Props of parks, sports courts, the pool club, the gas station and the upscale streets: picnic table, litter bin,
    /// basketball hoop, football goal, sun lounger, parasol, fuel pump and canopy, hedge, planter, bike rack, sculpture and
    /// flagpole. Same conventions as the other props: things that face a direction face -Z (a hoop's board, a goal's
    /// mouth), so a yaw of 180 turns them towards +Z.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color CBinGreen = Hex("#3F6B4F"), CHoopRed = Hex("#E0533D"), CNetWhite = Hex("#F2F2EE"), CCanvas = Hex("#F4EBD8");
        static readonly Color[] ParasolColors = { Hex("#E0533D"), Hex("#2F87B8"), Hex("#F2A65A"), Hex("#3E9C6A") };
        static readonly Color[] PlanterTones = { Hex("#C9C4B8"), Hex("#B4AFA4"), Hex("#8E8A82") };

        static bool BuildPark(Transform root, string type, float x, float z)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "picnic_table":
                    PicnicModel().Spawn(root, new[] { Pick(Woods, h), Hex("#7A5A3E") });
                    return true;
                case "litter_bin":
                    LitterBinModel().Spawn(root, new[] { CBinGreen, CMetalDark, CMetal });
                    return true;
                case "hoop":
                    HoopModel().Spawn(root, new[] { Hex("#4A5568"), CWhite, CHoopRed, CNetWhite, Hex("#2F3A48") });
                    return true;
                case "goal":
                    GoalModel().Spawn(root, new[] { CWhite, CNetWhite, CMetalDark });
                    return true;
                case "lounger":
                    LoungerModel().Spawn(root, new[] { CWhite, Pick(ParasolColors, h), CMetal });
                    return true;
                case "parasol":
                    ParasolModel().Spawn(root, new[] { Pick(ParasolColors, h), CWhite, CMetal, CStoneDark });
                    return true;
                case "fuel_pump":
                {
                    FuelPumpModel().Spawn(root, new[] { CWhite, Hex("#D9342B"), CRubber, Hex("#1F2A36"), CStone, Hex("#F7D460") });
                    var t = OutdoorModel.Child(root, "Static");
                    Prims.Text(t, "Price", "0,00", new Vector3(0f, 1.49f, -0.21f), Quaternion.identity, 0.08f, Hex("#7CFC9A"));
                    return true;
                }
                case "fuel_canopy":
                {
                    FuelCanopyModel().Spawn(root, new[] { CWhite, Hex("#D9342B"), CMetal, Hex("#FFF6D6"), Hex("#C9CED6") });
                    var t = OutdoorModel.Child(root, "Static");
                    Prims.Text(t, "Brand", "RAPID", new Vector3(0f, 4.42f, -2.33f), Quaternion.identity, 0.34f, Color.white);
                    return true;
                }
                case "hedge":
                    HedgeModel().Spawn(root, new[] { Hex("#4C8F55"), Hex("#62A86A"), Hex("#3B7A46"), CSoil }, 1f, 0f, h * 6f);
                    return true;
                case "planter":
                    PlanterModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { Pick(PlanterTones, h2), CSoil, Hex("#63B36F"), Hex("#86CC83"), Pick(FlowerColors, h) }, 1f, 0f, h * 4f);
                    return true;
                case "bike_rack":
                    BikeRackModel().Spawn(root, new[] { CMetal, CStoneDark });
                    return true;
                case "sculpture":
                    SculptureModel().Spawn(root, new[] { CStone, CStoneDark, Hex("#B07A3E"), Hex("#8C5E2E") });
                    return true;
                case "flagpole":
                    FlagpoleModel().Spawn(root, new[] { CMetal, CStoneDark, Hex("#2F5DA8"), CWhite, Hex("#F7D460") }, 1f, 0f, h * 5f);
                    return true;
            }
            return false;
        }

        static bool ParkBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "picnic_table": center = new Vector3(0f, 0.45f, 0f); size = new Vector3(1.9f, 0.9f, 1.7f); return true;
                case "litter_bin": center = new Vector3(0f, 0.5f, 0f); size = new Vector3(0.6f, 1.0f, 0.6f); return true;
                case "hoop": center = new Vector3(0f, 1.7f, -0.6f); size = new Vector3(1.9f, 3.4f, 1.6f); return true;
                case "goal": center = new Vector3(0f, 1.0f, 0.3f); size = new Vector3(3.2f, 2.1f, 1.1f); return true;
                case "lounger": center = new Vector3(0f, 0.4f, 0f); size = new Vector3(0.8f, 0.8f, 2.0f); return true;
                case "parasol": center = new Vector3(0f, 1.3f, 0f); size = new Vector3(2.4f, 2.6f, 2.4f); return true;
                case "fuel_pump": center = new Vector3(0f, 0.9f, 0f); size = new Vector3(1.4f, 1.9f, 0.9f); return true;
                case "fuel_canopy": center = new Vector3(0f, 4.2f, 0f); size = new Vector3(9.4f, 0.6f, 4.8f); return true;
                case "hedge": center = new Vector3(0f, 0.5f, 0f); size = new Vector3(2.0f, 1.0f, 0.8f); return true;
                case "planter": center = new Vector3(0f, 0.45f, 0f); size = new Vector3(1.1f, 0.9f, 1.1f); return true;
                case "bike_rack": center = new Vector3(0f, 0.4f, 0f); size = new Vector3(2.0f, 0.8f, 0.6f); return true;
                case "sculpture": center = new Vector3(0f, 1.2f, 0f); size = new Vector3(1.3f, 2.4f, 1.3f); return true;
                case "flagpole": center = new Vector3(0f, 2.8f, 0f); size = new Vector3(0.9f, 5.6f, 0.9f); return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ park furniture

        /// <summary>Picnic table with two attached benches on A-frame legs. Palette: 0 boards, 1 frame.</summary>
        static OutdoorModel PicnicModel()
        {
            if (OutdoorModel.TryGet("picnic_table", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[0], Hex("#7A5A3E"));
            s.Use(OutdoorSurface.Wood, 0);
            for (int i = 0; i < 4; i++) s.RBox(V(0f, 0.74f, -0.3f + i * 0.2f), V(1.8f, 0.04f, 0.18f), 0.012f);   // table top boards
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 2; i++) s.RBox(V(0f, 0.45f, side * (0.62f + i * 0.13f)), V(1.8f, 0.04f, 0.12f), 0.012f);   // bench boards
            s.Use(OutdoorSurface.Wood, 1);
            for (int end = -1; end <= 1; end += 2)
            {
                float x = end * 0.68f;
                s.Box(V(x, 0.7f, 0f), V(0.06f, 0.06f, 0.72f));                          // top cleat
                s.Box(V(x, 0.41f, 0f), V(0.06f, 0.06f, 1.62f));                         // bench bearer
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 top = V(x, 0.7f, k * 0.18f), foot = V(x, 0f, k * 0.72f);
                    s.Box((top + foot) * 0.5f, V(0.07f, (top - foot).magnitude, 0.09f), Quaternion.Euler(-k * Mathf.Atan2(0.54f, 0.7f) * Mathf.Rad2Deg, 0f, 0f));
                }
                s.Box(V(x * 0.98f, 0.3f, 0f), V(0.05f, 0.05f, 0.9f));                   // cross brace
            }
            s.Box(V(0f, 0.55f, 0f), V(1.3f, 0.05f, 0.05f));
            return s.Bake("picnic_table");
        }

        /// <summary>Litter bin: slatted metal drum with a domed lid on a post. Palette: 0 body, 1 lid and post, 2 liner.</summary>
        static OutdoorModel LitterBinModel()
        {
            if (OutdoorModel.TryGet("litter_bin", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CBinGreen, CMetalDark, CMetal);
            s.Use(OutdoorSurface.PaintedMetal, 0);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                s.Box(V(Mathf.Cos(a) * 0.21f, 0.48f, Mathf.Sin(a) * 0.21f), V(0.06f, 0.6f, 0.02f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f));
            }
            s.Use(OutdoorSurface.PaintedMetal, 1);
            s.Torus(V(0f, 0.2f, 0f), Quaternion.identity, 0.22f, 0.018f, 16, 4);
            s.Torus(V(0f, 0.78f, 0f), Quaternion.identity, 0.22f, 0.018f, 16, 4);
            s.Lathe(Vector3.zero, P(0f, 0.8f, 0.24f, 0.8f, 0.24f, 0.84f, 0.18f, 0.92f, 0.08f, 0.96f, 0f, 0.97f), 16);
            s.Cyl(V(0f, 0f, 0f), 0.05f, 0.2f, 8);
            s.Cyl(V(0f, 0f, 0f), 0.14f, 0.02f, 12);
            s.Use(OutdoorSurface.Plastic, 2).Cyl(V(0f, 0.2f, 0f), 0.19f, 0.58f, 12);
            return s.Bake("litter_bin");
        }

        /// <summary>Basketball hoop: padded pole, arm, backboard with a target square, ring and net, facing -Z.
        /// Palette: 0 pole, 1 board, 2 ring and markings, 3 net, 4 pad.</summary>
        static OutdoorModel HoopModel()
        {
            if (OutdoorModel.TryGet("hoop", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#4A5568"), CWhite, CHoopRed, CNetWhite, Hex("#2F3A48"));
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.Rod(V(0f, 0f, 0.35f), V(0f, 3.05f, 0.35f), 0.07f, 10);
            s.Pipe(0.045f, 8, 2, V(0f, 2.9f, 0.35f), V(0f, 3.05f, 0.1f), V(0f, 3.05f, -0.45f));
            s.Rod(V(0f, 2.55f, 0.35f), V(0f, 2.95f, -0.45f), 0.03f, 6);
            s.RBox(V(0f, 0.02f, 0.35f), V(0.5f, 0.04f, 0.5f), 0.01f);
            s.Use(OutdoorSurface.Rubber, 4).Cyl(V(0f, 0.04f, 0.35f), 0.11f, 1.8f, 12);
            s.Use(OutdoorSurface.Plastic, 1).RBox(V(0f, 3.15f, -0.5f), V(1.8f, 1.05f, 0.05f), 0.02f);
            s.Use(OutdoorSurface.Plastic, 2);
            s.Box(V(0f, 3.66f, -0.53f), V(1.8f, 0.04f, 0.01f)); s.Box(V(0f, 2.64f, -0.53f), V(1.8f, 0.04f, 0.01f));
            s.Box(V(-0.88f, 3.15f, -0.53f), V(0.04f, 1.05f, 0.01f)); s.Box(V(0.88f, 3.15f, -0.53f), V(0.04f, 1.05f, 0.01f));
            s.Box(V(0f, 3.25f, -0.53f), V(0.59f, 0.03f, 0.01f)); s.Box(V(0f, 2.82f, -0.53f), V(0.59f, 0.03f, 0.01f));
            s.Box(V(-0.28f, 3.03f, -0.53f), V(0.03f, 0.45f, 0.01f)); s.Box(V(0.28f, 3.03f, -0.53f), V(0.03f, 0.45f, 0.01f));
            s.Use(OutdoorSurface.Metal, 2).Torus(V(0f, 2.85f, -0.78f), Quaternion.identity, 0.23f, 0.012f, 18, 4);
            s.Box(V(0f, 2.85f, -0.53f), V(0.18f, 0.1f, 0.04f));
            s.Use(OutdoorSurface.Fabric, 3);
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f;
                Vector3 top = V(Mathf.Cos(a) * 0.22f, 2.84f, -0.78f + Mathf.Sin(a) * 0.22f), low = V(Mathf.Cos(a + 0.35f) * 0.14f, 2.42f, -0.78f + Mathf.Sin(a + 0.35f) * 0.14f);
                s.Rod(top, low, 0.006f, 3, false);
            }
            s.Torus(V(0f, 2.6f, -0.78f), Quaternion.identity, 0.17f, 0.006f, 12, 3);
            return s.Bake("hoop");
        }

        /// <summary>Football goal with a net, mouth towards -Z. Palette: 0 frame, 1 net, 2 ground bars.</summary>
        static OutdoorModel GoalModel()
        {
            if (OutdoorModel.TryGet("goal", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, CNetWhite, CMetalDark);
            const float hw = 1.5f, ht = 2.0f, back = 0.9f;
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.Rod(V(-hw, 0f, 0f), V(-hw, ht, 0f), 0.05f, 10);
            s.Rod(V(hw, 0f, 0f), V(hw, ht, 0f), 0.05f, 10);
            s.Rod(V(-hw, ht, 0f), V(hw, ht, 0f), 0.05f, 10);
            s.Use(OutdoorSurface.Metal, 2);
            s.Rod(V(-hw, 0.02f, 0f), V(-hw, 0.02f, back), 0.025f, 6);
            s.Rod(V(hw, 0.02f, 0f), V(hw, 0.02f, back), 0.025f, 6);
            s.Rod(V(-hw, 0.02f, back), V(hw, 0.02f, back), 0.025f, 6);
            s.Rod(V(-hw, ht, 0f), V(-hw, 0.02f, back), 0.02f, 6);
            s.Rod(V(hw, ht, 0f), V(hw, 0.02f, back), 0.02f, 6);
            s.Use(OutdoorSurface.Fabric, 1);
            for (int i = 0; i <= 10; i++)
            {
                float x = -hw + i * hw * 0.2f;
                s.Rod(V(x, ht, 0.02f), V(x, 0.03f, back), 0.006f, 3, false);
            }
            for (int j = 1; j < 6; j++)
            {
                float f = j / 6f;
                Vector3 l = Vector3.Lerp(V(-hw, ht, 0.02f), V(-hw, 0.03f, back), f), r = Vector3.Lerp(V(hw, ht, 0.02f), V(hw, 0.03f, back), f);
                s.Rod(l, r, 0.006f, 3, false);
            }
            return s.Bake("goal");
        }

        /// <summary>Sun lounger with a padded mattress, backrest raised towards +Z. Palette: 0 frame, 1 cushion, 2 wheels.</summary>
        static OutdoorModel LoungerModel()
        {
            if (OutdoorModel.TryGet("lounger", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, ParasolColors[1], CMetal);
            s.Use(OutdoorSurface.Plastic, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                s.RBox(V(side * 0.3f, 0.3f, -0.25f), V(0.05f, 0.05f, 1.3f), 0.015f);
                s.Rod(V(side * 0.3f, 0f, -0.85f), V(side * 0.3f, 0.3f, -0.8f), 0.025f, 6);
                s.Rod(V(side * 0.3f, 0f, 0.3f), V(side * 0.3f, 0.3f, 0.3f), 0.025f, 6);
            }
            for (int i = 0; i < 7; i++) s.Box(V(0f, 0.33f, -0.85f + i * 0.17f), V(0.62f, 0.02f, 0.12f));
            var tilt = Quaternion.Euler(-40f, 0f, 0f);
            s.RBox(V(0f, 0.55f, 0.62f), V(0.64f, 0.04f, 0.72f), 0.015f, tilt);
            s.Use(OutdoorSurface.Fabric, 1);
            s.RBox(V(0f, 0.38f, -0.2f), V(0.6f, 0.07f, 1.2f), 0.03f);
            s.RBox(V(0f, 0.59f, 0.6f), V(0.6f, 0.07f, 0.7f), 0.03f, tilt);
            s.Use(OutdoorSurface.Rubber, 2);
            s.Drum(V(-0.32f, 0.07f, 0.35f), Vector3.right, 0.07f, 0.04f, 10);
            s.Drum(V(0.32f, 0.07f, 0.35f), Vector3.right, 0.07f, 0.04f, 10);
            s.Use(OutdoorSurface.Fabric,0).RBox(V(0,.798f,.709f),V(.496f,.092f,.18f),.04f,tilt,2);
            for(int j=-1;j<=1;j+=2)
            {
                s.Box(V(j*.227f,.415f,-.2f),V(.024f,.006f,1.13f));
                s.Box(V(j*.227f,.619f,.577f),V(.024f,.009f,.66f),tilt);
            }
            return s.Bake("lounger");
        }

        /// <summary>Market parasol with a scalloped canopy on a weighted base. Palette: 0 canopy, 1 valance trim, 2 pole, 3 base.</summary>
        static OutdoorModel ParasolModel()
        {
            if (OutdoorModel.TryGet("parasol", out var model)) return model;
            var s = new OutdoorSculpt().Palette(ParasolColors[0], CWhite, CMetal, CStoneDark);
            s.Use(OutdoorSurface.Stone, 3).Lathe(Vector3.zero, P(0f, 0f, 0.32f, 0f, 0.33f, 0.04f, 0.3f, 0.09f, 0.12f, 0.12f, 0f, 0.12f), 16);
            s.Use(OutdoorSurface.Metal, 2).Rod(V(0f, 0.1f, 0f), V(0f, 2.55f, 0f), 0.025f, 8);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                s.Rod(V(0f, 1.75f, 0f), V(Mathf.Cos(a) * 0.65f, 2.1f, Mathf.Sin(a) * 0.65f), 0.008f, 3);
            }
            int g = s.Group(V(0f, 2.4f, 0f), OutdoorMotion.Flutter, 1.5f);
            s.Use(OutdoorSurface.Fabric, 0, g).Lathe(Vector3.zero, P(0f, 2.56f, 0.06f, 2.55f, 0.7f, 2.35f, 1.15f, 2.14f, 1.15f, 2.12f, 0f, 2.12f), 16, 60f);
            s.Use(OutdoorSurface.Fabric, 1, g).Lathe(Vector3.zero, Quaternion.identity, P(1.16f, 2.15f, 1.16f, 2.0f, 1.12f, 2.0f, 1.12f, 2.15f), 16, 10f, 360f, true);
            s.Use(OutdoorSurface.Metal, 2, g).Cone(V(0f, 2.55f, 0f), 0.05f, 0.01f, 0.12f, 8);
            for(int j=0;j<16;j++)
            {
                float a=j*Mathf.PI/8;
                var dir=V(Mathf.Cos(a),0,Mathf.Sin(a));
                s.Use(OutdoorSurface.Fabric,1,g).Pipe(.012f,4,1,V(0,2.571f,0),dir*.7f+V(0,2.36f,0),dir*1.15f+V(0,2.15f,0));
                if(j%2==0) s.Use(OutdoorSurface.Fabric,0,g).Lathe(Vector3.zero,Quaternion.Euler(0,j*22.5f,0),P(1.168f,2.14f,1.168f,2.005f),2,10,22.5f,true);
            }
            return s.Bake("parasol");
        }

        // ------------------------------------------------------------------ gas station

        /// <summary>Fuel dispenser on a kerbed island, hoses on both sides. Palette: 0 body, 1 brand red, 2 hoses, 3 display, 4 island, 5 kerb paint.</summary>
        static OutdoorModel FuelPumpModel()
        {
            if (OutdoorModel.TryGet("fuel_pump", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, Hex("#D9342B"), CRubber, Hex("#1F2A36"), CStone, Hex("#F7D460"));
            s.Use(OutdoorSurface.Stone, 4).RBox(V(0f, 0.08f, 0f), V(1.3f, 0.16f, 0.8f), 0.05f);
            s.Use(OutdoorSurface.PaintedMetal, 5).RBox(V(0f, 0.08f, -0.41f), V(1.32f, 0.12f, 0.02f), 0.005f);
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, 0.95f, 0f), V(0.8f, 1.5f, 0.38f), 0.04f, 2);
            s.Use(OutdoorSurface.PaintedMetal, 1);
            s.RBox(V(0f, 1.78f, 0f), V(0.86f, 0.22f, 0.42f), 0.04f);
            s.Box(V(0f, 0.32f, -0.195f), V(0.8f, 0.12f, 0.01f));
            s.Use(OutdoorSurface.Glass, 3);
            s.Box(V(0f, 1.42f, -0.196f), V(0.5f, 0.3f, 0.01f));
            s.Box(V(0f, 1.42f, 0.196f), V(0.5f, 0.3f, 0.01f));
            s.Use(OutdoorSurface.Plastic, 3);
            for (int i = 0; i < 3; i++) s.RBox(V(-0.22f + i * 0.22f, 1.08f, -0.2f), V(0.14f, 0.1f, 0.03f), 0.01f);
            s.Use(OutdoorSurface.Rubber, 2);
            for (int side = -1; side <= 1; side += 2)
            {
                s.RBox(V(side * 0.43f, 1.05f, 0f), V(0.08f, 0.26f, 0.12f), 0.02f);   // nozzle holster
                s.Pipe(0.018f, 5, 3, V(side * 0.4f, 1.55f, 0f), V(side * 0.55f, 1.2f, -0.05f), V(side * 0.6f, 0.6f, -0.05f), V(side * 0.5f, 0.35f, 0f), V(side * 0.45f, 0.95f, 0f));
            }
            for(int k=-1;k<=1;k+=2)
            {
                s.Use(OutdoorSurface.PaintedMetal,k==1?1:5).RBox(V(k*.47f,1.056f,0),V(.081f,.218f,.097f),.024f,Quaternion.Euler(0,0,-k*17));
                s.Use(OutdoorSurface.Metal,3).Rod(V(k*.49f,1.16f,0),V(k*.4f,1.294f,0),.018f,6);
                for(int j=0;j<4;j++)
                    s.Use(OutdoorSurface.Lamp,0).Box(V(-.14f+j*.09f,1.355f,k*.204f),V(.044f,.024f,.008f));
            }
            for(int i=0;i<6;i++) s.Use(OutdoorSurface.Metal,3).Box(V(0,.51f+i*.044f,-.195f),V(.59f,.014f,.015f));
            return s.Bake("fuel_pump");
        }

        /// <summary>Gas station canopy: a deep slab on two columns with a branded fascia and recessed lights.
        /// Palette: 0 slab, 1 fascia red, 2 columns, 3 lights, 4 column cladding.</summary>
        static OutdoorModel FuelCanopyModel()
        {
            if (OutdoorModel.TryGet("fuel_canopy", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CWhite, Hex("#D9342B"), CMetal, Hex("#FFF6D6"), Hex("#C9CED6"));
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(0f, 4.3f, 0f), V(9.2f, 0.45f, 4.6f), 0.06f);
            s.Use(OutdoorSurface.PaintedMetal, 1);
            s.Box(V(0f, 4.38f, -2.31f), V(9.24f, 0.26f, 0.02f));
            s.Box(V(0f, 4.38f, 2.31f), V(9.24f, 0.26f, 0.02f));
            s.Box(V(-4.61f, 4.38f, 0f), V(0.02f, 0.26f, 4.6f));
            s.Box(V(4.61f, 4.38f, 0f), V(0.02f, 0.26f, 4.6f));
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*2.5f;
                s.Use(OutdoorSurface.PaintedMetal,4).RBox(V(x,2.05f,-.5f),V(.41f,4.1f,.31f),.051f);
                s.Use(OutdoorSurface.Stone,2).RBox(V(x,.077f,-.5f),V(.63f,.154f,.74f),.045f);
                s.Use(OutdoorSurface.PaintedMetal,1).Box(V(x,2.27f,-.5f),V(.43f,.19f,.33f));
                for(int k=-1;k<=1;k+=2)
                    s.Use(OutdoorSurface.Metal,2).Rod(V(x,3.13f,-.5f),V(x,4.03f,1.55f*k),.086f,8);
                s.Box(V(x,4.01f,0),V(.23f,.15f,4.16f));
                s.Box(V(0,4.59f,side*2.2f),V(9.1f,.136f,.115f));
            }
            for(int i=-13;i<=13;i++)
                s.Use(OutdoorSurface.Metal,4).Box(V(.326f*i,4.55f,0),V(.048f,.055f,4.32f));
            for(int i=-4;i<=4;i++)
                s.Use(OutdoorSurface.PaintedMetal,2).Box(V(i,4.05f,0),V(.032f,.063f,4.28f));
            s.Use(OutdoorSurface.Lamp, 3);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 2; j++)
                    s.Box(V(-3.3f + i * 2.2f, 4.07f, -1.1f + j * 2.2f), V(0.9f, 0.02f, 0.45f));
            return s.Bake("fuel_canopy");
        }

        // ------------------------------------------------------------------ street dressing

        /// <summary>Clipped box hedge on a soil strip. Palette: 0 leaf, 1 sunlit leaf, 2 shaded leaf, 3 soil.</summary>
        static OutdoorModel HedgeModel()
        {
            int lod = detailNow;
            string key = lod > 0 ? "hedge_low" : "hedge";
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#4C8F55"), Hex("#62A86A"), Hex("#3B7A46"), CSoil);
            s.Use(OutdoorSurface.Ground, 3).Flat(V(0f, 0.02f, 0f), 2.0f, 0.8f);
            // A clipped hedge hardly stirs: it is static, so a whole row of them merges into the chunk's meshes.
            const int g = 0;
            shrubLod=lod;
            int sections=lod>0?4:6;
            for(int i=0;i<sections;i++)
            {
                float x=(i+.5f)*1.86f/sections-.93f;
                s.Use(OutdoorSurface.Bark,3).Rod(V(x,0,0),V(x,.58f,0),.043f,.02f,5);
                Shrub(s,i%3,g,V(x,.5f,0),V(lod>0?.398f:.29f,.43f+.047f*Mathf.Cos(i*4),.32f),2,610+i,14,.125f);
            }
            shrubLod=0;
            return s.Bake(key);
        }

        /// <summary>Square concrete planter with a shrub (0) or flowers (1). Palette: 0 concrete, 1 soil, 2 leaf, 3 light leaf, 4 petals.</summary>
        static OutdoorModel PlanterModel(int variant)
        {
            string key = "planter_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(PlanterTones[0], CSoil, Hex("#63B36F"), Hex("#86CC83"), Hex("#F29BC1"));
            s.Use(OutdoorSurface.Stone, 0);
            s.RBox(V(0f, 0.25f, -0.47f), V(1.0f, 0.5f, 0.07f), 0.02f);
            s.RBox(V(0f, 0.25f, 0.47f), V(1.0f, 0.5f, 0.07f), 0.02f);
            s.RBox(V(-0.47f, 0.25f, 0f), V(0.07f, 0.5f, 0.88f), 0.02f);
            s.RBox(V(0.47f, 0.25f, 0f), V(0.07f, 0.5f, 0.88f), 0.02f);
            s.RBox(V(0f, 0.52f, -0.47f), V(1.06f, 0.05f, 0.12f), 0.015f);
            s.RBox(V(0f, 0.52f, 0.47f), V(1.06f, 0.05f, 0.12f), 0.015f);
            s.RBox(V(-0.47f, 0.52f, 0f), V(0.12f, 0.05f, 0.82f), 0.015f);
            s.RBox(V(0.47f, 0.52f, 0f), V(0.12f, 0.05f, 0.82f), 0.015f);
            s.Use(OutdoorSurface.Ground, 1).Flat(V(0f, 0.46f, 0f), 0.88f, 0.88f);
            int g = s.Group(V(0f, 0.5f, 0f), OutdoorMotion.Rustle, 1.2f);
            var rng = new Rng(700 + variant);
            if (variant == 0)
            {
                Shrub(s, 0, g, V(0f, 0.8f, 0f), V(0.4f, 0.36f, 0.4f), 3, 701, 30, 0.14f);
                Shrub(s, 1, g, V(0.15f, 0.95f, -0.1f), V(0.25f, 0.2f, 0.25f), 2, 703, 12, 0.12f);
            }
            else
            {
                for (int i = 0; i < 12; i++)
                {
                    float a = i * 2.39996f, r = 0.36f * Mathf.Sqrt((i + 0.5f) / 12f), top = rng.Range(0.16f, 0.26f);
                    Vector3 foot = V(Mathf.Cos(a) * r, 0.46f, Mathf.Sin(a) * r);
                    s.Use(OutdoorSurface.Foliage, 2, g).Rod(foot, foot + Vector3.up * top, 0.008f, 3, false);
                    Tuft(s, foot, 0.12f, 3, ref rng);
                    Daisy(s, foot + Vector3.up * top, rng.Range(0.05f, 0.07f), 5, OutdoorSurface.Foliage, 4, 3, rng.Range(-20f, 20f), rng.Range(0f, 360f));
                }
            }
            return s.Bake(key);
        }

        /// <summary>Row of five Sheffield hoops on a paved strip. Palette: 0 steel, 1 paving.</summary>
        static OutdoorModel BikeRackModel()
        {
            if (OutdoorModel.TryGet("bike_rack", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CMetal, CStoneDark);
            s.Use(OutdoorSurface.Stone, 1).RBox(V(0f, 0.015f, 0f), V(2.0f, 0.03f, 0.6f), 0.01f);
            s.Use(OutdoorSurface.Metal, 0);
            for (int i = 0; i < 5; i++)
            {
                float x = -0.8f + i * 0.4f;
                s.Pipe(0.025f, 6, 3, V(x, 0.03f, -0.25f), V(x, 0.7f, -0.25f), V(x, 0.78f, -0.15f), V(x, 0.78f, 0.15f), V(x, 0.7f, 0.25f), V(x, 0.03f, 0.25f));
            }
            return s.Bake("bike_rack");
        }

        /// <summary>Abstract bronze sculpture (an interlocking ring and a twisted column) on a stone plinth.
        /// Palette: 0 plinth, 1 plinth trim, 2 bronze, 3 dark bronze.</summary>
        static OutdoorModel SculptureModel()
        {
            if (OutdoorModel.TryGet("sculpture", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CStone, CStoneDark, Hex("#B07A3E"), Hex("#8C5E2E"));
            s.Use(OutdoorSurface.Stone, 1).RBox(V(0f, 0.08f, 0f), V(1.2f, 0.16f, 1.2f), 0.03f);
            s.Use(OutdoorSurface.Stone, 0).RBox(V(0f, 0.55f, 0f), V(0.9f, 0.8f, 0.9f), 0.03f);
            s.Use(OutdoorSurface.Stone, 1).RBox(V(0f, 0.97f, 0f), V(1.0f, 0.06f, 1.0f), 0.02f);
            s.Use(OutdoorSurface.Metal, 2);
            s.Torus(V(0f, 1.65f, 0f), Quaternion.Euler(90f, 30f, 0f), 0.5f, 0.07f, 24, 8);
            s.Torus(V(0.1f, 1.55f, 0f), Quaternion.Euler(90f, -50f, 20f), 0.38f, 0.06f, 22, 8);
            s.Use(OutdoorSurface.Metal, 3);
            Pts.Clear();
            for (int i = 0; i <= 10; i++)
            {
                float f = i / 10f;
                Pts.Add(V(Mathf.Sin(f * 5f) * 0.08f, 1.0f + f * 0.55f, Mathf.Cos(f * 5f) * 0.08f));
            }
            s.Tube(Pts, 0.09f, 0.05f, 8, true);
            return s.Bake("sculpture");
        }

        /// <summary>Flagpole with a waving flag. Palette: 0 pole, 1 base, 2 flag field, 3 flag stripe, 4 finial.</summary>
        static OutdoorModel FlagpoleModel()
        {
            if (OutdoorModel.TryGet("flagpole", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CMetal, CStoneDark, Hex("#2F5DA8"), CWhite, Hex("#F7D460"));
            s.Use(OutdoorSurface.Stone, 1).Lathe(Vector3.zero, P(0f, 0f, 0.42f, 0f, 0.42f, 0.18f, 0.3f, 0.24f, 0.3f, 0.36f, 0f, 0.36f), 12);
            s.Use(OutdoorSurface.Metal, 0).Rod(V(0f, 0.36f, 0f), V(0f, 5.6f, 0f), 0.05f, 0.03f, 8);
            s.Use(OutdoorSurface.Metal, 4).Ball(V(0f, 5.66f, 0f), 0.07f, 1);
            int g = s.Group(V(0f, 5.2f, 0f), OutdoorMotion.Flutter, 3f);
            var flag = s.Use(OutdoorSurface.Fabric, 2, g).Xf();
            const int n = 6;
            for (int i = 0; i < n; i++)
            {
                float x0 = 0.04f + i * 0.2f, x1 = x0 + 0.2f;
                float w0 = Mathf.Sin(i * 0.9f) * 0.06f, w1 = Mathf.Sin((i + 1) * 0.9f) * 0.06f;
                flag.DoubleTri(V(x0, 5.5f, w0), V(x1, 5.5f, w1), V(x1, 4.8f, w1));
                flag.DoubleTri(V(x0, 5.5f, w0), V(x1, 4.8f, w1), V(x0, 4.8f, w0));
            }
            var stripe = s.Use(OutdoorSurface.Fabric, 3, g).Xf();
            for (int i = 0; i < n; i++)
            {
                float x0 = 0.04f + i * 0.2f, x1 = x0 + 0.2f;
                float w0 = Mathf.Sin(i * 0.9f) * 0.06f + 0.004f, w1 = Mathf.Sin((i + 1) * 0.9f) * 0.06f + 0.004f;
                stripe.DoubleTri(V(x0, 5.2f, w0), V(x1, 5.2f, w1), V(x1, 5.1f, w1));
                stripe.DoubleTri(V(x0, 5.2f, w0), V(x1, 5.1f, w1), V(x0, 5.1f, w0));
            }
            return s.Bake("flagpole");
        }
    }
}
