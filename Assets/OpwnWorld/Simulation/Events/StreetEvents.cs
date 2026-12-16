using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// A small encounter that stands at a spot of the street for part of a day: same shape as any other event
    /// (text, choices, effects) plus what marks it in the world and when it is there.
    /// </summary>
    public class StreetEventDef : EventDef
    {
        /// <summary>What the game layer builds at the spot (wallet, musician, stand, cart, dog, ...).</summary>
        public string marker = "person";
        /// <summary>Hours of the day it stays there: from hourMin (inclusive) to hourMax (exclusive).</summary>
        public int hourMin = 7, hourMax = 20;
        /// <summary>Preferred ground: sidewalk | plaza | park.</summary>
        public string zone = "sidewalk";
        /// <summary>District ids it can appear in; empty means anywhere.</summary>
        public List<string> districts = new List<string>();
    }

    public class StreetEventFile
    {
        public List<StreetEventDef> events = new List<StreetEventDef>();
    }

    public class StreetSpot
    {
        public int index;
        public StreetEventDef def;
        public float x, z;
        public bool done;
    }

    /// <summary>
    /// Random encounters on the streets of the neighbourhood the player is in (of the whole map when it has no
    /// neighbourhoods). What appears each day, and where, comes from the day, the neighbourhood and the character alone (its own generator, so the simulation's random stream is never
    /// touched and skipping time gives the same life with or without anyone looking at the street).
    /// The only thing stored is which of today's spots were already answered, in the meta stats.
    /// </summary>
    public class StreetEventSystem
    {
        public const int MinPerDay = 4, MaxPerDay = 6;
        const string DayKey = "street.day", MaskPrefix = "street.mask.", CountKey = "streetEvents";

        readonly Simulation sim;
        readonly List<StreetSpot> spots = new List<StreetSpot>();
        long cachedDay = -1;
        string cachedDistrict;
        // Free outdoor cells of the district by ground preference (built once per district).
        string cellsDistrict;
        readonly Dictionary<string, List<int>> cells = new Dictionary<string, List<int>>();

        public StreetEventSystem(Simulation sim) { this.sim = sim; }

        /// <summary>The part of town whose streets the player sees: the neighbourhood they stand in, or the whole map.</summary>
        public string Area => (sim.travel != null ? sim.travel.Sector : null) ?? sim.world.DistrictId;

        /// <summary>Changes whenever the markers in the world need to be rebuilt.</summary>
        public string StateKey
        {
            get
            {
                int visible = 0;
                foreach (var s in Spots()) if (IsVisible(s)) visible |= 1 << s.index;
                return sim.Today + "|" + Area + "|" + visible;
            }
        }

        public bool IsVisible(StreetSpot s)
        {
            if (s.done) return false;
            int hour = GameCalendar.MinuteOfDay(sim.state.clock) / 60;
            return hour >= s.def.hourMin && hour < s.def.hourMax;
        }

        /// <summary>Today's encounters in the current district (including the ones answered or outside their hours).</summary>
        public List<StreetSpot> Spots()
        {
            long day = sim.Today;
            string district = Area;
            if (day != cachedDay || district != cachedDistrict)
            {
                cachedDay = day;
                cachedDistrict = district;
                Generate(day, district);
            }
            int mask = Mask(day, district);
            foreach (var s in spots) s.done = (mask & (1 << s.index)) != 0;
            return spots;
        }

        int Mask(long day, string district)
        {
            var meta = sim.state.meta;
            if ((long)meta.Stat(DayKey) != day) return 0;
            return (int)meta.Stat(MaskPrefix + district);
        }

        /// <summary>The player answered the spot: its event becomes the pending one, shown by the usual event dialog.</summary>
        public bool Trigger(int index)
        {
            if (sim.events.HasPending || sim.state.meta.gameOver) return false;
            StreetSpot spot = null;
            foreach (var s in Spots()) if (s.index == index) spot = s;
            if (spot == null || !IsVisible(spot)) return false;

            var meta = sim.state.meta;
            long day = sim.Today;
            if ((long)meta.Stat(DayKey) != day)
            {
                // First answer of a new day: forget yesterday's marks in every district.
                var old = new List<string>();
                foreach (var kv in meta.stats) if (kv.Key.StartsWith(MaskPrefix)) old.Add(kv.Key);
                foreach (var k in old) MathUtil.Drop(ref meta.stats, k);
                meta.stats[DayKey] = day;
            }
            string key = MaskPrefix + Area;
            meta.stats[key] = (int)meta.Stat(key) | (1 << index);
            meta.AddStat(CountKey, 1);
            spot.done = true;

            sim.state.events.lastFired[spot.def.id] = day;
            sim.state.events.pending = new PendingEvent { eventId = spot.def.id, npcId = "", day = day };
            return true;
        }

        // ------------------------------------------------------------------ generation

        static uint Mix(uint h, uint v)
        {
            h ^= v + 0x9E3779B9u + (h << 6) + (h >> 2);
            h ^= h << 13; h ^= h >> 17; h ^= h << 5;
            return h;
        }

        static uint HashText(string s)
        {
            uint h = 2166136261u;
            if (s != null) foreach (char c in s) { h ^= c; h *= 16777619u; }
            return h;
        }

        void Generate(long day, string district)
        {
            spots.Clear();
            var layout = sim.world.layout;
            if (layout == null || sim.content.streetEvents.Count == 0) return;
            BuildCells(district);

            uint state = Mix(Mix(HashText(district), (uint)day), HashText(sim.Player != null ? sim.Player.id : ""));
            Func<float> next = () => { state = Mix(state, 0x85EBCA6Bu); return (state & 0xFFFFFF) / (float)0x1000000; };

            // Candidates: allowed in this district and for this character today.
            var pool = new List<StreetEventDef>();
            foreach (var def in sim.content.streetEvents)
            {
                if (def.districts.Count > 0 && !def.districts.Contains(district)) continue;
                if (def.choices.Count == 0 || !Conditions.Check(sim, def.conditions)) continue;
                pool.Add(def);
            }
            int count = MinPerDay + (int)(next() * (MaxPerDay - MinPerDay + 1));
            for (int i = 0; i < count && pool.Count > 0; i++)
            {
                float total = 0;
                foreach (var d in pool) total += Math.Max(0.01f, d.weight);
                float r = next() * total;
                int pick = pool.Count - 1;
                for (int k = 0; k < pool.Count; k++)
                {
                    r -= Math.Max(0.01f, pool[k].weight);
                    if (r <= 0) { pick = k; break; }
                }
                var def = pool[pick];
                pool.RemoveAt(pick);
                if (!Place(def, next, out float x, out float z)) continue;
                spots.Add(new StreetSpot { index = spots.Count, def = def, x = x, z = z });
            }
        }

        bool Place(StreetEventDef def, Func<float> next, out float x, out float z)
        {
            x = z = 0;
            int w = sim.world.layout.width;
            string[] order = def.zone == "plaza" ? new[] { "plaza", "sidewalk" } : def.zone == "park" ? new[] { "park", "plaza", "sidewalk" } : new[] { "sidewalk", "plaza" };
            foreach (var kind in order)
            {
                if (!cells.TryGetValue(kind, out var list) || list.Count == 0) continue;
                for (int attempt = 0; attempt < 24; attempt++)
                {
                    int cell = list[Math.Min(list.Count - 1, (int)(next() * list.Count))];
                    float cx = cell % w + 0.5f, cz = cell / w + 0.5f;
                    bool clear = true;
                    foreach (var s in spots)
                    {
                        float dx = s.x - cx, dz = s.z - cz;
                        if (dx * dx + dz * dz < 64f) { clear = false; break; }
                    }
                    if (!clear) continue;
                    x = cx; z = cz;
                    return true;
                }
            }
            return false;
        }

        void BuildCells(string district)
        {
            if (cellsDistrict == district) return;
            cellsDistrict = district;
            cells.Clear();
            var layout = sim.world.layout;
            var grid = sim.world.grid;
            int w = layout.width, d = layout.depth;
            // Only the streets of the neighbourhood itself.
            int ax0 = 1, az0 = 1, ax1 = w - 1, az1 = d - 1;
            var sector = layout.sectors.Find(x => x.id == district);
            if (sector != null)
            {
                ax0 = Math.Max(ax0, sector.x); az0 = Math.Max(az0, sector.z);
                ax1 = Math.Min(ax1, sector.x + sector.w); az1 = Math.Min(az1, sector.z + sector.d);
            }
            var kindAt = new byte[w * d];   // 1 sidewalk, 2 plaza, 3 park, 255 blocked
            foreach (var zone in layout.zones)
            {
                byte k = zone.kind == "sidewalk" ? (byte)1 : zone.kind == "plaza" ? (byte)2 : zone.kind == "path" || zone.kind == "lawn" ? (byte)3
                    : zone.kind == "yard" || zone.kind == "dirt" ? (byte)0 : (byte)255;
                if (k == 0) continue;
                for (int z = Math.Max(0, zone.z); z < Math.Min(d, zone.z + zone.d); z++)
                    for (int x = Math.Max(0, zone.x); x < Math.Min(w, zone.x + zone.w); x++)
                    {
                        int i = z * w + x;
                        if (k == 255 || kindAt[i] != 255) kindAt[i] = k;
                    }
            }
            // Keep the doors and what stands on the street clear.
            var blocked = new bool[w * d];
            Action<float, float, int> block = (px, pz, r) =>
            {
                int bx = (int)Math.Floor(px), bz = (int)Math.Floor(pz);
                for (int z = bz - r; z <= bz + r; z++)
                    for (int x = bx - r; x <= bx + r; x++)
                        if (x >= 0 && z >= 0 && x < w && z < d) blocked[z * w + x] = true;
            };
            foreach (var b in layout.buildings) { var o = sim.world.Outside(b.placeId); block(o.x, o.z, 2); }
            foreach (var p in layout.props) block(p.x, p.z, 1);
            foreach (var o in sim.world.objects) block(o.standX, o.standZ, 1);
            block(layout.spawnX, layout.spawnZ, 2);

            string[] names = { "", "sidewalk", "plaza", "park" };
            for (int i = 1; i < names.Length; i++) cells[names[i]] = new List<int>();
            for (int z = az0; z < az1; z++)
                for (int x = ax0; x < ax1; x++)
                {
                    int i = z * w + x;
                    byte k = kindAt[i];
                    if (k == 0 || k == 255 || blocked[i]) continue;
                    if (!grid.Walkable(x, z) || sim.world.PlaceAt(x + 0.5f, z + 0.5f) != null && sim.world.IsIndoors(x + 0.5f, z + 0.5f)) continue;
                    // Not on a cell squeezed between unwalkable ones: the encounter must be reachable from two sides.
                    int open = 0;
                    if (grid.Walkable(x + 1, z)) open++;
                    if (grid.Walkable(x - 1, z)) open++;
                    if (grid.Walkable(x, z + 1)) open++;
                    if (grid.Walkable(x, z - 1)) open++;
                    if (open < 3) continue;
                    cells[names[k]].Add(i);
                }
        }
    }
}
