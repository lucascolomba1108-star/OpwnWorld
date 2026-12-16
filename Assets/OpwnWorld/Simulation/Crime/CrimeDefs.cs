using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>One thing the player can do outside the law (crime.json). Everything here is a game rule: odds, loot and risk.</summary>
    public class CrimeDef
    {
        public string id, name, desc = "";
        public string kind = "physical";       // physical | cyber
        public List<string> places = new List<string>();   // place types that offer it ("home" = the player's own home)
        public int minutes = 30;
        public string skill = "furtividade";
        public string attr = "";               // attribute that helps
        public float difficulty;               // 0..100
        public float lootMin, lootMax;         // at price index 1
        public string loot = "cash";           // cash | goods | vehicle
        public string victim = "business";     // business | household | bank | company | world
        public float heat;                     // police attention it draws
        public float trace;                    // digital trace it leaves (cyber)
        public float evidence;                 // what a clean job leaves behind for the investigators
        public int severity = 1;               // 1..4: weighs on the sentence
        public float rep;                      // name made on the street
        public int minRank = -1;               // -1 anyone; otherwise the gang rank it takes
        public bool night;                     // only between 22h and 5h
        public int cooldownHours;
        public string requiresItem = "";
    }

    public class CrimeRankDef
    {
        public string id, name;
        public float rep;                      // street name needed
        public float weeklyCut;                // paid by the gang every week, at price index 1
    }

    public class GangJobDef
    {
        public string id, name, desc = "";
        public string kind = "watch";          // watch | run | collect | calm
        public int minRank;
        public int minutes = 120;
        public float pay;                      // at price index 1
        public float rep, heat;
    }

    public class CrimeFile
    {
        public int minAge = 18;
        public string gangName = "", gangSector = "";
        public string hideout = "", prison = "", station = "";
        public float gangWeeklyIncome = 900;
        public float joinRep = 6;
        public List<int> sentenceDays = new List<int>();          // by severity 1..4
        public Dictionary<string, float> presence = new Dictionary<string, float>();   // police presence by neighbourhood, 0..1
        public List<CrimeRankDef> ranks = new List<CrimeRankDef>();
        public List<CrimeDef> crimes = new List<CrimeDef>();
        public List<GangJobDef> jobs = new List<GangJobDef>();
        public List<string> pickups = new List<string>();         // place types where smuggled packages arrive
        public List<string> cleanRecordProfessions = new List<string>();
        public PrisonConfig jail = new PrisonConfig();             // life behind bars (CrimePrison.cs)
    }

    /// <summary>An investigation the police keeps open on the player.</summary>
    public class CaseState
    {
        public string id = "", crimeId = "", title = "";
        public bool cyber;
        public float evidence;                 // 0..100: at 100 a warrant comes out
        public int severity = 1;
        public int counts = 1;                 // how many times the same crime was pinned on this case
        public long openedDay, lastDay;
    }

    public class ConvictionState
    {
        public long day;
        public int days;
        public string text = "";
    }

    /// <summary>A smuggling run for the gang: fetch a package where it came in and take it to the hideout.</summary>
    public class RunState
    {
        public string pickup = "", drop = "";
        public bool carrying;
        public double pay;
        public long deadlineDay;
    }

    public class CrimeState
    {
        public float heat;                     // 0..100: how much the police is looking at the player
        public float trace;                    // 0..100: digital trail
        public float rep;                      // name on the street
        public bool member;
        public int rank;
        public string stashAccountId = "", gangAccountId = "";
        public double goods;                   // stolen goods waiting for a buyer (value)
        public double hotCar;                  // stolen car waiting for the scrapyard (value)
        public List<CaseState> cases = new List<CaseState>();
        public List<ConvictionState> record = new List<ConvictionState>();
        public int crimes, arrests, daysServed;
        public long lastCrimeDay = -100;
        public long anonUntilDay = -1, lawyerUntilDay = -1, hostileUntilDay = -1;
        public RunState run;
        public Dictionary<string, long> cooldown = new Dictionary<string, long>();
        public double launderedThisWeek;
        public float gangHeat = 20;            // how hard the police is pressing the gang
        public bool warrant;                   // the police is coming (or has just caught the player)
        public string arrestText = "";
        public bool surrendered;
        public bool jailPending, serving;
        public int jailDays;
        public HeistState heist;               // a robbery under way (see HeistDefs)
        public FightState fight;               // an exchange of fire under way
        public ChaseState chase;               // a getaway under way
        public Dictionary<string, HeistPlan> plans = new Dictionary<string, HeistPlan>();   // by place
        public Dictionary<string, int> stock = new Dictionary<string, int>();      // units carried to sell in the street, by product
        public Dictionary<string, float> turf = new Dictionary<string, float>();   // how worked each neighbourhood's corners are, 0..1
        public PrisonState prison;             // the term in course, or what it left (CrimePrison.cs); null in a save from before the weeks
        public BadgeState badge = new BadgeState();   // the police officer's side business (CrimeBadge.cs)
    }
}
