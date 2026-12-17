using System.Collections.Generic;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Detailed procedural furniture. One entry point, <see cref="Build"/>, creates the visuals of an object inside its
    /// footprint (no colliders, no Interactable: WorldBuilder adds those). Each piece is assembled from smooth cached
    /// meshes (<see cref="DetailMeshes"/>) and merged into one renderer per material (<see cref="MeshBatch"/>).
    /// The pieces themselves live in the partial files under Furniture/.
    /// </summary>
    public static partial class FurnitureBuilder
    {
        /// <summary>
        /// Optional hint: type of the place being furnished ("home", "school", "restaurant"...). Set it before building a
        /// building's objects; it picks context-dependent styles (a "desk" is a pupil's desk in a school, a "table" has
        /// place settings in a restaurant). Leave empty for neutral styles.
        /// </summary>
        public static string PlaceType = "";

        /// <summary>Margin kept free between the geometry and the edge of the footprint.</summary>
        public const float Margin = 0.04f;

        sealed class Info
        {
            public string name;
            public float w, d, height;
            public System.Action<Kit, Ctx> build;
        }

        /// <summary>What a piece builder gets: footprint, owner, accent colour and place type.</summary>
        sealed class Ctx
        {
            public float w, d;
            public string owner, place, raw;
            public Color accent;
            /// <summary>Longer and shorter side of the footprint.</summary>
            public float L => Mathf.Max(w, d);
            public float S => Mathf.Min(w, d);
            public bool School => place == "school" || place == "private_school" || place == "college";
            public bool Eatery => WorldBuilder.IsFoodService(place) || place == "mall";
            public bool Market => place == "supermarket";
            public bool Medical => place == "hospital" || place == "clinic" || place == "health_post" || place == "vet";
            public bool Office => place == "office_law" || place == "tech" || place == "transport" || place == "realestate" || place == "bank";
        }

        static readonly Dictionary<string, Info> Table = new Dictionary<string, Info>();
        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>();
        static readonly List<string> TypeList = new List<string>();

        /// <summary>Every furniture type implemented (canonical names; see <see cref="IsKnown"/> for accepted aliases).</summary>
        public static readonly string[] Types;

        static void Def(string name, float w, float d, float height, System.Action<Kit, Ctx> build, params string[] aliases)
        {
            Table[name] = new Info { name = name, w = w, d = d, height = height, build = build };
            TypeList.Add(name);
            Aliases[Squash(name)] = name;
            foreach (var a in aliases) Aliases[Squash(a)] = name;
        }

        static FurnitureBuilder()
        {
            // The twelve original types.
            Def("bed", 1, 2, 0.95f, Bed);
            Def("fridge", 1, 1, 1.85f, Fridge, "refrigerator");
            Def("table", 1, 1, 0.85f, Table_, "dining_table");
            Def("shower", 1, 1, 2.05f, Shower);
            Def("sofa", 2, 1, 0.9f, Sofa, "couch");
            Def("desk", 1, 1, 1.1f, Desk, "school_desk", "student_desk");
            Def("stove", 1, 1, 1.95f, Stove, "cooker", "oven");
            Def("shelf", 2, 1, 1.6f, Gondola, "gondola", "market_shelf");
            Def("checkout", 1, 2, 1.3f, Checkout, "cashier");
            Def("counter", 1, 2, 1.3f, Counter, "shop_counter");
            Def("board", 3, 1, 2.15f, Board, "blackboard", "chalkboard");
            Def("bookshelf", 1, 2, 1.95f, Bookshelf, "bookcase", "library");
            // New types.
            Def("chair", 1, 1, 0.9f, DiningChair, "dining_chair");
            Def("armchair", 1, 1, 0.95f, Armchair);
            Def("rug", 2, 2, 0.1f, Rug, "carpet");
            Def("plant", 1, 1, 1.4f, PlantPot, "potted_plant");
            Def("lamp", 1, 1, 1.7f, FloorLamp, "floor_lamp");
            Def("teacher_desk", 2, 1, 0.95f, TeacherDesk);
            Def("nightstand", 1, 1, 0.95f, Nightstand, "bedside_table");
            Def("crate", 1, 1, 0.75f, Crates, "box", "boxes");
            // Home: nursery, living room, kitchen, bathroom, laundry, pets and toys.
            Def("crib", 1, 2, 1.1f, Crib, "cot", "baby_bed");
            Def("computer", 1, 1, 1.25f, Computer, "pc", "workstation", "desktop");
            Def("tv", 2, 1, 1.2f, Tv, "television", "tv_stand");
            Def("wardrobe", 2, 1, 2.0f, Wardrobe, "closet", "armoire");
            Def("mirror", 1, 1, 1.75f, Mirror, "standing_mirror", "floor_mirror");
            Def("kitchen_sink", 2, 1, 1.3f, KitchenSink, "kitchen_counter");
            Def("microwave", 1, 1, 1.25f, Microwave, "microwave_oven");
            Def("toilet", 1, 1, 0.95f, Toilet, "wc", "toilet_bowl");
            Def("sink", 1, 1, 1.5f, BathSink, "basin", "washbasin", "bathroom_sink", "vanity");
            Def("bathtub", 2, 1, 0.8f, Bathtub, "bath", "tub");
            Def("washer", 1, 1, 1.0f, Washer, "washing_machine");
            Def("clothesline", 2, 1, 1.95f, Clothesline, "clothes_line", "laundry_line");
            Def("trash_bin", 1, 1, 0.95f, TrashBin, "trash", "bin", "garbage", "trash_can", "waste_bin", "dustbin");
            Def("toy_box", 1, 1, 0.8f, ToyBox, "toy_chest");
            Def("pet_bed", 1, 1, 0.55f, PetBed, "dog_bed", "cat_bed");
            // Commercial and public.
            Def("treadmill", 1, 2, 1.4f, Treadmill, "running_machine");
            Def("weights", 2, 1, 1.2f, Weights, "weight_bench", "dumbbells", "free_weights", "weight_rack");
            Def("exercise_bike", 1, 1, 1.35f, ExerciseBike, "bike", "stationary_bike", "spin_bike");
            Def("yoga_mat", 1, 2, 0.3f, YogaMat, "mat", "exercise_mat");
            Def("bar_counter", 3, 1, 1.3f, BarCounter, "bar", "bartop");
            Def("bar_stool", 1, 1, 1.0f, BarStool, "stool");
            Def("pool_table", 3, 2, 0.95f, PoolTable, "billiards", "billiard_table", "snooker_table");
            Def("arcade", 1, 1, 1.9f, Arcade, "arcade_machine", "game_machine");
            Def("stage", 4, 2, 1.0f, Stage, "podium");
            Def("salon_chair", 1, 1, 1.15f, SalonChair, "barber_chair", "hairdresser_chair");
            Def("hospital_bed", 1, 2, 1.2f, HospitalBed, "patient_bed", "medical_bed");
            Def("exam_table", 1, 2, 1.0f, ExamTable, "examination_table", "exam_bed", "exam_couch");
            Def("atm", 1, 1, 1.85f, Atm, "cash_machine", "cashpoint");
            Def("vending_machine", 1, 1, 1.9f, VendingMachine, "vending", "snack_machine", "drinks_machine");
            Def("display_case", 2, 1, 1.15f, DisplayCase, "showcase", "glass_case", "display_counter");
            Def("clothes_rack", 2, 1, 1.65f, ClothesRack, "garment_rack", "clothing_rack", "rack");
            Def("cinema_seat", 1, 1, 1.15f, CinemaSeat, "theater_seat", "cinema_chair", "movie_seat");
            Def("cinema_screen", 4, 1, 2.6f, CinemaScreen, "movie_screen", "projection_screen");
            Def("locker", 1, 1, 1.9f, Locker, "lockers", "gym_locker");
            Types = TypeList.ToArray();
        }

        static string Squash(string type)
        {
            if (string.IsNullOrEmpty(type)) return "";
            var sb = new System.Text.StringBuilder(type.Length);
            foreach (char c in type)
                if (c != '_' && c != '-' && c != ' ') sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }

        /// <summary>Canonical name of a type or alias ("washing_machine" -> "washer"), or null when unknown.</summary>
        public static string Canonical(string type) => Aliases.TryGetValue(Squash(type), out var name) ? name : null;

        /// <summary>True when <see cref="Build"/> has a dedicated model for this type (or alias).</summary>
        public static bool IsKnown(string type) => Canonical(type) != null;

        /// <summary>Height in metres of the tap target for a type (unknown types get the height of the fallback crates).</summary>
        public static float Height(string type)
        {
            string name = Canonical(type);
            return name != null ? Table[name].height : Table["crate"].height;
        }

        /// <summary>Usual footprint of a type in cells (x = width, y = depth). Other sizes are accepted by <see cref="Build"/>.</summary>
        public static Vector2 DefaultSize(string type)
        {
            string name = Canonical(type);
            return name != null ? new Vector2(Table[name].w, Table[name].d) : Vector2.one;
        }

        // Square appliances normally face -Z. Expose their front when a wall or another unit blocks it.
        public static void OrientAppliance(Transform root, OpwnWorld.Sim.BuildingDef building, OpwnWorld.Sim.ObjectDef item)
        {
            bool audience = item.type == "cinema_seat" || (PlaceType == "parliament" && item.type == "chair");
            bool lounge = item.type == "sofa" || item.type == "armchair";
            if (audience || lounge || item.type == "chair" || item.type == "tv")
            {
                float x = item.x + item.w*.5f, z = item.z + item.d*.5f;
                float dx = building.w*.5f-x, dz = building.d*.5f-z, best = float.MaxValue;
                foreach (var other in building.objects)
                {
                    bool match = audience ? other.type=="stage" || other.type=="cinema_screen" || other.type=="teacher_desk"
                        : lounge ? other.type=="tv" || (item.type=="armchair" && other.type=="sofa")
                        : item.type=="tv" ? other.type=="sofa"
                        : other.type=="table" || other.type=="desk" || other.type=="computer";
                    if (!match) continue;
                    float a = other.x+other.w*.5f-x, b = other.z+other.d*.5f-z;
                    if (a*a+b*b >= best) continue;
                    best = a*a+b*b;
                    dx = a;
                    dz = b;
                }
                // LongFrame already turns deep pieces. Only reverse them within their original cells.
                float turn = item.w!=item.d ? ((item.w>item.d ? dz : dx)>0 ? 180 : 0)
                    : Mathf.Abs(dx)>Mathf.Abs(dz) ? (dx>0 ? -90 : 90) : dz>0 ? 180 : 0;
                root.localRotation = Quaternion.Euler(0,turn,0);
                return;
            }
            if (item.w != 1 || item.d != 1 || (item.type != "fridge" && item.type != "stove")) return;
            bool Free(int x,int z)
            {
                if (x < 1 || z < 1 || x >= building.w-1 || z >= building.d-1) return false;
                foreach (var wall in building.walls)
                    if (x>=wall.x && x<wall.x+wall.w && z>=wall.z && z<wall.z+wall.d) return false;
                foreach (var other in building.objects)
                    if (x>=other.x && x<other.x+other.w && z>=other.z && z<other.z+other.d) return false;
                return true;
            }
            if (Free(item.x,item.z-1)) return;
            float yaw = Free(item.x-1,item.z) ? 90 : Free(item.x+1,item.z) ? -90 : 180;
            root.localRotation = Quaternion.Euler(0,yaw,0);
        }

        /// <summary>
        /// Builds the visuals of one object under <paramref name="root"/>, which sits on the floor at the centre of the
        /// object's cells (+Z north, +X east). <paramref name="w"/> x <paramref name="d"/> is the footprint in metres;
        /// all geometry stays inside it. The seed (use the object's world position) picks colours and variations.
        /// Unknown types become a small pile of crates.
        /// </summary>
        public static void Build(Transform root, string type, float w, float d, string owner, Color accent, float seedX, float seedZ)
        {
            if (root == null) return;
            w = Mathf.Max(0.6f, w); d = Mathf.Max(0.6f, d);
            string name = Canonical(type) ?? "crate";
            var batch = new MeshBatch();
            var kit = new Kit(batch, seedX, seedZ);
            var ctx = new Ctx { raw = Squash(type), w = w, d = d, owner = owner ?? "", place = PlaceType ?? "", accent = accent };
#if OPWN_SCENE_EXPORT
            Table[name].build(kit, ctx);
#else
            try { Table[name].build(kit, ctx); }
            catch (System.Exception)
            {
                // Never let one odd footprint break the world: fall back to a plain box.
                batch = new MeshBatch();
                kit = new Kit(batch, seedX, seedZ);
                kit.Box(new Vector3(0f, 0f, 0f), w - 0.24f, 0.6f, d - 0.24f, Surfaces.Paper(Pal.Cardboard));
            }
#endif
            batch.Flush(root, name);
            kit.FlushTexts(root);
        }

        /// <summary>
        /// Enters the usual frame of a piece: its long side along X, its back at +Z. A piece wider than deep keeps its
        /// back to the north; a deeper one is turned so its back is to the east. Either way the front faces the camera.
        /// </summary>
        static Kit.Scope LongFrame(Kit k, Ctx c) => k.At(Vector3.zero, c.w >= c.d ? 0f : 90f);

        /// <summary>Frame for beds: length along Z with the head at +Z (north), or turned so the head is to the east.</summary>
        static Kit.Scope BedFrame(Kit k, Ctx c) => k.At(Vector3.zero, c.d >= c.w ? 0f : 90f);
    }
}
