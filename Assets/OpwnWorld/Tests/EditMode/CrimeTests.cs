using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Crime and police: what is stolen comes from someone, investigations lead to arrest, prison takes its days.</summary>
    public class CrimeTests
    {
        static string World(Simulation sim) => sim.state.economy.worldAccountId;

        /// <summary>A 25-year-old living alone, with a fixed balance.</summary>
        static Simulation Adult(long seed = 42, double money = 2000)
        {
            var sim = TestSupport.NewGame(seed);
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
            return sim;
        }

        static string PlaceOfType(Simulation sim, string type, string sector = null)
        {
            foreach (var p in sim.content.placeList)
                if (p.type == type && (sector == null || p.district == sector) && sim.world.IsOnMap(p.id)) return p.id;
            Assert.Fail("no place of type " + type);
            return null;
        }

        /// <summary>Sets the clock to an hour of the current or the next day.</summary>
        static void GoTo(Simulation sim, int hour)
        {
            int now = GameCalendar.MinuteOfDay(sim.Now);
            int wait = hour * 60 - now;
            if (wait < 0) wait += GameCalendar.MinutesPerDay;
            if (wait > 0) sim.time.Advance(wait);
        }

        static CaseState AddCase(Simulation sim, string id, float evidence, int severity, bool cyber = false)
        {
            var k = new CaseState { id = sim.NewId("case"), crimeId = id, title = "Caso de teste", evidence = evidence, severity = severity, cyber = cyber, openedDay = sim.Today, lastDay = sim.Today };
            sim.state.crime.cases.Add(k);
            return k;
        }

        static int ChoiceWith(Simulation sim, string text)
        {
            var view = sim.events.GetPending();
            Assert.IsNotNull(view, "an arrest waits for an answer");
            for (int i = 0; i < view.choices.Count; i++)
                if (view.choices[i].label.Contains(text)) { Assert.IsTrue(view.choices[i].enabled, text + " can be chosen"); return i; }
            Assert.Fail("no choice with '" + text + "'");
            return -1;
        }

        [Test]
        public void Crime_content_points_to_places_that_exist()
        {
            var content = TestSupport.Content();
            var sim = TestSupport.NewGame();
            var cfg = content.crime;
            Assert.GreaterOrEqual(cfg.crimes.Count, 8);
            Assert.IsTrue(cfg.crimes.Exists(c => c.kind == "cyber") && cfg.crimes.Exists(c => c.kind == "physical"));
            foreach (string id in new[] { cfg.hideout, cfg.prison, cfg.station }) Assert.IsTrue(sim.world.IsOnMap(id), id + " can be walked to");
            Assert.AreEqual(cfg.gangSector, content.places[cfg.hideout].district, "the hideout is in the gang's neighbourhood");
            for (int i = 1; i < cfg.ranks.Count; i++) Assert.Greater(cfg.ranks[i].rep, cfg.ranks[i - 1].rep, "ranks climb");
            Assert.AreEqual(4, cfg.sentenceDays.Count);
            foreach (var c in cfg.crimes)
            {
                bool somewhere = false;
                foreach (var p in content.placeList) if (c.places.Contains(p.type)) { somewhere = true; break; }
                Assert.IsTrue(somewhere, c.id + " can be tried somewhere in the city");
                Assert.IsTrue(c.lootMax >= c.lootMin && c.lootMin > 0, c.id);
            }
            foreach (string t in cfg.pickups) Assert.IsNotNull(PlaceOfType(sim, t));
            Assert.IsTrue(content.apps.Exists(a => a.id == "sombra"));
            Assert.IsNotNull(sim.phone.Open("sombra"));
            Assert.Less(sim.crime.Presence(cfg.gangSector), sim.crime.Presence("nobre"), "the police is thinner where the gang rules");
        }

        [Test]
        public void Children_are_not_offered_crime_and_adults_are()
        {
            var kid = TestSupport.NewGame();
            string shop = PlaceOfType(kid, "supermarket");
            GoTo(kid, 11);
            Assert.IsFalse(kid.crime.Available);
            Assert.IsFalse(kid.interactions.GetOptions(InteractionTarget.Place(shop)).Exists(o => o.id == "underworld"));
            Assert.IsFalse(kid.crime.Commit(kid.crime.Crime("furto_loja"), shop).success);

            var sim = Adult();
            GoTo(sim, 11);
            var parent = sim.interactions.GetOptions(InteractionTarget.Place(shop)).Find(o => o.id == "underworld");
            Assert.IsNotNull(parent, "an adult sees the option at a shop");
            Assert.IsTrue(parent.children().Exists(o => o.id == "crime:furto_loja" && o.enabled));
            Assert.IsNotNull(sim.interactions.GetOptions(InteractionTarget.Place(sim.content.crime.station)).Find(o => o.id == "record"));
        }

        [Test]
        public void What_is_stolen_leaves_someone_and_no_money_is_created()
        {
            var sim = Adult(7);
            var s = sim.state.crime;
            sim.Player.skills["furtividade"] = 100;
            sim.Player.skills["programacao"] = 100;
            sim.Player.items["computador"] = 1;
            double total = sim.economy.TotalMoney();
            string shop = PlaceOfType(sim, "supermarket"), square = PlaceOfType(sim, "plaza"), cafe = PlaceOfType(sim, "internet_cafe");
            int done = 0;
            bool goods = false, cash = false, trail = false, cases = false;
            for (int i = 0; i < 14; i++)
            {
                GoTo(sim, 11);
                s.heat = 0;   // keep the odds: this test is about the money
                foreach (var pair in new[] { new[] { "furto_loja", shop }, new[] { "bater_carteira", square }, new[] { "golpe_online", cafe }, new[] { "sequestro_dados", cafe }, new[] { "invasao_banco", cafe } })
                {
                    var c = sim.crime.Crime(pair[0]);
                    if (!sim.crime.CanCommit(c, pair[1], out _)) continue;
                    Assert.IsTrue(sim.crime.Commit(c, pair[1]).success);
                    done++;
                    goods |= s.goods > 0; cash |= sim.crime.Dirty > 0; trail |= s.trace > 0; cases |= s.cases.Count > 0;
                    // Caught in the act now and then: the sentence is served and life goes on.
                    if (s.warrant) sim.events.Resolve(ChoiceWith(sim, "silêncio"));
                    TestSupport.ResolvePending(sim);   // whatever life brought up meanwhile
                    // A long sentence requires explicit weekly choices before the next outing.
                    for(int week=0;s.serving && week<100;week++)
                    {
                        Assert.True(sim.crime.RunWeek().success);
                        TestSupport.ResolvePending(sim);
                    }
                    Assert.IsFalse(s.warrant || s.serving || s.jailPending);
                }
            }
            Assert.Greater(done, 10);
            Assert.AreEqual(done, s.crimes);
            Assert.IsTrue(cash, "cash went to the hidden money, not to the bank account");
            Assert.IsTrue(goods, "shoplifting gives goods, not cash");
            Assert.IsTrue(trail, "computer crimes leave a digital trail");
            Assert.IsTrue(cases, "every crime opens or feeds an investigation");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "the loot came out of other accounts");
        }

        [Test]
        public void Stolen_goods_are_sold_and_dirty_money_is_cleaned_for_a_fee()
        {
            var sim = Adult();
            var s = sim.state.crime;
            string pawn = PlaceOfType(sim, "pawn_shop");
            var shop = sim.BusinessAt(pawn);
            Assert.IsNotNull(shop);
            sim.economy.Transfer(World(sim), shop.accountId, 5000, "Teste");
            double total = sim.economy.TotalMoney();
            GoTo(sim, 12);

            s.goods = 400;
            Assert.IsTrue(sim.crime.Fence(pawn).success);
            Assert.AreEqual(400 * CrimeSystem.FenceShare, sim.crime.Dirty, 0.01);
            Assert.AreEqual(0, s.goods, 0.01);

            double before = sim.PlayerMoney, dirty = sim.crime.Dirty;
            Assert.IsTrue(sim.crime.LaunderAtPawn(pawn, 200).success);
            Assert.AreEqual(before + 200 * (1 - CrimeSystem.PawnFee), sim.PlayerMoney, 0.01);
            Assert.AreEqual(dirty - 200, sim.crime.Dirty, 0.01);

            // Straight into the bank: free, but it opens a case.
            int cases = s.cases.Count;
            Assert.IsTrue(sim.crime.DepositDirty(sim.crime.Dirty).success);
            Assert.AreEqual(0, sim.crime.Dirty, 0.01);
            Assert.Greater(s.cases.Count, cases);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void An_investigation_grows_with_police_attention_and_fades_without_it()
        {
            var hot = Adult(3);
            hot.state.crime.heat = 100;
            hot.state.crime.lastCrimeDay = hot.Today + 100;   // never quiet
            var k = AddCase(hot, "x", 40, 1);
            for (int i = 0; i < 4 && !hot.state.crime.warrant; i++) { hot.state.crime.heat = 100; hot.time.Advance(GameCalendar.MinutesPerDay); }
            Assert.Greater(k.evidence, 50, "with the police looking, the case moves");

            var cold = Adult(3);
            var weak = AddCase(cold, "x", 12, 1);
            TestSupport.LiveDays(cold, 20);
            Assert.IsEmpty(cold.state.crime.cases, "a weak case is shelved when nothing feeds it");
            Assert.AreEqual(0, cold.state.crime.arrests);
        }

        [Test]
        public void A_warrant_ends_at_the_station_and_the_sentence_is_served_in_prison()
        {
            var sim = Adult(11);
            var s = sim.state.crime;
            var prof = sim.content.professions["caixa"];
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || !type.jobs.Exists(j => j.profession == prof.id)) continue;
                sim.career.Hire(sim.Player, b, prof, 0, false, false);
                break;
            }
            Assert.IsNotNull(sim.Player.job);
            sim.economy.Transfer(World(sim), sim.crime.Stash.id, 1000, "Teste");
            s.goods = 300;
            AddCase(sim, "arrombamento", 100, 2);
            AddCase(sim, "furto_loja", 20, 1);
            double total = sim.economy.TotalMoney();

            sim.time.Advance(GameCalendar.MinutesPerDay);
            Assert.IsTrue(s.warrant);
            Assert.IsTrue(sim.events.HasPending, "the arrest asks for a decision");
            Assert.AreEqual(sim.content.crime.station, sim.state.meta.locationPlaceId);
            Assert.IsFalse(sim.crime.CanCommit(sim.crime.Crime("furto_loja"), PlaceOfType(sim, "supermarket"), out _), "no more crimes while under arrest");
            int expected = sim.crime.ExpectedDays();
            Assert.AreEqual(6, expected, "one break-in with enough evidence; the rumour does not count");

            long day = sim.Today;
            sim.events.Resolve(ChoiceWith(sim, "silêncio"));
            Assert.AreEqual(1, s.record.Count);
            Assert.AreEqual(expected, s.record[0].days);
            Assert.AreEqual(expected, s.daysServed);
            Assert.AreEqual(day + expected, sim.Today, "the days went by behind bars");
            Assert.IsFalse(s.serving || s.jailPending || s.warrant);
            Assert.IsEmpty(s.cases);
            Assert.AreEqual(0, s.goods);
            Assert.AreEqual(500, sim.crime.Dirty, 0.01, "half of the hidden money was seized");
            Assert.AreEqual(sim.content.crime.prison, sim.state.meta.locationPlaceId, "released at the prison gate");
            Assert.IsNull(sim.Player.job, "the conviction cost the job");
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.Greater(sim.Player.needs.health, 30, "prison feeds and houses");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "seizure and fine went to the treasury");

            // The record follows the player.
            Assert.IsFalse(sim.career.CheckRequirements(sim.Player, sim.content.professions["seguranca"], out string why, out _));
            StringAssert.Contains("ficha limpa", why);
        }

        [Test]
        public void With_nothing_to_offer_the_sentence_starts_on_the_spot()
        {
            var sim = Adult(5, 0);
            var s = sim.state.crime;
            AddCase(sim, "furto_loja", 100, 1);
            long day = sim.Today;
            sim.time.Advance(GameCalendar.MinutesPerDay);   // warrant, arrest and trial all happen inside the day change
            Assert.AreEqual(1, s.record.Count);
            Assert.AreEqual(2, s.record[0].days);
            Assert.IsFalse(s.serving || s.jailPending);
            Assert.GreaterOrEqual(sim.Today, day + 2);
            Assert.IsFalse(sim.events.HasPending && sim.events.GetPending().title == "Na delegacia");
        }

        [Test]
        public void A_lawyer_shortens_the_sentence_and_informing_costs_the_gang()
        {
            var silent = Adult(21);
            AddCase(silent, "assalto", 100, 4);
            silent.time.Advance(GameCalendar.MinutesPerDay);
            silent.events.Resolve(ChoiceWith(silent, "silêncio"));

            var defended = Adult(21);
            AddCase(defended, "assalto", 100, 4);
            defended.time.Advance(GameCalendar.MinutesPerDay);
            double money = defended.PlayerMoney;
            defended.events.Resolve(ChoiceWith(defended, "advogado"));
            Assert.Less(defended.PlayerMoney, money, "the lawyer is paid");
            Assert.Less(defended.state.crime.record[0].days, silent.state.crime.record[0].days);

            var informer = Adult(21);
            var s = informer.state.crime;
            s.member = true; s.rank = 2; s.rep = 50;
            AddCase(informer, "assalto", 100, 4);
            informer.time.Advance(GameCalendar.MinutesPerDay);
            informer.events.Resolve(ChoiceWith(informer, "facção"));
            Assert.Less(s.record[0].days, defended.state.crime.record[0].days);
            Assert.IsFalse(s.member);
            TestSupport.LiveDays(informer, s.jailDays + 1);   // the sentence passes week by week now: out again before the gang's door
            Assert.IsFalse(s.serving, "the sentence is over");
            Assert.IsTrue(informer.crime.Hostile, "the gang does not forgive");
            var options = informer.interactions.GetOptions(InteractionTarget.Place(informer.content.crime.hideout));
            Assert.IsFalse(options.Exists(o => o.id == "underworld"));
            Assert.IsTrue(options.Exists(o => !o.enabled && o.label.Contains("bem-vindo")));
        }

        [Test]
        public void The_gang_takes_in_whoever_made_a_name_and_pays_for_its_jobs()
        {
            var sim = Adult(9);
            var s = sim.state.crime;
            var cfg = sim.content.crime;
            Assert.IsFalse(sim.crime.Join().success, "nobody knows a newcomer");
            s.rep = cfg.joinRep;
            Assert.IsTrue(sim.crime.Join().success);
            Assert.AreEqual(0, s.rank);

            TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason);   // the gang's week: its trade fills the cash box
            Assert.Greater(sim.crime.Gang.balance, 0);
            double total = sim.economy.TotalMoney();

            var watch = cfg.jobs.Find(j => j.kind == "watch");
            var run = cfg.jobs.Find(j => j.kind == "run");
            Assert.IsFalse(sim.crime.CanDoJob(run, out _), "runs are for the next rank");
            double dirty = sim.crime.Dirty;
            Assert.IsTrue(sim.crime.DoJob(watch).success);
            Assert.Greater(sim.crime.Dirty, dirty, "the gang pays in cash that cannot be explained");

            s.rep = cfg.ranks[1].rep;
            TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason);
            Assert.AreEqual(1, s.rank, "one step up with the weekly settlement");
            total = sim.economy.TotalMoney();

            // A smuggling run: fetch the package where it came in, bring it to the hideout.
            sim.Player.skills["furtividade"] = 100;
            s.heat = 0;
            Assert.IsTrue(sim.crime.DoJob(run).success);
            Assert.IsNotNull(s.run);
            var pickup = sim.interactions.GetOptions(InteractionTarget.Place(s.run.pickup)).Find(o => o.id == "underworld");
            Assert.IsNotNull(pickup);
            Assert.IsTrue(pickup.children().Exists(o => o.id == "pickup"));
            bool delivered = false;
            int arrests = s.arrests;
            for (int i = 0; i < 6 && !delivered; i++)
            {
                if (s.run == null) Assert.IsTrue(sim.crime.DoJob(run).success);
                sim.crime.PickUp();
                if (s.warrant || s.arrests > arrests || s.run == null || !s.run.carrying)
                {
                    // The inspection opened the package (2% with this skill): the run ends at the police station.
                    Assert.IsTrue(s.cases.Exists(k => k.crimeId == "contrabando") || s.arrests > arrests);
                    Assert.IsFalse(sim.crime.Deliver().success, "nothing left to deliver");
                    return;
                }
                dirty = sim.crime.Dirty;
                Assert.IsTrue(sim.crime.Deliver().success);
                Assert.Greater(sim.crime.Dirty, dirty);
                delivered = true;
            }
            Assert.IsTrue(delivered);
            Assert.IsNull(s.run);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            // A package that never arrives turns the gang against the runner.
            Assert.IsTrue(sim.crime.DoJob(run).success);
            s.run.carrying = true;
            sim.time.Advance((CrimeSystem.RunDays + 1) * GameCalendar.MinutesPerDay);
            Assert.IsNull(s.run);
            Assert.IsTrue(sim.crime.Hostile);
        }

        [Test]
        public void Digital_traces_can_be_reduced_and_an_anonymous_network_leaves_less_behind()
        {
            var plain = Adult(13);
            var hidden = Adult(13);
            foreach (var sim in new[] { plain, hidden })
            {
                sim.Player.skills["programacao"] = 100;
                sim.Player.items["computador"] = 1;
            }
            Assert.IsTrue(hidden.crime.BuyAnonymity().success);
            Assert.IsTrue(hidden.crime.Anonymous);
            string home = plain.housing.PlayerHome;
            var scam = plain.crime.Crime("golpe_online");
            Assert.IsTrue(plain.crime.Commit(scam, home).success);
            Assert.IsTrue(hidden.crime.Commit(scam, hidden.housing.PlayerHome).success);
            Assert.Greater(plain.state.crime.trace, 0);
            Assert.Less(hidden.state.crime.trace, plain.state.crime.trace);

            var s = plain.state.crime;
            s.trace = 60;
            float before = s.trace;
            Assert.IsTrue(plain.crime.WipeTraces().success);
            Assert.AreNotEqual(before, s.trace);
            Assert.IsFalse(plain.crime.CanWipe(out _), "not twice in a row");
            s.trace = 60;
            Assert.IsTrue(plain.crime.ReplaceEquipment(PlaceOfType(plain, "electronics_store")).success);
            Assert.AreEqual(15, s.trace, 0.01);
            var options = plain.interactions.GetOptions(InteractionTarget.Place(home)).Find(o => o.id == "underworld");
            Assert.IsNotNull(options);
            Assert.IsTrue(options.children().Exists(o => o.id == "wipe"));
        }

        [Test]
        public void An_honest_life_never_meets_the_police_and_the_gang_money_stays_in_the_loop()
        {
            var sim = Adult(17);
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 2);
            var s = sim.state.crime;
            Assert.AreEqual(0, s.heat);
            Assert.AreEqual(0, s.arrests);
            Assert.IsEmpty(s.cases);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            double ceiling = sim.economy.Price(sim.content.crime.gangWeeklyIncome) * 6;
            Assert.LessOrEqual(sim.crime.Gang.balance, ceiling + 0.01, "the gang's cash box does not grow without limit");
        }

        [Test]
        public void Saving_and_loading_keeps_the_life_outside_the_law()
        {
            var sim = Adult(31);
            var s = sim.state.crime;
            s.member = true; s.rank = 3; s.rep = 90; s.heat = 33; s.trace = 21; s.goods = 120;
            s.run = new RunState { pickup = "armazem", drop = "esconderijo", pay = 150, deadlineDay = sim.Today + 2, carrying = true };
            s.record.Add(new ConvictionState { day = 5, days = 6, text = "furtar mercadoria" });
            s.cooldown["wipe"] = sim.Now + 100;
            AddCase(sim, "golpe_online", 44, 2, true);
            sim.economy.Transfer(World(sim), sim.crime.Stash.id, 321, "Teste");

            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var t = loaded.state.crime;
            Assert.IsTrue(t.member);
            Assert.AreEqual(3, t.rank);
            Assert.AreEqual(33, t.heat, 0.01);
            Assert.AreEqual(21, t.trace, 0.01);
            Assert.AreEqual(120, t.goods, 0.01);
            Assert.AreEqual(321, loaded.crime.Dirty, 0.01);
            Assert.IsNotNull(t.run);
            Assert.IsTrue(t.run.carrying);
            Assert.AreEqual(1, t.record.Count);
            Assert.AreEqual(1, t.cases.Count);
            Assert.IsTrue(t.cases[0].cyber);
            Assert.AreEqual(sim.Now + 100, t.cooldown["wipe"]);
            Assert.AreEqual(sim.economy.TotalMoney(), loaded.economy.TotalMoney(), 0.01);
        }
    }
}
