using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>A country the player cannot visit (yet), but whose economy reaches the one they live in (macro.json).</summary>
    public class CountryDef
    {
        public string id, name, profile = "";
        public string currency = "", currencyPlural = "", code = "";
        public double fx = 1;                  // what one unit of its currency costs at the start, in the money of the game
        public float weight = 0.2f;            // its share of the trade
        public float growth = 0.02f, inflation = 0.03f, rate = 0.05f;   // where its economy tends to, per year
        public float vol = 1f;                 // how much it swings
        public List<string> exports = new List<string>();   // commodities, price groups and sectors it sells
    }

    public class CommodityDef { public string id, name; }

    /// <summary>A family of prices that moves apart from the general index: food, fuel, energy, imported goods.</summary>
    public class PriceGroupDef
    {
        public string id, name;
        public string commodity = "";          // the raw material behind it
        public float commodityWeight;          // how much of a rise in that raw material reaches the shelf
        public float fxWeight;                 // how much of a weaker currency reaches the shelf
        public float basket;                   // its part of what a household spends
    }

    /// <summary>How much a kind of business lives off buyers abroad and off things bought abroad.</summary>
    public class ExposureDef
    {
        public float export;                   // share of its sales that follows foreign demand and the exchange rate
        public float import;                   // share of its supplies priced in foreign money
        public string sector = "";
    }

    public class MarketSectorDef { public string id, name; }

    /// <summary>A company whose shares are traded.</summary>
    public class CompanyDef
    {
        public string id, name, sector = "", desc = "";
        public double price = 20;              // at the start, at price index 1
        public float yield = 0.03f;            // dividends per year, over the price
        public float growth = 1f;              // how much it follows the economy
        public float rate = -0.5f;             // how it takes the interest rate (negative: it suffers when money is dear)
        public float fx;                       // how it takes a weaker currency (positive: an exporter)
        public float vol = 0.012f;             // its own daily noise
    }

    /// <summary>What a piece of world news changes, and for how long.</summary>
    public class WorldEffectDef
    {
        public string key = "";                // see MacroSystem.EffectKeys
        public float value;
        public int days = 14;                  // it fades out over this many days; 0: a change that stays
    }

    public class WorldChainDef
    {
        public string id = "";                 // the event that may follow
        public float chance = 0.5f;
        public int afterMin = 2, afterMax = 7; // days
    }

    public class WorldConditionDef
    {
        public string key = "";                // see MacroSystem.ConditionKeys
        public float min = -1e9f, max = 1e9f;
    }

    /// <summary>A piece of world news (world_events.json): it changes numbers of the economy and may set off others.</summary>
    public class WorldEventDef
    {
        public string id, title = "", text = "";
        public string country = "";            // "" none; an id; "@any"; "@export:x" the biggest seller of x
        public float weight = 1;               // odds of coming up by itself (0: only as a consequence of another)
        public int cooldownDays = 56;
        public bool important;                 // goes to the player's own log as well
        public List<WorldConditionDef> conditions = new List<WorldConditionDef>();
        public List<WorldEffectDef> effects = new List<WorldEffectDef>();
        public List<WorldChainDef> chain = new List<WorldChainDef>();
    }

    public class WorldEventFile { public List<WorldEventDef> events = new List<WorldEventDef>(); }

    public class MacroFile
    {
        public float goal = 0.045f;            // the inflation the central bank aims at
        public float neutralReal = 0.045f;     // interest above inflation that neither heats nor cools
        public int meetingEveryDays = 7;
        public float maxStep = 0.01f, rateFloor = 0.02f, rateCeiling = 0.30f;
        public float dailyEventChance = 0.16f;
        public float fxNoise = 0.004f, fxCarry = 0.6f, fxReversion = 0.02f, passThrough = 0.25f;
        public float tradeFee = 0.005f, gainTax = 0.15f, fxSpread = 0.02f, dividendTax = 0.15f;
        public int minInvestAge = 18;
        public string indexName = "Índice";
        public float indexBase = 1000;
        public List<CommodityDef> commodities = new List<CommodityDef>();
        public List<PriceGroupDef> groups = new List<PriceGroupDef>();
        public List<CountryDef> countries = new List<CountryDef>();
        public Dictionary<string, ExposureDef> exposure = new Dictionary<string, ExposureDef>();
        public List<MarketSectorDef> sectors = new List<MarketSectorDef>();
        public List<CompanyDef> companies = new List<CompanyDef>();
    }

    // ---------------------------------------------------------------------------------------------- state

    public class CountryState
    {
        public string id = "";
        public float growth, inflation, rate;
        public double fx;                      // what one unit of its currency costs today
        public double cpi = 1;                 // its own prices since the start
        public float lastMove;                 // what its central bank did to the rate at its last meeting
    }

    /// <summary>Something a piece of news set in motion, fading out day by day.</summary>
    public class ShockState
    {
        public string key = "";
        public float value;                    // at the start
        public long fromDay;
        public int days;
    }

    public class QueuedWorldEvent
    {
        public string id = "", country = "";
        public long dueDay;
    }

    public class StockState
    {
        public string id = "";
        public double price;
        public double prevClose;               // yesterday's
        public List<float> history = new List<float>();   // the last closes, oldest first
    }

    /// <summary>Shares of a company or units of a foreign currency ("fx:&lt;country&gt;") in the player's name.</summary>
    public class HoldingState
    {
        public string id = "";
        public double units;
        public double cost;                    // what was paid for what is still held
    }

    public class MacroState
    {
        public bool founded;
        public double homeBase = 1;            // the general price index on the day all this started
        public List<CountryState> countries = new List<CountryState>();
        public List<ShockState> shocks = new List<ShockState>();
        public List<QueuedWorldEvent> queue = new List<QueuedWorldEvent>();
        public Dictionary<string, long> lastFired = new Dictionary<string, long>();
        public Dictionary<string, float> levels = new Dictionary<string, float>();   // changes that stay (tariffs, relations)
        // Exchange
        public double fxIndex = 1;             // what the basket of foreign currencies costs, against the start (above 1: the money of the game is weaker)
        public double fxSeasonAgo = 1;
        public double realFx = 1;              // the same, with prices here and there taken out: above 1, goods from here are cheap abroad
        // Central bank
        public long nextMeetingDay = -1;
        public float lastMove;
        public string lastDecision = "";
        public int meetings;
        // Prices
        public Dictionary<string, float> groups = new Dictionary<string, float>();   // each family of prices against the general index
        public List<double> priceHistory = new List<double>();   // general index at the start of each season, the last five
        // Market
        public List<StockState> stocks = new List<StockState>();
        public double index, indexPrev;
        public List<float> indexHistory = new List<float>();
        public List<HoldingState> holdings = new List<HoldingState>();
        public double realized, dividends, taxesPaid;
        public double realGrowth = 1;          // the size of the economy against the start, prices taken out
    }
}
