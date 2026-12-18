using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // Static content definitions. Loaded from JSON (Resources/Content/*.json) and never mutated during play.
    // New professions, activities, items, events, courses and places are added by editing data, not code.

    public class EffectDef
    {
        /// <summary>need | attr | skill | jobskill | money | rel | perf | knowledge | stat | food | item | job | fire | log | crime |
        /// quality | bizcash | flag (key: life mark; value below zero removes it) | later (key: follow-up event; value: days from
        /// now) | personality (key: trait; value in hundredths) | npcMood | npcMemory | npcMoney. The whole list is
        /// <see cref="Effects.Known"/>.</summary>
        public string type;
        public string key = "";
        public float value;
        public string text = "";
    }

    public class ConditionDef
    {
        /// <summary>ageMin | ageMax | employed | student | inTerm | hasItem | needBelow | needAbove | attrBelow | attrAbove |
        /// moneyAbove | moneyBelow | statAbove | profession | managerial | hasFriend | hasPartner | flag (key: life mark; value 1
        /// has it, 0 does not) | flagDays (has had the mark for at least value days) | ... The whole list is
        /// <see cref="Conditions.Known"/>.</summary>
        public string type;
        public string key = "";
        public float value;
    }

    public class ActivityDef
    {
        public string id, name;
        public string project = "";
        public int step;
        public string verb = "";               // shown while the action plays, e.g. "Dormindo"
        public int minutes = 60;
        public List<string> places = new List<string>();   // place types and/or object types offering it
        public int minAge = 0, maxAge = 200;
        public float cost;                     // per execution, at price index 1
        public string requiresItem = "";
        public string requiresPet = "";        // "" | any (an animal of the house) | a species of pets.json
        public string requiresVehicle = "";    // "" | any (a vehicle of the player's) | motor (one that takes fuel)
        public bool routine;                   // can be scheduled in the weekly routine
        public bool restful;                   // suppresses the base energy drain
        public string special = "";            // sleep | meal | shower | study | play | social | oddjob | content | class | work
        public Dictionary<string, float> needs = new Dictionary<string, float>();   // per hour
        public Dictionary<string, float> gains = new Dictionary<string, float>();   // per hour: attribute key or skill id
        public List<EffectDef> effects = new List<EffectDef>();                     // once, on completion
        public int openFrom = -1, openTo = -1; // hours; -1 = any time

        // Household routines (all optional: an entry without them behaves exactly as before).
        public string category = "";           // area of life, groups the options of a place (see ActivityCategories)
        public string frequency = "";          // several_daily | daily | weekly | yearly | occasional (documentation and agenda hints)
        public List<string> bundle = new List<string>();   // not empty: this entry is a bundle that runs these activities in order
        public Dictionary<string, float> household = new Dictionary<string, float>();   // upkeep meter -> change on completion (see HouseholdSystem.Meters)
        public string autopilotFor = "";       // upkeep meter this activity looks after when the autopilot handles the chore

        public bool IsBundle => bundle.Count > 0;
    }

    public class JobSlotDef
    {
        public string profession;
        public int slots = 1;
    }

    public class PlaceTypeDef
    {
        public string id, name;
        public List<JobSlotDef> jobs = new List<JobSlotDef>();
        public List<string> sells = new List<string>();    // item categories
        public int openFrom = 0, openTo = 24;
        public float externalRevenue;          // weekly revenue from the rest of the city, at price index 1 (collected once per season)
        public float supplyRatio = 0.5f;       // share of revenue spent on suppliers
        public bool publicFunded;
        public bool canBuy;
        public float startCash = 1670;         // opening cash (a stock), at price index 1
    }

    public class PlaceDef
    {
        public string id, name, type;
        public string district = "pobre";
        public bool offMap;
        public bool generated;                 // created by the city generator (tools/WorldGen/city.py), not written by hand
        public float rent;                     // homes: weekly rent at price index 1 (paid once per season)
        public bool rentable;
        public float comfort;                  // homes: 0..1
    }

    public class LevelDef
    {
        public string title;
        public float salary;                   // weekly, full time, at wage index 1 (paid once per season); owners: net-worth threshold
        public float minExperience;            // months in the profession (a season of work counts three)
        public float minSkill;
        public bool managerial;
        public string track = "";              // "" = main ladder; other values name an alternative ladder of the same profession
        public List<string> branches = new List<string>();   // tracks that can also be entered from this level (career fork)
    }

    /// <summary>Alternative working hours of a profession (night shift, half day, weekends). A shift never crosses midnight.</summary>
    public class ShiftDef
    {
        public string id, name;
        public int start = 8, end = 17;        // hours of the day (6..24)
        public float pay = 1f;                 // multiplier on the level salary (night premium, reduced hours)
        public List<int> days = new List<int>();   // weekdays, 0 = Monday; empty = Monday to Friday
    }

    public class ProfessionDef
    {
        public string id, name;
        public string employerType = "";       // place type that hires this profession
        public string requiredEducation = "None";
        public string requiredCourse = "";
        public int minAge = 16;
        public int apprenticeAge = 0;          // >0: can be hired part time as apprentice from this age
        public string mainSkill = "";
        public Dictionary<string, float> weights = new Dictionary<string, float>(); // attribute weights for performance
        public bool selfEmployed;
        public float difficulty = 40;          // interview threshold
        public List<LevelDef> levels = new List<LevelDef>();
        public string area = "";               // professional family, used to group openings (names in professions.json "areas")
        public List<string> altCourses = new List<string>();   // courses accepted instead of requiredCourse
        public Dictionary<string, float> related = new Dictionary<string, float>(); // profession id -> share of that experience that counts here
        public int workStart = 8, workEnd = 17; // standard hours (lunch from 12 to 13 when the shift spans it)
        public List<ShiftDef> shifts = new List<ShiftDef>();   // optional variants the worker may choose
        /// <summary>Who pays: "" employer salary | "clients" freelance paid by the city | "followers" audience | "owner" business profits.</summary>
        public string incomeModel = "";
        public float requiredExperience;       // months in this or related professions needed to be hired (senior entry roles)
        public bool remote;                    // can be done from home on the days agreed with the boss

        public EducationLevel RequiredLevel => (EducationLevel)Enum.Parse(typeof(EducationLevel), requiredEducation, true);
    }

    public class CourseDef
    {
        public string id, name;
        public string kind = "curso";          // "superior" | "curso"
        public int months = 6;                 // duration in months of study: a season of classes counts three
        public float tuition;                  // weekly fee at price index 1 (private), paid once per season
        public float cutoff = -1;              // public entrance exam cutoff (0..10); -1 = no public option
        public int minAge = 14;
        public string requiredEducation = "None";
        public string skill = "";
        public float skillGain = 30;
        public string grants = "";             // education level granted on completion ("Fundamental", "Medio", "Superior")
        public EducationLevel RequiredLevel => (EducationLevel)Enum.Parse(typeof(EducationLevel), requiredEducation, true);
    }

    /// <summary>A slice of the weekly pay: what is earned above <see cref="from"/> (and below the next slice) pays this rate.</summary>
    public class TaxBracketDef
    {
        public float from;
        public float rate;
    }

    public class ItemDef
    {
        public string id, name;
        public string desc = "";
        public float price;
        public string category = "";
        public bool consumable;                // applied immediately when bought
        public bool homeUpgrade;               // installed in the household instead of the inventory
        public int minutes;                    // time spent consuming
        public int meals;                      // groceries: meals added to the household stock
        public int minAge;
        public string gift = "";               // presents: the taste it speaks to (tastes.json); "" pleases anyone a little
        public Dictionary<string, float> needs = new Dictionary<string, float>();
        public Dictionary<string, float> gains = new Dictionary<string, float>();
    }

    /// <summary>
    /// One of the ways a choice can turn out. When a choice lists outcomes, exactly one is drawn (among those whose
    /// conditions hold) and its effects come on top of the choice's own: this is how a risk is written.
    /// </summary>
    public class OutcomeDef
    {
        public float weight = 1;
        /// <summary>"attr.x", "need.x", "skill.x" or "trait.x": scales the weight like <see cref="EventDef.weightKey"/>.</summary>
        public string weightKey = "";
        public bool weightInvert;
        public string result = "";
        public List<ConditionDef> conditions = new List<ConditionDef>();
        public List<EffectDef> effects = new List<EffectDef>();
    }

    public class ChoiceDef
    {
        public bool riskAssault;
        public string label;
        public string result = "";
        public List<ConditionDef> conditions = new List<ConditionDef>();
        public List<EffectDef> effects = new List<EffectDef>();
        public List<OutcomeDef> outcomes = new List<OutcomeDef>();
    }

    /// <summary>
    /// A life mark: something a choice left on the player for a long time (a habit, a debt of honour, a title, a scar).
    /// Events and choices ask for marks in their conditions, so a decision taken at ten can come back at thirty.
    /// </summary>
    public class MarkDef
    {
        public string id, name;
        public string desc = "";
        public string tone = "";               // good | bad | "" (neutral): only colours the character sheet
        public bool hidden;                    // kept out of the character sheet (bookkeeping between events)
        public int fadeDays;                   // 0 = for life; otherwise it wears off after this many days
        public List<EffectDef> seasonal = new List<EffectDef>();   // applied at the start of every season while the mark lasts
    }

    public class EventDef
    {
        public string id, title, text;
        public string context = "life";        // life | work | manager | arrest | followup (only comes through a "later" effect)
        public bool once;                      // happens at most once in a life
        public List<ConditionDef> conditions = new List<ConditionDef>();
        public float weight = 1;
        public string weightKey = "";          // e.g. "need.health" or "attr.charisma": scales the weight
        public bool weightInvert;
        public int cooldownDays = 60;
        public string npcRole = "";            // classmate | friend | parent | coworker | boss | neighbor
        public List<ChoiceDef> choices = new List<ChoiceDef>();
    }

    public class PhoneAppDef
    {
        public string id, name;
        public int minAge;
        public string requiresItem = "";
        public string color = "#4C7BD9";
        public string glyph = "";
        public bool soon;                      // listed but not available yet
    }

    public class MemberDef
    {
        public string role = "adult";          // player | mother | father | child | adult
        public string first, last;
        public string gender = "Female";
        public int age;
        public int birthSeason = 1, birthDay = 1;   // season 1-4 and day of the season 1-7
        public string profession = "";
        public int level;
        public string workplace = "";          // place id
        public float oddJobs;                  // informal weekly income at index 1
        public Dictionary<string, float> attr = new Dictionary<string, float>();
        public Personality personality = new Personality();
        public string goal = "";
    }

    public class HouseholdDef
    {
        public string name;
        public string home;
        public float balance;
        public float foodStock = 40;
        public List<MemberDef> members = new List<MemberDef>();
    }

    public class PopulationDef
    {
        public List<HouseholdDef> households = new List<HouseholdDef>();
        public List<string> femaleNames = new List<string>();
        public List<string> maleNames = new List<string>();
        public List<string> lastNames = new List<string>();
    }

    public class EconomyConfig
    {
        public float mealCost = 2.6f;          // groceries per home meal, per person
        public float utilitiesPerPerson = 65;
        public float leisureShare = 0.06f;     // share of household balance spent on local leisure/shops
        public float incomeTaxRate = 0.08f;
        public float taxFreeLimit = 2200;
        /// <summary>Income tax by slices of the weekly pay (at wage index 1), lowest first. Empty: the flat rate above the free limit.</summary>
        public List<TaxBracketDef> taxBrackets = new List<TaxBracketDef>();
        public float businessTaxRate = 0.15f;
        public float pension = 1500;
        public float busFare = 5;
        public float savingsSpread = 0.7f;     // savings yield = interest rate * spread
        public float worldStart = 5000000;
        public float treasuryStart = 500000;
        public List<float> allowanceByAge = new List<float>();
        public List<float> lifestyleShare = new List<float> { 0.25f, 0.40f, 0.55f };
    }

    // ------------------------------------------------------------------ world layout

    public class ZoneDef
    {
        /// <summary>road | sidewalk | plaza | yard | dirt | crosswalk | parking | path (park walkway) | lawn | court (sports
        /// court surface) | water (pond, not walkable) | pool (swimming pool, not walkable)</summary>
        public string kind;
        public int x, z, w, d;
    }

    public class DoorDef
    {
        public string side = "S";              // S | W | N | E
        public int offset = 1;                 // cells from the building's min corner along that side
        public int width = 1;
    }

    public class ObjectDef
    {
        public string type;                    // bed | fridge | table | shower | sofa | desk | shelf | checkout | counter | board | bookshelf | stove
        public string id = "";
        public int x, z, w = 1, d = 1;         // cell rect relative to the building origin
        public string owner = "";              // e.g. "player" for the player's bed
        public bool work;                      // NPC employees stand next to it
    }

    /// <summary>A shop unit inside a large building (a mall): only visual, the whole building stays one place.</summary>
    public class UnitDef
    {
        public int x, z, w, d;                 // cell rect relative to the building origin
        public string name = "";               // shown on the unit's fascia
        public string color = "#E8DCC8";       // floor inlay and fascia colour
    }

    /// <summary>A piece of inner wall: a rect of cells relative to the building origin. Nobody walks or puts furniture there.</summary>
    public class WallDef
    {
        public int x, z, w, d;
    }

    public class BuildingDef
    {
        public string placeId;
        public int x, z, w, d;
        public int courtyardLeft; // 0 keeps the rectangular footprint
        /// <summary>Height of the ground floor (the only floor that can be entered).</summary>
        public float height = 2.8f;
        /// <summary>Storeys including the ground floor. Upper floors are scenery: they vanish with the roof in cutaway.</summary>
        public int floors = 1;
        /// <summary>Height of each upper floor; 0 = automatic (3 m, or the ground floor height for houses).</summary>
        public float floorHeight;
        /// <summary>"" (house, shop or school by place type) | apartment (low block with balconies) | tower (residential or
        /// hotel high-rise with balconies) | office (curtain wall) | mall (large glazed entrance, shop units inside)</summary>
        public string style = "";
        public List<UnitDef> units = new List<UnitDef>();
        public string wall = "#F2E3C6", roof = "#C8553D", floor = "#D9C3A5", trim = "#FFFFFF";
        public string roofType = "gable";      // gable | flat | vault | sawtooth
        public string sign = "";
        public DoorDef door = new DoorDef();
        public List<ObjectDef> objects = new List<ObjectDef>();
        /// <summary>Inner walls that split the floor into rooms (hall, kitchen, bedrooms, bathroom). Gaps between them are the doorways.</summary>
        public List<WallDef> walls = new List<WallDef>();
        /// <summary>The objects as authored, kept while the player's furniture layout replaces <see cref="objects"/> (see FurnitureSystem).</summary>
        [System.NonSerialized] public List<ObjectDef> baseObjects;
    }

    public class PropDef
    {
        public string type;                    // tree | bench | lamp | playground | fountain | busstop | bush | car | flower
        public string id = "";
        public string placeId = "";
        public float x, z;
        public float rot;
        public bool solid = true;
        public float radius;                   // a solid prop wider than one cell blocks every cell within this distance (along Z)
        public float radiusX;                  // ... and this far along X when its footprint is an oval (0: same as radius)
    }

    public class AreaDef
    {
        public string placeId;
        public int x, z, w, d;
    }

    /// <summary>Walkable layout of one district.</summary>
    /// <summary>A named neighbourhood of a map: a rectangle of cells. Everything is walkable from one to the other.</summary>
    public class SectorDef
    {
        public string id = "", name = "";
        public int x, z, w, d;
        public bool Contains(float px, float pz) => px >= x && px < x + w && pz >= z && pz < z + d;
    }

    public class WorldLayoutDef
    {
        internal WorldLayoutDef ForDevelopment()
        {
            var copy=(WorldLayoutDef)MemberwiseClone();
            copy.buildings=new List<BuildingDef>(buildings);
            copy.props=new List<PropDef>(props);
            copy.areas=new List<AreaDef>(areas);
            return copy;
        }
        public string id = "";                 // id of this map (a whole city); its neighbourhoods are the sectors
        public string name = "";               // shown to the player
        public string busStop = "";            // place id of the district's bus stop: where bus trips arrive
        public int width = 56, depth = 44;
        public List<ZoneDef> zones = new List<ZoneDef>();
        public List<BuildingDef> buildings = new List<BuildingDef>();
        public List<AreaDef> areas = new List<AreaDef>();
        public List<PropDef> props = new List<PropDef>();
        public List<SectorDef> sectors = new List<SectorDef>();   // neighbourhoods of this map (ids match PlaceDef.district)
        public float spawnX, spawnZ;
        public int seaDepth;                   // a town by the sea: the water covers the map from its south edge up to this z, and goes on beyond the map
        public string climate = "";            // "" for a temperate town, "snow" for one under the snow, "farm" for one in the country
    }

    /// <summary>The world: one layout per city ("districts" for historical reasons). Only the city the player is in is turned into a grid and into 3D.</summary>
    public class WorldDef
    {
        public string startDistrict = "";
        public List<WorldLayoutDef> districts = new List<WorldLayoutDef>();

        public WorldLayoutDef District(string id)
        {
            foreach (var d in districts) if (d.id == id) return d;
            return null;
        }

        /// <summary>District where a new life begins.</summary>
        public WorldLayoutDef Start => District(startDistrict) ?? (districts.Count > 0 ? districts[0] : null);
    }
    // ------------------------------------------------------------------ products.json

    /// <summary>A kind of product a factory line can make. Money at price index 1; work in labour hours per unit.</summary>
    public class ProductKindDef
    {
        public string id, name;
        public float price, cost, work;
        public float demand;                   // units a week the market takes at the standard grade and the suggested price
    }

    public class ProductLineDef
    {
        public string id, name;
        public List<ProductKindDef> kinds = new List<ProductKindDef>();
    }

    /// <summary>Grade of a product: cheap and plentiful, regular, or premium.</summary>
    public class ProductStandardDef
    {
        public string id, name, suffix = "";
        public float cost = 1f, price = 1f, demand = 1f, quality = 0.5f, work = 1f;
        public int minUpgrade;                 // renovations the factory needs before it can make this grade
    }

    public class FactoryDef
    {
        public string place, line, brand;
        public List<string> starts = new List<string>();   // kinds already in production when the game begins
    }

    public class ProductFile
    {
        public List<ProductStandardDef> standards = new List<ProductStandardDef>();
        public List<ProductLineDef> lines = new List<ProductLineDef>();
        public List<FactoryDef> factories = new List<FactoryDef>();
        public string defaultLine = "";
        public string supplier = "";           // place whose business sells the raw materials
        public float hoursPerWorker = 40;
        public int maxProducts = 4;
        public float developWeeksOfSales = 1.5f;
        public int developDays = 5;
    }
}
