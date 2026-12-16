using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Who sits where: one record per office and place (the council of a town, its mayor, the assembly of the country...).</summary>
    public class ChamberState
    {
        public string office = "", scope = "";   // scope: a town id, or "country"
        public Dictionary<string, int> seats = new Dictionary<string, int>();   // party -> seats (legislative)
        public string holderId = "", holderParty = "";   // who governs (executive)
        public long termStart, termEnd;
        public float share;                     // share of the vote the holder was elected with
    }

    public class CandidateState
    {
        public string id = "", party = "";
        public float recognition, reach;        // reach: how far the campaign got (the player's is kept by neighbourhood)
        public bool incumbent;
        public int votes;
        public bool elected;
    }

    public class RaceState
    {
        public string office = "", scope = "";
        public List<CandidateState> candidates = new List<CandidateState>();
        public int round = 1;                   // 2: a second round between the two most voted
        public bool decided;
        public int turnout;
    }

    public class ElectionState
    {
        public string level = "";               // town | country
        public long day, runoffDay;
        public List<RaceState> races = new List<RaceState>();
        public Dictionary<string, string> ballot = new Dictionary<string, string>();   // the player's own vote: "office:scope" -> candidate
        public bool held, closed;
    }

    public class CampaignState
    {
        public string office = "", scope = "";
        public List<string> promises = new List<string>();
        public Dictionary<string, float> reach = new Dictionary<string, float>();   // neighbourhood (town races) or town (country races) -> 0..100
        public long lastRallyDay = -1, lastAdsDay = -1, lastFundDay = -1, lastCanvassDay = -1;
        public int debates;                     // debates attended
        public float debatePoints;              // of the debate in course
        public int debateAsked = -1;            // -1: no debate in course
        public List<string> debateUsed = new List<string>();
        public long lastDebateDay = -1;
        public double raised, spent;
    }

    public class PromiseTrack
    {
        public string id = "";
        public float baseline;                  // where the lever stood when the mandate began
        public bool kept;
    }

    public class MandateState
    {
        public string office = "", scope = "";
        public long since, ends;
        public int terms = 1;                   // consecutive terms in this office
        public float approval = 55;
        public List<PromiseTrack> promises = new List<PromiseTrack>();
        public string bill = "";                // what the chamber votes this week
        public string vote = "";                // the player's vote on it: yes | no | abstain | "" (not yet)
        public string sent = "";                // executives: the bill the chamber sent for signature
        public string proposal = "";            // executives and ministers: what they put to the chamber this week
        public List<string> options = new List<string>();   // what could be proposed this week
        public int votes, absences, passed;
        public int served;                      // times the residents were received this season
        public List<string> recent = new List<string>();   // bills already seen, so they do not come back at once
    }

    /// <summary>What the governments decided, as multipliers and steps applied by the economy, the police and the schools.</summary>
    public class PolicyState
    {
        public float incomeTax, businessTax, spending;                                    // country: -0.3..0.3 and -0.2..0.2
        public Dictionary<string, float> police = new Dictionary<string, float>();        // town -> -1..1
        public Dictionary<string, float> schools = new Dictionary<string, float>();       // town -> -1..1
    }

    public class ElectionRecord
    {
        public int year;
        public string office = "", scope = "", winner = "", party = "";
        public float share;
        public bool player;
    }

    public class PoliticsState
    {
        public long salt;
        public bool founded;                    // the first governments were formed
        public List<ChamberState> chambers = new List<ChamberState>();
        public ElectionState election;          // the one of this year, if any
        public PolicyState policy = new PolicyState();
        public List<ElectionRecord> history = new List<ElectionRecord>();

        // The player.
        public string partyId = "";
        public bool member;                     // signed up (before that, somebody who just turns up at the meetings)
        public float standing;                  // weight inside the party, 0..100
        public long joinedDay = -1, lastPartyDay = -1, lastMeetingDay = -1, lastLeafletDay = -1, lastEventDay = -1;
        public double givenSeason;              // money given to the party this season
        public string ticket = "";              // office the party nominated the player for (valid for the next election of that office)
        public string primaryTried = "";        // offices whose nomination was lost in this cycle, separated by commas
        public CampaignState campaign;
        public MandateState mandate;
        public List<string> held = new List<string>();   // offices once held
        public float exposure;                  // what could still come out, 0..100
        public long barredUntil = -1;
        public bool autoVote = true;            // votes with the party when the player does not vote
        public int wins, losses, scandals;
        public int servedTotal, organized, lawsPassed;   // what was done with the time in public life
    }
}
