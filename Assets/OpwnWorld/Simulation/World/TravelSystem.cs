using System;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Moves the player between districts. The city is several walkable districts linked by bus: a ride costs the fare
    /// and calendar time, switches the active district of the <see cref="WorldMap"/> and leaves the player at the
    /// destination's bus stop. The automatic routine uses the same rules, so nobody ever "walks" across districts for free
    /// without it being accounted for.
    /// </summary>
    public class TravelSystem
    {
        /// <summary>Length of a bus trip between two districts.</summary>
        public const int BusMinutes = 30;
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

        /// <summary>One-way fare at today's prices.</summary>
        public double Fare => sim.economy.Price(sim.content.economy.busFare);

        public string DistrictName(string districtId) => sim.world.District(districtId)?.name ?? "";

        /// <summary>" (Centro)"-style suffix for a place that is not in the district the player is in; empty when it is.</summary>
        public string Elsewhere(string placeId)
        {
            if (sim.world.IsOnMap(placeId)) return "";
            string district = sim.world.DistrictOf(placeId);
            // Off-map places still belong to a district of the city.
            if (district == null && sim.content.places.TryGetValue(placeId ?? "", out var place)) district = place.district;
            string name = DistrictName(district);
            return name == "" || district == District ? " (de ônibus)" : " (" + name + ")";
        }

        /// <summary>Takes the bus to another district: pays the fare, spends the trip and arrives at its bus stop.</summary>
        public ActionResult Ride(string districtId)
        {
            var target = sim.world.District(districtId);
            if (target == null) return ActionResult.Fail("Esse destino não existe.");
            if (districtId == District) return ActionResult.Fail("Você já está aqui: " + target.name + ".");
            double fare = Fare;
            if (!PayFare(fare)) return ActionResult.Fail("Você não tem dinheiro para a passagem (" + GameCalendar.Money(fare) + ").");
            sim.time.Advance(BusMinutes);
            Arrive(districtId);
            return ActionResult.Ok("Você desceu do ônibus: " + target.name + ".");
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

        /// <summary>Minutes of a trip between districts with the player's vehicle, or by bus without one.</summary>
        public int TripMinutes => sim.vehicles.Def(Vehicle)?.tripMinutes ?? BusMinutes;

        /// <summary>
        /// Goes to another district with the player's own vehicle, straight to the door of <paramref name="placeId"/>
        /// (or to the district's bus stop when a district id is given). No fare and no walk to the stop: fuel and wear.
        /// </summary>
        public ActionResult Drive(string placeOrDistrictId)
        {
            bool toDistrict = sim.world.District(placeOrDistrictId) != null;
            string district = toDistrict ? placeOrDistrictId : sim.world.DistrictOf(placeOrDistrictId);
            if (district == null) return ActionResult.Fail("Não há caminho até lá.");
            if (district == District) return ActionResult.Fail("Você já está neste bairro.");
            var v = Vehicle;
            var def = sim.vehicles.Def(v);
            if (def == null) return ActionResult.Fail("Você não tem um veículo em condições de uso.");
            sim.time.Advance(def.tripMinutes);
            if (!sim.vehicles.UseForTrip(v)) sim.time.Advance(BusMinutes);   // broke down: the rest of the way takes longer
            Enter(district);
            if (toDistrict || !sim.world.IsOnMap(placeOrDistrictId)) Place(sim.world.BusStop(), sim.world.layout.busStop);
            else Place(sim.world.Entry(placeOrDistrictId), placeOrDistrictId);
            return ActionResult.Ok("Você chegou " + (def.kind == "bike" ? "de bicicleta" : def.kind == "moped" ? "de scooter" : "de carro") + ": " + DistrictName(district) + ".");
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
        /// Routine version of going somewhere. When the place is in another district the trip is paid (one fare) and takes
        /// time, never past <paramref name="deadline"/>. Without money the player walks, which takes longer, unless
        /// <paramref name="mustPay"/> — then the trip is given up. With an appointment (<paramref name="arriveBy"/>) the
        /// player leaves just in time and waits where they already are. Returns false when the player did not get there.
        /// Places that are not walkable anywhere are left to the caller (they are round trips by bus) and return true.
        /// </summary>
        public bool Commute(string placeId, long deadline, bool mustPay = false, long arriveBy = 0)
        {
            string district = sim.world.DistrictOf(placeId);
            if (district == null) return true;
            var own = district != District ? Vehicle : null;
            if (own != null)
            {
                // With a vehicle of their own the player leaves later, pays no fare and arrives at the door.
                int minutes = sim.vehicles.Def(own).tripMinutes;
                long leave = Math.Min(arriveBy - minutes, deadline);
                if (leave > sim.Now) sim.time.Advance((int)(leave - sim.Now), sim.activities.Get("rest"));
                if (sim.Now >= deadline) return false;
                sim.time.Advance((int)Math.Min(minutes, deadline - sim.Now));
                if (!sim.vehicles.UseForTrip(own)) sim.time.Advance((int)Math.Max(0, Math.Min(BusMinutes, deadline - sim.Now)));
                Enter(district);
            }
            else if (district != District)
            {
                double fare = Fare;
                bool canPay = sim.PlayerMoney >= fare;
                if (!canPay && mustPay) return false;
                long leave = Math.Min(arriveBy - (canPay ? BusMinutes : WalkMinutes), deadline);
                if (leave > sim.Now) sim.time.Advance((int)(leave - sim.Now), sim.activities.Get("rest"));
                if (sim.Now >= deadline) return false;
                bool paid = PayFare(fare);
                if (!paid && mustPay) return false;
                sim.time.Advance((int)Math.Min(paid ? BusMinutes : WalkMinutes, deadline - sim.Now));
                Enter(district);
            }
            Place(sim.world.Entry(placeId), placeId);
            return true;
        }

        bool PayFare(double fare) => sim.economy.Transfer(sim.Player.accountId, sim.state.economy.treasuryAccountId, fare, "Ônibus");

        void Arrive(string districtId)
        {
            Enter(districtId);
            Place(sim.world.BusStop(), sim.world.layout.busStop);
        }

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
