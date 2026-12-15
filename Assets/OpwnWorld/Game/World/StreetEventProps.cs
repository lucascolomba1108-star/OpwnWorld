using OpwnWorld.Sim;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>The floating "!" above a street encounter: bobs and always faces the camera.</summary>
    public class StreetBob : MonoBehaviour
    {
        public float baseY = 2f, phase;
        void Update()
        {
            var t = transform;
            t.localPosition = new Vector3(0f, baseY + Mathf.Sin(Time.time * 2.6f + phase) * 0.08f, 0f);
            t.rotation = CharacterModel.BillboardRotation;
        }
    }

    /// <summary>What stands on the pavement for each kind of street encounter (see street.json, field "marker").</summary>
    public static class StreetEventProps
    {

        static readonly Color Wood = MaterialCache.Hex("#B98A5E"), WoodDark = MaterialCache.Hex("#7A5638"), Metal = MaterialCache.Hex("#6B7280"),
            Dark = MaterialCache.Hex("#2E3138"), White = MaterialCache.Hex("#F5F2EA"), Gold = MaterialCache.Hex("#E3B94A"), Red = MaterialCache.Hex("#D2564C"),
            Blue = MaterialCache.Hex("#4F86C6"), Green = MaterialCache.Hex("#6BAF6A"), Orange = MaterialCache.Hex("#F08A3C"), Yellow = MaterialCache.Hex("#F6D04D"),
            Leather = MaterialCache.Hex("#6E4630"), Grey = MaterialCache.Hex("#9AA0A8"), Soil = MaterialCache.Hex("#6A4B36"), Pink = MaterialCache.Hex("#E79AB4");

        static GameObject Box(Transform p, string n, float x, float y, float z, float sx, float sy, float sz, Color c, float r = 0.02f) =>
            Prims.RoundedCube(p, n, new Vector3(x, y, z), new Vector3(sx, sy, sz), Mathf.Min(r, Mathf.Min(sx, Mathf.Min(sy, sz)) * 0.45f), c);

        static GameObject Wheel(Transform p, float x, float y, float z, float dia, float thick, Color c, bool flat = false)
        {
            var w = Prims.Cylinder(p, "Wheel", new Vector3(x, y, z), dia, thick, c, false, 14);
            if (!flat) w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            return w;
        }

        static CharacterModel Person(Transform p, int seed, float x, float z, int age, CharacterPose pose, float yaw = 180f)
        {
            var look = new Appearance { skin = seed % 6, hair = (seed / 6) % 6, hairStyle = (seed / 36) % 8, shirt = (seed / 5) % 8, pants = (seed / 11) % 6 };
            var holder = Prims.Empty(p, "Person", new Vector3(x, 0f, z)).transform;
            var model = CharacterModel.Create(holder, look, seed % 2 == 0 ? Gender.Female : Gender.Male, age);
            model.faceCameraWhenIdle = false;
            model.SetPose(pose);
            model.Face(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward);
            return model;
        }

        /// <summary>Builds one encounter at a world position and returns its tap target.</summary>
        public static Interactable Build(Transform parent, string marker, int index, Vector3 position)
        {
            var go = Prims.Empty(parent, "Street_" + marker, position);
            var t = go.transform;
            int seed = Mathf.Abs(Mathf.FloorToInt(position.x * 31f + position.z * 17f)) + index * 7 + 3;
            float top = 1.2f;   // where the "!" floats
            Vector3 size = new Vector3(1.3f, 1.5f, 1.3f);
            switch (marker)
            {
                case "wallet":
                    Box(t, "Wallet", 0f, 0.03f, 0f, 0.24f, 0.05f, 0.17f, Leather);
                    Box(t, "Bill", 0.06f, 0.06f, 0.02f, 0.2f, 0.01f, 0.09f, Green, 0.002f).transform.localRotation = Quaternion.Euler(0f, 24f, 0f);
                    Box(t, "Card", -0.1f, 0.015f, 0.14f, 0.12f, 0.01f, 0.08f, Blue, 0.002f).transform.localRotation = Quaternion.Euler(0f, -30f, 0f);
                    top = 0.75f; size = new Vector3(1.0f, 0.9f, 1.0f);
                    break;
                case "coin":
                    Prims.Cylinder(t, "Coin", new Vector3(0f, 0.015f, 0f), 0.12f, 0.02f, Gold, false, 14);
                    Prims.Cylinder(t, "Shine", new Vector3(0f, 0.027f, 0f), 0.07f, 0.006f, MaterialCache.Hex("#FFF0B0"), false, 12);
                    top = 0.7f; size = new Vector3(0.9f, 0.9f, 0.9f);
                    break;
                case "umbrella":
                    Box(t, "Canopy", 0f, 0.07f, 0f, 0.14f, 0.12f, 0.8f, Red, 0.05f).transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                    Box(t, "Handle", -0.27f, 0.05f, -0.39f, 0.04f, 0.04f, 0.2f, WoodDark).transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                    Box(t, "Tip", 0.26f, 0.05f, 0.37f, 0.025f, 0.025f, 0.12f, Metal).transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
                    top = 0.8f; size = new Vector3(1.1f, 0.9f, 1.1f);
                    break;
                case "musician":
                {
                    Person(t, seed, 0f, 0.15f, 24 + seed % 30, CharacterPose.Talk);
                    // Open instrument case with coins, a small amplifier and a guitar leaning on it.
                    Box(t, "Case", 0.1f, 0.05f, -0.55f, 0.8f, 0.09f, 0.32f, Dark, 0.03f);
                    Box(t, "Lining", 0.1f, 0.1f, -0.55f, 0.72f, 0.02f, 0.25f, Red, 0.005f);
                    for (int i = 0; i < 5; i++) Prims.Cylinder(t, "Coin", new Vector3(-0.15f + i * 0.11f, 0.118f, -0.55f + (i % 2) * 0.06f), 0.05f, 0.01f, Gold, false, 8);
                    Box(t, "Amp", -0.62f, 0.2f, 0.25f, 0.34f, 0.4f, 0.24f, Dark, 0.03f);
                    Box(t, "Grille", -0.62f, 0.2f, 0.125f, 0.26f, 0.28f, 0.01f, Grey, 0.004f);
                    var body = Prims.Sphere(t, "GuitarBody", new Vector3(-0.62f, 0.56f, 0.02f), new Vector3(0.34f, 0.42f, 0.1f), Wood);
                    body.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    Box(t, "GuitarNeck", -0.62f, 0.98f, 0.12f, 0.05f, 0.5f, 0.03f, WoodDark).transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
                    top = 2.05f; size = new Vector3(1.8f, 1.9f, 1.6f);
                    break;
                }
                case "stand":
                {
                    Color cloth = seed % 3 == 0 ? Yellow : seed % 3 == 1 ? Blue : Pink;
                    Person(t, seed, 0f, 0.55f, seed % 2 == 0 ? 9 + seed % 4 : 30 + seed % 30, CharacterPose.Wave);
                    Box(t, "Top", 0f, 0.72f, 0f, 1.2f, 0.05f, 0.6f, Wood);
                    Box(t, "Cloth", 0f, 0.45f, -0.3f, 1.2f, 0.56f, 0.02f, cloth, 0.008f);
                    for (int sx = -1; sx <= 1; sx += 2) for (int sz = -1; sz <= 1; sz += 2) Box(t, "Leg", sx * 0.54f, 0.35f, sz * 0.25f, 0.06f, 0.7f, 0.06f, WoodDark);
                    // Goods: a jug, cups and a few boxes.
                    Prims.Cylinder(t, "Jug", new Vector3(-0.35f, 0.88f, 0f), 0.16f, 0.26f, MaterialCache.Hex("#F3E38A"), false, 12);
                    for (int i = 0; i < 4; i++) Prims.Cylinder(t, "Cup", new Vector3(-0.08f + i * 0.13f, 0.8f, -0.12f), 0.07f, 0.1f, White, false, 10);
                    Box(t, "Goods", 0.4f, 0.82f, 0.08f, 0.26f, 0.14f, 0.22f, Orange);
                    Box(t, "Goods2", 0.38f, 0.94f, 0.08f, 0.18f, 0.1f, 0.16f, Green);
                    // Sign on two poles.
                    Box(t, "PoleL", -0.56f, 1.2f, 0.26f, 0.04f, 0.95f, 0.04f, WoodDark);
                    Box(t, "PoleR", 0.56f, 1.2f, 0.26f, 0.04f, 0.95f, 0.04f, WoodDark);
                    Box(t, "Sign", 0f, 1.58f, 0.26f, 1.2f, 0.26f, 0.04f, White);
                    Box(t, "SignBand", 0f, 1.58f, 0.235f, 1.0f, 0.1f, 0.012f, cloth, 0.004f);
                    top = 2.1f; size = new Vector3(1.7f, 1.9f, 1.6f);
                    break;
                }
                case "cart":
                {
                    Color body = seed % 2 == 0 ? Red : Blue;
                    Person(t, seed, -0.2f, 0.6f, 28 + seed % 30, CharacterPose.Stand);
                    Box(t, "Body", 0f, 0.62f, 0f, 1.1f, 0.6f, 0.62f, White, 0.05f);
                    Box(t, "Band", 0f, 0.5f, -0.315f, 1.1f, 0.2f, 0.012f, body, 0.004f);
                    Box(t, "Counter", 0f, 0.94f, 0f, 1.18f, 0.04f, 0.7f, Grey);
                    Wheel(t, -0.3f, 0.2f, -0.34f, 0.4f, 0.06f, Dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Wheel(t, -0.3f, 0.2f, 0.34f, 0.4f, 0.06f, Dark).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    Box(t, "Foot", 0.42f, 0.16f, 0f, 0.06f, 0.32f, 0.06f, Metal);
                    Box(t, "Handle", 0.66f, 0.86f, 0f, 0.04f, 0.04f, 0.6f, Metal);
                    Box(t, "Pole", 0.3f, 1.5f, 0f, 0.04f, 1.1f, 0.04f, Metal);
                    Prims.Cone(t, "Parasol", new Vector3(0.3f, 1.95f, 0f), 1.7f, 0.36f, body, 10);
                    Prims.Cylinder(t, "Pot", new Vector3(-0.25f, 1.02f, 0f), 0.24f, 0.14f, Metal, false, 12);
                    for (int i = 0; i < 3; i++) Prims.Cylinder(t, "Bottle", new Vector3(0.05f + i * 0.1f, 1.06f, -0.2f), 0.06f, 0.2f, i == 1 ? Yellow : Red, false, 8);
                    top = 2.5f; size = new Vector3(1.9f, 2.2f, 1.8f);
                    break;
                }
                case "dog":
                {
                    Color fur = seed % 3 == 0 ? MaterialCache.Hex("#C8935A") : seed % 3 == 1 ? MaterialCache.Hex("#F0E6D2") : MaterialCache.Hex("#6B5648");
                    Prims.Sphere(t, "Body", new Vector3(0f, 0.36f, 0f), new Vector3(0.3f, 0.3f, 0.62f), fur);
                    Prims.Sphere(t, "Head", new Vector3(0f, 0.56f, -0.33f), new Vector3(0.26f, 0.25f, 0.28f), fur);
                    Prims.Sphere(t, "Snout", new Vector3(0f, 0.52f, -0.48f), new Vector3(0.13f, 0.11f, 0.16f), MaterialCache.Shade(fur, 1.1f));
                    Prims.Sphere(t, "Nose", new Vector3(0f, 0.54f, -0.56f), new Vector3(0.05f, 0.04f, 0.04f), Dark);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Prims.Sphere(t, "Ear", new Vector3(s * 0.11f, 0.64f, -0.28f), new Vector3(0.08f, 0.16f, 0.1f), MaterialCache.Shade(fur, 0.75f));
                        Prims.Sphere(t, "Eye", new Vector3(s * 0.065f, 0.6f, -0.44f), new Vector3(0.035f, 0.035f, 0.03f), Dark);
                        Box(t, "LegF", s * 0.09f, 0.12f, -0.2f, 0.07f, 0.26f, 0.07f, fur, 0.03f);
                        Box(t, "LegB", s * 0.09f, 0.12f, 0.2f, 0.07f, 0.26f, 0.07f, fur, 0.03f);
                    }
                    Box(t, "Tail", 0f, 0.5f, 0.36f, 0.05f, 0.05f, 0.22f, fur, 0.02f).transform.localRotation = Quaternion.Euler(-50f, 0f, 0f);
                    Box(t, "Collar", 0f, 0.47f, -0.24f, 0.2f, 0.04f, 0.2f, Red, 0.015f);
                    Prims.Cylinder(t, "Tag", new Vector3(0f, 0.42f, -0.34f), 0.05f, 0.01f, Gold, false, 8).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    top = 1.25f; size = new Vector3(1.1f, 1.1f, 1.2f);
                    break;
                }
                case "cat":
                {
                    // A post with the "lost cat" poster.
                    Box(t, "Post", 0f, 0.7f, 0f, 0.1f, 1.4f, 0.1f, WoodDark);
                    Box(t, "Paper", 0f, 1.05f, -0.06f, 0.42f, 0.54f, 0.012f, White, 0.004f);
                    Prims.Sphere(t, "CatHead", new Vector3(0f, 1.12f, -0.07f), new Vector3(0.2f, 0.18f, 0.02f), Grey);
                    Box(t, "EarL", -0.07f, 1.22f, -0.07f, 0.06f, 0.08f, 0.012f, Grey, 0.004f);
                    Box(t, "EarR", 0.07f, 1.22f, -0.07f, 0.06f, 0.08f, 0.012f, Grey, 0.004f);
                    Box(t, "Line1", 0f, 0.93f, -0.07f, 0.3f, 0.03f, 0.006f, Dark, 0.002f);
                    Box(t, "Line2", 0f, 0.87f, -0.07f, 0.24f, 0.025f, 0.006f, Dark, 0.002f);
                    for (int i = 0; i < 5; i++) Box(t, "Tab", -0.16f + i * 0.08f, 0.76f, -0.07f, 0.06f, 0.1f, 0.006f, White, 0.002f);
                    top = 1.9f; size = new Vector3(1.0f, 1.7f, 1.0f);
                    break;
                }
                case "child":
                    Person(t, seed, 0f, 0f, 4 + seed % 2, CharacterPose.SadSlump);
                    Prims.Sphere(t, "Balloon", new Vector3(0.3f, 0.12f, -0.25f), new Vector3(0.22f, 0.22f, 0.22f), Red);
                    top = 1.5f; size = new Vector3(1.1f, 1.4f, 1.1f);
                    break;
                case "person":
                {
                    var m = Person(t, seed, 0f, 0f, 22 + seed % 40, CharacterPose.Wave);
                    // Folding table with leaflets beside them.
                    Box(t, "Table", 0.7f, 0.7f, 0f, 0.6f, 0.04f, 0.45f, White);
                    Box(t, "LegA", 0.5f, 0.35f, 0f, 0.04f, 0.7f, 0.36f, Metal);
                    Box(t, "LegB", 0.9f, 0.35f, 0f, 0.04f, 0.7f, 0.36f, Metal);
                    Box(t, "Leaflets", 0.62f, 0.74f, -0.05f, 0.2f, 0.04f, 0.26f, seed % 2 == 0 ? Green : Orange, 0.005f);
                    Box(t, "Clipboard", 0.84f, 0.73f, 0.02f, 0.2f, 0.02f, 0.28f, WoodDark, 0.005f);
                    Box(t, "Sheet", 0.84f, 0.745f, 0.02f, 0.17f, 0.006f, 0.24f, White, 0.002f);
                    top = m.Height + 0.45f; size = new Vector3(1.8f, 1.9f, 1.2f);
                    break;
                }
                case "group":
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 2.1f + 0.4f;
                        Person(t, seed + i * 13, Mathf.Sin(a) * 0.75f, Mathf.Cos(a) * 0.75f, 14 + (seed + i * 5) % 18, i == 0 ? CharacterPose.Celebrate : i == 1 ? CharacterPose.Talk : CharacterPose.Stand, a * Mathf.Rad2Deg + 180f);
                    }
                    Box(t, "Board", 0f, 0.09f, 0f, 0.2f, 0.025f, 0.72f, Orange, 0.01f);
                    for (int s = -1; s <= 1; s += 2) for (int e = -1; e <= 1; e += 2)
                        Prims.Cylinder(t, "BoardWheel", new Vector3(s * 0.08f, 0.04f, e * 0.25f), 0.07f, 0.04f, White, false, 8).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    top = 2.15f; size = new Vector3(2.4f, 1.9f, 2.4f);
                    break;
                }
                case "chalk":
                {
                    Color[] chalk = { Yellow, Pink, Blue, Green, Orange, White };
                    // Hopscotch squares, a sun and a flower drawn flat on the pavement.
                    for (int i = 0; i < 5; i++)
                        Box(t, "Square", (i % 2 == 0 ? 0f : (i % 4 == 1 ? -0.2f : 0.2f)) - 0.5f, 0.006f, -0.7f + i * 0.34f, 0.3f, 0.006f, 0.3f, chalk[i % chalk.Length], 0.002f);
                    Prims.Cylinder(t, "Sun", new Vector3(0.45f, 0.006f, 0.35f), 0.42f, 0.006f, Yellow, false, 14);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        Box(t, "Ray", 0.45f + Mathf.Sin(a) * 0.34f, 0.006f, 0.35f + Mathf.Cos(a) * 0.34f, 0.04f, 0.006f, 0.16f, Orange, 0.002f).transform.localRotation = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                    }
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 0.4f;
                        Prims.Cylinder(t, "Petal", new Vector3(0.4f + Mathf.Sin(a) * 0.13f, 0.006f, -0.45f + Mathf.Cos(a) * 0.13f), 0.16f, 0.006f, Pink, false, 10);
                    }
                    Prims.Cylinder(t, "Core", new Vector3(0.4f, 0.009f, -0.45f), 0.12f, 0.006f, Yellow, false, 10);
                    Box(t, "ChalkBox", -0.05f, 0.04f, -0.2f, 0.2f, 0.07f, 0.12f, WoodDark);
                    for (int i = 0; i < 4; i++) Box(t, "Stick", -0.11f + i * 0.04f, 0.085f, -0.2f, 0.025f, 0.025f, 0.09f, chalk[i], 0.008f);
                    top = 0.85f; size = new Vector3(1.9f, 0.8f, 1.9f);
                    break;
                }
                case "box":
                {
                    // A wooden box on a stool, with things spilling out.
                    Box(t, "Crate", 0f, 0.3f, 0f, 0.6f, 0.34f, 0.42f, Wood, 0.02f);
                    Box(t, "Inside", 0f, 0.46f, 0f, 0.52f, 0.03f, 0.34f, WoodDark, 0.005f);
                    Box(t, "LegL", -0.24f, 0.07f, 0f, 0.06f, 0.14f, 0.36f, WoodDark);
                    Box(t, "LegR", 0.24f, 0.07f, 0f, 0.06f, 0.14f, 0.36f, WoodDark);
                    Color[] spine = { Red, Blue, Green, Yellow, Orange };
                    for (int i = 0; i < 6; i++) Box(t, "Book", -0.2f + i * 0.08f, 0.56f, 0f, 0.06f, 0.2f + (i % 3) * 0.03f, 0.26f, spine[(seed + i) % spine.Length], 0.008f);
                    for (int i = 0; i < 4; i++) Prims.Sphere(t, "Fruit", new Vector3(0.45f + (i % 2) * 0.16f, 0.07f, -0.3f + i * 0.14f), new Vector3(0.13f, 0.13f, 0.13f), i % 2 == 0 ? Orange : Red);
                    top = 1.25f; size = new Vector3(1.3f, 1.1f, 1.2f);
                    break;
                }
                case "table":
                {
                    Person(t, seed, 0f, 0.62f, 62 + seed % 16, CharacterPose.Sit);
                    Box(t, "Top", 0f, 0.7f, 0f, 0.7f, 0.05f, 0.7f, Grey, 0.02f);
                    Prims.Cylinder(t, "Column", new Vector3(0f, 0.35f, 0f), 0.14f, 0.7f, Grey, false, 10);
                    for (int i = 0; i < 16; i++)
                        if ((i / 4 + i % 4) % 2 == 0) Box(t, "Sq", -0.21f + (i % 4) * 0.14f, 0.728f, -0.21f + (i / 4) * 0.14f, 0.14f, 0.006f, 0.14f, Dark, 0.002f);
                    for (int i = 0; i < 6; i++)
                        Prims.Cylinder(t, "Piece", new Vector3(-0.21f + (i % 4) * 0.14f, 0.77f, i < 4 ? -0.21f : 0.21f), 0.05f, 0.09f, i % 2 == 0 ? White : Dark, false, 8);
                    Prims.Cylinder(t, "StoolA", new Vector3(0f, 0.22f, -0.62f), 0.34f, 0.44f, Grey, false, 12);
                    Prims.Cylinder(t, "StoolB", new Vector3(0f, 0.22f, 0.62f), 0.34f, 0.44f, Grey, false, 12);
                    top = 1.75f; size = new Vector3(1.4f, 1.6f, 2.0f);
                    break;
                }
                case "works":
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float x = -0.7f + i * 0.7f, z = i == 1 ? -0.55f : -0.35f;
                        Box(t, "ConeBase", x, 0.02f, z, 0.3f, 0.04f, 0.3f, Dark, 0.01f);
                        Prims.Cone(t, "Cone", new Vector3(x, 0.04f, z), 0.24f, 0.5f, Orange, 10);
                        Prims.Cylinder(t, "ConeBand", new Vector3(x, 0.26f, z), 0.135f, 0.07f, White, false, 10);
                    }
                    Box(t, "BarrierA", -0.55f, 0.4f, 0.3f, 0.06f, 0.8f, 0.06f, Yellow);
                    Box(t, "BarrierB", 0.55f, 0.4f, 0.3f, 0.06f, 0.8f, 0.06f, Yellow);
                    Box(t, "Plank", 0f, 0.62f, 0.3f, 1.3f, 0.16f, 0.04f, White);
                    for (int i = 0; i < 4; i++) Box(t, "Stripe", -0.45f + i * 0.3f, 0.62f, 0.278f, 0.14f, 0.16f, 0.006f, Red, 0.002f);
                    Prims.Cylinder(t, "Puddle", new Vector3(0.1f, 0.008f, -0.05f), 1.0f, 0.008f, MaterialCache.Hex("#8EC4DA"), false, 16);
                    Box(t, "Hole", 0.1f, 0.012f, -0.05f, 0.4f, 0.01f, 0.3f, Soil, 0.004f);
                    top = 1.35f; size = new Vector3(1.9f, 1.2f, 1.5f);
                    break;
                }
                case "bike":
                {
                    Person(t, seed, 0.75f, 0.2f, 20 + seed % 25, CharacterPose.Sit, 200f);
                    // Bicycle lying on its side.
                    Wheel(t, -0.5f, 0.03f, 0f, 0.6f, 0.04f, Dark, true);
                    Wheel(t, 0.42f, 0.03f, 0.06f, 0.6f, 0.04f, Dark, true);
                    Prims.Cylinder(t, "HubA", new Vector3(-0.5f, 0.05f, 0f), 0.5f, 0.012f, Grey, false, 14);
                    Prims.Cylinder(t, "HubB", new Vector3(0.42f, 0.05f, 0.06f), 0.5f, 0.012f, Grey, false, 14);
                    Box(t, "Frame1", -0.04f, 0.07f, 0.03f, 0.92f, 0.04f, 0.04f, Blue);
                    Box(t, "Frame2", -0.2f, 0.07f, -0.14f, 0.5f, 0.04f, 0.04f, Blue).transform.localRotation = Quaternion.Euler(0f, 38f, 0f);
                    Box(t, "Frame3", 0.16f, 0.07f, -0.12f, 0.45f, 0.04f, 0.04f, Blue).transform.localRotation = Quaternion.Euler(0f, -40f, 0f);
                    Box(t, "Seat", -0.02f, 0.08f, -0.3f, 0.2f, 0.05f, 0.1f, Dark);
                    Box(t, "Bars", 0.36f, 0.09f, -0.28f, 0.05f, 0.04f, 0.4f, Metal).transform.localRotation = Quaternion.Euler(0f, 20f, 0f);
                    top = 1.5f; size = new Vector3(2.0f, 1.3f, 1.4f);
                    break;
                }
                case "birds":
                {
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * 0.9f + seed, r = 0.25f + (i % 3) * 0.24f;
                        float x = Mathf.Sin(a) * r, z = Mathf.Cos(a) * r;
                        Color c = i % 3 == 0 ? White : i % 3 == 1 ? Grey : MaterialCache.Hex("#6F7480");
                        Prims.Sphere(t, "Bird", new Vector3(x, 0.09f, z), new Vector3(0.11f, 0.12f, 0.2f), c).transform.localRotation = Quaternion.Euler(0f, a * 60f, 0f);
                        Prims.Sphere(t, "BirdHead", new Vector3(x + Mathf.Sin(a * 1.05f) * 0.08f, 0.17f, z + Mathf.Cos(a * 1.05f) * 0.08f), new Vector3(0.07f, 0.07f, 0.07f), MaterialCache.Shade(c, 0.8f));
                    }
                    for (int i = 0; i < 10; i++)
                        Box(t, "Crumb", Mathf.Sin(i * 2.3f) * 0.3f, 0.01f, Mathf.Cos(i * 1.7f) * 0.3f, 0.03f, 0.02f, 0.03f, MaterialCache.Hex("#E9D6A6"), 0.008f);
                    top = 0.95f; size = new Vector3(1.6f, 0.8f, 1.6f);
                    break;
                }
                case "garden":
                {
                    Person(t, seed, 0f, 0.75f, 35 + seed % 35, CharacterPose.Stand);
                    Box(t, "Bed", 0f, 0.14f, 0f, 1.5f, 0.28f, 0.7f, Wood, 0.02f);
                    Box(t, "Soil", 0f, 0.285f, 0f, 1.4f, 0.02f, 0.6f, Soil, 0.005f);
                    for (int i = 0; i < 10; i++)
                    {
                        float x = -0.58f + (i % 5) * 0.29f, z = i < 5 ? -0.15f : 0.15f;
                        Prims.Sphere(t, "Plant", new Vector3(x, 0.38f, z), new Vector3(0.2f, 0.2f + (i % 3) * 0.05f, 0.2f), i % 4 == 0 ? MaterialCache.Hex("#8CCB8A") : Green);
                        if (i % 3 == 0) Prims.Sphere(t, "Tomato", new Vector3(x + 0.05f, 0.44f, z - 0.06f), new Vector3(0.07f, 0.07f, 0.07f), Red);
                    }
                    Prims.Cylinder(t, "Can", new Vector3(0.95f, 0.13f, -0.2f), 0.2f, 0.26f, Blue, false, 12);
                    Box(t, "Spout", 1.1f, 0.2f, -0.2f, 0.24f, 0.04f, 0.04f, Blue).transform.localRotation = Quaternion.Euler(0f, 0f, 30f);
                    top = 2.1f; size = new Vector3(2.0f, 1.9f, 1.9f);
                    break;
                }
                default:
                    Person(t, seed, 0f, 0f, 25 + seed % 40, CharacterPose.Wave);
                    top = 2.1f;
                    break;
            }

            // Floating marker so it is noticed from far away.
            var bubble = Prims.Empty(t, "Alert", new Vector3(0f, top + 0.35f, 0f));
            var bob = bubble.AddComponent<StreetBob>();
            bob.baseY = top + 0.35f;
            bob.phase = index * 1.3f;
            bubble.transform.rotation = CharacterModel.BillboardRotation;
            var disc = Prims.Cylinder(bubble.transform, "Disc", Vector3.zero, 0.44f, 0.05f, Yellow, false, 18);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var rim = Prims.Cylinder(bubble.transform, "Rim", new Vector3(0f, 0f, 0.012f), 0.52f, 0.04f, White, false, 18);
            rim.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Box(bubble.transform, "Bar", 0f, 0.05f, -0.03f, 0.07f, 0.2f, 0.02f, Dark, 0.01f);
            Box(bubble.transform, "Dot", 0f, -0.12f, -0.03f, 0.07f, 0.07f, 0.02f, Dark, 0.01f);
            Prims.SetShadows(bubble, false, false);

            var box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, size.y * 0.5f, 0f);
            box.size = size;
            var it = go.AddComponent<Interactable>();
            it.kind = InteractableKind.Street;
            it.streetIndex = index;
            it.focusPoint = position;
            return it;
        }
    }
}
