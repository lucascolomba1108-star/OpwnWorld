using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Prison: the sentence passes in weeks, each week has a routine and maybe an incident, and nothing ever waits for an answer.</summary>
    public class PrisonTests
    {
        static string World(Simulation sim) => sim.state.economy.worldAccountId;

        /// <summary>A 25-year-old with money, on a copy of the content (so a test can bend the balance), a quiet prison unless asked.</summary>
        static Simulation Adult(long seed = 42, Action<PrisonConfig> tweak = null, double money = 3000, bool quiet = true)
        {
            var content = TestSupport.FreshContent();
            if (quiet) { content.crime.jail.incidentChance = 0; content.crime.jail.riotChance = 0; content.crime.jail.visitBase = 0; }
            tweak?.Invoke(content.crime.jail);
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
            return sim;
        }

        /// <summary>The sentence is handed down and starts, as it does when a save is loaded or the clock stops.</summary>
        static PrisonState Enter(Simulation sim, int days)
        {
            var s = sim.state.crime;
            s.jailDays = days;
            s.jailPending = true;
            sim.crime.AfterAdvance();
            return s.prison;
        }

        /// <summary>Lives one week by hand (a life event that comes up on the way is answered, and the week goes on).</summary>
        static void Week(Simulation sim)
        {
            var pr = sim.state.crime.prison;
            int weeks = pr.weeks, guard = 0;
            while (sim.state.crime.serving && pr.weeks == weeks && guard++ < 12)
            {
                Assert.IsTrue(sim.crime.RunWeek().success);
                // What the week itself brought is answered by the first choice; the week is over.
                if (pr.weeks > weeks) break;
                TestSupport.ResolvePending(sim);
            }
            TestSupport.ResolvePending(sim);
        }

        static int ChoiceWith(Simulation sim, string text)
        {
            var view = sim.events.GetPending();
            Assert.IsNotNull(view, "a decision waits");
            for (int i = 0; i < view.choices.Count; i++)
                if (view.choices[i].label.Contains(text)) return i;
            Assert.Fail("no choice with '" + text + "'");
            return -1;
        }

        // ---------------------------------------------------------------------------------------------- weeks

        [Test]
        public void A_long_sentence_passes_a_week_at_a_time_and_a_short_one_at_once()
        {
            var sim = Adult();
            var s = sim.state.crime;
            long day = sim.Today;
            var pr = Enter(sim, 3);
            Assert.IsFalse(s.serving, "three days pass at once");
            Assert.IsTrue(sim.Today >= day + 3);
            Assert.IsTrue(sim.events.HasMark("pris_cumpriu"));

            sim = Adult();
            s = sim.state.crime;
            day = sim.Today;
            pr = Enter(sim, 28);
            Assert.IsTrue(s.serving && pr.inside, "a month is served week by week");
            Assert.AreEqual(day, sim.Today, "nothing passed yet: the first week waits for the player");
            Assert.AreEqual(sim.content.crime.prison, sim.state.meta.locationPlaceId);
            Assert.AreEqual(28, sim.crime.DaysLeft);

            Week(sim);
            Assert.IsTrue(s.serving);
            Assert.AreEqual(1, pr.weeks);
            Assert.GreaterOrEqual(sim.Today, day + 7);
            Assert.LessOrEqual(sim.Today, day + 8);
            for (int i = 0; i < 6 && s.serving; i++) Week(sim);
            Assert.IsFalse(s.serving, "released when the days are served");
            Assert.AreEqual(pr.sentence - pr.reduced + pr.added, s.daysServed);
            Assert.IsFalse(pr.inside);
        }

        [Test]
        public void Each_routine_does_what_it_says()
        {
            // Working: pay from the treasury, a skill, behaviour, and a day off for seven worked.
            var idle = Adult();
            Enter(idle, 56); Week(idle);
            var sim = Adult();
            var pr = Enter(sim, 56);
            double total = sim.economy.TotalMoney();
            float skill = sim.Player.Skill("construcao");
            Assert.IsTrue(sim.crime.SetRoutine("trabalho").success);
            Week(sim);
            Assert.AreEqual(sim.economy.Price(sim.content.crime.jail.routines.Find(r => r.id == "trabalho").pay), sim.PlayerMoney - idle.PlayerMoney, 0.5, "a small pay, from the treasury");
            Assert.Greater(sim.Player.Skill("construcao"), skill);
            Assert.AreEqual(1, pr.reduced, "seven days of work, one day off");
            Assert.Greater(pr.behavior, sim.content.crime.jail.behaviorStart);
            Assert.AreEqual("ficar", pr.routine, "the next week starts quiet unless the player chooses again");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "the pay comes from the treasury: nothing is created");

            // Studying: skill, intelligence.
            sim = Adult();
            pr = Enter(sim, 56);
            skill = sim.Player.Skill("redacao"); float intel = sim.Player.attr.intelligence;
            sim.crime.SetRoutine("estudo"); Week(sim);
            Assert.Greater(sim.Player.Skill("redacao"), skill);
            Assert.Greater(sim.Player.attr.intelligence, intel);
            Assert.AreEqual(0, pr.reduced);

            // Exercise: fitness.
            sim = Adult();
            pr = Enter(sim, 56);
            float fit = sim.Player.attr.fitness;
            sim.crime.SetRoutine("exercicio"); Week(sim);
            Assert.Greater(sim.Player.attr.fitness, fit);

            // Staying out of trouble: nothing changes but a little behaviour.
            sim = Adult();
            pr = Enter(sim, 56);
            fit = sim.Player.attr.fitness; skill = sim.Player.Skill("construcao");
            Week(sim);
            Assert.AreEqual(fit, sim.Player.attr.fitness, 0.5f);
            Assert.AreEqual(skill, sim.Player.Skill("construcao"), 0.5f);
            Assert.AreEqual(0, pr.reduced);

            // The gang's routine is only for who walks with the gang.
            sim = Adult();
            pr = Enter(sim, 56);
            Assert.IsFalse(sim.crime.SetRoutine("gangue").success);
            pr.inGang = true; pr.protection = true;
            float rep = sim.state.crime.rep;
            Assert.IsTrue(sim.crime.SetRoutine("gangue").success);
            Week(sim);
            Assert.Greater(sim.state.crime.rep, rep, "a name on the street comes from walking with the gang");
            Assert.Greater(pr.respect, 20);
        }

        [Test]
        public void Work_takes_days_off_only_up_to_the_ceiling()
        {
            var sim = Adult(42, c => c.cutCap = 0.05f);
            var pr = Enter(sim, 56);   // ceiling: 2 days
            for (int i = 0; i < 6; i++) { sim.crime.SetRoutine("trabalho"); Week(sim); }
            Assert.AreEqual(2, pr.cutWork, "no more than the ceiling");
            Assert.LessOrEqual(pr.reduced, 2 + (pr.paroleDone ? 99 : 0));
        }

        [Test]
        public void Good_behaviour_shortens_the_sentence_and_bad_behaviour_means_solitary()
        {
            var sim = Adult();
            var pr = Enter(sim, 70);
            pr.behavior = 90;
            Week(sim); Week(sim);
            Assert.IsTrue(pr.paroleDone, "early release");
            Assert.Greater(pr.reduced, 0);
            int cut = pr.reduced;
            Assert.AreEqual(70 - cut, (int)(pr.releaseDay - pr.startDay));

            var calm = Adult();
            Enter(calm, 70); Week(calm);
            sim = Adult();
            pr = Enter(sim, 70);
            pr.behavior = 5;
            Week(sim);
            Assert.AreEqual(1, pr.solitaryWeeks);
            Assert.AreEqual(sim.content.crime.jail.solitaryAdd, pr.added, "solitary costs days");
            Assert.Less(sim.Player.needs.health, calm.Player.needs.health, "and the body");
            Assert.AreEqual(0, pr.reduced);
            Assert.AreEqual(30, pr.behavior, 8, "the record starts over from a low point");
        }

        // ---------------------------------------------------------------------------------------------- gang and fights

        [Test]
        public void The_gang_inside_protects_and_collects()
        {
            // A member of the gang outside comes in with a post.
            var sim = Adult();
            sim.state.crime.member = true; sim.state.crime.rank = 2;
            var pr = Enter(sim, 56);
            Assert.IsTrue(pr.inGang && pr.protection);
            Assert.AreEqual(2, pr.post);

            // A newcomer asks for protection and owes a favour; the door of the gang needs respect.
            sim = Adult();
            pr = Enter(sim, 56);
            Assert.IsFalse(sim.crime.JoinInmateGang().success);
            Assert.IsTrue(sim.crime.AskProtection().success);
            Assert.IsTrue(pr.protection);
            Assert.AreEqual(1, pr.favorsOwed);
            Week(sim);
            Assert.AreEqual(2, pr.favorsOwed, "protection costs a favour every week");
            Assert.Less(pr.behavior, sim.content.crime.jail.behaviorStart, "and the good record");
            pr.respect = 50;
            Assert.IsTrue(sim.crime.JoinInmateGang().success);

            // Cash pays the debt, and nothing is created.
            double total = sim.economy.TotalMoney();
            double gang = sim.crime.Gang.balance;
            Assert.IsTrue(sim.crime.PayFavors().success);
            Assert.AreEqual(0, pr.favorsOwed);
            Assert.Greater(sim.crime.Gang.balance, gang);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // What is owed comes due outside: the gang is hostile and takes its money.
            sim = Adult();
            pr = Enter(sim, 14);
            pr.favorsOwed = 3; pr.inGang = true; pr.respect = 90;
            double before = sim.PlayerMoney;
            for (int i = 0; i < 3 && sim.state.crime.serving; i++) Week(sim);
            Assert.IsFalse(sim.state.crime.serving);
            Assert.IsTrue(sim.crime.Hostile, "a debt to the gang inside is a debt outside");
            Assert.IsTrue(sim.events.HasMark("pris_devedor"));
            Assert.Less(sim.PlayerMoney, before);
            Assert.Greater(sim.state.crime.rep, 0, "a name made inside");
        }

        [Test]
        public void A_fight_is_decided_by_the_body_and_can_cost_a_life()
        {
            var sim = Adult();
            var pr = Enter(sim, 56);
            pr.respect = 40;
            float resp = pr.respect, beh = pr.behavior, health = sim.Player.needs.health;
            sim.crime.SettleFight(true, 55);
            Assert.Greater(pr.respect, resp);
            Assert.Less(pr.behavior, beh);
            Assert.Less(sim.Player.needs.health, health);
            Assert.AreEqual(1, pr.fights);

            sim = Adult();
            pr = Enter(sim, 56);
            resp = pr.respect;
            sim.crime.SettleFight(false, 60);
            Assert.Less(pr.respect, resp, "losing costs respect");

            sim = Adult();
            Enter(sim, 56);
            sim.Player.needs.health = 4;
            sim.crime.SettleFight(false, 70);
            Assert.IsTrue(sim.state.meta.gameOver, "the fight killed the player");
            StringAssert.Contains("briga", sim.state.meta.causeOfDeath);

            // A fight the player provokes: the stronger wins more often.
            int strongWins = 0, weakWins = 0;
            for (int i = 0; i < 40; i++)
            {
                var a = Adult(100 + i); Enter(a, 56); a.Player.attr.fitness = 95; a.state.crime.prison.respect = 80;
                var b = Adult(100 + i); Enter(b, 56); b.Player.attr.fitness = 5; b.state.crime.prison.respect = 0;
                a.crime.ProvokeFight(); b.crime.ProvokeFight();
                if (a.state.crime.prison.respect > 80) strongWins++;
                if (b.state.crime.prison.respect > 0) weakWins++;
            }
            Assert.Greater(strongWins, weakWins);
        }

        // ---------------------------------------------------------------------------------------------- guard

        [Test]
        public void A_bribe_moves_the_money_to_a_guard_and_can_go_wrong()
        {
            var sim = Adult(7, null, 20000);
            var pr = Enter(sim, 100);
            string guardId = null;
            foreach (var c in sim.state.characters) if (c.job != null && c.job.professionId == "agente_penitenciario") { guardId = c.id; break; }
            string target = guardId != null ? sim.GetCharacter(guardId).accountId : World(sim);
            double dirty = 500;
            sim.economy.Transfer(World(sim), sim.crime.Stash.id, dirty, "Teste");
            double total = sim.economy.TotalMoney(), to = sim.GetAccount(target).balance;
            Assert.IsTrue(sim.crime.CanBribe("info", out _));
            var r = sim.crime.Bribe("info");
            Assert.IsTrue(r.success);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "the bribe is a transfer");
            Assert.Greater(sim.GetAccount(target).balance, to, "the guard is paid");
            Assert.Less(sim.crime.Dirty, dirty, "dirty money goes first");

            int wrong = 0, right = 0;
            for (int i = 0; i < 40; i++)
            {
                int added = pr.added;
                sim.crime.Bribe("info");
                if (pr.added > added) wrong++; else right++;
                pr.releaseDay = Math.Max(pr.releaseDay, sim.Today + 100);
            }
            Assert.Greater(wrong, 0, "a guard may turn the player in");
            Assert.Greater(right, 0, "and may not");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            Assert.IsFalse(sim.crime.CanBribe("vista", out _) && pr.plan <= 0, "nobody looks away without a plan");
            pr.plan = 30;
            sim.crime.Bribe("vista");
            sim.crime.Bribe("contrabando");
            sim.crime.Bribe("cela");
            sim.crime.Bribe("visita");

            var poor = Adult(8, null, 1);
            Enter(poor, 100);
            Assert.IsFalse(poor.crime.Bribe("cela").success, "no money, no favour");
        }

        // ---------------------------------------------------------------------------------------------- escape

        [Test]
        public void An_escape_is_planned_for_weeks_and_decided_in_a_few_moves()
        {
            var sim = Adult(5, null, 3000);
            var pr = Enter(sim, 100);
            Assert.IsFalse(sim.crime.CanEscape(out _), "no plan yet");
            float stealth = sim.Player.Skill("furtividade");
            for (int i = 0; i < 5; i++) { sim.crime.SetRoutine("fuga"); Week(sim); }
            Assert.Greater(pr.plan, 20, "the plan grows week by week");
            Assert.Greater(sim.Player.Skill("furtividade"), stealth);
            Assert.IsTrue(sim.crime.GetTools().success || pr.tools == 0);
            Assert.IsTrue(sim.crime.RecruitAccomplice().success || !pr.accomplice);
            pr.plan = 80;
            pr.tools = 2; pr.accomplice = true; pr.lookAway = 2;
            Assert.IsTrue(sim.crime.CanEscape(out _));
            Assert.IsTrue(sim.crime.TryEscape().success);
            Assert.IsTrue(sim.events.HasPending);
            Assert.AreEqual("prison", sim.content.events[sim.state.events.pending.eventId].context);
            int moves = 0;
            while (sim.events.HasPending && moves++ < 6)
            {
                var view = sim.events.GetPending();
                int pick = 1;
                for (int i = 1; i < view.choices.Count; i++) if (view.choices[i].enabled) { pick = i; break; }
                sim.events.Resolve(pick);
            }
            Assert.GreaterOrEqual(moves, 2, "two or three moves");
            Assert.LessOrEqual(moves, 3);
            Assert.IsFalse(sim.crime.CanEscape(out string why) && sim.state.crime.serving && pr.escapeStage > 0, why);
            Assert.AreEqual(0, pr.escapeStage, "the attempt is over");
            Assert.IsTrue(pr.fugitive || pr.added >= sim.content.crime.jail.escapeFailDays, "either out or caught");

            // Backing out in time costs the plan, not the days.
            sim = Adult(6);
            pr = Enter(sim, 100);
            pr.plan = 80;
            Assert.IsTrue(sim.crime.TryEscape().success);
            sim.events.Resolve(0);
            Assert.AreEqual(0, pr.escapeStage);
            Assert.IsTrue(pr.inside);
            Assert.AreEqual(0, pr.added);
            Assert.Less(pr.plan, 80);
        }

        [Test]
        public void A_failed_escape_costs_days_and_solitary_and_a_successful_one_makes_a_fugitive()
        {
            var sim = Adult(11);
            var pr = Enter(sim, 100);
            pr.plan = 70; pr.tools = 1; pr.behavior = 80;
            sim.crime.FailEscape();
            Assert.AreEqual(sim.content.crime.jail.escapeFailDays, pr.added);
            Assert.AreEqual(0, pr.behavior);
            Assert.IsTrue(pr.solitaryNext);
            Assert.AreEqual(0, pr.plan);
            Assert.IsTrue(pr.inside);

            sim = Adult(12);
            var s = sim.state.crime;
            pr = Enter(sim, 100);
            string home = sim.housing.PlayerHome;
            // a job and an office to lose
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                var prof = sim.content.professions["atendente"];
                if (type == null || !type.jobs.Exists(j => j.profession == prof.id)) continue;
                sim.career.Hire(sim.Player, b, prof, 0, false, false);
                break;
            }
            sim.crime.BecomeFugitive();
            Assert.IsTrue(pr.fugitive && sim.crime.OnTheRun);
            Assert.IsFalse(s.serving);
            Assert.AreEqual(100, s.heat);
            Assert.IsTrue(s.warrant, "the warrant stays open");
            Assert.Greater(pr.pendingDays, 90, "the sentence waits");
            Assert.IsNull(sim.Player.job, "no formal job for a fugitive");
            Assert.IsTrue(sim.events.HasMark("pris_foragido"));
            Assert.IsTrue(sim.crime.BarsProfession(sim.content.professions["atendente"], out string reason));
            StringAssert.Contains("Foragido", reason);
            Assert.IsFalse(sim.career.CheckRequirements(sim.Player, sim.content.professions["atendente"], out _, out _));
            sim.crime.CanCommit(sim.crime.Crime("furto_loja"), home, out string held);
            StringAssert.DoesNotContain("polícia já está", held, "wanted is not held: somebody on the run can still act");
            Assert.IsFalse(sim.events.HasPending, "being on the run is not an arrest at the station");

            // The police finds the fugitive sooner or later: what was left, and more.
            int pending = pr.pendingDays;
            TestSupport.LiveDays(sim, 400);
            Assert.IsFalse(pr.fugitive, "recaptured");
            Assert.IsTrue(s.record.Exists(r => r.text == "fuga da prisão"));
            Assert.IsFalse(sim.events.HasMark("pris_foragido"));
            Assert.GreaterOrEqual(s.prison.terms, 2, "the sentence was served again");
            Assert.IsFalse(s.serving);
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.IsNotEmpty(s.prison.summary);
        }

        [Test]
        public void A_recaptured_fugitive_serves_what_was_left_and_the_extra_days()
        {
            var sim = Adult(13);
            var pr = Enter(sim, 100);
            sim.crime.BecomeFugitive();
            int pending = pr.pendingDays;
            sim.crime.Recapture("Teste.");
            Assert.IsTrue(sim.state.crime.serving);
            Assert.AreEqual(pending + sim.content.crime.jail.recaptureExtra, sim.state.crime.prison.sentence);

            sim = Adult(14);
            Enter(sim, 100);
            sim.crime.BecomeFugitive();
            var s = sim.state.crime;
            Assert.IsTrue(sim.crime.SurrenderFugitive().success);
            Assert.IsTrue(s.serving);
            Assert.Less(s.prison.sentence - s.record[s.record.Count - 1].days, 101);
            Assert.AreEqual(sim.content.crime.jail.recaptureExtra / 2, s.record[s.record.Count - 1].days, "giving up costs half");
        }

        // ---------------------------------------------------------------------------------------------- riot

        [Test]
        public void A_riot_comes_when_the_ward_is_tense_and_the_choices_have_weight()
        {
            foreach (int side in new[] { 1, 2, 3 })
            {
                var sim = Adult(20 + side, c => c.riotChance = 1.1f);
                var pr = Enter(sim, 100);
                pr.tension = 90; pr.behavior = 50; pr.respect = 40; pr.inGang = true; pr.protection = true;
                int days = (int)(pr.releaseDay - pr.startDay);
                int tries = 0;
                while (pr.riotStage == 0 && tries++ < 20)
                {
                    Assert.IsTrue(sim.crime.RunWeek().success);
                    if (pr.riotStage == 0) TestSupport.ResolvePending(sim);
                }
                Assert.IsTrue(sim.events.HasPending, "the riot is the week's decision: stage " + pr.riotStage + " tension " + pr.tension + " weeks " + pr.weeks + " serving " + sim.state.crime.serving + " day " + (sim.Today - pr.startDay));
                Assert.AreEqual(1, pr.riotStage);
                Assert.AreEqual("pt_1", sim.state.events.pending.eventId);
                sim.events.Resolve(side == 1 ? ChoiceWith(sim, "Participar") : side == 2 ? ChoiceWith(sim, "esconder") : ChoiceWith(sim, "Ajudar os guardas"));
                Assert.IsTrue(sim.events.HasPending || pr.riotStage == 0, "a second move or the end");
                int guard = 0;
                while (sim.events.HasPending && guard++ < 4) sim.events.Resolve(0);
                Assert.AreEqual(0, pr.riotStage);
                if (sim.state.meta.gameOver) continue;   // the riot may kill: that is part of the risk
                if (side == 1)
                {
                    Assert.Greater(pr.added, 0, "joining costs days");
                    Assert.Greater(pr.respect, 40);
                    Assert.Less(pr.behavior, 50);
                    Assert.Greater(pr.plan, 0, "and may open a way out");
                }
                else if (side == 3)
                {
                    Assert.Greater(pr.reduced, 0, "helping the guards cuts the sentence");
                    Assert.Less(pr.respect, 40);
                    Assert.IsFalse(pr.inGang, "and the gang does not forget");
                }
                else Assert.AreEqual(0, pr.added);
                Assert.Less(pr.tension, 40, "the ward calms down");
                Assert.IsTrue(days > 0);
            }
        }

        // ---------------------------------------------------------------------------------------------- visits

        [Test]
        public void Family_visits_and_a_partner_may_leave_during_a_long_sentence()
        {
            // Visits: with affinity, the family comes; the bond is kept.
            var sim = Adult(31, c => { c.visitBase = 1f; c.incidentChance = 0; c.riotChance = 0; }, 3000, false);
            Relationship fam = null;
            foreach (var r in sim.Player.relationships) if (RelationshipSystem.IsFamily(r.kind) && (sim.GetCharacter(r.otherId)?.AgeYears(sim.Today) ?? 0) >= 12) { fam = r; break; }
            Assert.IsNotNull(fam, "the player has family");
            fam.affinity = 95;
            var pr = Enter(sim, 112);
            for (int i = 0; i < 8; i++) Week(sim);
            Assert.Greater(pr.visits, 0, "someone who is loved comes to see");
            Assert.Greater(fam.affinity, 55);

            // No visit: the bond with a partner cools until the relationship ends (the usual rules do the ending).
            sim = Adult(32, c => { c.visitBase = 0; c.incidentChance = 0; c.riotChance = 0; }, 3000, false);
            CharacterState mate = null;
            foreach (var c in sim.state.characters)
                if (c != sim.Player && c.alive && c.AgeYears(sim.Today) >= 22 && c.AgeYears(sim.Today) <= 35 && c.partnerId == "" && c.householdId != sim.Player.householdId) { mate = c; break; }
            Assert.IsNotNull(mate);
            sim.relationships.StartDating(mate);
            Assert.AreEqual(mate.id, sim.Player.partnerId);
            pr = Enter(sim, 168);
            for (int i = 0; i < 24 && sim.state.crime.serving; i++) Week(sim);
            Assert.IsTrue(pr.noVisit > 5, "weeks without a visit");
            Assert.AreEqual("", sim.Player.partnerId, "a partner who is never visited goes away");
        }

        // ---------------------------------------------------------------------------------------------- exit

        [Test]
        public void On_the_way_out_there_is_a_summary_marks_and_a_record()
        {
            var sim = Adult(41);
            var s = sim.state.crime;
            s.record.Add(new ConvictionState { day = sim.Today, days = 20, text = "teste" });
            float rep = sim.Player.attr.reputation;
            var pr = Enter(sim, 21);
            pr.respect = 90; pr.behavior = 90;
            for (int i = 0; i < 4 && s.serving; i++) { sim.crime.SetRoutine("trabalho"); Week(sim); }
            Assert.IsFalse(s.serving);
            StringAssert.Contains("Cumpriu", pr.summary);
            StringAssert.Contains("a menos", pr.summary);
            StringAssert.Contains("a mais", pr.summary);
            Assert.IsTrue(sim.events.HasMark("pris_cumpriu"));
            Assert.IsTrue(sim.events.HasMark("pris_respeitado"));
            Assert.AreEqual(1, s.record.Count, "the record stays as it was");
            Assert.AreEqual(pr.sentence - pr.reduced + pr.added, s.daysServed);
            Assert.GreaterOrEqual(sim.Player.attr.reputation, rep, "a good conduct helps the name");
            Assert.AreEqual(sim.content.crime.prison, sim.state.meta.locationPlaceId);
        }

        [Test]
        public void A_whole_sentence_goes_by_with_no_choice_at_all_and_never_waits()
        {
            var sim = Adult(51, null, 3000, false);   // the prison with all its incidents
            var s = sim.state.crime;
            s.member = true; s.rank = 1;
            sim.economy.Transfer(World(sim), sim.crime.Stash.id, 400, "Teste");
            double total = sim.economy.TotalMoney();
            Enter(sim, 140);
            Assert.IsTrue(s.serving);
            TestSupport.LiveDays(sim, 160);
            Assert.IsFalse(s.serving, "the sentence was served");
            Assert.IsFalse(sim.events.HasPending);
            Assert.IsFalse(sim.state.meta.gameOver);
            Assert.Greater(s.prison.weeks, 15);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0, "no money created or lost");
            // The skip the player uses does the same.
            sim = Adult(52, null, 3000, false);
            Enter(sim, 70);
            sim.skipper.Begin(SkipKind.Year);
            int guard = 0;
            while (guard++ < 100 && sim.state.crime.serving)
            {
                if (sim.skipper.Step()) { TestSupport.ResolvePending(sim); if (sim.state.crime.serving) sim.skipper.Begin(SkipKind.Year); }
            }
            Assert.IsFalse(sim.state.crime.serving, "the automatic skip carries the player through the sentence");
        }

        [Test]
        public void A_save_in_the_middle_of_a_sentence_loads_and_goes_on_the_same()
        {
            var sim = Adult(61, null, 3000, false);
            Enter(sim, 120);
            TestSupport.LiveDays(sim, 31);
            Assert.IsTrue(sim.state.crime.serving);
            string json = SaveSerializer.ToJson(sim);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(json));
            Assert.AreEqual(json, SaveSerializer.ToJson(loaded));
            TestSupport.LiveDays(sim, 40);
            TestSupport.LiveDays(loaded, 40);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded), "the same days, the same game");
            Assert.IsTrue(loaded.state.crime.serving);
            TestSupport.LiveDays(sim, 80);
            TestSupport.LiveDays(loaded, 80);
            Assert.IsFalse(loaded.state.crime.serving);
            Assert.AreEqual(SaveSerializer.ToJson(sim), SaveSerializer.ToJson(loaded));
        }

        [Test]
        public void A_save_from_before_the_weeks_loads_and_serves_the_sentence()
        {
            // Not yet started: handed down in the old format (days and "pending", no prison state).
            var sim = Adult(71);
            var s = sim.state.crime;
            s.jailPending = true; s.jailDays = 30;
            Assert.IsNull(s.prison);
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            loaded.crime.AfterAdvance();
            Assert.IsTrue(loaded.state.crime.serving);
            Assert.AreEqual(30, loaded.crime.DaysLeft);
            TestSupport.LiveDays(loaded, 40);
            Assert.IsFalse(loaded.state.crime.serving);
            Assert.GreaterOrEqual(loaded.state.crime.daysServed, 28);

            // Already inside, with no state of the weeks.
            sim = Adult(72);
            s = sim.state.crime;
            s.serving = true; s.jailDays = 21;
            loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            TestSupport.LiveDays(loaded, 40);
            Assert.IsFalse(loaded.state.crime.serving);
            Assert.IsFalse(loaded.state.meta.gameOver);
        }

        // ---------------------------------------------------------------------------------------------- arrest to release, page, content

        [Test]
        public void The_arrest_ends_in_a_prison_that_the_player_lives_week_by_week()
        {
            var sim = Adult(81);
            var s = sim.state.crime;
            s.cases.Add(new CaseState { id = sim.NewId("case"), crimeId = "assalto", title = "Caso de teste", evidence = 100, severity = 3, openedDay = sim.Today, lastDay = sim.Today });
            sim.time.Advance(GameCalendar.MinutesPerDay);
            Assert.IsTrue(sim.events.HasPending, "the arrest asks for a decision");
            long day = sim.Today;
            sim.events.Resolve(ChoiceWith(sim, "silêncio"));
            Assert.IsTrue(s.serving, "a sentence of weeks does not pass in one blow");
            Assert.AreEqual(day, sim.Today);
            Assert.AreEqual(1, s.record.Count);
            var page = sim.phone.Open("sombra");
            Assert.AreEqual("Prisão", page.title);
            TestSupport.LiveDays(sim, s.record[0].days + 10);
            Assert.IsFalse(s.serving);
        }

        [Test]
        public void The_prison_page_has_the_week_and_every_button_works()
        {
            var sim = Adult(91);
            Enter(sim, 56);
            var page = sim.phone.Open("sombra");
            Assert.AreEqual("Prisão", page.title);
            var titles = page.items.ConvertAll(i => i.title ?? "");
            Assert.IsTrue(titles.Exists(t => t.Contains("Pena restante")));
            Assert.IsTrue(titles.Exists(t => t.Contains("Comportamento")));
            Assert.IsTrue(titles.Exists(t => t.Contains("Trabalho")));
            Assert.IsTrue(titles.Exists(t => t.Contains("Passar a semana")));
            Assert.IsTrue(titles.Exists(t => t.Contains("Tentar a fuga")));
            Assert.IsTrue(titles.Exists(t => t.Contains("proteção")));
            int taps = 0;
            foreach (var item in page.items)
            {
                if (item.onTap == null || !item.enabled || item.title.Contains("Provocar")) continue;
                item.onTap(); taps++;
                TestSupport.ResolvePending(sim);
            }
            Assert.Greater(taps, 8);
            Assert.IsNotNull(page.rebuild());
        }

        [Test]
        public void The_content_of_the_prison_is_complete_and_uses_the_known_vocabulary()
        {
            var content = TestSupport.Content();
            var prison = content.eventList.FindAll(e => e.context == "prison");
            Assert.GreaterOrEqual(prison.Count, 14);
            foreach (string id in new[] { "pe_1", "pe_2", "pe_3", "pt_1", "pt_2", "pv_visita", "pr_favor_gangue", "pr_guarda_corrupto", "pr_provocacao" })
                Assert.IsTrue(content.events.ContainsKey(id), id);
            int weekly = prison.FindAll(e => e.id.StartsWith("pr_")).Count;
            Assert.GreaterOrEqual(weekly, 10);
            foreach (var m in CrimeSystem.PrisonMarks) Assert.IsTrue(content.marks.ContainsKey(m), m);
            var keys = new HashSet<string>(CrimeSystem.PrisonKeys);
            foreach (var e in prison)
            {
                Assert.GreaterOrEqual(e.choices.Count, 2, e.id);
                foreach (var c in e.conditions) if (c.type == "prison") Assert.IsTrue(keys.Contains(c.key), e.id + " asks for '" + c.key + "'");
                foreach (var ch in e.choices)
                {
                    foreach (var c in ch.conditions) if (c.type == "prison") Assert.IsTrue(keys.Contains(c.key), e.id + " asks for '" + c.key + "'");
                    var all = new List<EffectDef>(ch.effects);
                    foreach (var o in ch.outcomes) all.AddRange(o.effects);
                    foreach (var f in all) if (f.type == "prison") Assert.IsTrue(keys.Contains(f.key), e.id + " does '" + f.key + "'");
                }
            }
            var jail = content.crime.jail;
            Assert.GreaterOrEqual(jail.routines.Count, 5);
            foreach (string r in new[] { "ficar", "trabalho", "estudo", "exercicio", "gangue" }) Assert.IsTrue(jail.routines.Exists(x => x.id == r), r);
            foreach (var r in jail.routines) if (r.skill != "") Assert.IsTrue(content.skillNames.ContainsKey(r.skill), r.id + " trains an unknown skill");
        }
    
        // ---------------------------------------------------------------------------------------------- review

        [Test]
        public void The_gang_does_not_charge_its_own_and_life_outside_waits()
        {
            var sim = Adult();
            sim.state.crime.member = true; sim.state.crime.rank = 2;
            var pr = Enter(sim, 56);
            long start = sim.Today;
            Week(sim); Week(sim); Week(sim);
            Assert.AreEqual(0, pr.favorsOwed, "protection is not a debt for a member of the gang outside");
            Assert.Less(pr.behavior, sim.content.crime.jail.behaviorStart, "but it still costs the good record");
            foreach (var kv in sim.state.events.lastFired)
                if (kv.Value > start) Assert.AreEqual("prison", sim.content.events[kv.Key].context, kv.Key + " is life outside: it waits");
        }

        [Test]
        public void Somebody_on_the_run_can_still_act_and_being_caught_is_going_back()
        {
            var sim = Adult();
            var pr = Enter(sim, 56);
            sim.crime.BecomeFugitive();
            Assert.IsTrue(sim.crime.OnTheRun);
            int pending = pr.pendingDays;
            Assert.Greater(pending, 0);
            var theft = sim.crime.Crime("bater_carteira");
            string plaza = sim.content.placeList.Find(x => theft.places.Contains(x.type) && !x.offMap).id;
            bool can = sim.crime.CanCommit(theft, plaza, out string why);
            Assert.IsFalse(!can && why.Contains("polícia já está"), "wanted is not held");

            // A getaway that ends badly: back inside, with what was left and more.
            sim.crime.StartChase(40, "teste");
            sim.crime.ChaseGiveUp();
            Assert.IsFalse(sim.crime.OnTheRun);
            Assert.IsTrue(sim.state.crime.serving || sim.state.crime.jailPending);
            Assert.Greater(sim.state.crime.jailDays, pending);
        }
    }
}
