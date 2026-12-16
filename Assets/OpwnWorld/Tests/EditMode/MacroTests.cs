using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Other countries, the exchange rate, the central bank, families of prices, world news in chains and the stock market.</summary>
    [TestFixture]
    public class MacroTests
    {
        static Simulation Adult(long seed = 42, double money = 20000)
        {
            var sim = TestSupport.NewGame(seed);
            var p = sim.Player;
            p.birthDay = sim.Today - 25L * GameCalendar.DaysPerYear;
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, money, "Teste");
            sim.macro.DayStart(sim.Today);   // founded, as on the first morning
            return sim;
        }

        static Simulation Clone(Simulation sim) => Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));

        /// <summary>Only the mornings of this system: currencies, prices, news and the market, with nothing else of the world moving.</summary>
        static void Mornings(Simulation sim, int days, bool news = false)
        {
            float chance = sim.content.macro.dailyEventChance;
            if (!news) sim.content.macro.dailyEventChance = 0;
            try { for (int i = 1; i <= days; i++) sim.macro.DayStart(sim.Today + i); }
            finally { sim.content.macro.dailyEventChance = chance; }
        }

        [Test]
        public void TheContentIsCompleteAndEveryHeadlineCanHappen()
        {
            var db = TestSupport.Content();
            Assert.GreaterOrEqual(db.macro.countries.Count, 5);
            Assert.GreaterOrEqual(db.macro.companies.Count, 10);
            Assert.GreaterOrEqual(db.worldEvents.events.Count, 30);
            Assert.AreEqual("", MacroSystem.Validate(db.macro, db.worldEvents, t => db.placeTypes.ContainsKey(t)));
            float weights = 0;
            foreach (var c in db.macro.countries) weights += c.weight;
            Assert.AreEqual(1f, weights, 0.01f, "the shares of the trade add up");

            // A headline either comes up by itself or is set off by another one.
            var reachable = new HashSet<string>();
            foreach (var e in db.worldEvents.events) foreach (var next in e.chain) reachable.Add(next.id);
            int chains = 0;
            foreach (var e in db.worldEvents.events)
            {
                Assert.IsTrue(e.weight > 0 || reachable.Contains(e.id), e.id + " can never happen");
                Assert.Greater(e.effects.Count, 0, e.id + " changes nothing");
                if (e.chain.Count > 0) chains++;
            }
            Assert.GreaterOrEqual(chains, 10, "news set off other news");
            // Every sector with a listed company can be moved by the news, and every family of prices too.
            string all = "";
            foreach (var e in db.worldEvents.events) foreach (var x in e.effects) all += x.key + " ";
            foreach (var g in db.macro.groups) StringAssert.Contains("group:" + g.id, all);
            foreach (var c in db.macro.commodities) StringAssert.Contains("commodity:" + c.id, all);
        }

        [Test]
        public void TheWorldStartsFromWhereTheEconomyIsAndOldSavesGetItToo()
        {
            var sim = Adult();
            var m = sim.state.macro;
            Assert.IsTrue(m.founded);
            Assert.AreEqual(sim.content.macro.countries.Count, m.countries.Count);
            Assert.AreEqual(sim.content.macro.companies.Count, m.stocks.Count);
            foreach (var c in sim.content.macro.countries) Assert.AreEqual(c.fx, sim.macro.Fx(c.id), c.fx * 0.1, "the first morning moves it only a little");
            Assert.AreEqual(1.0, m.fxIndex, 0.1);
            Assert.AreEqual(sim.content.macro.indexBase, m.index, sim.content.macro.indexBase * 0.1);
            foreach (var g in sim.content.macro.groups) Assert.AreEqual(1f, sim.macro.Group(g.id), 0.1f);

            // A save from before all this: founded on its first morning, at the prices it has by then.
            var old = Simulation.FromState(TestSupport.FreshContent(), SaveSerializer.FromJson(LongRunTests.OldSave()));
            Assert.IsFalse(old.state.macro.founded);
            TestSupport.LiveDays(old, 9);
            Assert.IsTrue(old.state.macro.founded);
            Assert.AreEqual(old.content.macro.companies.Count, old.state.macro.stocks.Count);
            var first = old.content.macro.companies[0];
            Assert.Greater(old.macro.Stock(first.id).price, first.price, "priced at today's cost of living, not at the first year's");
            Assert.Greater(old.state.macro.meetings, 0, "the committee has met");
        }

        [Test]
        public void TheWorldDoesNotDependOnWhatThePlayerDoes()
        {
            var idle = Adult(11);
            var busy = Adult(11);
            for (int d = 0; d < 40; d++)
            {
                TestSupport.LiveDays(idle, 1);
                TestSupport.LiveDays(busy, 1);
                if (d % 5 == 0) busy.macro.Buy(busy.content.macro.companies[d % 3].id, 3);
                if (d % 7 == 3) busy.macro.BuyFor(MacroSystem.CurrencyPrefix + "valdoria", 200);
            }
            Assert.AreEqual(idle.state.macro.fxIndex, busy.state.macro.fxIndex, 1e-9);
            Assert.AreEqual(idle.state.macro.index, busy.state.macro.index, 1e-9);
            Assert.AreEqual(idle.state.economy.interestRate, busy.state.economy.interestRate, 1e-9);
            Assert.AreEqual(idle.state.macro.lastFired.Count, busy.state.macro.lastFired.Count);
            Assert.Greater(busy.state.macro.holdings.Count, 0);
        }

        [Test]
        public void TheCentralBankMovesTheRateBySmallStepsAndSaysWhy()
        {
            var sim = Adult();
            var e = sim.state.economy;
            var cfg = sim.content.macro;
            e.phase = 1; e.inflation = 0.11f; e.interestRate = 0.08f;
            int news = sim.state.phone.news.Count;
            float mortgage = sim.bank.MortgageRate();
            sim.macro.Meeting(sim.Today);
            Assert.AreEqual(0.08f + cfg.maxStep, e.interestRate, 1e-4, "prices far above the goal: the biggest step up");
            Assert.Greater(sim.bank.MortgageRate(), mortgage, "loans follow at once");
            Assert.AreEqual(news + 1, sim.state.phone.news.Count);
            StringAssert.Contains("sobe os juros", sim.state.phone.news[sim.state.phone.news.Count - 1].title);
            StringAssert.Contains("inflação", sim.state.phone.news[sim.state.phone.news.Count - 1].body.ToLowerInvariant());
            Assert.Less(sim.macro.Level("sentiment"), 0, "dearer money takes air out of the market");
            Assert.AreEqual(sim.Today + cfg.meetingEveryDays, sim.state.macro.nextMeetingDay);

            e.phase = 2; e.inflation = 0.02f; e.interestRate = 0.12f;
            sim.macro.Meeting(sim.Today);
            Assert.AreEqual(0.12f - cfg.maxStep, e.interestRate, 1e-4);
            StringAssert.Contains("corta os juros", sim.state.phone.news[sim.state.phone.news.Count - 1].title);

            // Close to where it wants to be: it stays, and says so. Always in quarter points.
            e.phase = 1; e.inflation = cfg.goal; e.interestRate = cfg.goal + cfg.neutralReal;
            sim.state.macro.shocks.Clear(); sim.state.macro.fxSeasonAgo = sim.state.macro.fxIndex;
            sim.macro.DayStart(sim.Today);
            sim.macro.Meeting(sim.Today);
            Assert.AreEqual(cfg.goal + cfg.neutralReal, e.interestRate, 1e-4);
            StringAssert.Contains("mantém", sim.state.phone.news[sim.state.phone.news.Count - 1].title);
            Assert.AreEqual(0, Math.Round(e.interestRate / 0.0025f) * 0.0025f - e.interestRate, 1e-4);

            // A committee has inertia: nothing for a small gap, and no turning back over a small change in the numbers.
            Assert.AreEqual(0f, MacroSystem.Step(0.004f, 0f, 0.01f));
            Assert.AreEqual(0.0025f, MacroSystem.Step(0.006f, 0f, 0.01f), 1e-6);
            Assert.AreEqual(0f, MacroSystem.Step(-0.01f, 0.005f, 0.01f), "it raised last time: a small gap the other way is not enough");
            Assert.Less(MacroSystem.Step(-0.02f, 0.005f, 0.01f), 0f, "a wide one is");
            Assert.AreEqual(0.01f, MacroSystem.Step(0.08f, 0.005f, 0.01f), 1e-6);

            e.interestRate = 0.021f; e.inflation = 0.0f; e.phase = 2;
            sim.macro.Meeting(sim.Today);
            Assert.GreaterOrEqual(e.interestRate, cfg.rateFloor - 1e-4f, "never under the floor");
        }

        [Test]
        public void DearMoneyCoolsPricesAndGrowthAndCheapMoneyHeatsThem()
        {
            var sim = Adult();
            var e = sim.state.economy;
            sim.state.macro.shocks.Clear();
            sim.macro.DayStart(sim.Today);
            e.inflation = 0.045f; e.interestRate = 0.16f;
            float tightG = sim.macro.GrowthPush, tightI = sim.macro.InflationPush;
            e.interestRate = 0.05f;
            float looseG = sim.macro.GrowthPush, looseI = sim.macro.InflationPush;
            Assert.Less(tightG, looseG);
            Assert.Less(tightI, looseI);
            Assert.Less(tightG, 0);
            Assert.Greater(looseI, 0);
        }

        [Test]
        public void TheExchangeRateAnswersToInterestAndToFear()
        {
            var calm = Adult();
            calm.state.macro.nextMeetingDay = long.MaxValue;
            var high = Clone(calm);
            var afraid = Clone(calm);
            high.state.economy.interestRate += 0.10f;
            afraid.macro.Fire(afraid.macro.WorldEvent("moeda_sob_ataque"), "", afraid.Today);
            Mornings(calm, 28); Mornings(high, 28); Mornings(afraid, 28);
            Assert.Less(high.state.macro.fxIndex, calm.state.macro.fxIndex, "money runs to where it earns more: foreign currencies get cheaper");
            Assert.Greater(afraid.state.macro.fxIndex, calm.state.macro.fxIndex, "a currency under attack loses value");
            Assert.Greater(afraid.macro.Competitiveness, calm.macro.Competitiveness);
            foreach (var c in calm.state.macro.countries) Assert.Greater(c.fx, 0);

            // A country in trouble: its own currency falls against all the others.
            var crisis = Clone(calm);
            crisis.macro.Fire(crisis.macro.WorldEvent("calote_zantara"), "zantara", crisis.Today);
            Mornings(crisis, 28);
            Assert.Less(crisis.macro.Fx("zantara"), calm.macro.Fx("zantara"));
            Assert.AreEqual(calm.macro.Fx("valdoria"), crisis.macro.Fx("valdoria"), calm.macro.Fx("valdoria") * 0.05);
        }

        [Test]
        public void NewsReachThePumpThePantryAndTheShopWindow()
        {
            var calm = Adult();
            calm.state.macro.nextMeetingDay = long.MaxValue;
            var oil = Clone(calm);
            oil.macro.Fire(oil.macro.WorldEvent("petroleo_dispara"), "meridia", oil.Today);
            oil.macro.Fire(oil.macro.WorldEvent("combustivel_sobe"), "", oil.Today);
            var food = Clone(calm);
            food.macro.Fire(food.macro.WorldEvent("alimentos_sobem"), "", food.Today);
            var imports = Clone(calm);
            imports.macro.Fire(imports.macro.WorldEvent("moeda_sob_ataque"), "", imports.Today);
            imports.macro.Fire(imports.macro.WorldEvent("importados_sobem"), "", imports.Today);
            Mornings(calm, 14); Mornings(oil, 14); Mornings(food, 14); Mornings(imports, 14);

            Assert.Greater(oil.macro.Group("fuel"), calm.macro.Group("fuel") + 0.1f);
            Assert.Greater(oil.macro.Group("energy"), calm.macro.Group("energy"));
            var car = oil.content.vehicles["used_car"];
            Assert.Greater(oil.vehicles.FuelCost(car), calm.vehicles.FuelCost(car), "a fill-up costs more");
            Assert.Greater(oil.macro.InflationPush, calm.macro.InflationPush, "and it reaches the general index");

            Assert.Greater(food.macro.Group("food"), calm.macro.Group("food") + 0.02f);
            Assert.Greater(imports.macro.Group("imports"), calm.macro.Group("imports") + 0.03f);
            Assert.Greater(imports.vehicles.ListPrice(car), calm.vehicles.ListPrice(car), "a car from abroad costs more");
            var bike = calm.content.vehicles["bike"];
            Assert.AreEqual(calm.economy.Price(bike.price), calm.vehicles.ListPrice(bike), 0.5, "a bicycle is made here");

            // Nothing lasts: when the news is old, prices walk back.
            Mornings(oil, 120);
            Assert.AreEqual(1f, oil.macro.Group("fuel"), 0.25f);
            Assert.AreEqual(0, oil.state.macro.shocks.Count, "old news is forgotten");
        }

        [Test]
        public void OneHeadlineSetsOffOthers()
        {
            var sim = Adult();
            sim.state.macro.nextMeetingDay = long.MaxValue;
            var crisis = sim.macro.WorldEvent("crise_bancaria");
            // Whether each consequence follows depends on the day: over many days, some do and some do not.
            int followed = 0, tried = 0;
            for (int d = 0; d < 40; d++)
            {
                var probe = Clone(sim);
                probe.macro.Fire(crisis, "aurelia", probe.Today + d);
                tried += crisis.chain.Count;
                followed += probe.state.macro.queue.Count;
                foreach (var q in probe.state.macro.queue)
                {
                    Assert.AreEqual("aurelia", q.country, "what follows is about the same country");
                    Assert.Greater(q.dueDay, probe.Today + d);
                }
            }
            Assert.Greater(followed, tried / 5);
            Assert.Less(followed, tried);

            // And when its day comes, it is a headline of its own, with effects of its own.
            sim.state.macro.queue.Add(new QueuedWorldEvent { id = "contagio", country = "aurelia", dueDay = sim.Today + 3 });
            int news = sim.state.phone.news.Count;
            Mornings(sim, 2);
            Assert.AreEqual(news, sim.state.phone.news.Count);
            float before = sim.macro.Level("world.growth");
            Mornings2(sim, 3);
            Assert.IsTrue(sim.state.phone.news.Exists(n => n.title.Contains("Crise se espalha")));
            Assert.Less(sim.macro.Level("world.growth"), before);
            Assert.IsFalse(sim.state.macro.queue.Exists(q => q.id == "contagio"));

            // By themselves, a few a month.
            var year = Adult(5);
            year.state.macro.nextMeetingDay = long.MaxValue;
            for (int i = 1; i <= 112; i++) year.macro.DayStart(year.Today + i);
            Assert.That(year.state.macro.lastFired.Count, Is.InRange(6, 34));
            foreach (var n in year.state.phone.news) { StringAssert.DoesNotContain("{", n.title); StringAssert.DoesNotContain("{", n.body); }
        }

        static void Mornings2(Simulation sim, int day)
        {
            float chance = sim.content.macro.dailyEventChance;
            sim.content.macro.dailyEventChance = 0;
            try { sim.macro.DayStart(sim.Today + day); }
            finally { sim.content.macro.dailyEventChance = chance; }
        }

        [Test]
        public void ARateMoveAbroadIsFeltInTheMarketTheCurrencyAndTheRateHere()
        {
            var calm = Adult();
            calm.state.macro.nextMeetingDay = long.MaxValue;
            calm.state.macro.shocks.Clear();
            var tight = Clone(calm);
            int news = tight.state.phone.news.Count;
            tight.macro.Fire(tight.macro.WorldEvent("aperto_em_valdoria"), "valdoria", tight.Today);
            float before = tight.macro.CountryNow("valdoria").rate;
            // Their central bank meets with the season, and moves by small steps like the one here.
            calm.macro.SeasonTick(calm.Today); tight.macro.SeasonTick(tight.Today);
            float after = tight.macro.CountryNow("valdoria").rate;
            Assert.Greater(after, before);
            Assert.LessOrEqual(after - before, 0.01f + 1e-5f);
            Assert.AreEqual(after - before, tight.macro.CountryNow("valdoria").lastMove, 1e-6);
            Assert.IsTrue(tight.state.phone.news.Count > news + 1);
            Assert.IsTrue(tight.state.phone.news.Exists(n => n.title.StartsWith("Banco central de Valdória sobe os juros")), "it is a headline here");
            for (int i = 0; i < 3; i++) { calm.macro.SeasonTick(calm.Today); tight.macro.SeasonTick(tight.Today); }

            Assert.Greater(tight.macro.WorldRateGap, calm.macro.WorldRateGap + 0.003f);
            // The committee here is pushed to follow.
            Assert.Greater(tight.macro.RateTarget(), calm.macro.RateTarget());
            // Shares are worth less everywhere, most of all the ones that live off cheap money; a bank loses least.
            var tech = calm.macro.Company("LKTC"); var bank = calm.macro.Company("NVBK");
            double techFall = tight.macro.FairPrice(tech) / calm.macro.FairPrice(tech), bankFall = tight.macro.FairPrice(bank) / calm.macro.FairPrice(bank);
            Assert.Less(techFall, 0.97);
            Assert.Greater(bankFall, techFall);
            // Money leaves for where it earns more: their currency gets dearer here.
            Mornings(calm, 28); Mornings(tight, 28);
            Assert.Greater(tight.macro.Fx("valdoria"), calm.macro.Fx("valdoria"));
            Assert.Less(tight.state.macro.index, calm.state.macro.index, "and the index here closes lower");

            // When the committee here meets under that pressure and prices are quiet, it says why it moved.
            var e = tight.state.economy;
            e.phase = 1; e.inflation = tight.content.macro.goal; e.interestRate = tight.content.macro.goal + tight.content.macro.neutralReal;
            foreach (var c in tight.state.macro.countries) c.rate = tight.macro.Country(c.id).rate + 0.04f;
            tight.state.macro.shocks.Clear(); tight.state.macro.fxSeasonAgo = tight.state.macro.fxIndex;
            tight.macro.DayStart(tight.Today);
            tight.macro.Meeting(tight.Today);
            Assert.Greater(e.interestRate, tight.content.macro.goal + tight.content.macro.neutralReal);
            StringAssert.Contains("maiores economias", tight.state.phone.news[tight.state.phone.news.Count - 1].body);
        }

        [Test]
        public void EveryHeadlineSaysWhatItChanges()
        {
            var sim = Adult();
            foreach (var ev in sim.content.worldEvents.events)
            {
                string where = ev.country == "" ? "" : "meridia";
                string impact = sim.macro.Impact(ev, where);
                Assert.AreNotEqual("", impact, ev.id + " changes something the reader can be told");
                StringAssert.DoesNotContain("{", impact);
                StringAssert.DoesNotContain(":", impact);
            }
            sim.macro.Fire(sim.macro.WorldEvent("seca"), "meridia", sim.Today);
            var last = sim.state.phone.news[sim.state.phone.news.Count - 1];
            StringAssert.Contains("Meridia", last.title);
            StringAssert.Contains("O que muda: grãos em alta", last.body);
        }

        [Test]
        public void WhatTheGovernmentDoesIsReadByTheMarket()
        {
            var sim = Adult();
            sim.state.macro.shocks.Clear();
            sim.macro.DayStart(sim.Today);
            var policy = sim.state.politics.policy;
            policy.spending = 0; policy.incomeTax = 0; policy.businessTax = 0;
            float prices = sim.macro.InflationPush, rate = sim.macro.RateTarget(), growth = sim.macro.GrowthPush;
            policy.spending = PoliticsSystem.SpendingLimit;
            Assert.Greater(sim.politics.Deficit, 0);
            Assert.Greater(sim.macro.InflationPush, prices, "spending above what is collected heats prices");
            Assert.Greater(sim.macro.RateTarget(), rate, "and the committee answers");
            Assert.Greater(sim.macro.GrowthPush, growth);
            policy.spending = 0; policy.incomeTax = PoliticsSystem.TaxLimit;
            Assert.Less(sim.macro.InflationPush, prices, "collecting more cools them");
            policy.incomeTax = 0;

            int news = sim.state.phone.news.Count;
            sim.macro.PolicyMoved("businessTax", 0.1f);
            Assert.Less(sim.macro.Level("sentiment"), 0);
            StringAssert.Contains("imposto maior", sim.state.phone.news[sim.state.phone.news.Count - 1].title);
            sim.macro.PolicyMoved("spending", 0.1f);
            Assert.Greater(sim.macro.Level("sector:construcao"), 0);
            sim.macro.PolicyMoved("incomeTax", -0.1f);
            Assert.Greater(sim.macro.Level("sector:varejo"), 0);
            sim.macro.PolicyMoved("police", 1f);
            Assert.AreEqual(news + 3, sim.state.phone.news.Count, "a town's police is not the market's business");

            float before = sim.macro.Level("fx");
            sim.macro.ElectionAhead();
            Assert.Greater(sim.macro.Level("fx"), before, "until the country knows who governs, money waits outside");
            float mood = sim.macro.Level("sentiment");
            sim.macro.ElectionDecided();
            Assert.Greater(sim.macro.Level("sentiment"), mood);
        }

        [Test]
        public void NewsOnlyComeUpWhenTheMomentAllowsThem()
        {
            var sim = Adult();
            var attack = sim.macro.WorldEvent("moeda_sob_ataque");
            sim.state.macro.fxSeasonAgo = sim.state.macro.fxIndex;
            Assert.IsFalse(sim.macro.Holds(attack), "the currency has not moved");
            sim.state.macro.fxSeasonAgo = sim.state.macro.fxIndex / 1.1;
            Assert.IsTrue(sim.macro.Holds(attack));
            var prices = sim.macro.WorldEvent("inflacao_dispara");
            sim.state.economy.inflation = 0.04f;
            Assert.IsFalse(sim.macro.Holds(prices));
            sim.state.economy.inflation = 0.12f;
            Assert.IsTrue(sim.macro.Holds(prices));
            Assert.AreEqual(0.12f, sim.macro.Measure("inflation"), 1e-6);
            Assert.AreEqual(sim.macro.Group("food"), sim.macro.Measure("group:food"), 1e-6);
        }

        [Test]
        public void TheWorldReachesTheSalesAndTheSuppliersOfEveryBusiness()
        {
            var sim = Adult();
            var m = sim.state.macro;
            m.shocks.Clear(); m.levels.Clear();
            m.realFx = 1.0;
            sim.macro.DayStart(sim.Today);
            m.realFx = 1.0;
            float factory = sim.macro.DemandFactor("factory"), shop = sim.macro.SupplyFactor("electronics_store");
            m.realFx = 1.2;
            Assert.Greater(sim.macro.DemandFactor("factory"), factory, "a weak currency sells more abroad");
            Assert.Greater(sim.macro.SupplyFactor("electronics_store"), shop, "and makes what comes from abroad dearer");
            Assert.AreEqual(1f, sim.macro.DemandFactor("barber"), 1e-6, "a barber lives off the street");
            Assert.AreEqual(1f, sim.macro.SupplyFactor("barber"), 1e-6);
            m.realFx = 0.8;
            Assert.Less(sim.macro.DemandFactor("hotel"), 1f, "a strong currency keeps the tourists away");
            m.realFx = 1.0;
            sim.macro.Fire(sim.macro.WorldEvent("guerra_tarifas"), "aurelia", sim.Today);
            Assert.Less(sim.macro.DemandFactor("factory"), factory);
            Assert.AreEqual("industria", sim.macro.SectorOf("factory"));
        }

        [Test]
        public void ASharePriceWalksTowardsWhatTheCompanyIsWorth()
        {
            var sim = Adult();
            sim.state.macro.nextMeetingDay = long.MaxValue;
            var tech = sim.macro.Company("LKTC");
            var bank = sim.macro.Company("NVBK");
            var air = sim.macro.Company("CRLA");
            var e = sim.state.economy;
            double techFair = sim.macro.FairPrice(tech), bankFair = sim.macro.FairPrice(bank), airFair = sim.macro.FairPrice(air);
            e.interestRate += 0.05f;
            Assert.Less(sim.macro.FairPrice(tech), techFair, "dear money hurts whoever lives off the future");
            Assert.Greater(sim.macro.FairPrice(bank), bankFair, "and a bank lends at a better rate");
            e.interestRate -= 0.05f;
            sim.macro.Fire(sim.macro.WorldEvent("estouro_tecnologia"), "", sim.Today);
            Assert.Less(sim.macro.FairPrice(tech), techFair * 0.8);
            sim.state.macro.realFx = 1.25;
            Assert.Less(sim.macro.FairPrice(air), airFair * 1.02, "an airline pays for fuel in foreign money");

            // The price does not jump there: it walks, with noise.
            var stock = sim.macro.Stock("LKTC");
            double start = stock.price, fair = sim.macro.FairPrice(tech);
            Mornings(sim, 3);
            Assert.Less(stock.price, start);
            Assert.Greater(stock.price, fair * 0.9, "not all at once");
            Mornings(sim, 25);
            Assert.Less(stock.price, start * 0.85);
            Assert.AreEqual(MacroSystem.HistoryDays, stock.history.Count);
            Assert.Less(sim.macro.Move(stock, MacroSystem.HistoryDays), 0);
            Assert.IsTrue(sim.state.macro.index > 0);
        }

        [Test]
        public void BuyingAndSellingMovesMoneyAndNeverMakesAny()
        {
            var sim = Adult();
            var m = sim.state.macro;
            var cfg = sim.content.macro;
            var eco = sim.state.economy;
            double total = sim.economy.TotalMoney();
            double money = sim.PlayerMoney, treasury = sim.economy.Treasury.balance;
            var stock = sim.macro.Stock("WLCS");

            Assert.IsFalse(sim.macro.Buy("WLCS", 0).success);
            Assert.IsFalse(sim.macro.Buy("WLCS", 1e7).success, "not that much money");
            var r = sim.macro.Buy("WLCS", 10);
            Assert.IsTrue(r.success, r.message);
            double cost = MathUtil.Round2(10 * stock.price * (1 + cfg.tradeFee));
            Assert.AreEqual(money - cost, sim.PlayerMoney, 0.01);
            Assert.AreEqual(10, sim.macro.Units("WLCS"));
            Assert.AreEqual(10 * stock.price, sim.macro.PortfolioValue, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            double worth = sim.economy.NetWorth(sim.Player);

            // A gain is taxed, and the tax goes to the treasury.
            stock.price = MathUtil.Round2(stock.price * 1.5);
            Assert.Greater(sim.economy.NetWorth(sim.Player), worth, "what is held counts as what one has");
            money = sim.PlayerMoney;
            r = sim.macro.Sell("WLCS", 4);
            Assert.IsTrue(r.success, r.message);
            StringAssert.Contains("ganho", r.message);
            double proceeds = MathUtil.Round2(4 * stock.price * (1 - cfg.tradeFee));
            double gain = proceeds - MathUtil.Round2(cost * 0.4);
            double tax = MathUtil.Round2(gain * cfg.gainTax);
            Assert.AreEqual(money + proceeds - tax, sim.PlayerMoney, 0.02);
            Assert.AreEqual(treasury + tax, sim.economy.Treasury.balance, 0.02);
            Assert.AreEqual(6, sim.macro.Units("WLCS"));
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // A loss is just a loss.
            stock.price = MathUtil.Round2(stock.price * 0.3);
            treasury = sim.economy.Treasury.balance;
            r = sim.macro.Sell("WLCS", 100);
            Assert.IsTrue(r.success, r.message);
            StringAssert.Contains("perda", r.message);
            Assert.AreEqual(treasury, sim.economy.Treasury.balance, 0.001);
            Assert.AreEqual(0, sim.macro.Units("WLCS"));
            Assert.IsNull(sim.macro.Holding("WLCS"));
            Assert.Less(m.realized, 0 + gain);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // Foreign money: bought dearer than it is sold, and worth more when the currency here weakens.
            string id = MacroSystem.CurrencyPrefix + "valdoria";
            money = sim.PlayerMoney;
            Assert.IsTrue(sim.macro.BuyFor(id, 1000).success);
            Assert.AreEqual(money - 1000, sim.PlayerMoney, 3);
            double units = sim.macro.Units(id);
            Assert.AreEqual(1000 / (sim.macro.Fx("valdoria") * (1 + cfg.fxSpread / 2)), units, 0.02);
            Assert.Less(sim.macro.BidPrice(id), sim.macro.AskPrice(id));
            sim.macro.CountryNow("valdoria").fx *= 1.3;
            money = sim.PlayerMoney;
            Assert.IsTrue(sim.macro.Sell(id, units).success);
            Assert.Greater(sim.PlayerMoney, money + 1000 * 1.15);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // Not for children.
            sim.Player.birthDay = sim.Today - 15L * GameCalendar.DaysPerYear;
            Assert.IsFalse(sim.macro.Buy("WLCS", 1).success);
            Assert.IsFalse(sim.macro.CanInvest(out string why));
            StringAssert.Contains("anos", why);
            Assert.IsTrue(eco.priceIndex > 0);
        }

        [Test]
        public void SharesPayDividendsAndWhatIsHeldJoinsWhatIsLeftBehind()
        {
            var sim = Adult();
            var cfg = sim.content.macro;
            var bank = sim.macro.Company("NVBK");
            Assert.IsTrue(sim.macro.Buy("NVBK", 100).success);
            Assert.IsTrue(sim.macro.Buy("CRLA", 10).success, "one that pays nothing");
            double total = sim.economy.TotalMoney(), treasury = sim.economy.Treasury.balance, money = sim.PlayerMoney;
            double price = sim.macro.Stock("NVBK").price;
            sim.state.macro.nextMeetingDay = long.MaxValue;
            sim.macro.SeasonTick(sim.Today);
            double gross = MathUtil.Round2(100 * price * bank.yield / GameCalendar.SeasonsPerYear);
            double tax = MathUtil.Round2(gross * cfg.dividendTax);
            Assert.AreEqual(money + gross - tax, sim.PlayerMoney, 0.02);
            Assert.AreEqual(treasury + tax, sim.economy.Treasury.balance, 0.02);
            Assert.AreEqual(gross - tax, sim.state.macro.dividends, 0.02);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // The end of the story: everything is sold and is part of the estate.
            double held = sim.macro.PortfolioValue;
            Assert.Greater(held, 0);
            sim.EndGame("Teste.");
            Assert.AreEqual(0, sim.state.macro.holdings.Count);
            Assert.AreEqual(0, sim.macro.PortfolioValue);
            Assert.Greater(sim.state.kin.estateLeft, held * 0.9);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void ThePhoneShowsTheEconomyTheWorldAndTheBroker()
        {
            var sim = Adult();
            sim.macro.Fire(sim.macro.WorldEvent("seca"), "meridia", sim.Today);
            sim.macro.Meeting(sim.Today);
            sim.phone.AddNews("Feira do bairro", "A praça recebe a feira de sábado.");
            var news = sim.phone.Open("noticias");
            // The town and the country, the economy and the world: each has its own corner of the page.
            foreach (string header in new[] { "Manchetes", "Economia", "Mundo" }) Assert.IsTrue(news.items.Exists(i => i.kind == UiKind.Header && i.title == header), header);
            Assert.AreEqual("mundo", sim.state.phone.news.Find(n => n.title.Contains("Meridia")).topic);
            Assert.AreEqual("economia", sim.state.phone.news.Find(n => n.title.StartsWith("Banco Central")).topic);
            Assert.AreEqual("", sim.state.phone.news.Find(n => n.title == "Feira do bairro").topic);
            var button = news.items.Find(i => i.title == "Economia e mundo");
            Assert.IsNotNull(button);
            var page = button.onTap();
            Assert.AreEqual("Economia", page.title);
            foreach (string row in new[] { "Inflação (12 meses)", "Juros", "Juro real", "Câmbio" }) Assert.IsTrue(page.items.Exists(i => i.title == row), row);
            foreach (var g in sim.content.macro.groups) Assert.IsTrue(page.items.Exists(i => i.title == g.name), g.name);
            foreach (var c in sim.content.macro.countries)
            {
                var entry = page.items.Find(i => i.title.StartsWith(c.name));
                Assert.IsNotNull(entry, c.name);
                var country = entry.onTap();
                Assert.AreEqual(c.name, country.title);
                Assert.IsTrue(country.items.Exists(i => i.title == "O que vende" && i.value != ""));
            }

            var app = sim.phone.GetApps().Find(a => a.def.id == "investimentos");
            Assert.IsNotNull(app);
            Assert.IsTrue(app.unlocked, app.lockReason);
            var invest = sim.phone.Open("investimentos");
            Assert.AreEqual("Investimentos", invest.title);
            foreach (var c in sim.content.macro.companies)
            {
                var entry = invest.items.Find(i => i.title.Contains("(" + c.id + ")"));
                Assert.IsNotNull(entry, c.id);
                var company = entry.onTap();
                Assert.AreEqual(c.name, company.title);
                Assert.IsTrue(company.items.Exists(i => i.title == "Comprar 10"));
                Assert.IsTrue(company.items.Exists(i => i.title == "O que mexe com ela" && i.value != ""));
            }
            Assert.IsTrue(sim.macro.Buy("NVBK", 5).success);
            invest = sim.phone.Open("investimentos");
            Assert.IsTrue(invest.items.Exists(i => i.title == "Banco Northvale" && i.detail.Contains("custo")));
            var currency = invest.items.Find(i => i.title.StartsWith("Valdória")).onTap();
            Assert.IsTrue(currency.items.Exists(i => i.title == "Cotação"));
            Assert.IsTrue(currency.items.Exists(i => i.title.StartsWith("Trocar")));

            sim.Player.birthDay = sim.Today - 12L * GameCalendar.DaysPerYear;
            Assert.IsFalse(sim.phone.Open("investimentos").items.Exists(i => i.title.Contains("(NVBK)")), "a child sees no broker");
        }

        [Test]
        public void ThirtyYearsStayWithinReasonAndASaveCarriesItAll()
        {
            var sim = TestSupport.NewGame(21);
            var e = sim.state.economy;
            var cfg = sim.content.macro;
            double total = sim.economy.TotalMoney();
            for (int year = 0; year < 30 && !sim.state.meta.gameOver; year++)
            {
                TestSupport.LiveDays(sim, GameCalendar.DaysPerYear);
                var m = sim.state.macro;
                Assert.That(e.inflation, Is.InRange(0.01f, 0.25f), "inflation, year " + year);
                Assert.That(e.interestRate, Is.InRange(cfg.rateFloor - 1e-4f, cfg.rateCeiling + 1e-4f), "interest, year " + year);
                Assert.That(sim.macro.IndexLevel, Is.InRange(0.3f, 3f), "the market against what it is worth, year " + year);
                Assert.That(m.realFx, Is.InRange(0.5, 2.0), "the currency against prices, year " + year);
                foreach (var g in cfg.groups) Assert.That(sim.macro.Group(g.id), Is.InRange(0.6f, 2.2f), g.id);
                foreach (var s in m.stocks) Assert.Greater(s.price, 0.4, s.id);
                Assert.LessOrEqual(m.shocks.Count, 200);
                Assert.LessOrEqual(m.queue.Count, 20);
            }
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0);
            Assert.Greater(sim.state.macro.meetings, 100);
            Assert.Greater(sim.state.macro.lastFired.Count, 15, "most kinds of news happened at least once");
            Assert.Greater(sim.state.macro.index, cfg.indexBase, "in the long run shares follow prices and growth");

            string json = SaveSerializer.ToJson(sim);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(json));
            Assert.AreEqual(json, SaveSerializer.ToJson(loaded));
            TestSupport.LiveDays(sim, 10); TestSupport.LiveDays(loaded, 10);
            Assert.AreEqual(sim.state.macro.index, loaded.state.macro.index, 1e-9);
            Assert.AreEqual(sim.state.macro.fxIndex, loaded.state.macro.fxIndex, 1e-9);
        }
    }
}
