using System;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Moves the player around. A city is ONE walkable map: every neighbourhood can be reached on foot, and the city bus
    /// (stop to stop, one fare) only saves the walk. Going to ANOTHER city (another map, called "district" in this code)
    /// is a journey: the coach from the bus terminal (cheap, hours on the road), a flight from the airport (dear, quick)
    /// or the road with a vehicle of one's own. It costs calendar time, switches the active map of the
    /// <see cref="WorldMap"/> and leaves the player where that kind of trip arrives.
    /// </summary>
    public class TravelSystem
    {
        /// <summary>The longest city bus ride (from one end of a city to the other).</summary>
        public const int BusMinutes = 30;
        /// <summary>The coach between two cities, terminal to terminal.</summary>
        public const int CoachMinutes = 150;
        /// <summary>A flight between two cities, check-in and boarding included.</summary>
        public const int FlightMinutes = 50;
        /// <summary>Getting a lift on the road, for those who cannot pay the coach.</summary>
        public const int HitchMinutes = 300;
        /// <summary>Coach and air fares, in city bus fares.</summary>
        public const int CoachFares = 6, FlightFares = 30;
        /// <summary>Crossing the city on foot, for those who cannot pay the fare.</summary>
        public const int WalkMinutes = 90;

        readonly Simulation sim;

        public TravelSystem(Simulation sim)
        {
            this.sim = sim;
            var meta = sim.state.meta;
            // A save from a version with other districts falls back to the starting one, at its spawn point.
            if (meta.districtId != "" && meta.districtId != sim.world.DistrictId) meta.hasPos = false;
            meta.districtId = sim.world.DistrictId;
        }

        /// <summary>
        /// Grows every time the simulation itself moves the player (bus ride, routine, being carried home). The visual
        /// layer compares it with the last value it applied and then rebuilds the district and repositions the avatar.
        /// </summary>
        public int Placement { get; private set; }

        /// <summary>District the player is in.</summary>
        public string District => sim.world.DistrictId;

        /// <summary>Neighbourhood of the city the player stands in (null on a map without neighbourhoods).</summary>
        public string Sector
        {
            get
            {
                var meta = sim.state.meta;
                var here = meta.hasPos ? new NavPoint(meta.posX, meta.posZ) : new NavPoint(sim.world.layout.spawnX, sim.world.layout.spawnZ);
                return sim.world.SectorAt(here.x, here.z)?.id;
            }
        }

        /// <summary>Up to this many cells the routine simply walks; farther it takes the vehicle or the bus.</summary>
        public const int WalkCells = 150;
        /// <summary>Next door: no time worth counting.</summary>
        public const int NearCells = 30;

        /// <summary>Cells (metres) between the player and the door of a place of the map they are in, along the street grid.</summary>
        public int CellsTo(string placeId)
        {
            var meta = sim.state.meta;
            float x = meta.hasPos ? meta.posX : sim.world.layout.spawnX, z = meta.hasPos ? meta.posZ : sim.world.layout.spawnZ;
            var e = sim.world.Entry(placeId);
            return (int)(Math.Abs(e.x - x) + Math.Abs(e.z - z));
        }

        /// <summary>Minutes on foot inside the city.</summary>
        public static int WalkTime(int cells) => cells <= NearCells ? 0 : Math.Min(WalkMinutes, Math.Max(3, cells / 6));
        /// <summary>Minutes by city bus, walk to the stop and wait included.</summary>
        public static int BusTime(int cells) => Math.Max(6, Math.Min(BusMinutes, 4 + cells / 14));
        /// <summary>Minutes with the player's own vehicle inside the city: its cross-town time scaled by the distance.</summary>
        public static int VehicleTime(int cells, VehicleDef def) => Math.Max(2, def.tripMinutes * BusTime(cells) / BusMinutes);

        /// <summary>One-way fare at today's prices.</summary>
        public double Fare => sim.economy.Price(sim.content.economy.busFare);

        /// <summary>One-way coach ticket to another city at today's prices.</summary>
        public double CoachFare => sim.economy.Price(sim.content.economy.busFare * CoachFares);
        /// <summary>One-way air ticket to another city at today's prices.</summary>
        public double FlightFare => sim.economy.Price(sim.content.economy.busFare * FlightFares);
        /// <summary>Minutes on the road between two cities with a vehicle: a car takes about an hour, a bicycle most of the day.</summary>
        public static int RoadMinutes(VehicleDef def) => CoachMinutes * def.tripMinutes / BusMinutes;

        /// <summary>First building of a place type on a city's map (its bus terminal, its airport), or null.</summary>
        public string PlaceOfType(string districtId, string type)
        {
            var layout = sim.world.District(districtId);
            if (layout == null) return null;
            foreach (var b in layout.buildings)
                if (sim.content.places.TryGetValue(b.placeId, out var p) && p.type == type) return b.placeId;
            return null;
        }

        /// <summary>The bus terminal of the city the player is in, or null.</summary>
        public string Terminal => PlaceOfType(District, "bus_terminal");
        /// <summary>The airport of the city the player is in, or null.</summary>
        public string Airport => PlaceOfType(District, "airport");

        public string DistrictName(string districtId) => sim.world.District(districtId)?.name ?? "";

        /// <summary>" (Centro)"-style suffix for a place outside the neighbourhood the player is in; empty when it is near.</summary>
        public string Elsewhere(string placeId)
        {
            if (sim.world.IsOnMap(placeId))
            {
                string sector = sim.world.SectorOf(placeId);
                return sector == null || sector == Sector ? "" : " (" + sim.world.SectorName(sector) + ")";
            }
            string district = sim.world.DistrictOf(placeId);
            if (district == null) return " (de ônibus)";
            return " (" + DistrictName(district) + ")";
        }

        /// <summary>
        /// Takes the coach to another city: gets to the bus terminal first (the usual way around town), pays the ticket,
        /// spends the hours on the road and arrives at the other city's terminal.
        /// </summary>
        public ActionResult Ride(string districtId) => Journey(districtId, false);

        /// <summary>Flies to another city: airport to airport. Dear and quick; both cities need an airport.</summary>
        public ActionResult Fly(string districtId) => Journey(districtId, true);

        ActionResult Journey(string districtId, bool plane)
        {
            var target = sim.world.District(districtId);
            if (target == null) return ActionResult.Fail("Esse destino não existe.");
            if (districtId == District) return ActionResult.Fail("Você já está aqui: " + target.name + ".");
            string hubType = plane ? "airport" : "bus_terminal";
            string from = PlaceOfType(District, hubType), to = PlaceOfType(districtId, hubType);
            if (plane && (from == null || to == null)) return ActionResult.Fail("Não há voos entre essas cidades.");
            double fare = plane ? FlightFare : CoachFare;
            if (sim.PlayerMoney < fare) return ActionResult.Fail("Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ").");
            // The trip starts at the terminal or the airport: getting there is an ordinary trip across town.
            if (from != null && sim.state.meta.locationPlaceId != from) Commute(from, sim.Now + GameCalendar.MinutesPerDay);
            if (!sim.economy.Transfer(sim.Player.accountId, sim.state.economy.treasuryAccountId, fare, plane ? "Passagem aérea" : "Passagem de ônibus"))
                return ActionResult.Fail("Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ").");
            sim.time.Advance(plane ? FlightMinutes : CoachMinutes);
            Enter(districtId);
            if (to != null) Place(sim.world.Entry(to), to);
            else Place(sim.world.BusStop(), sim.world.layout.busStop);
            return ActionResult.Ok((plane ? "Você desembarcou em " : "Você desceu do ônibus em ") + target.name + ".");
        }

        /// <summary>Minutes of a city bus ride between two stops of the same map: a few minutes plus the distance.</summary>
        public int StopMinutes(string fromStop, string toStop)
        {
            var a = sim.world.Entry(fromStop);
            var b = sim.world.Entry(toStop);
            float cells = Math.Abs(a.x - b.x) + Math.Abs(a.z - b.z);
            return Math.Max(6, Math.Min(BusMinutes, 4 + (int)(cells / 14f)));
        }

        /// <summary>
        /// City bus inside the map the player is in: from one stop to another, for one fare. Everything is also reachable
        /// on foot; the bus only saves the walk.
        /// </summary>
        public ActionResult RideToStop(string stopId)
        {
            var w = sim.world;
            if (!w.stops.Contains(stopId)) return ActionResult.Fail("Esse ponto não existe.");
            string from = w.stops.Contains(sim.state.meta.locationPlaceId) ? sim.state.meta.locationPlaceId : w.NearestStop(sim.state.meta.posX, sim.state.meta.posZ);
            if (from == stopId) return ActionResult.Fail("Você já está neste ponto.");
            double fare = Fare;
            if (!PayFare(fare)) return ActionResult.Fail("Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ").");
            sim.time.Advance(StopMinutes(from, stopId));
            Place(w.Entry(stopId), stopId);
            return ActionResult.Ok("Você desceu do ônibus: " + sim.content.PlaceName(stopId) + ".");
        }

        /// <summary>The player's own vehicle for a trip now (it runs and the fuel can be paid), or null: then it is the bus.</summary>
        public VehicleState Vehicle => sim.vehicles.ForTrip();

        /// <summary>"de carro"-style words for the way the player would travel now.</summary>
        public string ModeLabel
        {
            get
            {
                var def = sim.vehicles.Def(Vehicle);
                return def == null ? "de ônibus" : def.kind == "bike" ? "de bicicleta" : def.kind == "moped" ? "de scooter" : "de carro";
            }
        }

        /// <summary>Minutes across town with the player's vehicle, or by bus without one.</summary>
        public int TripMinutes => sim.vehicles.Def(Vehicle)?.tripMinutes ?? BusMinutes;

        /// <summary>
        /// Goes with the player's own vehicle straight to the door of <paramref name="placeId"/>, in this city or another
        /// (or to another city's arrival stop when a district id is given). No fare and no walk to the stop: fuel and wear.
        /// </summary>
        public ActionResult Drive(string placeOrDistrictId)
        {
            bool toDistrict = sim.world.District(placeOrDistrictId) != null;
            string district = toDistrict ? placeOrDistrictId : sim.world.DistrictOf(placeOrDistrictId);
            if (district == null) return ActionResult.Fail("Não há caminho até lá.");
            if (toDistrict && district == District) return ActionResult.Fail("Você já está nesta cidade.");
            var v = Vehicle;
            var def = sim.vehicles.Def(v);
            if (def == null) return ActionResult.Fail("Você não tem um veículo em condições de uso.");
            string how = def.kind == "bike" ? "de bicicleta" : def.kind == "moped" ? "de scooter" : "de carro";
            if (district == District)
            {
                int cells = CellsTo(placeOrDistrictId);
                if (cells <= NearCells) return ActionResult.Fail("É aqui do lado: vá a pé.");
                sim.time.Advance(VehicleTime(cells, def));
                if (!sim.vehicles.UseForTrip(v)) sim.time.Advance(WalkTime(cells) / 2);   // broke down: the rest of the way on foot
                Place(sim.world.Entry(placeOrDistrictId), placeOrDistrictId);
                return ActionResult.Ok("Você chegou " + how + ": " + sim.content.PlaceName(placeOrDistrictId) + ".");
            }
            sim.time.Advance(RoadMinutes(def));
            if (!sim.vehicles.UseForTrip(v)) sim.time.Advance(CoachMinutes / 2);   // broke down: the rest of the way takes longer
            Enter(district);
            if (toDistrict || !sim.world.IsOnMap(placeOrDistrictId)) Place(sim.world.BusStop(), sim.world.layout.busStop);
            else Place(sim.world.Entry(placeOrDistrictId), placeOrDistrictId);
            return ActionResult.Ok("Você chegou " + how + ": " + DistrictName(district) + ".");
        }

        /// <summary>
        /// Puts the player at a place without charging anything (carried home after fainting, for instance). Changes
        /// district when needed; a place that is not walkable anywhere resolves to the current district's bus stop.
        /// </summary>
        public void Relocate(string placeId)
        {
            string district = sim.world.DistrictOf(placeId);
            if (district != null && district != District) Enter(district);
            if (sim.world.IsOnMap(placeId)) Place(sim.world.Entry(placeId), placeId);
            else Place(sim.world.BusStop(), sim.world.layout.busStop);
        }

        /// <summary>
        /// Routine version of going somewhere, never past <paramref name="deadline"/>. Inside the city: next door takes no
        /// time, a short way is walked, and a long way goes with the player's vehicle, else by bus (one fare), else on foot,
        /// which takes longer. To another city it is the road with a vehicle of one's own, else the coach; without money
        /// for the ticket the player gets a lift, which takes twice as long, unless <paramref name="mustPay"/> — then the
        /// trip is given up. With an appointment (<paramref name="arriveBy"/>) the
        /// player leaves just in time and waits where they already are. Returns false when the player did not get there.
        /// Places that are not walkable anywhere are left to the caller (they are round trips by bus) and return true.
        /// </summary>
        public bool Commute(string placeId, long deadline, bool mustPay = false, long arriveBy = 0)
        {
            string district = sim.world.DistrictOf(placeId);
            if (district == null) return true;
            if (district == District)
            {
                int cells = CellsTo(placeId);
                if (cells > NearCells)
                {
                    var own = cells > WalkCells ? Vehicle : null;
                    double fare = Fare;
                    bool bus = own == null && cells > WalkCells && sim.PlayerMoney >= fare;
                    int minutes = own != null ? VehicleTime(cells, sim.vehicles.Def(own)) : bus ? BusTime(cells) : WalkTime(cells);
                    long leave = Math.Min(arriveBy - minutes, deadline);
                    if (leave > sim.Now) sim.time.Advance((int)(leave - sim.Now), sim.activities.Get("rest"));
                    if (sim.Now >= deadline) return false;
                    if (bus && !PayFare(fare)) { bus = false; minutes = WalkTime(cells); }
                    sim.time.Advance((int)Math.Min(minutes, deadline - sim.Now));
                    if (own != null && !sim.vehicles.UseForTrip(own)) sim.time.Advance((int)Math.Max(0, Math.Min(WalkTime(cells) / 2, deadline - sim.Now)));
                }
                Place(sim.world.Entry(placeId), placeId);
                return true;
            }
            var car = Vehicle;
            if (car != null)
            {
                // With a vehicle of their own the player leaves later, pays no fare and arrives at the door.
                int minutes = RoadMinutes(sim.vehicles.Def(car));
                long leave = Math.Min(arriveBy - minutes, deadline);
                if (leave > sim.Now) sim.time.Advance((int)(leave - sim.Now), sim.activities.Get("rest"));
                if (sim.Now >= deadline) return false;
                sim.time.Advance((int)Math.Min(minutes, deadline - sim.Now));
                if (!sim.vehicles.UseForTrip(car)) sim.time.Advance((int)Math.Max(0, Math.Min(CoachMinutes / 2, deadline - sim.Now)));
                Enter(district);
            }
            else
            {
                double fare = CoachFare;
                bool canPay = sim.PlayerMoney >= fare;
                if (!canPay && mustPay) return false;
                long leave = Math.Min(arriveBy - (canPay ? CoachMinutes : HitchMinutes), deadline);
                if (leave > sim.Now) sim.time.Advance((int)(leave - sim.Now), sim.activities.Get("rest"));
                if (sim.Now >= deadline) return false;
                bool paid = sim.economy.Transfer(sim.Player.accountId, sim.state.economy.treasuryAccountId, fare, "Passagem de ônibus");
                if (!paid && mustPay) return false;
                sim.time.Advance((int)Math.Min(paid ? CoachMinutes : HitchMinutes, deadline - sim.Now));
                Enter(district);
            }
            Place(sim.world.Entry(placeId), placeId);
            return true;
        }

        bool PayFare(double fare) => sim.economy.Transfer(sim.Player.accountId, sim.state.economy.treasuryAccountId, fare, "Ônibus");

        void Enter(string districtId)
        {
            sim.world.SetDistrict(districtId);
            sim.state.meta.districtId = sim.world.DistrictId;
        }

        void Place(NavPoint point, string placeId)
        {
            var meta = sim.state.meta;
            meta.posX = point.x;
            meta.posZ = point.z;
            meta.hasPos = true;
            meta.locationPlaceId = placeId ?? "";
            Placement++;
        }
    }
}
