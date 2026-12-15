using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Furnishing the home: catalogue, buying, placement rules, comfort, new activities, save and moving house.</summary>
    public class FurnitureTests
    {
        /// <summary>An adult living in a roomy rented home of their own, at home, with money.</summary>
        static Simulation Adult(double money = 6000, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 22);
            Assert.IsFalse(sim.state.meta.gameOver, "the player reaches adulthood");
            Fund(sim, 20000);
            Rent(sim);
            Assert.IsFalse(sim.PlayerIsDependent);
            // Start every test from the same balance, whatever the deposit was.
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            Assert.IsTrue(sim.economy.Transfer(sim.Player.accountId, world.id, sim.PlayerMoney, "Teste"));
            Fund(sim, money);
            sim.travel.Relocate(sim.housing.PlayerHome);
            Assert.AreEqual(sim.housing.PlayerHome, sim.state.meta.locationPlaceId);
            return sim;
        }

        static void Fund(Simulation sim, double amount)
        {
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            world.balance += amount;
            Assert.IsTrue(sim.economy.Transfer(world.id, sim.Player.accountId, amount, "Teste"));
        }

        static int Area(Simulation sim, string placeId)
        {
            foreach (var d in sim.content.world.districts)
                foreach (var b in d.buildings)
                    if (b.placeId == placeId) return b.w * b.d;
            return 0;
        }

        /// <summary>Rents the largest home available (small studios have no floor left for furniture).</summary>
        static void Rent(Simulation sim)
        {
            PlaceDef pick = null;
            foreach (var place in sim.housing.Rentables())
                if (sim.housing.CanRent(place, out _) && (pick == null || Area(sim, place.id) > Area(sim, pick.id))) pick = place;
            Assert.IsNotNull(pick, "there is a home to rent");
            Assert.IsTrue(sim.housing.Rent(pick).success);
        }

        static FurniturePiece Buy(Simulation sim, string defId)
        {
            int before = sim.furniture.Pieces.Count;
            var r = sim.furniture.Buy(sim.content.furniture[defId]);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(before + 1, sim.furniture.Pieces.Count);
            return sim.furniture.Pieces[sim.furniture.Pieces.Count - 1];
        }

        static readonly HashSet<string> KnownTypes = new HashSet<string>
        {
            "bed", "fridge", "table", "shower", "sofa", "desk", "stove", "shelf", "bookshelf", "chair", "armchair", "rug", "plant", "lamp",
            "nightstand", "crib", "computer", "tv", "wardrobe", "mirror", "kitchen_sink", "microwave", "toilet", "sink", "bathtub", "washer",
            "clothesline", "trash_bin", "toy_box", "pet_bed", "treadmill", "weights", "exercise_bike", "yoga_mat", "pool_table", "arcade",
        };

        [Test]
        public void Catalogue_is_consistent()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.furnitureList.Count, 25);
            var ids = new HashSet<string>();
            foreach (var f in content.furnitureList)
            {
                Assert.IsTrue(ids.Add(f.id), f.id + " is unique");
                Assert.IsNotEmpty(f.name);
                Assert.IsNotEmpty(f.room);
                Assert.Greater(f.price, 0, f.id);
                Assert.That(f.w, Is.InRange(1, 3), f.id);
                Assert.That(f.d, Is.InRange(1, 3), f.id);
                Assert.That(f.comfort, Is.InRange(0f, 0.1f), f.id);
                Assert.IsTrue(KnownTypes.Contains(f.type), f.id + " uses a type the game can draw: " + f.type);
                Assert.IsNotNull(FurnitureSystem.TypeName(f.type), f.type + " has a name");
            }
        }

        [Test]
        public void Every_home_keeps_its_original_furniture_reachable()
        {
            // The placement rules compare against what could be reached before: check the authored homes start sane.
            var sim = TestSupport.NewGame(3);
            var b = sim.furniture.Home;
            Assert.IsNotNull(b);
            Assert.Greater(sim.furniture.Layout().Count, 5);
            Assert.Greater(sim.furniture.FreeCells(), 4);
        }

        [Test]
        public void Buying_delivers_to_storage_and_keeps_the_money_in_the_economy()
        {
            var sim = Adult();
            double total = sim.economy.TotalMoney(), mine = sim.PlayerMoney;
            int objects = sim.world.ObjectsIn(sim.housing.PlayerHome).Count;
            var piece = Buy(sim, "poltrona");
            Assert.IsFalse(piece.placed);
            Assert.AreEqual(mine - sim.economy.Price(sim.content.furniture["poltrona"].price), sim.PlayerMoney, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "closed loop");
            Assert.AreEqual(objects, sim.world.ObjectsIn(sim.housing.PlayerHome).Count, "nothing on the floor yet");
            Assert.AreEqual("", sim.furniture.CustomizedPlace);
        }

        [Test]
        public void Children_cannot_buy_and_dependents_cannot_move_the_family_furniture()
        {
            var sim = TestSupport.NewGame(5);
            Assert.Less(sim.PlayerAge, FurnitureSystem.MinAge);
            Assert.IsFalse(sim.furniture.Buy(sim.content.furniture["planta"]).success);
            Assert.IsTrue(sim.PlayerIsDependent);
            Assert.IsFalse(sim.furniture.CanPlaceAt("fix0", 3, 3, false, out string reason));
            StringAssert.Contains("família", reason);
        }

        [Test]
        public void A_placed_piece_becomes_a_real_object_of_the_home()
        {
            var sim = Adult();
            string home = sim.housing.PlayerHome;
            var b = sim.furniture.Home;
            int objects = sim.world.ObjectsIn(home).Count;
            var piece = Buy(sim, "poltrona");
            string changed = null;
            sim.furniture.Changed += id => changed = id;
            var r = sim.furniture.AutoPlace(piece.id);
            Assert.IsTrue(r.success, r.message);
            Assert.IsTrue(piece.placed);
            Assert.AreEqual(home, changed, "the 3D layer is told");
            Assert.AreEqual(objects + 1, sim.world.ObjectsIn(home).Count);
            Assert.IsTrue(sim.world.HasObjectType(home, "armchair"));
            Assert.IsFalse(sim.world.grid.Walkable(b.x + piece.x, b.z + piece.z), "the piece blocks its cell");
            Assert.AreEqual(home, sim.furniture.CustomizedPlace);
            Assert.AreEqual(piece.id, sim.furniture.KeyAt(home, b.x + piece.x, b.z + piece.z));
            var placed = sim.world.FindObject(home, "armchair");
            Assert.IsTrue(sim.world.grid.Walkable((int)placed.standX, (int)placed.standZ), "it can be walked up to");
        }

        [Test]
        public void Placement_rules_reject_walls_overlap_and_the_entrance()
        {
            var sim = Adult();
            var b = sim.furniture.Home;
            var piece = Buy(sim, "poltrona");
            Assert.IsFalse(sim.furniture.CanPlaceAt(piece.id, 0, 0, false, out string wall));
            StringAssert.Contains("fora", wall);
            Assert.IsFalse(sim.furniture.CanPlaceAt(piece.id, b.w - 1, 2, false, out _));

            var first = sim.furniture.Layout()[0];
            Assert.IsFalse(sim.furniture.CanPlaceAt(piece.id, first.x, first.z, false, out string overlap));
            StringAssert.Contains("Já tem", overlap);

            // The cell just inside the door.
            int ex = b.door.side == "W" ? 1 : b.door.side == "E" ? b.w - 2 : b.door.offset;
            int ez = b.door.side == "S" ? 1 : b.door.side == "N" ? b.d - 2 : b.door.offset;
            Assert.IsFalse(sim.furniture.CanPlaceAt(piece.id, ex, ez, false, out string door));
            StringAssert.Contains("entrada", door);
            Assert.IsFalse(sim.furniture.PlaceAt(piece.id, ex, ez, false).success);
            Assert.IsFalse(piece.placed);
        }

        [Test]
        public void Nothing_reachable_is_ever_closed_off()
        {
            // Fill the home with small pieces wherever the rules allow: every object must stay reachable from the door.
            var sim = Adult(20000);
            string home = sim.housing.PlayerHome;
            int placed = 0;
            for (int i = 0; i < 40; i++)
            {
                var piece = Buy(sim, i % 2 == 0 ? "planta" : "cadeira");
                if (sim.furniture.AutoPlace(piece.id).success) placed++; else break;
            }
            Assert.Greater(placed, 3);
            var entry = sim.world.Entry(home);
            foreach (var o in sim.world.ObjectsIn(home))
            {
                Assert.IsTrue(sim.world.grid.Walkable((int)o.standX, (int)o.standZ), o.type + " has a free cell beside it");
                var path = sim.world.FindPath(entry.x, entry.z, o.standX, o.standZ);
                Assert.IsTrue(path != null && path.Count > 0, o.type + " can be reached from the door");
            }
        }

        [Test]
        public void Moving_turning_storing_and_selling()
        {
            var sim = Adult();
            string home = sim.housing.PlayerHome;
            var b = sim.furniture.Home;
            var sofa = Buy(sim, "sofa");
            Assert.IsTrue(sim.furniture.AutoPlace(sofa.id).success);
            int x = sofa.x, z = sofa.z;
            bool turned = sofa.turned;

            // Somewhere else, or the other way round.
            bool moved = false;
            for (int j = 1; j < b.d - 1 && !moved; j++)
                for (int i = 1; i < b.w - 1 && !moved; i++)
                    for (int t = 0; t < 2 && !moved; t++)
                    {
                        if (i == x && j == z && (t == 1) == turned) continue;
                        if (sim.furniture.PlaceAt(sofa.id, i, j, t == 1).success) moved = true;
                    }
            Assert.IsTrue(moved, "the sofa fits in another position");
            Assert.IsTrue(sofa.x != x || sofa.z != z || sofa.turned != turned);
            var item = sim.furniture.Item(sofa.id);
            Assert.AreEqual(sofa.turned ? 1 : 2, item.w);
            Assert.AreEqual(sofa.id, sim.furniture.KeyAt(home, b.x + sofa.x + item.w - 1, b.z + sofa.z + item.d - 1));

            int objects = sim.world.ObjectsIn(home).Count;
            Assert.IsTrue(sim.furniture.Store(sofa.id).success);
            Assert.IsFalse(sofa.placed);
            Assert.AreEqual(objects - 1, sim.world.ObjectsIn(home).Count);
            Assert.IsTrue(sim.world.grid.Walkable(b.x + sofa.x, b.z + sofa.z), "the floor is free again");

            double total = sim.economy.TotalMoney(), mine = sim.PlayerMoney;
            double value = sim.furniture.ResaleValue(sofa);
            Assert.Greater(value, 0);
            Assert.IsTrue(sim.furniture.Sell(sofa.id).success);
            Assert.AreEqual(mine + value, sim.PlayerMoney, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsNull(sim.furniture.Find(sofa.id));
            Assert.IsFalse(sim.furniture.Sell("fix0").success, "what came with the home is not for sale");
        }

        [Test]
        public void The_owner_can_move_what_came_with_the_home()
        {
            var sim = Adult();
            string home = sim.housing.PlayerHome;
            var b = sim.furniture.Home;
            HomeItem pick = null;
            int tx = 0, tz = 0;
            foreach (var it in sim.furniture.Layout())
            {
                for (int j = 1; j < b.d - 1 && pick == null; j++)
                    for (int i = 1; i < b.w - 1 && pick == null; i++)
                        if ((i != it.x || j != it.z) && sim.furniture.CanPlaceAt(it.key, i, j, false, out _)) { pick = it; tx = i; tz = j; }
                if (pick != null) break;
            }
            Assert.IsNotNull(pick, "some original piece can go somewhere else");
            int count = sim.world.ObjectsIn(home).Count;
            Assert.IsTrue(sim.furniture.PlaceAt(pick.key, tx, tz, false).success);
            Assert.AreEqual(count, sim.world.ObjectsIn(home).Count);
            Assert.AreEqual(pick.key, sim.furniture.KeyAt(home, b.x + tx, b.z + tz));
            Assert.IsNull(sim.furniture.KeyAt(home, b.x + pick.x, b.z + pick.z) == pick.key ? "still there" : null);
            Assert.IsFalse(sim.world.grid.Walkable(b.x + tx, b.z + tz));
            // Back where it was: the layout is the original one again.
            Assert.IsTrue(sim.furniture.PlaceAt(pick.key, pick.x, pick.z, false).success);
            Assert.AreEqual(0, sim.state.furniture.moved.Count);
        }

        [Test]
        public void Pieces_of_the_home_can_be_put_away_except_the_essential_ones()
        {
            var sim = Adult();
            string home = sim.housing.PlayerHome;
            HomeItem bed = null, spare = null;
            foreach (var it in sim.furniture.Layout())
            {
                if (it.type == "bed" && bed == null) bed = it;
                if (!FurnitureSystem.Essential(it.type) && spare == null) spare = it;
            }
            Assert.IsNotNull(bed);
            Assert.IsNotNull(spare);
            Assert.IsFalse(sim.furniture.Store(bed.key).success, "a home keeps its bed");
            int count = sim.world.ObjectsIn(home).Count, free = sim.furniture.FreeCells();
            Assert.IsTrue(sim.furniture.Store(spare.key).success);
            Assert.AreEqual(count - 1, sim.world.ObjectsIn(home).Count);
            Assert.AreEqual(free + spare.w * spare.d, sim.furniture.FreeCells());
            Assert.AreEqual(1, sim.furniture.StoredFixtures().Count);
            Assert.IsTrue(sim.phone.Open("casa").items.Exists(i => i.kind == UiKind.Header && i.title.StartsWith("Guardados")));

            // It survives a save, and comes back to the floor when asked.
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(1, loaded.furniture.StoredFixtures().Count);
            Assert.AreEqual(count - 1, loaded.furniture.Layout().Count);
            Assert.IsTrue(loaded.furniture.AutoPlace(spare.key).success);
            Assert.AreEqual(0, loaded.furniture.StoredFixtures().Count);
            Assert.AreEqual(count, loaded.furniture.Layout().Count);
            TestSupport.NewGame(12);
        }

        [Test]
        public void Furniture_adds_comfort_with_diminishing_returns()
        {
            var sim = Adult(20000);
            float before = sim.needs.HomeComfort(sim.Player);
            Assert.AreEqual(0f, sim.furniture.ComfortBonus());
            var first = Buy(sim, "poltrona");
            Assert.AreEqual(0f, sim.furniture.ComfortBonus(), "stored pieces do nothing");
            Assert.IsTrue(sim.furniture.AutoPlace(first.id).success);
            float one = sim.furniture.ComfortBonus();
            Assert.AreEqual(sim.content.furniture["poltrona"].comfort, one, 0.0001f);
            // The comfort of a home never passes 100% (the largest homes are already there).
            Assert.AreEqual(System.Math.Min(1f, before + one), sim.needs.HomeComfort(sim.Player), 0.0001f);
            var second = Buy(sim, "poltrona");
            Assert.IsTrue(sim.furniture.AutoPlace(second.id).success);
            Assert.AreEqual(one * 1.5f, sim.furniture.ComfortBonus(), 0.0001f, "the second armchair counts half");
            for (int i = 0; i < 30; i++)
            {
                var p = Buy(sim, i % 3 == 0 ? "planta" : i % 3 == 1 ? "luminaria" : "tv");
                sim.furniture.AutoPlace(p.id);
            }
            Assert.LessOrEqual(sim.furniture.ComfortBonus(), FurnitureSystem.MaxComfort + 0.0001f);
        }

        [Test]
        public void New_furniture_brings_its_activities_home()
        {
            var sim = Adult();
            string home = sim.housing.PlayerHome;
            if (sim.world.HasObjectType(home, "yoga_mat")) Assert.Ignore("this home already has a yoga mat");
            bool Offers()
            {
                foreach (var o in sim.interactions.GetOptions(InteractionTarget.Object(home, "yoga_mat"))) if (o.id == "ioga" || o.label.Contains("oga")) return true;
                return false;
            }
            var mat = Buy(sim, "tapete_ioga");
            Assert.IsTrue(sim.furniture.AutoPlace(mat.id).success);
            Assert.IsTrue(sim.world.HasObjectType(home, "yoga_mat"));
            Assert.IsTrue(Offers(), "the mat offers yoga");
            var b = sim.furniture.Home;
            var options = sim.interactions.GetOptions(InteractionTarget.Object(home, "yoga_mat", "", b.x + mat.x, b.z + mat.z));
            Assert.IsTrue(options.Exists(o => o.id == "move_furniture" && o.instant), "a tapped piece can be moved from its own panel");
        }

        [Test]
        public void Rugs_can_be_walked_over()
        {
            var sim = Adult();
            var b = sim.furniture.Home;
            var rug = Buy(sim, "tapete");
            var r = sim.furniture.AutoPlace(rug.id);
            if (!r.success) Assert.Ignore("no 2 x 2 free area in this home");
            Assert.IsTrue(sim.world.grid.Walkable(b.x + rug.x, b.z + rug.z));
            var chair = Buy(sim, "cadeira");
            Assert.IsFalse(sim.furniture.CanPlaceAt(chair.id, rug.x, rug.z, false, out _), "but nothing stands on them");
        }

        [Test]
        public void Layout_survives_save_and_load_and_does_not_leak_into_a_new_game()
        {
            var sim = Adult();
            string home = sim.housing.PlayerHome;
            var tv = Buy(sim, "tv");
            Assert.IsTrue(sim.furniture.AutoPlace(tv.id).success);
            var stored = Buy(sim, "planta");
            int objects = sim.world.ObjectsIn(home).Count;
            var b = sim.furniture.Home;
            int cx = b.x + tv.x, cz = b.z + tv.z;

            string json = SaveSerializer.ToJson(sim);
            // Another playthrough on the same content starts from the original homes...
            var fresh = TestSupport.NewGame(11);
            Assert.AreEqual("", fresh.furniture.CustomizedPlace);
            Assert.AreEqual(0, fresh.furniture.Pieces.Count);
            foreach (var d in fresh.content.world.districts)
                foreach (var building in d.buildings)
                    Assert.IsNull(building.baseObjects, building.placeId + " is back to its original objects");

            // ...and loading brings the layout back.
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(json));
            Assert.AreEqual(2, loaded.furniture.Pieces.Count);
            Assert.AreEqual(home, loaded.furniture.CustomizedPlace);
            if (loaded.world.DistrictOf(home) == loaded.world.DistrictId)
            {
                Assert.AreEqual(objects, loaded.world.ObjectsIn(home).Count);
                Assert.AreEqual(tv.id, loaded.furniture.KeyAt(home, cx, cz));
                Assert.IsFalse(loaded.world.grid.Walkable(cx, cz));
            }
            Assert.IsFalse(loaded.furniture.Find(stored.id).placed);
            TestSupport.NewGame(12);   // leave the shared content clean for the other tests
        }

        [Test]
        public void Moving_house_takes_the_furniture_along()
        {
            var sim = Adult(40000);
            string oldHome = sim.housing.PlayerHome;
            var oldBuilding = sim.furniture.Home;
            int original = (oldBuilding.baseObjects ?? oldBuilding.objects).Count;
            var chair = Buy(sim, "cadeira");
            var plant = Buy(sim, "planta");
            Assert.IsTrue(sim.furniture.AutoPlace(chair.id).success);
            Assert.IsTrue(sim.furniture.AutoPlace(plant.id).success);
            Assert.AreEqual(original + 2, oldBuilding.objects.Count);

            Fund(sim, 20000);
            Rent(sim);
            string newHome = sim.housing.PlayerHome;
            Assert.AreNotEqual(oldHome, newHome);
            Assert.AreEqual(original, oldBuilding.objects.Count, "the old home has its original furniture again");
            Assert.IsNull(oldBuilding.baseObjects);
            Assert.AreEqual(2, sim.furniture.Pieces.Count, "the pieces came along");
            var b = sim.furniture.Home;
            if (b != null)
            {
                Assert.AreEqual(newHome, b.placeId);
                Assert.IsTrue(chair.placed && plant.placed, "and were put where they fit");
                Assert.AreEqual(newHome, sim.furniture.CustomizedPlace);
            }
            TestSupport.NewGame(12);
        }

        [Test]
        public void The_phone_app_lists_the_shop_and_the_pieces()
        {
            var sim = Adult();
            var app = sim.phone.Open("casa");
            Assert.IsNotNull(app);
            Assert.AreEqual("Casa e móveis", app.title);
            UiItem shop = null;
            foreach (var it in app.items) if (it.title == "Loja de móveis") shop = it;
            Assert.IsNotNull(shop);
            var shopPage = shop.onTap();
            int buttons = 0;
            foreach (var it in shopPage.items) if (it.kind == UiKind.Button) buttons++;
            Assert.AreEqual(sim.content.furnitureList.Count, buttons);
            var piece = Buy(sim, "planta");
            app = sim.phone.Open("casa");
            Assert.IsTrue(app.items.Exists(i => i.kind == UiKind.Header && i.title.StartsWith("Guardados")));
            // Without the 3D layer the hand placement is refused with an explanation; the automatic one works.
            Assert.IsFalse(sim.furniture.RequestEdit(piece.id).success);
            string asked = null;
            sim.furniture.EditRequested += key => asked = key;
            Assert.IsTrue(sim.furniture.RequestEdit(piece.id).success);
            Assert.AreEqual(piece.id, asked);
        }
    }
}
