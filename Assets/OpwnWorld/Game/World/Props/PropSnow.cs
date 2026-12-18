using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The town in the snow: firs and shrubs under the snow, drifts, snowmen, sleds, stacked firewood, the ski racks and
    /// the fire of the square, the chairlift (station, towers and the cable between them, running along Z), slalom gates,
    /// the orange netting along the slope and the hut that rents skates by the frozen lake.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color CSnow = Hex("#F6F9FC"), CSnowShade = Hex("#DCE6F0"), CFir = Hex("#2F6B52"), CFirDark = Hex("#24553F"), CLog = Hex("#8A6243"), CLogEnd = Hex("#D9B98C");
        static readonly Color CSafety = Hex("#F0762B"), CFlame = Hex("#FFB347"), CEmber = Hex("#FF6A2B"), CCoal = Hex("#2B2B30");
        static readonly Color[] SkiPaints = { Hex("#D9442F"), Hex("#2F74C0"), Hex("#F2C230"), Hex("#3E9A62"), Hex("#8A4FC0"), Hex("#F4F1E6") };
        static readonly Color[] ScarfPaints = { Hex("#D9442F"), Hex("#2F74C0"), Hex("#3E9A62"), Hex("#E0A52E") };

        static bool BuildSnow(Transform root, string type, float x, float z, int detail)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "tree_fir_snow":
                    FirModel(h2 < 0.5f ? 0 : 1, detail).Spawn(root, new[] { Hex("#6E5340"), h < 0.5f ? CFir : Hex("#35755A"), CFirDark, CSnow, CSnowShade },
                        0.85f + 0.4f * h, Mathf.Floor(H(x, z, 3) * 8f) * 45f, h * 6f);
                    return true;
                case "bush_snow":
                    SnowBushModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { CFir, CSnow, CSnowShade }, 0.85f + 0.35f * h2, h * 360f);
                    return true;
                case "snow_pile":
                    SnowPileModel(h < 0.34f ? 0 : h < 0.67f ? 1 : 2).Spawn(root, new[] { CSnow, CSnowShade }, 0.8f + 0.5f * h2, h * 360f);
                    return true;
                case "snowman":
                    SnowmanModel().Spawn(root, new[] { CSnow, CSnowShade, Hex("#F08A2B"), CCoal, Pick(ScarfPaints, h), Hex("#6E5340") }, 0.9f + 0.2f * h2, 150f + h * 60f);
                    return true;
                case "log_pile":
                    LogPileModel().Spawn(root, new[] { CLog, CLogEnd, Hex("#75523A") });
                    return true;
                case "sled":
                    SledModel().Spawn(root, new[] { Woods[1], Pick(SkiPaints, h), CMetal, Hex("#C9B79C") });
                    return true;
                case "ski_rack":
                    SkiRackModel().Spawn(root, new[] { Woods[1], Pick(SkiPaints, h), Pick(SkiPaints, h + 0.21f), Pick(SkiPaints, h + 0.43f), Pick(SkiPaints, h + 0.67f), CMetalDark, CSnow });
                    return true;
                case "lift_station":
                    LiftStationModel().Spawn(root, new[] { Hex("#C8443A"), CMetal, CMetalDark, CGlass, CSnow, Hex("#F4EFE2"), Hex("#3E4A5E") });
                    return true;
                case "lift_tower":
                    LiftTowerModel().Spawn(root, new[] { Hex("#5C6672"), CMetalDark, Hex("#C8443A"), Hex("#3E4A5E"), CSnow });
                    return true;
                case "ski_gate":
                    SkiGateModel().Spawn(root, new[] { h < 0.5f ? Hex("#D9442F") : Hex("#2F74C0"), CWhite });
                    return true;
                case "snow_fence":
                    SnowFenceModel().Spawn(root, new[] { CSafety, Woods[1] });
                    return true;
                case "fire_pit":
                    FirePitModel().Spawn(root, new[] { CStoneDark, Hex("#8E897C"), CLog, CFlame, CEmber, CCoal });
                    return true;
                case "skate_hut":
                    SkateHutModel().Spawn(root, new[] { Hex("#8A5A3C"), Hex("#5A3E2B"), CSnow, Hex("#C8443A"), CWhite, CMetal, Hex("#F2C230") });
                    return true;
            }
            return false;
        }

        static bool SnowBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "tree_fir_snow": center = new Vector3(0f, 2.6f, 0f); size = new Vector3(1.6f, 5.2f, 1.6f); return true;
                case "bush_snow": center = new Vector3(0f, 0.4f, 0f); size = new Vector3(1.3f, 0.8f, 1.3f); return true;
                case "snow_pile": center = new Vector3(0f, 0.25f, 0f); size = new Vector3(1.4f, 0.5f, 1.2f); return true;
                case "snowman": center = new Vector3(0f, 0.9f, 0f); size = new Vector3(1.3f, 1.8f, 1.1f); return true;
                case "log_pile": center = new Vector3(0f, 0.5f, 0f); size = new Vector3(2.2f, 1.0f, 1.2f); return true;
                case "sled": center = new Vector3(0f, 0.2f, 0f); size = new Vector3(0.7f, 0.4f, 1.4f); return true;
                case "ski_rack": center = new Vector3(0f, 1.0f, 0f); size = new Vector3(2.6f, 2.0f, 0.9f); return true;
                case "lift_station": center = new Vector3(0f, 2.8f, 0f); size = new Vector3(5.0f, 5.6f, 5.0f); return true;
                case "lift_tower": center = new Vector3(0f, 3.0f, 0f); size = new Vector3(2.6f, 6.0f, 1.2f); return true;
                case "ski_gate": center = new Vector3(0f, 0.8f, 0f); size = new Vector3(1.4f, 1.6f, 0.5f); return true;
                case "snow_fence": center = new Vector3(0f, 0.6f, 0f); size = new Vector3(4.0f, 1.2f, 0.4f); return true;
                case "fire_pit": center = new Vector3(0f, 0.5f, 0f); size = new Vector3(2.2f, 1.0f, 2.2f); return true;
                case "skate_hut": center = new Vector3(0f, 1.6f, 0f); size = new Vector3(3.2f, 3.2f, 2.8f); return true;
            }
            return false;
        }

        /// <summary>
        /// A fir with its boughs weighed down by snow: four skirts of needles, each with a white cap that leaves the green
        /// hem showing. Palette: 0 bark, 1 needles, 2 needles in shade, 3 snow, 4 snow in shade.
        /// </summary>
        static OutdoorModel FirModel(int variant, int lod)
        {
            string key = "tree_fir_snow_v" + variant + (lod > 1 ? "_low" : lod > 0 ? "_mid" : "");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#6E5340"), CFir, CFirDark, CSnow, CSnowShade);
            int sides = lod > 1 ? 7 : lod > 0 ? 9 : 11, tiers = variant == 0 ? 4 : 5;
            float height = variant == 0 ? 4.6f : 5.4f, girth = variant == 0 ? 1.45f : 1.3f;
            s.Use(OutdoorSurface.Bark, 0).Cone(V(0f, 0f, 0f), 0.16f, 0.1f, 0.9f, lod > 1 ? 5 : 7);
            int g = s.Group(V(0f, 1.2f, 0f), OutdoorMotion.Sway, 0.5f);
            float y = 0.55f, span = (height - y) / (tiers * 0.62f + 0.38f);
            for (int t = 0; t < tiers; t++)
            {
                float k = t / (float)(tiers - 1), r = Mathf.Lerp(girth, girth * 0.34f, k), th = span * Mathf.Lerp(1f, 0.86f, k);
                // The skirt: out to the hem, a droop under it, and back in to the trunk.
                s.Use(OutdoorSurface.Foliage, t % 2 == 0 ? 1 : 2, g).Lathe(V(0f, y, 0f),
                    P(0.08f, 0.1f, r * 0.8f, -0.05f, r, 0.04f, r * 0.62f, th * 0.42f, r * 0.2f, th * 0.9f, 0f, th), sides, 50f);
                // Snow lying on the upper side of the boughs.
                s.Use(OutdoorSurface.Ground, t % 2 == 0 ? 3 : 4, g).Lathe(V(0f, y + 0.035f, 0f),
                    P(r * 0.86f, 0.12f, r * 0.66f, th * 0.4f, r * 0.24f, th * 0.88f, 0f, th + 0.02f), sides, 50f);
                if (lod < 2)
                    for (int i = 0; i < (lod > 0 ? 2 : 3); i++)
                    {
                        float a = (i + t * 0.37f) * Mathf.PI * 2f / (lod > 0 ? 2f : 3f);
                        s.Blob(V(Mathf.Cos(a) * r * 0.8f, y + 0.16f, Mathf.Sin(a) * r * 0.8f), V(r * 0.3f, 0.11f, r * 0.24f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), 1, 0.2f, 31 + t * 7 + i);
                    }
                if(lod<2)
                    for(int j=0;j<(lod==0?8:4);j++)
                    {
                        float a=j*2.4f+t;
                        var dir=V(Mathf.Cos(a),0,Mathf.Sin(a));
                        var limb=dir*r*(.85f+.12f*Mathf.Cos(4*a))+V(0,y+.07f,0);
                        var tilt=Quaternion.Euler(0,-a*Mathf.Rad2Deg,17);
                        s.Use(OutdoorSurface.Foliage,1+j%2,g).Blob(limb,V(.34f*r,.129f,.17f*r),tilt,1,.38f,j);
                        s.Use(OutdoorSurface.Ground,3+j%2,g).Blob(limb+V(0,.102f,0),V(.28f*r,.103f,.157f*r),tilt,1,.26f,j+8);
                    }
                y += th * 0.62f;
            }
            s.Use(OutdoorSurface.Ground, 3, g).Ball(V(0f, height + 0.02f, 0f), V(0.1f, 0.16f, 0.1f), 1);
            if (lod < 2) s.Use(OutdoorSurface.Ground, 4).Blob(V(0f, 0.04f, 0f), V(0.8f, 0.12f, 0.8f), 1, 0.25f, 77 + variant, 0.5f);   // the snow heaped round the foot
            return s.Bake(key);
        }

        /// <summary>A shrub buried under snow, a little green showing at the sides. Palette: 0 green, 1 snow, 2 snow in shade.</summary>
        static OutdoorModel SnowBushModel(int variant)
        {
            string key = "bush_snow_v" + variant + (detailNow>0?"_lite":"");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CFir, CSnow, CSnowShade);
            float w = variant == 0 ? 0.55f : 0.68f;
            s.Use(OutdoorSurface.Foliage, 0).Blob(V(0f, 0.26f, 0f), V(w*.74f,.26f,w*.72f), 2, 0.22f, 11 + variant, 0.4f);
            s.Use(OutdoorSurface.Ground, 1).Blob(V(0.02f, 0.44f, 0f), V(w*.71f,.22f,w*.64f), 2, 0.18f, 13 + variant, 0.3f);
            s.Use(OutdoorSurface.Ground, 2).Blob(V(-w * 0.5f, 0.07f, w * 0.3f), V(w * 0.5f, 0.1f, w * 0.4f), 1, 0.2f, 17 + variant, 0.5f);
            for(int j=0;j<(detailNow>0?6:13);j++)
            {
                float angle=2.4f*j;
                var dir=V(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float h=.16f+.055f*Mathf.Cos(j*4);
                var at=dir*w*.77f+V(0,h+.09f,0);
                Spray(s,at,V(.27f,.25f,.23f),0,0,0,j,9);
                s.Use(OutdoorSurface.Foliage,0).Blob(at,V(.21f,h,.18f),1,.44f,j);
                s.Use(OutdoorSurface.Ground,1+j%2).Blob(at+V(0,h*.8f,0),V(.17f,.092f,.14f),detailNow>0?1:2,.32f,j);
            }
            return s.Bake(key);
        }

        /// <summary>A drift shovelled off the path. Palette: 0 snow, 1 snow in shade.</summary>
        static OutdoorModel SnowPileModel(int variant)
        {
            string key = "snow_pile_v" + variant + (detailNow>0?"_lite":"");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CSnow, CSnowShade);
            s.Use(OutdoorSurface.Ground, 0).Blob(V(0f, 0.1f, 0f), V(0.62f, 0.3f + variant * 0.06f, 0.5f), 2, 0.22f, 21 + variant, 0.45f);
            s.Use(OutdoorSurface.Ground, 1).Blob(V(0.42f, 0.05f, 0.18f), V(0.36f, 0.16f, 0.3f), 1, 0.25f, 23 + variant, 0.5f);
            if (variant > 0) s.Use(OutdoorSurface.Ground, 0).Blob(V(-0.4f, 0.06f, -0.2f), V(0.3f, 0.18f, 0.34f), 1, 0.25f, 27 + variant, 0.5f);
            for(int j=0;j<(detailNow>0?6:13);j++)
            {
                float angle=2.4f*j;
                var dir=V(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float h=.16f+.055f*Mathf.Cos(j*4);
                var at=dir*(.37f+.18f*Mathf.Sin(j));
                s.Use(OutdoorSurface.Ground,j%2).Blob(at+V(0,.055f,0),V(.278f,h,.187f),2,.27f,j,.4f);
                s.Blob(at*1.4f+V(0,.022f,0),V(.14f,.064f,.094f),1,.23f,j+80,.42f);
            }
            return s.Bake(key);
        }

        /// <summary>Three balls of snow, a carrot, coal, twigs for arms, a scarf and a hat. Palette: 0 snow, 1 shade, 2 carrot, 3 coal, 4 scarf, 5 twig.</summary>
        static OutdoorModel SnowmanModel()
        {
            if (OutdoorModel.TryGet("snowman", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CSnow, CSnowShade, Hex("#F08A2B"), CCoal, ScarfPaints[0], Hex("#6E5340"));
            s.Use(OutdoorSurface.Ground, 1).Blob(V(0f, 0.03f, 0f), V(0.62f, 0.08f, 0.62f), 1, 0.2f, 5, 0.5f);
            s.Use(OutdoorSurface.Ground, 0);
            s.Ball(V(0f, 0.42f, 0f), V(0.46f, 0.43f, 0.46f), 2);
            s.Ball(V(0f, 0.98f, 0f), V(0.33f, 0.31f, 0.33f), 2);
            s.Ball(V(0f, 1.42f, 0f), 0.23f, 2);
            s.Use(OutdoorSurface.Plastic, 2).Rod(V(0f, 1.42f, 0.2f), V(0f, 1.4f, 0.46f), 0.045f, 0.006f, 6);
            s.Use(OutdoorSurface.Stone, 3);
            for (int k = -1; k <= 1; k += 2) s.Ball(V(k * 0.085f, 1.5f, 0.2f), 0.028f, 1);
            for (int k = -2; k <= 2; k++) s.Ball(V(k * 0.045f, 1.33f - Mathf.Abs(k) * 0.012f + 0.02f, 0.205f), 0.016f, 1);
            for (int k = 0; k < 3; k++) s.Ball(V(0f, 0.86f + k * 0.13f, 0.315f - Mathf.Abs(k - 1) * 0.02f), 0.03f, 1);
            s.Use(OutdoorSurface.Fabric, 4).Torus(V(0f, 1.24f, 0f), Quaternion.identity, 0.2f, 0.055f, 12, 6);
            s.RBox(V(0.16f, 1.08f, 0.17f), V(0.1f, 0.3f, 0.04f), 0.015f, Quaternion.Euler(8f, 0f, -12f));
            s.Use(OutdoorSurface.Fabric, 3).Cyl(V(0f, 1.6f, 0f), 0.24f, 0.025f, 12);
            s.Cyl(V(0f, 1.62f, 0f), 0.16f, 0.22f, 12);
            s.Use(OutdoorSurface.Bark, 5);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Rod(V(k * 0.28f, 1.02f, 0f), V(k * 0.72f, 1.26f, 0.04f), 0.02f, 0.012f, 5);
                s.Rod(V(k * 0.6f, 1.19f, 0.03f), V(k * 0.7f, 1.38f, 0f), 0.012f, 0.008f, 4);
            }
            return s.Bake("snowman");
        }

        /// <summary>Firewood stacked three, two and one high between two stakes (along X). Palette: 0 bark, 1 cut ends, 2 stake.</summary>
        static OutdoorModel LogPileModel()
        {
            if (OutdoorModel.TryGet("log_pile", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CLog, CLogEnd, Hex("#75523A"));
            const float r = 0.15f, len = 1.8f;
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3 - row; i++)
                {
                    float z = (i - (2 - row) * 0.5f) * (r * 2.02f), y = r + row * r * 1.74f;
                    float length=len+.141f*Mathf.Sin(4*i+row);
                    s.Use(OutdoorSurface.Bark, 0).Drum(V(0f, y, z), Vector3.right, r, length, 12);
                    for(int j=0;j<6;j++)
                    {
                        var edge=V(0,y+r*Mathf.Cos(j*1.0472f),z+r*Mathf.Sin(j*1.0472f));
                        s.Use(OutdoorSurface.Wood,2).Rod(edge-Vector3.right*length*.48f,edge+Vector3.right*length*.48f,.009f,4);
                    }
                    for(int side=-1;side<=1;side+=2)
                        s.Use(OutdoorSurface.Wood,2).Torus(V(side*(length*.5f+.009f),y,z),Quaternion.Euler(0,0,90),.081f,.006f,10,3);
                    for (int k = -1; k <= 1; k += 2) s.Use(OutdoorSurface.Wood, 1).Drum(V(k * (length * 0.5f + 0.004f), y, z), Vector3.right, r * 0.86f, 0.01f, 8);
                }
            s.Use(OutdoorSurface.Wood, 2);
            for (int k = -1; k <= 1; k += 2)
                for (int j = -1; j <= 1; j += 2) s.Rod(V(k * 0.6f, 0f, j * 0.5f), V(k * 0.6f, 0.62f, j * 0.5f), 0.035f, 5);
            return s.Bake("log_pile");
        }

        /// <summary>A wooden sled on steel-shod runners, its rope lying over the seat (along Z). Palette: 0 timber, 1 paint, 2 steel, 3 rope.</summary>
        static OutdoorModel SledModel()
        {
            if (OutdoorModel.TryGet("sled", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[1], SkiPaints[0], CMetal, Hex("#C9B79C"));
            for (int k = -1; k <= 1; k += 2)
            {
                s.Use(OutdoorSurface.PaintedMetal, 1).Pipe(0.025f, 5, 2, V(k * 0.22f, 0.03f, -0.6f), V(k * 0.22f, 0.03f, 0.42f), V(k * 0.22f, 0.12f, 0.6f), V(k * 0.22f, 0.26f, 0.62f));
                s.Use(OutdoorSurface.Wood, 0);
                s.Rod(V(k * 0.22f, 0.03f, -0.4f), V(k * 0.2f, 0.24f, -0.4f), 0.02f, 4);
                s.Rod(V(k * 0.22f, 0.03f, 0.2f), V(k * 0.2f, 0.24f, 0.2f), 0.02f, 4);
            }
            s.Use(OutdoorSurface.Wood, 0);
            for (int i = -1; i <= 1; i++) s.RBox(V(i * 0.14f, 0.26f, -0.08f), V(0.12f, 0.03f, 1.0f), 0.012f);
            s.Use(OutdoorSurface.Fabric, 3).Pipe(0.012f, 4, 2, V(-0.2f, 0.27f, 0.6f), V(-0.06f, 0.3f, 0.2f), V(0.08f, 0.29f, 0.3f), V(0.2f, 0.27f, 0.6f));
            return s.Bake("sled");
        }

        /// <summary>A timber rack with pairs of skis and their poles stood in it (along X). Palette: 0 timber, 1-4 skis, 5 poles, 6 snow.</summary>
        static OutdoorModel SkiRackModel()
        {
            if (OutdoorModel.TryGet("ski_rack", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[1], SkiPaints[0], SkiPaints[1], SkiPaints[2], SkiPaints[3], CMetalDark, CSnow);
            s.Use(OutdoorSurface.Wood, 0);
            for (int k = -1; k <= 1; k += 2)
            {
                s.RBox(V(k * 1.1f, 0.6f, 0f), V(0.1f, 1.2f, 0.1f), 0.02f);
                s.RBox(V(k * 1.1f, 0.04f, 0f), V(0.12f, 0.08f, 0.7f), 0.02f);
            }
            s.RBox(V(0f, 1.1f, 0f), V(2.3f, 0.08f, 0.1f), 0.02f);
            s.RBox(V(0f, 0.3f, 0f), V(2.3f, 0.06f, 0.08f), 0.02f);
            var lean = Quaternion.Euler(-9f, 0f, 0f);
            for (int i = 0; i < 4; i++)
            {
                float cx = -0.78f + i * 0.52f;
                s.Use(OutdoorSurface.Plastic, 1 + i);
                for (int k = -1; k <= 1; k += 2)
                {
                    s.RBox(V(cx + k * 0.07f, 0.92f, -0.2f), V(0.085f, 1.8f, 0.02f), 0.008f, lean);
                    s.RBox(V(cx + k * 0.07f, 1.84f, -0.36f), V(0.08f, 0.14f, 0.02f), 0.008f, Quaternion.Euler(-32f, 0f, 0f));   // the turned-up tip
                }
                s.Use(OutdoorSurface.Metal, 5).Rod(V(cx + 0.2f, 0.05f, -0.12f), V(cx + 0.2f, 1.3f, -0.07f), 0.012f, 4);
                s.Rod(V(cx + 0.25f, 0.05f, -0.12f), V(cx + 0.25f, 1.3f, -0.07f), 0.012f, 4);
            }
            s.Use(OutdoorSurface.Ground, 6).Blob(V(0f, 1.17f, 0f), V(1.1f, 0.07f, 0.09f), 1, 0.15f, 9, 0.4f);
            return s.Bake("ski_rack");
        }

        const float LiftCable = 5.0f, LiftSpan = 13f;

        /// <summary>A chair hanging from the cable (hanger at the origin of the given point). Uses tints <paramref name="frame"/> and <paramref name="seat"/>.</summary>
        static void LiftChair(OutdoorSculpt s, Vector3 grip, int frame, int seat)
        {
            s.Use(OutdoorSurface.Metal, frame);
            s.Rod(grip, grip + V(0f, -1.5f, 0f), 0.03f, 5);
            s.Rod(grip + V(-0.55f, -1.5f, 0f), grip + V(0.55f, -1.5f, 0f), 0.025f, 5);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Rod(grip + V(k * 0.55f, -1.5f, 0f), grip + V(k * 0.55f, -2.25f, 0f), 0.022f, 5);
                s.Rod(grip + V(k * 0.55f, -2.25f, 0f), grip + V(k * 0.55f, -2.3f, 0.42f), 0.022f, 5);
            }
            s.Rod(grip + V(-0.55f, -2.62f, 0.5f), grip + V(0.55f, -2.62f, 0.5f), 0.02f, 5);                // foot rest
            for (int k = -1; k <= 1; k += 2) s.Rod(grip + V(k * 0.55f, -2.3f, 0.42f), grip + V(k * 0.55f, -2.62f, 0.5f), 0.018f, 4);
            s.Use(OutdoorSurface.Plastic, seat);
            s.RBox(grip + V(0f, -2.28f, 0.2f), V(1.16f, 0.06f, 0.46f), 0.02f);
            s.RBox(grip + V(0f, -1.98f, -0.03f), V(1.16f, 0.52f, 0.05f), 0.02f);
        }

        /// <summary>
        /// The bottom of the chairlift: the bull wheel under a red roof on its mast, the operator's cabin and the cable
        /// leaving up the slope (+Z). Palette: 0 paint, 1 steel, 2 dark steel, 3 glass, 4 snow, 5 cabin, 6 seat.
        /// </summary>
        static OutdoorModel LiftStationModel()
        {
            if (OutdoorModel.TryGet("lift_station", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#C8443A"), CMetal, CMetalDark, CGlass, CSnow, Hex("#F4EFE2"), Hex("#3E4A5E"));
            s.Use(OutdoorSurface.Stone, 1).RBox(V(0f, 0.12f, -0.3f), V(3.6f, 0.24f, 4.2f), 0.04f);
            s.Use(OutdoorSurface.Metal, 1).Cone(V(0f, 0.24f, -0.6f), 0.34f, 0.26f, LiftCable - 0.5f, 10);
            s.Use(OutdoorSurface.Metal, 2).Drum(V(0f, LiftCable, -0.6f), Vector3.up, 1.25f, 0.12f, 20);          // the bull wheel
            s.Drum(V(0f, LiftCable, -0.6f), Vector3.up, 0.3f, 0.3f, 10);
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.RBox(V(0f, LiftCable + 0.42f, -0.5f), V(3.3f, 0.22f, 3.6f), 0.08f);                                  // the roof over the wheel
            s.RBox(V(0f, LiftCable + 0.2f, 1.5f), V(3.0f, 0.5f, 0.5f), 0.08f);
            s.Use(OutdoorSurface.Ground, 4).Blob(V(0f, LiftCable + 0.55f, -0.5f), V(1.6f, 0.12f, 1.75f), 1, 0.12f, 41, 0.4f);
            // The cabin beside the mast.
            s.Use(OutdoorSurface.PaintedMetal, 5).RBox(V(-1.75f, 1.25f, -1.2f), V(1.5f, 2.02f, 1.8f), 0.05f);
            s.Use(OutdoorSurface.Glass, 3);
            s.Box(V(-1.0f + 0.006f, 1.55f, -1.2f), V(0.02f, 0.8f, 1.3f));
            s.Box(V(-1.75f, 1.55f, -0.3f + 0.006f), V(1.1f, 0.8f, 0.02f));
            s.Use(OutdoorSurface.PaintedMetal, 0).RBox(V(-1.75f, 2.32f, -1.2f), V(1.75f, 0.14f, 2.05f), 0.04f);
            s.Use(OutdoorSurface.Ground, 4).Blob(V(-1.75f, 2.42f, -1.2f), V(0.85f, 0.1f, 1.0f), 1, 0.12f, 43, 0.4f);
            // The two cables up the slope and a chair just leaving.
            s.Use(OutdoorSurface.Metal, 2);
            for (int k = -1; k <= 1; k += 2) s.Rod(V(k * 1.25f, LiftCable, -0.6f), V(k * 1.25f, LiftCable, LiftSpan * 0.5f), 0.022f, 4, false);
            LiftChair(s, V(1.25f, LiftCable, 2.6f), 2, 6);
            // The queue rails.
            s.Use(OutdoorSurface.Metal, 1);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Rod(V(k * 0.9f + 1.25f, 0.24f, 0.4f), V(k * 0.9f + 1.25f, 1.1f, 0.4f), 0.03f, 5);
                s.Rod(V(k * 0.9f + 1.25f, 0.24f, 2.0f), V(k * 0.9f + 1.25f, 1.1f, 2.0f), 0.03f, 5);
                s.Rod(V(k * 0.9f + 1.25f, 1.1f, 0.4f), V(k * 0.9f + 1.25f, 1.1f, 2.0f), 0.025f, 5);
            }
            for(int j=-1;j<=1;j+=2)
            {
                s.Use(OutdoorSurface.Metal,2).Rod(V(0,LiftCable-1.55f,-.6f),V(j*1.36f,LiftCable-.25f,-.6f),.075f,7);
                s.Use(OutdoorSurface.PaintedMetal,5).Box(V(j*1.15f,LiftCable+.4f,-2.31f),V(.56f,.09f,.025f));
            }
            for(int j=0;j<8;j++) s.Use(OutdoorSurface.Metal,2).Rod(V(-2.2f,.33f+j*.236f,-2.16f),V(-1.69f,.33f+j*.236f,-2.16f),.021f,5);
            for(int j=0;j<2;j++) s.Rod(V(-2.2f+j*.51f,.25f,-2.16f),V(-2.2f+j*.51f,2.24f,-2.16f),.024f,5);
            return s.Bake("lift_station");
        }

        /// <summary>A lift tower with its crossarm and sheaves, the cable half a span each way and two chairs. Palette: 0 steel, 1 dark, 2 paint, 3 seat, 4 snow.</summary>
        static OutdoorModel LiftTowerModel()
        {
            if (OutdoorModel.TryGet("lift_tower", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#5C6672"), CMetalDark, Hex("#C8443A"), Hex("#3E4A5E"), CSnow);
            s.Use(OutdoorSurface.Stone, 0).RBox(V(0f, 0.15f, 0f), V(0.9f, 0.3f, 0.9f), 0.04f);
            s.Use(OutdoorSurface.Metal, 0).Cone(V(0f, 0.3f, 0f), 0.24f, 0.16f, LiftCable + 0.35f, 10);
            s.RBox(V(0f, LiftCable + 0.6f, 0f), V(3.0f, 0.2f, 0.24f), 0.05f);
            s.Use(OutdoorSurface.Ground, 4).Blob(V(0f, LiftCable + 0.72f, 0f), V(1.45f, 0.06f, 0.13f), 1, 0.15f, 51, 0.4f);
            for (int k = -1; k <= 1; k += 2)
            {
                s.Use(OutdoorSurface.PaintedMetal, 2).RBox(V(k * 1.25f, LiftCable + 0.3f, 0f), V(0.1f, 0.5f, 1.1f), 0.03f);
                s.Use(OutdoorSurface.Metal, 1);
                for (int i = -1; i <= 1; i++) s.Drum(V(k * 1.25f, LiftCable + 0.11f, i * 0.4f), Vector3.right, 0.11f, 0.06f, 10);
                s.Rod(V(k * 1.25f, LiftCable, -LiftSpan * 0.5f), V(k * 1.25f, LiftCable, LiftSpan * 0.5f), 0.022f, 4, false);
            }
            // The ladder up the mast.
            s.Use(OutdoorSurface.Metal, 1);
            for (int k = -1; k <= 1; k += 2) s.Rod(V(k * 0.14f, 0.4f, -0.27f), V(k * 0.14f, LiftCable + 0.3f, -0.2f), 0.012f, 4);
            for (float y = 0.7f; y < LiftCable + 0.2f; y += 0.45f) s.Rod(V(-0.14f, y, -0.265f), V(0.14f, y, -0.265f), 0.01f, 4, false);
            LiftChair(s, V(1.25f, LiftCable, -3.2f), 1, 3);
            LiftChair(s, V(-1.25f, LiftCable, 3.4f), 1, 3);
            return s.Bake("lift_tower");
        }

        /// <summary>A slalom gate: two sprung poles with a panel between them. Palette: 0 colour, 1 white.</summary>
        static OutdoorModel SkiGateModel()
        {
            if (OutdoorModel.TryGet("ski_gate", out var model)) return model;
            var s = new OutdoorSculpt().Palette(SkiPaints[0], CWhite);
            int g = s.Group(V(0f, 0f, 0f), OutdoorMotion.Sway, 1.2f);
            s.Use(OutdoorSurface.Plastic, 0, g);
            for (int k = -1; k <= 1; k += 2) s.Rod(V(k * 0.5f, 0f, 0f), V(k * 0.5f, 1.6f, 0f), 0.022f, 6);
            s.Use(OutdoorSurface.Fabric, 0, g).Box(V(0f, 1.18f, 0f), V(0.96f, 0.5f, 0.012f));
            s.Use(OutdoorSurface.Fabric, 1, g).Box(V(0f, 1.18f, 0.008f), V(0.5f, 0.16f, 0.006f));
            s.Box(V(0f, 1.18f, -0.008f), V(0.5f, 0.16f, 0.006f));
            for(int j=-1;j<=1;j+=2)
            {
                s.Use(OutdoorSurface.Plastic,0,g).Cone(V(j*.5f,0,0),.085f,.046f,.45f,9);
                for(int i=0;i<3;i++) s.Use(OutdoorSurface.Plastic,1,g).Cyl(V(j*.5f,.46f+i*.156f,0),.024f,.074f,8);
                s.Use(OutdoorSurface.Fabric,1,g).Box(V(0,1.18f+j*.194f,0),V(.955f,.022f,.018f));
                s.Use(OutdoorSurface.Fabric,0,g).Box(V(0,1.18f+j*.029f,0),V(.126f,.024f,.026f),Quaternion.Euler(0,0,-j*29));
            }
            return s.Bake("ski_gate");
        }

        /// <summary>Four metres of orange safety netting on stakes (along X). Palette: 0 net, 1 stake.</summary>
        static OutdoorModel SnowFenceModel()
        {
            if (OutdoorModel.TryGet("snow_fence", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CSafety, Woods[1]);
            s.Use(OutdoorSurface.Wood, 1);
            for (int i = 0; i < 3; i++) s.Rod(V(-2f + i * 2f, 0f, 0f), V(-2f + i * 2f, 1.25f, 0f), 0.03f, 5);
            s.Use(OutdoorSurface.Fabric, 0);
            for (int r = 0; r < 4; r++) s.Box(V(0f, 0.36f + r * 0.26f, 0f), V(4.0f, 0.1f, 0.012f));
            for (float x = -1.8f; x <= 1.81f; x += 0.4f) s.Box(V(x, 0.75f, 0f), V(0.05f, 0.88f, 0.014f));
            return s.Bake("snow_fence");
        }

        /// <summary>The fire in the middle of the square: a ring of stones, logs stood together and the flames. Palette: 0-1 stone, 2 log, 3 flame, 4 ember, 5 ash.</summary>
        static OutdoorModel FirePitModel()
        {
            if (OutdoorModel.TryGet("fire_pit", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CStoneDark, Hex("#8E897C"), CLog, CFlame, CEmber, CCoal);
            s.Use(OutdoorSurface.Stone, 5).Cyl(V(0f, 0f, 0f), 0.8f, 0.06f, 14);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                s.Use(OutdoorSurface.Stone, i % 2).Blob(V(Mathf.Cos(a) * 0.86f, 0.14f, Mathf.Sin(a) * 0.86f), V(.22f+.045f*Mathf.Sin(i),.155f+.047f*Mathf.Cos(i*3),.19f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg + 90f, 0f), 1, 0.2f, 61 + i, 0.3f);
            }
            s.Use(OutdoorSurface.Bark, 5);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f + 0.3f;
                s.Rod(V(Mathf.Cos(a) * 0.5f, 0.06f, Mathf.Sin(a) * 0.5f), V(Mathf.Cos(a + 2.6f) * 0.08f, 0.62f, Mathf.Sin(a + 2.6f) * 0.08f), 0.075f, 0.06f, 6);
            }
            for(int j=0;j<22;j++)
            {
                float a=j*2.4f;
                var p=V(Mathf.Cos(a),0,Mathf.Sin(a))*(.17f+.095f*(j%5));
                s.Use(OutdoorSurface.Lamp,3+j%2).Blob(p+V(0,.075f,0),V(.085f,.038f,.067f),1,.35f,j);
            }
            for(int j=0;j<3;j++)
            {
                int g=s.Group(V(0,.21f,0),OutdoorMotion.Flame,6+j*2);
                for(int i=0;i<4;i++)
                {
                    float a=(j*4+i)*2.4f;
                    var dir=V(Mathf.Cos(a),0,Mathf.Sin(a));
                    var foot=dir*(.135f+.06f*j)+V(0,.154f,0);
                    float h=.92f-.16f*j+.123f*Mathf.Cos(i*4);
                    s.Use(OutdoorSurface.Lamp,3+(j+i)%2,g).Tube(
                        new[]{foot,foot+V(0,.21f,0)+dir*.048f,foot+V(0,h*.71f,0)-dir*.105f,foot+V(0,h,0)+dir*.024f},
                        new[]{.08f,.123f,.053f,.003f},6,true);
                    s.Ball(foot+V(0,h+.12f,0),.013f,1);
                }
            }
            return s.Bake("fire_pit");
        }

        /// <summary>
        /// The hut that rents skates by the frozen lake: log walls, a counter with a red awning under a snowy roof and
        /// pairs of skates hung by their laces (the counter faces -Z). Palette: 0 logs, 1 timber, 2 snow, 3 awning, 4 white, 5 steel, 6 sign.
        /// </summary>
        static OutdoorModel SkateHutModel()
        {
            if (OutdoorModel.TryGet("skate_hut", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#8A5A3C"), Hex("#5A3E2B"), CSnow, Hex("#C8443A"), CWhite, CMetal, Hex("#F2C230"));
            const float w = 2.6f, d = 2.0f, hgt = 2.1f;
            s.Use(OutdoorSurface.Wood, 0);
            s.Box(V(0f, hgt * 0.5f, d * 0.5f - 0.08f), V(w, hgt, 0.16f));
            for (int k = -1; k <= 1; k += 2) s.Box(V(k * (w * 0.5f - 0.08f), hgt * 0.5f, 0f), V(0.16f, hgt, d));
            s.Box(V(0f, 0.5f, -d * 0.5f + 0.08f), V(w, 1.0f, 0.16f));
            s.Box(V(0f, hgt - 0.15f, -d * 0.5f + 0.08f), V(w, 0.3f, 0.16f));
            s.Use(OutdoorSurface.Wood, 1);
            for (float y = 0.2f; y < hgt; y += 0.2f)
                for (int k = -1; k <= 1; k += 2) s.Box(V(k * (w * 0.5f + 0.004f), y, 0f), V(0.01f, 0.02f, d));           // the joints between the logs
            s.RBox(V(0f, 1.03f, -d * 0.5f - 0.1f), V(w + 0.1f, 0.07f, 0.5f), 0.02f);                                       // the counter
            for (int k = -1; k <= 1; k += 2) s.RBox(V(k * (w * 0.5f - 0.06f), hgt * 0.5f, -d * 0.5f + 0.06f), V(0.14f, hgt, 0.14f), 0.02f);
            // The roof: two slopes with the snow lying thick on them.
            for (int k = -1; k <= 1; k += 2)
            {
                var tilt = Quaternion.Euler(0f, 0f, -k * 28f);
                s.Use(OutdoorSurface.Wood, 1).Box(V(k * 0.78f, hgt + 0.38f, 0f), V(1.86f, 0.08f, d + 0.6f), tilt);
                s.Use(OutdoorSurface.Ground, 2).RBox(V(k * 0.76f, hgt + 0.5f, 0f), V(1.8f, 0.16f, d + 0.5f), 0.07f, tilt, 2);
            }
            s.Use(OutdoorSurface.Wood, 0).Extrude(V(0f, 0f, d * 0.5f - 0.08f), Quaternion.identity, new[] { V(-w * 0.5f, hgt), V(w * 0.5f, hgt), V(0f, hgt + 0.72f) }, 0.16f);
            s.Extrude(V(0f, 0f, -d * 0.5f + 0.08f), Quaternion.identity, new[] { V(-w * 0.5f, hgt), V(w * 0.5f, hgt), V(0f, hgt + 0.72f) }, 0.16f);
            // The awning and the sign over the counter.
            s.Use(OutdoorSurface.Fabric, 3).Box(V(0f, hgt - 0.12f, -d * 0.5f - 0.42f), V(w + 0.2f, 0.04f, 0.9f), Quaternion.Euler(-16f, 0f, 0f));
            s.Use(OutdoorSurface.Fabric, 4);
            for (float x = -1.1f; x <= 1.11f; x += 0.55f) s.Box(V(x, hgt - 0.115f, -d * 0.5f - 0.42f), V(0.26f, 0.045f, 0.9f), Quaternion.Euler(-16f, 0f, 0f));
            s.Use(OutdoorSurface.Wood, 6).RBox(V(0f, hgt + 0.34f, -d * 0.5f - 0.02f), V(1.2f, 0.3f, 0.05f), 0.02f);
            // Skates hung in the opening.
            for (int i = 0; i < 4; i++)
            {
                float x = -0.9f + i * 0.6f;
                s.Use(OutdoorSurface.Fabric, i % 2 == 0 ? 4 : 1).RBox(V(x, 1.5f, -d * 0.5f + 0.2f), V(0.1f, 0.2f, 0.22f), 0.03f);
                s.Use(OutdoorSurface.Metal, 5).Box(V(x, 1.385f, -d * 0.5f + 0.2f), V(0.012f, 0.03f, 0.28f));
                s.Rod(V(x, 1.6f, -d * 0.5f + 0.2f), V(x, 1.8f, -d * 0.5f + 0.12f), 0.006f, 3, false);
            }
            return s.Bake("skate_hut");
        }
    }
}
