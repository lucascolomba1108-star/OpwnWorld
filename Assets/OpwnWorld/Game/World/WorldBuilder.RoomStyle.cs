using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    public static partial class WorldBuilder
    {
        static bool Clinical(string use) => use == "clinic" || use == "hospital" ||
            use == "health_post" || use == "vet" || use == "pharmacy";

        static bool Workshop(string use) => use == "farm" || use == "warehouse" || use == "factory" ||
            use == "garage" || use == "scrapyard" || use == "fire_station" || use == "construction";

        static bool Formal(string use) => use == "palace" || use == "parliament" || use == "city_hall" ||
            use == "courthouse" || use == "central_bank" || use == "hotel" || use == "jewelry";

        static Material InteriorFloor(string use, string style, Color tint, float hash)
        {
            Material Finish(string hex, SurfaceKind texture) =>
                MaterialCache.Get(Color.Lerp(MaterialCache.Hex(hex), tint, .18f), texture);
            if (use == "home")
            {
                if (style == "humble" || style == "rundown") return Finish("#CDBCA8", SurfaceKind.FloorTiles);
                if (style == "modern" || style == "coastal") return Finish("#EADBC9", SurfaceKind.Terrazzo);
                if (style == "villa" || hash < .36f) return Finish("#BC895D", SurfaceKind.Parquet);
                return MaterialCache.Get(tint, SurfaceKind.Planks);
            }
            if (Clinical(use)) return Finish("#D3E6E4", SurfaceKind.FloorTiles);
            if (Workshop(use)) return Finish("#99958E", SurfaceKind.Concrete);
            if (Formal(use)) return Finish("#DED2B8", SurfaceKind.Terrazzo);
            switch (use)
            {
                case "cinema": case "theater": return Finish("#503141", SurfaceKind.Weave);
                case "venue": case "nightclub": return Finish("#514451", SurfaceKind.Planks);
                case "bookstore": case "library": case "museum": case "office_law":
                case "restaurant": case "cafe": return Finish("#B98864", SurfaceKind.Parquet);
                case "bar": case "pizzeria": case "spa": case "daycare":
                case "salon": case "clothing_store": return Finish("#C69D77", SurfaceKind.Planks);
                case "airport": case "mall": case "bus_terminal": case "bank":
                case "college": case "school": case "private_school":
                    return Finish("#D6D1C7", SurfaceKind.Terrazzo);
                default: return MaterialCache.Get(tint, SurfaceKind.FloorTiles);
            }
        }

        static void DressBusiness(Transform room, BuildingDef b, Look look, string use)
        {
            bool clinical = Clinical(use), workshop = Workshop(use), formal = Formal(use);
            Color accent = clinical ? MaterialCache.Hex("#308A92") : workshop ? MaterialCache.Hex("#E5B347")
                : formal ? MaterialCache.Hex("#813B40") : use == "library" ? MaterialCache.Hex("#285954")
                : use == "venue" ? MaterialCache.Hex("#A34856") : RugColors[look.variant % RugColors.Length];
            var used = new List<Vector4>();
            bool Cover(float x, float z, float w, float d, int pattern)
            {
                float left = b.x+x-w/2, bottom = b.z+z-d/2;
                if (!Fits(b,left,bottom,left+w,bottom+d)) return false;
                foreach (var r in used)
                    if (left < r.z && left+w > r.x && bottom < r.w && bottom+d > r.y) return false;
                used.Add(new Vector4(left,bottom,left+w,bottom+d));
                var center = new Vector3(b.x+x,0,b.z+z);
                if (clinical || workshop)
                {
                    bool horizontal = w > d;
                    for (int sign=-1; sign<=1; sign+=2)
                    {
                        var offset = horizontal ? Vector3.forward*(d*.42f) : Vector3.right*(w*.42f);
                        NoShadowCast(Prims.Cube(room, "Lane", center+offset*sign+Vector3.up*(FloorTop+.004f),
                            new Vector3(horizontal?w:.072f,.006f,horizontal?.072f:d), accent));
                    }
                }
                else Rug(room,center,w,d,accent,pattern);
                return true;
            }

            // Follow the door, including buildings entered from the side.
            bool side = b.door.side=="E" || b.door.side=="W";
            float at = b.door.offset + .5f*Mathf.Max(1,b.door.width);
            float span = Mathf.Min(2.25f, Mathf.Max(1,b.door.width)+.55f);
            float length = formal || workshop ? 2.9f : clinical ? 1.95f : .86f;
            float inset = .92f+length/2;
            float entryX = side ? (b.door.side=="E" ? b.w-inset : inset) : at;
            float entryZ = side ? at : (b.door.side=="N" ? b.d-inset : inset);
            float width = side ? length : span, depth = side ? span : length;
            bool occupied = b.objects.Exists(o => o.x<entryX+width/2 && o.x+o.w>entryX-width/2 &&
                o.z<entryZ+depth/2 && o.z+o.d>entryZ-depth/2);
            if (!occupied) Cover(entryX,entryZ,width,depth,formal?1:0);
            else Cover(side ? (b.door.side=="E" ? b.w-1.46f : 1.46f) : at,
                side ? at : (b.door.side=="N" ? b.d-1.46f : 1.46f),.91f,.91f,0);
            if (IsFoodService(use))
                TileClusters(room,b,IsKitchen,MaterialCache.Get(MaterialCache.Hex("#E5D5BD"),SurfaceKind.FloorTiles),
                    MaterialCache.Get(MaterialCache.Hex("#735B4C")),.004f);
            foreach (var o in b.objects)
            {
                if (used.Count >= 5) break;
                float x=o.x+.5f*o.w, z=o.z+.5f*o.d;
                if (clinical || workshop)
                {
                    if (o.type=="hospital_bed" || o.type=="exam_table" || o.type=="workbench")
                        Cover(x,z,o.w+.38f,o.d+.38f,0);
                    continue;
                }
                if (o.type=="desk" && (use=="school" || use=="private_school" || use=="college" ||
                    use=="callcenter" || use=="internet_cafe")) continue;
                if (o.type=="sofa" || o.type=="desk" || o.type=="teacher_desk" ||
                    (o.type=="table" && (use=="library" || formal || use=="bookstore")))
                {
                    float dx = o.w<o.d ? (x<b.w/2f?.55f:-.55f) : 0f;
                    float dz = dx==0f ? (z<b.d/2f?.55f:-.55f) : 0f;
                    Cover(x+dx,z+dz,o.w+.56f+2*Mathf.Abs(dx),o.d+.56f+2*Mathf.Abs(dz),formal?1:look.variant+o.x);
                }
            }
        }

        internal static bool IsFoodService(string use) => use=="restaurant" || use=="bar" ||
            use=="cafe" || use=="bakery" || use=="ice_cream" || use=="pizzeria";
    }
}
