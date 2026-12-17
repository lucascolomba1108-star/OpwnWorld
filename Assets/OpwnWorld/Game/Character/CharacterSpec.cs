using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>What a character is dressed for. The game can switch it with <see cref="CharacterModel.SetOutfit"/>.</summary>
    public enum OutfitKind { Casual, SchoolUniform, Work, Scrubs, Sleepwear, Sport, Trade, Kitchen }

    /// <summary>Whole-body poses available through <see cref="CharacterModel.SetPose"/>. Walking overrides them.</summary>
    public enum CharacterPose { Stand, Sit, Sleep, Talk, Wave, Eat, WorkAtDesk, Celebrate, SadSlump,
        Read, Write, Phone, Cook, Sweep, Tidy, Wash, Fold, Carry, Fix, Play, Look, Drink, Guitar, Dance,
        Kick, Bounce, Volley, Swim, Stretch, Exercise, Walk, Drive, Teach, Clinic, Reach, Serve,
        Run, Ready, Strike, Dive, Spike, Block, Pass, Shot, Scan, Photograph, Prune, Roller, Trim, Pour, Report, Examine, Adjust, Measure, Direct, Inspect, Knead, Stamp, TestTube, Brush, Hug, Clap, Comfort, Cradle, Propose, Shake, Petition, Cycle, Sing, Piano, Drums, Fish, Ski, Hockey, Water, Sow, Feed, Curd, Reap, Bag, Haul, Sled, Ride, Surf, Snowshoe, Refuel, Stitch, Paint, FreeThrow }

    public enum AgeStage { Child, PreTeen, Teen, Adult, MiddleAged, Elder }

    public enum HairKind
    {
        Bald, Receding, Buzz, SidePart, Quiff, Curly, Afro, Bowl, Bob, Long, Ponytail, Bun, Braids, Pigtails, ShortPerm
    }

    public enum FacialHair { None, Stubble, Moustache, Goatee, Beard }
    public enum TopKind { TShirt, Polo, Shirt, Hoodie, Blazer, Scrubs, Pajama, DressTop }
    public enum BottomKind { Trousers, Jeans, Shorts, Skirt, Dress }
    public enum ShoeKind { Sneaker, Dress, Flat, Slipper }
    public enum CarryKind { None, Handbag, Briefcase }

    /// <summary>Segment counts for a level of detail (0 = full, close-ups; 1 = medium, normal play; 2 = cheap, zoomed out).</summary>
    public struct CharLod
    {
        public int level;
        public int radHead, radTorso, radLimb, radSmall, capRows, sub;
        public bool fine;

        public static CharLod For(int level)
        {
            if (level <= 0)
                return new CharLod { level = 0, radHead = 48, radTorso = 24, radLimb = 14, radSmall = 8, capRows = 2, sub = 2, fine = true };
            if (level == 1)
                return new CharLod { level = 1, radHead = 26, radTorso = 16, radLimb = 10, radSmall = 5, capRows = 1, sub = 1, fine = true };
            return new CharLod { level = 2, radHead = 12, radTorso = 10, radLimb = 6, radSmall = 5, capRows = 1, sub = 1, fine = false };
        }
    }

    /// <summary>
    /// Skeleton lengths, girths and posture of a body, in metres. Each life stage and gender has its own proportions
    /// (a child is not a scaled-down adult): head-to-body ratio, leg share, shoulder/hip balance, belly, stoop.
    /// </summary>
    public sealed class BodySpec
    {
        public float height;                       // ground to the top of the skull
        public float ankleH, shinLen, thighLen, hipY, hipHalf;
        public float waistUp, torsoLen, shoulderY, shoulderHalf, neckLen, neckR;
        public float upperArm, foreArm, hand;
        public float headH, headRx, headRzF, headRzB, jawTaper, cheek;
        public float thighR, kneeR, calfR, ankleR, armR, elbowR, wristR, handW;
        public float chestRx, chestRz, waistRx, waistRz, hipRx, hipRz, bust, belly;
        public float footLen, footW;
        public float girth;
        // Posture and gait.
        public float stoop, kneeBend, bowLegs, stride, armSwing, bounce;

        public float LegLen => thighLen + shinLen;
        /// <summary>Skull centre above the neck base.</summary>
        public float SkullCenterY => neckLen + headH * 0.5f;

        public static BodySpec For(AgeStage stage, Gender gender, int build)
        {
            bool f = gender == Gender.Female;
            var b = new BodySpec();
            float legFrac, shoulder, g;
            switch (stage)
            {
                case AgeStage.Child:
                    b.height = 1.20f; b.headH = 0.226f; b.neckLen = 0.036f; legFrac = 0.455f; shoulder = 0.124f; g = 0.66f; break;
                case AgeStage.PreTeen:
                    b.height = 1.40f; b.headH = 0.238f; b.neckLen = 0.044f; legFrac = 0.475f; shoulder = 0.146f; g = 0.74f; break;
                case AgeStage.Teen:
                    b.height = f ? 1.61f : 1.66f; b.headH = f ? 0.246f : 0.254f; b.neckLen = 0.052f; legFrac = 0.495f;
                    shoulder = f ? 0.160f : 0.176f; g = f ? 0.82f : 0.87f; break;
                default:
                    b.height = f ? 1.69f : 1.80f; b.headH = f ? 0.252f : 0.264f; b.neckLen = f ? 0.056f : 0.058f; legFrac = f ? 0.51f : 0.505f;
                    shoulder = f ? 0.170f : 0.200f; g = f ? 0.88f : 1.0f; break;
            }
            float buildGirth = build == 0 ? 0.90f : build == 2 ? 1.13f : 1f;
            g *= buildGirth;
            if (stage == AgeStage.MiddleAged) g *= 1.05f;
            if (stage == AgeStage.Elder) { g *= 0.96f; shoulder *= 0.95f; }
            b.girth = g;
            shoulder *= Mathf.Lerp(1f, buildGirth, stage <= AgeStage.PreTeen ? 0.25f : 0.55f);
            float s = b.height / 1.8f;

            b.hipY = b.height * legFrac;
            b.ankleH = 0.042f * b.height;
            b.thighLen = (b.hipY - b.ankleH) * 0.51f;
            b.shinLen = b.hipY - b.ankleH - b.thighLen;
            float neckBase = b.height - b.headH - b.neckLen;
            float trunk = neckBase - b.hipY;
            b.waistUp = trunk * 0.22f;
            b.torsoLen = trunk - b.waistUp;
            b.shoulderY = b.torsoLen - 0.085f * s;
            b.shoulderHalf = shoulder;
            b.neckR = Mathf.Lerp(0.051f, 0.061f, f ? 0f : 1f) * Mathf.Lerp(g, 1f, 0.35f) * (stage <= AgeStage.PreTeen ? 0.92f : 1f);

            float reach = stage == AgeStage.Child ? 0.93f : stage == AgeStage.PreTeen ? 0.97f : 1f;
            b.upperArm = 0.174f * b.height * reach;
            b.foreArm = 0.148f * b.height * reach;
            b.hand = 0.103f * b.height * reach;

            bool kid = stage <= AgeStage.PreTeen;
            b.headRx = b.headH * (kid ? 0.385f : 0.365f);
            b.headRzF = b.headH * 0.405f;
            b.headRzB = b.headH * 0.43f;
            b.jawTaper = kid ? 0.16f : f ? 0.24f : 0.15f;
            b.cheek = kid ? 0.62f : f ? 0.70f : 0.66f;

            b.thighR = 0.086f * g; b.kneeR = 0.056f * g; b.calfR = 0.057f * g; b.ankleR = 0.037f * g;
            b.armR = 0.050f * g; b.elbowR = 0.039f * g; b.wristR = 0.029f * g; b.handW = 0.041f * Mathf.Lerp(g, 1f, 0.3f) * Mathf.Lerp(s, 1f, 0.3f);

            b.chestRx = shoulder * 0.86f * Mathf.Lerp(buildGirth, 1f, 0.5f);
            b.chestRz = 0.116f * g;
            b.waistRz = 0.098f * g;
            b.hipRz = 0.108f * g;
            if (kid) { b.waistRx = 0.165f * g; b.hipRx = 0.170f * g; }
            else if (f) { b.waistRx = 0.142f * g; b.hipRx = 0.188f * g; }
            else { b.waistRx = 0.152f * g; b.hipRx = 0.160f * g; }
            b.hipHalf = b.hipRx * 0.50f;

            b.belly = kid ? 0.008f : 0f;
            if (build == 2) b.belly += 0.024f;
            if (stage == AgeStage.MiddleAged) b.belly += f ? 0.012f : 0.022f;
            if (stage == AgeStage.Elder) b.belly += 0.014f;
            b.bust = !f ? 0f : stage == AgeStage.Teen ? 0.016f : stage == AgeStage.Adult ? 0.026f : stage == AgeStage.MiddleAged ? 0.030f
                : stage == AgeStage.Elder ? 0.024f : 0f;

            b.footLen = 0.148f * b.height;
            b.footW = 0.046f * Mathf.Lerp(g, 1f, 0.4f) * Mathf.Lerp(s, 1f, 0.5f);

            b.stride = stage == AgeStage.Elder ? 0.72f : stage == AgeStage.Child ? 1.05f : 1f;
            b.armSwing = stage == AgeStage.Elder ? 0.6f : stage == AgeStage.Child ? 1.15f : 1f;
            b.bounce = stage == AgeStage.Child ? 1.3f : stage == AgeStage.Elder ? 0.6f : 1f;
            b.kneeBend = stage == AgeStage.Elder ? 7f : 0f;
            b.bowLegs = stage == AgeStage.Elder ? 4f : 0f;
            b.stoop = stage == AgeStage.MiddleAged ? 2f : 0f;   // elders add a continuous, age-driven stoop on top
            return b;
        }
    }

    /// <summary>
    /// Every discrete choice that defines how a character looks, derived deterministically from the saved
    /// <see cref="Appearance"/>, gender, age and outfit. The same inputs always give the same person.
    /// </summary>
    public sealed class CharacterSpec
    {
        public CharLod lod;
        public AgeStage stage;
        public Gender gender;
        public int age, build, faceShape, greyLevel;
        public OutfitKind outfit;
        public BodySpec body;

        public HairKind hair;
        public FacialHair facialHair;
        public bool glasses, cap, earrings, freckles, backpack, lipstick;
        public CarryKind carry;
        public TopKind top;
        public BottomKind bottom;
        public ShoeKind shoes;
        public bool longSleeves, tucked, socks, belt;
        public int print;           // 0 none, 1 disc, 2 star, 3 heart, 4 chest stripe
        public float skirtLen;      // fraction of the thigh covered by a skirt/dress

        public Color skin, hairColor;
        public int skinRow, blushRow, lipRow, hairRow, browRow, irisRow, whiteRow, darkRow, mouthRow, tongueRow;
        /// <summary>First rows of the fabric and hair pattern bands (CharPalette.Band), or -1.</summary>
        public int topBand = -1, bottomBand = -1, hairBand = -1;
        public int topRow, topTrimRow, bottomRow, bottomTrimRow, shoeRow, soleRow, sockRow, beltRow, metalRow;
        public int shirtRow, tieRow, capRow, bagRow, bagTrimRow, glassesRow, tieHairRow;
        public int hash;

        static readonly Color GreyHair = MaterialCache.Hex("#C9C9C9");
        static readonly Color[] IrisColors =
        {
            MaterialCache.Hex("#3A2A20"), MaterialCache.Hex("#5E3D22"), MaterialCache.Hex("#7A5A30"),
            MaterialCache.Hex("#4F7F5A"), MaterialCache.Hex("#4A78AE"), MaterialCache.Hex("#66788A")
        };
        static readonly Color[] ScrubColors = { MaterialCache.Hex("#4FB3A9"), MaterialCache.Hex("#5C9BD6"), MaterialCache.Hex("#7FBF7A"), MaterialCache.Hex("#B58BD6") };
        static readonly Color[] SneakerColors = { MaterialCache.Hex("#F1F0EC"), MaterialCache.Hex("#3A3A40"), MaterialCache.Hex("#D9534F"), MaterialCache.Hex("#3F6FB5"), MaterialCache.Hex("#F0C94A") };
        static readonly Color[] SuitColors = { MaterialCache.Hex("#2F3A4F"), MaterialCache.Hex("#4A4E57"), MaterialCache.Hex("#5A463A"), MaterialCache.Hex("#26302F") };

        static readonly HairKind[] BoyShort = { HairKind.Bowl, HairKind.Buzz, HairKind.SidePart };
        static readonly HairKind[] BoyMid = { HairKind.Curly, HairKind.SidePart, HairKind.Bowl };
        static readonly HairKind[] BoyTop = { HairKind.Quiff, HairKind.Afro, HairKind.Curly };
        static readonly HairKind[] GirlShort = { HairKind.Bob, HairKind.Bowl, HairKind.Curly };
        static readonly HairKind[] GirlLong = { HairKind.Long, HairKind.Braids, HairKind.Pigtails };
        static readonly HairKind[] GirlUp = { HairKind.Ponytail, HairKind.Pigtails, HairKind.Bun };
        static readonly HairKind[] ManShort = { HairKind.SidePart, HairKind.Buzz, HairKind.Quiff };
        static readonly HairKind[] ManMid = { HairKind.Curly, HairKind.Bob, HairKind.Ponytail };
        static readonly HairKind[] ManTop = { HairKind.Quiff, HairKind.Afro, HairKind.Buzz };
        static readonly HairKind[] ManMature = { HairKind.Receding, HairKind.SidePart, HairKind.Buzz };
        static readonly HairKind[] ManElder = { HairKind.Bald, HairKind.Receding, HairKind.SidePart };
        static readonly HairKind[] WomanShort = { HairKind.Bob, HairKind.Curly, HairKind.SidePart };
        static readonly HairKind[] WomanLong = { HairKind.Long, HairKind.Braids, HairKind.Afro };
        static readonly HairKind[] WomanUp = { HairKind.Ponytail, HairKind.Bun, HairKind.Long };
        static readonly HairKind[] WomanElderShort = { HairKind.ShortPerm, HairKind.Bob, HairKind.ShortPerm };
        static readonly HairKind[] WomanElderUp = { HairKind.Bun, HairKind.ShortPerm, HairKind.Bob };
        public const int HairKindCount = 15;

        public static AgeStage StageOf(int years)
        {
            if (years < 10) return AgeStage.Child;
            if (years < 13) return AgeStage.PreTeen;
            if (years < 18) return AgeStage.Teen;
            if (years < 40) return AgeStage.Adult;
            if (years < 60) return AgeStage.MiddleAged;
            return AgeStage.Elder;
        }

        static readonly float[] HeightM = { 1.10f, 1.16f, 1.21f, 1.27f, 1.33f, 1.39f, 1.46f, 1.54f, 1.61f, 1.67f, 1.72f, 1.76f, 1.80f };
        static readonly float[] HeightF = { 1.10f, 1.16f, 1.21f, 1.27f, 1.33f, 1.39f, 1.46f, 1.54f, 1.58f, 1.62f, 1.65f, 1.67f, 1.69f };

        /// <summary>Standing height (top of the skull, upright) for an age; children grow year by year, elders shrink a little.</summary>
        public static float HeightAt(int years, Gender gender)
        {
            var table = gender == Gender.Female ? HeightF : HeightM;
            float h = table[Mathf.Clamp(years - 6, 0, table.Length - 1)];
            return h * Mathf.Lerp(1f, 0.965f, Mathf.InverseLerp(60f, 80f, years));
        }

        public static int GreyLevel(int years) => Mathf.RoundToInt(Mathf.InverseLerp(58f, 72f, years) * 4f);

        static int Mix(int value)
        {
            unchecked
            {
                uint x = (uint)value;
                x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; x ^= x >> 16;
                return (int)(x & 0x7fffffff);
            }
        }

        public static int Hash(Appearance a, Gender g)
        {
            unchecked
            {
                if (a.identity > 0) return a.identity;
                return Mix(a.skin * 73856093 ^ a.hair * 19349663 ^ a.hairStyle * 83492791 ^ a.shirt * 49979687 ^ a.pants * 86028157 ^ ((int)g + 1) * 15485863);
            }
        }

        /// <summary>Stable value in [0, n) for a purpose (salt).</summary>
        int Pick(int salt, int n) => Mix(hash + salt * 7919) % n;
        bool Chance(int salt, int percent) => Pick(salt, 100) < percent;

        static Color Pal(Color[] palette, int index) => palette[((index % palette.Length) + palette.Length) % palette.Length];

        public static HairKind HairFor(Appearance look, Gender gender, AgeStage stage, int hash)
        {
            int style = look.hairStyle;
            // Values past the three legacy families address a hairstyle directly (useful for a character creator).
            if (style >= 3) return (HairKind)((style - 3) % HairKindCount);
            int family = ((style % 3) + 3) % 3;
            int variant = Mix(hash + 4241) % 3;
            HairKind[] set;
            bool kid = stage <= AgeStage.PreTeen;
            if (gender == Gender.Male)
            {
                if (kid) set = family == 0 ? BoyShort : family == 1 ? BoyMid : BoyTop;
                else if (stage == AgeStage.Elder) set = ManElder;
                else if (stage == AgeStage.MiddleAged) set = family == 0 ? ManMature : family == 1 ? ManShort : ManTop;
                else set = family == 0 ? ManShort : family == 1 ? ManMid : ManTop;
                if (stage == AgeStage.Elder) variant = (variant + family) % 3;
            }
            else
            {
                if (kid) set = family == 0 ? GirlShort : family == 1 ? GirlLong : GirlUp;
                else if (stage == AgeStage.Elder) set = family == 0 ? WomanElderShort : family == 1 ? WomanElderUp : WomanElderShort;
                else set = family == 0 ? WomanShort : family == 1 ? WomanLong : WomanUp;
            }
            return set[variant];
        }

        /// <summary>True while the town on screen is under snow (set by the world builder): people dress for it.</summary>
        public static bool ColdWeather;

        public static CharacterSpec Derive(Appearance look, Gender gender, int age, OutfitKind outfit, int lodLevel, int kit = -1)
        {
            var s = new CharacterSpec();
            s.lod = CharLod.For(lodLevel);
            s.gender = gender;
            s.age = age;
            s.stage = StageOf(age);
            s.outfit = outfit;
            s.hash = Hash(look, gender);
            s.build = look.bodyType > 0 ? Mathf.Clamp(look.bodyType - 1, 0, 2) : s.Pick(1, 3);
            s.body = BodySpec.For(s.stage, gender, s.build);
            s.faceShape = look.faceShape;
            if (s.faceShape == 1) { s.body.headRx *= 1.06f; s.body.cheek *= 1.2f; }
            if (s.faceShape == 2) { s.body.headRx *= 0.96f; s.body.jawTaper += 0.055f; }
            if (s.faceShape == 3) { s.body.headRx *= 1.03f; s.body.jawTaper *= 0.48f; }
            s.greyLevel = GreyLevel(age);
            bool female = gender == Gender.Female;
            bool kid = s.stage <= AgeStage.PreTeen;
            bool grown = s.stage >= AgeStage.Adult;

            // ---- colours
            s.skin = Pal(CharacterModel.SkinPalette, look.skin);
            s.hairColor = Color.Lerp(Pal(CharacterModel.HairPalette, look.hair), GreyHair, s.greyLevel / 4f);
            Color top = Pal(CharacterModel.ShirtPalette, look.shirt), bottom = Pal(CharacterModel.PantsPalette, look.pants);
            // A flush of the skin's own tone (redder, never lighter), so it also reads on dark skin.
            var blush = new Color(Mathf.Min(1f, s.skin.r * 1.04f + 0.03f), s.skin.g * 0.78f, s.skin.b * 0.80f, 1f);
            s.skinRow = CharPalette.Tone(s.skin, true);
            s.blushRow = CharPalette.Blend(s.skin, blush);
            s.hairRow = CharPalette.Tone(s.hairColor);
            s.hairBand = CharPalette.Band(s.hairColor, 7, s.hairColor);
            s.browRow = CharPalette.Tone(MaterialCache.Shade(s.hairColor, s.greyLevel >= 3 ? 0.78f : 0.7f));
            int skinIndex = ((look.skin % CharacterModel.SkinPalette.Length) + CharacterModel.SkinPalette.Length) % CharacterModel.SkinPalette.Length;
            int iris = skinIndex >= 3 ? s.Pick(2, 3) : s.Pick(2, 6);
            if (look.eyes > 0) iris = Mathf.Clamp(look.eyes - 1, 0, IrisColors.Length - 1);
            s.irisRow = CharPalette.Blend(MaterialCache.Shade(IrisColors[iris], 0.45f), Color.Lerp(IrisColors[iris], Color.white, 0.12f));
            s.whiteRow = CharPalette.Tone(MaterialCache.Hex("#FBF8F2"));
            s.darkRow = CharPalette.Tone(MaterialCache.Hex("#2A2526"));
            s.mouthRow = CharPalette.Tone(Color.Lerp(MaterialCache.Hex("#7A2E33"), MaterialCache.Shade(s.skin, 0.45f), 0.35f));
            s.tongueRow = CharPalette.Tone(MaterialCache.Hex("#E8848A"));
            s.lipstick = female && grown && s.Chance(3, 45);
            var lip = s.lipstick ? MaterialCache.Hex("#C8505A") : Color.Lerp(s.skin, MaterialCache.Hex("#C9665F"), 0.5f);
            s.lipRow = CharPalette.Tone(lip);
            s.metalRow = CharPalette.Tone(MaterialCache.Hex("#E3C36A"));
            s.sockRow = CharPalette.Tone(MaterialCache.Hex("#F3F2EE"));
            s.soleRow = CharPalette.Tone(MaterialCache.Hex("#F1EFE9"));
            s.glassesRow = CharPalette.Tone(s.Pick(4, 2) == 0 ? MaterialCache.Hex("#2B2B30") : MaterialCache.Hex("#6B3F2A"));

            // ---- hair and face extras
            s.hair = HairFor(look, gender, s.stage, s.hash);
            s.freckles = !grown && s.Chance(5, 22) && skinIndex <= 2;
            s.glasses = s.Chance(6, s.stage == AgeStage.Elder ? 45 : s.stage == AgeStage.MiddleAged ? 28 : 14);
            s.earrings = female && s.stage >= AgeStage.Teen && s.Chance(7, 45);
            s.facialHair = FacialHair.None;
            if (!female && grown)
            {
                int r = s.Pick(8, 100);
                s.facialHair = r < 14 ? FacialHair.Beard : r < 26 ? FacialHair.Moustache : r < 36 ? FacialHair.Goatee : r < 52 ? FacialHair.Stubble : FacialHair.None;
            }
            bool shortHair = s.hair == HairKind.Buzz || s.hair == HairKind.SidePart || s.hair == HairKind.Bowl || s.hair == HairKind.Bald
                || s.hair == HairKind.Receding || s.hair == HairKind.Quiff || s.hair == HairKind.Ponytail;
            s.cap = shortHair && outfit == OutfitKind.Casual && s.Chance(9, s.stage <= AgeStage.Teen ? 16 : s.stage == AgeStage.Elder ? 12 : 7);
            s.tieHairRow = CharPalette.Tone(Color.Lerp(top, Color.white, 0.15f));

            // ---- outfit
            s.socks = true;
            s.skirtLen = 0.62f;
            int casual = s.Pick(10, 5);
            switch (outfit)
            {
                case OutfitKind.Sport:
                    s.top = TopKind.TShirt;
                    s.bottom = BottomKind.Shorts;
                    s.shoes = ShoeKind.Sneaker;
                    if (kit >= 0)
                    {
                        top = Pal(CharacterModel.ShirtPalette, kit);
                        bottom = Pal(CharacterModel.PantsPalette, kit / CharacterModel.ShirtPalette.Length);
                    }
                    break;
                case OutfitKind.Trade:
                    s.top = TopKind.Polo;
                    s.bottom = BottomKind.Jeans;
                    top = MaterialCache.Hex("#297A87");
                    bottom = MaterialCache.Hex("#334A60");
                    s.shoes = ShoeKind.Dress;
                    break;
                case OutfitKind.Kitchen:
                    s.top = TopKind.Shirt;
                    s.bottom = BottomKind.Trousers;
                    s.longSleeves = true;
                    top = MaterialCache.Hex("#FAF2E4");
                    bottom = MaterialCache.Hex("#312F38");
                    s.shoes = ShoeKind.Sneaker;
                    break;
                case OutfitKind.SchoolUniform:
                    if (s.stage <= AgeStage.Teen)
                    {
                        s.top = TopKind.Polo; s.tucked = true; s.belt = false;
                        s.bottom = female ? BottomKind.Skirt : (kid ? BottomKind.Shorts : BottomKind.Trousers);
                        top = MaterialCache.Hex("#F6F6F2"); bottom = MaterialCache.Hex("#34466B");
                        s.shoes = ShoeKind.Dress;
                        s.backpack = true;
                    }
                    else goto default;
                    break;
                case OutfitKind.Work:
                    if (grown)
                    {
                        s.top = TopKind.Blazer; s.longSleeves = true; s.tucked = false;
                        s.bottom = female && s.Chance(11, 50) ? BottomKind.Skirt : BottomKind.Trousers;
                        Color suit = Pal(SuitColors, look.pants);
                        s.shirtRow = CharPalette.Tone(female ? Color.Lerp(top, Color.white, 0.55f) : MaterialCache.Hex("#F4F4F1"));
                        s.tieRow = CharPalette.Tone(MaterialCache.Shade(top, 0.85f));
                        top = suit; bottom = suit;
                        s.shoes = female ? ShoeKind.Flat : ShoeKind.Dress;
                        s.carry = s.Chance(12, 55) ? CarryKind.Briefcase : CarryKind.None;
                        s.skirtLen = 0.78f;
                    }
                    else goto default;
                    break;
                case OutfitKind.Scrubs:
                    if (s.stage >= AgeStage.Teen)
                    {
                        s.top = TopKind.Scrubs; s.bottom = BottomKind.Trousers;
                        top = Pal(ScrubColors, look.shirt); bottom = MaterialCache.Shade(top, 0.92f);
                        s.shoes = ShoeKind.Sneaker;
                    }
                    else goto default;
                    break;
                case OutfitKind.Sleepwear:
                    s.top = TopKind.Pajama; s.longSleeves = true; s.bottom = kid && s.Chance(13, 40) ? BottomKind.Shorts : BottomKind.Trousers;
                    top = Color.Lerp(top, Color.white, 0.5f); bottom = MaterialCache.Shade(top, 0.93f);
                    s.shoes = ShoeKind.Slipper; s.socks = false;
                    break;
                default:
                    s.outfit = OutfitKind.Casual;
                    if (female)
                    {
                        if (s.stage == AgeStage.Elder)
                        {
                            if (casual <= 1) { s.top = TopKind.DressTop; s.bottom = BottomKind.Dress; s.skirtLen = 0.9f; s.longSleeves = casual == 1; }
                            else if (casual == 2) { s.top = TopKind.Hoodie; s.longSleeves = true; s.bottom = BottomKind.Skirt; s.skirtLen = 0.88f; }
                            else { s.top = TopKind.Shirt; s.longSleeves = true; s.bottom = BottomKind.Trousers; }
                        }
                        else if (casual == 0) { s.top = TopKind.DressTop; s.bottom = BottomKind.Dress; s.skirtLen = kid ? 0.55f : 0.7f; }
                        else if (casual == 1) { s.top = TopKind.TShirt; s.bottom = look.pants % 4 == 0 ? BottomKind.Jeans : BottomKind.Trousers; }
                        else if (casual == 2) { s.top = kid ? TopKind.TShirt : TopKind.Shirt; s.longSleeves = !kid; s.bottom = BottomKind.Skirt; s.tucked = !kid; }
                        else if (casual == 3) { s.top = TopKind.Hoodie; s.longSleeves = true; s.bottom = kid ? BottomKind.Shorts : BottomKind.Jeans; }
                        else { s.top = TopKind.TShirt; s.bottom = kid || s.stage == AgeStage.Teen ? BottomKind.Shorts : BottomKind.Skirt; }
                    }
                    else
                    {
                        if (s.stage == AgeStage.Elder)
                        {
                            if (casual <= 1) { s.top = TopKind.Shirt; s.longSleeves = true; s.tucked = true; }
                            else if (casual == 2) { s.top = TopKind.Polo; s.tucked = true; }
                            else { s.top = TopKind.Hoodie; s.longSleeves = true; }
                            s.bottom = BottomKind.Trousers;
                        }
                        else if (casual == 0) { s.top = TopKind.TShirt; s.bottom = kid ? BottomKind.Shorts : BottomKind.Jeans; }
                        else if (casual == 1) { s.top = TopKind.Polo; s.bottom = kid ? BottomKind.Shorts : BottomKind.Trousers; s.tucked = grown && s.Chance(14, 50); }
                        else if (casual == 2) { s.top = TopKind.Hoodie; s.longSleeves = true; s.bottom = BottomKind.Jeans; }
                        else if (casual == 3) { s.top = kid ? TopKind.TShirt : TopKind.Shirt; s.longSleeves = !kid && s.Chance(15, 60); s.bottom = BottomKind.Trousers; s.tucked = s.stage >= AgeStage.MiddleAged; }
                        else { s.top = TopKind.TShirt; s.bottom = s.stage <= AgeStage.Adult ? BottomKind.Shorts : BottomKind.Trousers; }
                    }
                    if (s.top == TopKind.TShirt) s.print = s.stage <= AgeStage.Teen ? s.Pick(16, 5) : (s.Chance(17, 35) ? 1 + s.Pick(16, 4) : 0);
                    bool formal = s.top == TopKind.Shirt || s.stage >= AgeStage.MiddleAged;
                    s.shoes = female && (s.bottom == BottomKind.Dress || s.bottom == BottomKind.Skirt) && !kid ? ShoeKind.Flat
                        : formal && s.Chance(18, 60) ? ShoeKind.Dress : ShoeKind.Sneaker;
                    s.backpack = s.stage <= AgeStage.Teen && s.Chance(19, 30);
                    s.carry = female && grown && s.Chance(20, 28) ? CarryKind.Handbag : CarryKind.None;
                    break;
            }
            if (look.eyewear != 0) s.glasses = look.eyewear == 2;
            if (look.earrings != 0) s.earrings = look.earrings == 2;
            if (look.freckles != 0) s.freckles = look.freckles == 2;
            if (grown && look.beard > 0) s.facialHair = (FacialHair)Mathf.Clamp(look.beard - 1, 0, 4);
            if (s.outfit == OutfitKind.Casual)
            {
                if (look.topStyle > 0 || look.bottomStyle > 0)
                {
                    if (look.topStyle > 0 || s.top == TopKind.DressTop)
                    {
                        s.top = (TopKind)Mathf.Clamp(look.topStyle - 1, 0, 3);
                        s.longSleeves = s.top == TopKind.Hoodie || s.top == TopKind.Shirt;
                        s.tucked = s.top == TopKind.Shirt;
                        s.print = 0;
                    }
                    if (look.bottomStyle > 0 || s.bottom == BottomKind.Dress)
                        s.bottom = (BottomKind)Mathf.Clamp(look.bottomStyle - 1, 0, 3);
                    bottom = Pal(CharacterModel.PantsPalette, look.pants);
                }
                if (look.shoeStyle > 0) s.shoes = (ShoeKind)Mathf.Clamp(look.shoeStyle - 1, 0, 3);
                if (look.bag > 0)
                {
                    s.backpack = look.bag == 2;
                    s.carry = look.bag == 3 ? CarryKind.Handbag : CarryKind.None;
                }
            }
            if (ColdWeather && s.outfit != OutfitKind.Sleepwear)
            {
                // In the snow nobody is out in short sleeves or with bare legs: same wardrobe and colours, winter cut.
                if (s.outfit == OutfitKind.Casual && (s.top == TopKind.TShirt || s.top == TopKind.Polo || s.top == TopKind.DressTop))
                { s.top = s.Chance(21, 60) ? TopKind.Hoodie : TopKind.Shirt; s.print = 0; s.tucked = false; }
                s.longSleeves = true;
                if (s.bottom == BottomKind.Shorts || s.bottom == BottomKind.Skirt || s.bottom == BottomKind.Dress)
                {
                    if (s.bottom == BottomKind.Dress) bottom = MaterialCache.Shade(top, 0.55f);
                    s.bottom = s.Chance(22, 50) ? BottomKind.Jeans : BottomKind.Trousers;
                }
                if (s.shoes == ShoeKind.Flat) s.shoes = ShoeKind.Sneaker;
                s.socks = true;
            }
            if (s.bottom == BottomKind.Dress) bottom = top;
            s.belt = s.tucked && (s.bottom == BottomKind.Trousers || s.bottom == BottomKind.Jeans || s.bottom == BottomKind.Shorts) && outfit != OutfitKind.Scrubs;

            s.topRow = CharPalette.Tone(top);
            s.topTrimRow = CharPalette.Tone(s.outfit == OutfitKind.SchoolUniform ? MaterialCache.Hex("#34466B") : MaterialCache.Shade(top, 0.8f));
            s.bottomRow = CharPalette.Tone(bottom);
            // Fabric patterns along the height of each garment (knit, stripes, colour blocks, faded denim...).
            {
                int tp;
                switch (s.top)
                {
                    case TopKind.TShirt: tp = new[] { 1, 2, 3, 2, 6, 4, 3 }[s.Pick(31, 7)]; break;
                    case TopKind.Polo: tp = new[] { 1, 3, 6 }[s.Pick(31, 3)]; break;
                    case TopKind.Hoodie: tp = new[] { 1, 6, 4 }[s.Pick(31, 3)]; break;
                    case TopKind.Shirt: tp = new[] { 8, 2, 9 }[s.Pick(31, 3)]; break;
                    case TopKind.Pajama: tp = 2; break;
                    default: tp = 8; break;
                }
                if (s.outfit != OutfitKind.Casual && tp != 8) tp = 1;
                if (s.outfit == OutfitKind.Sport) tp = 10;
                if (s.outfit == OutfitKind.Casual && look.fabric > 0) tp = Mathf.Clamp(look.fabric, 1, 10);
                Color topSecond = s.Pick(32, 2) == 0 ? Color.Lerp(top, Color.white, 0.78f) : MaterialCache.Shade(top, 0.58f);
                s.topBand = CharPalette.Band(top, tp, topSecond);
                int bp = s.bottom == BottomKind.Jeans ? 5 : s.bottom == BottomKind.Dress ? tp
                    : s.bottom == BottomKind.Skirt ? new[] { 1, 9, 3 }[s.Pick(33, 3)] : 8;
                s.bottomBand = CharPalette.Band(bottom, bp, s.bottom == BottomKind.Dress ? topSecond : MaterialCache.Shade(bottom, 0.62f));
            }
            s.bottomTrimRow = CharPalette.Tone(s.bottom == BottomKind.Jeans ? Color.Lerp(bottom, Color.white, 0.35f) : MaterialCache.Shade(bottom, 0.8f));
            s.beltRow = CharPalette.Tone(MaterialCache.Hex(s.Pick(21, 2) == 0 ? "#3B2A22" : "#26262B"));
            if (s.shirtRow == 0 && s.top != TopKind.Blazer) s.shirtRow = s.whiteRow;
            if (s.tieRow == 0) s.tieRow = s.topTrimRow;

            Color shoe;
            switch (s.shoes)
            {
                case ShoeKind.Dress: shoe = MaterialCache.Hex(s.Pick(22, 2) == 0 ? "#3A2A22" : "#26262B"); break;
                case ShoeKind.Flat: shoe = s.Pick(22, 3) == 0 ? MaterialCache.Hex("#2B2B30") : MaterialCache.Shade(top, 0.7f); break;
                case ShoeKind.Slipper: shoe = Color.Lerp(top, Color.white, 0.25f); break;
                default: shoe = kid ? Pal(SneakerColors, 2 + s.Pick(22, 3)) : Pal(SneakerColors, s.Pick(22, 5)); break;
            }
            s.shoeRow = CharPalette.Tone(shoe);
            s.capRow = CharPalette.Tone(Pal(CharacterModel.ShirtPalette, look.shirt + 3 + s.Pick(23, 3)));
            Color bag = s.carry == CarryKind.Briefcase ? MaterialCache.Hex("#5A3B28") : Pal(CharacterModel.ShirtPalette, look.shirt + 2 + s.Pick(24, 4));
            if (s.backpack && s.carry == CarryKind.None) bag = Pal(CharacterModel.ShirtPalette, look.shirt + 4);
            s.bagRow = CharPalette.Tone(bag);
            s.bagTrimRow = CharPalette.Tone(MaterialCache.Shade(bag, 0.72f));
            return s;
        }
    }
}
