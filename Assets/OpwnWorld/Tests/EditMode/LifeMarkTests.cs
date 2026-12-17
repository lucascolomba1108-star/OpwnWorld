using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Long-term consequences: life marks, follow-up events, risky outcomes and the content rules that keep them honest.</summary>
    [TestFixture]
    public class LifeMarkTests
    {
        static EffectDef Fx(string type, string key = "", float value = 0, string text = "") => new EffectDef { type = type, key = key, value = value, text = text };
        static ConditionDef If(string type, string key = "", float value = 1) => new ConditionDef { type = type, key = key, value = value };

        static ChoiceDef Choice(string label, params EffectDef[] effects)
        {
            var c = new ChoiceDef { label = label, result = label + "." };
            c.effects.AddRange(effects);
            return c;
        }

        static EventDef Add(ContentDatabase content, string id, string context, params ChoiceDef[] choices)
        {
            var e = new EventDef { id = id, title = id, text = id, context = context, cooldownDays = 0 };
            e.choices.AddRange(choices);
            content.events[id] = e;
            content.eventList.Add(e);
            return e;
        }

        static MarkDef Mark(ContentDatabase content, string id)
        {
            var m = new MarkDef { id = id, name = id, desc = "teste" };
            content.marks[id] = m;
            content.markList.Add(m);
            return m;
        }

        static Simulation Game(ContentDatabase content, long seed = 7) =>
            Simulation.NewGame(content, new NewGameOptions { seed = seed, firstName = "Lucas", gender = Gender.Male });

        [Test]
        public void AChoiceLeavesAMarkAndItsConsequenceComesBackLater()
        {
            var content = TestSupport.FreshContent();
            Mark(content, "t_promessa");
            Add(content, "t_volta", "followup", Choice("Cumprir", Fx("need", "happiness", 5)), Choice("Fugir", Fx("need", "happiness", -5)))
                .conditions.Add(If("flag", "t_promessa"));
            Add(content, "t_inicio", "test", Choice("Prometer", Fx("flag", "t_promessa"), Fx("later", "t_volta", 3)));
            var sim = Game(content);

            Assert.IsTrue(sim.events.TriggerContext("test"));
            Assert.IsFalse(sim.events.HasPending, "a single choice resolves by itself");
            Assert.IsTrue(sim.events.HasMark("t_promessa"));
            Assert.AreEqual(1, sim.state.events.scheduled.Count);
            long due = sim.state.events.scheduled[0].dueDay;
            Assert.AreEqual(sim.Today + 3, due);

            // The save keeps both the mark and the consequence on its way.
            sim = Simulation.FromState(content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.IsTrue(sim.events.HasMark("t_promessa"));
            Assert.AreEqual(due, sim.state.events.scheduled[0].dueDay);

            bool came = false;
            for (int guard = 0; guard < 12 && !came; guard++)
            {
                sim.routine.RunUntil((sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60);
                if (!sim.events.HasPending) continue;
                if (sim.state.events.pending.eventId == "t_volta")
                {
                    came = true;
                    Assert.GreaterOrEqual(sim.Today, due, "not before its day");
                    Assert.AreEqual(2, sim.events.GetPending().choices.Count);
                }
                TestSupport.ResolvePending(sim);
            }
            Assert.IsTrue(came, "the follow-up came by itself");
            Assert.AreEqual(0, sim.state.events.scheduled.Count);
        }

        [Test]
        public void AConsequenceWaitsForItsConditionsAndIsDroppedWhenItsTimePassed()
        {
            var content = TestSupport.FreshContent();
            Mark(content, "t_chave");
            Add(content, "t_espera", "followup", Choice("Ok", Fx("need", "happiness", 1)), Choice("Não", Fx("need", "happiness", -1)))
                .conditions.Add(If("flag", "t_chave"));
            var sim = Game(content);
            sim.events.Schedule("t_espera", null, 1);
            sim.events.Schedule("t_espera", null, 1);
            Assert.AreEqual(1, sim.state.events.scheduled.FindAll(x => x.eventId == "t_espera").Count, "the same consequence is not queued twice");
            for (int i = 0; i < EventSystem.ScheduledGraceDays + 3; i++)
            {
                sim.routine.RunUntil((sim.Today + 1) * GameCalendar.MinutesPerDay + 6 * 60);
                if (sim.events.HasPending) Assert.AreNotEqual("t_espera", sim.state.events.pending.eventId, "its condition never held");
                TestSupport.ResolvePending(sim);
                if (sim.state.meta.gameOver) break;
            }
            // Real events answered on the way may have queued consequences of their own: only this one is looked at.
            Assert.IsFalse(sim.state.events.scheduled.Exists(x => x.eventId == "t_espera"), "dropped after the grace period");
        }

        [Test]
        public void WhatWasLivedOftenComesBackLess()
        {
            var content = TestSupport.FreshContent();
            Add(content, "t_velho", "test", Choice("Ok", Fx("stat", "t_velho", 1)));
            Add(content, "t_novo", "test", Choice("Ok", Fx("stat", "t_novo", 1)));
            var sim = Game(content);
            // Hold exposure constant for each independent draw. Otherwise the
            // initially new event stops being new after the very first hit.
            const int draws=256;
            for (int i = 0; i < draws; i++)
            {
                sim.state.events.seen["t_velho"]=12;
                sim.state.events.seen.Remove("t_novo");
                sim.state.events.lastDecisionDay=-1;
                Assert.IsTrue(sim.events.TriggerContext("test"));
                sim.state.events.seen.TryGetValue("t_novo",out int times);
                Assert.AreEqual(13,sim.state.events.seen["t_velho"]+times);
            }
            float old = sim.state.meta.Stat("t_velho"), fresh = sim.state.meta.Stat("t_novo");
            Assert.AreEqual(draws, old + fresh, 0.001f);
            Assert.Greater(fresh, old * 2, "a new event should outweigh one seen twelve times");
            sim.state.events.seen.Clear();
            for(int i=0;i<24;i++)
            {
                sim.state.events.lastDecisionDay=-1;
                Assert.IsTrue(sim.events.TriggerContext("test"));
            }
            Assert.AreEqual(24,sim.state.events.seen["t_velho"]+sim.state.events.seen["t_novo"]);
            var loaded = Simulation.FromState(content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(sim.state.events.seen["t_novo"], loaded.state.events.seen["t_novo"], "the count is part of the save");
        }

        [Test]
        public void ARiskyChoiceTurnsOnTheQualitiesOfThePlayer()
        {
            var content = TestSupport.FreshContent();
            var risky = Choice("Pular o muro");
            risky.outcomes.Add(new OutcomeDef { weightKey = "attr.fitness", result = "Passou.", effects = { Fx("stat", "t_passou", 1) } });
            risky.outcomes.Add(new OutcomeDef { weightKey = "attr.fitness", weightInvert = true, result = "Caiu.", effects = { Fx("stat", "t_caiu", 1) } });
            Add(content, "t_muro", "test", risky);

            var strong = Game(content, 11);
            strong.Player.attr.fitness = 100;
            var weak = Game(content, 11);
            weak.Player.attr.fitness = 0;
            var average = Game(content, 11);
            average.Player.attr.fitness = 50;
            for (int i = 0; i < 60; i++)
            {
                Assert.IsTrue(strong.events.TriggerContext("test"));
                Assert.IsTrue(weak.events.TriggerContext("test"));
                Assert.IsTrue(average.events.TriggerContext("test"));
            }
            Assert.AreEqual(60f, strong.state.meta.Stat("t_passou"));
            Assert.AreEqual(0f, strong.state.meta.Stat("t_caiu"));
            Assert.AreEqual(60f, weak.state.meta.Stat("t_caiu"));
            Assert.That(average.state.meta.Stat("t_passou"), Is.InRange(15f, 45f), "an even chance in the middle");
            Assert.AreEqual(60f, average.state.meta.Stat("t_passou") + average.state.meta.Stat("t_caiu"), "exactly one outcome each time");
        }

        [Test]
        public void AnOutcomeThatIsNotPossibleIsNeverDrawn()
        {
            var content = TestSupport.FreshContent();
            var c = Choice("Tentar");
            c.outcomes.Add(new OutcomeDef { weight = 50, conditions = { If("ageMin", "", 90) }, effects = { Fx("stat", "t_velho", 1) } });
            c.outcomes.Add(new OutcomeDef { weight = 1, effects = { Fx("stat", "t_jovem", 1) } });
            Add(content, "t_idade", "test", c);
            var sim = Game(content);
            for (int i = 0; i < 20; i++) sim.events.TriggerContext("test");
            Assert.AreEqual(0f, sim.state.meta.Stat("t_velho"));
            Assert.AreEqual(20f, sim.state.meta.Stat("t_jovem"));
        }

        [Test]
        public void AMarkWeighsEverySeasonAndAPassingOneWearsOff()
        {
            var content = TestSupport.FreshContent();
            var habit = Mark(content, "t_habito");
            habit.seasonal.Add(Fx("need", "health", -4));
            var phase = Mark(content, "t_fase");
            phase.fadeDays = 14;
            var sim = Game(content);
            sim.events.SetMark("t_habito");
            sim.events.SetMark("t_fase");
            Assert.AreEqual(2, sim.events.Marks().Count);
            sim.Player.needs.health = 80;
            sim.events.SeasonTick(sim.Today + 7);
            Assert.AreEqual(76f, sim.Player.needs.health, 0.001f);
            Assert.IsTrue(sim.events.HasMark("t_fase"));
            sim.events.SeasonTick(sim.Today + 14);
            Assert.IsFalse(sim.events.HasMark("t_fase"), "worn off");
            Assert.IsTrue(sim.events.HasMark("t_habito"), "for life");
            Assert.AreEqual(72f, sim.Player.needs.health, 0.001f);
            sim.events.ClearMark("t_habito");
            sim.events.SeasonTick(sim.Today + 21);
            Assert.AreEqual(72f, sim.Player.needs.health, 0.001f);
        }

        [Test]
        public void AnEventMarkedOnceNeverComesTwice()
        {
            var content = TestSupport.FreshContent();
            Add(content, "t_unico", "test", Choice("Viver", Fx("stat", "t_vezes", 1))).once = true;
            var sim = Game(content);
            Assert.IsTrue(sim.events.TriggerContext("test"));
            for (int i = 0; i < 5; i++) Assert.IsFalse(sim.events.TriggerContext("test"));
            Assert.AreEqual(1f, sim.state.meta.Stat("t_vezes"));
        }

        [Test]
        public void UpbringingBendsThePersonalityAndConditionsReadIt()
        {
            var sim = TestSupport.NewGame(3);
            var p = sim.Player;
            p.personality.kindness = 0.5f;
            Effects.Apply(sim, new List<EffectDef> { Fx("personality", "kindness", 10) }, null);
            Assert.AreEqual(0.6f, p.personality.kindness, 0.0001f);
            Assert.IsTrue(Conditions.Check(sim, If("traitAbove", "kindness", 55)));
            Assert.IsFalse(Conditions.Check(sim, If("traitBelow", "kindness", 55)));
            Effects.Apply(sim, new List<EffectDef> { Fx("personality", "kindness", -500) }, null);
            Assert.AreEqual(0f, p.personality.kindness, 0.0001f, "clamped");
        }

        [Test]
        public void NewConditionsReadTheStateOfTheWorld()
        {
            var sim = TestSupport.NewGame(5);
            Assert.IsTrue(Conditions.Check(sim, If("married", "", 0)));
            Assert.IsFalse(Conditions.Check(sim, If("hasChild")));
            Assert.IsTrue(Conditions.Check(sim, If("ownsBusiness", "", 0)));
            Assert.IsTrue(Conditions.Check(sim, If("city", sim.content.world.startDistrict)));
            Assert.IsFalse(Conditions.Check(sim, If("city", "praia")));
            Assert.AreEqual(GameCalendar.IsWeekend(sim.Today), Conditions.Check(sim, If("weekend")));
            Assert.IsTrue(Conditions.Check(sim, If("season", "", GameCalendar.SeasonOf(sim.Today))));
            Assert.IsTrue(Conditions.Check(sim, If("educationMin", "None")));
            Assert.IsFalse(Conditions.Check(sim, If("educationMin", "Superior")));
            sim.Player.skills["culinaria"] = 40;
            Assert.IsTrue(Conditions.Check(sim, If("skillAbove", "culinaria", 30)));
            Assert.IsTrue(Conditions.Check(sim, If("skillBelow", "culinaria", 50)));
        }

        // ------------------------------------------------------------------ content rules

        static IEnumerable<EffectDef> AllEffects(ContentDatabase content)
        {
            foreach (var e in content.events.Values)
                foreach (var c in e.choices)
                {
                    foreach (var fx in c.effects) yield return fx;
                    foreach (var o in c.outcomes) foreach (var fx in o.effects) yield return fx;
                }
            foreach (var a in content.activityList) foreach (var fx in a.effects) yield return fx;
        }

        static IEnumerable<ConditionDef> AllConditions(ContentDatabase content)
        {
            foreach (var e in content.events.Values)
            {
                foreach (var c in e.conditions) yield return c;
                foreach (var ch in e.choices)
                {
                    foreach (var c in ch.conditions) yield return c;
                    foreach (var o in ch.outcomes) foreach (var c in o.conditions) yield return c;
                }
            }
        }

        [Test]
        public void EveryMarkIsEarnedSomewhereAndMattersSomewhere()
        {
            var content = TestSupport.Content();
            var set = new HashSet<string>();
            var read = new HashSet<string>();
            foreach (var fx in AllEffects(content)) if (fx.type == "flag" && fx.value >= 0) set.Add(fx.key);
            foreach (var id in KinSystem.CodeMarks) set.Add(id);
            foreach (var id in SportsSystem.CodeMarks) set.Add(id);
            foreach (var id in CrimeSystem.PrisonMarks) set.Add(id);   // served a sentence, on the run, respected inside, owing the gang
            foreach (var id in MusicSystem.CodeMarks) set.Add(id);
            foreach (var id in CrimeSystem.BadgeMarks) set.Add(id);   // honest officer, officer thrown out
            foreach (var id in PoliticsSystem.CodeMarks) set.Add(id);   // elected, defeated, caught, removed, a word kept or broken   // a title, a season as the best, a whole career   // a divorce, the death of a pet: given by the family system itself
            foreach (var c in AllConditions(content)) if (c.type == "flag" || c.type == "flagDays") read.Add(c.key);
            foreach (var m in content.markList)
            {
                Assert.IsFalse(string.IsNullOrEmpty(m.name), m.id + ": name");
                Assert.IsTrue(set.Contains(m.id), "life mark '" + m.id + "' is never earned");
                Assert.IsTrue(read.Contains(m.id) || m.seasonal.Count > 0, "life mark '" + m.id + "' changes nothing: no event asks for it and it has no seasonal effect");
                Assert.Contains(m.tone, new[] { "", "good", "bad" }, m.id + ": tone");
            }
        }

        [Test]
        public void EveryFollowUpIsSetInMotionBySomething()
        {
            var content = TestSupport.Content();
            var scheduled = new HashSet<string>();
            foreach (var fx in AllEffects(content)) if (fx.type == "later") scheduled.Add(fx.key);
            foreach (var id in KinSystem.CodeFollowUps) scheduled.Add(id);   // relatives who call and old friends met by chance
            scheduled.Add(Neighborhood.ReturnEvent);  // scheduled on the actual return, including early returns
            foreach (var e in content.eventList)
                if (e.context == "followup") Assert.IsTrue(scheduled.Contains(e.id), "follow-up '" + e.id + "' is never scheduled");
        }

        [Test]
        public void NoChoiceIsWithoutConsequence()
        {
            var content = TestSupport.Content();
            var empty = new List<string>();
            foreach (var e in content.events.Values)
            {
                // Walking past an encounter on the street is the one choice that may leave things as they are.
                int free = e is StreetEventDef ? 1 : 0;
                foreach (var c in e.choices)
                {
                    bool outcomes = c.outcomes.Count > 0 && c.outcomes.TrueForAll(o => o.effects.Count > 0);
                    if (c.effects.Count == 0 && !outcomes && free-- <= 0) empty.Add(e.id + " / " + c.label);
                    if (c.outcomes.Count == 1) empty.Add(e.id + " / " + c.label + " (a single outcome is not a risk)");
                    Assert.IsFalse(string.IsNullOrEmpty(c.label), e.id + ": choice without label");
                }
            }
            Assert.IsEmpty(empty, "choices that change nothing:\n" + string.Join("\n", empty.ToArray()));
        }

        [Test]
        public void TheCatalogueIsSplitInPartsThatAllLoad()
        {
            var content = TestSupport.Content();
            foreach (string part in ContentDatabase.EventParts) FileAssert.Exists(System.IO.Path.Combine(TestSupport.ContentDir(), part + ".json"));
            foreach (string part in ContentDatabase.ActivityParts) FileAssert.Exists(System.IO.Path.Combine(TestSupport.ContentDir(), part + ".json"));
            Assert.GreaterOrEqual(content.eventList.Count, 68);
            Assert.GreaterOrEqual(content.activityList.Count, 160);
        }
    }
}
