using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public enum LogKind { Info, Money, Education, Career, Social, Health, Economy, Life }

    public class LogEntry
    {
        public long minute;
        public LogKind kind;
        public string text;
        public bool important;
    }

    public class Txn
    {
        public long day;
        public double amount;
        public string memo;
    }

    public class AccountState
    {
        public string id;
        /// <summary>"character", "household", "business", "treasury", "world".</summary>
        public string ownerKind;
        public string ownerId;
        public string name;
        public double balance;
        public double savings;
        public List<Txn> statement = new List<Txn>();
    }

    public class HouseholdState
    {
        public string id;
        public string name;
        public List<string> memberIds = new List<string>();
        public string accountId;
        public string homePlaceId;
        public double rent;
        public float foodStock;           // meals available at home
        public List<string> upgrades = new List<string>();
        public double debt;               // total unpaid bills, including the earmarked amounts below
        public double rentArrears, condoArrears;
        public int weeksInArrears;        // consecutive weekly settlements with unpaid bills
        public double pocket;             // NPC households: what is left this week for eating out and small purchases
        // The player's own contract (see Economy/Readjustment): rent is nominal between yearly readjustments. 0 = not written yet (follows the price index, as before).
        public double rentIndex;          // price index the rent was last written at
        public double rentBase;           // the base rent that contract was written for (a different one means somebody else changed it)
        public long rentDay = -100000;    // day of that writing
    }

    public class BusinessState
    {
        public string id;
        public string placeId;
        public string name;
        public string accountId;
        /// <summary>Character id, "gov" (public institution) or "corp" (anonymous shareholders).</summary>
        public string ownerId = "corp";
        public List<string> employeeIds = new List<string>();
        public double weekRevenue, weekCosts;
        public double lastRevenue, lastCosts, lastProfit;
        public double trailingProfit;     // smoothed weekly profit, used for valuation
        public float quality = 1f;        // affected by managerial decisions
        // Decisions of the player as owner (see Business/BusinessManagement).
        public float wageFactor = 1f;     // pay policy for the staff: 0.9 below market .. 1.25 the best pay in town
        public int marketing;             // 0..3 weekly publicity level
        public int upgradeLevel;          // 0..3 renovations
        public bool manualHiring;         // true: vacancies wait for the owner instead of filling by themselves
        public float payoutShare = 0.7f;  // share of the weekly profit paid to the owner
        public Dictionary<string, int> extraSlots = new Dictionary<string, int>();   // posts opened by the owner, by profession
        public double lastMarketing;
        // Factories (see Business/Production).
        public List<ProductState> products = new List<ProductState>();
        // Competition (see Business/Competition).
        public string rivalId = "";       // the competitor that is cutting prices against this business
        public int warSeasons;            // seasons the price war still lasts
        public float pressure;            // share of the customers the rival is taking (0..0.3)
        public bool matching;             // the owner is matching the rival's prices while the war lasts
        public int warsWon, warsLost;
        public long warEndDay = -1000;
        public double weekProductRevenue;  // part of weekRevenue that came from own products (their materials are paid apart)
        public double lastProductRevenue, lastMaterials;
        public float lastCapacityUse;      // 0..1+: labour hours the orders asked for, over the hours the line has
        public int productSeq;
        // The price list of a business the player runs (see Business/Pricing).
        public float priceLevel = 1f;     // what the owner charges against the going price of the street (0.7..1.5)
        public double priceIndexAtSet;    // general price index the list was written at (0 = not written yet)
        public long priceListDay = -100000;
        public double weekPricedRevenue;  // part of the week's revenue already at the owner's prices (the rest was paid at the street's)
        public bool autoReadjust;         // the list is written again at the start of every season (needs a manager)
        public List<double> pricePast = new List<double>();   // price index and wage bill at the start of the last seasons (one year back at most)
        public List<double> billPast = new List<double>();
    }

    /// <summary>A product a factory developed and sells every week.</summary>
    public class ProductState
    {
        public string id, name;
        public string line, kind, standard;
        public int priceLevel = 2;         // index into BusinessSystem.PriceSteps
        public int improvements;           // rounds of redesign, each lifts quality
        public long createdDay, launchDay; // sells from launchDay on
        public long refreshDay;            // last redesign: the product is news again from here
        public bool active = true;
        public double lastUnits, lastRevenue, lastMaterials;
        public double totalUnits, totalRevenue;
    }

    public class EconomyState
    {
        public double priceIndex = 1.0;
        public double wageIndex = 1.0;
        public float unemployment = 0.09f;
        public float interestRate = 0.10f;   // yearly
        public float inflation = 0.045f;     // yearly, current pace
        public float growth = 0.02f;         // yearly
        /// <summary>0 = expansion, 1 = stable, 2 = recession.</summary>
        public int phase = 1;
        public int phaseMonthsLeft = 10;     // the cycle runs in months: a season advances it by three
        public string treasuryAccountId;
        public string worldAccountId;
    }

    public class RoutineState
    {
        /// <summary>7 days x 4 periods (index = weekday * 4 + period). Activity ids.</summary>
        public List<string> slots = new List<string>();
    }

    public class PendingEvent
    {
        public string eventId;
        public string npcId;
        public long day;
    }

    /// <summary>A consequence on its way: an event a past choice set in motion.</summary>
    public class ScheduledEvent
    {
        public string eventId = "", npcId = "";
        public long dueDay;
    }

    /// <summary>A job interview in progress: the vacancy, and how the answers are going.</summary>
    public class InterviewState
    {
        public string businessId = "", professionId = "", title = "", placeName = "", shiftId = "", npcId = "", cooldownKey = "";
        public int level;
        public bool partTime, apprentice, intern;
        public double salary;
        public float points;                   // what the answers added to (or took from) the interview score
        public float raise;                    // percent negotiated on top of the offer
        public int asked;
        public List<string> used = new List<string>();
    }

    public class EventsState
    {
        public InterviewState interview;
        /// <summary>How many times each event already happened in this life: what was lived often comes back less.</summary>
        public Dictionary<string, int> seen = new Dictionary<string, int>();
        /// <summary>Life marks the player carries, with the day each was earned (see MarkDef).</summary>
        public Dictionary<string, long> flags = new Dictionary<string, long>();
        public List<ScheduledEvent> scheduled = new List<ScheduledEvent>();
        public PendingEvent pending;
        public Dictionary<string, long> lastFired = new Dictionary<string, long>();
        public long lastDecisionDay = -1;          // day of the last event that waited for a decision (at most one per day)
    }

    public class PhoneMessage
    {
        public long day;
        public string fromId;
        public string from;
        public string text;
        public bool read;
    }

    public class NewsItem
    {
        public long day;
        public string title;
        public string body;
        public string topic = "";   // "" the country and the town; "economia" the central bank, prices and the market; "mundo" other countries
    }

    public class PhoneState
    {
        public List<PhoneMessage> messages = new List<PhoneMessage>();
        public List<NewsItem> news = new List<NewsItem>();
        public PhoneExtras extras = new PhoneExtras();   // chats, Pixy, orders, notices, music, photos (see Smartphone/PhoneExtras.cs)
    }

    public class PlayerMeta
    {
        public int shownTips;
        public bool tipsOff;
        public NeighborhoodState neighborhood=new NeighborhoodState();
        public Dictionary<string, float> stats = new Dictionary<string, float>();
        public Dictionary<string, long> cooldowns = new Dictionary<string, long>();
        public bool gameOver;
        public string causeOfDeath = "";
        public string locationPlaceId = "";
        public string districtId = "";         // walkable district the player is in ("" = the starting one, as in older saves)
        public float posX, posZ;
        public bool hasPos;
        public int lifestyle = 1;              // 0 frugal, 1 normal, 2 comfortable: share of income spent on oneself
        public float homeShare = 0.3f;         // share of income handed to the family while living with them
        public double earnedThisWeek;         // wages, allowance, pension... (not windfalls or asset sales)

        public float Stat(string key) => stats.TryGetValue(key, out var v) ? v : 0f;
        public void AddStat(string key, float d) => stats[key] = Stat(key) + d;
    }

    /// <summary>Root of all mutable state of a playthrough. Everything here is serialized by the SaveSystem.</summary>
    public class GameState
    {
        public DevelopmentState development=new DevelopmentState();
        public LegacyState legacy=new LegacyState();
        public Dictionary<string,int> paint=new Dictionary<string,int>();
        public int version = SaveSerializer.Version;
        public long clock;
        public Rng rng = new Rng();
        public int nextId = 1;
        public string playerId;
        public List<CharacterState> characters = new List<CharacterState>();
        public List<HouseholdState> households = new List<HouseholdState>();
        public List<BusinessState> businesses = new List<BusinessState>();
        public List<AccountState> accounts = new List<AccountState>();
        public EconomyState economy = new EconomyState();
        public Dictionary<string,CommoditySupply> farmSupply = new Dictionary<string,CommoditySupply>();
        public List<FarmQuote> farmQuotes = new List<FarmQuote>();
        public List<FarmPlot> farms = new List<FarmPlot>();
        public RoutineState routine = new RoutineState();
        public EventsState events = new EventsState();
        public PhoneState phone = new PhoneState();
        public PlayerMeta meta = new PlayerMeta();
        public DialogueState dialogue = new DialogueState();   // what NPCs remember from conversations
        public NpcWorldState npcWorld = new NpcWorldState();
        public List<LogEntry> log = new List<LogEntry>();
        public List<UpkeepState> upkeep = new List<UpkeepState>();   // household chores (see Simulation/Household)
        public Emergency emergency = new Emergency();
        public string visitGrave = "";
        public List<string> memorials = new List<string>();
        public GarageState garage = new GarageState();               // the player's vehicles and licence (see Vehicles/VehicleSystem)
        public InitiativeState initiative = new InitiativeState();   // what NPCs proposed to the player (see NPC/InitiativeSystem)
        public FurnitureState furniture = new FurnitureState();      // bought furniture and the layout of the home (see Household/FurnitureSystem)
        public FamilyState family = new FamilyState();               // the player's own family (see Relationships/FamilySystem)
        public CrimeState crime = new CrimeState();
        public SocialState social = new SocialState();               // what the player found out about the people around (see NPC/BondSystem)
        public CreditState credit = new CreditState();               // score, loans, homes owned, the property market and the will (see Economy/BankSystem)
        public WorkState work = new WorkState();                     // the boss, offers from outside and days worked from home (see Career/WorkLife)
        public PoliticsState politics = new PoliticsState();         // parties, elections, offices and what was promised (see Politics/PoliticsSystem)
        public OpportunityState opportunities = new OpportunityState();   // doors that opened and were not answered yet (see Opportunity/OpportunitySystem)
        public ComputerState computer = new ComputerState();         // work found on the net, the lock being picked and parcels on their way (see Computer/ComputerSystem)
        public SportsState sports = new SportsState();               // leagues, teams and the player as an athlete or a supporter (see Sports/SportsSystem)
        public KinState kin = new KinState();                        // engagement, wedding, divorce, pets and the generations played (see Relationships/KinSystem)
        public MacroState macro = new MacroState();                              // other countries, the exchange rate, the central bank, world news and the stock market (see Macro/MacroSystem)
        public MusicCareerState music = new MusicCareerState();                  // instruments, songs, shows, fans, the label and the records (see Music/MusicSystem)
        public YouthState youth = new YouthState();                  // allowance, grounding, popularity, clubs, upbringing (see Youth/YouthSystem)
    }
}
