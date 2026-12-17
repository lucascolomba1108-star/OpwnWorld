using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// The owner sets the prices of the business, and the player's pay and rent are readjusted once a year. Every test
    /// sets the state it needs (indexes, performance, phase of the cycle) instead of waiting for luck.
    /// </summary>
    public class PricingTests
    {
        // ------------------------------------------------------------------ helpers

        static Simulation Fresh(long seed = 42)
        {
            var sim = Simulation.NewGame(TestSupport.FreshContent(), new NewGameOptions { seed = seed, firstName = "Lucas", gender = Gender.Male });
            TestSupport.LiveUntilAge(sim, 20);
            return sim;
        }

        /// <summary>A private business with at least two employees, made the player's (as the competition tests do), with money in the till.</summary>
        static BusinessState TakeOver(Simulation sim, string placeType = null)
        {
            BusinessState biz = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || type.publicFunded || !type.canBuy || type.jobs.Count == 0 || b.ownerId != "corp") continue;
                if (placeType != null && type.id != placeType) continue;
                if (sim.business.Staff(b).Count < 2) continue;
                biz = b;
                break;
            }
            Assert.IsNotNull(biz, "a business with staff to take over");
            biz.ownerId = sim.Player.id;
            Assert.IsTrue(sim.economy.Transfer(sim.state.economy.worldAccountId, biz.accountId, 20000, "Teste"));
            sim.business.PricingSeason(sim.Today);   // the list is written
            return biz;
        }

        static Simulation Clone(Simulation sim) => Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));

        /// <summary>One season of sales and settlement for every business, with the tax off so that the costs are the suppliers.</summary>
        static void Season(Simulation sim, BusinessState b, out double revenue, out double supplies)
        {
            b.weekRevenue = 0; b.weekCosts = 0; b.weekProductRevenue = 0; b.weekPricedRevenue = 0;
            long day = sim.Today;
            sim.business.CollectRevenue(day);
            sim.business.Settle(day);
            revenue = b.lastRevenue;
            supplies = b.lastCosts;
        }

        static void Inflate(Simulation sim, double factor) => sim.state.economy.priceIndex *= factor;

        static void MakeManager(Simulation sim, BusinessState b)
        {
            foreach (var e in sim.business.Staff(b))
            {
                var prof = sim.content.professions[e.job.professionId];
                for (int i = 0; i < prof.levels.Count; i++)
                    if (prof.levels[i].managerial) { e.job.level = i; Assert.IsTrue(sim.career.IsManager(e)); return; }
            }
            Assert.Fail("somebody on the staff has a managerial post to be promoted to");
        }

        static void NoManager(Simulation sim, BusinessState b)
        {
            foreach (var e in sim.business.Staff(b)) if (sim.career.IsManager(e)) e.job.level = 0;
            Assert.IsFalse(sim.business.HasManager(b));
        }

        /// <summary>A day that opens a year, at least a year after the pay and the rent were written.</summary>
        static long NextYearStart(Simulation sim) => (sim.Today / GameCalendar.DaysPerYear + 2) * GameCalendar.DaysPerYear;

        // ------------------------------------------------------------------ the content

        [Test]
        public void The_elasticities_are_known_place_types_and_luxuries_are_more_elastic_than_essentials()
        {
            var content = TestSupport.Content();
            foreach (var kv in content.pricing.elasticity) Assert.IsTrue(content.placeTypes.ContainsKey(kv.Key), kv.Key);
            Assert.Greater(content.pricing.defaultElasticity, 0f);
            foreach (var t in content.placeTypes.Values)
                if (t.canBuy && !t.publicFunded) Assert.Greater(content.pricing.For(t.id), 0f, t.id);
            // Same cost structure, different need: what one cannot do without is less elastic than what can wait.
            Assert.Less(content.pricing.For("barber"), content.pricing.For("spa"));
            Assert.Less(content.pricing.For("bakery"), content.pricing.For("restaurant") + 0.5f);
            Assert.Less(content.pricing.For("pharmacy"), content.pricing.For("jewelry"));
            Assert.Less(content.pricing.For("convenience"), content.pricing.For("electronics_store"));
        }

        [Test]
        public void A_pricing_file_with_an_unknown_place_type_does_not_load()
        {
            string root = TestSupport.ContentDir();
            string Load(string name, string pricing) => name == "pricing" ? pricing : File.ReadAllText(Path.Combine(root, name + ".json"));
            Assert.DoesNotThrow(() => ContentDatabase.Load(n => Load(n, "{\"defaultElasticity\":1.5,\"elasticity\":{\"shop\":1.2}}")));
            Assert.Throws<FormatException>(() => ContentDatabase.Load(n => Load(n, "{\"defaultElasticity\":1.5,\"elasticity\":{\"nowhere\":1.2}}")));
            Assert.Throws<FormatException>(() => ContentDatabase.Load(n => Load(n, "{\"defaultElasticity\":1.5,\"elasticity\":{\"shop\":-1}}")));
            Assert.Throws<FormatException>(() => ContentDatabase.Load(n => Load(n, "{\"defaultElasticity\":0,\"elasticity\":{}}")));
        }

        // ------------------------------------------------------------------ businesses that are not the player's

        [Test]
        public void An_npc_business_and_an_unmanaged_one_are_untouched_by_the_price_list()
        {
            var sim = Fresh();
            var other = Clone(sim);
            // Whatever is written in the list of a business nobody manages, its real price is 1 and its sales do not move.
            foreach (var b in other.state.businesses) { b.priceLevel = 1.45f; b.priceIndexAtSet = 0.3; b.autoReadjust = true; }
            foreach (var b in sim.state.businesses) Assert.AreEqual(1.0, sim.business.RealPrice(b));
            foreach (var b in other.state.businesses) Assert.AreEqual(1.0, other.business.RealPrice(b));

            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason * 3);
            TestSupport.LiveDays(other, GameCalendar.DaysPerSeason * 3);
            foreach (var b in sim.state.businesses)
            {
                var twin = other.GetBusiness(b.id);
                Assert.AreEqual(b.lastRevenue, twin.lastRevenue, 0.001, b.name);
                Assert.AreEqual(b.lastProfit, twin.lastProfit, 0.001, b.name);
                Assert.IsFalse(twin.autoReadjust, "the lists of businesses nobody manages are cleared");
            }
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(other), "the same world, byte for byte");
        }

        [Test]
        public void Selling_back_a_business_ends_its_price_list()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            sim.business.StepPrices(b, 1.10f);
            sim.business.PricingSeason(sim.Today);
            Assert.AreNotEqual(1f, b.priceLevel);
            b.ownerId = "corp";
            sim.business.PricingSeason(sim.Today);
            Assert.AreEqual(1.0, sim.business.RealPrice(b));
            Assert.AreEqual(1f, b.priceLevel);
            Assert.AreEqual(0.0, b.priceIndexAtSet);
        }

        // ------------------------------------------------------------------ the real price

        [Test]
        public void The_real_price_falls_with_inflation_until_the_owner_readjusts()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            Assert.AreEqual(1.0, sim.business.RealPrice(b), 1e-9, "written today at the street's price");
            Inflate(sim, 1.05);
            Assert.AreEqual(1.0 / 1.05, sim.business.RealPrice(b), 1e-9, "the list stays where it was written");
            Inflate(sim, 1.05);
            Assert.AreEqual(1.0 / 1.1025, sim.business.RealPrice(b), 1e-9);
            // A season goes by and the list is not rewritten.
            sim.business.PricingSeason(sim.Today);
            Assert.AreEqual(1.0 / 1.1025, sim.business.RealPrice(b), 1e-9);
            Assert.AreEqual(1f, b.priceLevel);
        }

        [Test]
        public void A_readjustment_by_inflation_brings_the_real_price_back_and_keeps_the_level()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            Assert.IsTrue(sim.business.StepPrices(b, 0.95f).success);
            float level = b.priceLevel;
            Assert.AreEqual(0.95f, level, 1e-4);
            Inflate(sim, 1.08);
            Assert.AreEqual(level / 1.08, sim.business.RealPrice(b), 1e-6);
            float quality = b.quality;
            var r = sim.business.ReadjustPrices(b);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(level, sim.business.RealPrice(b), 1e-6, "the level the owner chose is back");
            Assert.AreEqual(level, b.priceLevel, 1e-6);
            Assert.AreEqual(quality, b.quality, 1e-6, "8% is not a jump");
            Assert.IsFalse(sim.business.ReadjustPrices(b).success, "nothing to readjust twice");
        }

        [Test]
        public void The_level_moves_by_steps_inside_its_limits()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            Assert.IsTrue(sim.business.StepPrices(b, 1.05f).success);
            Assert.AreEqual(1.05f, b.priceLevel, 1e-4);
            for (int i = 0; i < 20; i++) sim.business.StepPrices(b, 0.90f);
            Assert.AreEqual(BusinessSystem.MinPriceLevel, b.priceLevel, 1e-4);
            Assert.IsFalse(sim.business.StepPrices(b, 0.90f).success, "the limit is the limit");
            for (int i = 0; i < 20; i++) sim.business.StepPrices(b, 1.10f);
            Assert.AreEqual(BusinessSystem.MaxPriceLevel, b.priceLevel, 1e-4);
            Assert.IsFalse(sim.business.StepPrices(b, 1.10f).success);
            var other = sim.state.businesses.Find(x => x.ownerId == "corp");
            Assert.IsFalse(sim.business.StepPrices(other, 1.05f).success, "only the owner sets prices");
        }

        [Test]
        public void While_matching_a_rival_the_real_price_is_the_rivals()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            sim.business.StepPrices(b, 1.10f);
            Inflate(sim, 1.06);
            Assert.AreNotEqual(1.0, sim.business.RealPrice(b));
            var rival = sim.state.businesses.Find(x => x != b && x.ownerId == "corp");
            b.rivalId = rival.id; b.warSeasons = 3; b.pressure = BusinessSystem.WarPressure; b.matching = true;
            Assert.AreEqual(1.0, sim.business.RealPrice(b), 1e-9);
            b.matching = false;
            Assert.AreNotEqual(1.0, sim.business.RealPrice(b));
        }

        // ------------------------------------------------------------------ customers and margin

        [Test]
        public void A_higher_price_loses_customers_but_widens_the_margin_and_a_lower_one_does_the_opposite()
        {
            var sim = Fresh();
            sim.content.economy.businessTaxRate = 0;   // the costs of the season are then the suppliers, and nothing else
            var b = TakeOver(sim);
            string json = SaveSerializer.ToJson(sim);
            double e = sim.business.Elasticity(b);
            Assert.Greater(e, 1.0, "customers mind the price");

            double Margin(float step, out double revenue, out double supplies)
            {
                var s = Simulation.FromState(sim.content, SaveSerializer.FromJson(json));
                s.content.economy.businessTaxRate = 0;
                var biz = s.GetBusiness(b.id);
                if (step != 1f) Assert.IsTrue(s.business.StepPrices(biz, step).success);
                Season(s, biz, out revenue, out supplies);
                return (revenue - supplies) / revenue;
            }
            double m0 = Margin(1f, out double r0, out double s0);
            double mHigh = Margin(1.10f, out double rHigh, out double sHigh);
            double mLow = Margin(0.90f, out double rLow, out double sLow);

            Assert.Less(sHigh, s0, "fewer customers, fewer supplies");
            Assert.Greater(sLow, s0, "more customers, more supplies");
            Assert.Greater(mHigh, m0, "each sale leaves more");
            Assert.Less(mLow, m0, "each sale leaves less");
            // The suppliers follow the customers: the supplies of the dearer shop are those of the customers it kept.
            double kept = sim.business.CustomerFactor(b, 1.10);
            Assert.Less(kept, 1.0);
            Assert.AreEqual(kept, sHigh / s0, 0.04, "supplies follow the customers, not the revenue");
            Assert.AreEqual(kept * 1.10, rHigh / r0, 0.04, "revenue is customers times price");
            Assert.AreEqual(sim.business.Capacity(b), sim.business.CustomerFactor(b, 0.5), 1e-9, "a cheap shop fills up and no more");
            // A renovated shop holds more people: only there does selling cheap to many begin to pay.
            int level = b.upgradeLevel;
            b.upgradeLevel = level + 2;
            Assert.AreEqual(BusinessSystem.CapacityLimit + 2 * BusinessSystem.CapacityPerUpgrade, sim.business.Capacity(b), 1e-9);
            Assert.Greater(sim.business.CustomerFactor(b, 0.5), BusinessSystem.CapacityLimit);
            b.upgradeLevel = level;
        }

        [Test]
        public void The_elasticity_is_the_one_of_the_kind_of_business()
        {
            var sim = Fresh();
            var essential = TakeOver(sim, "supermarket");
            double loses = 1.0 - sim.business.CustomerFactor(essential, 1.10);
            Assert.AreEqual(1.0 - Math.Pow(1.10, -sim.content.pricing.For("supermarket")), loses, 1e-9);
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (b.ownerId == "corp" && type != null && !type.publicFunded && type.canBuy && type.id != "supermarket")
                {
                    b.ownerId = sim.Player.id;
                    Assert.AreEqual(sim.content.pricing.For(type.id), sim.business.Elasticity(b), 1e-6, type.id);
                    b.ownerId = "corp";
                }
            }
            Assert.AreEqual(0.0, sim.business.Elasticity(sim.state.businesses.Find(x => sim.content.TypeOf(x.placeId).publicFunded)), "public services set no prices");
        }

        [Test]
        public void Not_readjusting_makes_the_business_cheaper_and_the_margin_thinner_every_season()
        {
            var sim = Fresh();
            sim.content.economy.businessTaxRate = 0;
            var b = TakeOver(sim);
            var kept = Clone(sim);
            var keptB = kept.GetBusiness(b.id);
            Season(sim, b, out double r0, out double s0);
            double margin0 = (r0 - s0) / r0;
            Inflate(kept, 1.12);
            Season(kept, keptB, out double r1, out double s1);
            // Compared with a list that was readjusted (twin), the stale one sells to more customers at a thinner margin.
            var twin = Clone(sim);
            Inflate(twin, 1.12);
            var twinB = twin.GetBusiness(b.id);
            twin.business.ReadjustPrices(twinB);
            Assert.AreEqual(1.0, twin.business.RealPrice(twinB), 1e-6);
            Assert.Less(kept.business.RealPrice(keptB), 0.9);
            Assert.Less((r1 - s1) / r1, margin0, "thinner margin");
        }

        // ------------------------------------------------------------------ the owner's jumps and the manager

        [Test]
        public void A_big_jump_costs_quality_and_is_told_and_a_small_one_does_not()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            var logs = new List<string>();
            sim.OnLog += e => logs.Add(e.text);

            // Raising a little: 5% over the street, then 5% again once the inflation ate the first one.
            b.quality = 1.0f;
            Assert.IsTrue(sim.business.StepPrices(b, 1.05f).success);
            Inflate(sim, 1.05);
            Assert.IsTrue(sim.business.ReadjustPrices(b).success);
            Assert.AreEqual(1.0f, b.quality, 1e-6, "nobody complains of small raises");
            Assert.IsFalse(logs.Exists(t => t.Contains("reclamaram")));

            // Raising 10% on top of a list the inflation had worn down: more than 10% in real terms.
            Inflate(sim, 1.06);
            var r = sim.business.StepPrices(b, 1.10f);
            Assert.IsTrue(r.success);
            Assert.Less(b.quality, 1.0f, "the customers complained");
            Assert.That(r.message, Does.Contain("reclamaram do aumento"));
            Assert.IsTrue(logs.Exists(t => t.Contains("reclamaram do aumento")), "the log tells it");
            Assert.GreaterOrEqual(b.quality, 0.6f);

            // The complaint fades: the team's work pulls the quality back, season after season.
            float low = b.quality;
            for (int i = 0; i < 12; i++) { sim.business.Settle(sim.Today); }
            Assert.Greater(b.quality, low, "for a while, not for ever");
        }

        [Test]
        public void A_readjustment_after_a_long_neglect_is_a_big_jump()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            b.quality = 1.0f;
            Inflate(sim, 1.25);   // years without touching the list
            Assert.IsTrue(sim.business.ReadjustPrices(b).success);
            Assert.Less(b.quality, 1.0f);
            // Exactly the 10% step from a list in order is not "more than 10%".
            var other = Fresh(7);
            var c = TakeOver(other);
            c.quality = 1.0f;
            Assert.IsTrue(other.business.StepPrices(c, 1.10f).success);
            Assert.AreEqual(1.0f, c.quality, 1e-6);
        }

        [Test]
        public void The_automatic_readjustment_needs_a_manager_and_keeps_the_real_price_in_place()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            NoManager(sim, b);
            var r = sim.business.SetAutoReadjust(b, true);
            Assert.IsFalse(r.success, "nobody to do it");
            Assert.IsFalse(b.autoReadjust);

            MakeManager(sim, b);
            Assert.IsTrue(sim.business.SetAutoReadjust(b, true).success);
            Assert.IsTrue(b.autoReadjust);
            Inflate(sim, 1.03);
            sim.business.PricingSeason(sim.Today);   // the start of a season
            Assert.AreEqual(1.0, sim.business.RealPrice(b), 1e-6, "rewritten by itself");
            Inflate(sim, 1.03);
            sim.business.PricingSeason(sim.Today);
            Assert.AreEqual(1.0, sim.business.RealPrice(b), 1e-6);

            // The manager leaves (or is demoted): back to doing it by hand, and the owner is told.
            var logs = new List<string>();
            sim.OnLog += e => logs.Add(e.text);
            NoManager(sim, b);
            Inflate(sim, 1.03);
            sim.business.PricingSeason(sim.Today);
            Assert.IsFalse(b.autoReadjust);
            Assert.Less(sim.business.RealPrice(b), 1.0, "the list was left alone this time");
            Assert.IsTrue(logs.Exists(t => t.Contains("reajuste automático")));
        }

        [Test]
        public void The_owners_page_has_a_prices_section_with_the_buttons_and_what_they_do()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            Inflate(sim, 1.12);
            var page = sim.business.ManagePage(b);
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Header && i.title == "Preços"));
            var row = page.items.Find(i => i.kind == UiKind.Row && i.title == "Seus preços hoje");
            Assert.IsNotNull(row);
            Assert.That(row.value, Does.Contain("abaixo da concorrência"));
            Assert.That(row.detail, Does.Contain("falta de reajuste"));
            Assert.IsNotNull(page.items.Find(i => i.kind == UiKind.Row && i.title == "Inflação desde a última tabela"));
            string[] titles = { "Reajustar pela inflação", "Aumentar 5% os preços", "Aumentar 10% os preços", "Reduzir 5% os preços", "Reduzir 10% os preços" };
            foreach (var t in titles)
            {
                var button = page.items.Find(i => i.kind == UiKind.Button && i.title == t);
                Assert.IsNotNull(button, t);
                Assert.That(button.detail, Does.Contain("clientes").Or.Contain("Limite"), t);
            }
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title.StartsWith("Reajuste automático")));
            var read = page.items.Find(i => i.kind == UiKind.Button && i.title == "Reajustar pela inflação");
            double was = sim.business.RealPrice(b);
            read.onTap();
            Assert.Greater(sim.business.RealPrice(b), was, "the button works");
        }

        [Test]
        public void The_page_says_how_the_wage_bill_rose_next_to_the_inflation_of_prices()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            for (int i = 0; i < 4; i++)
            {
                Inflate(sim, 1.01); sim.state.economy.wageIndex *= 1.012;
                sim.business.PricingSeason(sim.Today);
            }
            Assert.IsTrue(sim.business.YearOfCosts(b, out double bill, out double prices, out int seasons));
            Assert.AreEqual(4, seasons);
            Assert.AreEqual(Math.Pow(1.012, 4) - 1.0, bill, 0.003);
            Assert.AreEqual(Math.Pow(1.01, 4) - 1.0, prices, 0.001);
            var row = sim.business.ManagePage(b).items.Find(i => i.kind == UiKind.Row && i.title.StartsWith("Folha de pagamento"));
            Assert.IsNotNull(row);
            Assert.That(row.detail, Does.Contain("Inflação dos preços"));
        }

        // ------------------------------------------------------------------ the closed economy

        [Test]
        public void Total_money_is_conserved_over_several_seasons_with_each_policy()
        {
            string[] policies = { "never", "yearly", "automatic", "above", "below" };
            foreach (var policy in policies)
            {
                var sim = Fresh();
                var b = TakeOver(sim);
                if (policy == "automatic") { MakeManager(sim, b); Assert.IsTrue(sim.business.SetAutoReadjust(b, true).success, policy); }
                if (policy == "above") sim.business.StepPrices(b, 1.10f);
                if (policy == "below") sim.business.StepPrices(b, 0.90f);
                double total = sim.economy.TotalMoney();
                for (int season = 0; season < 8; season++)
                {
                    TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason);
                    if (policy == "yearly" && season % 4 == 3) sim.business.ReadjustPrices(b);
                    if (policy == "automatic" && !b.autoReadjust) MakeManager(sim, b);
                }
                Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, policy);
            }
        }

        [Test]
        public void The_price_list_applies_to_the_shop_and_not_twice_to_the_products_of_a_factory()
        {
            var sim = Fresh();
            var factory = sim.BusinessAt("fabrica_alimentos");
            Assert.IsNotNull(factory);
            factory.ownerId = sim.Player.id;
            sim.economy.Transfer(sim.state.economy.worldAccountId, factory.accountId, 60000, "Teste");
            sim.business.PricingSeason(sim.Today);
            var twin = Clone(sim);
            var t = twin.GetBusiness(factory.id);
            Assert.IsTrue(twin.business.StepPrices(t, 1.10f).success);
            Assert.IsTrue(twin.business.IsFactory(t));
            factory.weekRevenue = 0; factory.weekProductRevenue = 0; t.weekRevenue = 0; t.weekProductRevenue = 0;
            sim.business.CollectRevenue(sim.Today);
            twin.business.CollectRevenue(twin.Today);
            Assert.Greater(factory.weekProductRevenue, 0);
            Assert.AreEqual(factory.weekProductRevenue, t.weekProductRevenue, 0.01, "the products have a price level of their own");
            Assert.AreNotEqual(factory.weekRevenue - factory.weekProductRevenue, t.weekRevenue - t.weekProductRevenue, "the rest of the revenue follows the list");
        }

        // ------------------------------------------------------------------ the player's pay

        [Test]
        public void The_players_pay_stays_nominal_within_the_year_and_npc_pay_follows_the_index()
        {
            var sim = WorkLifeTests.Employed("caixa", out _);
            var p = sim.Player;
            var eco = sim.state.economy;
            Assert.AreEqual(eco.wageIndex, p.job.payIndex, 1e-9, "a new job writes the pay at today's index");
            Assert.IsTrue(sim.career.PayIsNominal(p));
            double pay = sim.career.WeeklyGross(p);
            var colleague = sim.business.Staff(sim.GetBusiness(p.job.businessId))[0];
            double theirs = sim.career.WeeklyGross(colleague);
            Assert.AreEqual(0.0, colleague.job.payIndex, "nobody else has a nominal pay");

            eco.wageIndex *= 1.10;
            Assert.AreEqual(pay, sim.career.WeeklyGross(p), 0.001, "frozen at the index of the day it was written");
            Assert.AreEqual(Math.Round(theirs * 1.10), sim.career.WeeklyGross(colleague), theirs * 0.002 + 1, "the others' pay follows the wage index");

            // Seasons that are not the first of the year do not readjust anything.
            long second = (sim.Today / GameCalendar.DaysPerYear + 1) * GameCalendar.DaysPerYear + GameCalendar.DaysPerSeason;
            sim.economy.Readjust(second);
            Assert.AreEqual(pay, sim.career.WeeklyGross(p), 0.001);
        }

        [Test]
        public void The_players_pay_is_readjusted_at_the_first_season_of_the_year_and_the_player_is_told()
        {
            var sim = WorkLifeTests.Employed("caixa", out _);
            var p = sim.Player;
            var eco = sim.state.economy;
            double pay = sim.career.WeeklyGross(p);
            eco.wageIndex *= 1.06; eco.priceIndex *= 1.048; eco.phase = 1;
            p.job.performance = 60;
            var logs = new List<string>();
            sim.OnLog += e => logs.Add(e.text);
            long day = NextYearStart(sim);
            Assert.AreEqual(1, GameCalendar.SeasonOf(day));
            sim.economy.Readjust(day);
            double after = sim.career.WeeklyGross(p);
            Assert.AreEqual(pay * 1.06, after, pay * 0.01, "an ordinary year, an ordinary performance: the wage index");
            string log = logs.Find(t => t.StartsWith("Reajuste anual"));
            Assert.IsNotNull(log, "the log tells it");
            Assert.That(log, Does.Contain("seu salário subiu 6,0%").And.Contain("A inflação do período foi de 4,8%"));
            Assert.IsTrue(sim.state.phone.extras.notices.Exists(n => n.title == "Reajuste anual do salário" && n.text.Contains("4,8%")), "and a notice on the phone");
            // It does not happen twice in the same season.
            sim.economy.Readjust(day);
            Assert.AreEqual(after, sim.career.WeeklyGross(p), 0.001);
        }

        [Test]
        public void A_good_year_with_good_work_gives_more_than_inflation_and_a_recession_less()
        {
            double Adjustment(int phase, float performance)
            {
                var sim = WorkLifeTests.Employed("caixa", out _);
                var p = sim.Player;
                var eco = sim.state.economy;
                double pay = sim.career.WeeklyGross(p);
                eco.wageIndex *= 1.08; eco.priceIndex *= 1.07; eco.phase = phase;
                p.job.performance = performance;
                sim.career.ReadjustPay(NextYearStart(sim));
                return sim.career.WeeklyGross(p) / pay - 1.0;
            }
            double good = Adjustment(0, 95), normal = Adjustment(1, 60), poor = Adjustment(2, 25), recessionOnly = Adjustment(2, 60), starOnly = Adjustment(1, 95);
            Assert.Greater(good, 0.08 + 0.01, "more than the wage index");
            Assert.AreEqual(0.08, normal, 0.005);
            Assert.Less(poor, 0.08 - 0.02, "less than the wage index");
            Assert.Less(recessionOnly, normal, "the cycle alone is enough");
            Assert.Greater(starOnly, normal, "so is the work");
            Assert.Greater(good, starOnly);
            Assert.Less(poor, recessionOnly);
        }

        [Test]
        public void The_players_nominal_pay_is_never_cut()
        {
            var sim = WorkLifeTests.Employed("caixa", out _);
            var p = sim.Player;
            double pay = sim.career.WeeklyGross(p);
            sim.state.economy.phase = 2;
            p.job.performance = 5;
            sim.career.ReadjustPay(NextYearStart(sim));   // the wage index did not move
            Assert.AreEqual(pay, sim.career.WeeklyGross(p), 0.001);
        }

        [Test]
        public void A_negotiated_raise_and_a_new_job_write_the_pay_at_todays_index()
        {
            var sim = WorkLifeTests.Employed("caixa", out _);
            var p = sim.Player;
            var eco = sim.state.economy;
            eco.wageIndex *= 1.15;   // the year went on and the pay did not follow
            Assert.AreNotEqual(eco.wageIndex, p.job.payIndex);
            p.job.performance = 95;
            var r = sim.work.Negotiate("merit", 0f);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(eco.wageIndex, p.job.payIndex, 1e-9, "a negotiated raise writes the pay at today's index");
            double pay = sim.career.WeeklyGross(p);
            Assert.AreEqual(Math.Round(sim.career.Level(p).salary * p.job.raise * eco.wageIndex), pay, 1.0);
            eco.wageIndex *= 1.05;
            Assert.AreEqual(pay, sim.career.WeeklyGross(p), 0.001, "and then it stays");

            // A new job.
            var biz = sim.GetBusiness(p.job.businessId);
            sim.career.Hire(p, biz, sim.content.professions["caixa"], 0, false, false);
            Assert.AreEqual(eco.wageIndex, p.job.payIndex, 1e-9);
        }

        [Test]
        public void A_promotion_writes_the_pay_at_todays_index()
        {
            var sim = WorkLifeTests.Employed("caixa", out _);
            var p = sim.Player;
            var eco = sim.state.economy;
            var prof = sim.content.professions["caixa"];
            eco.wageIndex *= 1.12;
            Assert.Less(p.job.payIndex, eco.wageIndex);
            var promote = typeof(CareerSystem).GetMethod("TryPromote", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Assert.IsNotNull(promote);
            int level = p.job.level;
            for (int i = 0; i < 400 && p.job.level == level; i++)
            {
                p.experience[prof.id] = 1000;
                p.AddSkill(prof.mainSkill, 100);
                p.job.performance = 100;
                p.job.monthsInLevel = 100;
                promote.Invoke(sim.career, new object[] { p, prof, sim.GetBusiness(p.job.businessId), true });
            }
            Assert.Greater(p.job.level, level, "promoted");
            Assert.AreEqual(eco.wageIndex, p.job.payIndex, 1e-9, "the promotion wrote the pay at today's index");
            double pay = sim.career.WeeklyGross(p);
            eco.wageIndex *= 1.04;
            Assert.AreEqual(pay, sim.career.WeeklyGross(p), 0.001);
        }

        [Test]
        public void An_old_pay_that_was_never_written_follows_the_index_as_before_and_is_written_at_the_first_season()
        {
            var sim = WorkLifeTests.Employed("caixa", out _);
            var p = sim.Player;
            var eco = sim.state.economy;
            p.job.payIndex = 0; p.job.payBase = 0; p.job.payRef = 0; p.job.payPrices = 0;   // a save from before the nominal pay
            double pay = sim.career.WeeklyGross(p);
            eco.wageIndex *= 1.2;
            Assert.AreEqual(Math.Round(pay * 1.2), sim.career.WeeklyGross(p), pay * 0.01 + 1, "as before");
            var logs = new List<string>();
            sim.OnLog += e => logs.Add(e.text);
            sim.career.ReadjustPay(NextYearStart(sim));
            Assert.AreEqual(eco.wageIndex, p.job.payIndex, 1e-9, "from then on it is nominal");
            Assert.IsFalse(logs.Exists(t => t.StartsWith("Reajuste anual")), "and nothing was given or taken");
        }

        [Test]
        public void The_pay_the_owner_gives_the_staff_keeps_following_the_wage_index()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            var staff = sim.business.Staff(b)[0];
            double pay = sim.career.WeeklyGross(staff);
            sim.state.economy.wageIndex *= 1.10;
            Assert.AreEqual(pay * 1.10, sim.career.WeeklyGross(staff), pay * 0.01 + 1);
            sim.career.ReadjustPay(NextYearStart(sim));
            Assert.AreEqual(0.0, staff.job.payIndex);
        }

        // ------------------------------------------------------------------ the rent

        static HouseholdState Rent(Simulation sim)
        {
            PlaceDef place = null;
            foreach (var pl in sim.content.placeList) if (pl.rentable && sim.housing.IsVacant(pl) && sim.housing.CanRent(pl, out _)) { place = pl; break; }
            if (place == null) foreach (var pl in sim.content.placeList) if (pl.rentable && sim.housing.IsVacant(pl)) { place = pl; break; }
            Assert.IsNotNull(place, "a place to rent");
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 20000, "Teste");
            Assert.IsTrue(sim.housing.Rent(place).success);
            var h = sim.HouseholdOf(sim.Player);
            Assert.AreEqual(sim.Player.accountId, h.accountId);
            return h;
        }

        [Test]
        public void The_rent_of_the_players_home_stays_nominal_within_the_year_and_is_readjusted_on_the_anniversary()
        {
            var sim = Fresh();
            var h = Rent(sim);
            var eco = sim.state.economy;
            Assert.AreEqual(eco.priceIndex, h.rentIndex, 1e-9, "a new contract is written at today's index");
            double rent = sim.economy.RentOf(h);
            Assert.AreEqual(sim.economy.Price(h.rent), rent, 0.01);

            Inflate(sim, 1.048);
            Assert.AreEqual(rent, sim.economy.RentOf(h), 0.001, "nominal within the year");
            Assert.AreEqual(sim.economy.Price(h.rent), sim.economy.RentOf(h) * 1.048, sim.economy.RentOf(h) * 0.02, "while the price index went on");
            sim.economy.Readjust((sim.Today / GameCalendar.DaysPerYear + 1) * GameCalendar.DaysPerYear + GameCalendar.DaysPerSeason);
            Assert.AreEqual(rent, sim.economy.RentOf(h), 0.001, "not the first season of the year");

            var logs = new List<string>();
            sim.OnLog += e => logs.Add(e.text);
            sim.economy.Readjust(NextYearStart(sim));
            Assert.AreEqual(Math.Round(rent * 1.048), sim.economy.RentOf(h), rent * 0.01 + 1, "readjusted by the inflation of the year");
            string log = logs.Find(t => t.StartsWith("Reajuste anual do aluguel"));
            Assert.IsNotNull(log);
            Assert.That(log, Does.Contain("4,8%"));
            Assert.IsTrue(sim.state.phone.extras.notices.Exists(n => n.title == "Reajuste anual do aluguel"));
        }

        [Test]
        public void The_rent_bill_the_player_pays_is_the_nominal_one_and_the_money_is_conserved()
        {
            var sim = Fresh();
            var h = Rent(sim);
            Inflate(sim, 1.10);
            double nominal = sim.economy.RentOf(h);
            var acc = sim.GetAccount(h.accountId);
            sim.economy.Transfer(sim.state.economy.worldAccountId, acc.id, 5000, "Teste");
            double total = sim.economy.TotalMoney();
            sim.economy.HouseholdBills(sim.Today);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            var paid = acc.statement.FindLast(t => t.memo == "Aluguel");
            Assert.IsNotNull(paid);
            Assert.AreEqual(-nominal, paid.amount, 0.01, "the landlord got the contract's rent, not the price index's");
            Assert.Less(nominal, sim.economy.Price(h.rent));
        }

        [Test]
        public void Moving_writes_a_new_contract_at_todays_index_and_npc_rent_is_unchanged()
        {
            var sim = Fresh();
            var h = Rent(sim);
            Inflate(sim, 1.2);
            Assert.Less(h.rentIndex, sim.state.economy.priceIndex);
            PlaceDef other = null;
            foreach (var pl in sim.content.placeList) if (pl.rentable && pl.id != h.homePlaceId && sim.housing.IsVacant(pl)) { other = pl; break; }
            Assert.IsNotNull(other);
            sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 20000, "Teste");
            Assert.IsTrue(sim.housing.Rent(other).success);
            var now = sim.HouseholdOf(sim.Player);
            Assert.AreEqual(sim.state.economy.priceIndex, now.rentIndex, 1e-9);
            Assert.AreEqual(sim.economy.Price(other.rent), sim.economy.RentOf(now), 0.01);

            sim.economy.Readjust(NextYearStart(sim));
            foreach (var hh in sim.state.households)
            {
                if (hh == now || hh.rent <= 0) continue;
                Assert.AreEqual(0.0, hh.rentIndex, "nobody else has a nominal rent");
                Assert.AreEqual(sim.economy.Price(hh.rent), sim.economy.RentOf(hh), 0.0001);
            }
        }

        // ------------------------------------------------------------------ saves

        [Test]
        public void A_save_in_the_middle_of_it_all_comes_back_the_same()
        {
            var sim = Fresh();
            var b = TakeOver(sim);
            MakeManager(sim, b);
            sim.business.SetAutoReadjust(b, true);
            sim.business.StepPrices(b, 1.05f);
            Rent(sim);
            TestSupport.LiveDays(sim, 10);
            Assert.AreEqual(b.priceLevel, sim.GetBusiness(b.id).priceLevel);
            var again = Clone(sim);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(again), "a round trip is lossless");
            Assert.AreEqual(b.autoReadjust, again.GetBusiness(b.id).autoReadjust);
            Assert.AreEqual(b.pricePast.Count, again.GetBusiness(b.id).pricePast.Count);
            TestSupport.LiveDays(sim, 30);
            TestSupport.LiveDays(again, 30);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(again), "and goes on the same");
        }

        [Test]
        public void An_old_save_loads_and_lives_thirty_days_with_the_pay_and_the_rent_as_before()
        {
            string json = LongRunTests.OldSave();
            Assume.That(json != null, "the 0.7 save fixture is beside the test project");
            var sim = Simulation.FromState(TestSupport.FreshContent(), SaveSerializer.FromJson(json));
            var p = sim.Player;
            Assert.IsNotNull(p.job);
            Assert.AreEqual(0.0, p.job.payIndex, "an old pay is not written yet");
            double pay = sim.career.WeeklyGross(p);
            Assert.AreEqual(Math.Round(sim.state.economy.wageIndex * sim.career.Level(p).salary * p.job.raise * sim.career.PayFactor(p) * (sim.GetBusiness(p.job.businessId) != null ? sim.GetBusiness(p.job.businessId).wageFactor : 1f)), pay, 1.0, "it follows the index, as it did");
            foreach (var b in sim.state.businesses)
            {
                Assert.AreEqual(1f, b.priceLevel);
                Assert.AreEqual(1.0, sim.business.RealPrice(b));
            }
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, 30);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            Assert.IsTrue(sim.state.meta.gameOver || sim.Player.alive);
        }
    }
}
