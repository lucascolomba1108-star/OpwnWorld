using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Conversations with NPCs: content integrity, declared consequences, child safety, termination and persistence.</summary>
    [TestFixture]
    public class DialogueTests
    {
        static void SetPlayerAge(Simulation sim, int age) =>
            sim.Player.birthDay = sim.Today - (long)age * GameCalendar.DaysPerYear - 100;

        /// <summary>Back to mid-morning of the same day, so a long sweep never crosses midnight.</summary>
        static void ResetClock(Simulation sim) => sim.state.clock = sim.Today * GameCalendar.MinutesPerDay + 10 * 60;

        static List<CharacterState> Npcs(Simulation sim)
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters) if (c != sim.Player && c.alive) list.Add(c);
            return list;
        }

        [Test]
        public void ContentIsValidAndLargeEnough()
        {
            var db = TestSupport.Content();
            var problems = DialogueValidator.Check(db);
            Assert.IsEmpty(problems, string.Join("\n", problems.ToArray()));

            var texts = new HashSet<string>();
            var categories = new HashSet<string>();
            foreach (var t in db.dialogues.topics)
            {
                categories.Add(t.category);
                foreach (var l in t.lines)
                {
                    texts.Add(l.text);
                    var tokens = DialogueContext.Tokens(l.text);
                    Assert.IsNotNull(tokens, t.id + "/" + l.id + ": unbalanced braces");
                    foreach (var token in tokens)
                        Assert.IsTrue(DialogueContext.IsGenderForm(token) || Array.IndexOf(DialogueContext.Placeholders, token) >= 0,
                                      t.id + "/" + l.id + ": unknown placeholder {" + token + "}");
                }
                foreach (var r in t.replies)
                {
                    Assert.IsNotNull(DialogueContext.Tokens(r.text), t.id + "/" + r.id);
                    if (r.leads != "")
                        Assert.IsTrue(db.dialogues.topics.Exists(o => o.role == "body" && (o.id == r.leads || o.category == r.leads)),
                                      t.id + "/" + r.id + " leads nowhere: " + r.leads);
                    foreach (var x in r.reactions) texts.Add(x.text);
                }
                if (t.category == "flirt" || t.category == "romance") Assert.IsTrue(t.adult, t.id + " must be adults only");
                Assert.IsFalse(t.adult && t.kidSafe, t.id);
            }
            Assert.GreaterOrEqual(texts.Count, 150, "distinct NPC lines");
            foreach (var c in new[] { "greeting", "smalltalk", "family", "school", "work", "gossip", "advice", "flirt", "comfort", "argue", "makeup", "kids" })
                Assert.IsTrue(categories.Contains(c), "no topic in category " + c);
        }

        [TestCase(7, 0)]
        [TestCase(7, 15)]
        [TestCase(21, 30)]
        public void ConversationsEndAndApplyWhatTheyDeclare(int seed, int playerAge)
        {
            var sim = TestSupport.NewGame(seed);
            if (playerAge > 0) SetPlayerAge(sim, playerAge);
            var random = new Random(seed);
            var cfg = sim.dialogue.Settings;
            double total = sim.economy.TotalMoney();
            int talked = 0;
            foreach (var npc in Npcs(sim))
            {
                ResetClock(sim);
                var view = sim.dialogue.Start(npc);
                if (view == null) continue;
                talked++;
                var rel = sim.relationships.Ensure(npc);
                int steps = 0;
                while (!view.ended)
                {
                    Assert.Less(steps++, cfg.maxExchanges, "conversation with " + npc.id + " does not end");
                    Assert.GreaterOrEqual(view.replies.Count, 2);
                    Assert.LessOrEqual(view.replies.Count, 4);
                    foreach (var line in view.lines) Assert.IsTrue(line != "" && line.IndexOf('{') < 0, "bad line: " + line);
                    var open = new List<int>();
                    for (int i = 0; i < view.replies.Count; i++)
                    {
                        Assert.IsTrue(view.replies[i].text.IndexOf('{') < 0, view.replies[i].text);
                        if (view.replies[i].enabled) open.Add(i);
                        else Assert.AreNotEqual("", view.replies[i].detail, "a locked reply shows why");
                    }
                    Assert.IsNotEmpty(open, view.topicId + ": no reply can be given");
                    int pick = open[random.Next(open.Count)];
                    var def = sim.dialogue.Topic(view.topicId).replies.Find(r => r.id == view.replies[pick].id);
                    float before = rel.affinity;
                    long clock = sim.Now;
                    view = sim.dialogue.Choose(pick);
                    Assert.AreEqual(MathUtil.Clamp100(before + def.affinity), rel.affinity, 0.001f, "affinity of " + def.id);
                    Assert.AreEqual(cfg.minutesPerExchange + def.minutes, sim.Now - clock, "calendar time of " + def.id);
                    Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "money is only transferred");
                }
                Assert.IsFalse(sim.dialogue.Active);
                Assert.GreaterOrEqual(view.exchange, cfg.minExchanges);
                Assert.LessOrEqual(view.exchange, cfg.maxExchanges);
                Assert.AreNotEqual("", view.summary);
                Assert.AreEqual(1, sim.dialogue.Memory(npc).talks);
            }
            Assert.Greater(talked, 5);
        }

        [TestCase(0)]
        [TestCase(12)]
        [TestCase(16)]
        [TestCase(30)]
        public void ChildrenNeverGetAdultTopics(int playerAge)
        {
            var sim = TestSupport.NewGame(33);
            if (playerAge > 0) SetPlayerAge(sim, playerAge);
            var random = new Random(playerAge);
            foreach (var npc in Npcs(sim))
            {
                // Worst case: the save claims a romance and a flirting past with this person.
                var rel = sim.relationships.Ensure(npc);
                rel.kind = RelationKind.Partner;
                rel.affinity = 80;
                sim.dialogue.Memory(npc).flags["flirted"] = sim.Today - 3;
                ResetClock(sim);
                var ctx = sim.dialogue.BuildContext(npc);
                foreach (var t in sim.content.dialogues.topics)
                {
                    if (!sim.dialogue.IsEligible(ctx, t)) continue;
                    if (!ctx.bothAdults) Assert.IsFalse(t.adult || t.category == "flirt" || t.category == "romance", t.id + " offered to a minor");
                    if (ctx.childInvolved) Assert.IsTrue(t.kidSafe, t.id + " offered with a child in the conversation");
                }
                var view = sim.dialogue.Start(npc);
                int guard = 0;
                while (view != null && !view.ended && guard++ < 8)
                {
                    var topic = sim.dialogue.Topic(view.topicId);
                    if (!ctx.bothAdults) Assert.IsFalse(topic.adult, topic.id);
                    if (ctx.childInvolved) Assert.IsTrue(topic.kidSafe, topic.id);
                    var open = new List<int>();
                    for (int i = 0; i < view.replies.Count; i++)
                    {
                        if (!ctx.bothAdults) Assert.IsFalse(topic.replies.Find(r => r.id == view.replies[i].id).adult, topic.id);
                        if (view.replies[i].enabled) open.Add(i);
                    }
                    view = open.Count == 0 ? sim.dialogue.Leave() : sim.dialogue.Choose(open[random.Next(open.Count)]);
                }
            }
        }

        [Test]
        public void MemorySurvivesSaveAndLoad()
        {
            var sim = TestSupport.NewGame(5);
            CharacterState npc = null;
            foreach (var c in Npcs(sim))
            {
                var res = sim.dialogue.RunAuto(c);
                if (res != null && res.success) { npc = c; break; }
            }
            Assert.IsNotNull(npc, "nobody to talk to");
            var mem = sim.dialogue.Memory(npc);
            mem.flags["promised_visit"] = sim.Today;
            Assert.AreEqual(1, mem.talks);
            Assert.IsNotEmpty(mem.topics);

            var storage = new MemoryStorage();
            SaveSerializer.Save(sim, storage);
            var loaded = SaveSerializer.Load(TestSupport.Content(), storage);
            var again = loaded.dialogue.Memory(loaded.GetCharacter(npc.id));
            Assert.AreEqual(Json.Serialize(mem), Json.Serialize(again));
            Assert.IsTrue(again.flags.ContainsKey("promised_visit"));
        }

        [Test]
        public void TalkOptionRunsAWholeConversationAndRespectsTheDailyLimit()
        {
            var sim = TestSupport.NewGame(9);
            ResetClock(sim);
            double total = sim.economy.TotalMoney();
            CharacterState npc = null;
            InteractionOption talk = null;
            foreach (var c in Npcs(sim))
            {
                if (!sim.dialogue.CanTalk(c, out _)) continue;
                talk = sim.interactions.GetOptions(InteractionTarget.Npc(c.id, sim.npcs.PlaceAt(c, sim.Now) ?? "")).Find(o => o.id == "talk");
                if (talk != null && talk.enabled) { npc = c; break; }
            }
            Assert.IsNotNull(npc, "no talk option found");
            Assert.AreEqual(npc.id, talk.dialogueNpcId);
            long clock = sim.Now;
            var result = talk.execute();
            Assert.IsNotNull(result);
            Assert.IsTrue(result.success, result.message);
            Assert.GreaterOrEqual(sim.Now - clock, 10);
            Assert.IsFalse(sim.dialogue.Active);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            for (int i = 0; i < 5; i++) sim.dialogue.RunAuto(npc);
            Assert.IsFalse(sim.dialogue.CanTalk(npc, out string reason));
            Assert.AreNotEqual("", reason);
            Assert.IsNull(sim.dialogue.Start(npc));
        }
    }
}
