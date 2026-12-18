using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class PlacedObject
    {
        public string placeId, type, id, owner;
        public bool work;
        public int x, z, w, d;          // absolute cell rect
        public float standX, standZ;    // walkable spot next to it
        public float CenterX => x + w * 0.5f;
        public float CenterZ => z + d * 0.5f;
    }

    public static class ArenaLayout
    {
        public static int Index(string id)
        {
            switch(id)
            {
                case "quadra_gh_2": return 0;
                case "quadra_lago": return 1;
                case "quadra_vila": return 2;
                case "campo_wc": return 3;
                case "arena_sp": return 4;
                default: return -1;
            }
        }
    }

    /// <summary>
    /// Spatial queries over the city. The city has several districts, each with its own layout; only one is active at a
    /// time (the one the player is in) and only that one has a navigation grid, doors, interaction spots and place lookup.
    /// Built from data; shared by the simulation (travel, schedules) and the visual layer (movement).
    /// </summary>
    public partial class WorldMap
    {
        public const int CostSidewalk = 8, CostDefault = 10, CostGrass = 12, CostRoad = 24;

        /// <summary>Every district of the city.</summary>
        public readonly WorldDef world;
        /// <summary>Layout of the active district.</summary>
        public WorldLayoutDef layout { get; private set; }
        public NavGrid grid { get; private set; }
        /// <summary>Furniture and tappable props of the active district.</summary>
        public readonly List<PlacedObject> objects = new List<PlacedObject>();
        readonly Dictionary<string, BuildingDef> buildings = new Dictionary<string, BuildingDef>();
        readonly Dictionary<string, AreaDef> areas = new Dictionary<string, AreaDef>();
        readonly Dictionary<string, string> districtOfPlace = new Dictionary<string, string>();
        string[] placeAt;

        /// <param name="districtId">District to activate; unknown or empty means the starting district.</param>
        readonly List<FarmPlot> plots;
        public WorldMap(WorldDef world, string districtId = null,List<FarmPlot> plots=null,DevelopmentState development=null)
        {
            if(development!=null) world=new WorldDef{startDistrict=world.startDistrict,
                districts=world.districts.ConvertAll(d=>d.id=="cidade"?d.ForDevelopment():d)};
            this.world = world;
            this.plots=plots;
            if(development!=null) ApplyDevelopment(development);
            foreach (var d in world.districts)
            {
                foreach (var b in d.buildings) districtOfPlace[b.placeId] = d.id;
                foreach (var a in d.areas) districtOfPlace[a.placeId] = d.id;
            }
            Load(world.District(districtId ?? "") ?? world.Start);
        }

        public string DistrictId => layout.id;
        public List<WorldLayoutDef> Districts => world.districts;
        public WorldLayoutDef District(string id) => world.District(id);

        /// <summary>District whose layout contains the place, or null when the place is not walkable anywhere (off-map).</summary>
        public string DistrictOf(string placeId) => placeId != null && districtOfPlace.TryGetValue(placeId, out var d) ? d : null;

        /// <summary>Makes another district the active one, rebuilding the grid. False when the id is unknown.</summary>
        public bool SetDistrict(string districtId)
        {
            var target = world.District(districtId);
            if (target == null) return false;
            if (target != layout) Load(target);
            return true;
        }

        /// <summary>Neighbourhood of the active map at a position (the nearest one when the point is in none), or null.</summary>
        public SectorDef SectorAt(float x, float z)
        {
            SectorDef best = null;
            float bestDist = float.MaxValue;
            foreach (var s in layout.sectors)
            {
                if (s.Contains(x, z)) return s;
                float dx = Math.Max(Math.Max(s.x - x, 0), x - (s.x + s.w)), dz = Math.Max(Math.Max(s.z - z, 0), z - (s.z + s.d));
                float dist = dx * dx + dz * dz;
                if (dist < bestDist) { bestDist = dist; best = s; }
            }
            return best;
        }

        /// <summary>Neighbourhood id of a place of the active map, or null.</summary>
        public string SectorOf(string placeId)
        {
            if (!IsOnMap(placeId)) return null;
            var e = Entry(placeId);
            return SectorAt(e.x, e.z)?.id;
        }

        public string SectorName(string sectorId)
        {
            foreach (var s in layout.sectors) if (s.id == sectorId) return s.name;
            return "";
        }

        /// <summary>Bus stops of the active map (place ids), in layout order.</summary>
        public readonly List<string> stops = new List<string>();

        /// <summary>The bus stop closest to a position, or the map's main one.</summary>
        public string NearestStop(float x, float z)
        {
            string best = layout.busStop;
            float bestDist = float.MaxValue;
            foreach (var id in stops)
            {
                var e = Entry(id);
                float dist = (e.x - x) * (e.x - x) + (e.z - z) * (e.z - z);
                if (dist < bestDist) { bestDist = dist; best = id; }
            }
            return best;
        }

        /// <summary>Reads the active district again after its buildings changed (furniture moved or bought).</summary>
        public void Reload() => Load(layout);

        void Load(WorldLayoutDef layout)
        {
            this.layout = layout;
            objects.Clear();
            buildings.Clear();
            areas.Clear();
            stops.Clear();
            foreach (var p in layout.props)
                if (p.type == "busstop" && p.placeId != "" && !stops.Contains(p.placeId)) stops.Add(p.placeId);
            grid = new NavGrid(layout.width, layout.depth);
            placeAt = new string[layout.width * layout.depth];
            grid.Fill(0, 0, layout.width, layout.depth, CostGrass);
            foreach (var z in layout.zones)
            {
                int c = ZoneCost(z.kind);
                grid.Fill(z.x, z.z, z.w, z.d, c);
            }
            foreach (var a in layout.areas)
            {
                areas[a.placeId] = a;
                if(ArenaLayout.Index(a.placeId)>=0)
                {
                    // Four banks with a four-metre entrance on each axis.
                    for(int end=0;end<2;end++)
                    {
                        int x=a.x+end*(a.w-4), z=a.z+end*(a.d-4);
                        int halfWidth=a.w/2-2, halfDepth=a.d/2-2;
                        grid.Fill(a.x,z,halfWidth,4,0);
                        grid.Fill(a.x+halfWidth+4,z,halfWidth,4,0);
                        grid.Fill(x,a.z,4,halfDepth,0);
                        grid.Fill(x,a.z+halfDepth+4,4,halfDepth,0);
                    }
                }
                Mark(a.x, a.z, a.w, a.d, a.placeId);
            }
            foreach (var b in layout.buildings)
            {
                buildings[b.placeId] = b;
                grid.Fill(b.x, b.z, b.w, b.d, 0);
                grid.Fill(b.x + 1, b.z + 1, b.w - 2, b.d - 2, CostDefault);
                foreach (var cell in DoorCells(b)) grid.SetCost(cell.Key, cell.Value, CostSidewalk);
                if(MallLayout.ServiceDoor(b))
                    grid.Fill(b.x+b.w-1,b.z+MallLayout.ServiceOffset,1,MallLayout.ServiceWidth,CostSidewalk);
                Mark(b.x, b.z, b.w, b.d, b.placeId);
                var yard=CourtyardPlan.For(b);
                if(yard.Active)
                {
                    int x=b.x+yard.left,z=b.z+yard.row;
                    grid.Fill(x,z,4,b.d-yard.row,CostSidewalk);
                    Mark(x,z,4,b.d-yard.row,null);
                    grid.Fill(x-1,z-1,1,b.d-yard.row+1,0);
                    if(yard.right<b.w) grid.Fill(x+4,z-1,1,b.d-yard.row+1,0);
                    grid.Fill(x,z-1,4,1,0);
                    grid.Fill(x+1,z-1,2,1,CostSidewalk);
                }
            }
            // Shared cell coordinates with FarmYard. Leave the north edge
            // open so the tap target at z+5.8 remains reachable.
            if(plots!=null)
            foreach(var plot in plots)
            {
                if(!buildings.TryGetValue(plot.placeId,out var barn)) continue;
                int x=barn.x+11,z=barn.z+barn.d;
                grid.Fill(x+2,z+1,5,4,0);
                if(plot.coop) grid.Fill(x+11,z+1,4,4,0);
                if(plot.fold) grid.Fill(x+16,z+1,5,4,0);
                if(plot.litterDue>=0) grid.Fill(x+7,z+1,3,4,0);
                if(plot.fruit>=0) grid.Fill(x-5,z+2,2,2,0);
                if(plot.silo) grid.Fill(x-7,z+1,2,2,0);
                if(plot.coldStore) grid.Fill(x-4,z+4,2,1,0);
            }
            foreach (var p in layout.props)
            {
                if (StreetFootprint.Mark(grid,p)) continue;
                if (!p.solid) continue;
                int px = (int)Math.Floor(p.x), pz = (int)Math.Floor(p.z);
                float rz = p.radius, rx = p.radiusX > 0f ? p.radiusX : p.radius;
                int reachX = (int)Math.Ceiling(rx), reachZ = (int)Math.Ceiling(rz);
                for (int dz = -reachZ; dz <= reachZ; dz++)
                    for (int dx = -reachX; dx <= reachX; dx++)
                    {
                        float cx = px + dx + 0.5f - p.x, cz = pz + dz + 0.5f - p.z;
                        if ((dx == 0 && dz == 0) || (rz > 0f && cx * cx / (rx * rx) + cz * cz / (rz * rz) <= 1f)) grid.SetCost(px + dx, pz + dz, 0);
                    }
            }
            foreach (var b in layout.buildings)
                foreach (var wl in b.walls) grid.Fill(b.x + wl.x, b.z + wl.z, wl.w, wl.d, 0);
            foreach (var b in layout.buildings)
                foreach (var o in b.objects)
                {
                    if (!FurnitureSystem.WalkOver(o.type)) grid.Fill(b.x + o.x, b.z + o.z, o.w, o.d, 0);
                    objects.Add(new PlacedObject { placeId = b.placeId, type = o.type, id = o.id, owner = o.owner, work = o.work, x = b.x + o.x, z = b.z + o.z, w = o.w, d = o.d });
                }
            foreach (var p in layout.props)
                if (p.placeId != "")
                    objects.Add(new PlacedObject { placeId = p.placeId, type = p.type, id = p.id, owner = "", x = (int)Math.Floor(p.x), z = (int)Math.Floor(p.z), w = 1, d = 1 });
            foreach (var o in objects) ComputeStand(o);
        }

        /// <summary>Walking cost of a zone kind; 0 for water and pools, which cannot be walked on.</summary>
        public static int ZoneCost(string kind)
        {
            switch (kind)
            {
                case "road": case "parking": return CostRoad;
                case "sidewalk": case "plaza": case "crosswalk": case "path": return CostSidewalk;
                case "water": case "pool": case "sea": case "shallows": return 0;
                case "sand": case "piste": case "pasture": return CostGrass;
                case "track": return CostSidewalk;             // a dirt road with no traffic: people walk down the middle
                case "none": return CostGrass;                  // plain ground again: bites the shore off a lake's rectangle
                case "ice": return CostGrass;                   // frozen solid: the lake can be walked (and skated) on
                case "crop": case "wheat": return CostGrass * 3;   // nobody tramples a field when there is a way round
                case "deck": return CostSidewalk;
                case "airfield": case "runway": case "taxiway": case "apron": return 0;   // airside: nobody walks out onto the field
                default: return CostDefault;
            }
        }

        void Mark(int x, int z, int w, int d, string placeId)
        {
            for (int j = z; j < z + d; j++)
                for (int i = x; i < x + w; i++)
                    if (grid.InBounds(i, j)) placeAt[j * layout.width + i] = placeId;
        }

        static List<KeyValuePair<int, int>> DoorCells(BuildingDef b)
        {
            var list = new List<KeyValuePair<int, int>>();
            for (int k = 0; k < Math.Max(1, b.door.width); k++)
            {
                switch (b.door.side)
                {
                    case "W": list.Add(new KeyValuePair<int, int>(b.x, b.z + b.door.offset + k)); break;
                    case "N": list.Add(new KeyValuePair<int, int>(b.x + b.door.offset + k, b.z + b.d - 1)); break;
                    case "E": list.Add(new KeyValuePair<int, int>(b.x + b.w - 1, b.z + b.door.offset + k)); break;
                    default: list.Add(new KeyValuePair<int, int>(b.x + b.door.offset + k, b.z)); break;
                }
            }
            return list;
        }

        void ComputeStand(PlacedObject o)
        {
            // Prefer the free neighbour cell closest to the object's centre, inside the same place when possible.
            float best = float.MaxValue;
            o.standX = o.CenterX; o.standZ = o.CenterZ;
            for (int j = o.z - 1; j <= o.z + o.d; j++)
                for (int i = o.x - 1; i <= o.x + o.w; i++)
                {
                    bool inside = i >= o.x && i < o.x + o.w && j >= o.z && j < o.z + o.d;
                    bool corner = (i < o.x || i >= o.x + o.w) && (j < o.z || j >= o.z + o.d);
                    if (inside || corner || !grid.Walkable(i, j)) continue;
                    float dx = i + 0.5f - o.CenterX, dz = j + 0.5f - o.CenterZ;
                    float score = dx * dx + dz * dz + (PlaceAt(i + 0.5f, j + 0.5f) == o.placeId ? 0 : 4)
                                  + (j < o.z ? -0.2f : 0);   // slight preference for standing on the camera side
                    if (score < best) { best = score; o.standX = i + 0.5f; o.standZ = j + 0.5f; }
                }
            if (best < float.MaxValue) return;
            // Wide things (a fountain and its basin, a bandstand) block the cells around them: stand at their edge.
            for (int ring = 2; ring <= 8 && best == float.MaxValue; ring++)
                for (int j = o.z - ring; j <= o.z + o.d - 1 + ring; j++)
                    for (int i = o.x - ring; i <= o.x + o.w - 1 + ring; i++)
                    {
                        if (!grid.Walkable(i, j)) continue;
                        float dx = i + 0.5f - o.CenterX, dz = j + 0.5f - o.CenterZ;
                        float score = dx * dx + dz * dz + (PlaceAt(i + 0.5f, j + 0.5f) == o.placeId ? 0 : 4) + (j < o.z ? -0.2f : 0);
                        if (score < best) { best = score; o.standX = i + 0.5f; o.standZ = j + 0.5f; }
                    }
        }

        /// <summary>True when the place is walkable in the active district.</summary>
        public bool IsOnMap(string placeId) => placeId != null && (buildings.ContainsKey(placeId) || areas.ContainsKey(placeId));
        public BuildingDef Building(string placeId) => placeId != null && buildings.TryGetValue(placeId, out var b) ? b : null;
        public AreaDef Area(string placeId) => placeId != null && areas.TryGetValue(placeId, out var a) ? a : null;

        /// <summary>Place whose footprint contains the position (building interior or open area), or null.</summary>
        public string PlaceAt(float x, float z)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
            return grid.InBounds(i, j) ? placeAt[j * layout.width + i] : null;
        }

        /// <summary>True when the position is inside a building (not an open area).</summary>
        public bool IsIndoors(float x, float z)
        {
            string p = PlaceAt(x, z);
            return p != null && buildings.ContainsKey(p);
        }

        /// <summary>Where a bus leaves its passengers in the active district: next to the shelter.</summary>
        public NavPoint BusStop()
        {
            foreach (var o in objects)
                if (o.placeId == layout.busStop) return new NavPoint(o.standX, o.standZ);
            return Entry(layout.busStop);
        }

        /// <summary>Spot just inside the door of a building, or the centre of an open area. Places of other districts
        /// (and off-map ones) resolve to the district's starting point.</summary>
        public NavPoint Entry(string placeId)
        {
            var b = Building(placeId);
            if (b != null)
            {
                var door = DoorCells(b)[0];
                int x = door.Key, z = door.Value;
                switch (b.door.side)
                {
                    case "W": x++; break;
                    case "N": z--; break;
                    case "E": x--; break;
                    default: z++; break;
                }
                grid.NearestWalkable(ref x, ref z, 3);
                return new NavPoint(x + 0.5f, z + 0.5f);
            }
            var a = Area(placeId);
            if (a != null)
            {
                int x = a.x + a.w / 2, z = a.z + a.d / 2;
                grid.NearestWalkable(ref x, ref z, 4);
                return new NavPoint(x + 0.5f, z + 0.5f);
            }
            return new NavPoint(layout.spawnX, layout.spawnZ);
        }

        /// <summary>Spot just outside the door.</summary>
        public NavPoint Outside(string placeId)
        {
            var b = Building(placeId);
            if (b == null) return Entry(placeId);
            var door = DoorCells(b)[0];
            int x = door.Key, z = door.Value;
            switch (b.door.side)
            {
                case "W": x--; break;
                case "N": z++; break;
                case "E": x++; break;
                default: z--; break;
            }
            grid.NearestWalkable(ref x, ref z, 3);
            return new NavPoint(x + 0.5f, z + 0.5f);
        }

        public List<PlacedObject> ObjectsIn(string placeId)
        {
            var list = new List<PlacedObject>();
            foreach (var o in objects) if (o.placeId == placeId) list.Add(o);
            return list;
        }

        public PlacedObject FindObject(string placeId, string type, string owner = null)
        {
            PlacedObject fallback = null;
            foreach (var o in objects)
            {
                if (o.placeId != placeId || o.type != type) continue;
                if (owner == null || o.owner == owner) return o;
                if (fallback == null) fallback = o;
            }
            return fallback;
        }

        public bool HasObjectType(string placeId, string type)
        {
            foreach (var o in objects) if (o.placeId == placeId && o.type == type) return true;
            return false;
        }

        /// <summary>A walkable cell inside a place, stable for a given seed (used to scatter NPCs).</summary>
        public NavPoint RandomSpot(string placeId, long seed)
        {
            int x0, z0, w, d;
            var b = Building(placeId);
            if (b != null) { x0 = b.x + 1; z0 = b.z + 1; w = b.w - 2; d = b.d - 2; }
            else
            {
                var a = Area(placeId);
                if (a == null) return Entry(placeId);
                x0 = a.x; z0 = a.z; w = a.w; d = a.d;
            }
            for (int attempt = 0; attempt < 12; attempt++)
            {
                int x = x0 + (int)(Rng.Hash01(seed, attempt * 2) * w);
                int z = z0 + (int)(Rng.Hash01(seed, attempt * 2 + 1) * d);
                if (grid.Walkable(x, z)) return new NavPoint(x + 0.5f, z + 0.5f);
            }
            return Entry(placeId);
        }

        public List<NavPoint> FindPath(float sx, float sz, float tx, float tz) => grid.FindPath(sx, sz, tx, tz);
    }
}
