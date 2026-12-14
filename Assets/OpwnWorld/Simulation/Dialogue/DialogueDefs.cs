using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // Static dialogue content (Resources/Content/dialogues.json). Never mutated during play.
    // A conversation is a short chain of topics: one opener, one or more body topics and a closing line.

    /// <summary>
    /// Context filter shared by topics, lines, replies and reactions. Every field is optional; an empty filter always
    /// matches. All fields are combined with AND.
    /// </summary>
    public class DialogueWhen
    {
        /// <summary>What the NPC is to the player: RelationKind names or the groups family | parent | friends | romance | work.</summary>
        public List<string> kinds = new List<string>();
        public List<string> notKinds = new List<string>();
        public float affinityMin = 0, affinityMax = 100;
        public int npcAgeMin = 0, npcAgeMax = 200, playerAgeMin = 0, playerAgeMax = 200;
        /// <summary>NPC personality bounds (0..1): extroversion | kindness | ambition | diligence.</summary>
        public Dictionary<string, float> traitMin = new Dictionary<string, float>();
        public Dictionary<string, float> traitMax = new Dictionary<string, float>();
        /// <summary>"" | any | none | retired | a profession id.</summary>
        public string npcJob = "";
        /// <summary>happy | ok | sad | stressed (any of the listed).</summary>
        public List<string> npcMood = new List<string>();
        /// <summary>Recent life event of the NPC: job_new | job_lost | promoted | graduated | retired | dating | married | baby | grief.</summary>
        public string npcEvent = "";
        /// <summary>"" | yes | no: the conversation happens at the NPC's workplace.</summary>
        public string npcAtWork = "";
        /// <summary>Place type ids (home, plaza, school, supermarket...).</summary>
        public List<string> places = new List<string>();
        /// <summary>morning | afternoon | evening | night.</summary>
        public List<string> dayparts = new List<string>();
        /// <summary>"" | any | none | a profession id.</summary>
        public string playerJob = "";
        /// <summary>"" | basic | course | any | none.</summary>
        public string playerSchool = "";
        /// <summary>Recent important entry of the player's history that the NPC has heard about:
        /// promotion | job_new | job_lost | school_pass | school_fail | course_done | birthday | hospital | dating | married | breakup | moved | grief | bought_business.</summary>
        public string playerEvent = "";
        /// <summary>What shows on the player's face: bounds on the player's needs (energy, happiness, stress...).</summary>
        public Dictionary<string, float> needMin = new Dictionary<string, float>();
        public Dictionary<string, float> needMax = new Dictionary<string, float>();
        /// <summary>Number of finished conversations with this NPC (0 = first time they talk).</summary>
        public int talksMin = 0, talksMax = int.MaxValue;
        /// <summary>Memory flags the NPC keeps about the player (set by replies through "remember").</summary>
        public string flag = "", notFlag = "";
        /// <summary>Days since <see cref="flag"/> was set.</summary>
        public int flagDaysMin = 0, flagDaysMax = int.MaxValue;
        /// <summary>Flirting needs two free adults who are not family and are close in age.</summary>
        public bool romanceOk;
        /// <summary>"" | yes | death | no: the NPC has fresh news about somebody else in town (a death is told apart from the rest).</summary>
        public string gossip = "";
        /// <summary>"" | yes | no.</summary>
        public string sameHousehold = "";
        /// <summary>"" | recession | stable | expansion.</summary>
        public string economy = "";
        /// <summary>"" | good | bad: how the conversation went so far (used by closing lines).</summary>
        public string tone = "";

        /// <summary>How many constraints this filter declares. Specific lines win over generic ones.</summary>
        public int Specificity()
        {
            int n = 0;
            if (kinds.Count > 0) n++;
            if (notKinds.Count > 0) n++;
            if (affinityMin > 0 || affinityMax < 100) n++;
            if (npcAgeMin > 0 || npcAgeMax < 200) n++;
            if (playerAgeMin > 0 || playerAgeMax < 200) n++;
            n += traitMin.Count + traitMax.Count + needMin.Count + needMax.Count;
            if (npcJob != "") n++;
            if (npcMood.Count > 0) n++;
            if (npcEvent != "") n++;
            if (npcAtWork != "") n++;
            if (places.Count > 0) n++;
            if (dayparts.Count > 0) n++;
            if (playerJob != "") n++;
            if (playerSchool != "") n++;
            if (playerEvent != "") n++;
            if (talksMin > 0 || talksMax < int.MaxValue) n++;
            if (flag != "") n++;
            if (notFlag != "") n++;
            if (romanceOk) n++;
            if (gossip != "") n++;
            if (sameHousehold != "") n++;
            if (economy != "") n++;
            if (tone != "") n++;
            return n;
        }
    }

    /// <summary>What the player needs to be able to say a reply. A locked reply stays visible and shows the reason.</summary>
    public class DialogueRequireDef
    {
        public Dictionary<string, float> attr = new Dictionary<string, float>();   // attribute key -> minimum
        public Dictionary<string, float> need = new Dictionary<string, float>();   // need key -> minimum (e.g. energy)
        public float affinity;                                                     // minimum affinity with the NPC
        public float money;                                                        // cash at hand, at price index 1

        public bool IsEmpty => attr.Count == 0 && need.Count == 0 && affinity <= 0 && money <= 0;
    }

    /// <summary>One thing the NPC may say. Variants of the same beat differ by their filter (personality, mood, age...).</summary>
    public class DialogueLineDef
    {
        public string id = "";
        public string text = "";
        public DialogueWhen when = new DialogueWhen();
    }

    public class DialogueReplyDef
    {
        public string id = "";
        public string text = "";
        /// <summary>Hidden unless it matches.</summary>
        public DialogueWhen when = new DialogueWhen();
        /// <summary>Shown but locked unless satisfied.</summary>
        public DialogueRequireDef requires = new DialogueRequireDef();
        /// <summary>Only between two adults (18+).</summary>
        public bool adult;
        /// <summary>Affinity change, applied exactly as declared.</summary>
        public float affinity;
        /// <summary>Allowed types: need | attr | skill | knowledge | perf | stat. Money never moves through effects.</summary>
        public List<EffectDef> effects = new List<EffectDef>();
        /// <summary>Memory flags the NPC sets or drops about the player (several may be listed, separated by spaces).</summary>
        public string remember = "", forget = "";
        /// <summary>"" | lend | repay | forgive | tip | gossip.</summary>
        public string action = "";
        /// <summary>Extra calendar minutes this reply takes (helping with something on the spot).</summary>
        public int minutes;
        /// <summary>Category or topic id the conversation moves to next.</summary>
        public string leads = "";
        /// <summary>The NPC wraps up right after reacting.</summary>
        public bool ends;
        /// <summary>What the NPC answers; the most specific matching variant is preferred.</summary>
        public List<DialogueLineDef> reactions = new List<DialogueLineDef>();
    }

    public class DialogueTopicDef
    {
        public string id = "";
        public string category = "smalltalk";
        /// <summary>opener | body | closer.</summary>
        public string role = "body";
        /// <summary>May be used when a child (under 13) takes part. Everything else is hidden from children.</summary>
        public bool kidSafe;
        /// <summary>Only between two adults (18+).</summary>
        public bool adult;
        public float weight = 1f;
        /// <summary>The NPC does not bring the topic up again before this many days.</summary>
        public int repeatDays = 3;
        /// <summary>Money involved (favours), at price index 1. Shown through {amount}.</summary>
        public float amount;
        public DialogueWhen when = new DialogueWhen();
        public List<DialogueLineDef> lines = new List<DialogueLineDef>();
        public List<DialogueReplyDef> replies = new List<DialogueReplyDef>();
    }

    public class DialogueSettings
    {
        public int minutesPerExchange = 5;
        public int minExchanges = 2, maxExchanges = 4;
        public int maxReplies = 4;
        public int maxTalksPerDay = 3;         // per NPC
        public int minNpcAge = 3;
        public int npcEventDays = 45;          // how long an NPC keeps talking about something that happened to them
        public int playerEventDays = 30;       // how long the player's news stay fresh
        public int gossipDays = 120;
        public int griefDays = 60;
    }

    public class DialogueFile
    {
        public DialogueSettings settings = new DialogueSettings();
        /// <summary>Category id -> how it reads in "vocês conversaram sobre ...". Empty = not mentioned.</summary>
        public Dictionary<string, string> categories = new Dictionary<string, string>();
        public List<DialogueTopicDef> topics = new List<DialogueTopicDef>();
    }
}
