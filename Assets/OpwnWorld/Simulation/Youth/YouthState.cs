using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>An extracurricular club of the school (clubs.json).</summary>
    public class ClubDef
    {
        public string id, name;
        public string desc = "";
        public int minAge = 6, maxAge = 17;
        /// <summary>What one session trains: an attribute or a skill id -> points per session (already on the scale of the short year).</summary>
        public Dictionary<string, float> trains = new Dictionary<string, float>();
        public int sessions = 2;               // sessions in a school week
        public float energy = 4;               // energy lost per session
        public float stress = 0;               // stress gained per session (negative relieves it)
        public string crowd = "";              // the crowd it leans to (see YouthSystem.Crowds)
        public string finale = "none";         // season finale: match | recital | olympiad | none
        public string finaleName = "";         // "Campeonato escolar"
        public string finaleKey = "";          // attribute or skill that decides the finale
        public string joinMark = "";           // life mark earned by joining
        public string winMark = "";            // life mark earned by winning the finale
        public bool service;                   // community work: counts towards kindness in the upbringing
    }

    public class ClubFile { public List<ClubDef> clubs = new List<ClubDef>(); }

    /// <summary>A club the player belongs to. The counters of the school year are cleared after the finale.</summary>
    public class ClubMembership
    {
        public string clubId = "";
        public long since;
        public float weeks;       // school weeks since the last finale
        public float attended;    // of those weeks, how much of the sessions the player was there for (0..weeks)
        public int wins;
        public bool forbidden;    // the parents keep the player away while grounded (remembered to say it once)
    }

    /// <summary>
    /// Everything the childhood and adolescence rules remember (see Youth/YouthSystem). Only public fields with safe
    /// defaults: an old save simply has none of it.
    /// </summary>
    public class YouthState
    {
        // allowance and the negotiation with the parents
        public float allowanceFactor = 1f;        // 0.5 .. 2 on what the family pays every week
        public long raiseAskedDay = -100000;      // day of the last request for a raise (the cooldown counts from here)
        public float askPenalty;                  // a broken promise makes the next request harder
        public float trust;                       // -20..20: how much the parents trust the player's word
        public string promiseKind = "";           // "" | grades | chores
        public long promiseDay;
        public float promiseRaise;                // the part of the factor that depends on keeping the promise
        public float promiseTarget;               // grades: the mark the next exam must reach
        public int promiseChoresBase;             // chores: the counter when the promise was made
        public int promisesKept, promisesBroken;

        // grounding
        public long groundedUntil;                // grounded while today is before this day
        public bool groundedNotified;
        public int choresDone;                    // household chores done while a dependent
        public long reliefDay = -1;               // chores take time off the grounding, a few per day
        public int reliefToday;
        public string sneakInvite = "";           // invitation waiting for the player to choose between staying home and sneaking out
        public int timesCaught;

        public Dictionary<string,int> projects=new Dictionary<string,int>();

        // popularity and the crowd
        public float popularity = 40f;            // 0..100 at school
        public float popBonus;                    // what events added, wearing off week by week
        public string group = "";                 // crowd the player belongs to ("" = none yet)
        public Dictionary<string, float> crowd = new Dictionary<string, float>();   // leaky score of each crowd

        // clubs
        public List<ClubMembership> clubs = new List<ClubMembership>();
        public int weekSchoolDays, weekAttended;  // school days of the week that is closing, and those the player went to
        public float entranceBonus;               // lasting bonus on the entrance score, earned in academic finales
        public List<string> finaleAsked = new List<string>();
        public Dictionary<string, float> finaleEdge = new Dictionary<string, float>();   // club -> what the player's choices before the final added
        public string finaleClub = "";            // club of the decision waiting for an answer

        // upbringing (counters of the stage of life that ends at the next birthday of 6, 12 or 18)
        public int stageChores, stageGroundedDays, stageClubWeeks, stageWins, stageServiceWeeks;
        public int weekGroundedDays;
        public List<string> upbringing = new List<string>();
    }
}
