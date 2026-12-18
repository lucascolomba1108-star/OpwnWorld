using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Planned robberies, the exchange of fire and the getaway: rules, endings and the money that changes hands.</summary>
    [TestFixture]
    public class HeistTests
    {
        static Simulation Adult(long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 24);
            Assert.IsFalse(sim.state.meta.gameOver);
            var s = sim.state.crime;
            s.heat = 0; s.trace = 0; s.cases.Clear(); s.warrant = false; s.jailPending = false; s.serving = false; s.hotCar = 0; s.goods = 0;
            sim.state.garage.vehicles.Clear();
            Fresh(sim);
            return sim;
        }

        static void Fresh(Simulation sim)
        {
            var p = sim.Player;
            p.needs.energy = 90; p.needs.satiety = 85; p.needs.health = 90; p.needs.hygiene = 80;
        }

        static void GoTo(Simulation sim, int minuteOfDay)
        {
            long target = sim.Today * GameCalendar.MinutesPerDay + minuteOfDay;
            if (target <= sim.Now) target += GameCalendar.MinutesPerDay;
            int guard = 0;
            while (sim.Now < target && guard++ < 5000 && !sim.state.meta.gameOver)
            {
                Fresh(sim);
                sim.time.Advance((int)Math.Min(60, target - sim.Now), sim.content.activities["rest"]);
                TestSupport.ResolvePending(sim);
            }
            Fresh(sim);
        }

        static string Place(Simulation sim, string type) => sim.content.placeList.Find(p => p.type == type && !p.offMap && sim.BusinessAt(p.id) != null).id;

        /// <summary>Somebody with a name, a gun, the tools and the place known.</summary>
        static HeistDef Ready(Simulation sim, string type, out string place, float rep = 200)
        {
            place = Place(sim, type);
            var h = sim.crime.HeistAt(place);
            Assert.IsNotNull(h);
            sim.state.crime.rep = rep;
            sim.state.crime.crimes = Math.Max(1, sim.state.crime.crimes);
            sim.Player.items["arma"] = 1;
            sim.Player.items["kit_arrombamento"] = 1;
            sim.crime.PlanOf(place, true).intel = 100;
            return h;
        }

        static void Crew(Simulation sim, HeistDef h, string place, int count)
        {
            int added = 0;
            foreach (var role in sim.content.heists.roles)
            {
                if (added >= count) break;
                var offers = sim.crime.Candidates(place, role);
                Assert.AreEqual(CrimeSystem.CrewOffers, offers.Count);
                Assert.IsTrue(sim.crime.Hire(h, place, offers[0]).success);
                added++;
            }
        }

        static bool Arrested(Simulation sim)
        {
            var s = sim.state.crime;
            return s.warrant || s.jailPending || s.serving || s.record.Count > 0;
        }

        [Test]
        public void TheContentIsComplete()
        {
            var db = TestSupport.Content();
            Assert.AreEqual(3, db.heists.heists.Count);
            Assert.GreaterOrEqual(db.heists.segments.Count, 6);
            Assert.GreaterOrEqual(db.heists.roles.Count, 4);
            foreach (var h in db.heists.heists)
                Assert.IsTrue(db.placeList.Exists(p => h.places.Contains(p.type) && !p.offMap), h.id + " has a place on the map");
            foreach (string item in new[] { "arma", "kit_arrombamento" }) Assert.IsTrue(db.items.ContainsKey(item));
        }

        [Test]
        public void ARobberyIsOnlyShownToSomebodyAlreadyOutsideTheLaw()
        {
            var sim = Adult();
            string bank = Place(sim, "bank");
            GoTo(sim, 11 * 60);
            sim.state.crime.crimes = 0; sim.state.crime.rep = 0; sim.state.crime.member = false;
            Assert.IsNull(sim.interactions.GetOptions(InteractionTarget.Place(bank)).Find(o => o.id == "heist"));
            sim.state.crime.rep = 5;
            var option = sim.interactions.GetOptions(InteractionTarget.Place(bank)).Find(o => o.id == "heist");
            Assert.IsNotNull(option);
            var page = option.page();
            Assert.IsTrue(page.items.Exists(i => i.title == "O que você sabe"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Seguranças" && i.value == "?"), "nothing is known before looking");
            Assert.IsTrue(page.items.Exists(i => i.title == "De dia, armado" && !i.enabled));
        }

        [Test]
        public void WatchingThePlaceTeachesItAndWorkingThereTeachesMore()
        {
            var sim = Adult();
            string shop = Place(sim, "jewelry");
            var h = sim.crime.HeistAt(shop);
            sim.state.crime.rep = 50;
            GoTo(sim, 11 * 60);
            Assert.AreEqual(0, sim.crime.Intel(shop));
            long before = sim.Now;
            var r = sim.crime.Study(h, shop);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(before + CrimeSystem.StudyMinutes, sim.Now);
            float once = sim.crime.Intel(shop);
            Assert.Greater(once, 15);
            int visits = 1;
            while (sim.crime.Intel(shop) < 100 && visits++ < 12) { Fresh(sim); Assert.IsTrue(sim.crime.Study(h, shop).success); }
            Assert.AreEqual(100, sim.crime.Intel(shop));
            Assert.Greater(visits, 2, "one look is not enough");
            Assert.IsFalse(sim.crime.CanStudy(h, shop, out _));

            // At night the shop is shut: there is nothing to watch.
            string other = sim.content.placeList.Find(p => p.type == "jewelry" && p.id != shop && !p.offMap)?.id;
            if (other != null)
            {
                GoTo(sim, 23 * 60);
                Assert.IsFalse(sim.crime.CanStudy(sim.crime.HeistAt(other), other, out string why));
                StringAssert.Contains("fechado", why);
            }

            // Somebody on the payroll knows the house.
            string bank = Place(sim, "bank");
            Assert.AreEqual(0, sim.crime.Intel(bank));
            sim.Player.job = new JobState { professionId = "bancario", businessId = sim.BusinessAt(bank).id };
            Assert.AreEqual(CrimeSystem.InsiderIntel, sim.crime.Intel(bank));
        }

        [Test]
        public void GoingInAsksForANameTheKnowledgeTheToolsAndTheHour()
        {
            var sim = Adult();
            var h = Ready(sim, "bank", out string bank);
            GoTo(sim, 11 * 60);
            var s = sim.state.crime;

            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out string why));
            StringAssert.Contains("grupo", why);
            Crew(sim, h, bank, 1);
            Assert.IsTrue(sim.crime.CanStart(h, bank, "armed", out why), why);

            s.rep = h.minRep - 1;
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out why));
            StringAssert.Contains("nome na rua", why);
            s.rep = 200;

            sim.crime.PlanOf(bank).intel = h.intelNeeded - 1;
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out why));
            StringAssert.Contains("conhece pouco", why);
            sim.crime.PlanOf(bank).intel = 100;

            sim.Player.items.Remove("arma");
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out why));
            StringAssert.Contains("arma", why);
            sim.Player.items["arma"] = 1;

            Assert.IsFalse(sim.crime.CanStart(h, bank, "quiet", out why));
            StringAssert.Contains("madrugada", why);
            GoTo(sim, 23 * 60);
            Assert.IsTrue(sim.crime.CanStart(h, bank, "quiet", out why), why);
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out why), "the bank is shut at night");
            sim.Player.items.Remove("kit_arrombamento");
            Assert.IsFalse(sim.crime.CanStart(h, bank, "quiet", out why));
            StringAssert.Contains("kit", why);
        }

        [Test]
        public void TheGroupIsMadeOfRealPeopleWhoFollowAName()
        {
            var sim = Adult();
            var h = Ready(sim, "bank", out string bank);
            var role = sim.crime.Role("motorista");
            var offers = sim.crime.Candidates(bank, role);
            Assert.AreEqual(CrimeSystem.CrewOffers, offers.Count);
            foreach (var m in offers)
            {
                var npc = sim.GetCharacter(m.npcId);
                Assert.IsNotNull(npc);
                Assert.IsTrue(npc.alive);
                Assert.AreNotEqual(sim.Player.householdId, npc.householdId);
                Assert.GreaterOrEqual(npc.AgeYears(sim.Today), 18);
                Assert.That(m.level, Is.InRange(25f, 100f));
                Assert.That(m.share, Is.InRange(0.05f, 0.25f));
            }
            var again = sim.crime.Candidates(bank, role);
            for (int i = 0; i < offers.Count; i++) Assert.AreEqual(offers[i].npcId, again[i].npcId, "the same people all season");

            // The best do not follow a nobody.
            var best = offers[0];
            foreach (var m in offers) if (m.level > best.level) best = m;
            sim.state.crime.rep = CrimeSystem.RepFor(best.level) - 1;
            if (CrimeSystem.RepFor(best.level) > 0)
            {
                Assert.IsFalse(sim.crime.CanHire(h, bank, best, out string why));
                StringAssert.Contains("nome", why);
            }
            sim.state.crime.rep = 200;
            Assert.IsTrue(sim.crime.Hire(h, bank, best).success);
            Assert.IsFalse(sim.crime.CanHire(h, bank, offers[0] == best ? offers[1] : offers[0], out _), "one driver is enough");
            Assert.IsFalse(sim.crime.Candidates(bank, sim.crime.Role("tecnico")).Exists(m => m.npcId == best.npcId), "nobody does two jobs");
            Assert.IsTrue(sim.crime.Dismiss(bank, best.npcId).success);
            Assert.AreEqual(0, sim.crime.PlanOf(bank).crew.Count);

            // The phone keeps track of what is being planned.
            var app = sim.crime.Page();
            Assert.IsTrue(app.items.Exists(i => i.title == "Planos"));
            Assert.IsTrue(app.items.Exists(i => i.title == sim.content.PlaceName(bank)));
        }

        [Test]
        public void LeavingEarlyIsWalkingOutAndNothingIsLostOnTheWay()
        {
            var sim = Adult();
            var h = Ready(sim, "jewelry", out string shop);
            GoTo(sim, 11 * 60);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.crime.Start(h, shop, "armed").success);
            var op = sim.crime.Heist;
            Assert.IsNotNull(op);
            Assert.IsTrue(sim.crime.Busy);
            Assert.AreEqual("entry", op.phase);
            Assert.Greater(op.haul, 0);
            Assert.That(sim.crime.EntryOdds(0), Is.InRange(0.08f, 0.95f));

            // While it lasts, the place offers nothing else.
            var options = sim.interactions.GetOptions(InteractionTarget.Place(shop));
            Assert.IsNotNull(options.Find(o => o.id == "operation"));
            Assert.IsNull(options.Find(o => o.id == "heist"));
            Assert.IsFalse(sim.crime.CanStart(h, shop, "armed", out _));

            Assert.IsTrue(sim.crime.Enter(0).success);
            if (sim.crime.Heist == null || sim.crime.Heist.phase != "inside") Assert.Inconclusive("the way in went wrong on this seed");
            op.alarm = 5;
            Assert.IsTrue(sim.crime.Grab().success);
            Assert.Greater(op.bagged, 0);
            op.alarm = 5;
            while (op.bagged < sim.crime.GrabCap(op) - 0.001f) { op.alarm = 5; Assert.IsTrue(sim.crime.Grab().success); }
            if (!op.vaultOpen) Assert.IsFalse(sim.crime.Grab().success, "the rest is in the vault");
            op.alarm = 5;
            float bagged = op.bagged;
            double haul = op.haul;

            var page = sim.crime.OperationPage();
            Assert.IsTrue(page.items.Exists(i => i.title == "Alarme"));
            Assert.IsTrue(page.items.Exists(i => i.title == "Sair agora"));

            var r = sim.crime.WalkOut();
            Assert.IsTrue(r.success, r.message);
            Assert.IsFalse(sim.crime.Busy);
            Assert.AreEqual(haul * bagged, sim.state.crime.goods, 1.0, "alone, all of it is the player's");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "pieces are not money until somebody buys them");
            var k = sim.state.crime.cases.Find(c => c.crimeId == "assalto_" + h.id);
            Assert.IsNotNull(k);
            Assert.Less(k.evidence, 40, "a clean job by somebody who knew the place leaves little");
            Assert.IsFalse(Arrested(sim));
            Assert.Greater(sim.state.crime.heat, 0);
            Assert.AreEqual(h.cooldownDays, sim.crime.CooldownLeft(h, shop));
            Assert.AreEqual(0, sim.crime.Intel(shop), "what was known is worth nothing now");
            Assert.IsFalse(sim.crime.CanStart(h, shop, "armed", out string why));
            StringAssert.Contains("polícia", why);
            Assert.AreNotEqual("", sim.crime.LastOperation);
            Assert.AreEqual("Acabou", sim.crime.OperationPage().title);
        }

        [Test]
        public void TheBanksMoneyIsSharedWithTheGroupAndNoneIsMade()
        {
            var sim = Adult();
            var h = Ready(sim, "bank", out string bank);
            GoTo(sim, 11 * 60);
            Crew(sim, h, bank, 2);
            var crew = new List<CrewMember>(sim.crime.PlanOf(bank).crew);
            var biz = sim.BusinessAt(bank);
            double total = sim.economy.TotalMoney();
            double bankBefore = sim.GetAccount(biz.accountId).balance;
            double stash = sim.crime.Dirty;
            var before = new Dictionary<string, double>();
            foreach (var m in crew) before[m.npcId] = sim.GetAccount(sim.GetCharacter(m.npcId).accountId).balance;

            Assert.IsTrue(sim.crime.Start(h, bank, "armed").success);
            var op = sim.crime.Heist;
            Assert.LessOrEqual(op.haul, bankBefore * h.share + 0.01, "no more than the branch keeps");
            op.phase = "inside"; op.vaultOpen = true; op.bagged = 1f; op.alarm = 10;
            Assert.IsTrue(sim.crime.WalkOut().success);

            double mine = sim.crime.Dirty - stash;
            double theirs = 0;
            foreach (var m in crew)
            {
                double got = sim.GetAccount(sim.GetCharacter(m.npcId).accountId).balance - before[m.npcId];
                Assert.Greater(got, 0, m.name + " was paid");
                theirs += got;
            }
            Assert.Greater(mine, theirs, "the one who planned it keeps most");
            Assert.AreEqual(op.haul, mine + theirs, 0.5);
            Assert.AreEqual(bankBefore - op.haul, sim.GetAccount(biz.accountId).balance, 0.5);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.AreEqual(0, sim.crime.PlanOf(bank).crew.Count, "the group breaks up afterwards");
        }

        [Test]
        public void StayingTooLongBringsThePoliceAndGivingUpLosesEverything()
        {
            var sim = Adult();
            var h = Ready(sim, "jewelry", out string shop);
            GoTo(sim, 11 * 60);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.crime.Start(h, shop, "armed").success);
            var op = sim.crime.Heist;
            op.phase = "inside"; op.guardsDown = true; op.bagged = 0.3f; op.alarm = 99.5f;
            Assert.IsTrue(sim.crime.Vault().success);
            Assert.AreEqual("police", op.phase);
            Assert.AreEqual(100, op.alarm);
            Assert.IsFalse(sim.crime.Grab().success, "there is no more time for that");
            Assert.IsFalse(sim.crime.WalkOut().success);
            var page = sim.crime.OperationPage();
            Assert.IsTrue(page.items.Exists(i => i.title == "Sair atirando" && i.enabled));
            Assert.IsTrue(page.items.Exists(i => i.title == "Largar tudo e se render"));

            sim.crime.Corner("surrender");
            Assert.IsFalse(sim.crime.Busy);
            Assert.IsTrue(Arrested(sim));
            Assert.AreEqual(0, sim.state.crime.goods, "what was in the bag never left the shop");
            Assert.IsFalse(sim.Player.HasItem("arma"), "the gun is taken");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            TestSupport.ResolvePending(sim);
            Assert.Greater(sim.state.crime.record.Count + (sim.state.crime.serving || sim.state.crime.jailPending ? 1 : 0), 0);
        }

        [Test]
        public void AnExchangeOfFireIsDecidedRoundByRound()
        {
            var sim = Adult();
            var h = Ready(sim, "jewelry", out string shop);
            GoTo(sim, 11 * 60);
            Assert.IsTrue(sim.crime.Start(h, shop, "armed").success);
            var op = sim.crime.Heist;
            op.phase = "police"; op.alarm = 100; op.bagged = 0.4f;
            Assert.IsTrue(sim.crime.Corner("fight").success);
            var f = sim.crime.Fight;
            Assert.IsNotNull(f);
            Assert.IsTrue(op.shots);
            Assert.AreEqual("Troca de tiros", sim.crime.OperationPage().title);

            // Cover lowers the risk; skill raises the aim; pressure lowers the odds of getting out.
            float exposed = sim.crime.HitRisk();
            Assert.Less(sim.crime.HitRisk(0.4f), exposed);
            float aim = sim.crime.ShootOdds();
            sim.Player.skills["seguranca"] = 90;
            Assert.Greater(sim.crime.ShootOdds(), aim);
            float way = sim.crime.RunOdds();
            f.pressure += 40;
            Assert.Less(sim.crime.RunOdds(), way);
            Assert.Greater(sim.crime.HitRisk(), exposed);

            // Keeping one's head down: safer, and more of them arrive.
            float pressure = f.pressure, cover = f.cover;
            Assert.IsTrue(sim.crime.FightCover().success);
            Assert.Greater(f.cover, cover);
            Assert.Greater(f.pressure, pressure);
            Assert.AreEqual(1, f.round);

            // A good shot against few: the way opens and the getaway begins, with the people hit on the account.
            f.pressure = 12;
            int guard = 0;
            while (sim.crime.Fight != null && guard++ < 30) { Fresh(sim); f.pressure = Math.Min(f.pressure, 12); sim.crime.FightShoot(); }
            Assert.IsNull(sim.crime.Fight);
            Assert.IsNotNull(sim.crime.Chase, "the way is open: now it is running");
            Assert.Greater(op.hits, 0);
            Assert.AreEqual("Fuga", sim.crime.OperationPage().title);
        }

        [Test]
        public void FightingOnBadlyHurtCanBeTheEnd()
        {
            int dead = 0, alive = 0;
            for (long seed = 1; seed <= 6; seed++)
            {
                var sim = Adult(40 + seed);
                var h = Ready(sim, "jewelry", out string shop);
                GoTo(sim, 11 * 60);
                Assert.IsTrue(sim.crime.Start(h, shop, "armed").success);
                sim.crime.Heist.phase = "police";
                sim.crime.Corner("fight");
                var f = sim.crime.Fight;
                f.critical = true; f.cover = 0;
                int guard = 0;
                while (sim.crime.Fight != null && guard++ < 60) { f.pressure = 400; sim.crime.FightCover(); }
                Assert.IsNull(sim.crime.Fight);
                Assert.IsFalse(sim.crime.Busy);
                if (sim.state.meta.gameOver) { dead++; Assert.IsTrue(sim.state.emergency.funeral); StringAssert.Contains("troca de tiros", sim.state.meta.causeOfDeath); }
                else { alive++; Assert.IsTrue(Arrested(sim), "the one who falls is taken"); }
            }
            Assert.Greater(dead, 0, "it can kill");
            Assert.AreEqual(6, dead + alive);
        }

        [Test]
        public void AGetawayIsWonByDistanceOrByDisappearing()
        {
            var sim = Adult();
            var h = Ready(sim, "jewelry", out string shop);
            GoTo(sim, 11 * 60);
            Assert.IsTrue(sim.crime.Start(h, shop, "armed").success);
            var op = sim.crime.Heist;
            op.phase = "inside"; op.bagged = 0.5f; op.alarm = 80;
            Assert.IsTrue(sim.crime.WalkOut().success);
            var c = sim.crime.Chase;
            Assert.IsNotNull(c, "too late to walk: it is a getaway");
            Assert.AreEqual("foot", c.ride);
            Assert.IsNotNull(sim.crime.Segment(c.segment));
            Assert.That(c.lead, Is.InRange(30f, 70f));
            var page = sim.crime.OperationPage();
            Assert.AreEqual("Fuga", page.title);
            Assert.IsTrue(page.items.Exists(i => i.title == "Fôlego"));

            // Disappearing needs distance.
            c.lead = 40;
            Assert.IsFalse(sim.crime.ChaseVanish().success);
            c.lead = 90;
            float far = sim.crime.VanishOdds();
            c.lead = 62;
            Assert.Less(sim.crime.VanishOdds(), far);

            // Far enough ahead, the stretch ends it.
            c.lead = 99; sim.Player.attr.fitness = 100;
            int guard = 0;
            while (sim.crime.Chase != null && guard++ < 40) { c.lead = Math.Max(c.lead, 99); c.damage = 0; sim.crime.ChaseFast(); }
            Assert.IsFalse(sim.crime.Busy);
            Assert.IsFalse(Arrested(sim));
            Assert.Greater(sim.state.crime.goods, 0);
            var k = sim.state.crime.cases.Find(x => x.crimeId == "assalto_" + h.id);
            Assert.IsNotNull(k);
        }

        [Test]
        public void TheCarCountsAndSoDoesWhoseItIs()
        {
            var sim = Adult();
            var h = Ready(sim, "jewelry", out string shop);
            GoTo(sim, 11 * 60);

            // On foot, in a stolen car, in one's own.
            sim.crime.StartChase(50, "teste");
            float foot = sim.crime.Chase.power;
            Assert.AreEqual("foot", sim.crime.Chase.ride);
            sim.crime.ChaseGiveUp();
            TestSupport.ResolvePending(sim);
            var s = sim.state.crime;
            s.warrant = false; s.jailPending = false; s.serving = false; s.cases.Clear(); s.record.Clear(); s.surrendered = false;
            sim.Player.items["arma"] = 1;   // taken at the arrest
            GoTo(sim, 11 * 60);

            s.hotCar = 500;
            sim.crime.StartChase(90, "teste");
            var c = sim.crime.Chase;
            Assert.AreEqual("hot", c.ride);
            Assert.Greater(c.power, foot);
            int guard = 0;
            while (sim.crime.Chase != null && guard++ < 60) { c.lead = 90; c.damage = 0; sim.crime.ChaseVanish(); }
            Assert.IsFalse(sim.crime.Busy);
            Assert.AreEqual(0, s.hotCar, "the stolen car stays in a side street");
            Assert.IsFalse(Arrested(sim));

            // One's own car: a wreck costs the car, and the arrest comes with it.
            sim.state.garage.license = true;
            sim.state.garage.vehicles.Add(new VehicleState { id = "v_test", defId = "sedan", condition = 100, fuelTrips = 5 });
            sim.state.garage.activeId = "v_test";
            Assert.IsTrue(sim.crime.Start(h, shop, "armed").success, "a second shop would do as well");
            sim.crime.Heist.phase = "inside"; sim.crime.Heist.alarm = 80; sim.crime.Heist.bagged = 0.4f;
            sim.crime.WalkOut();
            c = sim.crime.Chase;
            Assert.AreEqual("own", c.ride);
            Assert.AreEqual("v_test", c.vehicleId);
            c.damage = 99; c.lead = 50;
            guard = 0;
            while (sim.crime.Chase != null && guard++ < 60) { c.lead = 50; sim.Player.skills["direcao"] = 0; c.damage = Math.Max(c.damage, 99); sim.crime.ChaseCut(); if (sim.crime.Chase != null) sim.crime.ChaseFast(); }
            Assert.IsFalse(sim.crime.Busy);
            Assert.IsTrue(Arrested(sim));
            Assert.Less(sim.vehicles.Find("v_test").condition, 100);
            Assert.AreEqual(0, s.goods);
        }

        [Test]
        public void WalkingAwayHalfwayLeavesEverythingBehind()
        {
            var sim = Adult();
            var h = Ready(sim, "jewelry", out string shop);
            GoTo(sim, 11 * 60);
            Assert.IsTrue(sim.crime.Start(h, shop, "armed").success);
            sim.crime.Heist.phase = "inside"; sim.crime.Heist.bagged = 0.5f;
            sim.time.Advance(30, sim.content.activities["rest"]);
            Assert.IsFalse(sim.crime.Busy);
            Assert.AreEqual(0, sim.state.crime.goods);
            Assert.IsNotNull(sim.state.crime.cases.Find(x => x.crimeId == "assalto_" + h.id));
            Assert.Greater(sim.crime.CooldownLeft(h, shop), 0);
        }

        [Test]
        public void TheCentralBankTakesEverythingAndPaysFromTheReserve()
        {
            var sim = Adult();
            var h = Ready(sim, "central_bank", out string bank, 50);
            GoTo(sim, 11 * 60);
            Assert.AreEqual("banco_central", h.id);
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out string why));
            StringAssert.Contains("nome na rua", why);
            sim.state.crime.rep = 300;
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out why));
            StringAssert.Contains("grupo", why);
            Crew(sim, h, bank, 3);
            sim.crime.PlanOf(bank).intel = 90;
            Assert.IsFalse(sim.crime.CanStart(h, bank, "armed", out why));
            sim.crime.PlanOf(bank).intel = 100;
            Assert.IsTrue(sim.crime.CanStart(h, bank, "armed", out why), why);

            double total = sim.economy.TotalMoney();
            double treasury = sim.economy.Treasury.balance;
            Assert.IsTrue(sim.crime.Start(h, bank, "armed").success);
            var op = sim.crime.Heist;
            op.phase = "inside"; op.vaultOpen = true; op.bagged = 1; op.alarm = 10;
            double stash = sim.crime.Dirty;
            Assert.IsTrue(sim.crime.WalkOut().success);
            Assert.Greater(sim.crime.Dirty - stash, sim.economy.Price(h.lootMin) * 0.4);
            Assert.AreEqual(treasury - op.haul, sim.economy.Treasury.balance, 0.5);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            Assert.AreEqual(h.cooldownDays, sim.crime.CooldownLeft(h, bank));
        }

        [Test]
        public void ARobberyUnderWaySurvivesASave()
        {
            var sim = Adult();
            var h = Ready(sim, "bank", out string bank);
            GoTo(sim, 11 * 60);
            Crew(sim, h, bank, 2);
            Assert.IsTrue(sim.crime.Start(h, bank, "armed").success);
            sim.crime.Enter(0);
            if (sim.crime.Heist == null) Assert.Inconclusive("the way in ended it on this seed");
            sim.crime.Heist.phase = "police";
            sim.crime.Corner("run");
            Assert.IsNotNull(sim.crime.Chase);
            string json = SaveSerializer.ToJson(sim);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(json));
            Assert.IsTrue(loaded.crime.Busy);
            Assert.AreEqual(sim.crime.Chase.lead, loaded.crime.Chase.lead);
            Assert.AreEqual(sim.crime.Heist.crew.Count, loaded.crime.Heist.crew.Count);
            Assert.AreEqual(json, SaveSerializer.ToJson(loaded));
            Assert.AreEqual("Fuga", loaded.crime.OperationPage().title);
        }
    }
}
