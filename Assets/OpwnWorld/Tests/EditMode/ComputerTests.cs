using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The computer at home: work found on the net, the lock of a system as a puzzle, and the anonymous market.</summary>
    [TestFixture]
    public class ComputerTests
    {
        static Simulation Owner(out string home, int age = 22, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, age);
            Assert.IsFalse(sim.state.meta.gameOver);
            home = sim.housing.PlayerHome;
            sim.Player.items["computador"] = 1;
            sim.Player.needs.energy = 90;
            sim.state.crime.trace = 0; sim.state.crime.heat = 0; sim.state.crime.cases.Clear();
            sim.state.crime.warrant = false; sim.state.crime.jailPending = false;
            return sim;
        }

        static PlaceDef Cafe(Simulation sim) => sim.content.placeList.Find(p => p.type == "internet_cafe" && !p.offMap);

        static void Type(Simulation sim, List<int> sequence)
        {
            foreach (int s in sequence) Assert.IsTrue(sim.computer.Press(s).success);
        }

        static List<int> Wrong(HackState h)
        {
            // A sequence that is certainly not the secret: the first symbol shifted.
            var g = new List<int>(h.secret);
            g[0] = (g[0] + 1) % h.symbols;
            return g;
        }

        [Test]
        public void TheComputerIsAScreenOfItsOwnWhereThereIsAMachine()
        {
            var sim = Owner(out string home);
            var option = sim.interactions.GetOptions(InteractionTarget.Place(home)).Find(o => o.id == "computer");
            Assert.IsNotNull(option);
            Assert.IsTrue(option.enabled);
            Assert.IsNotNull(option.page, "it opens a screen");
            var desktop = option.page();
            Assert.AreEqual("Computador", desktop.title);
            Assert.IsTrue(desktop.items.Exists(i => i.title == "Trabalhos online"));
            Assert.IsTrue(desktop.items.Exists(i => i.title == "Mercado"));
            Assert.IsTrue(desktop.items.Exists(i => i.title == "Invasões"));

            sim.Player.items.Remove("computador");
            Assert.IsNull(sim.interactions.GetOptions(InteractionTarget.Place(home)).Find(o => o.id == "computer"), "no machine, no screen");
            var cafe = Cafe(sim);
            Assert.IsNotNull(sim.interactions.GetOptions(InteractionTarget.Place(cafe.id)).Find(o => o.id == "computer"), "an hour at a cyber café will do");
            // The intrusions are no longer a line in a menu: they are done at the machine.
            sim.Player.items["computador"] = 1;
            Assert.IsFalse(sim.interactions.GetOptions(InteractionTarget.Place(home)).Exists(o => o.id.StartsWith("crime:") && sim.content.crime.crimes.Exists(c => "crime:" + c.id == o.id && c.kind == "cyber")));
        }

        [Test]
        public void WorkFoundOnTheNetPaysForWhatOneKnows()
        {
            var sim = Owner(out string home);
            var pc = sim.computer;
            var p = sim.Player;
            var gigs = pc.Gigs();
            Assert.AreEqual(ComputerSystem.GigsOnOffer, gigs.Count);
            CollectionAssert.AreEqual(gigs, pc.Gigs(), "the same list all week");
            foreach (var g in gigs) Assert.LessOrEqual(g.minRating, sim.state.computer.rating + 10f, "clients within reach of the rating");
            var gig = gigs[0];
            p.skills[gig.skill] = gig.minSkill + 30;
            double total = sim.economy.TotalMoney(), money = sim.PlayerMoney, treasury = sim.GetAccount(sim.state.economy.treasuryAccountId).balance;
            long before = sim.Now;
            float rating = sim.state.computer.rating;
            Assert.IsFalse(pc.DoGig(gig, Cafe(sim).id).success, "one's own machine, at home");
            var r = pc.DoGig(gig, home, 0.5f);
            Assert.IsTrue(r.success, r.message);
            Assert.GreaterOrEqual(sim.Now - before, gig.minutes);
            Assert.Greater(sim.PlayerMoney, money);
            Assert.GreaterOrEqual(sim.GetAccount(sim.state.economy.treasuryAccountId).balance, treasury, "taxed like any income");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Greater(sim.state.computer.rating, rating, "five stars lift the rating");
            Assert.AreEqual(1, sim.state.computer.gigsDone);
            Assert.AreEqual(ComputerSystem.GigsOnOffer - 1, pc.Gigs().Count, "done once");
            double good = sim.PlayerMoney - money;

            // The same job done by somebody who barely knows the trade: fewer stars, less money.
            var novice = Owner(out string home2);
            var same = novice.computer.Gigs().Find(g => g.id == gig.id);
            Assert.IsNotNull(same);
            novice.Player.skills[same.skill] = Math.Max(0, same.minSkill - 10);
            double had = novice.PlayerMoney;
            Assert.IsTrue(novice.computer.DoGig(same, home2, 0.5f).success);
            Assert.Less(novice.PlayerMoney - had, good);
            Assert.Less(novice.state.computer.rating, sim.state.computer.rating);
            novice.Player.skills[same.skill] = 0;
            var hard = novice.content.gigs.Find(g => g.minSkill >= 40);
            novice.state.computer.gigs.Add(hard.id);
            novice.Player.skills[hard.skill] = 0;
            Assert.IsFalse(novice.computer.CanDoGig(hard, home2, out string why));
            StringAssert.Contains("Exige", why);

            // Two a day; the best clients only look at well-rated people.
            p.needs.energy = 90;
            var second = pc.Gigs()[0];
            p.skills[second.skill] = 90;
            Assert.IsTrue(pc.DoGig(second, home, 0.5f).success);
            p.needs.energy = 90;
            var third = pc.Gigs()[0];
            p.skills[third.skill] = 90;
            Assert.IsFalse(pc.DoGig(third, home, 0.5f).success);
            sim.state.computer.rating = 5; sim.state.computer.gigsWeek = -1;
            foreach (var g in pc.Gigs()) Assert.LessOrEqual(g.minRating, 15f);
        }

        [Test]
        public void ALockIsASequenceToWorkOut()
        {
            ComputerSystem.Compare(new List<int> { 0, 1, 2, 3 }, new List<int> { 0, 1, 2, 3 }, out int exact, out int misplaced);
            Assert.AreEqual(4, exact); Assert.AreEqual(0, misplaced);
            ComputerSystem.Compare(new List<int> { 0, 1, 2, 3 }, new List<int> { 3, 2, 1, 0 }, out exact, out misplaced);
            Assert.AreEqual(0, exact); Assert.AreEqual(4, misplaced);
            ComputerSystem.Compare(new List<int> { 0, 0, 1, 2 }, new List<int> { 0, 1, 0, 0 }, out exact, out misplaced);
            Assert.AreEqual(1, exact); Assert.AreEqual(2, misplaced, "a repeated symbol counts as many times as it is there");
            ComputerSystem.Compare(new List<int> { 4, 4, 4, 4 }, new List<int> { 1, 2, 3, 0 }, out exact, out misplaced);
            Assert.AreEqual(0, exact + misplaced);

            var sim = Owner(out string home);
            var pc = sim.computer;
            var crime = sim.content.crime.crimes.Find(c => c.kind == "cyber" && c.severity == 2);
            sim.Player.skills["programacao"] = 0;
            long before = sim.Now;
            var start = pc.StartHack(crime, home);
            Assert.IsTrue(start.success, start.message);
            Assert.GreaterOrEqual(sim.Now - before, crime.minutes, "the hour is spent");
            var h = pc.Hack;
            Assert.IsNotNull(h);
            Assert.AreEqual(4, h.secret.Count);
            Assert.AreEqual(6, h.symbols);
            Assert.AreEqual(7, h.attemptsLeft);
            Assert.AreEqual(0, h.hintsLeft);
            foreach (int s in h.secret) Assert.That(s, Is.InRange(0, h.symbols - 1));
            Assert.IsFalse(pc.StartHack(crime, home).success, "one lock at a time");
            Assert.AreEqual(h.title, pc.Desktop(home).title, "the screen is the lock until it is settled");
            var page = pc.HackPage(home);
            Assert.AreEqual(h.symbols, page.items.FindAll(i => i.kind == UiKind.Button && i.title.Length == 1).Count, "a key for each symbol");

            // A wrong sequence: feedback, one attempt less, a little more of a trail.
            Assert.IsFalse(pc.Submit().success, "an incomplete sequence is not tried");
            float trace = sim.state.crime.trace;
            Type(sim, Wrong(h));
            Assert.IsFalse(pc.Press(0).success, "the sequence is complete");
            Assert.IsTrue(pc.Erase().success);
            Assert.IsTrue(pc.Press(Wrong(h)[h.secret.Count - 1]).success);
            var miss = pc.Submit();
            Assert.IsTrue(miss.success);
            StringAssert.Contains("3 no lugar certo", miss.message);
            Assert.AreEqual(6, h.attemptsLeft);
            Assert.AreEqual(1, h.history.Count);
            Assert.AreEqual(0, h.guess.Count);
            Assert.Greater(sim.state.crime.trace, trace);

            // The right one: the system opens and the crime pays as it always did.
            double dirty = sim.crime.Dirty;
            Type(sim, h.secret);
            var win = pc.Submit();
            Assert.IsTrue(win.success);
            Assert.IsNull(pc.Hack);
            Assert.AreEqual(1, sim.state.computer.hacksWon);
            Assert.GreaterOrEqual(sim.crime.Dirty, dirty);
            Assert.AreEqual(1, sim.state.crime.crimes);

            // Practice gives more attempts and short cuts; harder systems have longer sequences and more symbols.
            var expert = Owner(out string home2);
            expert.Player.skills["programacao"] = 90;
            var bank = expert.content.crime.crimes.Find(c => c.kind == "cyber" && c.severity == 4);
            Assert.IsTrue(expert.computer.StartHack(bank, home2).success);
            var hard = expert.computer.Hack;
            Assert.AreEqual(5, hard.secret.Count);
            Assert.AreEqual(8, hard.symbols);
            Assert.AreEqual(7 + 1 + 3, hard.attemptsLeft);
            Assert.AreEqual(2, hard.hintsLeft);
            var hint = expert.computer.Hint();
            Assert.IsTrue(hint.success);
            Assert.AreEqual(hard.secret[0], hard.known[0]);
            Assert.AreEqual(1, hard.hintsLeft);
            StringAssert.Contains("(" + ComputerSystem.Symbols[hard.secret[0]] + ")", expert.computer.HackPage(home2).items.Find(i => i.title == "Sua sequência").value);
        }

        [Test]
        public void LosingAlwaysCostsSomethingMoneyOrAnInvestigation()
        {
            int struck = 0, investigated = 0;
            for (long seed = 1; seed <= 10; seed++)
            {
                var sim = Owner(out string home, 22, 42);
                // Different luck for each run.
                for (int i = 0; i < seed; i++) sim.Rng.Value();
                sim.economy.Transfer(sim.state.economy.worldAccountId, sim.Player.accountId, 3000, "Teste");
                var crime = sim.content.crime.crimes.Find(c => c.kind == "cyber" && c.severity == 2);
                Assert.IsTrue(sim.computer.StartHack(crime, home).success);
                var h = sim.computer.Hack;
                double money = sim.PlayerMoney, total = sim.economy.TotalMoney();
                int cases = sim.state.crime.cases.Count;
                ActionResult last = null;
                while (sim.computer.Hack != null) { Type(sim, Wrong(h)); last = sim.computer.Submit(); }
                Assert.AreEqual(1, sim.state.computer.hacksLost);
                bool lostMoney = sim.PlayerMoney < money - 0.5, opened = sim.state.crime.cases.Count > cases;
                Assert.IsTrue(lostMoney || opened, "a loss is never free");
                Assert.IsFalse(lostMoney && opened, "a simple system does one or the other");
                if (lostMoney) { struck++; StringAssert.Contains("revidou", last.message); }
                if (opened) { investigated++; StringAssert.Contains("investigação", last.message); }
                Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "what was taken went somewhere");
            }
            Assert.Greater(struck, 0, "sometimes the system strikes back at the account");
            Assert.Greater(investigated, 0, "sometimes the intrusion is traced");

            // With nothing in the account, the price is the investigation.
            var broke = Owner(out string home2);
            broke.economy.TransferUpTo(broke.Player.accountId, broke.state.economy.worldAccountId, broke.PlayerMoney, "Teste");
            var c2 = broke.content.crime.crimes.Find(c => c.kind == "cyber" && c.severity == 2);
            broke.computer.StartHack(c2, home2);
            var hb = broke.computer.Hack;
            while (broke.computer.Hack != null) { Type(broke, Wrong(hb)); broke.computer.Submit(); }
            Assert.AreEqual(1, broke.state.crime.cases.Count);

            // The hardest systems do both.
            var bold = Owner(out string home3);
            bold.economy.Transfer(bold.state.economy.worldAccountId, bold.Player.accountId, 5000, "Teste");
            var bank = bold.content.crime.crimes.Find(c => c.kind == "cyber" && c.severity == 4);
            Assert.IsTrue(bold.computer.StartHack(bank, home3).success);
            var hh = bold.computer.Hack;
            double had = bold.PlayerMoney;
            while (bold.computer.Hack != null) { Type(bold, Wrong(hh)); bold.computer.Submit(); }
            Assert.Less(bold.PlayerMoney, had);
            Assert.Greater(bold.state.crime.cases.Count, 0);

            // Pulling out in time costs only a little trail.
            var careful = Owner(out string home4);
            careful.computer.StartHack(c2, home4);
            float trace = careful.state.crime.trace;
            double kept = careful.PlayerMoney;
            Assert.IsTrue(careful.computer.Abort().success);
            Assert.IsNull(careful.computer.Hack);
            Assert.Greater(careful.state.crime.trace, trace);
            Assert.AreEqual(kept, careful.PlayerMoney, 0.01);
            Assert.AreEqual(0, careful.state.crime.cases.Count);
            Assert.AreEqual(0, careful.state.computer.hacksLost);
        }

        [Test]
        public void IntrusionsForHireArePaidInMoneyThatCannotBeExplained()
        {
            var sim = Owner(out string home);
            var pc = sim.computer;
            sim.Player.skills["programacao"] = 5;
            Assert.IsFalse(pc.CanBrowse(home, out string lost), "one has to know the way there");
            sim.Player.skills["programacao"] = 70;
            Assert.IsTrue(pc.CanBrowse(home, out _));
            var contracts = pc.Contracts();
            Assert.AreEqual(ComputerSystem.ContractsOnOffer, contracts.Count);
            var c = contracts[0];
            double dirty = sim.crime.Dirty, total = sim.economy.TotalMoney();
            Assert.IsTrue(pc.TakeContract(c, home).success);
            Assert.AreEqual(ComputerSystem.ContractsOnOffer - 1, pc.Contracts().Count);
            var h = pc.Hack;
            Assert.AreEqual(c.id, h.contractId);
            Type(sim, h.secret);
            Assert.IsTrue(pc.Submit().success);
            Assert.AreEqual(dirty + Math.Round(sim.economy.Price(c.pay)), sim.crime.Dirty, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Greater(sim.state.crime.trace, 0);
            Assert.IsTrue(sim.state.crime.cases.Exists(k => k.cyber), "a job for somebody else is still a crime");
        }

        [Test]
        public void TheAnonymousMarketDeliversToAPickupPointAndTheParcelMayBeWatched()
        {
            var sim = Owner(out string home);
            var pc = sim.computer;
            var p = sim.Player;
            p.skills["programacao"] = 40;
            sim.economy.Transfer(sim.state.economy.worldAccountId, p.accountId, 5000, "Teste");
            var kit = sim.content.market.Find(m => m.id == "kit");
            var gun = sim.content.market.Find(m => m.id == "arma");
            var lot = sim.content.market.Find(m => m.id == "lote");
            var net = sim.content.market.Find(m => m.id == "rede");
            Assert.IsTrue(pc.MarketPage(home).items.Exists(i => i.title.StartsWith(gun.name)));

            // Without covering one's steps a purchase leaves a trail; with the anonymous network it does not.
            double total = sim.economy.TotalMoney(), money = sim.PlayerMoney;
            float trace = sim.state.crime.trace;
            var r = pc.Order(kit, home);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(money - pc.MarketPrice(kit), sim.PlayerMoney, 0.01);
            Assert.Greater(sim.state.crime.trace, trace);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsFalse(pc.Order(kit, home).success, "already on its way");
            Assert.IsTrue(pc.Order(net, home).success);
            Assert.IsTrue(sim.crime.Anonymous);
            trace = sim.state.crime.trace;
            Assert.IsTrue(pc.Order(gun, home).success);
            Assert.AreEqual(trace, sim.state.crime.trace, 0.001);
            Assert.IsTrue(pc.Order(lot, home).success);
            Assert.AreEqual(3, pc.Orders.Count);

            // It arrives days later at a depot or terminal of the town.
            var order = pc.Orders.Find(o => o.marketId == "kit");
            Assert.AreEqual(sim.Today + kit.days, order.arriveDay);
            Assert.Contains(sim.content.places[order.pickup].type, sim.content.crime.pickups);
            Assert.AreEqual(sim.content.world.startDistrict, sim.world.DistrictOf(order.pickup));
            Assert.IsFalse(pc.Collect(order, 0.999f).success, "not there yet");
            Assert.IsFalse(sim.interactions.GetOptions(InteractionTarget.Place(order.pickup)).Exists(o => o.id == "parcel"));
            TestSupport.LiveDays(sim, 4);
            Assume.That(!sim.state.crime.warrant && !sim.state.crime.jailPending);
            Assert.IsTrue(sim.interactions.GetOptions(InteractionTarget.Place(order.pickup)).Exists(o => o.id == "parcel"));
            Assert.That(sim.crime.ParcelRisk(order.pickup), Is.InRange(0.02f, 0.6f));

            // Nobody watching: the tools make locks easier.
            var burglary = sim.content.crime.crimes.Find(c => c.id == "arrombamento");
            var house = sim.content.placeList.Find(x => x.type == "home" && x.id != home && !x.offMap);
            float chance = sim.crime.Chance(burglary, house.id);
            Assert.IsTrue(pc.Collect(order, 0.999f).success);
            Assert.IsTrue(p.HasItem("kit_arrombamento"));
            Assert.Greater(sim.crime.Chance(burglary, house.id), chance);

            // The merchandise becomes goods to sell on, worth more than it cost.
            double goods = sim.state.crime.goods;
            var lotOrder = pc.Orders.Find(o => o.marketId == "lote");
            Assert.IsTrue(pc.Collect(lotOrder, 0.999f).success);
            Assert.AreEqual(goods + lotOrder.paid * lot.value, sim.state.crime.goods, 0.01);

            // Somebody watching: the parcel is lost, and a weapon means an arrest.
            var gunOrder = pc.Orders.Find(o => o.marketId == "arma");
            int arrests = sim.state.crime.arrests;
            var caught = pc.Collect(gunOrder, 0f);
            Assert.IsTrue(caught.success);
            Assert.IsFalse(p.HasItem("arma"));
            Assert.AreEqual(0, pc.Orders.Count);
            Assert.IsTrue(sim.state.crime.cases.Exists(k => k.crimeId == "contrabando") || sim.state.crime.arrests > arrests || sim.state.crime.jailPending || sim.state.crime.warrant);
        }

        [Test]
        public void ALockHalfPickedSurvivesASave()
        {
            var sim = Owner(out string home);
            sim.Player.skills["programacao"] = 50;
            var crime = sim.content.crime.crimes.Find(c => c.kind == "cyber" && c.severity == 3);
            Assert.IsTrue(sim.computer.StartHack(crime, home).success);
            var h = sim.computer.Hack;
            Type(sim, Wrong(h));
            sim.computer.Submit();
            sim.computer.Press(h.secret[0]);
            var kit = sim.content.market.Find(m => m.id == "kit");
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var again = loaded.computer.Hack;
            Assert.IsNotNull(again);
            CollectionAssert.AreEqual(h.secret, again.secret);
            Assert.AreEqual(h.attemptsLeft, again.attemptsLeft);
            Assert.AreEqual(1, again.guess.Count);
            Assert.AreEqual(1, again.history.Count);
            // The same answer ends it the same way in both.
            foreach (var s in new[] { sim, loaded })
            {
                s.computer.Erase();
                Type(s, s.computer.Hack.secret);
                Assert.IsTrue(s.computer.Submit().success);
            }
            TestSupport.LiveDays(sim, 20);
            TestSupport.LiveDays(loaded, 20);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded));
        }
    }
}
