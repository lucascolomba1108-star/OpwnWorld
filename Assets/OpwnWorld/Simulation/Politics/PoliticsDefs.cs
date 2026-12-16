using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ------------------------------------------------------------------ content (politics.json, opportunities.json)

    public class PartyDef
    {
        public string id, name;
        public string tag = "";            // two or three letters
        public string motto = "";
        public float axis;                 // -1 less tax and less State .. +1 more public services
        public string color = "#888888";
    }

    public class OfficeDef
    {
        public string id, name;
        public string level = "town";      // town (the city the candidate lives in) | country (the four cities together)
        public bool executive;             // governs: proposes and vetoes instead of just voting
        public bool appointed;             // not elected: chosen by whoever governs
        public int seats = 1;              // seats of the chamber (legislative offices)
        public int minAge = 18;
        public float salary;               // per season at wage index 1, paid by the treasury
        public float fee;                  // to register a candidacy, at price index 1
        public float minReputation;        // what the name must be worth before anybody takes the candidacy seriously
        public float minRecord;            // deeds behind the name (see PoliticsSystem.Record)
        public List<string> after = new List<string>();   // offices one of which must have been held before...
        public float orReputation = 101;   // ...unless the name is this big
        public string chamber = "";        // legislative office whose chamber votes what this executive proposes
    }

    public class PromiseDef
    {
        public string id, name;
        public string text = "";
        public string level = "town";
        public float axis;                 // which voters like to hear it
        public string lever = "";          // what must move for it to count as kept
        public int direction = 1;          // +1 up, -1 down
    }

    public class BillDef
    {
        public string id, title;
        public string text = "";
        public string level = "town";
        public float axis;                 // -1..1: who in the chamber and in the street is for it
        public string lever = "";          // incomeTax | businessTax | spending | police | schools | "" (symbolic)
        public float delta;                // what it adds to the lever when it passes
        public float appeal;               // -3..3: how the street takes it whatever its side (a pay rise for politicians: -3)
    }

    /// <summary>Something done in life that voters count for (or against) a candidate: a life mark and what it is worth.</summary>
    public class DeedDef
    {
        public string mark = "";
        public float points;
        public string text = "";
    }

    public class PoliticsFile
    {
        public List<DeedDef> deeds = new List<DeedDef>();
        public List<PartyDef> parties = new List<PartyDef>();
        public List<OfficeDef> offices = new List<OfficeDef>();
        public List<PromiseDef> promises = new List<PromiseDef>();
        public List<BillDef> bills = new List<BillDef>();
    }

    public class BoostDef
    {
        public string key = "";            // attr.x | skill.x | stat.x | mark.x | friends | politics.standing | politics.approval
        public float weight = 1;
    }

    /// <summary>
    /// A door that may open: what it takes to be considered at all (conditions), what makes it likelier (boosts), how
    /// often it comes to those who are ready, and what accepting it does.
    /// </summary>
    public class OpportunityDef
    {
        public string id, title;
        public string domain = "";         // politica | musica | esporte | ...
        public string text = "";
        public string needs = "";          // said to the player: what to work on to get here
        public List<ConditionDef> conditions = new List<ConditionDef>();
        public List<BoostDef> boosts = new List<BoostDef>();
        public float chance = 0.2f;        // per season, for somebody fully ready
        public int days = 14;              // how long the offer stands
        public int cooldownDays = 112;
        public bool once;
        public string knock = "";          // label of going after it oneself ("" = it only comes)
        public List<EffectDef> effects = new List<EffectDef>();
    }

    public class OpportunityFile
    {
        public List<OpportunityDef> opportunities = new List<OpportunityDef>();
    }
}
