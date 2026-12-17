using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Dressing of home interiors: tiled floor under the bathroom and kitchen fixtures, rugs by the beds and in the
    /// living corner, curtains, and pictures / clocks / shelves on the two back walls. All of it is visual only: nothing
    /// here has a collider or changes the walkable cells.
    /// </summary>
    public static partial class WorldBuilder
    {
        static readonly Color[] InteriorPaint =
        {
            MaterialCache.Hex("#F3EDE2"), MaterialCache.Hex("#E4ECE4"), MaterialCache.Hex("#E3EAF0"), MaterialCache.Hex("#F1E3DC"),
            MaterialCache.Hex("#EFE8D2"), MaterialCache.Hex("#E7E2EC"), MaterialCache.Hex("#DDE7E1"), MaterialCache.Hex("#F4EFEA"),
        };
        static readonly Color[] RugColors =
        {
            MaterialCache.Hex("#A8554B"), MaterialCache.Hex("#3F6E8C"), MaterialCache.Hex("#6F8F6A"), MaterialCache.Hex("#C9A15A"),
            MaterialCache.Hex("#7C6A9C"), MaterialCache.Hex("#B7785A"), MaterialCache.Hex("#4F8A86"), MaterialCache.Hex("#8C8C92"),
        };
        static readonly Color[] CurtainColors =
        {
            MaterialCache.Hex("#E9DFC9"), MaterialCache.Hex("#C9D8E2"), MaterialCache.Hex("#D9C2B4"), MaterialCache.Hex("#C7D6BE"),
            MaterialCache.Hex("#E3C9CF"), MaterialCache.Hex("#D8D2E6"), MaterialCache.Hex("#F0E6B8"),
        };
        static readonly Color[] ArtColors =
        {
            MaterialCache.Hex("#E2725B"), MaterialCache.Hex("#F2C14E"), MaterialCache.Hex("#5B8FB9"), MaterialCache.Hex("#6BA368"),
            MaterialCache.Hex("#B56576"), MaterialCache.Hex("#355070"), MaterialCache.Hex("#EAAC8B"), MaterialCache.Hex("#7FB7BE"),
        };

        const float FloorTop = 0.045f;

        static bool IsWet(string type) => type == "toilet" || type == "sink" || type == "shower" || type == "bathtub" || type == "washer";
        static bool IsKitchen(string type) => type == "fridge" || type == "stove" || type == "kitchen_sink" || type == "microwave" || type == "dishwasher";

        static void DressHome(Transform parent, BuildingDef b, Look look)
        {
            var root = Prims.Empty(parent, "Dressing", Vector3.zero).transform;
            int seed = look.variant + (int)(look.hash * 811f);

            // Tiled floor: one rectangle per cluster of bathroom fixtures and per cluster of kitchen appliances.
            var bathTile = MaterialCache.Get(Color.Lerp(MaterialCache.Hex("#DCEBEF"), InteriorPaint[seed % InteriorPaint.Length], 0.25f), SurfaceKind.FloorTiles);
            var kitchenTile = MaterialCache.Get(seed % 3 == 0 ? MaterialCache.Hex("#E9E2D2") : seed % 3 == 1 ? MaterialCache.Hex("#D9D5CC") : MaterialCache.Hex("#E6D3BE"), SurfaceKind.FloorTiles);
            var edge = MaterialCache.Get(MaterialCache.Shade(look.floor, 0.7f));
            TileClusters(root, b, IsWet, bathTile, edge, 0.004f);
            TileClusters(root, b, IsKitchen, kitchenTile, edge, 0.006f);

            bool hasRug = false;
            foreach (var o in b.objects) if (o.type == "rug") hasRug = true;

            int n = 0;
            foreach (var o in b.objects)
            {
                int w = Mathf.Max(1, o.w), d = Mathf.Max(1, o.d);
                if (o.type == "bed") BedRug(root, b, o, w, d, RugColors[(seed + n++ * 3) % RugColors.Length]);
                else if (o.type == "sofa" && !hasRug) LivingRug(root, b, o, w, d, RugColors[(seed + 5) % RugColors.Length]);
                else if (o.type == "table" && (b.w*b.d >= 150 || (!hasRug && (seed + o.x) % 2 == 0)))
                {
                    // A round mat under the dining table.
                    var c = new Vector3(b.x + o.x + w * 0.5f, FloorTop + 0.008f, b.z + o.z + d * 0.5f);
                    float dia = Mathf.Max(w, d) + (b.w*b.d >= 150 ? 1.95f : .9f);
                    if (b.objects.Exists(item => item.type=="rug" &&
                        b.x+item.x < c.x+dia/2 && b.x+item.x+item.w > c.x-dia/2 &&
                        b.z+item.z < c.z+dia/2 && b.z+item.z+item.d > c.z-dia/2)) continue;
                    if (Fits(b, c.x - dia * 0.5f, c.z - dia * 0.5f, c.x + dia * 0.5f, c.z + dia * 0.5f))
                    {
                        NoShadowCast(Prims.Cylinder(root, "TableMat", c, dia, 0.012f, MaterialCache.Get(MaterialCache.Shade(RugColors[(seed + 2) % RugColors.Length], 1.15f)), 20));
                        NoShadowCast(Prims.Cylinder(root, "TableMatIn", c + Vector3.up * 0.003f, dia - 0.3f, 0.012f, MaterialCache.Get(Color.Lerp(RugColors[(seed + 2) % RugColors.Length], Color.white, 0.55f)), 20));
                    }
                }
            }

        }

        /// <summary>True when the rectangle lies on the interior floor of the building.</summary>
        static bool Fits(BuildingDef b, float xa, float za, float xb, float zb)
        {
            float m = 0.5f + WallThickness * 0.5f + 0.03f;
            if (b.walls != null)
                foreach (var wall in b.walls)
                    if (xa < b.x + wall.x + wall.w && xb > b.x + wall.x &&
                        za < b.z + wall.z + wall.d && zb > b.z + wall.z) return false;
            var notch = CourtyardPlan.For(b);
            if (notch.Active && zb > b.z+notch.row-m && xa < b.x+notch.right+m && xb > b.x+notch.left-m) return false;
            return xa >= b.x + m && za >= b.z + m && xb <= b.x + b.w - m && zb <= b.z + b.d - m;
        }

        static void TileClusters(Transform root, BuildingDef b, System.Func<string, bool> match, Material tile, Material edge, float lift)
        {
            var list = new List<ObjectDef>();
            foreach (var o in b.objects) if (match(o.type)) list.Add(o);
            var done = new bool[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                if (done[i]) continue;
                // Grow the cluster: fixtures at most one free cell apart belong to the same room.
                int x0 = list[i].x, z0 = list[i].z, x1 = x0 + Mathf.Max(1, list[i].w), z1 = z0 + Mathf.Max(1, list[i].d);
                done[i] = true;
                bool grew = true;
                while (grew)
                {
                    grew = false;
                    for (int j = 0; j < list.Count; j++)
                    {
                        if (done[j]) continue;
                        var o = list[j];
                        int ox1 = o.x + Mathf.Max(1, o.w), oz1 = o.z + Mathf.Max(1, o.d);
                        if (o.x > x1 + 1 || ox1 < x0 - 1 || o.z > z1 + 1 || oz1 < z0 - 1) continue;
                        x0 = Mathf.Min(x0, o.x); z0 = Mathf.Min(z0, o.z); x1 = Mathf.Max(x1, ox1); z1 = Mathf.Max(z1, oz1);
                        done[j] = true; grew = true;
                    }
                }
                // Half a cell of margin into the room; flush with the wall where the cluster stands against it.
                float inner = 0.5f + WallThickness * 0.5f;
                float ax = x0 <= 1 ? b.x + inner : b.x + x0 - 0.5f, bx = x1 >= b.w - 1 ? b.x + b.w - inner : b.x + x1 + 0.5f;
                float az = z0 <= 1 ? b.z + inner : b.z + z0 - 0.5f, bz = z1 >= b.d - 1 ? b.z + b.d - inner : b.z + z1 + 0.5f;
                ax = Mathf.Max(ax, b.x + inner); az = Mathf.Max(az, b.z + inner);
                bx = Mathf.Min(bx, b.x + b.w - inner); bz = Mathf.Min(bz, b.z + b.d - inner);
                float y = FloorTop + lift;
                var q = Prims.Quad(root, "Tiles", new Vector3((ax + bx) * 0.5f, y, (az + bz) * 0.5f), bx - ax, bz - az, tile);
                NoShadowCast(q);
                // A dark threshold strip on the sides that open to the room.
                float t = 0.05f, ey = y + 0.004f;
                if (x0 > 1) NoShadowCast(Prims.Cube(root, "Edge", new Vector3(ax, ey, (az + bz) * 0.5f), new Vector3(t, 0.008f, bz - az), edge));
                if (x1 < b.w - 1) NoShadowCast(Prims.Cube(root, "Edge", new Vector3(bx, ey, (az + bz) * 0.5f), new Vector3(t, 0.008f, bz - az), edge));
                if (z0 > 1) NoShadowCast(Prims.Cube(root, "Edge", new Vector3((ax + bx) * 0.5f, ey, az), new Vector3(bx - ax, 0.008f, t), edge));
                if (z1 < b.d - 1) NoShadowCast(Prims.Cube(root, "Edge", new Vector3((ax + bx) * 0.5f, ey, bz), new Vector3(bx - ax, 0.008f, t), edge));
            }
        }

        static bool CellTaken(BuildingDef b, int cx, int cz, ObjectDef except)
        {
            if (cx < 1 || cz < 1 || cx > b.w - 2 || cz > b.d - 2) return true;
            foreach (var o in b.objects)
            {
                if (o == except) continue;
                if (cx >= o.x && cx < o.x + Mathf.Max(1, o.w) && cz >= o.z && cz < o.z + Mathf.Max(1, o.d)) return true;
            }
            return false;
        }

        /// <summary>A rug with a border, an inner field and two stripes, lying on the floor. sizeX/sizeZ in metres.</summary>
        static void Rug(Transform root, Vector3 center, float sizeX, float sizeZ, Color color, int style)
        {
            float y = FloorTop + 0.012f;
            var border = MaterialCache.Get(MaterialCache.Shade(color, 0.78f), SurfaceKind.Weave);
            var field = MaterialCache.Get(color, SurfaceKind.Weave);
            var pale = MaterialCache.Get(Color.Lerp(color, MaterialCache.Hex("#F3EAD8"), 0.7f), SurfaceKind.Weave);
            NoShadowCast(Prims.RoundedCube(root, "Rug", new Vector3(center.x, y, center.z), new Vector3(sizeX, 0.02f, sizeZ), 0.008f, border));
            NoShadowCast(Prims.Cube(root, "RugField", new Vector3(center.x, y + 0.006f, center.z), new Vector3(sizeX - 0.16f, 0.012f, sizeZ - 0.16f), style % 3 == 2 ? pale : field));
            bool alongX = sizeX >= sizeZ;
            float L = alongX ? sizeX : sizeZ, S = alongX ? sizeZ : sizeX;
            if (style % 3 == 0)
            {
                // Two bands near the ends.
                for (int e = -1; e <= 1; e += 2)
                {
                    float off = e * (L * 0.5f - 0.3f);
                    NoShadowCast(Prims.Cube(root, "RugBand", new Vector3(center.x + (alongX ? off : 0f), y + 0.009f, center.z + (alongX ? 0f : off)),
                        alongX ? new Vector3(0.1f, 0.012f, S - 0.24f) : new Vector3(S - 0.24f, 0.012f, 0.1f), pale));
                }
            }
            else if (style % 3 == 1 && S >= 1.15f)
            {
                int count = Mathf.Max(1, (int)(L/S));
                for (int j=0; j<count; ++j)
                {
                    float off = L*((j+.5f)/count-.5f);
                    for (int layer=0; layer<3; ++layer)
                    {
                        float span = (S-.34f)*(.62f-.21f*layer);
                        var motif = Prims.Cube(root, "Kilim", new Vector3(center.x+(alongX?off:0),
                            y+.013f+.003f*layer, center.z+(alongX?0:off)), new Vector3(span,.004f,span),
                            layer==0 ? pale : layer==1 ? border : pale);
                        motif.transform.localRotation = Quaternion.Euler(0,45,0);
                        NoShadowCast(motif);
                    }
                }
            }
            else if (style % 3 == 1)
            {
                // Inset frame line and a centre panel.
                NoShadowCast(Prims.Cube(root, "RugInset", new Vector3(center.x, y + 0.009f, center.z), new Vector3(sizeX - 0.4f, 0.012f, sizeZ - 0.4f), pale));
                NoShadowCast(Prims.Cube(root, "RugCore", new Vector3(center.x, y + 0.012f, center.z), new Vector3(sizeX - 0.52f, 0.012f, sizeZ - 0.52f), field));
            }
            else
            {
                // Stripes across.
                int stripes = Mathf.Max(2, (int)(L / 0.36f));
                for (int i = 0; i < stripes; i += 2)
                {
                    float off = -L * 0.5f + 0.2f + (L - 0.4f) * (i + 0.5f) / stripes;
                    NoShadowCast(Prims.Cube(root, "RugStripe", new Vector3(center.x + (alongX ? off : 0f), y + 0.009f, center.z + (alongX ? 0f : off)),
                        alongX ? new Vector3((L - 0.4f) / stripes, 0.012f, S - 0.2f) : new Vector3(S - 0.2f, 0.012f, (L - 0.4f) / stripes), field));
                }
            }
        }

        static void BedRug(Transform root, BuildingDef b, ObjectDef bed, int w, int d, Color color)
        {
            // Beside the bed, on the first long side that has free floor.
            bool alongX = w > d;
            for (int pass = 0; pass < 4; pass++)
            {
                int dx = 0, dz = 0;
                switch (pass)
                {
                    case 0: if (alongX) dz = -1; else dx = -1; break;
                    case 1: if (alongX) dz = 1; else dx = 1; break;
                    case 2: if (alongX) dx = -1; else dz = -1; break;
                    default: if (alongX) dx = 1; else dz = 1; break;
                }
                bool free = true;
                int len = dx != 0 ? d : w;
                for (int k = 0; k < len && free; k++)
                {
                    int cx = dx != 0 ? (dx < 0 ? bed.x - 1 : bed.x + w) : bed.x + k;
                    int cz = dz != 0 ? (dz < 0 ? bed.z - 1 : bed.z + d) : bed.z + k;
                    if (CellTaken(b, cx, cz, bed)) free = false;
                }
                if (!free) continue;
                float sx = dx != 0 ? 0.8f : Mathf.Min(1.5f, w - 0.3f), sz = dz != 0 ? 0.8f : Mathf.Min(1.5f, d - 0.3f);
                var c = new Vector3(b.x + bed.x + w * 0.5f + dx * (w * 0.5f + 0.38f), 0f, b.z + bed.z + d * 0.5f + dz * (d * 0.5f + 0.38f));
                if (!Fits(b, c.x - sx * 0.5f, c.z - sz * 0.5f, c.x + sx * 0.5f, c.z + sz * 0.5f)) continue;
                Rug(root, c, sx, sz, color, bed.x + bed.z);
                return;
            }
        }

        static void LivingRug(Transform root, BuildingDef b, ObjectDef sofa, int w, int d, Color color)
        {
            var sc = new Vector3(b.x + sofa.x + w * 0.5f, 0f, b.z + sofa.z + d * 0.5f);
            // Towards the TV when there is one nearby, otherwise towards the middle of the room.
            Vector3 target = new Vector3(b.x + b.w * 0.5f, 0f, b.z + b.d * 0.5f);
            float best = 5.5f;
            foreach (var o in b.objects)
            {
                if (o.type != "tv") continue;
                var tc = new Vector3(b.x + o.x + Mathf.Max(1, o.w) * 0.5f, 0f, b.z + o.z + Mathf.Max(1, o.d) * 0.5f);
                float dist = Vector3.Distance(tc, sc);
                if (dist < best) { best = dist; target = tc; }
            }
            var dir = target - sc;
            bool alongX = Mathf.Abs(dir.x) >= Mathf.Abs(dir.z);
            float reach = Mathf.Clamp(alongX ? Mathf.Abs(dir.x) : Mathf.Abs(dir.z), 1.6f, 3.0f);
            var c = sc + (alongX ? new Vector3(Mathf.Sign(dir.x) * reach * 0.5f, 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(dir.z) * reach * 0.5f));
            float sx = alongX ? reach + 0.5f : Mathf.Max(w, 1.6f) + 0.3f, sz = alongX ? Mathf.Max(d, 1.6f) + 0.3f : reach + 0.5f;
            // Slide and shrink until it lies on the floor.
            float m = 0.5f + WallThickness * 0.5f + 0.05f;
            float ax = Mathf.Max(c.x - sx * 0.5f, b.x + m), bx = Mathf.Min(c.x + sx * 0.5f, b.x + b.w - m);
            float az = Mathf.Max(c.z - sz * 0.5f, b.z + m), bz = Mathf.Min(c.z + sz * 0.5f, b.z + b.d - m);
            if (!Fits(b,ax,az,bx,bz) || bx - ax < 1.0f || bz - az < 1.0f) return;
            Rug(root, new Vector3((ax + bx) * 0.5f, 0f, (az + bz) * 0.5f), bx - ax, bz - az, color, sofa.x + sofa.z + 1);
        }

        /// <summary>Curtains on a window seen from inside: a rod and two gathered panels, drawn back to the sides.</summary>
        static void Curtains(Transform f, float w, float h, float cy, Look look)
        {
            float zf = -WallThickness * 0.5f;
            var cloth = CurtainColors[(look.variant + (int)(look.hash * 97f)) % CurtainColors.Length];
            var m0 = MaterialCache.Get(cloth);
            var m1 = MaterialCache.Get(MaterialCache.Shade(cloth, 0.88f));
            float top = cy + h * 0.5f + 0.2f, bottom = Mathf.Max(0.16f, cy - h * 0.5f - 0.28f);
            float len = top - bottom, mid = (top + bottom) * 0.5f;
            NoShadowCast(Prims.Cube(f, "Rod", new Vector3(0f, top + 0.03f, zf - 0.09f), new Vector3(w + 0.7f, 0.035f, 0.035f), MaterialCache.Get(MetalDark)));
            NoShadowCast(Prims.Cube(f, "RodEndL", new Vector3(-w * 0.5f - 0.36f, top + 0.03f, zf - 0.09f), new Vector3(0.06f, 0.06f, 0.06f), MaterialCache.Get(Brass)));
            NoShadowCast(Prims.Cube(f, "RodEndR", new Vector3(w * 0.5f + 0.36f, top + 0.03f, zf - 0.09f), new Vector3(0.06f, 0.06f, 0.06f), MaterialCache.Get(Brass)));
            for (int s = -1; s <= 1; s += 2)
            {
                // Three folds per side, alternately nearer and farther from the wall.
                for (int k = 0; k < 3; k++)
                {
                    float x = s * (w * 0.5f + 0.26f - k * 0.11f);
                    NoShadowCast(Prims.RoundedCube(f, "Fold", new Vector3(x, mid, zf - (k % 2 == 0 ? 0.075f : 0.105f)), new Vector3(0.13f, len, 0.05f), 0.02f, k % 2 == 0 ? m0 : m1));
                }
            }
            // Valance across the top.
            NoShadowCast(Prims.RoundedCube(f, "Valance", new Vector3(0f, top - 0.07f, zf - 0.12f), new Vector3(w + 0.62f, 0.2f, 0.05f), 0.02f, m1));
        }

        /// <summary>Pictures, a clock or a shelf on the free stretches of a back wall (between the windows, away from tall furniture).</summary>
        static void WallDecor(Transform shell, BuildingDef b, Look look, bool north, int seed, string use)
        {
            int cells = north ? b.w : b.d;
            if (look.height < 2.3f || cells < 4) return;
            string doorSide = string.IsNullOrEmpty(b.door.side) ? "S" : b.door.side.ToUpperInvariant();
            float line = north ? b.z + b.d - 0.5f : b.x + b.w - 0.5f;
            int origin = north ? b.x : b.z;
            for (int i = 2; i <= cells - 3; i += 2)
            {
                // Odd cells hold the windows (see Windows); the even ones in between are free wall.
                if ((north && doorSide == "N") || (!north && doorSide == "E"))
                    if (i >= b.door.offset - 1 && i <= b.door.offset + Mathf.Max(1, b.door.width)) continue;
                // Tall furniture standing against the wall at this cell hides it.
                bool blocked = false;
                foreach (var o in b.objects)
                {
                    int ow = Mathf.Max(1, o.w), od = Mathf.Max(1, o.d);
                    bool against = north ? o.z + od >= b.d - 1 : o.x + ow >= b.w - 1;
                    bool covers = north ? i >= o.x && i < o.x + ow : i >= o.z && i < o.z + od;
                    if (!against || !covers) continue;
                    float oh = FurnitureBuilder.IsKnown(o.type) ? FurnitureBuilder.Height(o.type) : ObjectHeight(o.type);
                    if (oh > 1.15f) { blocked = true; break; }
                }
                if (blocked) continue;
                var f = WallFrame(shell, "Decor", north ? "S" : "W", origin + i + 0.5f, line);
                if (i==2 && (IsFoodService(use) || use=="shop" || use=="convenience" || use=="barber" ||
                    use=="laundromat" || use=="salon" || use=="pharmacy"))
                {
                    var wood = MaterialCache.Get(WoodDark,SurfaceKind.Wood);
                    float depth = -WallThickness*.5f-.10f;
                    for (int row=0;row<2;row++)
                    {
                        float y = 1.43f+.38f*row;
                        NoShadowCast(Prims.Cube(f,"Stock",new Vector3(0,y,depth),new Vector3(.81f,.04f,.21f),wood));
                        for (int j=0;j<4;j++)
                        {
                            float height = .17f+.025f*((j+seed+row)%4);
                            float x = (j-1.5f)*.17f;
                            var tint = MaterialCache.Get(ArtColors[(seed+row+j/2)%ArtColors.Length]);
                            NoShadowCast(Prims.Cylinder(f,"Jar",new Vector3(x,y+.02f+height/2,depth),.125f,height,tint,8));
                            NoShadowCast(Prims.Cylinder(f,"Lid",new Vector3(x,y+.035f+height,depth),.105f,.03f,wood,8));
                        }
                    }
                }
                else DecorPiece(f, look, seed + i * 7);
            }
        }

        static void Frame(Transform f, float x, float y, float w, float h, Color frame, Color mat, Color a, Color c, int style)
        {
            float zf = -WallThickness * 0.5f;
            NoShadowCast(Prims.RoundedCube(f, "PicFrame", new Vector3(x, y, zf - 0.02f), new Vector3(w, h, 0.04f), 0.012f, MaterialCache.Get(frame)));
            NoShadowCast(Prims.Cube(f, "PicMat", new Vector3(x, y, zf - 0.043f), new Vector3(w - 0.07f, h - 0.07f, 0.006f), MaterialCache.Get(mat)));
            float iw = w - 0.17f, ih = h - 0.17f, z = zf - 0.047f;
            if (style % 4 == 0)
            {
                // Landscape: sky, a hill and a sun.
                NoShadowCast(Prims.Cube(f, "PicSky", new Vector3(x, y + ih * 0.2f, z), new Vector3(iw, ih * 0.6f, 0.006f), MaterialCache.Get(Color.Lerp(a, Color.white, 0.55f))));
                NoShadowCast(Prims.Cube(f, "PicHill", new Vector3(x, y - ih * 0.3f, z), new Vector3(iw, ih * 0.4f, 0.006f), MaterialCache.Get(c)));
                NoShadowCast(Prims.Cube(f, "PicSun", new Vector3(x + iw * 0.22f, y + ih * 0.2f, z - 0.003f), new Vector3(ih * 0.2f, ih * 0.2f, 0.006f), MaterialCache.Get(MaterialCache.Hex("#F6D776"))));
            }
            else if (style % 4 == 1)
            {
                // Abstract: three blocks.
                NoShadowCast(Prims.Cube(f, "PicA", new Vector3(x - iw * 0.25f, y, z), new Vector3(iw * 0.5f, ih, 0.006f), MaterialCache.Get(a)));
                NoShadowCast(Prims.Cube(f, "PicB", new Vector3(x + iw * 0.25f, y + ih * 0.25f, z), new Vector3(iw * 0.5f, ih * 0.5f, 0.006f), MaterialCache.Get(c)));
                NoShadowCast(Prims.Cube(f, "PicC", new Vector3(x + iw * 0.25f, y - ih * 0.25f, z), new Vector3(iw * 0.5f, ih * 0.5f, 0.006f), MaterialCache.Get(Color.Lerp(a, c, 0.5f))));
            }
            else if (style % 4 == 2)
            {
                // Portrait: backdrop, shoulders and a head.
                NoShadowCast(Prims.Cube(f, "PicBack", new Vector3(x, y, z), new Vector3(iw, ih, 0.006f), MaterialCache.Get(Color.Lerp(a, Color.white, 0.4f))));
                NoShadowCast(Prims.Cube(f, "PicBody", new Vector3(x, y - ih * 0.3f, z - 0.003f), new Vector3(iw * 0.62f, ih * 0.4f, 0.006f), MaterialCache.Get(c)));
                NoShadowCast(Prims.Cube(f, "PicHead", new Vector3(x, y + ih * 0.08f, z - 0.003f), new Vector3(iw * 0.34f, iw * 0.36f, 0.006f), MaterialCache.Get(MaterialCache.Hex("#D9A680"))));
            }
            else
            {
                // Stripes.
                for (int k = 0; k < 4; k++)
                    NoShadowCast(Prims.Cube(f, "PicStripe", new Vector3(x, y + ih * (0.375f - k * 0.25f), z), new Vector3(iw, ih * 0.25f, 0.006f), MaterialCache.Get(k % 2 == 0 ? a : c)));
            }
        }

        static void DecorPiece(Transform f, Look look, int seed)
        {
            float zf = -WallThickness * 0.5f;
            float top = look.height - 0.3f;
            float y = Mathf.Min(1.72f, top - 0.4f);
            Color a = ArtColors[seed % ArtColors.Length], c = ArtColors[(seed / 3 + 3) % ArtColors.Length];
            Color wood = seed % 2 == 0 ? WoodDark : MaterialCache.Hex("#2E2B28");
            Color mat = MaterialCache.Hex("#F6F2E8");
            switch (seed % 6)
            {
                case 0: Frame(f, 0f, y, 0.74f, 0.54f, wood, mat, a, c, seed / 6); break;
                case 1:
                    Frame(f, -0.2f, y + 0.1f, 0.34f, 0.44f, wood, mat, a, c, seed / 6 + 2);
                    Frame(f, 0.2f, y - 0.1f, 0.34f, 0.34f, wood, mat, c, a, seed / 6 + 1);
                    break;
                case 2:
                {
                    // Wall clock.
                    var rim = Prims.Cylinder(f, "ClockRim", new Vector3(0f, y, zf - 0.02f), 0.42f, 0.04f, MaterialCache.Get(wood), 20);
                    rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    NoShadowCast(rim);
                    var face = Prims.Cylinder(f, "ClockFace", new Vector3(0f, y, zf - 0.035f), 0.36f, 0.02f, MaterialCache.Get(mat), 20);
                    face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    NoShadowCast(face);
                    NoShadowCast(Prims.Cube(f, "HandH", new Vector3(0.03f, y + 0.03f, zf - 0.05f), new Vector3(0.09f, 0.022f, 0.008f), MaterialCache.Get(MetalDark)));
                    NoShadowCast(Prims.Cube(f, "HandM", new Vector3(0f, y + 0.07f, zf - 0.05f), new Vector3(0.018f, 0.15f, 0.008f), MaterialCache.Get(MetalDark)));
                    break;
                }
                case 3:
                {
                    // Floating shelf with books and a pot.
                    NoShadowCast(Prims.Cube(f, "Shelf", new Vector3(0f, y - 0.2f, zf - 0.1f), new Vector3(0.82f, 0.035f, 0.2f), MaterialCache.Get(wood)));
                    for (int k = 0; k < 4; k++)
                    {
                        float bh = 0.2f + 0.05f * ((seed + k * 5) % 3);
                        NoShadowCast(Prims.Cube(f, "Book", new Vector3(-0.3f + k * 0.065f, y - 0.18f + bh * 0.5f, zf - 0.1f), new Vector3(0.05f, bh, 0.15f), MaterialCache.Get(ArtColors[(seed + k * 3) % ArtColors.Length])));
                    }
                    NoShadowCast(Prims.Cylinder(f, "Pot", new Vector3(0.22f, y - 0.12f, zf - 0.1f), 0.13f, 0.12f, MaterialCache.Get(Terracotta), 10));
                    NoShadowCast(Prims.Sphere(f, "Leaves", new Vector3(0.22f, y + 0.02f, zf - 0.1f), new Vector3(0.24f, 0.22f, 0.2f), Greens[seed % Greens.Length]));
                    break;
                }
                case 4: Frame(f, 0f, y, 0.46f, 0.62f, wood, mat, a, c, seed / 6 + 2); break;
                default:
                    // A row of three small frames.
                    for (int k = -1; k <= 1; k++)
                        Frame(f, k * 0.3f, y, 0.25f, 0.32f, wood, mat, ArtColors[(seed + k + 4) % ArtColors.Length], ArtColors[(seed + k * 2 + 9) % ArtColors.Length], seed / 6 + k + 1);
                    break;
            }
        }
    }
}
