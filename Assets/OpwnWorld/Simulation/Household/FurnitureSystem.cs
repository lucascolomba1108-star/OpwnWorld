using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class FurnitureDef
    {
        public string id, name;
        public string type = "";               // object type: what it looks like and which activities it offers (see ObjectDef.type)
        public int w = 1, d = 1;               // footprint in cells
        public float price;                    // at price index 1
        public float comfort;                  // added to the comfort of the home while it is placed
        public string room = "Sala";           // group in the shop
        public string desc = "";
    }

    public class FurnitureFile { public List<FurnitureDef> furniture = new List<FurnitureDef>(); }

    /// <summary>A piece the player bought: in storage until it is placed on the floor of the home.</summary>
    public class FurniturePiece
    {
        public string id = "", defId = "";
        public bool placed;
        public int x, z;                       // cell relative to the building origin
        public bool turned;                    // footprint rotated by 90 degrees
        public long boughtDay;
    }

    /// <summary>A piece that came with the home (bed, fridge...) and was moved from its original spot.</summary>
    public class MovedFixture
    {
        public int index;                      // position in the original object list of the building
        public int x, z;
        public bool turned;
        public bool stored;                    // taken off the floor to make room (it still belongs to the home)
    }

    public class FurnitureState
    {
        public string placeId = "";            // the home this layout belongs to
        public List<FurniturePiece> pieces = new List<FurniturePiece>();
        public List<MovedFixture> moved = new List<MovedFixture>();
    }

    /// <summary>One object standing in the player's home, original or bought, as the decorating mode sees it.</summary>
    public class HomeItem
    {
        public string key = "";                // "fix3" for the fourth original object, or the id of a bought piece
        public string type = "", name = "";
        public int x, z, w = 1, d = 1;         // current cell rect relative to the building origin
        public bool turned;
        public bool fixture;                   // came with the home: can be moved or put away, never sold
        public int index = -1;
        public FurniturePiece piece;
        public FurnitureDef def;
        public ObjectDef source;
    }

    /// <summary>
    /// Furnishing the player's home: buying pieces, placing, moving, storing and selling them on the cell grid of the
    /// interior. A piece is a real object of the place: it blocks its cells, can be tapped and offers the activities of
    /// its type (a bathtub brings the relaxing bath home). Placement never closes the way: the door, every room cell
    /// that could be reached and every other piece stay reachable.
    /// The layout is written into the building's object list (the original list is kept and restored), so the
    /// navigation grid, the activities and the 3D builder all read the same data.
    /// </summary>
    public class FurnitureSystem
    {
        readonly Simulation sim;
        public FurnitureSystem(Simulation sim) { this.sim = sim; }

        /// <summary>Share of today's shop price paid back for a used piece.</summary>
        public const float ResaleShare = 0.5f;
        /// <summary>Most comfort that furniture can add to a home.</summary>
        public const float MaxComfort = 0.4f;
        public const int MinAge = 10;

        /// <summary>The interior of a place changed (placeId): the navigation grid is already up to date.</summary>
        public event Action<string> Changed;
        /// <summary>The player asked to arrange furniture on the floor; the key is the piece to pick up ("" = none yet).</summary>
        public event Action<string> EditRequested;

        FurnitureState F => sim.state.furniture;
        public IList<FurniturePiece> Pieces => F.pieces;

        static readonly Dictionary<string, string> TypeNames = new Dictionary<string, string>
        {
            { "bed", "Cama" }, { "fridge", "Geladeira" }, { "table", "Mesa" }, { "shower", "Chuveiro" }, { "sofa", "Sofá" },
            { "desk", "Escrivaninha" }, { "stove", "Fogão" }, { "shelf", "Prateleira" }, { "bookshelf", "Estante" },
            { "chair", "Cadeira" }, { "armchair", "Poltrona" }, { "rug", "Tapete" }, { "plant", "Planta" }, { "lamp", "Luminária" },
            { "nightstand", "Mesa de cabeceira" }, { "crib", "Berço" }, { "computer", "Computador" }, { "tv", "Televisão" },
            { "wardrobe", "Guarda-roupa" }, { "mirror", "Espelho" }, { "kitchen_sink", "Pia da cozinha" }, { "microwave", "Micro-ondas" },
            { "toilet", "Vaso sanitário" }, { "sink", "Pia do banheiro" }, { "bathtub", "Banheira" }, { "washer", "Máquina de lavar" },
            { "clothesline", "Varal" }, { "trash_bin", "Lixeira" }, { "toy_box", "Baú de brinquedos" }, { "pet_bed", "Caminha de pet" },
            { "treadmill", "Esteira" }, { "weights", "Banco com pesos" }, { "exercise_bike", "Bicicleta ergométrica" },
            { "yoga_mat", "Tapete de ioga" }, { "pool_table", "Mesa de sinuca" }, { "arcade", "Fliperama" }, { "crate", "Caixas" },
        };

        /// <summary>Name of an object type for the interface, or null when it has none.</summary>
        public static string TypeName(string type) => type != null && TypeNames.TryGetValue(type, out var n) ? n : null;

        /// <summary>True for types that lie flat on the floor: they can be walked over.</summary>
        public static bool WalkOver(string type) => type == "rug";

        public FurnitureDef Def(FurniturePiece p) => p != null && sim.content.furniture.TryGetValue(p.defId, out var d) ? d : null;

        public FurniturePiece Find(string id)
        {
            foreach (var p in F.pieces) if (p.id == id) return p;
            return null;
        }

        BuildingDef FindBuilding(string placeId)
        {
            if (string.IsNullOrEmpty(placeId)) return null;
            foreach (var d in sim.content.world.districts)
                foreach (var b in d.buildings)
                    if (b.placeId == placeId) return b;
            return null;
        }

        /// <summary>The home whose furniture differs from the original layout right now, or "".</summary>
        public string CustomizedPlace
        {
            get
            {
                var b = FindBuilding(F.placeId);
                return b != null && b.baseObjects != null ? b.placeId : "";
            }
        }

        /// <summary>The player's home as a walkable building, or null (not on any map).</summary>
        public BuildingDef Home { get { EnsureHome(); return FindBuilding(F.placeId); } }

        /// <summary>Keeps the layout tied to the home the player lives in now.</summary>
        void EnsureHome()
        {
            if (sim.Player == null) return;
            string home = sim.housing.PlayerHome ?? "";
            if (F.placeId == home) return;
            if (F.placeId == "" && F.pieces.Count == 0 && F.moved.Count == 0) { F.placeId = home; return; }
            MoveTo(home);
        }

        // ------------------------------------------------------------------ the content's building lists

        /// <summary>
        /// Start of a session: every building goes back to its original objects (another playthrough on the same
        /// content may have changed one), then this save's layout is applied. Runs before the navigation grid is built.
        /// </summary>
        public void Restore()
        {
            foreach (var d in sim.content.world.districts)
                foreach (var b in d.buildings)
                    if (b.baseObjects != null) { b.objects = b.baseObjects; b.baseObjects = null; }
            if (F.placeId != "" && (F.moved.Count > 0 || F.pieces.Exists(p => p.placed))) Write(FindBuilding(F.placeId));
        }

        static List<ObjectDef> BaseOf(BuildingDef b) => b.baseObjects ?? b.objects;

        MovedFixture MovedOf(int index)
        {
            foreach (var m in F.moved) if (m.index == index) return m;
            return null;
        }

        /// <summary>Everything standing in the home right now, originals first.</summary>
        public List<HomeItem> Layout()
        {
            var list = new List<HomeItem>();
            var b = Home;
            if (b == null) return list;
            var basis = BaseOf(b);
            for (int i = 0; i < basis.Count; i++)
            {
                var o = basis[i];
                var m = MovedOf(i);
                if (m != null && m.stored) continue;
                bool turned = m != null && m.turned;
                int w = Math.Max(1, o.w), d = Math.Max(1, o.d);
                list.Add(new HomeItem
                {
                    key = "fix" + i, fixture = true, index = i, source = o, type = o.type, name = TypeName(o.type) ?? "Móvel",
                    x = m != null ? m.x : o.x, z = m != null ? m.z : o.z, w = turned ? d : w, d = turned ? w : d, turned = turned,
                });
            }
            foreach (var p in F.pieces)
            {
                var def = Def(p);
                if (!p.placed || def == null) continue;
                list.Add(new HomeItem
                {
                    key = p.id, piece = p, def = def, type = def.type, name = def.name,
                    x = p.x, z = p.z, w = p.turned ? def.d : def.w, d = p.turned ? def.w : def.d, turned = p.turned,
                });
            }
            return list;
        }

        /// <summary>A placed object or a stored piece by key, or null.</summary>
        public HomeItem Item(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (var it in Layout()) if (it.key == key) return it;
            foreach (var it in StoredFixtures()) if (it.key == key) return it;
            var p = Find(key);
            var def = Def(p);
            if (p == null || def == null) return null;
            return new HomeItem { key = p.id, piece = p, def = def, type = def.type, name = def.name, x = -1, z = -1, w = def.w, d = def.d };
        }

        /// <summary>Original pieces of the home that were put away to make room.</summary>
        public List<HomeItem> StoredFixtures()
        {
            var list = new List<HomeItem>();
            var b = FindBuilding(F.placeId);
            if (b == null) return list;
            var basis = BaseOf(b);
            foreach (var m in F.moved)
            {
                if (!m.stored || m.index < 0 || m.index >= basis.Count) continue;
                var o = basis[m.index];
                list.Add(new HomeItem
                {
                    key = "fix" + m.index, fixture = true, index = m.index, source = o, type = o.type, name = TypeName(o.type) ?? "Móvel",
                    x = -1, z = -1, w = Math.Max(1, o.w), d = Math.Max(1, o.d),
                });
            }
            return list;
        }

        /// <summary>What a home cannot go without: these stay on the floor.</summary>
        public static bool Essential(string type) =>
            type == "bed" || type == "fridge" || type == "stove" || type == "shower" || type == "toilet" || type == "sink" || type == "kitchen_sink";

        /// <summary>Key of the object of the home that covers a map cell, or null.</summary>
        public string KeyAt(string placeId, int cellX, int cellZ)
        {
            var b = Home;
            if (b == null || b.placeId != placeId) return null;
            int x = cellX - b.x, z = cellZ - b.z;
            foreach (var it in Layout())
                if (x >= it.x && x < it.x + it.w && z >= it.z && z < it.z + it.d) return it.key;
            return null;
        }

        void Write(BuildingDef b)
        {
            if (b == null) return;
            if (b.baseObjects == null) b.baseObjects = b.objects;
            var list = new List<ObjectDef>();
            foreach (var it in Layout())
                list.Add(new ObjectDef
                {
                    type = it.type, id = it.fixture ? it.source.id : it.piece.id, x = it.x, z = it.z, w = it.w, d = it.d,
                    owner = it.fixture ? it.source.owner : "", work = it.fixture && it.source.work,
                });
            b.objects = list;
        }

        int batching;

        /// <summary>Writes the layout into the building, refreshes the navigation grid and tells the 3D layer.</summary>
        void Apply()
        {
            if (batching > 0) return;
            var b = FindBuilding(F.placeId);
            if (b == null) return;
            Write(b);
            Published(b.placeId);
        }

        void Published(string placeId)
        {
            if (sim.world != null && sim.world.DistrictOf(placeId) == sim.world.DistrictId)
            {
                sim.world.Reload();
                // Nobody stays inside a piece: the player steps to the nearest free cell.
                var meta = sim.state.meta;
                int px = (int)Math.Floor(meta.posX), pz = (int)Math.Floor(meta.posZ);
                if (meta.hasPos && meta.locationPlaceId == placeId && !sim.world.grid.Walkable(px, pz) && sim.world.grid.NearestWalkable(ref px, ref pz, 4))
                {
                    meta.posX = px + 0.5f; meta.posZ = pz + 0.5f;
                }
            }
            Changed?.Invoke(placeId);
        }

        // ------------------------------------------------------------------ placement rules

        static IEnumerable<KeyValuePair<int, int>> EntryCells(BuildingDef b)
        {
            for (int k = 0; k < Math.Max(1, b.door.width); k++)
            {
                switch ((b.door.side ?? "S").ToUpperInvariant())
                {
                    case "W": yield return new KeyValuePair<int, int>(1, b.door.offset + k); break;
                    case "N": yield return new KeyValuePair<int, int>(b.door.offset + k, b.d - 2); break;
                    case "E": yield return new KeyValuePair<int, int>(b.w - 2, b.door.offset + k); break;
                    default: yield return new KeyValuePair<int, int>(b.door.offset + k, 1); break;
                }
            }
        }

        static bool Inside(BuildingDef b, int x, int z) => x >= 1 && z >= 1 && x <= b.w - 2 && z <= b.d - 2;

        /// <summary>Inner walls take their cells for good.</summary>
        static void MarkWalls(BuildingDef b, bool[] cells)
        {
            foreach (var wl in b.walls) Mark(b, cells, wl.x, wl.z, wl.w, wl.d);
        }

        /// <summary>Cells of the room that can be walked to from the door, given the cells taken by furniture.</summary>
        static bool[] Reach(BuildingDef b, bool[] blocked)
        {
            var reach = new bool[b.w * b.d];
            var queue = new Queue<int>();
            foreach (var e in EntryCells(b))
            {
                if (!Inside(b, e.Key, e.Value)) continue;
                int i = e.Value * b.w + e.Key;
                if (blocked[i] || reach[i]) continue;
                reach[i] = true; queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int x = i % b.w, z = i / b.w;
                for (int k = 0; k < 4; k++)
                {
                    int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = z + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (!Inside(b, nx, nz)) continue;
                    int n = nz * b.w + nx;
                    if (blocked[n] || reach[n]) continue;
                    reach[n] = true; queue.Enqueue(n);
                }
            }
            return reach;
        }

        static void Mark(BuildingDef b, bool[] blocked, int x, int z, int w, int d)
        {
            for (int j = z; j < z + d; j++)
                for (int i = x; i < x + w; i++)
                    if (i >= 0 && j >= 0 && i < b.w && j < b.d) blocked[j * b.w + i] = true;
        }

        /// <summary>Can the piece be used: a free reachable cell on one of its sides (or, for a rug, on it)?</summary>
        static bool Accessible(BuildingDef b, bool[] reach, string type, int x, int z, int w, int d)
        {
            for (int j = z - 1; j <= z + d; j++)
                for (int i = x - 1; i <= x + w; i++)
                {
                    bool inX = i >= x && i < x + w, inZ = j >= z && j < z + d;
                    if (inX && inZ) { if (WalkOver(type) && reach[j * b.w + i]) return true; continue; }
                    if (!inX && !inZ) continue;   // corners do not count
                    if (Inside(b, i, j) && reach[j * b.w + i]) return true;
                }
            return false;
        }

        /// <summary>
        /// May the object stand with its corner at this cell (relative to the building)? The rules: fully inside the
        /// room, on free cells, the entrance stays clear, and nothing that could be reached before becomes unreachable.
        /// </summary>
        public bool CanPlaceAt(string key, int x, int z, bool turned, out string reason)
        {
            reason = "";
            var b = Home;
            var item = Item(key);
            if (b == null) { reason = "Sua casa não fica neste mapa."; return false; }
            if (item == null) { reason = "Móvel indisponível."; return false; }
            if (item.fixture && sim.PlayerIsDependent) { reason = "Esta casa é da sua família: você só pode mudar os seus móveis."; return false; }
            int w = item.w, d = item.d;
            if (turned != item.turned) { int t = w; w = d; d = t; }
            if (x < 1 || z < 1 || x + w > b.w - 1 || z + d > b.d - 1) { reason = "Fica fora do cômodo."; return false; }

            var others = Layout();
            others.RemoveAll(o => o.key == key);
            foreach (var o in others)
                if (x < o.x + o.w && o.x < x + w && z < o.z + o.d && o.z < z + d) { reason = "Já tem " + o.name.ToLowerInvariant() + " aí."; return false; }

            foreach (var wl in b.walls)
                if (x < wl.x + wl.w && wl.x < x + w && z < wl.z + wl.d && wl.z < z + d) { reason = "Tem uma parede aí."; return false; }

            var before = new bool[b.w * b.d];
            MarkWalls(b, before);
            foreach (var o in others) if (!WalkOver(o.type)) Mark(b, before, o.x, o.z, o.w, o.d);
            var after = (bool[])before.Clone();
            bool solid = !WalkOver(item.type);
            if (solid)
            {
                Mark(b, after, x, z, w, d);
                foreach (var e in EntryCells(b))
                    if (e.Key >= x && e.Key < x + w && e.Value >= z && e.Value < z + d) { reason = "Deixe a entrada livre."; return false; }
            }
            var reachBefore = Reach(b, before);
            var reachAfter = Reach(b, after);
            for (int i = 0; i < reachBefore.Length; i++)
                if (reachBefore[i] && !reachAfter[i] && !after[i]) { reason = "Assim a passagem ficaria fechada."; return false; }
            foreach (var o in others)
                if (Accessible(b, reachBefore, o.type, o.x, o.z, o.w, o.d) && !Accessible(b, reachAfter, o.type, o.x, o.z, o.w, o.d))
                {
                    reason = "Assim não daria para chegar em: " + o.name.ToLowerInvariant() + ".";
                    return false;
                }
            if (!Accessible(b, reachAfter, item.type, x, z, w, d)) { reason = "Não daria para chegar até o móvel."; return false; }
            return true;
        }

        /// <summary>Puts a stored piece on the floor, or moves an object that is already there.</summary>
        public ActionResult PlaceAt(string key, int x, int z, bool turned)
        {
            if (!CanPlaceAt(key, x, z, turned, out string reason)) return ActionResult.Fail(reason);
            var item = Item(key);
            if (item.fixture)
            {
                var o = item.source;
                F.moved.RemoveAll(m => m.index == item.index);
                if (x != o.x || z != o.z || turned) F.moved.Add(new MovedFixture { index = item.index, x = x, z = z, turned = turned });
            }
            else
            {
                item.piece.placed = true; item.piece.x = x; item.piece.z = z; item.piece.turned = turned;
            }
            Apply();
            return ActionResult.Ok(item.name + " no lugar.");
        }

        /// <summary>
        /// Finds a spot by itself: against a wall or another piece when possible (the middle of the room for rugs),
        /// away from the door. False when the piece fits nowhere.
        /// </summary>
        public bool FindSpot(string key, out int bestX, out int bestZ, out bool bestTurned)
        {
            bestX = bestZ = 0; bestTurned = false;
            var b = Home;
            var item = Item(key);
            if (b == null || item == null) return false;
            var taken = new bool[b.w * b.d];
            MarkWalls(b, taken);
            foreach (var o in Layout()) if (o.key != key && !WalkOver(o.type)) Mark(b, taken, o.x, o.z, o.w, o.d);   // a rug is nothing to lean on
            float best = float.MinValue;
            bool found = false;
            for (int pass = 0; pass < (item.w == item.d ? 1 : 2); pass++)
            {
                bool turned = pass == 1 ? !item.turned : item.turned;
                int w = pass == 1 ? item.d : item.w, d = pass == 1 ? item.w : item.d;
                for (int z = 1; z + d <= b.d - 1; z++)
                    for (int x = 1; x + w <= b.w - 1; x++)
                    {
                        if (!CanPlaceAt(key, x, z, turned, out _)) continue;
                        // Sides touching a wall or furniture.
                        int touching = 0;
                        for (int i = x; i < x + w; i++)
                        {
                            if (!Inside(b, i, z - 1) || taken[(z - 1) * b.w + i]) touching++;
                            if (!Inside(b, i, z + d) || taken[(z + d) * b.w + i]) touching++;
                        }
                        for (int j = z; j < z + d; j++)
                        {
                            if (!Inside(b, x - 1, j) || taken[j * b.w + x - 1]) touching++;
                            if (!Inside(b, x + w, j) || taken[j * b.w + x + w]) touching++;
                        }
                        float doorDist = float.MaxValue;
                        foreach (var e in EntryCells(b))
                            doorDist = Math.Min(doorDist, Math.Abs(x + w * 0.5f - e.Key - 0.5f) + Math.Abs(z + d * 0.5f - e.Value - 0.5f));
                        float score = (WalkOver(item.type) ? -touching : touching) + Math.Min(doorDist, 6f) * 0.3f - pass * 0.1f;
                        if (score > best) { best = score; bestX = x; bestZ = z; bestTurned = turned; found = true; }
                    }
            }
            return found;
        }

        public ActionResult AutoPlace(string key)
        {
            var item = Item(key);
            if (item == null) return ActionResult.Fail("Móvel indisponível.");
            if (!FindSpot(key, out int x, out int z, out bool turned)) return ActionResult.Fail("Não há espaço livre para " + item.name.ToLowerInvariant() + ". Guarde ou venda outro móvel.");
            return PlaceAt(key, x, z, turned);
        }

        public bool CanStore(string key, out string reason)
        {
            reason = "";
            var item = Item(key);
            if (item == null) { reason = "Móvel indisponível."; return false; }
            if (!item.fixture) return true;
            if (sim.PlayerIsDependent) { reason = "Esta casa é da sua família: você só pode mudar os seus móveis."; return false; }
            if (Essential(item.type)) { reason = "A casa precisa de " + item.name.ToLowerInvariant() + ": dá para mudar de lugar, não para guardar."; return false; }
            return true;
        }

        /// <summary>Takes a piece off the floor; it stays in storage (the home's own pieces too, except the essential ones).</summary>
        public ActionResult Store(string key)
        {
            if (!CanStore(key, out string reason)) return ActionResult.Fail(reason);
            var item = Item(key);
            if (item.fixture)
            {
                if (item.x < 0) return ActionResult.Ok();
                F.moved.RemoveAll(m => m.index == item.index);
                F.moved.Add(new MovedFixture { index = item.index, x = item.source.x, z = item.source.z, stored = true });
                Apply();
                return ActionResult.Ok(item.name + " guardado.");
            }
            var p = Find(key);
            if (!p.placed) return ActionResult.Ok();
            p.placed = false;
            Apply();
            return ActionResult.Ok((Def(p)?.name ?? "Móvel") + " guardado.");
        }

        // ------------------------------------------------------------------ buying and selling

        string StoreId()
        {
            foreach (var p in sim.content.placeList) if (p.type == "furniture_store") return p.id;
            return "";
        }

        public bool CanBuy(FurnitureDef def, out string reason)
        {
            reason = "";
            if (def == null) { reason = "Indisponível"; return false; }
            if (sim.PlayerAge < MinAge) { reason = "A partir de " + MinAge + " anos"; return false; }
            if (sim.PlayerMoney < sim.economy.Price(def.price)) { reason = "Dinheiro insuficiente"; return false; }
            return true;
        }

        /// <summary>Buys a piece: it is delivered to the home's storage, ready to be placed.</summary>
        public ActionResult Buy(FurnitureDef def)
        {
            if (!CanBuy(def, out string reason)) return ActionResult.Fail(reason + ".");
            EnsureHome();
            if (!sim.economy.PlayerPay(sim.economy.Price(def.price), StoreId(), "Móvel: " + def.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            var piece = new FurniturePiece { id = sim.NewId("mob"), defId = def.id, boughtDay = sim.Today };
            F.pieces.Add(piece);
            sim.Player.needs.Add("happiness", 2);
            sim.Log(LogKind.Life, "Você comprou: " + def.name + ".");
            return ActionResult.Ok(def.name + " entregue em casa. Escolha onde colocar.");
        }

        public double ResaleValue(FurniturePiece p)
        {
            var def = Def(p);
            return def == null ? 0 : Math.Round(sim.economy.Price(def.price) * ResaleShare);
        }

        public ActionResult Sell(string key)
        {
            var p = Find(key);
            var def = Def(p);
            if (p == null || def == null) return ActionResult.Fail("Os móveis que vieram com a casa não são seus para vender.");
            double value = ResaleValue(p);
            if (!sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, value, "Venda: " + def.name)) return ActionResult.Fail("A venda não foi concluída.");
            bool wasPlaced = p.placed;
            F.pieces.Remove(p);
            if (wasPlaced) Apply();
            return ActionResult.Ok(def.name + " vendido por " + GameCalendar.Money(value) + ".");
        }

        // ------------------------------------------------------------------ effects

        /// <summary>
        /// Comfort added by the bought pieces standing in the home. The second piece of the same kind counts half, the
        /// third a quarter: a balanced home is more comfortable than a room full of sofas.
        /// </summary>
        public float ComfortBonus()
        {
            var byType = new Dictionary<string, List<float>>();
            foreach (var p in F.pieces)
            {
                var def = Def(p);
                if (!p.placed || def == null || def.comfort <= 0) continue;
                if (!byType.TryGetValue(def.type, out var list)) byType[def.type] = list = new List<float>();
                list.Add(def.comfort);
            }
            float total = 0;
            foreach (var list in byType.Values)
            {
                list.Sort((a, c) => c.CompareTo(a));
                float weight = 1f;
                foreach (float c in list) { total += c * weight; weight *= 0.5f; }
            }
            return Math.Min(MaxComfort, total);
        }

        /// <summary>Floor cells of the home with nothing on them.</summary>
        public int FreeCells()
        {
            var b = Home;
            if (b == null) return 0;
            var taken = new bool[b.w * b.d];
            MarkWalls(b, taken);
            foreach (var o in Layout()) Mark(b, taken, o.x, o.z, o.w, o.d);
            int free = 0;
            for (int z = 1; z <= b.d - 2; z++)
                for (int x = 1; x <= b.w - 2; x++)
                    if (!taken[z * b.w + x]) free++;
            return free;
        }

        // ------------------------------------------------------------------ moving house

        /// <summary>The player changed address (already recorded by the housing system).</summary>
        public void OnPlayerMoved() => EnsureHome();

        /// <summary>
        /// The old home gets its original furniture back; the bought pieces travel to the new one and are placed where
        /// they fit (the rest waits in storage).
        /// </summary>
        void MoveTo(string home)
        {
            var old = FindBuilding(F.placeId);
            string oldId = F.placeId;
            F.moved.Clear();
            foreach (var p in F.pieces) p.placed = false;
            if (old != null && old.baseObjects != null)
            {
                old.objects = old.baseObjects;
                old.baseObjects = null;
                Published(oldId);
            }
            F.placeId = home;
            if (FindBuilding(home) == null || F.pieces.Count == 0) return;
            batching++;
            try { foreach (var p in new List<FurniturePiece>(F.pieces)) AutoPlace(p.id); }
            finally { batching--; }
            if (F.pieces.Exists(p => p.placed)) Apply();
        }

        // ------------------------------------------------------------------ the decorating mode and the phone

        public bool PlayerAtHome => F.placeId != "" && sim.state.meta.locationPlaceId == F.placeId;

        /// <summary>Asks the 3D layer to open the decorating mode, holding the given piece ("" = pick one there).</summary>
        public ActionResult RequestEdit(string key)
        {
            EnsureHome();
            if (Home == null) return ActionResult.Fail("Sua casa não fica neste mapa.");
            if (!PlayerAtHome) return ActionResult.Fail("Vá para casa para arrumar os móveis.");
            if (EditRequested == null) return ActionResult.Fail("A arrumação à mão só existe dentro do jogo 3D.");
            EditRequested(key ?? "");
            return ActionResult.Ok();
        }

        public UiPage Page()
        {
            EnsureHome();
            var page = new UiPage { title = "Casa e móveis" };
            var b = Home;
            page.subtitle = sim.content.PlaceName(F.placeId);
            page.Header("Sua casa");
            page.Stat("Conforto", sim.needs.HomeComfort(sim.Player), Math.Round(sim.needs.HomeComfort(sim.Player) * 100) + "%");
            if (b == null) { page.Text("Esta casa fica fora do mapa: não dá para mobiliar."); return page; }
            float bonus = ComfortBonus();
            page.Row("Móveis comprados", F.pieces.Count.ToString(), bonus > 0 ? "+" + Math.Round(bonus * 100) + "% de conforto" : "");
            page.Row("Espaço livre", FreeCells() + " m²");
            bool home = PlayerAtHome;
            page.Button("Arrumar a casa", home ? "Mover, girar e guardar os móveis tocando neles" : "Só dá para arrumar estando em casa", () => { Notify(RequestEdit("")); return null; }, home);
            page.Button("Loja de móveis", sim.content.furnitureList.Count + " itens · entrega em casa", () => ShopPage());

            var stored = F.pieces.FindAll(p => !p.placed && Def(p) != null);
            var put = StoredFixtures();
            if (stored.Count + put.Count > 0)
            {
                page.Header("Guardados (" + (stored.Count + put.Count) + ")");
                foreach (var fixture in put)
                {
                    var it = fixture;
                    page.Button(it.name, "Da casa · " + it.w + " × " + it.d + " m", () => FixturePage(it.key));
                }
                foreach (var piece in stored)
                {
                    var p = piece;
                    var def = Def(p);
                    page.Button(def.name, Size(def) + " · tocar para escolher o que fazer", () => PiecePage(p.id));
                }
            }
            var placed = F.pieces.FindAll(p => p.placed && Def(p) != null);
            if (placed.Count > 0)
            {
                page.Header("Na casa (" + placed.Count + ")");
                foreach (var piece in placed)
                {
                    var p = piece;
                    var def = Def(p);
                    page.Button(def.name, Size(def) + (def.comfort > 0 ? " · conforto +" + Math.Round(def.comfort * 100) + "%" : ""), () => PiecePage(p.id));
                }
            }
            if (F.pieces.Count == 0) page.Text("Compre móveis na loja e escolha onde colocar cada um. Móveis novos trazem conforto e novas atividades para dentro de casa.");
            return page;
        }

        static string Size(FurnitureDef def) => def.w + " × " + def.d + " m";

        void Notify(ActionResult r) { if (r != null && r.message != "") sim.Notify(r.message); }

        UiPage PiecePage(string id)
        {
            var p = Find(id);
            var def = Def(p);
            if (p == null || def == null) return sim.phone.Open("casa");
            var page = new UiPage { title = def.name, subtitle = p.placed ? "Na casa" : "Guardado" };
            page.rebuild = () => PiecePage(id);
            if (def.desc != "") page.Text(def.desc);
            page.Row("Tamanho", Size(def));
            if (def.comfort > 0) page.Row("Conforto", "+" + Math.Round(def.comfort * 100) + "%");
            bool home = PlayerAtHome;
            page.Button(p.placed ? "Mudar de lugar" : "Escolher o lugar", home ? "Toque no chão da casa para posicionar" : "Só estando em casa", () => { Notify(RequestEdit(id)); return null; }, home);
            if (!p.placed) page.Button("Colocar onde couber", "O jogo escolhe um canto livre", () => { Notify(AutoPlace(id)); return null; });
            else page.Button("Guardar", "Tira do chão e libera o espaço", () => { Notify(Store(id)); return null; });
            page.Button("Vender", "Recebe " + GameCalendar.Money(ResaleValue(p)), () => { Notify(Sell(id)); return null; });
            return page;
        }

        UiPage FixturePage(string key)
        {
            var it = Item(key);
            if (it == null || it.x >= 0) return sim.phone.Open("casa");
            var page = new UiPage { title = it.name, subtitle = "Guardado · veio com a casa" };
            page.rebuild = () => FixturePage(key);
            page.Row("Tamanho", it.w + " × " + it.d + " m");
            bool home = PlayerAtHome;
            page.Button("Escolher o lugar", home ? "Toque no chão da casa para posicionar" : "Só estando em casa", () => { Notify(RequestEdit(key)); return null; }, home);
            page.Button("Colocar onde couber", "O jogo escolhe um canto livre", () => { Notify(AutoPlace(key)); return null; });
            return page;
        }

        UiPage ShopPage()
        {
            var page = new UiPage { title = "Loja de móveis", subtitle = "Saldo: " + GameCalendar.Money(sim.PlayerMoney) };
            page.rebuild = ShopPage;
            var rooms = new List<string>();
            foreach (var def in sim.content.furnitureList) if (!rooms.Contains(def.room)) rooms.Add(def.room);
            foreach (string room in rooms)
            {
                page.Header(room);
                foreach (var d in sim.content.furnitureList)
                {
                    if (d.room != room) continue;
                    var def = d;
                    bool can = CanBuy(def, out string why);
                    string detail = GameCalendar.Money(sim.economy.Price(def.price)) + " · " + Size(def) + (can ? (def.desc != "" ? " · " + def.desc : "") : " · " + why);
                    page.Button(def.name, detail, () => { Notify(Buy(def)); return null; }, can);
                }
            }
            return page;
        }
    }
}
