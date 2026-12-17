using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The street trade: stock bought from the gang, sold where there are buyers, and what the police does about it.</summary>
    [TestFixture]
    public class TradeTests
    {
        static Simulation Adult(long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 24);
            Assert.IsFalse(sim.state.meta.gameOver);
            var s = sim.state.crime;
            s.heat = 0; s.trace = 0; s.cases.Clear(); s.record.Clear(); s.warrant = false; s.jailPending = false; s.serving = false; s.hotCar = 0; s.goods = 0;
            s.hostileUntilDay = -1;
            sim.state.garage.vehicles.Clear();
            sim.Player.skills["furtividade"] = 100;
            GoTo(sim, 15 * 60);
            return sim;
        }

        static void GoTo(Simulation sim, int minuteOfDay)
        {
            long target = sim.Today * GameCalendar.MinutesPerDay + minuteOfDay;
            if (target <= sim.Now) target += GameCalendar.MinutesPerDay;
            int guard = 0;
            while (sim.Now < target && guard++ < 5000 && !sim.state.meta.gameOver)
            {
                var p = sim.Player;
                p.needs.energy = 90; p.needs.satiety = 85; p.needs.health = 90; p.needs.hygiene = 80;
                sim.time.Advance((int)Math.Min(60, target - sim.Now), sim.content.activities["rest"]);
                TestSupport.ResolvePending(sim);
            }
        }

        static string Sector(Simulation sim, string placeId) => sim.content.places[placeId].district;

        /// <summary>An open spot in a neighbourhood (any when null), preferring the given type.</summary>
        static string Spot(Simulation sim, string sector = null, bool not = false)
        {
            foreach (var p in sim.content.placeList)
            {
                if (p.offMap || !sim.crime.IsSpot(p.id) || !sim.interactions.IsOpen(p.id)) continue;
                if (sector != null && (Sector(sim, p.id) == sector) == not) continue;
                return p.id;
            }
            return null;
        }

        static void Member(Simulation sim, int rank)
        {
            sim.state.crime.member = true; sim.state.crime.rank = rank; sim.state.crime.rep = 300;
        }

        [Test]
        public void TheContentIsComplete()
        {
            var db = TestSupport.Content();
            Assert.AreEqual(3, db.trade.products.Count);
            Assert.IsTrue(db.trade.products.Exists(p => p.minRank < 0), "something an outsider can buy");
            foreach (string t in db.trade.spots) Assert.IsTrue(db.placeList.Exists(p => p.type == t && !p.offMap), t + " is on the map");
            foreach (var kv in db.trade.wealth) Assert.IsTrue(db.placeList.Exists(p => p.district == kv.Key), "neighbourhood " + kv.Key + " exists");
        }

        [Test]
        public void StockIsBoughtFromTheGangByWhoItKnows()
        {
            var sim = Adult();
            var s = sim.state.crime;
            string hideout = sim.content.crime.hideout;
            var cheap = sim.crime.Product("bruma");
            var dear = sim.crime.Product("vertice");
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 20000, "Teste");

            s.rep = 0; s.member = false;
            Assert.IsFalse(sim.crime.CanBuyStock(cheap, 5, out string why));
            StringAssert.Contains("conhece", why);
            Assert.IsNull(sim.interactions.GetOptions(InteractionTarget.Place(hideout)).Find(o => o.id == "underworld")?.children().Find(o => o.id == "trade_buy"));

            // Known, but not one of them: dearer, and only the cheapest.
            s.rep = sim.content.crime.joinRep;
            double outsider = sim.crime.UnitCost(cheap);
            Assert.IsFalse(sim.crime.CanBuyStock(dear, 5, out why));
            double total = sim.economy.TotalMoney(), gang = sim.crime.Gang.balance;
            Assert.IsTrue(sim.crime.BuyStock(cheap, 5).success);
            Assert.AreEqual(5, sim.crime.Stock("bruma"));
            Assert.AreEqual(gang + outsider * 5, sim.crime.Gang.balance, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            var option = sim.interactions.GetOptions(InteractionTarget.Place(hideout)).Find(o => o.id == "underworld").children().Find(o => o.id == "trade_buy");
            Assert.IsNotNull(option);
            Assert.IsTrue(option.page().items.Exists(i => i.title == "Na mochila"));

            // One of them: the house price, more to carry, and the rest of the shelf by rank.
            Member(sim, 1);
            Assert.Less(sim.crime.UnitCost(cheap), outsider);
            Assert.IsTrue(sim.crime.CanBuyStock(sim.crime.Product("faisca"), 5, out why), why);
            Assert.IsFalse(sim.crime.CanBuyStock(dear, 5, out why));
            Member(sim, 3);
            Assert.IsTrue(sim.crime.CanBuyStock(dear, 5, out why), why);
            Assert.IsFalse(sim.crime.CanBuyStock(cheap, sim.crime.CarryLimit, out why), "five are already in the bag");
            StringAssert.Contains("carregar", why);

            s.hostileUntilDay = sim.Today + 5;
            Assert.IsFalse(sim.crime.CanBuyStock(cheap, 5, out why));
        }

        [Test]
        public void ASaleMovesMoneyFromTheNeighbourhoodAndWearsTheCornerOut()
        {
            var sim = Adult();
            Member(sim, 1);
            var s = sim.state.crime;
            var p = sim.crime.Product("bruma");
            string spot = Spot(sim, sim.content.crime.gangSector, not: true);
            Assert.IsNotNull(spot);
            string sector = Sector(sim, spot);
            s.stock["bruma"] = 30;

            Assert.IsFalse(sim.crime.CanSell(p, sim.content.crime.hideout, out string why), "not a place with buyers");
            Assert.IsTrue(sim.crime.CanSell(p, spot, out why), why);
            int demand = sim.crime.Demand(p, spot);
            Assert.Greater(demand, 2);
            double unit = sim.crime.UnitPrice(p, spot);
            // Buyers with money in their pockets, whatever the year did to the town: the sale is what is measured.
            foreach (var h in sim.state.households) if (h.id != sim.Player.householdId) sim.economy.Transfer(sim.state.economy.worldAccountId, h.accountId, unit * 10, "Teste");
            double total = sim.economy.TotalMoney(), stash = sim.crime.Dirty, gang = sim.crime.Gang.balance;

            var r = sim.crime.SellStock(p, spot);
            Assert.IsTrue(r.success, r.message);
            if (sim.crime.Busy) Assert.Inconclusive("a patrol showed up on this seed");
            int sold = 30 - sim.crime.Stock("bruma");
            Assert.That(sold, Is.InRange(1, demand));
            double cut = sim.crime.Gang.balance - gang;
            Assert.AreEqual(sold * unit * sim.content.trade.gangCut, cut, 0.05, "the gang takes its part");
            Assert.AreEqual(sold * unit, sim.crime.Dirty - stash + cut, 0.05);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "the buyers paid: nothing was made");
            Assert.IsNotNull(s.cases.Find(k => k.crimeId == "trafico"));

            // The corner bought what it wanted: fewer buyers, worse price, until the days go by.
            Assert.Greater(sim.crime.Saturation(sector), 0);
            Assert.LessOrEqual(sim.crime.Demand(p, spot), demand);
            Assert.Less(sim.crime.UnitPrice(p, spot), unit);
            s.turf[sector] = 1f;
            Assert.AreEqual(0, sim.crime.Demand(p, spot));
            Assert.IsFalse(sim.crime.CanSell(p, spot, out why));
            TestSupport.LiveDays(sim, 14);
            Assert.Less(sim.crime.Saturation(sector), 0.05f);
        }

        [Test]
        public void ARicherNeighbourhoodPaysMoreAndAKnownNameSellsMore()
        {
            var sim = Adult();
            Member(sim, 1);
            var p = sim.crime.Product("bruma");
            string rich = null, poor = null;
            foreach (var pl in sim.content.placeList)
            {
                if (pl.offMap || !sim.crime.IsSpot(pl.id)) continue;
                if (pl.district == "nobre") rich = rich ?? pl.id;
                if (pl.district == "pobre") poor = poor ?? pl.id;
            }
            if (rich == null || poor == null) Assert.Inconclusive("the map has no spot in both neighbourhoods");
            Assert.Greater(sim.crime.UnitPrice(p, rich), sim.crime.UnitPrice(p, poor));
            Assert.Greater(sim.crime.BustRisk(5, rich), sim.crime.BustRisk(5, poor), "and it is better policed");

            int known = sim.crime.Demand(p, poor);
            sim.state.crime.rep = 0;
            Assert.Less(sim.crime.Demand(p, poor), known);
            Assert.Less(sim.crime.Demand(sim.crime.Product("vertice"), poor), sim.crime.Demand(p, poor), "the dear one has fewer buyers");
            Assert.Greater(sim.crime.BustRisk(20, poor), sim.crime.BustRisk(2, poor), "a bigger sale is easier to notice");
        }

        [Test]
        public void AnOutsiderOnTheGangsStreetsAnswersForIt()
        {
            var sim = Adult();
            var s = sim.state.crime;
            s.member = false; s.rep = 50;
            string spot = Spot(sim, sim.content.crime.gangSector);
            if (spot == null) Assert.Inconclusive("no spot on the gang's streets");
            s.stock["bruma"] = 10;
            Assert.IsTrue(sim.crime.OnGangTurf(spot));
            Assert.IsTrue(sim.crime.CornerPage(spot).items.Exists(i => i.title.Contains("Estas ruas são da facção")));
            var r = sim.crime.SellStock(sim.crime.Product("bruma"), spot);
            Assert.IsTrue(r.success, r.message);
            if (sim.crime.Busy) Assert.Inconclusive("a patrol showed up on this seed");
            if (sim.crime.Stock("bruma") == 10) Assert.Inconclusive("nobody could pay on this seed");
            Assert.IsTrue(sim.crime.Hostile);
            Assert.Less(s.rep, 50);
        }

        [Test]
        public void APatrolTurnsASaleIntoAGetawayWithTheStockAtStake()
        {
            // Caught: the stock goes, and so does the seller.
            var sim = Adult();
            Member(sim, 1);
            var s = sim.state.crime;
            s.stock["faisca"] = 8;
            sim.crime.StartChase(40, "teste");
            var c = sim.crime.Chase;
            c.caseId = "trafico"; c.caseTitle = "Venda de mercadoria proibida"; c.caseSeverity = 3;
            sim.crime.ChaseGiveUp();
            Assert.IsFalse(sim.crime.Busy);
            Assert.AreEqual(0, sim.crime.Carrying, "seized");
            Assert.IsTrue(s.warrant || s.jailPending || s.serving || s.record.Count > 0);

            // Away: the stock is still in the bag, and the police has a little more to go on.
            sim = Adult(43);
            Member(sim, 1);
            s = sim.state.crime;
            s.stock["faisca"] = 8;
            sim.crime.StartChase(90, "teste");
            c = sim.crime.Chase;
            c.caseId = "trafico"; c.caseTitle = "Venda de mercadoria proibida"; c.caseSeverity = 3;
            int guard = 0;
            while (sim.crime.Chase != null && guard++ < 60) { c.lead = 95; c.damage = 0; sim.crime.ChaseVanish(); }
            Assert.IsFalse(sim.crime.Busy);
            Assert.AreEqual(8, sim.crime.Stock("faisca"));
            var k = s.cases.Find(x => x.crimeId == "trafico");
            Assert.IsNotNull(k);
            Assert.AreEqual(3, k.severity);
            Assert.Less(k.evidence, 50);
            Assert.IsFalse(s.warrant);

            // With the police looking and a big sale in a well-kept neighbourhood, it happens often.
            int busts = 0;
            for (long seed = 1; seed <= 8; seed++)
            {
                var again = Adult(60 + seed);
                Member(again, 3);
                again.Player.skills["furtividade"] = 0;
                again.state.crime.heat = 100;
                again.state.crime.stock["bruma"] = 40;
                string spot = Spot(again);
                var r = again.crime.SellStock(again.crime.Product("bruma"), spot);
                Assert.IsTrue(r.success, r.message);
                if (again.crime.Chase != null) { busts++; Assert.AreEqual("trafico", again.crime.Chase.caseId); Assert.AreEqual(40, again.crime.Stock("bruma"), "nothing was sold"); }
            }
            Assert.Greater(busts, 0);
        }

        [Test]
        public void TheBagAndTheCornersSurviveASave()
        {
            var sim = Adult();
            Member(sim, 2);
            sim.state.crime.stock["bruma"] = 12; sim.state.crime.stock["faisca"] = 3;
            sim.state.crime.turf["medio"] = 0.4f;
            string json = SaveSerializer.ToJson(sim);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(json));
            Assert.AreEqual(15, loaded.crime.Carrying);
            Assert.AreEqual(0.4f, loaded.crime.Saturation("medio"), 0.001f);
            Assert.AreEqual(json, SaveSerializer.ToJson(loaded));
            Assert.IsTrue(loaded.crime.Page().items.Exists(i => i.title == "Na mochila"));
        }
    }
}
