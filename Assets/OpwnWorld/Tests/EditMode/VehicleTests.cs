using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The player's vehicles: licence, purchase, trips between districts, weekly costs, wear, repair and sale.</summary>
    public class VehicleTests
    {
        static Simulation Adult(double money = 30000, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 19);
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            Assert.IsTrue(sim.economy.Transfer(world.id, sim.Player.accountId, money, "Teste"));
            return sim;
        }

        static void GetLicense(Simulation sim)
        {
            for (int i = 0; i < VehicleSystem.LessonsNeeded; i++) Assert.IsTrue(sim.vehicles.TakeLesson().success);
            Assert.IsTrue(sim.vehicles.HasLicense);
        }

        static string OtherDistrict(Simulation sim)
        {
            foreach (var d in sim.world.Districts) if (d.id != sim.travel.District) return d.id;
            return null;
        }

        [Test]
        public void Catalogue_is_consistent()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.vehicleList.Count, 6);
            foreach (var v in content.vehicleList)
            {
                Assert.IsNotEmpty(v.name);
                Assert.Greater(v.price, 0);
                Assert.That(v.tripMinutes, Is.InRange(5, TravelSystem.WalkMinutes - 1), v.id + " is faster than walking");
                Assert.Contains(v.kind, new[] { "bike", "moped", "car" });
                if (v.kind != "bike") Assert.IsTrue(v.license, v.id + " needs a licence");
            }
            foreach (string place in new[] { VehicleSystem.Dealer, VehicleSystem.Fuel, VehicleSystem.Garage })
                Assert.IsTrue(content.places.ContainsKey(place), place);
        }

        [Test]
        public void Licence_takes_lessons_and_cars_need_it()
        {
            var sim = Adult();
            var car = sim.content.vehicles["used_car"];
            Assert.IsFalse(sim.vehicles.CanBuy(car, out string why));
            StringAssert.Contains("carteira", why);
            double total = sim.economy.TotalMoney();
            long before = sim.Now;
            GetLicense(sim);
            Assert.GreaterOrEqual(sim.Now - before, VehicleSystem.LessonsNeeded * VehicleSystem.LessonMinutes, "lessons take calendar time");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsFalse(sim.vehicles.CanTakeLesson(out _));
            Assert.IsTrue(sim.vehicles.CanBuy(car, out why), why);
        }

        [Test]
        public void A_bicycle_needs_no_licence_and_replaces_the_bus()
        {
            var sim = Adult();
            Assert.IsNull(sim.travel.Vehicle);
            Assert.AreEqual(TravelSystem.BusMinutes, sim.travel.TripMinutes);
            Assert.IsTrue(sim.vehicles.Buy(sim.content.vehicles["bike"]).success);
            Assert.IsNotNull(sim.travel.Vehicle);
            Assert.AreEqual(sim.content.vehicles["bike"].tripMinutes, sim.travel.TripMinutes);
            string to = OtherDistrict(sim);
            double money = sim.PlayerMoney;
            long now = sim.Now;
            Assert.IsTrue(sim.travel.Drive(to).success);
            Assert.AreEqual(to, sim.travel.District);
            Assert.AreEqual(money, sim.PlayerMoney, 0.001, "pedalling is free");
            Assert.AreEqual(sim.content.vehicles["bike"].tripMinutes, sim.Now - now);
            Assert.AreEqual(1, sim.vehicles.Owned[0].trips);
        }

        [Test]
        public void Driving_pays_fuel_wears_the_car_and_arrives_at_the_door()
        {
            var sim = Adult();
            GetLicense(sim);
            double total = sim.economy.TotalMoney();
            var def = sim.content.vehicles["compact"];
            Assert.IsTrue(sim.vehicles.Buy(def).success);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "the dealer receives the price");
            var car = sim.vehicles.Active;
            Assert.AreEqual(def.id, car.defId);

            // A destination that is walkable in another district.
            string target = null;
            foreach (var place in sim.content.placeList)
            {
                string d = sim.world.DistrictOf(place.id);
                if (d != null && d != sim.travel.District && place.type != "home" && place.type != "bus_stop") { target = place.id; break; }
            }
            Assert.IsNotNull(target);
            double money = sim.PlayerMoney;
            long now = sim.Now;
            Assert.IsTrue(sim.travel.Drive(target).success);
            Assert.AreEqual(sim.world.DistrictOf(target), sim.travel.District);
            Assert.AreEqual(target, sim.state.meta.locationPlaceId, "arrives at the destination, not at the bus stop");
            Assert.AreEqual(def.tripMinutes, sim.Now - now);
            Assert.AreEqual(sim.vehicles.FuelCost(def), money - sim.PlayerMoney, 0.01);
            Assert.Less(car.condition, 100f);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // A full tank pays the next trips in advance.
            sim.vehicles.Refuel();
            money = sim.PlayerMoney;
            Assert.IsTrue(sim.travel.Drive(OtherDistrict(sim)).success);
            Assert.AreEqual(money, sim.PlayerMoney, 0.001);
            Assert.AreEqual(VehicleSystem.TankTrips - 1, car.fuelTrips);
        }

        [Test]
        public void The_routine_commute_uses_the_vehicle()
        {
            var sim = Adult();
            sim.vehicles.Buy(sim.content.vehicles["ebike"]);
            string target = null;
            foreach (var place in sim.content.placeList)
            {
                string d = sim.world.DistrictOf(place.id);
                if (d != null && d != sim.travel.District && place.type != "home") { target = place.id; break; }
            }
            long now = sim.Now;
            double treasury = sim.economy.Treasury.balance;
            Assert.IsTrue(sim.travel.Commute(target, sim.Now + 600));
            Assert.AreEqual(sim.content.vehicles["ebike"].tripMinutes, sim.Now - now);
            Assert.AreEqual(treasury, sim.economy.Treasury.balance, 0.001, "no bus fare was paid");
        }

        [Test]
        public void Weekly_costs_wear_breakdown_repair_and_sale()
        {
            var sim = Adult();
            GetLicense(sim);
            var def = sim.content.vehicles["used_car"];
            sim.vehicles.Buy(def);
            var car = sim.vehicles.Active;
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason * 3);
            Assert.Greater(sim.state.garage.lastWeeklyCost, 0, "insurance and upkeep are charged every week");
            Assert.Less(car.condition, 100f);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);

            // A worn-out car eventually breaks down on a trip and then cannot be used.
            car.condition = 5;
            int guard = 0;
            while (!car.broken && guard++ < 200) { sim.vehicles.UseForTrip(car); car.condition = 5; }
            Assert.IsTrue(car.broken);
            Assert.IsNull(sim.travel.Vehicle, "a broken car does not run");
            Assert.AreEqual(TravelSystem.BusMinutes, sim.travel.TripMinutes);
            double broken = sim.vehicles.ResaleValue(car);

            total = sim.economy.TotalMoney();
            Assert.Greater(sim.vehicles.ServiceCost(car), 0);
            Assert.IsTrue(sim.vehicles.Service(car).success);
            Assert.IsFalse(car.broken);
            Assert.AreEqual(100f, car.condition);
            Assert.IsNotNull(sim.travel.Vehicle);
            Assert.Greater(sim.vehicles.ResaleValue(car), broken);
            Assert.Less(sim.vehicles.ResaleValue(car), sim.economy.Price(def.price), "it is worth less than new");

            double money = sim.PlayerMoney, value = sim.vehicles.ResaleValue(car);
            Assert.IsTrue(sim.vehicles.Sell(car).success);
            Assert.AreEqual(money + value, sim.PlayerMoney, 0.01);
            Assert.AreEqual(0, sim.vehicles.Owned.Count);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void Car_chores_need_a_vehicle_and_the_app_and_save_work()
        {
            var sim = Adult();
            var fuel = sim.content.activities["abastecer"];
            Assert.IsFalse(sim.activities.CanPerform(fuel, out string why) && why == "");
            Assert.IsFalse(sim.vehicles.Meets("motor"));
            Assert.IsFalse(sim.vehicles.Meets("any"));
            sim.vehicles.Buy(sim.content.vehicles["bike"]);
            Assert.IsTrue(sim.vehicles.Meets("any"));
            Assert.IsFalse(sim.vehicles.Meets("motor"), "a bicycle takes no fuel");
            GetLicense(sim);
            sim.vehicles.Buy(sim.content.vehicles["scooter"]);
            Assert.IsTrue(sim.vehicles.Meets("motor"));

            var page = sim.phone.Open("transporte");
            Assert.IsNotNull(page);
            int buttons = 0;
            foreach (var item in page.items) if (item.kind == UiKind.Button) buttons++;
            Assert.Greater(buttons, 6, "garage actions and the catalogue");

            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(2, loaded.vehicles.Owned.Count);
            Assert.IsTrue(loaded.vehicles.HasLicense);
            Assert.AreEqual(sim.vehicles.Active.defId, loaded.vehicles.Active.defId);
        }
    }
}
