using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    class ActivityFile { public List<ActivityDef> activities = new List<ActivityDef>(); }
    class PlaceFile { public List<PlaceTypeDef> types = new List<PlaceTypeDef>(); public List<PlaceDef> places = new List<PlaceDef>(); }
    class ProfessionFile { public List<ProfessionDef> professions = new List<ProfessionDef>(); public Dictionary<string, string> skills = new Dictionary<string, string>(); public Dictionary<string, string> areas = new Dictionary<string, string>(); }
    class CourseFile { public List<CourseDef> courses = new List<CourseDef>(); }
    class ItemFile { public List<ItemDef> items = new List<ItemDef>(); }
    class EventFile { public List<EventDef> events = new List<EventDef>(); public List<MarkDef> marks = new List<MarkDef>(); }
    class MarkFile { public List<MarkDef> marks = new List<MarkDef>(); }
    class AppFile { public List<PhoneAppDef> apps = new List<PhoneAppDef>(); }

    /// <summary>All static content of the game, indexed by persistent ids.</summary>
    public class ContentDatabase
    {
        public static readonly string[] Files = { "activities", "activities_city", "activities_life", "activities_music", "places", "professions", "courses", "items", "events", "events_youth", "events_adult", "events_family", "events_work", "events_money", "events_sports", "events_sports_careers", "sports", "sports_careers", "events_music", "music", "events_politics", "events_prison", "politics", "opportunities", "computer", "marks", "tastes", "pets", "apps", "population", "economy", "world", "dialogues", "street", "vehicles", "furniture", "products", "crime", "heists", "trade", "badge", "events_badge", "macro", "world_events", "events_macro", "pricing", "clubs" };

        /// <summary>Activities and events are split over several files by theme, so each one stays readable and two people
        /// can write content at the same time. Every part has the same shape as the first.</summary>
        public static readonly string[] ActivityParts = { "activities", "activities_city", "activities_life", "activities_music" };
        public static readonly string[] EventParts = { "events", "events_youth", "events_adult", "events_family", "events_work", "events_money", "events_sports", "events_sports_careers", "events_music", "events_politics", "events_prison", "events_badge", "events_macro" };

        public readonly Dictionary<string, ActivityDef> activities = new Dictionary<string, ActivityDef>();
        public readonly List<ActivityDef> activityList = new List<ActivityDef>();
        public readonly Dictionary<string, PlaceTypeDef> placeTypes = new Dictionary<string, PlaceTypeDef>();
        public readonly Dictionary<string, PlaceDef> places = new Dictionary<string, PlaceDef>();
        public readonly List<PlaceDef> placeList = new List<PlaceDef>();
        public readonly Dictionary<string, ProfessionDef> professions = new Dictionary<string, ProfessionDef>();
        public readonly List<ProfessionDef> professionList = new List<ProfessionDef>();
        public readonly Dictionary<string, string> skillNames = new Dictionary<string, string>();
        public readonly Dictionary<string, string> areaNames = new Dictionary<string, string>();
        public readonly List<string> areaList = new List<string>();   // professional families, in display order
        public readonly Dictionary<string, CourseDef> courses = new Dictionary<string, CourseDef>();
        public readonly List<CourseDef> courseList = new List<CourseDef>();
        public readonly Dictionary<string, ItemDef> items = new Dictionary<string, ItemDef>();
        public readonly List<ItemDef> itemList = new List<ItemDef>();
        public readonly Dictionary<string, EventDef> events = new Dictionary<string, EventDef>();
        public readonly List<EventDef> eventList = new List<EventDef>();
        /// <summary>What people may love or dislike (tastes.json).</summary>
        public readonly Dictionary<string, TasteDef> tastes = new Dictionary<string, TasteDef>();
        public readonly List<TasteDef> tasteList = new List<TasteDef>();
        /// <summary>The animals a home can keep (pets.json).</summary>
        public readonly Dictionary<string, PetSpeciesDef> pets = new Dictionary<string, PetSpeciesDef>();
        public readonly List<PetSpeciesDef> petList = new List<PetSpeciesDef>();
        /// <summary>Team sports and the clubs of each town (sports.json).</summary>
        public readonly Dictionary<string, SportDef> sports = new Dictionary<string, SportDef>();
        public readonly List<SportDef> sportList = new List<SportDef>();
        public readonly Dictionary<string, TeamDef> teams = new Dictionary<string, TeamDef>();
        public readonly List<TeamDef> teamList = new List<TeamDef>();
        /// <summary>Numbers of the coach and agent careers (sports_careers.json).</summary>
        public SportsCareerFile careers = new SportsCareerFile();
        /// <summary>Parties, offices, campaign promises and bills (politics.json).</summary>
        public readonly Dictionary<string, PartyDef> parties = new Dictionary<string, PartyDef>();
        public readonly List<PartyDef> partyList = new List<PartyDef>();
        public readonly Dictionary<string, OfficeDef> offices = new Dictionary<string, OfficeDef>();
        public readonly List<OfficeDef> officeList = new List<OfficeDef>();
        public readonly Dictionary<string, PromiseDef> promises = new Dictionary<string, PromiseDef>();
        public readonly List<PromiseDef> promiseList = new List<PromiseDef>();
        public readonly Dictionary<string, BillDef> bills = new Dictionary<string, BillDef>();
        public readonly List<BillDef> billList = new List<BillDef>();
        public readonly List<DeedDef> deedList = new List<DeedDef>();
        /// <summary>Work found on the net, the anonymous market and intrusions for hire (computer.json).</summary>
        public readonly List<GigDef> gigs = new List<GigDef>();
        public readonly List<MarketDef> market = new List<MarketDef>();
        public readonly List<ContractDef> contracts = new List<ContractDef>();
        /// <summary>Instruments, kinds of show, labels, word lists and balance of the musical career (music.json).</summary>
        public MusicFile music = new MusicFile();
        /// <summary>Other countries, currencies, families of prices, listed companies (macro.json) and world news (world_events.json).</summary>
        public MacroFile macro = new MacroFile();
        public WorldEventFile worldEvents = new WorldEventFile();
        /// <summary>What the car shops of each neighbourhood sell (vehicles.json).</summary>
        public readonly Dictionary<string, List<string>> dealerTiers = new Dictionary<string, List<string>>();
        /// <summary>Doors that open to whoever prepared for them (opportunities.json).</summary>
        public readonly Dictionary<string, OpportunityDef> opportunities = new Dictionary<string, OpportunityDef>();
        public readonly List<OpportunityDef> opportunityList = new List<OpportunityDef>();
        public static readonly string[] Levers = { "", "incomeTax", "businessTax", "spending", "police", "schools" };

        /// <summary>Life marks (marks.json).</summary>
        public readonly Dictionary<string, MarkDef> marks = new Dictionary<string, MarkDef>();
        public readonly List<MarkDef> markList = new List<MarkDef>();
        /// <summary>Encounters on the street (street.json). They are also in <see cref="events"/> so the event dialog can resolve them,
        /// but not in <see cref="eventList"/>: the daily roll never picks them.</summary>
        public readonly List<StreetEventDef> streetEvents = new List<StreetEventDef>();
        public readonly List<PhoneAppDef> apps = new List<PhoneAppDef>();
        public PopulationDef population = new PopulationDef();
        public EconomyConfig economy = new EconomyConfig();
        public WorldDef world = new WorldDef();
        public DialogueFile dialogues = new DialogueFile();
        public readonly Dictionary<string, VehicleDef> vehicles = new Dictionary<string, VehicleDef>();
        public readonly List<VehicleDef> vehicleList = new List<VehicleDef>();
        public readonly Dictionary<string, FurnitureDef> furniture = new Dictionary<string, FurnitureDef>();
        public readonly List<FurnitureDef> furnitureList = new List<FurnitureDef>();

        /// <summary>What factories can make (products.json).</summary>
        public ProductFile products = new ProductFile();

        /// <summary>School clubs and their finales (clubs.json).</summary>
        public readonly Dictionary<string, ClubDef> clubs = new Dictionary<string, ClubDef>();
        public readonly List<ClubDef> clubList = new List<ClubDef>();

        /// <summary>Life outside the law (crime.json).</summary>
        public CrimeFile crime = new CrimeFile();
        /// <summary>Places robbed in a planned way, the jobs in a group and the stretches of a getaway (heists.json).</summary>
        public HeistFile heists = new HeistFile();
        /// <summary>What is sold in the street without a receipt, and where (trade.json).</summary>
        public TradeFile trade = new TradeFile();
        /// <summary>The corrupt (or honest) police officer: odds, prices and weekly rules (badge.json).</summary>
        public BadgeFile badge = new BadgeFile();
        /// <summary>How much the customers of each kind of business mind the price (pricing.json).</summary>
        public PricingFile pricing = new PricingFile();

        public ProductLineDef ProductLine(string id) { foreach (var l in products.lines) if (l.id == id) return l; return null; }
        public ProductStandardDef ProductStandard(string id) { foreach (var s in products.standards) if (s.id == id) return s; return null; }
        public ProductKindDef ProductKind(string lineId, string kindId)
        {
            var line = ProductLine(lineId);
            if (line != null) foreach (var k in line.kinds) if (k.id == kindId) return k;
            return null;
        }

        /// <param name="loader">Returns the JSON text for a content file name (without extension).</param>
        public static ContentDatabase Load(Func<string, string> loader)
        {
            var db = new ContentDatabase();
            foreach (string part in ActivityParts)
                foreach (var a in Json.Deserialize<ActivityFile>(loader(part)).activities)
                {
                    if (db.activities.ContainsKey(a.id)) throw new FormatException(part + ".json: activity '" + a.id + "' is defined twice");
                    db.activities[a.id] = a; db.activityList.Add(a);
                }
            var pf = Json.Deserialize<PlaceFile>(loader("places"));
            foreach (var t in pf.types) db.placeTypes[t.id] = t;
            foreach (var p in pf.places) { db.places[p.id] = p; db.placeList.Add(p); }
            var prof = Json.Deserialize<ProfessionFile>(loader("professions"));
            foreach (var p in prof.professions) { db.professions[p.id] = p; db.professionList.Add(p); }
            foreach (var kv in prof.skills) db.skillNames[kv.Key] = kv.Value;
            foreach (var kv in prof.areas) { db.areaNames[kv.Key] = kv.Value; db.areaList.Add(kv.Key); }
            foreach (var c in Json.Deserialize<CourseFile>(loader("courses")).courses) { db.courses[c.id] = c; db.courseList.Add(c); }
            foreach (var i in Json.Deserialize<ItemFile>(loader("items")).items) { db.items[i.id] = i; db.itemList.Add(i); }
            // Each part of the events may bring the life marks its own events use; marks.json holds the shared ones.
            var markParts = new List<KeyValuePair<string, List<MarkDef>>>();
            foreach (string part in EventParts)
            {
                var file = Json.Deserialize<EventFile>(loader(part));
                foreach (var e in file.events)
                {
                    if (db.events.ContainsKey(e.id)) throw new FormatException(part + ".json: event '" + e.id + "' is defined twice");
                    db.events[e.id] = e; db.eventList.Add(e);
                }
                markParts.Add(new KeyValuePair<string, List<MarkDef>>(part, file.marks));
            }
            markParts.Add(new KeyValuePair<string, List<MarkDef>>("marks", Json.Deserialize<MarkFile>(loader("marks")).marks));
            foreach (var kv in markParts)
                foreach (var m in kv.Value)
                {
                    if (db.marks.ContainsKey(m.id)) throw new FormatException(kv.Key + ".json: life mark '" + m.id + "' is defined twice");
                    db.marks[m.id] = m; db.markList.Add(m);
                }
            db.apps.AddRange(Json.Deserialize<AppFile>(loader("apps")).apps);
            db.population = Json.Deserialize<PopulationDef>(loader("population"));
            db.economy = Json.Deserialize<EconomyConfig>(loader("economy"));
            db.world = Json.Deserialize<WorldDef>(loader("world"));
            db.dialogues = Json.Deserialize<DialogueFile>(loader("dialogues"));
            foreach (var e in Json.Deserialize<StreetEventFile>(loader("street")).events)
            {
                if (db.events.ContainsKey(e.id)) throw new FormatException("street.json: event '" + e.id + "' is defined twice");
                db.events[e.id] = e; db.streetEvents.Add(e);
            }
            var vehicleFile = Json.Deserialize<VehicleFile>(loader("vehicles"));
            foreach (var v in vehicleFile.vehicles) { db.vehicles[v.id] = v; db.vehicleList.Add(v); }
            foreach (var dt in vehicleFile.dealers) db.dealerTiers[dt.sector] = dt.tiers;
            foreach (var f in Json.Deserialize<FurnitureFile>(loader("furniture")).furniture) { db.furniture[f.id] = f; db.furnitureList.Add(f); }
            foreach (var t in Json.Deserialize<TasteFile>(loader("tastes")).tastes) { db.tastes[t.id] = t; db.tasteList.Add(t); }
            foreach (var sp in Json.Deserialize<PetFile>(loader("pets")).species)
            {
                if (string.IsNullOrEmpty(sp.id) || db.pets.ContainsKey(sp.id)) throw new FormatException("pets.json: species '" + sp.id + "' is missing an id or defined twice");
                if (sp.price <= 0 || sp.upkeep <= 0 || sp.lifeYears <= 0 || sp.names.Count == 0) throw new FormatException("pets.json: species '" + sp.id + "' needs a price, an upkeep, a lifespan and names");
                db.pets[sp.id] = sp; db.petList.Add(sp);
            }
            db.products = Json.Deserialize<ProductFile>(loader("products"));
            db.crime = Json.Deserialize<CrimeFile>(loader("crime"));
            db.heists = Json.Deserialize<HeistFile>(loader("heists"));
            db.trade = Json.Deserialize<TradeFile>(loader("trade"));
            db.badge = Json.Deserialize<BadgeFile>(loader("badge"));
            db.pricing = Json.Deserialize<PricingFile>(loader("pricing"));
            db.pricing.Validate(t => db.placeTypes.ContainsKey(t));
            foreach (var c in Json.Deserialize<ClubFile>(loader("clubs")).clubs)
            {
                if (db.clubs.ContainsKey(c.id)) throw new FormatException("clubs.json: club '" + c.id + "' is defined twice");
                db.clubs[c.id] = c; db.clubList.Add(c);
            }
            var sportsFile = Json.Deserialize<SportsFile>(loader("sports"));
            foreach (var sp in sportsFile.sports)
            {
                if (string.IsNullOrEmpty(sp.id) || db.sports.ContainsKey(sp.id)) throw new FormatException("sports.json: sport '" + sp.id + "' is missing an id or defined twice");
                if (sp.kind != "goals" && sp.kind != "points" && sp.kind != "sets") throw new FormatException("sports.json: sport '" + sp.id + "' has unknown kind '" + sp.kind + "'");
                if (sp.weekdays.Count != 2 || sp.weekdays[0] < 0 || sp.weekdays[1] > 6 || sp.weekdays[0] >= sp.weekdays[1]) throw new FormatException("sports.json: sport '" + sp.id + "' needs two days of the week, in order");
                if (sp.attrs.Count == 0 || sp.squad < 1 || sp.average <= 0) throw new FormatException("sports.json: sport '" + sp.id + "' needs attributes, a squad size and an average score");
                db.sports[sp.id] = sp; db.sportList.Add(sp);
            }
            var perSport = new Dictionary<string, int>();
            foreach (var t in sportsFile.teams)
            {
                if (string.IsNullOrEmpty(t.id) || db.teams.ContainsKey(t.id)) throw new FormatException("sports.json: team '" + t.id + "' is missing an id or defined twice");
                if (!db.sports.ContainsKey(t.sport ?? "")) throw new FormatException("sports.json: team '" + t.id + "' plays unknown sport '" + t.sport + "'");
                if (!db.places.ContainsKey(t.home ?? "")) throw new FormatException("sports.json: team '" + t.id + "' plays at unknown place '" + t.home + "'");
                if (db.world.District(t.town) == null) throw new FormatException("sports.json: team '" + t.id + "' belongs to unknown town '" + t.town + "'");
                db.teams[t.id] = t; db.teamList.Add(t);
                perSport[t.sport] = (perSport.TryGetValue(t.sport, out int n) ? n : 0) + 1;
            }
            foreach (var sp in db.sportList)
                if (!perSport.TryGetValue(sp.id, out int n) || n < 4 || n % 2 != 0) throw new FormatException("sports.json: sport '" + sp.id + "' needs an even number of teams, four at least");
            db.careers = Json.Deserialize<SportsCareerFile>(loader("sports_careers"));
            var computer = Json.Deserialize<ComputerFile>(loader("computer"));
            foreach (var g in computer.gigs)
            {
                if (string.IsNullOrEmpty(g.id) || db.gigs.Exists(x => x.id == g.id)) throw new FormatException("computer.json: gig '" + g.id + "' is missing an id or defined twice");
                if (!db.skillNames.ContainsKey(g.skill ?? "") || g.pay <= 0 || g.minutes <= 0) throw new FormatException("computer.json: gig '" + g.id + "' needs a known skill, a pay and a duration");
                db.gigs.Add(g);
            }
            foreach (var m in computer.market)
            {
                if (string.IsNullOrEmpty(m.id) || db.market.Exists(x => x.id == m.id)) throw new FormatException("computer.json: market item '" + m.id + "' is missing an id or defined twice");
                if (m.kind != "item" && m.kind != "goods" && m.kind != "anon") throw new FormatException("computer.json: market item '" + m.id + "' has unknown kind '" + m.kind + "'");
                if (m.kind == "item" && !db.items.ContainsKey(m.item ?? "")) throw new FormatException("computer.json: market item '" + m.id + "' delivers unknown item '" + m.item + "'");
                db.market.Add(m);
            }
            foreach (var c in computer.contracts)
            {
                if (string.IsNullOrEmpty(c.id) || db.contracts.Exists(x => x.id == c.id)) throw new FormatException("computer.json: contract '" + c.id + "' is missing an id or defined twice");
                if (c.severity < 1 || c.severity > 4 || c.pay <= 0) throw new FormatException("computer.json: contract '" + c.id + "' needs a severity from 1 to 4 and a pay");
                db.contracts.Add(c);
            }
            var politics = Json.Deserialize<PoliticsFile>(loader("politics"));
            foreach (var x in politics.parties)
            {
                if (string.IsNullOrEmpty(x.id) || db.parties.ContainsKey(x.id)) throw new FormatException("politics.json: party '" + x.id + "' is missing an id or defined twice");
                db.parties[x.id] = x; db.partyList.Add(x);
            }
            foreach (var x in politics.offices)
            {
                if (string.IsNullOrEmpty(x.id) || db.offices.ContainsKey(x.id)) throw new FormatException("politics.json: office '" + x.id + "' is missing an id or defined twice");
                if (x.level != "town" && x.level != "country") throw new FormatException("politics.json: office '" + x.id + "' has unknown level '" + x.level + "'");
                db.offices[x.id] = x; db.officeList.Add(x);
            }
            foreach (var x in db.officeList)
            {
                foreach (var id in x.after) if (!db.offices.ContainsKey(id)) throw new FormatException("politics.json: office '" + x.id + "' comes after unknown office '" + id + "'");
                if (x.chamber != "" && !db.offices.ContainsKey(x.chamber)) throw new FormatException("politics.json: office '" + x.id + "' answers to unknown chamber '" + x.chamber + "'");
            }
            foreach (var x in politics.deeds)
            {
                if (!db.marks.ContainsKey(x.mark ?? "")) throw new FormatException("politics.json: a deed counts unknown life mark '" + x.mark + "'");
                db.deedList.Add(x);
            }
            foreach (var x in politics.promises)
            {
                if (string.IsNullOrEmpty(x.id) || db.promises.ContainsKey(x.id)) throw new FormatException("politics.json: promise '" + x.id + "' is missing an id or defined twice");
                if (Array.IndexOf(Levers, x.lever) < 1) throw new FormatException("politics.json: promise '" + x.id + "' needs a lever to be kept by");
                if (x.level != "town" && x.level != "country") throw new FormatException("politics.json: promise '" + x.id + "' has unknown level '" + x.level + "'");
                db.promises[x.id] = x; db.promiseList.Add(x);
            }
            foreach (var x in politics.bills)
            {
                if (string.IsNullOrEmpty(x.id) || db.bills.ContainsKey(x.id)) throw new FormatException("politics.json: bill '" + x.id + "' is missing an id or defined twice");
                if (Array.IndexOf(Levers, x.lever) < 0) throw new FormatException("politics.json: bill '" + x.id + "' moves unknown lever '" + x.lever + "'");
                if (x.level != "town" && x.level != "country") throw new FormatException("politics.json: bill '" + x.id + "' has unknown level '" + x.level + "'");
                if (x.lever != "" && x.delta == 0) throw new FormatException("politics.json: bill '" + x.id + "' names a lever and does not move it");
                db.bills[x.id] = x; db.billList.Add(x);
            }
            foreach (var x in Json.Deserialize<OpportunityFile>(loader("opportunities")).opportunities)
            {
                if (string.IsNullOrEmpty(x.id) || db.opportunities.ContainsKey(x.id)) throw new FormatException("opportunities.json: '" + x.id + "' is missing an id or defined twice");
                db.CheckConditions("opportunity " + x.id, x.conditions);
                db.CheckEffects("opportunity " + x.id, x.effects);
                db.opportunities[x.id] = x; db.opportunityList.Add(x);
            }
            db.macro = Json.Deserialize<MacroFile>(loader("macro"));
            db.worldEvents = Json.Deserialize<WorldEventFile>(loader("world_events"));
            { string wrong = MacroSystem.Validate(db.macro, db.worldEvents, t => db.placeTypes.ContainsKey(t)); if (wrong != "") throw new FormatException(wrong); }
            db.music = Json.Deserialize<MusicFile>(loader("music"));
            db.music.Validate(db);
            db.Validate();
            return db;
        }

        /// <summary>Marks and follow-ups named by events must exist: a consequence that points nowhere is a silent bug.</summary>
        void ValidateEvents()
        {
            foreach (var m in markList)
                CheckEffects("marks.json: mark '" + m.id + "'", m.seasonal);
            foreach (var e in events.Values)
            {
                string who = "event '" + e.id + "'";
                CheckConditions(who, e.conditions);
                foreach (var c in e.choices)
                {
                    CheckConditions(who, c.conditions);
                    CheckEffects(who, c.effects);
                    foreach (var o in c.outcomes) { CheckConditions(who, o.conditions); CheckEffects(who, o.effects); }
                }
            }
            foreach (var a in activityList) CheckEffects("activity '" + a.id + "'", a.effects);
        }

        static readonly string[] FinaleKinds = { "match", "recital", "olympiad", "none" };

        void ValidateClubs()
        {
            foreach (var c in clubList)
            {
                string who = "clubs.json: club '" + c.id + "'";
                if (string.IsNullOrEmpty(c.name)) throw new FormatException(who + " has no name");
                if (c.minAge < 6 || c.maxAge > 17 || c.minAge > c.maxAge) throw new FormatException(who + " has an invalid age range (clubs are for ages 6 to 17)");
                if (c.sessions < 1 || c.sessions > 5) throw new FormatException(who + " must have 1 to 5 sessions a week");
                if (c.energy < 0 || c.energy > 20) throw new FormatException(who + " has an invalid energy cost");
                if (c.trains.Count == 0) throw new FormatException(who + " trains nothing");
                foreach (var kv in c.trains)
                    if (kv.Value <= 0 || (Array.IndexOf(Attributes.Keys, kv.Key) < 0 && !skillNames.ContainsKey(kv.Key)))
                        throw new FormatException(who + " trains '" + kv.Key + "', which is not an attribute or skill (or has no gain)");
                if (c.crowd != "" && Array.IndexOf(YouthSystem.Crowds, c.crowd) < 0) throw new FormatException(who + " leans to unknown crowd '" + c.crowd + "'");
                if (Array.IndexOf(FinaleKinds, c.finale) < 0) throw new FormatException(who + " has unknown finale '" + c.finale + "'");
                if (c.finale != "none")
                {
                    if (c.finaleName == "") throw new FormatException(who + " has a finale without a name");
                    if (Array.IndexOf(Attributes.Keys, c.finaleKey) < 0 && !skillNames.ContainsKey(c.finaleKey))
                        throw new FormatException(who + " has a finale decided by unknown quality '" + c.finaleKey + "'");
                }
                foreach (var mark in new[] { c.joinMark, c.winMark })
                    if (mark != "" && !marks.ContainsKey(mark)) throw new FormatException(who + " names unknown life mark '" + mark + "'");
            }
        }

        void CheckConditions(string who, List<ConditionDef> list)
        {
            foreach (var c in list)
            {
                if (Array.IndexOf(Conditions.Known, c.type) < 0) throw new FormatException(who + " uses unknown condition '" + c.type + "'");
                if ((c.type == "flag" || c.type == "flagDays") && !marks.ContainsKey(c.key)) throw new FormatException(who + " asks for unknown life mark '" + c.key + "'");
            }
        }

        void CheckEffects(string who, List<EffectDef> list)
        {
            foreach (var e in list)
            {
                if (Array.IndexOf(Effects.Known, e.type) < 0) throw new FormatException(who + " uses unknown effect '" + e.type + "'");
                if (e.type == "flag" && !marks.ContainsKey(e.key)) throw new FormatException(who + " sets unknown life mark '" + e.key + "'");
                if (e.type == "later" && !(events.TryGetValue(e.key, out var next) && next.context == "followup"))
                    throw new FormatException(who + " schedules '" + e.key + "', which is not a follow-up event");
            }
        }

        public PlaceTypeDef TypeOf(string placeId) =>
            placeId != null && places.TryGetValue(placeId, out var p) && placeTypes.TryGetValue(p.type, out var t) ? t : null;

        public string SkillName(string id) => skillNames.TryGetValue(id, out var n) ? n : id;

        public string AreaName(string id) => areaNames.TryGetValue(id ?? "", out var n) ? n : "Outras áreas";

        public string PlaceName(string placeId) => placeId != null && places.TryGetValue(placeId, out var p) ? p.name : "";

        /// <summary>Fails fast on broken cross references so content mistakes surface at load time, not mid-game.</summary>
        void Validate()
        {
            if (products.lines.Count > 0)
            {
                if (ProductLine(products.defaultLine) == null) throw new FormatException("products.json: unknown default line '" + products.defaultLine + "'");
                if (products.supplier != "" && !places.ContainsKey(products.supplier)) throw new FormatException("products.json: unknown supplier place '" + products.supplier + "'");
                foreach (var f in products.factories)
                {
                    if (!places.ContainsKey(f.place)) throw new FormatException("products.json: unknown factory place '" + f.place + "'");
                    if (ProductLine(f.line) == null) throw new FormatException("products.json: factory '" + f.place + "' has unknown line '" + f.line + "'");
                    foreach (var k in f.starts)
                        if (ProductKind(f.line, k) == null) throw new FormatException("products.json: factory '" + f.place + "' starts with unknown product '" + k + "'");
                }
            }
            if (crime.crimes.Count > 0)
            {
                foreach (string id in new[] { crime.hideout, crime.prison, crime.station })
                    if (!places.ContainsKey(id)) throw new FormatException("crime.json: unknown place '" + id + "'");
                if (crime.ranks.Count == 0) throw new FormatException("crime.json: the gang has no ranks");
                foreach (var c in crime.crimes)
                {
                    foreach (var t in c.places) if (!placeTypes.ContainsKey(t)) throw new FormatException("crime.json: crime '" + c.id + "' happens at unknown place type '" + t + "'");
                    if (!skillNames.ContainsKey(c.skill)) throw new FormatException("crime.json: crime '" + c.id + "' uses unknown skill '" + c.skill + "'");
                    if (c.requiresItem != "" && !items.ContainsKey(c.requiresItem)) throw new FormatException("crime.json: crime '" + c.id + "' requires unknown item '" + c.requiresItem + "'");
                }
                foreach (var t in trade.spots) if (!placeTypes.ContainsKey(t)) throw new FormatException("trade.json: unknown place type '" + t + "'");
                foreach (var t in trade.nightSpots) if (!trade.spots.Contains(t)) throw new FormatException("trade.json: night spot '" + t + "' is not a spot");
                foreach (var tp in trade.products)
                    if (string.IsNullOrEmpty(tp.id) || tp.cost <= 0 || tp.price <= tp.cost || tp.severity < 1 || tp.severity > 4 || tp.minRank >= crime.ranks.Count)
                        throw new FormatException("trade.json: product '" + tp.id + "' needs an id, a cost under its price, a severity from 1 to 4 and a rank that exists");
                foreach (var h in heists.heists)
                {
                    foreach (var t in h.places) if (!placeTypes.ContainsKey(t)) throw new FormatException("heists.json: '" + h.id + "' happens at unknown place type '" + t + "'");
                    if (h.loot != "cash" && h.loot != "goods") throw new FormatException("heists.json: '" + h.id + "' has unknown loot '" + h.loot + "'");
                    if (h.victim != "business" && h.victim != "treasury") throw new FormatException("heists.json: '" + h.id + "' has unknown victim '" + h.victim + "'");
                    if (h.severity < 1 || h.severity > 4 || h.lootMax < h.lootMin || h.lootMin <= 0) throw new FormatException("heists.json: '" + h.id + "' needs a severity from 1 to 4 and a haul");
                    if (!h.quiet && !h.armed) throw new FormatException("heists.json: '" + h.id + "' has no way in");
                    if (h.crewMin > h.crewMax || h.crewMax > heists.roles.Count) throw new FormatException("heists.json: '" + h.id + "' asks for a group that cannot be put together");
                }
                foreach (var r in heists.roles)
                    if (r.skill != "" && !skillNames.ContainsKey(r.skill)) throw new FormatException("heists.json: role '" + r.id + "' uses unknown skill '" + r.skill + "'");
                if (heists.heists.Count > 0 && heists.segments.Count == 0) throw new FormatException("heists.json: a getaway needs stretches of road");
                if (!professions.ContainsKey(badge.profession)) throw new FormatException("badge.json: unknown profession '" + badge.profession + "'");
                foreach (var d in badge.influence)
                {
                    if (d.kind != "warn" && d.kind != "inquiry" && d.kind != "record" && d.kind != "release") throw new FormatException("badge.json: influence '" + d.id + "' has unknown kind '" + d.kind + "'");
                    if (d.price < 0 || d.baseOdds <= 0 || d.baseOdds > 1) throw new FormatException("badge.json: influence '" + d.id + "' needs a price and odds");
                }
                if (badge.depotMax < 1 || badge.inquiryAt <= 0 || badge.arrestAt <= badge.inquiryAt) throw new FormatException("badge.json: the depot and the suspicion lines do not add up");
                foreach (var t in crime.pickups) if (!placeTypes.ContainsKey(t)) throw new FormatException("crime.json: unknown pick-up place type '" + t + "'");
                foreach (var p in crime.cleanRecordProfessions) if (!professions.ContainsKey(p)) throw new FormatException("crime.json: unknown profession '" + p + "'");
            }
            foreach (var p in placeList)
                if (!placeTypes.ContainsKey(p.type)) throw new FormatException("Place '" + p.id + "' has unknown type '" + p.type + "'");
            foreach (var t in placeTypes.Values)
                foreach (var j in t.jobs)
                    if (!professions.ContainsKey(j.profession)) throw new FormatException("Place type '" + t.id + "' hires unknown profession '" + j.profession + "'");
            foreach (var p in professionList)
            {
                if (p.levels.Count == 0) throw new FormatException("Profession '" + p.id + "' has no levels");
                if (p.requiredCourse != "" && !courses.ContainsKey(p.requiredCourse)) throw new FormatException("Profession '" + p.id + "' requires unknown course '" + p.requiredCourse + "'");
                foreach (var alt in p.altCourses)
                    if (!courses.ContainsKey(alt)) throw new FormatException("Profession '" + p.id + "' accepts unknown course '" + alt + "'");
                foreach (var rel in p.related.Keys)
                    if (!professions.ContainsKey(rel)) throw new FormatException("Profession '" + p.id + "' is related to unknown profession '" + rel + "'");
                if (p.levels[0].track != "") throw new FormatException("Profession '" + p.id + "' must start on the main ladder");
                foreach (var l in p.levels)
                    foreach (var b in l.branches)
                        if (!p.levels.Exists(o => o.track == b)) throw new FormatException("Profession '" + p.id + "' branches to unknown track '" + b + "'");
                if (p.workStart < 6 || p.workEnd > 24 || p.workEnd - p.workStart < 2) throw new FormatException("Profession '" + p.id + "' has invalid working hours");
                foreach (var s in p.shifts)
                    if (string.IsNullOrEmpty(s.id) || s.start < 6 || s.end > 24 || s.end - s.start < 2) throw new FormatException("Profession '" + p.id + "' has an invalid shift '" + s.id + "'");
            }
            if (world.districts.Count == 0) throw new FormatException("World has no districts");
            if (world.District(world.startDistrict) == null) throw new FormatException("World starts in unknown district '" + world.startDistrict + "'");
            var mapped = new Dictionary<string, string>();
            foreach (var d in world.districts)
            {
                var here = new List<string>();
                var centre = new Dictionary<string, float[]>();
                foreach (var b in d.buildings) { here.Add(b.placeId); centre[b.placeId ?? ""] = new[] { b.x + b.w * 0.5f, b.z + b.d * 0.5f }; }
                foreach (var a in d.areas) { here.Add(a.placeId); centre[a.placeId ?? ""] = new[] { a.x + a.w * 0.5f, a.z + a.d * 0.5f }; }
                foreach (var id in here)
                {
                    if (!places.TryGetValue(id ?? "", out var place)) throw new FormatException("District '" + d.id + "' references unknown place '" + id + "'");
                    if (mapped.ContainsKey(id)) throw new FormatException("Place '" + id + "' is laid out twice (" + mapped[id] + " and " + d.id + ")");
                    if (place.offMap) throw new FormatException("Place '" + id + "' is laid out in '" + d.id + "' but places.json says it is off the map");
                    if (d.sectors.Count == 0)
                    {
                        if (place.district != d.id) throw new FormatException("Place '" + id + "' is laid out in district '" + d.id + "' but places.json says otherwise");
                    }
                    else
                    {
                        // A map with neighbourhoods: the place says which one it is in, and stands inside it.
                        var sector = d.sectors.Find(s => s.id == place.district);
                        if (sector == null) throw new FormatException("Place '" + id + "' names neighbourhood '" + place.district + "', which map '" + d.id + "' does not have");
                        if (!sector.Contains(centre[id][0], centre[id][1])) throw new FormatException("Place '" + id + "' stands outside its neighbourhood '" + place.district + "'");
                    }
                    mapped[id] = d.id;
                }
                if (!here.Contains(d.busStop) || TypeOf(d.busStop)?.id != "bus_stop") throw new FormatException("District '" + d.id + "' has no bus stop");
            }
            foreach (var h in population.households)
            {
                if (!places.ContainsKey(h.home)) throw new FormatException("Household '" + h.name + "' has unknown home '" + h.home + "'");
                foreach (var m in h.members)
                {
                    if (m.profession != "" && !professions.ContainsKey(m.profession)) throw new FormatException("Member '" + m.first + "' has unknown profession '" + m.profession + "'");
                    if (m.workplace != "" && !places.ContainsKey(m.workplace)) throw new FormatException("Member '" + m.first + "' has unknown workplace '" + m.workplace + "'");
                }
            }
            ValidateEvents();
            ValidateClubs();
            float lastFrom = -1;
            foreach (var b in economy.taxBrackets)
            {
                if (b.from <= lastFrom || b.rate < 0 || b.rate > 0.6f) throw new FormatException("economy.json: tax brackets must rise and keep rates between 0 and 0.6");
                lastFrom = b.from;
            }
            foreach (var t in tasteList)
                foreach (var place in t.places)
                    if (!placeTypes.ContainsKey(place)) throw new FormatException("tastes.json: taste '" + t.id + "' names unknown place type '" + place + "'");
            foreach (var i in itemList)
                if (i.gift != "" && !tastes.ContainsKey(i.gift)) throw new FormatException("Item '" + i.id + "' speaks to unknown taste '" + i.gift + "'");
            DialogueValidator.Validate(this);
        }
    }
}
