using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>
    /// Plays the game the way the interface does — tapping random places, objects, people, phone buttons and time
    /// skips for decades — and checks that nothing throws and that the books still balance.
    /// It exercises every path the UI can reach without needing the engine.
    /// </summary>
    [TestFixture]
    public class PlaythroughFuzzTests
    {
        static int actions, succeeded;

        static List<InteractionTarget> Targets(Simulation sim)
        {
            var list = new List<InteractionTarget>();
            var where = sim.npcs.Whereabouts(sim.Now);
            foreach (var place in sim.content.placeList)
            {
                list.Add(InteractionTarget.Place(place.id));
                if (where.TryGetValue(place.id, out var people))
                    foreach (var npc in people) list.Add(InteractionTarget.Npc(npc.id, place.id));
            }
            foreach (var o in sim.world.objects)
                list.Add(InteractionTarget.Object(o.placeId, o.type, o.owner ?? ""));
            return list;
        }

        static void TapRandomOption(Simulation sim, Random random, List<InteractionOption> options, int depth = 0)
        {
            var enabled = options.FindAll(o => o.enabled && (o.execute != null || o.children != null));
            if (enabled.Count == 0 || depth > 4) return;
            var pick = enabled[random.Next(enabled.Count)];
            Assert.IsFalse(string.IsNullOrEmpty(pick.label), "option without label");
            if (pick.children != null) TapRandomOption(sim, random, pick.children() ?? new List<InteractionOption>(), depth + 1);
            else
            {
                var result = pick.execute();
                Assert.IsNotNull(result, "action '" + pick.label + "' returned no result");
                actions++;
                if (result.success) succeeded++;
            }
        }

        static void BrowsePage(UiPage page, Random random, int depth = 0)
        {
            if (page == null || depth > 3) return;
            Assert.IsNotNull(page.title);
            var buttons = page.items.FindAll(i => i.enabled && i.onTap != null);
            if (buttons.Count == 0) return;
            var item = buttons[random.Next(buttons.Count)];
            var next = item.onTap();
            if (next != null) BrowsePage(next, random, depth + 1);
            else if (page.rebuild != null) Assert.IsNotNull(page.rebuild());
        }

        static void AnswerEvents(Simulation sim, Random random)
        {
            int guard = 0;
            while (sim.events.HasPending && guard++ < 10)
            {
                var view = sim.events.GetPending();
                if (view == null) break;
                var choices = new List<int>();
                for (int i = 0; i < view.choices.Count; i++) if (view.choices[i].enabled) choices.Add(i);
                sim.events.Resolve(choices.Count > 0 ? choices[random.Next(choices.Count)] : 0);
            }
        }

        [TestCase(11)]
        [TestCase(202)]
        [TestCase(3003)]
        public void RandomPlayNeverBreaksTheSimulation(int seed)
        {
            actions = succeeded = 0;
            var sim = TestSupport.NewGame(seed);
            var random = new Random(seed);
            double total = sim.economy.TotalMoney();
            var kinds = (SkipKind[])Enum.GetValues(typeof(SkipKind));
            var storage = new MemoryStorage();

            for (int step = 0; step < 2500 && !sim.state.meta.gameOver; step++)
            {
                int roll = random.Next(100);
                if (roll < 55)
                {
                    var targets = Targets(sim);
                    var target = targets[random.Next(targets.Count)];
                    Assert.IsFalse(string.IsNullOrEmpty(sim.interactions.Title(target)));
                    sim.interactions.Subtitle(target);
                    TapRandomOption(sim, random, sim.interactions.GetOptions(target));
                }
                else if (roll < 70)
                {
                    var apps = sim.phone.GetApps().FindAll(a => a.unlocked);
                    if (apps.Count > 0) BrowsePage(sim.phone.Open(apps[random.Next(apps.Count)].def.id), random);
                }
                else if (roll < 76) BrowsePage(CharacterPages.Build(sim), random);
                else if (roll < 82)
                {
                    var options = sim.routine.Options();
                    var pick = options[random.Next(options.Count)];
                    sim.routine.SetSlot(random.Next(7), (DayPeriod)random.Next(4), pick.id);
                }
                else if (roll < 97)
                {
                    // Weighted towards long skips so the run covers a whole life.
                    var kind = random.Next(3) == 0 ? kinds[random.Next(kinds.Length)] : (random.Next(2) == 0 ? SkipKind.Year : SkipKind.Week);
                    sim.skipper.Begin(kind);
                    int guard = 0;
                    while (!sim.skipper.Step(7) && guard++ < 200) { }
                    Assert.IsFalse(sim.skipper.Running, "skip did not finish");
                    Assert.IsNotNull(sim.skipper.Summary);
                }
                else
                {
                    SaveSerializer.Save(sim, storage);
                    sim = SaveSerializer.Load(sim.content, storage);
                    Assert.IsNotNull(SaveSerializer.ReadSummary(storage));
                }
                AnswerEvents(sim, random);

                var p = sim.Player;
                foreach (var key in Needs.Keys)
                {
                    float v = p.needs.Get(key);
                    Assert.IsTrue(v >= 0f && v <= 100f && !float.IsNaN(v), key + " out of range: " + v);
                }
                Assert.IsTrue(sim.PlayerMoney >= -0.01, "negative balance: " + sim.PlayerMoney);
            }

            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "money was created or destroyed");
            Assert.Greater(sim.PlayerAge, 6, "time should have passed");
            Assert.Greater(succeeded, 100, "the run should have performed many successful actions");
            TestContext.WriteLine("seed " + seed + ": idade final " + sim.PlayerAge + (sim.state.meta.gameOver ? " (fim da vida: " + sim.state.meta.causeOfDeath + ")" : "")
                + ", " + actions + " ações (" + succeeded + " com sucesso), cargo: " + sim.career.Title(sim.Player)
                + ", escolaridade: " + sim.education.Describe(sim.Player) + ", relações: " + sim.Player.relationships.Count
                + ", empresas: " + sim.business.OwnedBy(sim.Player.id).Count);
        }
    }
}
