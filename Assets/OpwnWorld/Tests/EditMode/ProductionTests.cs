using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Factories: the catalogue they start with, the week's production and sales, and what an owner can do with a product.</summary>
    public class ProductionTests
    {
        static List<BusinessState> Factories(Simulation sim)
        {
            var list = new List<BusinessState>();
            foreach (var b in sim.state.businesses) if (sim.business.IsFactory(b)) list.Add(b);
            return list;
        }

        static void Fund(Simulation sim, string accountId, double amount)
        {
            Assert.IsTrue(sim.economy.Transfer(sim.state.economy.worldAccountId, accountId, amount, "Teste"));
        }

        /// <summary>An adult player who owns the food factory, with money in its till.</summary>
        static Simulation Owner(out BusinessState factory, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 20);
            factory = sim.BusinessAt("fabrica_alimentos");
            Assert.IsNotNull(factory, "the food factory is a business");
            Fund(sim, sim.Player.accountId, sim.business.Valuation(factory) + 3000);
            Assert.IsTrue(sim.business.Buy(factory), "the factory can be bought");
            Fund(sim, factory.accountId, 60000);
            return sim;
        }

        [Test]
        public void Every_factory_starts_with_products_already_on_sale()
        {
            var sim = TestSupport.NewGame();
            var factories = Factories(sim);
            Assert.GreaterOrEqual(factories.Count, 5, "the five named factories are in the city");
            foreach (var f in factories)
            {
                Assert.IsNotNull(sim.business.LineOf(f), f.id + " has a line of products");
                Assert.IsNotEmpty(f.products, f.id + " has a catalogue");
                foreach (var p in f.products)
                {
                    Assert.IsTrue(sim.business.Launched(p), p.name + " is on sale from day one");
                    Assert.Greater(sim.business.UnitPrice(p), sim.business.UnitCost(p), p.name + " sells above the cost of its materials");
                    StringAssert.Contains(sim.business.BrandOf(f), p.name);
                }
            }
            Assert.IsEmpty(sim.BusinessAt("armazem").products, "only factories make products");
        }

        [Test]
        public void A_week_of_production_sells_units_pays_for_materials_and_creates_no_money()
        {
            var sim = TestSupport.NewGame(7);
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, 15);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.05, "sales and materials only move money around");
            int selling = 0;
            foreach (var f in Factories(sim))
            {
                double hours = 0;
                foreach (var p in f.products)
                {
                    hours += p.lastUnits * sim.business.UnitWork(p);
                    if (p.totalUnits <= 0) continue;
                    selling++;
                    Assert.Greater(p.totalRevenue, 0);
                }
                Assert.LessOrEqual(hours, sim.business.LineHours(f) * 1.08 + 1, f.id + " cannot make more than its line has hours for");
            }
            Assert.Greater(selling, 0, "some factory sold something in two weeks");
        }

        [Test]
        public void A_dearer_product_sells_fewer_units_and_a_better_one_sells_more()
        {
            var sim = Owner(out var f);
            var p = f.products[0];
            long day = sim.Today;
            Assert.IsTrue(sim.business.SetPrice(f, p, 0).success);
            double cheapUnits = sim.business.Demand(f, p, day), cheapPrice = sim.business.UnitPrice(p);
            Assert.IsTrue(sim.business.SetPrice(f, p, 4).success);
            Assert.Less(sim.business.Demand(f, p, day), cheapUnits, "a higher price cuts demand");
            Assert.Greater(sim.business.UnitPrice(p), cheapPrice);
            sim.business.SetPrice(f, p, 2);
            double before = sim.business.Demand(f, p, day);
            double cash = sim.GetAccount(f.accountId).balance, cost = sim.business.ImproveCost(p), total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.business.Improve(f, p).success);
            Assert.AreEqual(cash - cost, sim.GetAccount(f.accountId).balance, 0.01, "the redesign is paid from the till");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Greater(sim.business.Demand(f, p, day), before, "a redesigned product sells more");
        }

        [Test]
        public void The_owner_develops_a_product_that_reaches_the_market_days_later()
        {
            var sim = Owner(out var f);
            var line = sim.business.LineOf(f);
            ProductKindDef kind = null;
            foreach (var k in line.kinds)
            {
                bool made = false;
                foreach (var p in f.products) if (p.kind == k.id) made = true;
                if (!made) { kind = k; break; }
            }
            Assert.IsNotNull(kind, "the line has a kind the factory does not make yet");
            var std = sim.content.ProductStandard("popular");
            double cash = sim.GetAccount(f.accountId).balance, cost = sim.business.DevelopCost(kind, std), total = sim.economy.TotalMoney();
            int had = f.products.Count;
            Assert.IsTrue(sim.business.Develop(f, kind, std).success);
            Assert.AreEqual(had + 1, f.products.Count);
            Assert.AreEqual(cash - cost, sim.GetAccount(f.accountId).balance, 0.01, "development is paid from the till");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            var fresh = f.products[f.products.Count - 1];
            Assert.IsFalse(sim.business.Launched(fresh), "it is still being developed");
            Assert.IsFalse(sim.business.CanDevelop(f, kind, std, out _), "the same product is not developed twice");
            TestSupport.LiveDays(sim, sim.content.products.developDays + 15);
            Assert.IsTrue(sim.business.Launched(fresh));
            Assert.Greater(fresh.totalUnits, 0, "the new product sold once it was launched");
            Assert.IsTrue(sim.business.Discontinue(f, fresh).success);
            Assert.IsFalse(fresh.active);
            Assert.IsFalse(sim.business.Launched(fresh));
        }

        [Test]
        public void The_catalogue_is_limited_and_the_premium_grade_needs_a_renovated_factory()
        {
            var sim = Owner(out var f);
            var line = sim.business.LineOf(f);
            var premium = sim.content.ProductStandard("premium");
            f.upgradeLevel = 0;
            Assert.IsFalse(sim.business.CanDevelop(f, line.kinds[0], premium, out string why), "premium needs a renovation first");
            Assert.IsNotEmpty(why);
            Fund(sim, f.accountId, 2000000);
            var std = sim.content.ProductStandard("popular");
            int max = sim.content.products.maxProducts;
            foreach (var k in line.kinds)
            {
                if (sim.business.ActiveProducts(f).Count >= max) break;
                sim.business.Develop(f, k, std);
            }
            Assert.AreEqual(max, sim.business.ActiveProducts(f).Count, "the catalogue fills up");
            ProductKindDef extra = null;
            foreach (var k in line.kinds)
            {
                bool made = false;
                foreach (var p in f.products) if (p.active && p.kind == k.id && p.standard == std.id) made = true;
                if (!made) { extra = k; break; }
            }
            if (extra != null) Assert.IsFalse(sim.business.CanDevelop(f, extra, std, out _), "a full catalogue takes no more products");
        }

        [Test]
        public void Products_survive_saving_and_loading()
        {
            var sim = Owner(out var f);
            sim.business.SetPrice(f, f.products[0], 3);
            TestSupport.LiveDays(sim, 8);
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var g = loaded.BusinessAt("fabrica_alimentos");
            Assert.AreEqual(f.products.Count, g.products.Count);
            for (int i = 0; i < f.products.Count; i++)
            {
                Assert.AreEqual(f.products[i].name, g.products[i].name);
                Assert.AreEqual(f.products[i].priceLevel, g.products[i].priceLevel);
                Assert.AreEqual(f.products[i].totalUnits, g.products[i].totalUnits, 0.001);
                Assert.AreEqual(f.products[i].launchDay, g.products[i].launchDay);
            }
            Assert.AreEqual(sim.business.UnitPrice(f.products[0]), loaded.business.UnitPrice(g.products[0]), 0.001);
        }
    }
}
