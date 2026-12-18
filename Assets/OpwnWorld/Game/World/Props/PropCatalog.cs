using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>The original street props rebuilt in detail: bush, flower bed, lamp post, bench, car, bus stop, fountain and playground.</summary>
    public static partial class PropBuilder
    {
        static readonly Color CMetal = Hex("#6B7280"), CMetalDark = Hex("#3D4148"), CWhite = Hex("#F5F2EA"), CStone = Hex("#D9D4C7"), CStoneDark = Hex("#BDB7A8");
        static readonly Color CWater = Hex("#9FD6E8"), CWaterLight = Hex("#D4F1F9"), CSoil = Hex("#8A6B4F"), CRubber = Hex("#2E3033"), CGlass = Hex("#BFE4F0");
        static readonly Color[] Woods = { Hex("#C99B6B"), Hex("#B98558"), Hex("#DDB98F") };
        static readonly Color[] BenchMetals = { Hex("#3F5F4F"), Hex("#3D4148"), Hex("#5A4A42") };
        static readonly Color[] CarPaints = { Hex("#EF6F6C"), Hex("#5C8DD6"), Hex("#F7D460"), Hex("#F4F1E6"), Hex("#7CC68D"), Hex("#F2A65A"), Hex("#A9B4C2"), Hex("#4A5568") };
        static readonly Color[] PlayColors = { Hex("#5C8DD6"), Hex("#EF6F6C"), Hex("#F7D460"), Hex("#F2A65A"), Hex("#7CC68D") };

        static Vector2[] P(params float[] ry)
        {
            var list = new Vector2[ry.Length / 2];
            for (int i = 0; i < list.Length; i++) list[i] = new Vector2(ry[i * 2], ry[i * 2 + 1]);
            return list;
        }

        static bool BuildOther(Transform root, string type, float x, float z, float rotDeg, int detail)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "bush":
                {
                    var leaves = Pick(ShadeLeaves, h2);
                    BushModel(h < 0.4f ? 1 : 0).Spawn(root, new[] { leaves[0], leaves[1], leaves[2], Pick(FlowerColors, H(x, z, 6)), Hex("#F7D460") }, 0.85f + h * 0.3f, Mathf.Floor(h2 * 4f) * 90f, h * 6f);
                    return true;
                }
                case "flower":
                    FlowerBedModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { CSoil, CStone, Hex("#6DBB6A"), Pick(FlowerColors, h2), Pick(FlowerColors, H(x, z, 7)), Hex("#F7D460") }, 1f, Mathf.Floor(h * 4f) * 90f);
                    return true;
                case "lamp":
                {
                    var model = LampModel();
                    var renderers = model.Spawn(root, new[] { CMetalDark, LampGlassOff, CMetal });
                    var lightGo = new GameObject("LampLight");
                    lightGo.transform.SetParent(OutdoorModel.Child(root, "Dynamic"), false);
                    lightGo.transform.localPosition = new Vector3(0f, 3.0f, 0f);
                    var light = lightGo.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.range = 7f;
                    light.intensity = 5.6f;
                    light.color = new Color(1f, 0.81f, 0.52f, 1f);
                    light.enabled = false;
                    int glass = model.PartIndex(OutdoorSurface.Lamp, 1);
                    Lamps.Add(new LampHandle { root = root, glass = glass >= 0 ? renderers[glass] : null, light = light });
                    return true;
                }
                case "bench":
                    BenchModel().Spawn(root, new[] { Pick(Woods, h), Pick(BenchMetals, h2) });
                    return true;
                case "car":
                    BuildVehicle(root, h2>.985f ? Supercar : h2>.89f ? Motorcycle : h2>.79f ? Luxury : Mathf.Min(3,(int)(h2*5)), h, detail);
                    return true;
                case "busstop":
                    BusStopModel().Spawn(root, new[] { CMetal, CGlass, Hex("#5C8DD6"), Woods[0], Hex("#3B82C4"), CWhite, Hex("#F2A65A") });
                    Prims.Text(OutdoorModel.Child(root, "Static"), "SignText", "ÔNIBUS", new Vector3(1.65f, 2.12f, -0.33f), Quaternion.identity, 0.11f, Color.white);
                    return true;
                case "fountain":
                    FountainModel().Spawn(root, new[] { CStone, CStoneDark, CWater, CWaterLight });
                    return true;
                case "playground":
                    PlaygroundModel().Spawn(root, new[] { PlayColors[0], PlayColors[1], PlayColors[2], PlayColors[3], CMetal, CRubber, Hex("#EBD9A8"), Woods[0], PlayColors[4] });
                    return true;
            }
            return false;
        }

        static void OtherBounds(string type, float x, float z, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "bench": center = new Vector3(0f, 0.5f, 0.05f); size = new Vector3(1.6f, 1.0f, 0.7f); break;
                case "lamp": center = new Vector3(0f, 1.7f, 0f); size = new Vector3(0.5f, 3.4f, 0.5f); break;
                case "playground": center = new Vector3(0f, 1.15f, -0.3f); size = new Vector3(4.0f, 2.3f, 3.2f); break;
                case "fountain": center = new Vector3(0f, 1.0f, 0f); size = new Vector3(2.9f, 2.0f, 2.9f); break;
                case "busstop": center = new Vector3(0.2f, 1.25f, 0.1f); size = new Vector3(3.2f, 2.5f, 1.5f); break;
                case "bush": center = new Vector3(0f, 0.35f, 0f); size = new Vector3(1.1f, 0.7f, 1.1f); break;
                case "car": center = new Vector3(0f, 0.7f, 0f); size = new Vector3(1.8f, 1.4f, 4.0f); break;
                case "flower": center = new Vector3(0f, 0.15f, 0f); size = new Vector3(1.0f, 0.3f, 1.0f); break;
            }
        }

        // ------------------------------------------------------------------ greenery

        /// <summary>Foliage lump with leaves, for shrubs (palette as trees: 1 leaf, 2 light, 3 dark).</summary>
        /// <summary>Set by the models that have a simplified version while they sculpt it (see <see cref="Shrub"/>).</summary>
        static int shrubLod;

        static void Shrub(OutdoorSculpt s, int tint, int group, Vector3 center, Vector3 radii, int frequency, int seed, int leaves, float leafSize)
        {
            var rot = Quaternion.Euler(0f, seed * 47f, 0f);
            // The simplified shrub keeps its outline and its colours: a coarser mound and a third of the loose leaves.
            if (shrubLod > 0) { frequency = Mathf.Max(1, frequency - 1); leaves = leaves / 3; }
            s.Use(OutdoorSurface.Foliage, tint, group).Blob(center, radii*.69f, rot, frequency, .39f, seed);
            for(int i=0;i<(shrubLod>0?2:9);i++)
            {
                float a=seed+2.4f*i;
                var tip=center+V(Mathf.Cos(a)*radii.x*.73f,Mathf.Sin(a*3)*radii.y*.55f,Mathf.Sin(a)*radii.z*.73f);
                s.Use(OutdoorSurface.Foliage,i%3,group).Blob(tip,radii*.31f,1,.32f,seed+i);
                if(shrubLod==0) Spray(s,tip,radii*.34f,group,i%3,1,seed+i,8);
            }
            if (leaves > 0) Leaves(s, tint == 2 ? 1 : 2, tint == 0 ? 1 : 0, group, center, radii*.73f, rot, 0.28f, seed, shrubLod>0?leaves:leaves*2, leafSize, -0.62f, .43f);
        }

        /// <summary>Palette: 0 leaf, 1 sunlit leaf, 2 shaded leaf, 3 petals, 4 flower centre.</summary>
        static OutdoorModel BushModel(int variant)
        {
            string key = "bush_v" + variant + (detailNow > 0 ? "_low" : "");
            if (OutdoorModel.TryGet(key, out var model)) return model;
            shrubLod = detailNow;
            var s = new OutdoorSculpt().Palette(Hex("#63B36F"), Hex("#86CC83"), Hex("#4C9A62"), Hex("#F29BC1"), Hex("#F7D460"));
            int g = s.Group(Vector3.zero, OutdoorMotion.Rustle, 1.6f);
            Shrub(s, 0, g, V(0f, 0.3f, 0f), V(0.46f, 0.36f, 0.46f), 3, 201 + variant, 40, 0.16f);
            Shrub(s, 2, g, V(0.27f, 0.24f, 0.16f), V(0.3f, 0.26f, 0.3f), 2, 203 + variant, 16, 0.14f);
            Shrub(s, 1, g, V(-0.22f, 0.22f, -0.2f), V(0.27f, 0.22f, 0.27f), 2, 205 + variant, 14, 0.14f);
            if (variant == 1)
            {
                var rng = new Rng(211);
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 2.4f, r = rng.Range(0.08f, 0.3f);
                    Daisy(s, V(Mathf.Cos(a) * r, 0.66f - r * 0.45f, Mathf.Sin(a) * r), 0.07f, 5, OutdoorSurface.Foliage, 3, 4, rng.Range(-25f, 25f), rng.Range(0f, 360f));
                }
            }
            shrubLod = 0;
            return s.Bake(key);
        }

        /// <summary>Palette: 0 soil, 1 kerb stone, 2 leaves, 3 and 4 petals, 5 flower centre.</summary>
        static OutdoorModel FlowerBedModel(int variant)
        {
            string key = "flowerbed_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CSoil, CStone, Hex("#6DBB6A"), Hex("#F29BC1"), Hex("#F7D460"), Hex("#F7D460"));
            var rng = new Rng(300 + variant);
            s.Use(OutdoorSurface.Stone, 1).Torus(V(0f, 0.045f, 0f), Quaternion.identity, 0.46f, 0.05f, 14, 4, 1f);
            s.Use(OutdoorSurface.Ground, 0).Disc(V(0f, 0.075f, 0f), 0.45f, 14);
            for (int i = 0; i < 11; i++)
            {
                float a = i * 2.39996f + variant, r = 0.38f * Mathf.Sqrt((i + 0.5f) / 11f), top = rng.Range(0.18f, 0.28f);
                Vector3 foot = V(Mathf.Cos(a) * r, 0.075f, Mathf.Sin(a) * r);
                s.Use(OutdoorSurface.Foliage, 2).Rod(foot, foot + Vector3.up * top, 0.008f, 3, false);
                Tuft(s, foot, 0.11f, 2, ref rng);
                Daisy(s, foot + Vector3.up * top, rng.Range(0.055f, 0.075f), 5, OutdoorSurface.Foliage, i % 2 == 0 ? 3 : 4, 5, rng.Range(-22f, 22f), rng.Range(0f, 360f));
            }
            return s.Bake(key);
        }

        // ------------------------------------------------------------------ street furniture

        /// <summary>Lamp post with a lantern. Palette: 0 post, 1 lantern glass (its own "Dynamic" part so it can be swapped at night), 2 cap.</summary>
        static OutdoorModel LampModel()
        {
            // On the lightest tier the post is turned with fewer sides and a plainer foot, and the ribs (a centimetre
            // thick) are left out: from the distance that tier allows, the silhouette is the same.
            bool light = detailNow >= 2;
            string key = light ? "lamp_post_low" : "lamp_post";
            if (OutdoorModel.TryGet(key, out var model)) return model;
            int sides = light ? 6 : 10;
            var s = new OutdoorSculpt().Palette(CMetalDark, LampGlassOff, CMetal);
            if (light)
                s.Use(OutdoorSurface.PaintedMetal, 0).Lathe(Vector3.zero, P(0f, 0f, 0.17f, 0f, 0.13f, 0.09f, 0.13f, 0.3f, 0.075f, 0.42f, 0.05f, 0.58f,
                    0.042f, 2.6f, 0.07f, 2.66f, 0.06f, 2.8f, 0f, 2.8f), sides);
            else
                s.Use(OutdoorSurface.PaintedMetal, 0).Lathe(Vector3.zero, P(0f, 0f, 0.17f, 0f, 0.17f, 0.05f, 0.13f, 0.09f, 0.13f, 0.3f, 0.1f, 0.36f, 0.075f, 0.42f, 0.07f, 0.5f, 0.05f, 0.58f,
                    0.042f, 2.6f, 0.07f, 2.63f, 0.07f, 2.68f, 0.045f, 2.72f, 0.06f, 2.8f, 0f, 2.8f), sides);
            // Four slim ribs around the glass.
            for (int i = 0; i < 4 && !light; i++)
            {
                float a = i * Mathf.PI * 0.5f + 0.785f, c = Mathf.Cos(a), sn = Mathf.Sin(a);
                s.Pipe(0.012f, 4, 2, V(c * 0.07f, 2.8f, sn * 0.07f), V(c * 0.165f, 2.88f, sn * 0.165f), V(c * 0.18f, 3.08f, sn * 0.18f), V(c * 0.14f, 3.2f, sn * 0.14f));
            }
            int g = s.Group(V(0f, 2.8f, 0f), OutdoorMotion.None, 0f);
            s.Use(OutdoorSurface.Lamp, 1, g).Lathe(Vector3.zero, P(0f, 2.8f, 0.06f, 2.8f, 0.15f, 2.87f, 0.165f, 3.08f, 0.125f, 3.2f, 0f, 3.2f), sides);
            if (light) s.Use(OutdoorSurface.Metal, 2).Lathe(Vector3.zero, P(0f, 3.19f, 0.2f, 3.2f, 0.1f, 3.32f, 0.03f, 3.38f, 0f, 3.44f), sides);
            else s.Use(OutdoorSurface.Metal, 2).Lathe(Vector3.zero, P(0f, 3.19f, 0.19f, 3.19f, 0.2f, 3.22f, 0.1f, 3.32f, 0.035f, 3.36f, 0.025f, 3.43f, 0f, 3.44f), sides);
            return s.Bake(key);
        }

        /// <summary>Park bench: wooden slats on tubular iron ends with curved armrests. Palette: 0 wood, 1 iron.</summary>
        static OutdoorModel BenchModel()
        {
            if (OutdoorModel.TryGet("bench", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[0], BenchMetals[0]);
            s.Use(OutdoorSurface.PaintedMetal, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 0.62f;
                s.Pipe(0.02f, 5, 2, V(x, 0f, -0.2f), V(x, 0.42f, -0.21f), V(x, 0.6f, -0.2f), V(x, 0.63f, -0.04f), V(x, 0.6f, 0.17f));
                s.Pipe(0.02f, 5, 2, V(x, 0f, 0.25f), V(x, 0.42f, 0.17f), V(x, 0.88f, 0.275f));
                s.Rod(V(x, 0.4f, -0.2f), V(x, 0.4f, 0.17f), 0.018f, 5);
                s.Cyl(V(x, 0f, -0.2f), 0.035f, 0.02f, 6);
                s.Cyl(V(x, 0f, 0.25f), 0.035f, 0.02f, 6);
            }
            s.Rod(V(-0.62f, 0.2f, 0.21f), V(0.62f, 0.2f, 0.21f), 0.014f, 4);
            s.Use(OutdoorSurface.Wood, 0);
            for (int i = 0; i < 4; i++) s.Box(V(0f, 0.432f + Mathf.Abs(i - 1.5f) * 0.006f, -0.17f + i * 0.108f), V(1.46f, 0.028f, 0.088f));
            for (int i = 0; i < 3; i++)
            {
                float y = 0.56f + i * 0.125f;
                s.Box(V(0f, y, 0.165f + (y - 0.42f) * 0.228f), V(1.46f, 0.09f, 0.026f), Quaternion.Euler(13f, 0f, 0f));
            }
            return s.Bake("bench");
        }

        internal const int Luxury = 4, Motorcycle = 5;

        /// <summary>Compact car pointing towards +Z. Palette: 0 paint, 1 glass, 2 tyres, 3 chrome, 4 bumpers and trim, 5 headlights, 6 tail lights, 7 plates, 8 rims.</summary>
        internal static void BuildVehicle(Transform root, int variant, float paint, int detail, bool moving = false, Sim.VehicleState owner = null)
        {
            var model = variant == Motorcycle ? MotorcycleModel(moving,detail>=2) : CarModel(variant, detail >= 2, owner?.dented == true, owner?.rims ?? 0);
            if(variant == Luxury) paint = paint < .5f ? .96f : .44f;
            if(variant == Supercar) paint=.65f;
            var body = owner != null && owner.paint > 0 && owner.paint <= CarPaints.Length
                ? CarPaints[owner.paint-1] : Pick(CarPaints,paint);
            var rim = owner?.rims == 1 ? Hex("#292831") : owner?.rims == 2 ? Hex("#CD9356") : Hex("#C9CED6");
            model.Spawn(root, new[] { body, Hex("#374D5A"), CRubber,
                Hex("#C9CED6"), CMetalDark, Hex("#FFF1D5"), Hex("#BE2431"), CWhite, rim });
        }

        static OutdoorModel MotorcycleModel(bool rider, bool light)
        {
            string key = "moto_"+rider+"_"+light;
            if(OutdoorModel.TryGet(key,out var cached)) return cached;
            var s = new OutdoorSculpt().Palette(CarPaints[0],CGlass,CRubber,CWhite,CMetalDark,CWhite,CarPaints[0],CWhite);
            int n=light?10:16;
            for(int sign=-1;sign<=1;sign+=2)
            {
                var hub=V(0,.33f,sign*.74f);
                s.Use(OutdoorSurface.Rubber,2).Torus(hub,OutdoorSculpt.Along(Vector3.right),.253f,.076f,n,6);
                s.Use(OutdoorSurface.Metal,3).Torus(hub,OutdoorSculpt.Along(Vector3.right),.185f,.021f,n,4);
                s.Drum(hub,Vector3.right,.074f,.19f,10);
                for(int i=0;i<6;i++)
                    s.Rod(hub,hub+V(0,Mathf.Sin(i*Mathf.PI/3)*.19f,Mathf.Cos(i*Mathf.PI/3)*.19f),.017f,4);
                s.Rod(V(sign*.115f,.33f,.74f),V(sign*.115f,1.01f,.43f),.032f);
                s.Rod(V(sign*.115f,.33f,-.74f),V(sign*.115f,.33f,.07f),.036f);
                s.Rod(V(sign*.115f,.33f,-.74f),V(sign*.115f,.77f,-.36f),.03f);
                s.Use(OutdoorSurface.PaintedMetal,0).Rod(V(sign*.13f,.33f,0),V(sign*.13f,.85f,.41f),.047f);
            }
            s.Use(OutdoorSurface.Metal,4).RBox(V(0,.49f,.02f),V(.4f,.44f,.51f),.1f);
            s.Rod(V(-.34f,.99f,.42f),V(.34f,.99f,.42f),.026f);
            s.Use(OutdoorSurface.Metal,3).Rod(V(.21f,.27f,.08f),V(.21f,.44f,-.81f),.055f,8);
            s.Use(OutdoorSurface.PaintedMetal,0).Ball(V(0,.79f,.2f),V(.237f,.192f,.314f));
            s.RBox(V(0,.77f,-.49f),V(.34f,.14f,.61f),.06f);
            s.Use(OutdoorSurface.Rubber,2).RBox(V(0,.839f,-.32f),V(.32f,.11f,.68f),.05f);
            s.Use(OutdoorSurface.Lamp,5).Drum(V(0,.904f,.59f),Vector3.forward,.118f,.152f,12);
            s.Use(OutdoorSurface.Plastic,6).Box(V(0,.78f,-.798f),V(.235f,.074f,.04f));
            if(rider)
            {
                s.Use(OutdoorSurface.Fabric,1).Rod(V(0,.97f,-.205f),V(0,1.39f,.012f),.166f,.202f,9);
                s.Use(OutdoorSurface.Rubber,2).Ball(V(0,1.59f,.077f),V(.165f,.195f,.189f));
                s.Use(OutdoorSurface.Glass,4).Ball(V(0,1.61f,.142f),V(.165f,.09f,.144f));
                for(int side=-1;side<=1;side+=2)
                {
                    var grip=V(side*.285f,.99f,.42f);
                    s.Use(OutdoorSurface.Fabric,1).Tube(new[]{V(side*.14f,1.36f,0),V(side*.305f,1.145f,.11f),grip},.085f,.055f,7);
                    s.Use(OutdoorSurface.Rubber,2).Ball(grip,.064f,1);
                    s.Use(OutdoorSurface.Fabric,4).Tube(new[]{V(side*.09f,.965f,-.23f),V(side*.24f,.706f,.16f),V(side*.22f,.385f,-.1f)},.115f,.069f,7);
                    s.Use(OutdoorSurface.Rubber,2).RBox(V(side*.21f,.346f,-.04f),V(.14f,.122f,.268f),.049f);
                }
            }
            else s.Use(OutdoorSurface.Metal,4).Rod(V(0,.32f,-.21f),V(-.31f,.015f,-.34f),.022f);
            return s.Bake(key);
        }

        /// <summary>Bus shelter open towards -Z. Palette: 0 frame, 1 glass, 2 roof, 3 wood, 4 sign blue, 5 white, 6 bin.</summary>
        static OutdoorModel BusStopModel()
        {
            if (OutdoorModel.TryGet("busstop", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CMetal, CGlass, Hex("#5C8DD6"), Woods[0], Hex("#3B82C4"), CWhite, Hex("#F2A65A"));
            s.Use(OutdoorSurface.Metal, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * 1.25f;
                s.Rod(V(x, 0f, 0.5f), V(x, 2.05f, 0.5f), 0.04f, 6);
                s.Cyl(V(x, 0f, 0.5f), 0.08f, 0.03f, 8);
                s.Pipe(0.035f, 6, 2, V(x, 2.0f, 0.5f), V(x, 2.28f, 0.36f), V(x, 2.37f, -0.15f), V(x, 2.3f, -0.62f));   // cantilever arm
            }
            s.Rod(V(-1.25f, 0.42f, 0.5f), V(1.25f, 0.42f, 0.5f), 0.022f, 5);
            s.Rod(V(-1.25f, 2.02f, 0.5f), V(1.25f, 2.02f, 0.5f), 0.022f, 5);
            s.Rod(V(-0.42f, 0.42f, 0.5f), V(-0.42f, 2.02f, 0.5f), 0.016f, 4);
            s.Rod(V(0.42f, 0.42f, 0.5f), V(0.42f, 2.02f, 0.5f), 0.016f, 4);
            // Bench frame and backrest rail.
            s.Pipe(0.022f, 5, 1, V(-0.75f, 0f, 0.1f), V(-0.75f, 0.42f, 0.1f), V(-0.75f, 0.42f, 0.4f), V(-0.75f, 0f, 0.4f));
            s.Pipe(0.022f, 5, 1, V(0.75f, 0f, 0.1f), V(0.75f, 0.42f, 0.1f), V(0.75f, 0.42f, 0.4f), V(0.75f, 0f, 0.4f));
            // Route sign pole.
            s.Rod(V(1.65f, 0f, -0.3f), V(1.65f, 2.62f, -0.3f), 0.032f, 6);
            s.Cyl(V(1.65f, 0f, -0.3f), 0.07f, 0.03f, 8);
            // Curved roof: an arc in the ZY plane extruded along X.
            Prof.Clear();
            for (int i = 0; i <= 8; i++) { float f = i / 8f; Prof.Add(V(0.66f - 1.4f * f, 2.32f + 0.12f * Mathf.Sin(f * Mathf.PI) - 0.03f * f)); }
            for (int i = 8; i >= 0; i--) { float f = i / 8f; Prof.Add(V(0.66f - 1.4f * f, 2.37f + 0.12f * Mathf.Sin(f * Mathf.PI) - 0.03f * f)); }
            s.Use(OutdoorSurface.PaintedMetal, 2).Extrude(Vector3.zero, Quaternion.Euler(0f, -90f, 0f), Prof, 2.8f, 40f);
            s.Use(OutdoorSurface.Glass, 1);
            for (int i = -1; i <= 1; i++) s.Box(V(i * 0.84f, 1.22f, 0.5f), V(0.78f, 1.5f, 0.02f));
            s.Box(V(1.25f, 1.25f, 0.1f), V(0.02f, 1.4f, 0.68f));
            s.Use(OutdoorSurface.Wood, 3);
            for (int i = 0; i < 3; i++) s.Box(V(0f, 0.445f, 0.14f + i * 0.11f), V(1.74f, 0.03f, 0.095f));
            s.Box(V(0f, 0.8f, 0.44f), V(1.74f, 0.11f, 0.026f));
            // Timetable on the side panel and the route sign.
            s.Use(OutdoorSurface.Plastic, 5);
            s.Box(V(1.235f, 1.35f, 0.1f), V(0.012f, 0.62f, 0.44f));
            s.RBox(V(1.65f, 2.34f, -0.31f), V(0.5f, 0.52f, 0.02f), 0.01f);
            s.Use(OutdoorSurface.Plastic, 4);
            s.RBox(V(1.65f, 2.34f, -0.3f), V(0.56f, 0.58f, 0.03f), 0.012f);
            s.RBox(V(1.65f, 2.4f, -0.325f), V(0.34f, 0.17f, 0.012f), 0.004f);              // bus pictogram body
            for (int i = 0; i < 4; i++) s.Box(V(1.228f, 1.52f - i * 0.11f, 0.1f), V(0.006f, 0.035f, 0.36f));   // timetable lines
            s.Use(OutdoorSurface.Rubber, 0);
            s.Drum(V(1.55f, 2.31f, -0.332f), Vector3.forward, 0.035f, 0.012f, 8);
            s.Drum(V(1.75f, 2.31f, -0.332f), Vector3.forward, 0.035f, 0.012f, 8);
            // Litter bin hanging on a post.
            s.Use(OutdoorSurface.Plastic, 6).Lathe(V(-1.5f, 0.62f, 0.5f), P(0f, 0f, 0.12f, 0f, 0.15f, 0.36f, 0.165f, 0.38f, 0.15f, 0.4f, 0.13f, 0.38f, 0.1f, 0.04f, 0f, 0.04f), 10);
            s.Use(OutdoorSurface.Metal, 0).Rod(V(-1.25f, 0.9f, 0.5f), V(-1.4f, 0.9f, 0.5f), 0.015f, 4);
            return s.Bake("busstop");
        }

        // ------------------------------------------------------------------ plaza

        /// <summary>Three-tier fountain. Palette: 0 stone, 1 darker stone, 2 water, 3 falling water.</summary>
        static OutdoorModel FountainModel()
        {
            if (OutdoorModel.TryGet("fountain", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CStone, CStoneDark, CWater, CWaterLight);
            s.Use(OutdoorSurface.Stone, 0).Lathe(Vector3.zero, P(0f, 0f, 1.38f, 0f, 1.4f, 0.04f, 1.36f, 0.1f, 1.33f, 0.34f, 1.4f, 0.4f, 1.43f, 0.46f, 1.4f, 0.52f, 1.24f, 0.52f, 1.2f, 0.47f, 1.18f, 0.2f, 0f, 0.2f), 28);
            s.Use(OutdoorSurface.Stone, 1).Lathe(Vector3.zero, P(0.34f, 0.2f, 0.36f, 0.26f, 0.26f, 0.32f, 0.2f, 0.5f, 0.17f, 0.8f, 0.22f, 0.95f, 0.16f, 1.02f, 0.14f, 1.12f), 14);
            s.Use(OutdoorSurface.Stone, 0).Lathe(Vector3.zero, P(0.14f, 1.1f, 0.3f, 1.14f, 0.62f, 1.26f, 0.7f, 1.36f, 0.68f, 1.4f, 0.6f, 1.37f, 0.3f, 1.25f, 0f, 1.24f), 20);
            s.Use(OutdoorSurface.Stone, 1).Lathe(Vector3.zero, P(0.1f, 1.24f, 0.12f, 1.3f, 0.07f, 1.36f, 0.06f, 1.6f, 0.1f, 1.66f, 0.24f, 1.72f, 0.27f, 1.78f, 0.24f, 1.8f, 0.1f, 1.74f, 0f, 1.73f), 12);
            int g = s.Group(V(0f, 0.42f, 0f), OutdoorMotion.CircularWater, 0.008f);
            s.Use(OutdoorSurface.Water, 2, g).Ripple(V(0f, 0.42f, 0f), 1.19f, 28, 5, 0.012f, 3);
            s.Use(OutdoorSurface.Water, 2).Disc(V(0f, 1.36f, 0f), 0.62f, 20);
            s.Disc(V(0f, 1.775f, 0f), 0.235f, 12);
            s.Use(OutdoorSurface.Water, 3).Lathe(Vector3.zero, P(0.02f, 1.78f, 0.04f, 1.95f, 0.02f, 2.08f, 0f, 2.1f), 8);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f + 0.3f;
                Vector3 d = V(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Pts.Clear();
                OutdoorMeshes.BezierPoints(Pts, d * 0.66f + Vector3.up * 1.39f, d * 0.84f + Vector3.up * 1.42f, d * 0.95f + Vector3.up * 1.0f, d * 0.98f + Vector3.up * 0.43f, 5);
                s.Tube(Pts, 0.022f, 0.035f, 4, false);
            }
            for(int j=0;j<8;j++)
            {
                var at=V(Mathf.Cos(j*Mathf.PI/4)*0.85f,0.443f,Mathf.Sin(j*Mathf.PI/4)*0.85f);
                s.Use(OutdoorSurface.Water,3,g).Ring(at,.108f,.135f,14);
                s.Ring(at,.185f,.193f,18);
            }
            return s.Bake("fountain");
        }

        /// <summary>Playground: swing set, slide tower, seesaw and sandbox. Palette: 0 blue, 1 red, 2 yellow, 3 orange, 4 metal, 5 rubber, 6 sand, 7 wood, 8 green.</summary>
        static OutdoorModel PlaygroundModel()
        {
            if (OutdoorModel.TryGet("playground", out var model)) return model;
            var s = new OutdoorSculpt().Palette(PlayColors[0], PlayColors[1], PlayColors[2], PlayColors[3], CMetal, CRubber, Hex("#EBD9A8"), Woods[0], PlayColors[4]);
            // Swing set: two A-frames and a top bar.
            s.Use(OutdoorSurface.PaintedMetal, 0);
            for (int end = 0; end < 2; end++)
            {
                float x = end == 0 ? -1.85f : -0.05f;
                s.Rod(V(x, 2.15f, 0.75f), V(x, 0f, 0.2f), 0.04f, 6);
                s.Rod(V(x, 2.15f, 0.75f), V(x, 0f, 1.3f), 0.04f, 6);
            }
            s.Use(OutdoorSurface.PaintedMetal, 1).Rod(V(-1.92f, 2.15f, 0.75f), V(0.02f, 2.15f, 0.75f), 0.045f, 8);
            for (int k = 0; k < 2; k++)
            {
                float x = -1.4f + k * 0.9f;
                int g = s.Group(V(x, 2.15f, 0.75f), OutdoorMotion.Swing, 5f);
                s.Use(OutdoorSurface.Metal, 4, g);
                s.Rod(V(x - 0.17f, 2.13f, 0.75f), V(x - 0.17f, 0.5f, 0.75f), 0.01f, 3, false);
                s.Rod(V(x + 0.17f, 2.13f, 0.75f), V(x + 0.17f, 0.5f, 0.75f), 0.01f, 3, false);
                s.Use(OutdoorSurface.Rubber, 2, g).RBox(V(x, 0.48f, 0.75f), V(0.42f, 0.045f, 0.18f), 0.018f);
            }
            // Slide tower with a ladder, a pitched roof and a chute towards -Z.
            s.Use(OutdoorSurface.PaintedMetal, 0);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    s.Rod(V(1.35f + sx * 0.36f, 0f, 0.7f + sz * 0.36f), V(1.35f + sx * 0.36f, 1.95f, 0.7f + sz * 0.36f), 0.04f, 6);
            s.Use(OutdoorSurface.Plastic, 3).RBox(V(1.35f, 1.03f, 0.7f), V(0.82f, 0.07f, 0.82f), 0.02f);
            var roof = s.Use(OutdoorSurface.Plastic, 1).Xf();
            Vector3 apex = V(1.35f, 2.4f, 0.7f), r0 = V(0.85f, 1.93f, 0.2f), r1 = V(0.85f, 1.93f, 1.2f), r2 = V(1.85f, 1.93f, 1.2f), r3 = V(1.85f, 1.93f, 0.2f);
            roof.FlatTri(apex, r3, r0); roof.FlatTri(apex, r0, r1); roof.FlatTri(apex, r1, r2); roof.FlatTri(apex, r2, r3);
            roof.FlatQuad(r0, r3, r2, r1);
            s.Use(OutdoorSurface.Metal, 4);
            s.Rod(V(1.13f, 0f, 1.5f), V(1.13f, 1.05f, 1.1f), 0.022f, 5);
            s.Rod(V(1.57f, 0f, 1.5f), V(1.57f, 1.05f, 1.1f), 0.022f, 5);
            for (int i = 1; i <= 4; i++) s.Rod(V(1.13f, i * 0.21f, 1.5f - i * 0.08f), V(1.57f, i * 0.21f, 1.5f - i * 0.08f), 0.016f, 4);
            s.Use(OutdoorSurface.Plastic, 2);
            Vector3 chuteTop = V(1.35f, 1.04f, 0.3f), chuteEnd = V(1.35f, 0.2f, -1.25f), chuteDir = (chuteEnd - chuteTop).normalized;
            var chuteRot = Quaternion.LookRotation(chuteDir, Vector3.up);
            float chuteLen = (chuteEnd - chuteTop).magnitude;
            s.RBox((chuteTop + chuteEnd) * 0.5f, V(0.56f, 0.04f, chuteLen), 0.015f, chuteRot);
            s.RBox(V(1.35f, 0.17f, -1.48f), V(0.56f, 0.04f, 0.5f), 0.015f);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 off = V(side * 0.29f, 0.08f, 0f);
                s.Rod(chuteTop + off, chuteEnd + off, 0.03f, 5);
                s.Rod(chuteEnd + off, V(1.35f + side * 0.29f, 0.23f, -1.72f), 0.03f, 5);
            }
            // Seesaw.
            s.Use(OutdoorSurface.Metal, 4);
            s.Rod(V(0.2f, 0f, -0.5f), V(0.2f, 0.42f, -0.35f), 0.03f, 5);
            s.Rod(V(0.2f, 0f, -0.2f), V(0.2f, 0.42f, -0.35f), 0.03f, 5);
            var plank = Quaternion.Euler(0f, 0f, 11f);
            s.Use(OutdoorSurface.Wood, 1).RBox(V(0.2f, 0.45f, -0.35f), V(1.7f, 0.045f, 0.2f), 0.015f, plank);
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 seat = V(0.2f, 0.45f, -0.35f) + plank * V(side * 0.72f, 0.03f, 0f);
                s.Use(OutdoorSurface.Plastic, 2).RBox(seat, V(0.24f, 0.03f, 0.22f), 0.012f, plank);
                Vector3 grip = V(0.2f, 0.45f, -0.35f) + plank * V(side * 0.5f, 0f, 0f);
                s.Use(OutdoorSurface.Metal, 4).Pipe(0.014f, 4, 2, grip + V(0f, 0f, -0.08f), grip + V(0f, 0.2f, -0.08f), grip + V(0f, 0.2f, 0.08f), grip + V(0f, 0f, 0.08f));
            }
            // Sandbox with a border, a mound and toys.
            Vector3 box = V(-1.15f, 0f, -1.2f);
            s.Use(OutdoorSurface.Wood, 7);
            s.RBox(box + V(0f, 0.08f, -0.55f), V(1.5f, 0.16f, 0.1f), 0.03f);
            s.RBox(box + V(0f, 0.08f, 0.55f), V(1.5f, 0.16f, 0.1f), 0.03f);
            s.RBox(box + V(-0.7f, 0.08f, 0f), V(0.1f, 0.16f, 1.0f), 0.03f);
            s.RBox(box + V(0.7f, 0.08f, 0f), V(0.1f, 0.16f, 1.0f), 0.03f);
            s.Use(OutdoorSurface.Ground, 6).Flat(box + V(0f, 0.11f, 0f), 1.32f, 1.02f);
            s.Use(OutdoorSurface.Stone, 6).Blob(box + V(0.25f, 0.1f, 0.12f), V(0.26f, 0.1f, 0.22f), 2, 0.2f, 401);
            s.Cone(box + V(0.25f, 0.17f, 0.12f), 0.07f, 0.02f, 0.12f, 6);
            s.Use(OutdoorSurface.Plastic, 1).Lathe(box + V(-0.3f, 0.11f, -0.15f), P(0f, 0f, 0.07f, 0f, 0.09f, 0.14f, 0.075f, 0.14f, 0.06f, 0.02f, 0f, 0.02f), 8);
            s.Use(OutdoorSurface.Plastic, 8).Ball(box + V(-0.1f, 0.2f, 0.25f), 0.09f, 2);
            s.Use(OutdoorSurface.Plastic, 0).Rod(box + V(-0.45f, 0.13f, 0.2f), box + V(-0.25f, 0.13f, 0.32f), 0.012f, 4);
            return s.Bake("playground");
        }
    }
}
