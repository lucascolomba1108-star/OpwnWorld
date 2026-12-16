using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Businesses of the same kind in the same town fight for the same customers.</summary>
    [TestFixture]
    public class CompetitionTests
    {
        static BusinessState OwnedShop(Simulation sim)
        {
            foreach (var b in sim.state.businesses)
            {
                var t = sim.content.TypeOf(b.placeId);
                if (t == null || t.publicFunded || !t.canBuy || b.ownerId != "corp") continue;
                b.ownerId = sim.Player.id;
                if (sim.business.Rivals(b).Count > 0) return b;
                b.ownerId = "corp";
            }
            Assert.Fail("no shop with competitors");
            return null;
        }

        [Test]
        public void APriceWarTakesCustomersAndTheOwnerChoosesHowToAnswer()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 25);
            var shop = OwnedShop(sim);
            var rivals = sim.business.Rivals(shop);
            foreach (var r in rivals)
            {
                Assert.AreEqual(sim.content.places[shop.placeId].type, sim.content.places[r.placeId].type);
                Assert.AreEqual(sim.world.DistrictOf(shop.placeId), sim.world.DistrictOf(r.placeId));
            }
            Assert.AreEqual(1f, sim.business.CompetitionFactor(shop));
            Assert.IsFalse(sim.business.MatchPrices(shop, true).success, "nobody to answer");

            // A full house provokes the neighbours sooner or later.
            shop.marketing = 3; shop.upgradeLevel = 3;
            long day = sim.Today;
            for (int i = 0; i < 200 && shop.warSeasons == 0; i++) sim.business.CompetitionSeason(day += GameCalendar.DaysPerSeason);
            Assert.IsTrue(sim.business.AtWar(shop));
            Assert.IsTrue(rivals.Exists(r => r.id == shop.rivalId));
            Assert.AreEqual(1f - BusinessSystem.WarPressure, sim.business.CompetitionFactor(shop), 0.001);

            // Waiting it out: four seasons of fewer customers, and some never come back.
            float quality = shop.quality;
            for (int i = 0; i < BusinessSystem.WarSeasons; i++) sim.business.CompetitionSeason(day += GameCalendar.DaysPerSeason);
            Assert.IsFalse(sim.business.AtWar(shop));
            Assert.AreEqual(1, shop.warsLost);
            Assert.Less(shop.quality, quality);
            for (int i = 0; i < 3; i++) sim.business.CompetitionSeason(day += GameCalendar.DaysPerSeason);
            Assert.IsFalse(sim.business.AtWar(shop), "a year of peace after a war");

            // Matching the prices: a thinner margin, most customers stay, and the war lasts half.
            void War() { shop.rivalId = rivals[0].id; shop.warSeasons = BusinessSystem.WarSeasons; shop.pressure = BusinessSystem.WarPressure; shop.matching = false; }
            War();
            float waiting = sim.business.CompetitionFactor(shop);
            Assert.IsTrue(sim.business.MatchPrices(shop, true).success);
            Assert.Greater(sim.business.CompetitionFactor(shop), waiting);
            Assert.Less(sim.business.CompetitionFactor(shop), 1f);
            float rivalQuality = rivals[0].quality;
            sim.business.CompetitionSeason(day += GameCalendar.DaysPerSeason);
            sim.business.CompetitionSeason(day += GameCalendar.DaysPerSeason);
            Assert.IsFalse(sim.business.AtWar(shop));
            Assert.AreEqual(1, shop.warsWon);
            Assert.Less(rivals[0].quality, rivalQuality, "the one who started it pays for it");

            // A differential: cash from the till now, quality that stays.
            War();
            var acc = sim.GetAccount(shop.accountId);
            acc.balance = 0;
            Assert.IsFalse(sim.business.CanDifferentiate(shop, out _));
            double cost = sim.business.EdgeCost(shop), total = sim.economy.TotalMoney();
            sim.economy.Transfer(sim.state.economy.worldAccountId, shop.accountId, cost + 100, "Teste");
            quality = shop.quality;
            Assert.IsTrue(sim.business.Differentiate(shop).success);
            Assert.AreEqual(100, acc.balance, 0.01);
            Assert.Greater(shop.quality, quality);
            Assert.Greater(sim.business.CompetitionFactor(shop), 1f - BusinessSystem.WarPressure + 0.05f);
            Assert.IsFalse(sim.business.CanDifferentiate(shop, out _), "once per war");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // Sold, the war is somebody else's problem.
            shop.ownerId = "corp";
            sim.business.CompetitionSeason(day += GameCalendar.DaysPerSeason);
            Assert.AreEqual(0, shop.warSeasons);
        }

        [Test]
        public void AWarShowsInTheTillOfBothSides()
        {
            double Sales(bool war, out double rivalSales)
            {
                var sim = TestSupport.NewGame(42);
                TestSupport.LiveUntilAge(sim, 25);
                var shop = OwnedShop(sim);
                var rival = sim.business.Rivals(shop)[0];
                if (war) { shop.rivalId = rival.id; shop.warSeasons = 4; shop.pressure = BusinessSystem.WarPressure; }
                shop.weekRevenue = 0; rival.weekRevenue = 0;
                sim.business.CollectRevenue(sim.Today);
                rivalSales = rival.weekRevenue;
                return shop.weekRevenue;
            }
            double peace = Sales(false, out double rivalPeace), fight = Sales(true, out double rivalFight);
            Assert.Less(fight, peace * 0.95);
            Assert.Greater(rivalFight, rivalPeace * 1.02);
        }

        [Test]
        public void WorkAndCompetitionSurviveASave()
        {
            var sim = WorkLifeTests.Employed("programador", out var boss);
            sim.state.work.remoteDays = 2;
            sim.state.work.trustLost = 1;
            sim.state.work.offer = new OutsideOffer { businessId = WorkLifeTests.OtherEmployer(sim)?.id ?? sim.Player.job.businessId, professionId = "programador", pay = 900, untilDay = sim.Today + 3 };
            sim.Player.job.intern = false;
            var shop = OwnedShop(sim);
            shop.rivalId = sim.business.Rivals(shop)[0].id; shop.warSeasons = 3; shop.pressure = 0.15f; shop.matching = true;
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(2, loaded.state.work.remoteDays);
            Assert.AreEqual(900, loaded.state.work.offer.pay);
            Assert.AreEqual(1, loaded.state.work.trustLost);
            var again = loaded.GetBusiness(shop.id);
            Assert.IsTrue(again.matching && again.warSeasons == 3 && again.rivalId == shop.rivalId);
            TestSupport.LiveDays(sim, 40);
            TestSupport.LiveDays(loaded, 40);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded));
        }
    }
}
