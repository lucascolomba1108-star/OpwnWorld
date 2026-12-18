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

        /// <summary>Somewhere across town: too far to simply walk.</summary>
        const string Far = "banco", FarToo = "fabrica_alimentos";
        [Test]
        public void CrashWithoutCoverageCanBeFatalAndDoesNotPayTwice()
        {
            var sim = Adult(90000);
            GetLicense(sim);
            var cars = sim.vehicles;
            Assert.IsTrue(cars.Buy(sim.content.vehicles["sedan"]).success);
            var v = cars.Active;
            v.uninsured = true;
            sim.Player.needs.health = 12;
            Assert.IsTrue(cars.Crash(v,11,false).success);
            Assert.AreEqual(0,v.claim);
            Assert.IsTrue(sim.state.meta.gameOver);
            Assert.IsTrue(sim.state.emergency.funeral);
            int trips = v.trips;
            Assert.IsFalse(cars.Crash(v,11,false).success);
            Assert.AreEqual(trips,v.trips);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BeltReducesInjuryAndLowSpeedDoesNotDeployAirbag(bool belt)
        {
            var sim = Adult(90000);
            GetLicense(sim);
            var cars = sim.vehicles;
            Assert.IsTrue(cars.Buy(sim.content.vehicles["sedan"]).success);
            sim.Player.needs.health = 80;
            Assert.IsTrue(cars.Crash(cars.Active,4,belt).success);
            Assert.IsFalse(sim.state.emergency.airbag);
            Assert.AreEqual(belt ? 0 : 6,sim.state.emergency.hours);
            Assert.AreEqual(belt ? 70.8 : 60,sim.Player.needs.health,.01);
        }

        [Test]
        public void Road_contact_is_latched_and_lane_changes_can_finish()
        {
            var run = new RoadRun(0);
            run.Step(4);
            Assert.IsTrue(run.Crashed);
            var hit = run.Z;
            run.Step(4);
            Assert.AreEqual(hit, run.Z);
            var slow = new RoadRun(0) { Brake = true };
            slow.Step(15);
            Assert.IsTrue(slow.Crashed);
            Assert.Less(slow.Impact, run.Impact);
            for (int trip = 0; trip < 3; trip++)
            {
                run = new RoadRun(trip);
                for (int frame = 0; frame < 500 && !run.Arrived; frame++)
                {
                    for (int i = 0; i < RoadRun.Count; i++)
                    {
                        float ahead = run.CarZ(i) - run.Z;
                        if (ahead > 4 && ahead < 16 && run.CarX(i) == run.Target * RoadRun.Lane)
                            run.Steer(run.Target < 1 ? 1 : -1);
                    }
                    run.Step(.05f);
                }
                Assert.IsTrue(run.Arrived);
            }
        }

        [Test]
        public void Garage_preserves_style_and_repairs_a_crashed_supercar()
        {
            var sim = Adult(400000);
            GetLicense(sim);
            var cars = sim.vehicles;
            Assert.IsTrue(cars.Buy(sim.content.vehicles["supercar"]).success);
            var car = cars.Active;
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place("oficina")).Exists(o => o.id == "auto_shop_" + car.id));
            double before = sim.PlayerMoney;
            Assert.IsFalse(cars.Customize(car, 9, 1, "oficina").success);
            Assert.IsFalse(cars.Customize(car, 1, 1, "banco").success);
            double quote = cars.StyleCost(car, 1, 2);
            Assert.IsTrue(cars.Customize(car, 1, 2, "oficina").success);
            Assert.IsFalse(cars.Customize(car, 1, 2, "oficina").success);
            Assert.AreEqual(before - quote, sim.PlayerMoney, .01);
            Assert.IsTrue(cars.Crash(car, 11).success);
            Assert.IsTrue(car.dented);
            Assert.Greater(car.claim, 0);
            Assert.IsTrue(sim.state.emergency.airbag);
            sim.state.emergency.Discharge(sim);
            cars.Care(1);
            Assert.IsTrue(car.dented);
            Assert.Greater(cars.ServiceCost(car), 0);
            Assert.IsFalse(car.broken);
            Assert.IsTrue(cars.Crash(car, 11).success);
            Assert.IsTrue(car.broken);
            Assert.IsFalse(cars.CanUse(car, out _));
            var saved = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var restored = saved.vehicles.Find(car.id);
            Assert.IsTrue(restored.dented && restored.broken);
            Assert.AreEqual(car.paint, restored.paint);
            Assert.AreEqual(car.rims, restored.rims);
            before = sim.PlayerMoney;
            quote = cars.ServiceCost(car);
            Assert.IsTrue(cars.Service(car).success);
            Assert.AreEqual(before - quote, sim.PlayerMoney, .01);
            Assert.IsFalse(car.dented);
            Assert.AreEqual(0,car.claim);
            Assert.IsTrue(cars.CanUse(car, out _));
            Assert.AreEqual(100, car.condition);
            Assert.AreEqual(1, car.paint);
            Assert.AreEqual(2, car.rims);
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
            double money = sim.PlayerMoney;
            long now = sim.Now;
            int cells = sim.travel.CellsTo(Far);
            Assert.Greater(cells, TravelSystem.WalkCells);
            Assert.IsTrue(sim.travel.Drive(Far).success);
            Assert.AreEqual(Far, sim.state.meta.locationPlaceId);
            Assert.AreEqual(sim.world.SectorOf(Far), sim.travel.Sector);
            Assert.AreEqual(money, sim.PlayerMoney, 0.001, "pedalling is free");
            int minutes = TravelSystem.VehicleTime(cells, sim.content.vehicles["bike"]);
            Assert.AreEqual(minutes, sim.Now - now);
            Assert.Less(minutes, TravelSystem.WalkTime(cells), "faster than on foot");
            Assert.IsFalse(sim.travel.Drive(Far).success, "already there");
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

            // A destination across town.
            string target = Far;
            double money = sim.PlayerMoney;
            long now = sim.Now;
            int cells = sim.travel.CellsTo(target);
            Assert.IsTrue(sim.travel.Drive(target).success);
            Assert.AreEqual(target, sim.state.meta.locationPlaceId, "arrives at the destination, not at the bus stop");
            Assert.AreEqual(TravelSystem.VehicleTime(cells, def), sim.Now - now);
            Assert.Less(sim.Now - now, TravelSystem.BusTime(cells), "faster than the bus");
            Assert.AreEqual(sim.vehicles.FuelCost(def), money - sim.PlayerMoney, 0.01);
            Assert.Less(car.condition, 100f);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // A full tank pays the next trips in advance.
            sim.vehicles.Refuel();
            money = sim.PlayerMoney;
            Assert.IsTrue(sim.travel.Drive(FarToo).success);
            Assert.AreEqual(money, sim.PlayerMoney, 0.001);
            Assert.AreEqual(VehicleSystem.TankTrips - 1, car.fuelTrips);
        }

        [Test]
        public void The_routine_commute_uses_the_vehicle()
        {
            var sim = Adult();
            sim.vehicles.Buy(sim.content.vehicles["ebike"]);
            string target = Far;
            long now = sim.Now;
            double treasury = sim.economy.Treasury.balance;
            int cells = sim.travel.CellsTo(target);
            Assert.IsTrue(sim.travel.Commute(target, sim.Now + 600));
            Assert.AreEqual(TravelSystem.VehicleTime(cells, sim.content.vehicles["ebike"]), sim.Now - now);
            Assert.AreEqual(target, sim.state.meta.locationPlaceId);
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
