using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class NewGameOptions
    {
        public long seed = 20260201;
        public string firstName = "";
        public Gender gender = Gender.Male;
    }

    /// <summary>
    /// Composition root of the simulation: owns the state, wires the systems together and exposes lookups.
    /// It contains no game rules itself; every rule lives in its own system.
    /// </summary>
    public class Simulation
    {
        public readonly ContentDatabase content;
        public readonly GameState state;

        public readonly Development development;
        public readonly LegacySystem legacy;
        public readonly Neighborhood neighborhood;
        public readonly TimeSystem time;
        public readonly NeedsSystem needs;
        public readonly EconomySystem economy;
        public readonly BusinessSystem business;
        public readonly EducationSystem education;
        public readonly CareerSystem career;
        public readonly RelationshipSystem relationships;
        public readonly NpcSystem npcs;
        public readonly EventSystem events;
        public readonly ActivitySystem activities;
        public readonly RoutineSystem routine;
        public readonly InventorySystem inventory;
        public readonly InteractionSystem interactions;
        public readonly PhoneSystem phone;
        public readonly LifeSkipper skipper;
        public readonly HousingSystem housing;
        public readonly WorldMap world;
        public readonly TravelSystem travel;
        public readonly DialogueSystem dialogue;
        public readonly HouseholdSystem household;
        public readonly FamilySystem family;
        public readonly VehicleSystem vehicles;
        public readonly FurnitureSystem furniture;
        public readonly InitiativeSystem initiative;
        public readonly CrimeSystem crime;
        public readonly BondSystem bonds;
        public readonly BankSystem bank;
        public readonly YouthSystem youth;
        public readonly SportsSystem sports;
        public readonly ComputerSystem computer;
        public readonly MusicSystem music;
        public readonly MacroSystem macro;
        public readonly PoliticsSystem politics;
        public readonly OpportunitySystem opportunities;
        public readonly KinSystem kin;
        public readonly WorkLifeSystem work;

        readonly Dictionary<string, CharacterState> charIndex = new Dictionary<string, CharacterState>();
        readonly Dictionary<string, AccountState> accountIndex = new Dictionary<string, AccountState>();
        readonly Dictionary<string, BusinessState> businessIndex = new Dictionary<string, BusinessState>();
        readonly Dictionary<string, BusinessState> businessByPlace = new Dictionary<string, BusinessState>();
        readonly Dictionary<string, HouseholdState> householdIndex = new Dictionary<string, HouseholdState>();

        public CharacterState Player { get; private set; }

        /// <summary>Short feedback for the UI (toasts).</summary>
        public event Action<string> OnNotify;
        public event Action<LogEntry> OnLog;

        public long Now => state.clock;
        public long Today => GameCalendar.DayIndex(state.clock);
        public int PlayerAge => Player.AgeYears(Today);
        public Rng Rng => state.rng;

        Simulation(ContentDatabase content, GameState state)
        {
            this.content = content;
            this.state = state;
            neighborhood=new Neighborhood(this);
            time = new TimeSystem(this);
            needs = new NeedsSystem(this);
            economy = new EconomySystem(this);
            business = new BusinessSystem(this);
            education = new EducationSystem(this);
            career = new CareerSystem(this);
            relationships = new RelationshipSystem(this);
            bonds = new BondSystem(this);
            bank = new BankSystem(this);
            npcs = new NpcSystem(this);
            events = new EventSystem(this);
            activities = new ActivitySystem(this);
            routine = new RoutineSystem(this);
            inventory = new InventorySystem(this);
            interactions = new InteractionSystem(this);
            development=new Development(this);
            legacy=new LegacySystem(this);
            interactions.Register(development);
            phone = new PhoneSystem(this);
            skipper = new LifeSkipper(this);
            housing = new HousingSystem(this);
            furniture = new FurnitureSystem(this);
            furniture.Restore();   // before the map is read: the home's furniture is part of it
            world = new WorldMap(content.world, state.meta.districtId,state.farms,state.development);
            travel = new TravelSystem(this);
            dialogue = new DialogueSystem(this);
            household = new HouseholdSystem(this);
            family = new FamilySystem(this);
            vehicles = new VehicleSystem(this);
            interactions.Register(vehicles);
            initiative = new InitiativeSystem(this);
            interactions.Register(initiative);
            crime = new CrimeSystem(this);
            interactions.Register(crime);
            kin = new KinSystem(this);
            work = new WorkLifeSystem(this);
            youth = new YouthSystem(this);
            interactions.Register(youth);
            computer = new ComputerSystem(this);
            interactions.Register(computer);
            sports = new SportsSystem(this);
            interactions.Register(sports);
            music = new MusicSystem(this);
            macro = new MacroSystem(this);
            interactions.Register(music);
            politics = new PoliticsSystem(this);
            interactions.Register(politics);
            opportunities = new OpportunitySystem(this);
        }

        public static Simulation NewGame(ContentDatabase content, NewGameOptions options)
        {
            var sim = new Simulation(content, new GameState());
            sim.state.rng = new Rng(options.seed);
            sim.state.clock = GameCalendar.ToMinutes(GameCalendar.StartYear, 1, 1, 6, 30);
            WorldGenerator.Populate(sim, options);
            sim.Reindex();
            sim.routine.ApplyDefaults();
            sim.Log(LogKind.Life, sim.Player.firstName + " começa sua história aos " + sim.PlayerAge + " anos, em uma família humilde.", true);
            return sim;
        }

        public static Simulation FromState(ContentDatabase content, GameState state)
        {
            var sim = new Simulation(content, state);
            sim.Reindex();
            PlaceMigration.Apply(sim);   // lots of the map that became something else since the save was written
            if (sim.state.routine.slots.Count != 28) sim.routine.ApplyDefaults();
            return sim;
        }

        public void Reindex()
        {
            charIndex.Clear(); accountIndex.Clear(); businessIndex.Clear(); businessByPlace.Clear(); householdIndex.Clear();
            foreach (var c in state.characters) charIndex[c.id] = c;
            foreach (var a in state.accounts) accountIndex[a.id] = a;
            foreach (var b in state.businesses) { businessIndex[b.id] = b; businessByPlace[b.placeId] = b; }
            foreach (var h in state.households) householdIndex[h.id] = h;
            Player = state.playerId != null && charIndex.TryGetValue(state.playerId, out var p) ? p : null;
        }

        public string NewId(string prefix) => prefix + "_" + (state.nextId++);

        public CharacterState GetCharacter(string id) => id != null && charIndex.TryGetValue(id, out var c) ? c : null;
        public AccountState GetAccount(string id) => id != null && accountIndex.TryGetValue(id, out var a) ? a : null;
        public BusinessState GetBusiness(string id) => id != null && businessIndex.TryGetValue(id, out var b) ? b : null;
        public BusinessState BusinessAt(string placeId) => placeId != null && businessByPlace.TryGetValue(placeId, out var b) ? b : null;
        public HouseholdState GetHousehold(string id) => id != null && householdIndex.TryGetValue(id, out var h) ? h : null;
        public HouseholdState HouseholdOf(CharacterState c) => GetHousehold(c.householdId);
        public AccountState AccountOf(CharacterState c) => GetAccount(c.accountId);

        public void Register(CharacterState c) { state.characters.Add(c); charIndex[c.id] = c; }
        public void Register(AccountState a) { state.accounts.Add(a); accountIndex[a.id] = a; }
        public void Register(BusinessState b) { state.businesses.Add(b); businessIndex[b.id] = b; businessByPlace[b.placeId] = b; }
        public void Register(HouseholdState h) { state.households.Add(h); householdIndex[h.id] = h; }

        public double PlayerMoney => AccountOf(Player)?.balance ?? 0;

        /// <summary>True while the player is a dependent living in a household headed by someone else.</summary>
        public bool PlayerIsDependent
        {
            get
            {
                var h = HouseholdOf(Player);
                return h != null && h.accountId != Player.accountId;
            }
        }

        public void Log(LogKind kind, string text, bool important = false)
        {
            var e = new LogEntry { minute = state.clock, kind = kind, text = text, important = important };
            state.log.Add(e);
            if (state.log.Count > 250) state.log.RemoveRange(0, state.log.Count - 250);
            if (important && Player != null)
            {
                Player.history.Add(new HistoryEntry { day = Today, text = text });
                if (Player.history.Count > 400) Player.history.RemoveAt(0);
            }
            OnLog?.Invoke(e);
        }

        public void Notify(string text) => OnNotify?.Invoke(text);

        public void EndGame(string cause)
        {
            if (state.meta.gameOver) return;
            macro.Liquidate();   // shares and foreign money are sold: they join what is left behind
            state.kin.estateLeft = economy.NetWorth(Player);   // before it is handed on
            state.meta.gameOver = true;
            state.meta.causeOfDeath = cause;
            Player.alive = false;
            Player.deathDay = Today;
            Emergency.Bereavement(this);
            Log(LogKind.Life, Player.firstName + " faleceu aos " + PlayerAge + " anos. " + cause, true);
            bank.SettleEstate();
        }
    }
}
