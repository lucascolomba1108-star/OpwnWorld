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
                    BuildVehicle(root, h2>.89f ? Motorcycle : h2>.79f ? Luxury : Mathf.Min(3,(int)(h2*5)), h, detail);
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
            s.Use(OutdoorSurface.Foliage, tint, group).Blob(center, radii, rot, frequency, 0.18f, seed);
            if (leaves > 0) Leaves(s, tint == 2 ? 1 : 2, tint == 0 ? 1 : 0, group, center, radii, rot, 0.18f, seed, leaves, leafSize, -0.1f, 1f);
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

        /// <summary>Compact car pointing towards +Z. Palette: 0 paint, 1 glass, 2 tyres, 3 hubcaps, 4 bumpers and trim, 5 headlights, 6 tail lights, 7 plates.</summary>
        // Traffic cycles through the same four shapes that are parked on the street.
        internal static void BuildVehicle(Transform root, int variant, float paint, int detail, bool moving = false)
        {
            var model = variant == Motorcycle ? MotorcycleModel(moving,detail>=2) : CarModel(variant, detail >= 2);
            if(variant == Luxury) paint = paint < .5f ? .96f : .44f;
            model.Spawn(root, new[] { Pick(CarPaints,paint), Hex("#374D5A"), CRubber,
                Hex("#C9CED6"), CMetalDark, Hex("#FFF1D5"), Hex("#BE2431"), CWhite });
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

        static OutdoorModel CarModel(int variant, bool light)
        {
            string key = (light ? "car_low_" : "car_") + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            bool luxury = variant == Luxury, wagon = variant == 1, pickup = variant == 2, coupe = variant == 3;
            float height = wagon || pickup ? 1.44f : coupe ? 1.16f : 1.31f;
            float back = pickup ? -.29f : wagon ? -1.74f : -1.41f;
            float rear = pickup ? -.21f : wagon ? -1.56f : coupe ? -.69f : luxury ? -1.12f : -.92f;
            float front = coupe ? .31f : luxury ? .54f : pickup ? .61f : .47f;
            float nose = pickup ? .98f : 1.08f;
            var s = new OutdoorSculpt().Palette(CarPaints[0], Hex("#374D5A"), CRubber,
                Hex("#C9CED6"), CMetalDark, Hex("#FFF1D5"), Hex("#BE2431"), CWhite);
            // Closed transverse sections keep the hood, shoulder crease and cabin tapered.
            Vector3[] Section(float z,float w,float bottom,float top,float bevel) => new[]{
                V(-w+bevel,bottom,z), V(w-bevel,bottom,z), V(w,bottom+bevel,z),
                V(w,top-bevel,z), V(w-bevel,top,z), V(-w+bevel,top,z),
                V(-w,top-bevel,z), V(-w,bottom+bevel,z) };
            s.Use(OutdoorSurface.PaintedMetal,0);
            OutdoorMeshes.Loft(s.Xf(),new[]{
                Section(-1.935f,.77f,.35f,.75f,.07f),Section(-1.78f,.84f,.31f,.81f,.09f),
                Section(-1.24f,.86f,.3f,.86f,.08f),Section(.7f,.85f,.3f,.84f,.075f),
                Section(1.32f,.86f,.3f,.81f,.09f),Section(1.81f,.81f,.32f,.76f,.08f),
                Section(1.935f,.75f,.36f,.71f,.05f)});
            Vector3[] Pane(float y,float w,float tail,float windshield) => new[]{
                V(-w+.09f,y,tail),V(w-.09f,y,tail),V(w,y,tail+.12f),V(w,y,windshield-.13f),
                V(w-.1f,y,windshield),V(-w+.1f,y,windshield),V(-w,y,windshield-.13f),V(-w,y,tail+.12f)};
            s.Use(OutdoorSurface.Glass,1);
            OutdoorMeshes.Loft(s.Xf(),new[]{Pane(.76f,.79f,back,nose),Pane(.85f,.78f,back+.02f,nose-.04f),
                Pane(height,.665f,rear,front)});
            s.Use(OutdoorSurface.PaintedMetal,0);
            s.RBox(V(0,height,(front+rear)/2),V(1.37f,.096f,front-rear+.06f),.047f,light?1:2);
            if (pickup)
            {
                s.Use(OutdoorSurface.Rubber,2).RBox(V(0,.858f,-1.083f),V(1.41f,.035f,1.36f),.016f);
                s.Use(OutdoorSurface.PaintedMetal,0).Box(V(0,.887f,-1.815f),V(1.55f,.14f,.12f));
                if (!light)
                    for(int i=-4;i<=4;i++) s.Use(OutdoorSurface.Plastic,4).Box(V(i*.14f,.882f,-1.08f),V(.046f,.018f,1.28f));
            }
            for(int side=-1;side<=1;side+=2)
            {
                s.Use(OutdoorSurface.PaintedMetal,0);
                s.Rod(V(side*.745f,.81f,nose-.075f),V(side*.63f,height,front-.04f),.043f,5);
                s.Rod(V(side*.75f,.81f,back+.07f),V(side*.635f,height,rear+.05f),pickup?.065f:.078f,5);
                if(pickup) s.Box(V(side*.754f,.89f,-1.09f),V(.127f,.15f,1.48f));
                if(wagon) s.Rod(V(side*.54f,height+.062f,rear+.09f),V(side*.54f,height+.062f,front-.12f),.036f,5);
                s.Use(OutdoorSurface.Rubber,2);
                if(!pickup) s.Rod(V(side*.79f,.8f,-.13f),V(side*.677f,height,-.18f),.048f,5);
                if(wagon) s.Rod(V(side*.79f,.8f,-.97f),V(side*.677f,height,-1.05f),.034f,4);
                s.Box(V(side*.85f,.35f,0),V(.035f,.09f,1.76f));
                s.Rod(V(side*.75f,.83f,.64f),V(side*.915f,.91f,.65f),.031f,5);
                s.Use(OutdoorSurface.PaintedMetal,0).RBox(V(side*.919f,.926f,.65f),V(.166f,.104f,.126f),.04f);
                if(luxury)
                {
                    s.Use(OutdoorSurface.Metal,3).Rod(V(side*.68f,height,rear),V(side*.68f,height,front),.018f,5);
                    s.Box(V(side*.865f,.427f,0),V(.012f,.028f,1.72f));
                }
                if(light) continue;
                s.Use(OutdoorSurface.Metal,3).Box(V(side*.92f,.93f,.584f),V(.118f,.065f,.012f));
                s.Rod(V(side*.795f,.833f,back+.12f),V(side*.79f,.818f,nose-.14f),.016f,5);
                s.Use(OutdoorSurface.Rubber,2).Box(V(side*.858f,.547f,-.13f),V(.014f,.34f,.015f));
                // Only the upper half of each arch is sheet metal.
                for(int axle=-1;axle<=1;axle+=2)
                {
                    Vector3 Arch(float a) => V(side*.858f,.34f+.37f*Mathf.Sin(a),axle*1.22f+.37f*Mathf.Cos(a));
                    for(int k=0;k<9;k++) s.Rod(Arch(k*Mathf.PI/9),Arch((k+1)*Mathf.PI/9),.026f,4,false);
                }
            }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 c = V(sx * 0.78f, 0.34f, sz * 1.22f);
                    s.Use(OutdoorSurface.Rubber, 2).Torus(c, OutdoorSculpt.Along(Vector3.right), 0.22f, 0.115f, light ? 10 : 16, light ? 4 : 6, 1.15f);
                    s.Use(OutdoorSurface.Rubber, 2).Drum(c - Vector3.right * (sx * 0.06f), Vector3.right, 0.33f, 0.1f, light ? 10 : 14);   // dark arch behind the wheel
                    s.Use(OutdoorSurface.Metal, 3).Drum(c + Vector3.right * (sx * 0.085f), Vector3.right, 0.16f, 0.07f, light ? 8 : 12);
                    if (light) continue;
                    var hub = c + Vector3.right * (sx*.124f);
                    s.Use(OutdoorSurface.Metal,4).Drum(hub,Vector3.right,.133f,.011f,12);
                    s.Use(OutdoorSurface.Metal,3).Drum(hub,Vector3.right,.05f,.042f,8);
                    int spokes = luxury ? 8 : 5;
                    for (int i=0;i<spokes;i++)
                    {
                        float angle = 2*Mathf.PI*i/spokes;
                        var normal = V(0,Mathf.Cos(angle),Mathf.Sin(angle));
                        s.Rod(hub + V(sx*.012f,0,0),hub + normal*.143f,.022f,.012f,4,false);
                    }
                }
            s.Use(OutdoorSurface.Plastic, 4);
            s.RBox(V(0f, 0.4f, 1.9f), V(1.6f, 0.16f, 0.16f), 0.07f);
            s.RBox(V(0f, 0.4f, -1.9f), V(1.6f, 0.16f, 0.16f), 0.07f);
            s.Box(V(0,.602f,1.94f),V(.8f,.19f,.024f));
            if(luxury || pickup)
            {
                s.RBox(V(0,.55f,1.95f),V(.795f,.296f,.05f),.024f);
                s.Use(OutdoorSurface.Metal,3);
                for(int i=-5;i<=5;i++)
                    s.Box(V(i*.068f,.55f,1.977f),V(luxury?.018f:.039f,.252f,.012f));
                if(luxury) s.Box(V(0,.701f,1.977f),V(.786f,.024f,.014f));
            }
            else if(!light)
            {
                s.Use(OutdoorSurface.Metal,3);
                for(int i=-1;i<=1;i++) s.Box(V(0,.6f+i*.056f,1.958f),V(.76f,.015f,.012f));
                s.Box(V(0,.61f,1.97f),V(.099f,.082f,.022f),Quaternion.Euler(0,0,45));
            }
            for (int side = -1; side <= 1 && !light; side += 2)
            {
                s.Box(V(side * 0.858f, 0.71f, 0.25f), V(0.012f, 0.03f, 0.14f));            // door handles
                if(!pickup && !coupe) s.Box(V(side * 0.858f, 0.71f, -0.65f), V(0.012f, 0.03f, 0.14f));
            }
            s.Use(OutdoorSurface.Lamp, 5);
            if(coupe || luxury)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    s.Box(V(side*.578f,.626f,1.94f),V(.318f,.044f,.042f),Quaternion.Euler(0,0,side*7));
                    s.Box(V(side*.694f,.582f,1.94f),V(.038f,.106f,.042f));
                }
            }
            else if (light)
            {
                s.Box(V(-0.58f, 0.62f, 1.91f), V(0.32f, 0.13f, 0.08f));
                s.Box(V(0.58f, 0.62f, 1.91f), V(0.32f, 0.13f, 0.08f));
            }
            else
            {
                s.RBox(V(-0.58f, 0.62f, 1.91f), V(0.32f, 0.13f, 0.08f), 0.035f);
                s.RBox(V(0.58f, 0.62f, 1.91f), V(0.32f, 0.13f, 0.08f), 0.035f);
            }
            s.Use(OutdoorSurface.Plastic, 6);
            if (light)
            {
                s.Box(V(-0.6f, 0.64f, -1.91f), V(0.28f, 0.12f, 0.08f));
                s.Box(V(0.6f, 0.64f, -1.91f), V(0.28f, 0.12f, 0.08f));
            }
            else
            {
                s.RBox(V(-0.6f, 0.64f, -1.91f), V(0.28f, 0.12f, 0.08f), 0.035f);
                s.RBox(V(0.6f, 0.64f, -1.91f), V(0.28f, 0.12f, 0.08f), 0.035f);
            }
            s.Use(OutdoorSurface.Plastic, 7);
            s.Box(V(0f, 0.42f, 1.994f), V(0.4f, 0.11f, 0.012f));
            s.Box(V(0f, 0.42f, -1.985f), V(0.4f, 0.11f, 0.012f));
            if (!light)
            {
                // Recesses under the lamps and an inset rear plate trim.
                s.Use(OutdoorSurface.Rubber,2);
                for (int sign=-1;sign<=1;sign+=2)
                {
                    s.Box(V(sign*.592f,.405f,1.979f),V(.253f,.066f,.012f));
                    s.Box(V(sign*.468f,.414f,-1.979f),V(.11f,.066f,.012f));
                }
                s.Use(OutdoorSurface.Metal,3).Box(V(0,.662f,-1.94f),V(.83f,.026f,.023f));
                if(coupe) s.Use(OutdoorSurface.PaintedMetal,0).RBox(V(0,.807f,-1.78f),V(1.45f,.062f,.145f),.025f);
            }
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
            int g = s.Group(V(0f, 0.42f, 0f), OutdoorMotion.Water, 0.008f);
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
