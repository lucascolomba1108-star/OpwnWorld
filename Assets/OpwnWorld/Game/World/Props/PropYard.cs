using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// What piles up behind factories, warehouses and workshops: skips, pallets, drums, shipping containers, scrap, old
    /// tyres, rubbish bags, crates, concrete pipes, a forklift and the weeds that grow where nobody sweeps.
    /// Long things lie along X; the forklift's forks point to -Z.
    /// </summary>
    public static partial class PropBuilder
    {
        static readonly Color[] ContainerPaints = { Hex("#B5482F"), Hex("#2F6A8C"), Hex("#3F7A55"), Hex("#C9A227"), Hex("#8A8F96"), Hex("#7A3E2B") };
        static readonly Color[] SkipPaints = { Hex("#3F6B4F"), Hex("#2F5F8A"), Hex("#B5672F") };
        static readonly Color CRust = Hex("#9A5B3C"), CCardboard = Hex("#C4A474"), CBagBlack = Hex("#2F3236"), CConcretePipe = Hex("#B9B6AE");

        static Color Darker(Color c) => new Color(c.r * 0.78f, c.g * 0.78f, c.b * 0.78f, 1f);

        static bool BuildYard(Transform root, string type, float x, float z)
        {
            float h = H(x, z, 1), h2 = H(x, z, 2);
            switch (type)
            {
                case "dumpster":
                    DumpsterModel(h2 < 0.5f ? 0 : 1).Spawn(root, new[] { Pick(SkipPaints, h), Hex("#2B2F33"), CMetal, CRubber, CBagBlack, CCardboard });
                    return true;
                case "pallet_stack":
                    PalletModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { Woods[0], Woods[1], CCardboard, Hex("#BFD9E6") }, 1f, (h2 - 0.5f) * 30f);
                    return true;
                case "barrels":
                    BarrelsModel().Spawn(root, new[] { Hex("#2F6A8C"), CRust, Hex("#2B2F33"), Hex("#C9A227") }, 1f, h * 360f);
                    return true;
                case "container":
                    ContainerModel().Spawn(root, new[] { Pick(ContainerPaints, h), Darker(Pick(ContainerPaints, h)), CMetalDark });
                    return true;
                case "scrap_pile":
                    ScrapModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { CRust, CMetal, CMetalDark, CRubber, Hex("#D8D5CC") }, 0.9f + h2 * 0.3f, h * 360f);
                    return true;
                case "tyre_stack":
                    TyresModel().Spawn(root, new[] { CRubber, Hex("#3A3D41") }, 1f, h * 360f);
                    return true;
                case "trash_bags":
                    TrashBagsModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { CBagBlack, Hex("#44484D"), CCardboard, Hex("#E3E1DA") }, 0.9f + h2 * 0.25f, h * 360f);
                    return true;
                case "site_crane":
                    SiteCrane().Spawn(root,new[]{Hex("#E8A437"),CMetalDark,Hex("#71909A")});
                    return true;
                case "crate_stack":
                    CratesModel().Spawn(root, new[] { Woods[2], Woods[1], CMetalDark }, 1f, (h - 0.5f) * 40f);
                    return true;
                case "pipe_stack":
                    PipesModel().Spawn(root, new[] { CConcretePipe, Hex("#55585C"), Woods[1] });
                    return true;
                case "forklift":
                    ForkliftModel().Spawn(root, new[] { Hex("#E2A21F"), Hex("#3A3D41"), CRubber, CMetal, Hex("#1F2226"), Hex("#F2E3A0") });
                    return true;
                case "weeds":
                    WeedsModel(h < 0.5f ? 0 : 1).Spawn(root, new[] { Hex("#8FA863"), Hex("#6E8B4E"), Hex("#C2B272") }, 0.8f + h2 * 0.6f, h * 360f, h * 6f);
                    return true;
            }
            return false;
        }

        static bool YardBounds(string type, ref Vector3 center, ref Vector3 size)
        {
            switch (type)
            {
                case "dumpster": center = new Vector3(0f, 0.7f, 0f); size = new Vector3(1.9f, 1.4f, 1.1f); return true;
                case "pallet_stack": center = new Vector3(0f, 0.6f, 0f); size = new Vector3(1.3f, 1.2f, 1.1f); return true;
                case "barrels": center = new Vector3(0f, 0.45f, 0f); size = new Vector3(1.6f, 0.9f, 1.4f); return true;
                case "container": center = new Vector3(0f, 1.3f, 0f); size = new Vector3(6.1f, 2.6f, 2.45f); return true;
                case "scrap_pile": center = new Vector3(0f, 0.5f, 0f); size = new Vector3(2.8f, 1.0f, 2.6f); return true;
                case "tyre_stack": center = new Vector3(0f, 0.45f, 0f); size = new Vector3(1.6f, 0.9f, 1.4f); return true;
                case "trash_bags": center = new Vector3(0f, 0.3f, 0f); size = new Vector3(1.6f, 0.6f, 1.4f); return true;
                case "site_crane": center=V(2.25f,11.5f,0);size=V(9.5f,23,1.8f);return true;
                case "crate_stack": center = new Vector3(0f, 0.8f, 0f); size = new Vector3(2.1f, 1.6f, 1.2f); return true;
                case "pipe_stack": center = new Vector3(0f, 0.6f, 0f); size = new Vector3(2.4f, 1.2f, 2.5f); return true;
                case "forklift": center = new Vector3(0f, 1.0f, 0f); size = new Vector3(1.3f, 2.1f, 2.8f); return true;
                case "weeds": center = new Vector3(0f, 0.25f, 0f); size = new Vector3(1.0f, 0.5f, 1.0f); return true;
            }
            return false;
        }

        /// <summary>Steel skip on castors, lids closed (0) or one lid open and bags showing (1). Palette: 0 paint, 1 lid, 2 steel, 3 rubber, 4 bag, 5 cardboard.</summary>
        static OutdoorModel DumpsterModel(int variant)
        {
            string key = "dumpster_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(SkipPaints[0], Hex("#2B2F33"), CMetal, CRubber, CBagBlack, CCardboard);
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.Box(V(0f, 0.68f, 0f), V(1.8f, 0.9f, 1.0f));
            s.Box(V(0f, 1.16f, 0.2f), V(1.8f, 0.08f, 0.6f));                                   // the raised back of the rim
            for (int i = -2; i <= 2; i++)
            {
                s.Box(V(i * 0.4f, 0.68f, -0.51f), V(0.06f, 0.8f, 0.03f));
                s.Box(V(i * 0.4f, 0.68f, 0.51f), V(0.06f, 0.8f, 0.03f));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                s.Box(V(side * 0.93f, 0.78f, 0f), V(0.08f, 0.16f, 0.7f));                      // pockets for the truck's arms
                s.Box(V(side * 0.91f, 0.5f, 0f), V(0.03f, 0.5f, 0.06f));
            }
            s.Use(OutdoorSurface.Metal, 2).Box(V(0f, 1.13f, 0f), V(1.84f, 0.05f, 1.04f));
            s.Use(OutdoorSurface.Plastic, 1);
            if (variant == 0)
            {
                s.Box(V(-0.455f, 1.2f, -0.02f), V(0.88f, 0.05f, 1.0f), Quaternion.Euler(-6f, 0f, 0f));
                s.Box(V(0.455f, 1.2f, -0.02f), V(0.88f, 0.05f, 1.0f), Quaternion.Euler(-6f, 0f, 0f));
            }
            else
            {
                s.Box(V(-0.455f, 1.2f, -0.02f), V(0.88f, 0.05f, 1.0f), Quaternion.Euler(-6f, 0f, 0f));
                s.Box(V(0.455f, 1.62f, 0.52f), V(0.88f, 0.05f, 1.0f), Quaternion.Euler(-78f, 0f, 0f));   // thrown back
                s.Use(OutdoorSurface.Plastic, 4).Blob(V(0.4f, 1.16f, -0.1f), V(0.32f, 0.22f, 0.3f), 1, 0.3f, 1203);
                s.Blob(V(0.62f, 1.2f, 0.2f), V(0.22f, 0.2f, 0.22f), 1, 0.3f, 1205);
                s.Use(OutdoorSurface.Wood, 5).Box(V(0.2f, 1.22f, 0.22f), V(0.4f, 0.3f, 0.05f), Quaternion.Euler(20f, 30f, 12f));
            }
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    s.Use(OutdoorSurface.Metal, 2).Box(V(sx * 0.72f, 0.19f, sz * 0.38f), V(0.07f, 0.1f, 0.07f));
                    s.Use(OutdoorSurface.Rubber, 3).Drum(V(sx * 0.72f, 0.08f, sz * 0.38f), Vector3.right, 0.08f, 0.06f, 8);
                }
            return s.Bake(key);
        }

        static void Pallet(OutdoorSculpt s, float y, float yaw, int tint)
        {
            s.Push(V(0f, y, 0f), yaw);
            s.Use(OutdoorSurface.Wood, tint);
            for (int i = -1; i <= 1; i++) s.Box(V(i * 0.52f, 0.07f, 0f), V(0.1f, 0.09f, 1.0f));
            for (int i = -2; i <= 2; i++) s.Box(V(0f, 0.127f, i * 0.225f), V(1.2f, 0.022f, 0.13f));
            for (int i = -1; i <= 1; i++) s.Box(V(0f, 0.012f, i * 0.44f), V(1.2f, 0.022f, 0.1f));
            s.Pop();
        }

        /// <summary>Five empty pallets, a little askew (0), or one pallet of wrapped boxes (1). Palette: 0 wood, 1 darker wood, 2 cardboard, 3 wrap.</summary>
        static OutdoorModel PalletModel(int variant)
        {
            string key = "pallet_stack_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[0], Woods[1], CCardboard, Hex("#BFD9E6"));
            if (variant == 0)
            {
                var rng = new Rng(1221);
                for (int i = 0; i < 5; i++) Pallet(s, i * 0.14f, rng.Range(-7f, 7f), i % 2);
                s.Push(V(0.72f, 0.5f, 0f), Quaternion.Euler(0f, 0f, 72f), Vector3.one);
                Pallet(s, 0f, 0f, 1);                                                          // one leaning on the pile
                s.Pop();
            }
            else
            {
                Pallet(s, 0f, 0f, 0);
                s.Use(OutdoorSurface.Wood, 2);
                for (int layer = 0; layer < 2; layer++)
                    for (int ix = -1; ix <= 1; ix += 2)
                        for (int iz = -1; iz <= 1; iz += 2)
                            s.Box(V(ix * 0.29f, 0.36f + layer * 0.44f, iz * 0.24f), V(0.56f, 0.42f, 0.46f));
                s.Box(V(-0.1f, 1.2f, 0.05f), V(0.56f, 0.3f, 0.46f), Quaternion.Euler(0f, 18f, 0f));
                s.Use(OutdoorSurface.Glass, 3);
                s.Box(V(0f, 0.58f, 0f), V(1.18f, 0.5f, 0.98f));                                // the stretch wrap
            }
            return s.Bake(key);
        }

        static void Barrel(OutdoorSculpt s, Vector3 at, Quaternion rot, int tint)
        {
            s.Push(at, rot, Vector3.one);
            s.Use(OutdoorSurface.PaintedMetal, tint).Cyl(Vector3.zero, 0.29f, 0.88f, 14);
            s.Use(OutdoorSurface.Metal, 2);
            foreach (float y in new[] { 0.02f, 0.3f, 0.58f, 0.86f }) s.Torus(V(0f, y, 0f), Quaternion.identity, 0.29f, 0.018f, 14, 4, 1f);
            s.Cyl(V(0.14f, 0.88f, 0.08f), 0.035f, 0.02f, 6);
            s.Pop();
        }

        /// <summary>Three oil drums standing and one on its side. Palette: 0 blue, 1 rust, 2 rims, 3 yellow.</summary>
        static OutdoorModel BarrelsModel()
        {
            if (OutdoorModel.TryGet("barrels", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#2F6A8C"), CRust, Hex("#2B2F33"), Hex("#C9A227"));
            Barrel(s, V(-0.32f, 0f, -0.2f), Quaternion.identity, 0);
            Barrel(s, V(0.3f, 0f, -0.28f), Quaternion.identity, 1);
            Barrel(s, V(0.02f, 0f, 0.32f), Quaternion.identity, 3);
            Barrel(s, V(0.95f, 0.29f, 0.5f), Quaternion.Euler(90f, 25f, 0f), 0);
            return s.Bake("barrels");
        }

        /// <summary>Twenty-foot shipping container along X, doors on the +X end. Palette: 0 paint, 1 darker paint, 2 dark steel.</summary>
        static OutdoorModel ContainerModel()
        {
            if (OutdoorModel.TryGet("container", out var model)) return model;
            var s = new OutdoorSculpt().Palette(ContainerPaints[0], Darker(ContainerPaints[0]), CMetalDark);
            const float L = 6.06f, W = 2.44f, Ht = 2.59f;
            s.Use(OutdoorSurface.PaintedMetal, 0).Box(V(0f, Ht * 0.5f + 0.02f, 0f), V(L - 0.08f, Ht - 0.1f, W - 0.1f));
            // corrugation on the long sides and on the closed end
            for (int i = 0; i < 26; i++)
            {
                float x = -L * 0.5f + 0.28f + i * 0.22f;
                s.Box(V(x, Ht * 0.5f + 0.02f, -W * 0.5f + 0.03f), V(0.11f, Ht - 0.34f, 0.05f));
                s.Box(V(x, Ht * 0.5f + 0.02f, W * 0.5f - 0.03f), V(0.11f, Ht - 0.34f, 0.05f));
            }
            for (int i = 0; i < 9; i++) s.Box(V(-L * 0.5f + 0.03f, Ht * 0.5f + 0.02f, -W * 0.5f + 0.34f + i * 0.22f), V(0.05f, Ht - 0.34f, 0.11f));
            for (int i = 0; i < 13; i++) s.Box(V(-L * 0.5f + 0.4f + i * 0.44f, Ht - 0.02f, 0f), V(0.2f, 0.03f, W - 0.3f));
            // frame
            s.Use(OutdoorSurface.PaintedMetal, 1);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    s.Box(V(sx * (L * 0.5f - 0.08f), Ht * 0.5f, sz * (W * 0.5f - 0.08f)), V(0.16f, Ht, 0.16f));
            for (int sz = -1; sz <= 1; sz += 2)
            {
                s.Box(V(0f, 0.08f, sz * (W * 0.5f - 0.06f)), V(L, 0.16f, 0.12f));
                s.Box(V(0f, Ht - 0.06f, sz * (W * 0.5f - 0.06f)), V(L, 0.12f, 0.12f));
            }
            for (int sx = -1; sx <= 1; sx += 2)
            {
                s.Box(V(sx * (L * 0.5f - 0.06f), 0.08f, 0f), V(0.12f, 0.16f, W));
                s.Box(V(sx * (L * 0.5f - 0.06f), Ht - 0.06f, 0f), V(0.12f, 0.12f, W));
            }
            // doors
            s.Box(V(L * 0.5f - 0.02f, Ht * 0.5f + 0.02f, -0.57f), V(0.05f, Ht - 0.36f, 1.1f));
            s.Box(V(L * 0.5f - 0.02f, Ht * 0.5f + 0.02f, 0.57f), V(0.05f, Ht - 0.36f, 1.1f));
            s.Use(OutdoorSurface.Metal, 2);
            foreach (float dz in new[] { -0.82f, -0.3f, 0.3f, 0.82f })
            {
                s.Rod(V(L * 0.5f + 0.03f, 0.2f, dz), V(L * 0.5f + 0.03f, Ht - 0.14f, dz), 0.022f, 5);
                s.Box(V(L * 0.5f + 0.04f, 1.1f, dz + (dz < 0 ? 0.08f : -0.08f)), V(0.03f, 0.05f, 0.2f));
            }
            return s.Bake("container");
        }

        /// <summary>Heap of scrap: sheet metal, pipes, an old tyre and a dead appliance. Palette: 0 rust, 1 steel, 2 dark steel, 3 rubber, 4 enamel.</summary>
        static OutdoorModel ScrapModel(int variant)
        {
            string key = "scrap_pile_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CRust, CMetal, CMetalDark, CRubber, Hex("#D8D5CC"));
            var rng = new Rng(1251 + variant * 7);
            // No smooth mound underneath: a heap of scrap is all edges. A few dark lumps only fill the gaps.
            s.Use(OutdoorSurface.Metal, 2).Blob(V(0.1f, 0.1f, 0f), V(0.75f, 0.34f, 0.65f), 1, 0.45f, 1253 + variant, 0.4f);
            s.Use(OutdoorSurface.Metal, 0).Blob(V(-0.5f, 0.08f, -0.35f), V(0.5f, 0.24f, 0.45f), 1, 0.45f, 1255 + variant, 0.4f);
            s.Blob(V(0.55f, 0.08f, 0.4f), V(0.45f, 0.22f, 0.5f), 1, 0.45f, 1257 + variant, 0.4f);
            for (int i = 0; i < 22; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f), r = rng.Range(0.1f, 1.15f);
                Vector3 at = V(Mathf.Cos(a) * r, 0.12f + (1.2f - r) * 0.42f, Mathf.Sin(a) * r);
                s.Use(OutdoorSurface.Metal, i % 3).Box(at, V(rng.Range(0.35f, 0.9f), rng.Range(0.03f, 0.14f), rng.Range(0.25f, 0.7f)), Quaternion.Euler(rng.Range(-40f, 40f), rng.Range(0f, 360f), rng.Range(-40f, 40f)));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = rng.Range(0f, Mathf.PI * 2f);
                Vector3 from = V(Mathf.Cos(a) * 0.3f, rng.Range(0.3f, 0.6f), Mathf.Sin(a) * 0.3f);
                Vector3 to = from + V(Mathf.Cos(a + 1.3f) * rng.Range(0.8f, 1.3f), rng.Range(-0.2f, 0.5f), Mathf.Sin(a + 1.3f) * rng.Range(0.8f, 1.3f));
                s.Use(OutdoorSurface.Metal, i % 2 == 0 ? 1 : 0).Rod(from, to, rng.Range(0.025f, 0.05f), 6);
            }
            s.Use(OutdoorSurface.Rubber, 3).Torus(V(0.75f, 0.22f, 0.55f), Quaternion.Euler(70f, 30f, 0f), 0.25f, 0.1f, 12, 6, 1f);
            s.Use(OutdoorSurface.PaintedMetal, 4).RBox(V(-0.55f, 0.48f, 0.4f), V(0.6f, 0.75f, 0.55f), 0.04f, Quaternion.Euler(18f, 40f, -24f));
            s.Use(OutdoorSurface.Metal, 2).Box(V(-0.47f, 0.62f, 0.12f), V(0.3f, 0.3f, 0.02f), Quaternion.Euler(18f, 40f, -24f));
            if (variant == 1)
            {
                s.Use(OutdoorSurface.Metal, 1).Drum(V(0.3f, 0.75f, -0.3f), V(0.6f, 0.3f, 0.7f).normalized, 0.24f, 0.7f, 10);
                s.Use(OutdoorSurface.Rubber, 3).Torus(V(-0.9f, 0.1f, -0.7f), Quaternion.identity, 0.25f, 0.1f, 12, 6, 1f);
            }
            return s.Bake(key);
        }

        /// <summary>Old tyres: a stack of four, one leaning on it and one lying by. Palette: 0 rubber, 1 worn rubber.</summary>
        static OutdoorModel TyresModel()
        {
            string key=detailNow>0?"tyre_stack_lite":"tyre_stack";
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CRubber, Hex("#3A3D41"));
            var rng = new Rng(1271);
            for (int i = 0; i < 4; i++)
            {
                var p=V(rng.Range(-.03f,.03f),.1f+i*.2f,rng.Range(-.03f,.03f));
                s.Use(OutdoorSurface.Rubber,i%2).Torus(p,Quaternion.identity,.24f,.105f,detailNow>0?14:24,6);
                for(int j=0;j<24;j+=detailNow>0?2:1)
                {
                    float a=j*Mathf.PI/12;
                    s.Use(OutdoorSurface.Rubber,1-i%2).Box(p+V(.341f*Mathf.Sin(a),0,.341f*Mathf.Cos(a)),V(.046f,.103f,.017f),Quaternion.Euler(0,j*15,17));
                }
            }
            s.Use(OutdoorSurface.Rubber, 1).Torus(V(0.52f, 0.31f, 0.05f), Quaternion.Euler(0f, 0f, 68f), 0.24f, 0.105f, 14, 6, 1f);
            s.Use(OutdoorSurface.Rubber, 0).Torus(V(-0.1f, 0.1f, 0.62f), Quaternion.identity, 0.24f, 0.105f, 14, 6, 1f);
            return s.Bake(key);
        }

        /// <summary>Rubbish bags tied at the neck and a squashed box. Palette: 0 black bag, 1 grey bag, 2 cardboard, 3 white bag.</summary>
        static OutdoorModel TrashBagsModel(int variant)
        {
            string key = "trash_bags_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(CBagBlack, Hex("#44484D"), CCardboard, Hex("#E3E1DA"));
            var rng = new Rng(1281 + variant * 5);
            int n = variant == 0 ? 4 : 6;
            for (int i = 0; i < n; i++)
            {
                float a = i * 2.39996f, r = 0.16f + 0.42f * Mathf.Sqrt((i + 0.5f) / n), rad = rng.Range(0.2f, 0.3f);
                Vector3 at = V(Mathf.Cos(a) * r, rad * 0.72f, Mathf.Sin(a) * r);
                s.Use(OutdoorSurface.Plastic, i == 2 ? 3 : i % 2).Blob(at, V(rad, rad * 0.9f, rad), 2, 0.28f, 1283 + i, 0.3f);
                var knot=at+V(.04f,rad*.94f,0);
                s.Cone(knot,.044f,.086f,.077f,7);
                for(int j=0;j<7;j++)
                {
                    float t=j*Mathf.PI*2/7;
                    var dir=V(Mathf.Cos(t),0,Mathf.Sin(t));
                    s.Rod(knot,at+dir*rad*.87f+Vector3.up*rad*.42f,.032f,.014f,4);
                }
                s.Use(OutdoorSurface.Rubber,0).Torus(knot,Quaternion.identity,.052f,.01f,9,4);
            }
            s.Use(OutdoorSurface.Wood, 2).Box(V(0.5f, 0.05f, -0.45f), V(0.6f, 0.06f, 0.45f), Quaternion.Euler(4f, 25f, 0f));
            if (variant == 1) s.Box(V(-0.55f, 0.2f, 0.4f), V(0.4f, 0.36f, 0.34f), Quaternion.Euler(0f, 40f, 8f));
            return s.Bake(key);
        }

        static void Crate(OutdoorSculpt s, Vector3 at, float yaw, float size)
        {
            s.Push(at, yaw);
            float hs = size * 0.5f, b = 0.06f;
            s.Use(OutdoorSurface.Wood, 0).Box(V(0f, hs, 0f), V(size - 0.04f, size - 0.04f, size - 0.04f));
            s.Use(OutdoorSurface.Wood, 1);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    s.Box(V(sx * (hs - b * 0.5f), hs, sz * (hs - b * 0.5f)), V(b, size, b));
            for (int sy = 0; sy <= 1; sy++)
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    s.Box(V(0f, b * 0.5f + sy * (size - b), sd * (hs - b * 0.5f)), V(size, b, b));
                    s.Box(V(sd * (hs - b * 0.5f), b * 0.5f + sy * (size - b), 0f), V(b, b, size));
                }
            s.Box(V(0f, hs, -hs + 0.01f), V(b, size * 1.3f, 0.02f), Quaternion.Euler(0f, 0f, 45f));
            s.Box(V(0f, hs, hs - 0.01f), V(b, size * 1.3f, 0.02f), Quaternion.Euler(0f, 0f, -45f));
            s.Pop();
        }

        /// <summary>Three wooden crates, two on the ground and one on top. Palette: 0 boards, 1 battens, 2 steel.</summary>
        static OutdoorModel CratesModel()
        {
            if (OutdoorModel.TryGet("crate_stack", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Woods[2], Woods[1], CMetalDark);
            Crate(s, V(-0.5f, 0f, 0f), 4f, 0.9f);
            Crate(s, V(0.52f, 0f, 0.05f), -6f, 0.95f);
            Crate(s, V(-0.05f, 0.92f, 0f), 22f, 0.72f);
            return s.Bake("crate_stack");
        }

        static OutdoorModel SiteCrane()
        {
            if(OutdoorModel.TryGet("site_crane",out var model)) return model;
            var s=new OutdoorSculpt().Palette(Hex("#E8A437"),CMetalDark,Hex("#71909A"));
            var m=s.Use(OutdoorSurface.Metal,0);
            for(int a=-1;a<=1;a+=2)
            {
                for(int b=-1;b<=1;b+=2) m.Box(V(a*.35f,11,b*.35f),V(.09f,22,.09f));
                for(int j=0;j<22;j++)
                {
                    float side=(j%2==0?1:-1)*.35f;
                    m.Rod(V(side,j,a*.35f),V(-side,j+1,a*.35f),.045f,5);
                    m.Rod(V(a*.35f,j,side),V(a*.35f,j+1,-side),.045f,5);
                }
                m.Box(V(2.25f,22,a*.31f),V(9.5f,.11f,.11f));
                for(int j=-2;j<7;j++)
                {
                    var apex=V(j+.5f,22.66f,0);
                    m.Rod(V(j,22,a*.31f),apex,.05f,5);
                    m.Rod(apex,V(j+1,22,a*.31f),.05f,5);
                }
            }
            m.Box(V(2.25f,22.66f,0),V(9.5f,.11f,.11f));
            m.Box(V(5.7f,20.4f,0),V(.33f,.37f,.38f));
            s.Use(OutdoorSurface.Metal,1).Box(V(-1.8f,21.6f,0),V(1,.8f,1));
            s.Use(OutdoorSurface.Metal,1).Rod(V(5.7f,22,0),V(5.7f,20.4f,0),.026f,5);
            s.Use(OutdoorSurface.Metal,2).Box(V(.83f,21.35f,0),V(1,1.15f,1));
            return s.Bake("site_crane");
        }

        /// <summary>Concrete drain pipes stacked three, two, one, lying along Z on timber chocks. Palette: 0 concrete, 1 inside, 2 timber.</summary>
        static OutdoorModel PipesModel()
        {
            if (OutdoorModel.TryGet("pipe_stack", out var model)) return model;
            var s = new OutdoorSculpt().Palette(CConcretePipe, Hex("#55585C"), Woods[1]);
            const float R = 0.36f, L = 2.4f;
            s.Use(OutdoorSurface.Wood, 2);
            foreach (float z in new[] { -0.8f, 0.8f }) s.Box(V(0f, 0.04f, z), V(2.4f, 0.08f, 0.14f));
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 3 - row; i++)
                {
                    Vector3 c = V((i - (2 - row) * 0.5f) * R * 2.02f, 0.08f + R + row * R * 1.74f, 0f);
                    s.Use(OutdoorSurface.Stone, 0).Drum(c, Vector3.forward, R, L, 16);
                    s.Use(OutdoorSurface.Stone, 1).Drum(c, Vector3.forward, R * 0.8f, L + 0.012f, 14);
                }
            return s.Bake("pipe_stack");
        }

        /// <summary>
        /// Counterbalance forklift, forks towards -Z. Palette: 0 body, 1 dark parts, 2 tyres, 3 steel, 4 seat, 5 lamp.
        /// </summary>
        static OutdoorModel ForkliftModel()
        {
            if (OutdoorModel.TryGet("forklift", out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#E2A21F"), Hex("#3A3D41"), CRubber, CMetal, Hex("#1F2226"), Hex("#F2E3A0"));
            s.Use(OutdoorSurface.PaintedMetal, 0);
            s.RBox(V(0f, 0.62f, 0.25f), V(1.05f, 0.62f, 1.7f), 0.08f, 2);
            s.RBox(V(0f, 0.72f, 1.0f), V(1.05f, 0.8f, 0.5f), 0.14f, 2);                         // counterweight
            s.Use(OutdoorSurface.PaintedMetal, 1);
            s.Box(V(0f, 0.36f, 0.25f), V(0.9f, 0.14f, 1.6f));
            // overhead guard
            foreach (float px in new[] { -0.46f, 0.46f })
            {
                s.Rod(V(px, 0.9f, -0.5f), V(px, 2.0f, -0.42f), 0.035f, 6);
                s.Rod(V(px, 0.9f, 0.85f), V(px, 2.0f, 0.6f), 0.035f, 6);
                s.Rod(V(px, 2.0f, -0.42f), V(px, 2.0f, 0.6f), 0.035f, 6);
            }
            for (int i = 0; i < 5; i++) s.Rod(V(-0.46f, 2.0f, -0.4f + i * 0.25f), V(0.46f, 2.0f, -0.4f + i * 0.25f), 0.018f, 4);
            // seat, wheel and lamp
            s.Use(OutdoorSurface.Fabric, 4);
            s.RBox(V(0f, 1.0f, 0.42f), V(0.5f, 0.12f, 0.5f), 0.04f);
            s.RBox(V(0f, 1.28f, 0.66f), V(0.5f, 0.5f, 0.1f), 0.04f, Quaternion.Euler(-10f, 0f, 0f));
            s.Rod(V(0f, 0.9f, -0.3f), V(0f, 1.28f, -0.12f), 0.02f, 5);
            s.Torus(V(0f, 1.3f, -0.11f), Quaternion.Euler(-62f, 0f, 0f), 0.15f, 0.018f, 10, 4, 1f);
            s.Use(OutdoorSurface.Lamp, 5).Ball(V(0.46f, 2.08f, -0.42f), 0.06f, 1);
            // mast, carriage and forks
            s.Use(OutdoorSurface.Metal, 3);
            foreach (float px in new[] { -0.3f, 0.3f }) s.Box(V(px, 1.15f, -0.72f), V(0.09f, 2.1f, 0.12f));
            foreach (float y in new[] { 0.25f, 1.2f, 2.16f }) s.Box(V(0f, y, -0.72f), V(0.7f, 0.08f, 0.1f));
            s.Box(V(0f, 0.55f, -0.82f), V(0.9f, 0.5f, 0.06f));
            foreach (float px in new[] { -0.26f, 0.26f })
            {
                s.Box(V(px, 0.45f, -0.87f), V(0.1f, 0.6f, 0.05f));
                s.Box(V(px, 0.14f, -1.4f), V(0.1f, 0.04f, 1.1f));
            }
            s.Use(OutdoorSurface.Rubber, 2);
            foreach (float px in new[] { -0.52f, 0.52f })
            {
                s.Drum(V(px, 0.3f, -0.38f), Vector3.right, 0.3f, 0.22f, 14);
                s.Drum(V(px, 0.24f, 0.9f), Vector3.right, 0.24f, 0.2f, 12);
            }
            for(int j=-3;j<=3;j++) s.Use(OutdoorSurface.Metal,1).Box(V(j*.096f,.753f,1.253f),V(.047f,.327f,.022f));
            for(int side=-1;side<=1;side+=2)
            {
                s.Use(OutdoorSurface.Lamp,5).RBox(V(side*.391f,.923f,1.254f),V(.127f,.077f,.04f),.016f);
                s.Use(OutdoorSurface.Metal,3).Cyl(V(side*.24f,.43f,-.693f),.056f,1.225f,8);
                s.Use(OutdoorSurface.Rubber,2).Pipe(.023f,5,3,V(side*.28f,.37f,-.69f),V(side*.28f,1.91f,-.712f),V(side*.396f,1.89f,-.712f),V(side*.4f,.23f,-.69f));
                s.Use(OutdoorSurface.Metal,1).Rod(V(side*.54f,.502f,.527f),V(side*.54f,.502f,-.096f),.035f,6);
            }
            return s.Bake("forklift");
        }

        /// <summary>Tall weeds and dry grass that take over waste ground. Palette: 0 green, 1 olive, 2 straw.</summary>
        static OutdoorModel WeedsModel(int variant)
        {
            string key = "weeds_v" + variant;
            if (OutdoorModel.TryGet(key, out var model)) return model;
            var s = new OutdoorSculpt().Palette(Hex("#8FA863"), Hex("#6E8B4E"), Hex("#C2B272"));
            const int g = 0;                                   // still: there are hundreds of them, and still ones are merged
            var rng = new Rng(1301 + variant * 3);
            for (int i = 0; i < 8; i++)
            {
                Vector3 at = V(rng.Range(-0.42f, 0.42f), 0f, rng.Range(-0.42f, 0.42f));
                s.Use(OutdoorSurface.Foliage, i % 3, g);
                Tuft(s, at, rng.Range(0.25f, 0.6f), 5, ref rng);
            }
            if (variant == 1)
                Tuft(s.Use(OutdoorSurface.Foliage,1),V(.1f,0,-.05f),.46f,9,ref rng);
            return s.Bake(key);
        }
    }
}
