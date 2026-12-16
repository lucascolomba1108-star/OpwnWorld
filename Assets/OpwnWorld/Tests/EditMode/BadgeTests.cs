using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The police from the inside: the seized-goods room, the gang, influence, protection money, suspicion and its consequences.</summary>
    public class BadgeTests
    {
        static string World(Simulation sim) => sim.state.economy.worldAccountId;

        /// <summary>An adult officer (profession "policial") on a copy of the content, so a test can bend the numbers.</summary>
        static Simulation Officer(long seed = 42, int level = 0, Action<BadgeFile> tweak = null, double money = 3000, bool hire = true)
        {
            var content = TestSupport.FreshContent();
            tweak?.Invoke(content.badge);
            var sim = Simulation.NewGame(content, new NewGameOptions { seed = seed, firstName = "Lucas", gender = Gender.Male });
            var p = sim.Player;
            p.birthDay = sim.Today - 25L * GameCalendar.DaysPerYear;
            var old = sim.HouseholdOf(p);
            if (old != null) old.memberIds.Remove(p.id);
            var h = new HouseholdState { id = sim.NewId("hh"), name = "Casa de teste", accountId = p.accountId, homePlaceId = old != null ? old.homePlaceId : "", foodStock = 6 };
            h.memberIds.Add(p.id);
            sim.Register(h);
            p.householdId = h.id;
            sim.economy.Transfer(p.accountId, World(sim), sim.PlayerMoney, "Teste");
            Assert.IsTrue(sim.economy.Transfer(World(sim), p.accountId, money, "Teste"));
            if (hire) sim.career.Hire(p, sim.BusinessAt(sim.content.crime.station), sim.content.professions["policial"], level, false, false);
            return sim;
        }

        /// <summary>Every roll of the player's actions goes the player's way (or never does).</summary>
        static void Sure(BadgeFile b) { b.minOdds = 1f; b.maxOdds = 1f; }
        static void Never(BadgeFile b) { b.minOdds = 0f; b.maxOdds = 0f; }

        static BadgeState Bd(Simulation sim) => sim.state.crime.badge;
        static string Station(Simulation sim) => sim.content.crime.station;
        static string Hideout(Simulation sim) => sim.content.crime.hideout;
        static void AssertConserved(Simulation sim, double before) => Assert.AreEqual(before, sim.economy.TotalMoney(), 0.5, "money only moves between accounts");

        static void Gangster(Simulation sim, int rank)
        {
            var s = sim.state.crime;
            s.member = true; s.rank = rank; s.rep = 80;
        }

        // ---------------------------------------------------------------------------------------------- who sees what

        [Test]
        public void The_option_at_the_station_only_appears_to_an_officer()
        {
            var civil = Officer(hire: false);
            Assert.IsFalse(civil.crime.OnTheForce);
            Assert.IsNull(civil.interactions.GetOptions(InteractionTarget.Place(Station(civil))).Find(o => o.id == "badge"));
            Assert.IsNull(civil.interactions.GetOptions(InteractionTarget.Place(Hideout(civil))).Find(o => o.id == "badge"));

            var sim = Officer();
            Assert.IsTrue(sim.crime.OnTheForce);
            var opt = sim.interactions.GetOptions(InteractionTarget.Place(Station(sim))).Find(o => o.id == "badge");
            Assert.IsNotNull(opt);
            Assert.IsNotNull(opt.page);
            var page = opt.page();
            Assert.IsTrue(page.items.Exists(i => i.kind == UiKind.Button && i.title == "Desviar armas do depósito"));
            Assert.IsNotNull(sim.interactions.GetOptions(InteractionTarget.Place(Hideout(sim))).Find(o => o.id == "badge"), "selling is done at the hideout");
        }

        [Test]
        public void Gang_members_from_the_second_rank_see_the_trade_at_the_hideout()
        {
            var sim = Officer(hire: false);
            Gangster(sim, 1);
            Assert.IsNull(sim.interactions.GetOptions(InteractionTarget.Place(Hideout(sim))).Find(o => o.id == "badge"), "a messenger is too low");
            Gangster(sim, 2);
            var opt = sim.interactions.GetOptions(InteractionTarget.Place(Hideout(sim))).Find(o => o.id == "badge");
            Assert.IsNotNull(opt);
            Assert.IsTrue(opt.page().items.Exists(i => i.title == "Comprar uma arma desviada"));
            Assert.IsNull(sim.interactions.GetOptions(InteractionTarget.Place(Station(sim))).Find(o => o.id == "badge"), "the station's screen is for officers");
        }

        // ---------------------------------------------------------------------------------------------- the seized-goods room

        [Test]
        public void Taking_a_weapon_works_and_the_room_shrinks()
        {
            var sim = Officer(tweak: Sure);
            var b = Bd(sim);
            int depot = sim.crime.Depot;
            var r = sim.crime.TakeWeapon();
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(1, b.guns);
            Assert.AreEqual(depot - 1, sim.crime.Depot);
            Assert.AreEqual(sim.content.badge.takeOkSusp, b.suspicion, 0.01f);
            Assert.IsFalse(b.inquiry);
        }

        [Test]
        public void Failing_to_take_a_weapon_raises_suspicion_a_lot_and_a_bad_failure_opens_the_inquiry()
        {
            var sim = Officer(tweak: b => { Never(b); b.badFail = 0f; });
            var r = sim.crime.TakeWeapon();
            Assert.IsTrue(r.success);   // the action happened; the outcome is the failure
            Assert.AreEqual(0, Bd(sim).guns);
            Assert.AreEqual(sim.content.badge.takeFailSusp, Bd(sim).suspicion, 0.01f);
            Assert.IsFalse(Bd(sim).inquiry);

            var bad = Officer(tweak: b => { Never(b); b.badFail = 1f; });
            bad.crime.TakeWeapon();
            Assert.IsTrue(Bd(bad).inquiry, "a bad failure opens the inquiry");
            Assert.IsTrue(bad.events.HasPending);
        }

        [Test]
        public void The_room_is_limited_and_refills_every_week()
        {
            var sim = Officer(tweak: Sure);
            var b = Bd(sim);
            b.depot = 1;
            Assert.IsTrue(sim.crime.TakeWeapon().success);
            var again = sim.crime.TakeWeapon();
            Assert.IsFalse(again.success, "the room is empty");
            Assert.AreEqual(1, b.guns);

            sim.state.crime.gangHeat = 0;
            long day = sim.Today;
            int total = 0;
            for (int w = 0; w < 10; w++) { int before = sim.crime.Depot; sim.crime.BadgeWeek(day + 7 * w); total += sim.crime.Depot - before; }
            Assert.Greater(total, 0, "it fills again");
            Assert.LessOrEqual(sim.crime.Depot, sim.content.badge.depotMax);

            // More pressure on the gang, more seized weapons.
            int low = 0, high = 0;
            for (int w = 0; w < 200; w++)
            {
                var a = Officer(tweak: Sure, hire: false); a.state.crime.gangHeat = 0; Bd(a).depot = 0; a.crime.BadgeWeek(1000 + w); low += a.crime.Depot;
                var c = Officer(tweak: Sure, hire: false); c.state.crime.gangHeat = 100; Bd(c).depot = 0; c.crime.BadgeWeek(1000 + w); high += c.crime.Depot;
            }
            Assert.Greater(high, low);
        }

        [Test]
        public void The_weapons_held_are_capped()
        {
            var sim = Officer(tweak: Sure);
            for (int i = 0; i < 10; i++) sim.crime.TakeWeapon();
            Assert.AreEqual(sim.content.badge.gunsMax, Bd(sim).guns);
        }

        // ---------------------------------------------------------------------------------------------- selling

        [Test]
        public void Selling_to_the_gang_moves_money_and_raises_name_and_suspicion()
        {
            var sim = Officer(tweak: Sure);
            var b = Bd(sim);
            b.guns = 2;
            sim.economy.Transfer(World(sim), sim.crime.Gang.id, 2000, "Teste");
            double total = sim.economy.TotalMoney();
            double gang = sim.crime.Gang.balance, dirty = sim.crime.Dirty;
            float rep = sim.state.crime.rep;
            var r = sim.crime.SellWeapons(Hideout(sim));
            Assert.IsTrue(r.success, r.message);
            AssertConserved(sim, total);
            Assert.AreEqual(0, b.guns);
            Assert.AreEqual(2, b.sold);
            Assert.AreEqual(2, b.gangGuns, "the gang keeps what it bought");
            double paid = 2 * sim.crime.WeaponPrice;
            Assert.AreEqual(gang - paid, sim.crime.Gang.balance, 0.01);
            Assert.AreEqual(dirty + paid, sim.crime.Dirty, 0.01);
            Assert.Greater(sim.state.crime.rep, rep);
            Assert.Greater(b.suspicion, 4f);
        }

        [Test]
        public void Selling_needs_the_hideout_weapons_and_a_gang_with_money()
        {
            var sim = Officer(tweak: Sure);
            Assert.IsFalse(sim.crime.SellWeapons(Hideout(sim)).success, "nothing to sell");
            Bd(sim).guns = 1;
            Assert.IsFalse(sim.crime.SellWeapons(Station(sim)).success, "not at the station");
            var broke = sim.crime.Gang;
            sim.economy.TransferUpTo(broke.id, World(sim), broke.balance, "Teste");
            Assert.IsFalse(sim.crime.SellWeapons(Hideout(sim)).success, "the gang has no cash");
            Assert.AreEqual(1, Bd(sim).guns);
        }

        [Test]
        public void An_officer_can_keep_a_weapon_as_an_item()
        {
            var sim = Officer(tweak: Sure);
            Bd(sim).guns = 1;
            Assert.IsTrue(sim.crime.KeepWeapon().success);
            Assert.AreEqual(1, sim.Player.ItemCount("arma"));
            Assert.AreEqual(0, Bd(sim).guns);
            Assert.IsFalse(sim.crime.KeepWeapon().success);
        }

        // ---------------------------------------------------------------------------------------------- the criminal's side

        [Test]
        public void A_gang_member_buys_a_diverted_weapon_cheaper_than_the_market()
        {
            var sim = Officer(hire: false);
            Gangster(sim, 2);
            Assert.IsFalse(sim.crime.BuyGun().success, "no stock");
            Bd(sim).gangGuns = 2;
            double market = sim.economy.Price(sim.content.items["arma"].price);
            Assert.Less(sim.crime.GangWeaponPrice, market);
            double total = sim.economy.TotalMoney(), gang = sim.crime.Gang.balance;
            var r = sim.crime.BuyGun();
            Assert.IsTrue(r.success, r.message);
            AssertConserved(sim, total);
            Assert.AreEqual(1, sim.Player.ItemCount("arma"));
            Assert.AreEqual(1, Bd(sim).gangGuns);
            Assert.AreEqual(gang + sim.crime.GangWeaponPrice, sim.crime.Gang.balance, 0.01);

            var low = Officer(hire: false);
            Gangster(low, 1);
            Bd(low).gangGuns = 2;
            Assert.IsFalse(low.crime.BuyGun().success, "a messenger is too low");
        }

        [Test]
        public void The_arms_run_pays_when_it_goes_well_and_is_a_serious_case_when_it_does_not()
        {
            int delivered = 0, caught = 0;
            for (long seed = 1; seed <= 40 && (delivered == 0 || caught == 0); seed++)
            {
                var sim = Officer(seed, hire: false);
                Gangster(sim, 2);
                var s = sim.state.crime;
                Assert.IsTrue(sim.crime.TakeArmsJob().success);
                Assert.IsFalse(sim.crime.TakeArmsJob().success, "one run at a time");
                Assert.AreEqual(Station(sim), Bd(sim).armsRun.pickup);
                var opt = sim.interactions.GetOptions(InteractionTarget.Place(Station(sim))).Find(o => o.id == "badge_pickup");
                Assert.IsNotNull(opt, "the pick-up is offered at the station");
                sim.economy.Transfer(World(sim), sim.crime.Gang.id, 1000, "Teste");
                double total = sim.economy.TotalMoney(), dirty = sim.crime.Dirty;
                int guns = Bd(sim).gangGuns;
                sim.crime.PickUpArms();
                if (s.cases.Exists(k => k.crimeId == "armas_policia"))
                {
                    caught++;
                    var k = s.cases.Find(c => c.crimeId == "armas_policia");
                    Assert.AreEqual(4, k.severity);
                    Assert.IsTrue(s.arrests > 0 || s.warrant || s.jailPending || s.serving || s.record.Count > 0, "arrested");
                    continue;
                }
                Assert.IsTrue(Bd(sim).armsRun.carrying);
                var r = sim.crime.DeliverArms();
                Assert.IsTrue(r.success, r.message);
                AssertConserved(sim, total);
                Assert.Greater(sim.crime.Dirty, dirty, "the gang paid");
                Assert.AreEqual(guns + sim.content.badge.runGuns, Bd(sim).gangGuns);
                Assert.IsNull(Bd(sim).armsRun);
                delivered++;
            }
            Assert.Greater(delivered, 0);
            Assert.Greater(caught, 0);
        }

        [Test]
        public void An_arms_run_that_is_not_done_in_time_costs_name()
        {
            var sim = Officer(hire: false);
            Gangster(sim, 2);
            sim.crime.TakeArmsJob();
            float rep = sim.state.crime.rep;
            sim.crime.BadgeDay(sim.Today + sim.content.badge.runDays + 1);
            Assert.IsNull(Bd(sim).armsRun);
            Assert.Less(sim.state.crime.rep, rep);
        }

        [Test]
        public void Without_an_officer_the_gang_stock_grows_by_itself_slowly()
        {
            var sim = Officer(hire: false);
            for (int w = 0; w < 40; w++) sim.crime.BadgeWeek(2000 + 7 * w);
            Assert.Greater(Bd(sim).gangGuns, 3);
            Assert.LessOrEqual(Bd(sim).gangGuns, sim.content.badge.gangStockMax);

            var boss = Officer(tweak: Sure);   // with a player officer the stock is only what the officer sells
            for (int w = 0; w < 40; w++) boss.crime.BadgeWeek(2000 + 7 * w);
            Assert.AreEqual(0, Bd(boss).gangGuns);
        }

        // ---------------------------------------------------------------------------------------------- influence

        [Test]
        public void Warning_the_gang_is_paid_by_the_gang_and_lowers_the_pressure()
        {
            var sim = Officer(tweak: Sure);
            sim.state.crime.gangHeat = 60;
            sim.economy.Transfer(World(sim), sim.crime.Gang.id, 1000, "Teste");
            double total = sim.economy.TotalMoney(), dirty = sim.crime.Dirty;
            var d = sim.crime.InfluenceDef("avisar");
            var r = sim.crime.DoInfluence(d);
            Assert.IsTrue(r.success, r.message);
            AssertConserved(sim, total);
            Assert.Less(sim.state.crime.gangHeat, 60f);
            Assert.AreEqual(dirty + sim.economy.Price(d.price), sim.crime.Dirty, 0.01);
            Assert.AreEqual(d.suspOk, Bd(sim).suspicion, 0.01f);
            Assert.IsFalse(sim.crime.DoInfluence(d).success, "it takes days to do it again");
        }

        [Test]
        public void Making_an_inquiry_vanish_is_paid_by_a_client_account()
        {
            var sim = Officer(tweak: Sure);
            double total = sim.economy.TotalMoney(), dirty = sim.crime.Dirty;
            var d = sim.crime.InfluenceDef("sumir");
            Assert.IsTrue(sim.crime.DoInfluence(d).success);
            AssertConserved(sim, total);
            Assert.AreEqual(dirty + sim.economy.Price(d.price), sim.crime.Dirty, 0.01);
            Assert.AreEqual(d.suspOk, Bd(sim).suspicion, 0.01f);

            // Nobody can pay: the world account does.
            var poor = Officer(tweak: Sure);
            foreach (var biz in poor.state.businesses) poor.economy.TransferUpTo(biz.accountId, World(poor), poor.GetAccount(biz.accountId).balance, "Teste");
            double t2 = poor.economy.TotalMoney();
            Assert.IsTrue(poor.crime.DoInfluence(d).success);
            AssertConserved(poor, t2);
            Assert.AreEqual(poor.economy.Price(d.price), poor.crime.Dirty, 0.01);
        }

        [Test]
        public void Easing_ones_own_record_weakens_the_worst_case_and_costs_a_lot_of_suspicion()
        {
            var sim = Officer(tweak: Sure);
            var d = sim.crime.InfluenceDef("ficha");
            Assert.IsFalse(sim.crime.DoInfluence(d).success, "no case against the officer");
            var k = new CaseState { id = "case_t", crimeId = "furto", title = "Furto", severity = 2, evidence = 60 };
            sim.state.crime.cases.Add(k);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.crime.DoInfluence(d).success);
            AssertConserved(sim, total);
            Assert.AreEqual(60f - d.effect, k.evidence, 0.01f);
            Assert.AreEqual(d.suspOk, Bd(sim).suspicion, 0.01f);
            Assert.GreaterOrEqual(d.suspOk, 15f, "a lot");
        }

        [Test]
        public void Freeing_a_detainee_is_paid_by_a_household()
        {
            var sim = Officer(tweak: Sure);
            double total = sim.economy.TotalMoney(), dirty = sim.crime.Dirty;
            var d = sim.crime.InfluenceDef("liberar");
            var r = sim.crime.DoInfluence(d);
            Assert.IsTrue(r.success, r.message);
            AssertConserved(sim, total);
            Assert.Greater(sim.crime.Dirty, dirty);
            Assert.LessOrEqual(sim.crime.Dirty - dirty, sim.economy.Price(d.price) + 0.01);
            Assert.AreEqual(d.suspOk, Bd(sim).suspicion, 0.01f);
        }

        [Test]
        public void A_failed_influence_deal_only_costs_suspicion()
        {
            var sim = Officer(tweak: b => { Never(b); b.badFail = 0; });
            double total = sim.economy.TotalMoney(), dirty = sim.crime.Dirty;
            foreach (var d in sim.content.badge.influence)
            {
                float before = Bd(sim).suspicion;
                if (d.kind == "record") sim.state.crime.cases.Add(new CaseState { id = "case_t", crimeId = "furto", title = "Furto", severity = 2, evidence = 40 });
                Assert.IsTrue(sim.crime.DoInfluence(d).success);
                Assert.AreEqual(Math.Min(100f, before + d.suspFail), Bd(sim).suspicion, 0.01f, d.id);
                Bd(sim).suspicion = 0; Bd(sim).inquiry = false;
            }
            AssertConserved(sim, total);
            Assert.AreEqual(dirty, sim.crime.Dirty, 0.01);
        }

        [Test]
        public void Everything_dirty_is_riskier_under_inquiry()
        {
            var sim = Officer(level: 2);
            float calm = sim.crime.TakeChance();
            float calmInf = sim.crime.InfluenceOdds(sim.content.badge.influence[0]);
            Bd(sim).inquiry = true;
            Assert.Less(sim.crime.TakeChance(), calm);
            Assert.Less(sim.crime.InfluenceOdds(sim.content.badge.influence[0]), calmInf);
            float before = Bd(sim).suspicion;
            sim.crime.ApplyBadge(new EffectDef { type = "badge", key = "susp", value = 4 }, 4);
            Assert.AreEqual(before + 4 * sim.content.badge.inquiryMult, Bd(sim).suspicion, 0.01f);
        }

        [Test]
        public void The_odds_improve_with_discipline_skill_and_rank()
        {
            var sim = Officer();
            sim.Player.attr.discipline = 30; sim.Player.skills["furtividade"] = 0;
            float low = sim.crime.TakeChance();
            sim.Player.attr.discipline = 60;
            Assert.Greater(sim.crime.TakeChance(), low);
            float mid = sim.crime.TakeChance();
            sim.Player.skills["furtividade"] = 40;
            Assert.Greater(sim.crime.TakeChance(), mid);
            float high = sim.crime.TakeChance();
            sim.Player.job.level = 2;
            Assert.Greater(sim.crime.TakeChance(), high);
        }

        // ---------------------------------------------------------------------------------------------- protection money

        [Test]
        public void Protection_money_over_several_weeks_conserves_money_and_raises_suspicion()
        {
            var sim = Officer(level: 2, tweak: Sure);
            var b = Bd(sim);
            var list = sim.crime.ProtectCandidates(Station(sim));
            Assert.Greater(list.Count, 2, "the station's neighbourhood has shops");
            Assert.AreEqual(3, sim.crime.ProtectMax, "base plus level");
            for (int i = 0; i < 3; i++) Assert.IsTrue(sim.crime.AddProtection(list[i]).success);
            Assert.IsFalse(sim.crime.AddProtection(list[3]).success, "the rank allows three");
            Assert.AreEqual(3, b.protectedBiz.Count);

            double total = sim.economy.TotalMoney(), dirty = sim.crime.Dirty;
            float susp = b.suspicion;
            long day = sim.Today;
            for (int w = 1; w <= 6; w++)
            {
                float before = b.suspicion;
                double costs = 0;
                foreach (var id in b.protectedBiz) costs += sim.GetBusiness(id).weekCosts;
                sim.crime.BadgeWeek(day + 7 * w);
                Assert.Greater(b.suspicion, before - 0.001f);
                if (!sim.crime.OnTheForce) break;
                double now = 0;
                foreach (var id in b.protectedBiz) now += sim.GetBusiness(id).weekCosts;
                Assert.GreaterOrEqual(now, costs);
            }
            AssertConserved(sim, total);
            Assert.Greater(sim.crime.Dirty, dirty, "the shops paid");
            Assert.Greater(b.collected, 0);
            Assert.Greater(b.suspicion, susp);
        }

        [Test]
        public void An_officer_can_drop_a_shop_and_a_civilian_collects_nothing()
        {
            var sim = Officer(tweak: Sure);
            var biz = sim.crime.ProtectCandidates(Station(sim))[0];
            Assert.IsTrue(sim.crime.AddProtection(biz).success);
            Assert.IsTrue(sim.crime.DropProtection(biz.id).success);
            Assert.AreEqual(0, Bd(sim).protectedBiz.Count);

            sim.crime.AddProtection(biz);
            sim.career.Quit(sim.Player);
            sim.crime.BadgeWeek(sim.Today + 7);
            Assert.AreEqual(0, Bd(sim).protectedBiz.Count, "off the force, nobody pays");
        }

        [Test]
        public void A_shop_that_refuses_costs_suspicion()
        {
            var sim = Officer(tweak: Never);
            var biz = sim.crime.ProtectCandidates(Station(sim))[0];
            var r = sim.crime.AddProtection(biz);
            Assert.IsTrue(r.success);
            Assert.AreEqual(0, Bd(sim).protectedBiz.Count);
            Assert.AreEqual(sim.content.badge.protectFailSusp, Bd(sim).suspicion, 0.01f);
        }

        // ---------------------------------------------------------------------------------------------- suspicion

        [Test]
        public void Suspicion_falls_on_quiet_days_and_faster_with_good_performance()
        {
            float Fall(float performance)
            {
                var sim = Officer();
                sim.Player.job.performance = performance;
                var b = Bd(sim);
                b.suspicion = 30; b.lastDirtyDay = sim.Today - 10;
                for (int i = 1; i <= 5; i++) sim.crime.BadgeDay(sim.Today + i);
                return 30f - b.suspicion;
            }
            float slow = Fall(20), fast = Fall(95);
            Assert.Greater(slow, 0f);
            Assert.Greater(fast, slow);

            var busy = Officer();
            Bd(busy).suspicion = 30; Bd(busy).lastDirtyDay = busy.Today;
            busy.crime.BadgeDay(busy.Today);
            Assert.AreEqual(30f, Bd(busy).suspicion, 0.001f, "a day with dirty hands does not cool");
        }

        [Test]
        public void At_fifty_the_inquiry_opens_with_four_choices()
        {
            var sim = Officer(level: 1);
            sim.state.crime.cases.Clear();
            Bd(sim).suspicion = 52;
            Bd(sim).lastDirtyDay = sim.Today;
            sim.crime.BadgeDay(sim.Today);
            Assert.IsTrue(Bd(sim).inquiry);
            Assert.IsTrue(sim.events.HasPending);
            var view = sim.events.GetPending();
            Assert.AreEqual(4, view.choices.Count);
            Assert.AreEqual("Assuntos internos", view.title);
            Assert.IsTrue(view.choices[2].enabled, "with money, a superior can be paid");
        }

        [Test]
        public void Lying_low_cools_the_inquiry_and_stops_the_dirty_work_for_a_while()
        {
            var sim = Officer(tweak: Sure);
            Bd(sim).suspicion = 60;
            sim.crime.BadgeDay(sim.Today);
            sim.events.Resolve(0);
            var b = Bd(sim);
            Assert.IsFalse(b.inquiry);
            Assert.LessOrEqual(b.suspicion, sim.content.badge.lowProfileTo);
            Assert.IsFalse(sim.crime.TakeWeapon().success, "quiet as promised");
            sim.crime.BadgeDay(sim.Today + 1);
            Assert.IsFalse(b.inquiry, "it does not reopen at once");
        }

        [Test]
        public void Blaming_a_colleague_closes_the_inquiry_when_it_works_and_hurts_when_it_does_not()
        {
            var sim = Officer(tweak: Sure);
            Bd(sim).suspicion = 60;
            sim.crime.BadgeDay(sim.Today);
            sim.events.Resolve(1);
            Assert.IsFalse(Bd(sim).inquiry);
            Assert.LessOrEqual(Bd(sim).suspicion, sim.content.badge.blameOkTo);

            var bad = Officer(tweak: Never);
            Bd(bad).suspicion = 60;
            bad.crime.BadgeDay(bad.Today);
            bad.events.Resolve(1);
            Assert.IsTrue(Bd(bad).inquiry, "still under inquiry");
            Assert.Greater(Bd(bad).suspicion, 60f);
        }

        [Test]
        public void Paying_a_superior_closes_the_inquiry_and_moves_money_out()
        {
            var sim = Officer();
            Bd(sim).suspicion = 60;
            double total = sim.economy.TotalMoney(), money = sim.PlayerMoney;
            sim.crime.BadgeDay(sim.Today);
            sim.events.Resolve(2);
            AssertConserved(sim, total);
            Assert.Less(sim.PlayerMoney, money);
            Assert.IsFalse(Bd(sim).inquiry);
            Assert.LessOrEqual(Bd(sim).suspicion, sim.content.badge.payTo);

            var poor = Officer(money: 5);
            Bd(poor).suspicion = 60;
            poor.crime.BadgeDay(poor.Today);
            Assert.IsFalse(poor.events.GetPending().choices[2].enabled, "no money, no superior");
        }

        [Test]
        public void Confessing_ends_the_career_with_a_halved_sentence()
        {
            var sim = Officer();
            Bd(sim).suspicion = 60;
            Bd(sim).guns = 2;
            sim.crime.BadgeDay(sim.Today);
            sim.events.Resolve(3);
            Assert.IsFalse(sim.crime.OnTheForce, "fired");
            Assert.IsTrue(Bd(sim).barred);
            Assert.AreEqual(0, Bd(sim).guns, "the weapons are seized");
            Assert.IsTrue(sim.state.crime.arrests > 0 || sim.state.crime.warrant || sim.state.crime.jailPending || sim.state.crime.serving);
        }

        [Test]
        public void At_one_hundred_the_officer_is_arrested_fired_and_never_hired_again()
        {
            var sim = Officer(level: 2);
            var b = Bd(sim);
            b.guns = 2; b.suspicion = 99; b.protectedBiz.Add("x");
            int depot = sim.crime.Depot;
            sim.crime.ApplyBadge(new EffectDef { type = "badge", key = "susp", value = 5 }, 5);
            var s = sim.state.crime;
            Assert.IsFalse(sim.crime.OnTheForce, "fired");
            Assert.IsNull(sim.Player.job);
            Assert.AreEqual(0, b.guns, "weapons held are seized");
            Assert.GreaterOrEqual(sim.crime.Depot, Math.Min(sim.content.badge.depotMax, depot + 2));
            Assert.AreEqual(0, b.protectedBiz.Count);
            Assert.IsTrue(s.arrests > 0 || s.warrant || s.jailPending || s.serving || s.record.Count > 0, "arrested");
            Assert.IsTrue(b.barred);
            Assert.IsTrue(sim.events.HasMark("pol_expulso"));
            bool inRecord = s.record.Exists(r => r.text.Contains("corrupção policial"));
            bool inCases = s.cases.Exists(k => k.crimeId == "corrupcao_policial" && k.severity == 4 && k.evidence >= 95f);
            Assert.IsTrue(inRecord || inCases, "the case was opened");
            var prof = sim.content.professions["policial"];
            Assert.IsTrue(sim.crime.BarsProfession(prof, out string why));
            Assert.IsFalse(sim.career.CheckRequirements(sim.Player, prof, out _, out _));
            StringAssert.Contains("corporação", why);
        }

        [Test]
        public void The_clock_hooks_do_nothing_for_someone_who_is_not_an_officer_and_never_touch_the_dice()
        {
            var a = Officer(7, hire: false);
            var b = Officer(7, hire: false);
            for (int i = 1; i <= 30; i++) { a.crime.BadgeDay(a.Today + i); if (i % 7 == 0) a.crime.BadgeWeek(a.Today + i); }
            Assert.AreEqual(b.Rng.Value(), a.Rng.Value(), "the dice are where they were");
            Assert.AreEqual(b.NewId("t"), a.NewId("t"), "no ids were drawn");
            Assert.AreEqual(0f, Bd(a).suspicion);

            // The same is true for an officer who is quiet.
            var c = Officer(7);
            var d = Officer(7);
            Bd(c).suspicion = 20; Bd(d).suspicion = 20;
            Assert.IsNotNull(c.crime.Stash); Assert.IsNotNull(d.crime.Stash);
            Bd(c).protectedBiz.Add(c.crime.ProtectCandidates(Station(c))[0].id);
            for (int i = 1; i <= 14; i++) { c.crime.BadgeDay(c.Today + i); if (i % 7 == 0) c.crime.BadgeWeek(c.Today + i); }
            Assert.AreEqual(d.Rng.Value(), c.Rng.Value());
            Assert.AreEqual(d.NewId("t"), c.NewId("t"));
        }

        // ---------------------------------------------------------------------------------------------- the honest side

        [Test]
        public void An_honest_officer_can_report_a_scheme()
        {
            var sim = Officer();
            float perf = sim.Player.job.performance, rep = sim.Player.attr.reputation;
            Assert.IsTrue(sim.crime.CanReport(out _));
            var r = sim.crime.ReportScheme();
            Assert.IsTrue(r.success, r.message);
            Assert.Greater(sim.Player.job.performance, perf);
            Assert.Greater(sim.Player.attr.reputation, rep);
            Assert.IsTrue(sim.crime.Hostile, "the gang is hostile");
            Assert.IsTrue(sim.events.HasMark("pol_integro"));
            Assert.IsFalse(sim.crime.ReportScheme().success, "only once");
        }

        [Test]
        public void Reporting_is_closed_to_the_suspect_and_to_whoever_sold_something()
        {
            var sim = Officer();
            Bd(sim).suspicion = 25;
            Assert.IsFalse(sim.crime.CanReport(out _), "too much suspicion");
            Bd(sim).suspicion = 5;
            Bd(sim).sold = 1;
            Assert.IsFalse(sim.crime.CanReport(out _), "sold a weapon");
            Bd(sim).sold = 0; Bd(sim).deals = 1;
            Assert.IsFalse(sim.crime.CanReport(out _), "sold influence");
            Bd(sim).deals = 0;
            Assert.IsTrue(sim.crime.CanReport(out _));
            Assert.IsFalse(Officer(hire: false).crime.CanReport(out _), "not an officer");
        }

        // ---------------------------------------------------------------------------------------------- content

        [Test]
        public void Every_badge_key_used_in_the_events_is_known_and_there_are_enough_events()
        {
            var content = TestSupport.Content();
            int count = 0;
            foreach (var ev in content.events.Values)
            {
                if (!ev.id.StartsWith("bd_")) continue;
                count++;
                Assert.Contains(ev.context, new[] { "life", "work" }, ev.id);
                foreach (var c in ev.conditions) CheckCondition(c, ev.id);
                foreach (var ch in ev.choices)
                {
                    foreach (var c in ch.conditions) CheckCondition(c, ev.id);
                    foreach (var fx in ch.effects) CheckEffect(fx, ev.id);
                    foreach (var o in ch.outcomes) foreach (var fx in o.effects) CheckEffect(fx, ev.id);
                }
            }
            Assert.GreaterOrEqual(count, 12);
            Assert.IsNotNull(content.events["bd_inquerito"]);
            Assert.AreEqual(4, content.events["bd_inquerito"].choices.Count);
            foreach (var m in CrimeSystem.BadgeMarks) Assert.IsTrue(content.marks.ContainsKey(m), m);
            Assert.GreaterOrEqual(content.badge.influence.Count, 4);
        }

        static void CheckCondition(ConditionDef c, string who)
        {
            if (c.type == "badge") Assert.Contains(c.key, CrimeSystem.BadgeConditionKeys, who + " condition " + c.key);
        }

        static void CheckEffect(EffectDef e, string who)
        {
            if (e.type == "badge") Assert.Contains(e.key, CrimeSystem.BadgeEffectKeys, who + " effect " + e.key);
        }

        [Test]
        public void The_events_gate_by_the_officer_condition_and_an_ordinary_life_never_sees_them()
        {
            var sim = Officer(hire: false);
            TestSupport.LiveDays(sim, 120);
            foreach (var id in sim.state.events.seen.Keys)
                Assert.IsFalse(id.StartsWith("bd_") && id != "bd_oferta_arma" && id != "bd_ex_colega", id + " came to a civilian");
            Assert.IsFalse(sim.state.events.seen.ContainsKey("bd_inquerito"));
        }

        [Test]
        public void A_condition_and_an_effect_work_through_the_event_system()
        {
            var sim = Officer();
            Assert.IsTrue(Conditions.Check(sim, new List<ConditionDef> { new ConditionDef { type = "badge", key = "officer", value = 1 } }));
            Assert.IsFalse(Conditions.Check(sim, new List<ConditionDef> { new ConditionDef { type = "badge", key = "inquiry", value = 1 } }));
            double dirty = sim.crime.Dirty;
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "badge", key = "share", value = 50 } }, null);
            Assert.Greater(sim.crime.Dirty, dirty);
        }

        // ---------------------------------------------------------------------------------------------- saves and long play

        [Test]
        public void The_state_survives_a_save_and_a_load()
        {
            var sim = Officer(level: 1, tweak: Sure);
            var b = Bd(sim);
            b.guns = 2; b.suspicion = 33; b.sold = 3; b.depot = 5; b.gangGuns = 4; b.barred = false; b.collected = 12.5;
            b.protectedBiz.Add(sim.crime.ProtectCandidates(Station(sim))[0].id);
            b.cool["inf:avisar"] = sim.Today + 3;
            Gangster(sim, 2);
            b.armsRun = new ArmsRunState { pickup = Station(sim), drop = Hideout(sim), carrying = true, pay = 80, deadlineDay = sim.Today + 2 };
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var l = loaded.state.crime.badge;
            Assert.AreEqual(2, l.guns);
            Assert.AreEqual(33f, l.suspicion, 0.001f);
            Assert.AreEqual(3, l.sold);
            Assert.AreEqual(5, l.depot);
            Assert.AreEqual(4, l.gangGuns);
            Assert.AreEqual(12.5, l.collected, 0.001);
            CollectionAssert.AreEqual(b.protectedBiz, l.protectedBiz);
            Assert.AreEqual(sim.Today + 3, l.cool["inf:avisar"]);
            Assert.IsTrue(l.armsRun.carrying);
            Assert.IsTrue(loaded.crime.OnTheForce);
        }

        [Test]
        public void A_hundred_days_as_an_officer_with_a_dirty_list_does_not_hang_or_throw()
        {
            foreach (long seed in new long[] { 3, 11 })
            {
                var sim = Officer(seed, level: 1);
                var biz = sim.crime.ProtectCandidates(Station(sim));
                int daysLived = 0;
                TestSupport.LiveDays(sim, 100, s =>
                {
                    daysLived++;
                    if (s.Player.job != null) { s.Player.job.warnings = 0; s.Player.job.weekWorked = s.Player.job.weekWorkdays; }   // the officer shows up for work
                    if (!s.crime.OnTheForce || s.state.crime.serving || s.state.crime.warrant) return;
                    var c = s.crime;
                    c.TakeWeapon();
                    if (Bd(s).guns > 0 && s.state.crime.warrant == false) c.SellWeapons(Hideout(s));
                    foreach (var d in s.content.badge.influence) c.DoInfluence(d);
                    if (biz.Count > 0 && s.crime.OnTheForce) c.AddProtection(biz[daysLived % biz.Count]);
                    TestSupport.ResolvePending(s);
                });
                var b = Bd(sim);
                Assert.GreaterOrEqual(b.suspicion, 0f);
                Assert.LessOrEqual(b.suspicion, 100f);
                Assert.IsFalse(double.IsNaN(sim.crime.Dirty));
                Assert.GreaterOrEqual(Bd(sim).depot, 0);
                Assert.LessOrEqual(Bd(sim).guns, sim.content.badge.gunsMax);
            }
        }
    }
}
