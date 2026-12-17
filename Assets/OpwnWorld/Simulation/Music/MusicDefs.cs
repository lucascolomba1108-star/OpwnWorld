using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    // ------------------------------------------------------------------ content (music.json)

    /// <summary>A way of making music with its own level, 0 to 100: an instrument the player owns, or the voice.</summary>
    public class InstrumentDef
    {
        public string id, name;
        public string item = "";                 // the item that must be owned ("" for the voice)
        public bool voice;
        public float lessonPrice = 22;           // one hour with a teacher, at price index 1
        public Dictionary<string, float> styles = new Dictionary<string, float>();   // how well it suits each style of music (0..1)
    }

    public class FameStageDef
    {
        public string id, name;
        public float min;                        // fame points (0..100) from which the stage is reached
    }

    /// <summary>A kind of appearance in public, from the street corner to the festival.</summary>
    public class TierDef
    {
        public string id, name;
        public List<string> places = new List<string>();      // place types where it happens
        public int from = 9, to = 21;                         // hours between which it can start
        public int minutes = 90;
        public int capacity = 30;
        public Dictionary<string, int> capacities = new Dictionary<string, int>();   // by place type, when it differs
        public int moments = 1;                               // decisions (events of context "show")
        public int songs = 3;                                 // songs of the set
        public float tip;                                     // what each person of the crowd leaves, at price index 1
        public float spend;                                   // what each one spends at the place, at price index 1
        public float fee;                                     // base pay of the house, at wage index 1
        public float minFame;
        public Dictionary<string, float> minFames = new Dictionary<string, float>();   // by place type
        public float minLevel = 0;                            // level in the best instrument or voice
        public string activity = "";
        public float convert = 0.08f;                         // share of the strangers of the crowd who become fans
        public float rep = 0.1f;                              // reputation a good night earns
        public float energy = 6;

        public int CapacityAt(string placeType) => capacities.TryGetValue(placeType ?? "", out int c) ? c : capacity;
        public float MinFameAt(string placeType) => minFames.TryGetValue(placeType ?? "", out float f) ? f : minFame;
    }

    public class LabelDef
    {
        public string id, name, tag = "";
        public float minFame = 20;
        public int minSongs = 4, minFans = 100;
        public float minQuality = 40;            // average of the best songs
        public float advance = 1000;             // paid on signing, at wage index 1, at the top of fame
        public float share = 0.2f;               // part of the sales that is the artist's (after the advance is recovered)
        public float reach = 100;                // people the label reaches by itself each season
        public float buzz = 25;                  // publicity of every release
        public int termSeasons = 28;
    }

    public class MusicBalance
    {
        public int songLimit = 40;
        public float levelCap = 100, practiceGain = 1f, lessonGain = 3.2f, lessonCapMargin = 8;
        public int lessonMinutes = 60, practiceMinutes = 60, composeMinutes = 90, teachMinutes = 60;
        public float teachPay = 26;
        public int teachPerWeek = 6;
        public float fameFans = 0.6f, fameReputation = 0.2f, fameRepertoire = 0.2f;
        public int fanDecayDays = 14;
        public float fanDecay = 0.97f, followersPerFan = 0.25f, fansPerPost = 0.2f;
        public float singlePrice = 1.1f, albumPrice = 7.5f, singleCost = 140, albumCost = 850;
        public int albumMin = 5, albumMax = 12;
        public float independentReach = 18, distributionFee = 0.1f, labelCushion = 6000;
        public int chartSize = 10, chartHit = 3;
        public float promoPerBuzz = 9, promoMaxBuzz = 100;
        public float songSalePrice = 95, rightsPerSeason = 22;
        public int rightsSeasons = 12, bandMax = 3, bandInviteCooldown = 14, gigsMax = 5, askCooldown = 7;
        public float missedFame = -2;
        public int idolFans = 20000;
    }

    public class MusicWords
    {
        public List<string> patterns = new List<string>(), adjectives = new List<string>(), nouns = new List<string>(), cities = new List<string>();
        public Dictionary<string, List<string>> styleNouns = new Dictionary<string, List<string>>();
        public List<string> actFirst = new List<string>(), actSecond = new List<string>();
    }

    public class MusicFile
    {
        public MusicBalance balance = new MusicBalance();
        public List<FameStageDef> fame = new List<FameStageDef>();
        public List<InstrumentDef> instruments = new List<InstrumentDef>();
        public List<TierDef> tiers = new List<TierDef>();
        public List<LabelDef> labels = new List<LabelDef>();
        public MusicWords words = new MusicWords();

        public InstrumentDef Instrument(string id) { foreach (var i in instruments) if (i.id == id) return i; return null; }
        public TierDef Tier(string id) { foreach (var t in tiers) if (t.id == id) return t; return null; }
        public LabelDef Label(string id) { foreach (var l in labels) if (l.id == id) return l; return null; }

        public static readonly string[] RequiredTiers = { "rua", "microfone", "palco", "abertura", "festival" };

        /// <summary>Fails fast on mistakes of music.json: a lesson without an instrument or a tier nobody can play is a silent bug.</summary>
        public void Validate(ContentDatabase db)
        {
            const string f = "music.json: ";
            if (balance.songLimit < 5 || balance.albumMin < 2 || balance.albumMax < balance.albumMin || balance.albumMax > balance.songLimit) throw new FormatException(f + "song limits make no sense");
            if (fame.Count < 2 || fame[0].min != 0) throw new FormatException(f + "the ladder of fame must start at 0 and have steps");
            for (int i = 1; i < fame.Count; i++) if (fame[i].min <= fame[i - 1].min) throw new FormatException(f + "the ladder of fame must rise");
            if (instruments.Count < 3) throw new FormatException(f + "needs instruments and a voice");
            bool voice = false;
            var seen = new HashSet<string>();
            foreach (var i in instruments)
            {
                if (string.IsNullOrEmpty(i.id) || !seen.Add(i.id)) throw new FormatException(f + "instrument '" + i.id + "' is missing an id or defined twice");
                if (i.voice) voice = true;
                else if (!db.items.ContainsKey(i.item ?? "")) throw new FormatException(f + "instrument '" + i.id + "' needs an item that exists");
                foreach (var style in PhoneMedia.Styles) if (!i.styles.ContainsKey(style.id)) throw new FormatException(f + "instrument '" + i.id + "' says nothing about style '" + style.id + "'");
                foreach (var kv in i.styles) if (PhoneMedia.StyleOf(kv.Key) == null || kv.Value < 0 || kv.Value > 1) throw new FormatException(f + "instrument '" + i.id + "' has a bad style '" + kv.Key + "'");
                if (i.lessonPrice <= 0) throw new FormatException(f + "instrument '" + i.id + "' has a free lesson");
            }
            if (!voice) throw new FormatException(f + "the voice is missing");
            foreach (string id in RequiredTiers) if (Tier(id) == null) throw new FormatException(f + "tier '" + id + "' is missing");
            foreach (var t in tiers)
            {
                if (t.places.Count == 0 || t.moments < 1 || t.songs < 1 || t.minutes < 15 || t.capacity < 5) throw new FormatException(f + "tier '" + t.id + "' is incomplete");
                foreach (var p in t.places) if (!db.placeTypes.ContainsKey(p)) throw new FormatException(f + "tier '" + t.id + "' happens at unknown place type '" + p + "'");
                if (!db.activities.ContainsKey(t.activity ?? "")) throw new FormatException(f + "tier '" + t.id + "' needs an activity that exists");
                if (t.from < 0 || t.to > 24 || t.from >= t.to) throw new FormatException(f + "tier '" + t.id + "' has no hours");
            }
            if (labels.Count < 1) throw new FormatException(f + "needs at least one label");
            var tags = new HashSet<string>();
            foreach (var l in labels)
            {
                if (string.IsNullOrEmpty(l.id) || !seen.Add("label:" + l.id)) throw new FormatException(f + "label '" + l.id + "' is missing an id or defined twice");
                if (l.tag.Length != 3 || !tags.Add(l.tag)) throw new FormatException(f + "label '" + l.id + "' needs its own three letters");
                if (l.advance <= 0 || l.share <= 0 || l.share >= 1 || l.reach <= 0 || l.termSeasons < 4) throw new FormatException(f + "label '" + l.id + "' has bad terms");
            }
            foreach (var s in new[] { "activity:musica_aula", "activity:musica_ensaio", "activity:musica_ensinar", "activity:musica_compor", "activity:practice_music" })
                if (!db.activities.ContainsKey(s.Substring(9))) throw new FormatException(f + "activity '" + s.Substring(9) + "' is missing");
            if (words.patterns.Count == 0 || words.adjectives.Count == 0 || words.nouns.Count < 4 || words.cities.Count == 0 || words.actFirst.Count == 0 || words.actSecond.Count == 0)
                throw new FormatException(f + "the word lists are too short");
            foreach (var style in PhoneMedia.Styles)
                if (!words.styleNouns.TryGetValue(style.id, out var list) || list.Count == 0) throw new FormatException(f + "no words for style '" + style.id + "'");
        }
    }

    // ------------------------------------------------------------------ state

    public class SongState
    {
        public string id = "", title = "", style = "pop", instrument = "";
        public float quality;
        public long day;
        public int plays;
        public bool released;                 // already on a record
        public bool sold;                     // sold to another artist; the rights still pay
        public string buyer = "";
        public float rights;                  // what the rights pay each season, at wage index 1
        public int rightsLeft;
    }

    public class GigState
    {
        public string id = "", tier = "palco", placeId = "", origin = "";
        public long day;
        public int hour = 20;
        public double fee;
    }

    /// <summary>The show the player is in the middle of: what the moments decided so far.</summary>
    public class ShowPlay
    {
        public string tier = "", placeId = "", gigId = "";
        public int moments, asked, fans;
        public float points, crowd;
        public double fee;
        public List<string> used = new List<string>();
    }

    public class ReleaseState
    {
        public string id = "", title = "", kind = "single", label = "";
        public List<string> songs = new List<string>();
        public long day;
        public float quality, buzz;
        public int seasons;
        public float share = 1f;              // the artist's part of what the sales bring in (1 = all of it)
        public long units, lastUnits, lastSeason = -1;
        public double revenue;
        public int peak;                      // best place in the chart (0 = never charted)
        public bool active = true;
    }

    public class ContractState
    {
        public string label = "";
        public long since;
        public int seasonsLeft;
        public float share;
        public double advance, unrecouped;
        public int releases;
    }

    public class OfferState
    {
        public string label = "";
        public long until;
        public double advance;
        public float share;
    }

    public class BandState
    {
        public string name = "";
        public List<string> members = new List<string>();
        public long since;
        public int rehearsals, shows;
    }

    public class ChartEntry
    {
        public int rank;
        public string act = "", title = "";
        public long units;
        public bool mine;
    }

    public class MusicCareerState
    {
        public long salt;
        public int seq, rolls;
        public Dictionary<string, float> levels = new Dictionary<string, float>();
        public List<SongState> songs = new List<SongState>();
        public List<GigState> gigs = new List<GigState>();
        public ShowPlay show;
        public Dictionary<string, long> until = new Dictionary<string, long>();   // cooldowns: "ask:place", "invite"
        public float fans, inspiration;
        public int shows, hits, bestCrowd, stage;
        public long lastShowDay = -1000, streetDay = -1, micDay = -1, teachWeek = -1;
        public int streetToday, taughtThisWeek;
        public double weekFees, earned, lastSales;
        public bool teaching;
        public ContractState contract;
        public OfferState offer;
        public List<ReleaseState> releases = new List<ReleaseState>();
        public BandState band;
    }
}
