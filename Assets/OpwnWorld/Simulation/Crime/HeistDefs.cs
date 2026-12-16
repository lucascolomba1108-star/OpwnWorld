using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>A place worth robbing in a planned way (heists.json). Game rules only: what is there, how well it is kept and what it costs to be caught.</summary>
    public class HeistDef
    {
        public string id, name, desc = "";
        public List<string> places = new List<string>();   // place types
        public int severity = 3;               // 1..4, weighs on the sentence
        public string loot = "cash";           // cash | goods
        public string victim = "business";     // business (the place's own account) | treasury
        public float lootMin, lootMax;         // everything there is to take, at price index 1
        public float share = 0.3f;             // at most this much of what the victim has in its account
        public float counter = 0.4f;           // part of it within reach without opening the vault
        public float vault = 50;               // work the vault takes
        public int guards = 1;
        public float response = 12;            // what every moment inside adds to the alarm
        public float minRep;                   // name on the street it takes
        public int crewMin, crewMax = 2;
        public float intelNeeded;              // how well the place must be known before anybody goes in
        public bool quiet = true, armed = true;   // ways of going in that the place allows
        public int cooldownDays = 7;
        public float heat = 30, evidence = 30, rep = 8;
        public float pursuit = 1;              // how hard the police comes after whoever leaves with the bag
    }

    /// <summary>A job in the group, and the skill that counts for it.</summary>
    public class CrewRoleDef
    {
        public string id, name, desc = "";
        public string skill = "";
        public float share = 0.12f;            // of the haul, for somebody of average level
    }

    /// <summary>A stretch of road during a getaway: it favours speed, knowing the streets or disappearing.</summary>
    public class ChaseSegmentDef
    {
        public string id, name, text = "";
        public float speed, cut, hide;         // added to the odds of each way out
        public float crash;                    // extra damage when speed goes wrong
    }

    public class HeistFile
    {
        public List<HeistDef> heists = new List<HeistDef>();
        public List<CrewRoleDef> roles = new List<CrewRoleDef>();
        public List<ChaseSegmentDef> segments = new List<ChaseSegmentDef>();
    }

    public class CrewMember
    {
        public string npcId = "", name = "", role = "";
        public float level;                    // 0..100 at the job they were called for
        public float share;                    // of the haul
    }

    /// <summary>What the player knows of one place and who agreed to go in with them.</summary>
    public class HeistPlan
    {
        public float intel;                    // 0..100
        public List<CrewMember> crew = new List<CrewMember>();
        public long lastDay = -1000;           // the place stays full of police for a while after a job
        public int done;
    }

    /// <summary>An exchange of fire, round by round.</summary>
    public class FightState
    {
        public string foe = "";                // who is on the other side, as shown
        public float pressure;                 // how hard they press: at zero the way is open
        public float cover = 50;               // 0..100
        public int round;
        public int hits;                       // people the player's side hit
        public bool critical;                  // badly hurt: the next one may be the last
        public long clock;
        public List<string> log = new List<string>();
    }

    /// <summary>A getaway, stretch by stretch.</summary>
    public class ChaseState
    {
        public float lead;                     // 0 caught .. 100 gone
        public float damage;                   // 0..100: the car (or the runner's breath)
        public int round;
        public string segment = "";
        public string ride = "foot";           // foot | bike | hot | own
        public string rideName = "";
        public string vehicleId = "";          // the player's own vehicle, when that is what they drive
        public float power;                    // 0..100
        public float press = 1;                // how many cars join every stretch
        public string caseId = "", caseTitle = "";   // outside a robbery: what the player answers for if this ends badly
        public int caseSeverity = 1;
        public long clock;
        public List<string> log = new List<string>();
    }

    /// <summary>A robbery under way.</summary>
    public class HeistState
    {
        public string targetId = "", placeId = "", approach = "";   // quiet | armed
        public string phase = "entry";         // entry | inside | police
        public float alarm, rate;              // 0..100, and what each moment adds
        public double haul;                    // everything there is to take
        public float bagged;                   // 0..1 of it already in the bag
        public float vaultLeft;
        public bool vaultOpen, guardsDown, wired;   // wired: the alarm was dealt with
        public bool shots;
        public int hits;                       // people hit in an exchange of fire
        public int turns;
        public float intel;
        public long clock;                     // the minute it stands at: time moving on means the player walked away
        public List<CrewMember> crew = new List<CrewMember>();
        public List<string> log = new List<string>();
    }
}
