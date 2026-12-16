using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Tastes, gifts, grudges, gossip, apologies and asking people out.</summary>
    [TestFixture]
    public class BondTests
    {
        static Simulation Adult(long seed = 21)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 19);
            return sim;
        }

        /// <summary>An adult the player knows, from another household, alive and not family.</summary>
        static CharacterState Someone(Simulation sim, float affinity, int skip = 0)
        {
            foreach (var c in sim.state.characters)
            {
                if (c == sim.Player || !c.alive || c.householdId == sim.Player.householdId) continue;
                int age = c.AgeYears(sim.Today);
                if (age < 20 || age > 60) continue;
                var existing = sim.Player.GetRelationship(c.id);
                if (existing != null && RelationshipSystem.IsFamily(existing.kind)) continue;
                if (skip-- > 0) continue;
                var r = sim.relationships.Ensure(c);
                r.affinity = affinity;
                var back = c.GetRelationship(sim.Player.id);
                if (back != null) back.affinity = affinity;
                sim.npcs.Remember(c, "um bom momento com você", 1f);   // makes sure the mind exists
                c.mind.memories.Clear();
                return c;
            }
            Assert.Fail("no suitable person");
            return null;
        }

        [Test]
        public void EveryoneHasTastesOfTheirOwnAndTheyNeverChange()
        {
            var sim = TestSupport.NewGame(4);
            var seen = new HashSet<string>();
            int people = 0;
            foreach (var c in sim.state.characters)
            {
                if (c == sim.Player || !c.alive || c.AgeYears(sim.Today) < 18) continue;
                var likes = sim.bonds.Likes(c);
                var dislike = sim.bonds.Dislike(c);
                Assert.AreEqual(BondSystem.LikesPerPerson, likes.Count, c.id);
                Assert.IsNotNull(dislike);
                foreach (var t in likes)
                {
                    Assert.AreNotEqual(dislike.id, t.id);
                    Assert.AreEqual(1, sim.bonds.Feeling(c, t.id));
                    Assert.LessOrEqual(t.minAge, c.AgeYears(sim.Today));
                }
                Assert.AreEqual(-1, sim.bonds.Feeling(c, dislike.id));
                seen.Add(likes[0].id + "+" + likes[1].id + "-" + dislike.id);
                people++;
                if (people >= 60) break;
            }
            Assert.Greater(seen.Count, people / 2, "people differ from one another");
            // The same person in a game loaded again likes the same things.
            var again = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            foreach (var c in sim.state.characters)
            {
                if (c == sim.Player || c.AgeYears(sim.Today) < 18) continue;
                var twin = again.GetCharacter(c.id);
                Assert.AreEqual(sim.bonds.Likes(c)[0].id, again.bonds.Likes(twin)[0].id);
                Assert.AreEqual(sim.bonds.Dislike(c).id, again.bonds.Dislike(twin).id);
                // People change with the years; what they love was settled when the player met it.
                string before = sim.bonds.Likes(c)[0].id + sim.bonds.Likes(c)[1].id + sim.bonds.Dislike(c).id;
                c.personality.extroversion = 1f - c.personality.extroversion;
                c.personality.diligence = 1f - c.personality.diligence;
                c.personality.kindness = 1f - c.personality.kindness;
                Assert.AreEqual(before, sim.bonds.Likes(c)[0].id + sim.bonds.Likes(c)[1].id + sim.bonds.Dislike(c).id);
                break;
            }
        }

        [Test]
        public void FriendsRememberTheBirthdayAndTheHurtOnesForget()
        {
            var sim = Adult();
            foreach (var r in sim.Player.relationships) r.affinity = System.Math.Min(r.affinity, 30);   // only the two below count
            var friend = Someone(sim, 85);
            var hurt = Someone(sim, 85, 1);
            Assert.AreNotSame(friend, hurt);
            sim.bonds.Hurt(hurt, 30, "você me humilhou");
            Assert.IsTrue(sim.bonds.Holds(hurt));
            var purse = sim.GetAccount(friend.accountId);
            purse.balance += 5000;
            double had = purse.balance, world = sim.economy.World.balance;
            int presents = Presents(sim);
            sim.Player.birthDay = sim.Today - 19L * GameCalendar.DaysPerYear;
            sim.state.phone.messages.Clear();

            sim.bonds.DayStart(sim.Today);

            Assert.IsTrue(sim.state.phone.messages.Exists(m => m.fromId == friend.id && m.text.Contains("Feliz aniversário")));
            Assert.IsFalse(sim.state.phone.messages.Exists(m => m.fromId == hurt.id), "whoever holds a grudge says nothing");
            Assert.AreEqual(presents + 1, Presents(sim), "a close friend brings a present");
            Assert.Less(purse.balance, had, "and paid for it");
            Assert.AreEqual(had - purse.balance, sim.economy.World.balance - world, 0.01, "the money went to the shops");
            int count = sim.state.phone.messages.Count;
            sim.bonds.DayStart(sim.Today);
            Assert.AreEqual(count, sim.state.phone.messages.Count, "once a year");
        }

        static int Presents(Simulation sim)
        {
            int n = 0;
            foreach (var i in sim.content.itemList) if (i.category == "presentes") n += sim.Player.ItemCount(i.id);
            return n;
        }

        [Test]
        public void AFriendPutsInAWordForAVacancyAndAnswersForIt()
        {
            var sim = Adult();
            if (sim.Player.job != null) sim.career.Quit(sim.Player);
            // A vacancy the player could take, at a place where somebody works.
            JobOpening vacancy = null;
            CharacterState friend = null;
            foreach (var o in sim.career.GetOpenings(sim.Player))
            {
                if (!o.eligible || o.freelance) continue;
                foreach (var id in sim.GetBusiness(o.businessId).employeeIds)
                {
                    var c = sim.GetCharacter(id);
                    if (c == null || !c.alive || c == sim.Player || c.householdId == sim.Player.householdId) continue;
                    friend = c; vacancy = o; break;
                }
                if (friend != null) break;
            }
            Assert.IsNotNull(friend, "nobody works where there is a vacancy");
            foreach (var r in sim.Player.relationships) r.affinity = System.Math.Min(r.affinity, 40);
            sim.relationships.Ensure(friend).affinity = 90;
            sim.npcs.Remember(friend, "um bom momento com você", 1f);

            Assert.AreEqual(0f, sim.bonds.ReferralBonus(vacancy.businessId));
            for (int i = 0; i < 80 && sim.bonds.ReferralBonus(vacancy.businessId) == 0; i++) sim.bonds.DayStart(sim.Today);
            Assert.AreEqual(BondSystem.ReferralPoints, sim.bonds.ReferralBonus(vacancy.businessId), "the friend vouched for the player");
            Assert.AreSame(friend, sim.bonds.Referrer(vacancy.businessId));
            Assert.IsTrue(sim.state.phone.messages.Exists(m => m.fromId == friend.id && m.text.Contains("vaga")));

            foreach (var o in sim.career.GetOpenings(sim.Player))
                if (o.businessId == vacancy.businessId && o.professionId == vacancy.professionId && o.shiftId == vacancy.shiftId) vacancy = o;
            var result = sim.career.Interview(vacancy);
            StringAssert.Contains(friend.firstName, result.message);
            Assert.AreEqual(BondSystem.ReferralPoints, sim.state.events.interview.points, "the interview starts ahead");
            var prof = sim.content.professions[vacancy.professionId];
            int guard = 0;
            while (sim.events.HasPending && guard++ < 10)
            {
                if (sim.state.events.interview != null) sim.state.events.interview.points = 200;   // the answers are not what is tested here
                sim.events.Resolve(0);
            }
            Assert.IsNotNull(sim.Player.job);
            Assert.AreEqual(vacancy.businessId, sim.Player.job.businessId);
            Assert.AreEqual(friend.id, sim.state.social.vouchedBy);
            Assert.AreEqual(0f, sim.bonds.ReferralBonus(vacancy.businessId), "a word is good for one vacancy");

            float before = sim.npcs.MemoryBalance(friend);
            sim.career.Fire(sim.Player, "teste");
            Assert.Less(sim.npcs.MemoryBalance(friend), before, "the friend who vouched is left looking bad");
            Assert.Greater(sim.bonds.Grudge(friend), 0f);
            Assert.AreEqual("", sim.state.social.vouchedBy);
        }

        static ItemDef GiftFor(Simulation sim, string taste)
        {
            foreach (var i in sim.content.itemList) if (i.category == "presentes" && i.gift == taste) return i;
            return null;
        }

        [Test]
        public void AGiftTheyLoveIsWorthMoreAndTellsThePlayerSomething()
        {
            var sim = Adult();
            CharacterState npc = null;
            ItemDef loved = null, hated = null;
            for (int k = 0; k < 40 && (loved == null || hated == null); k++)
            {
                npc = Someone(sim, 40, k);
                loved = hated = null;
                foreach (var t in sim.bonds.Likes(npc)) loved = loved ?? GiftFor(sim, t.id);
                hated = GiftFor(sim, sim.bonds.Dislike(npc).id);
            }
            Assert.IsNotNull(loved, "someone loves something that can be bought");
            Assert.IsNotNull(hated);
            Assert.Greater(sim.bonds.GiftValue(npc, loved), sim.bonds.GiftValue(npc, hated) * 2f);

            sim.Player.items[loved.id] = 1;
            sim.Player.items[hated.id] = 1;
            var options = new List<InteractionOption>();
            sim.relationships.CollectActions(npc, options);
            Assert.IsTrue(options.Exists(o => o.id == "gift_" + loved.id), "the gift is offered in the menu of the person");
            float before = sim.Player.GetRelationship(npc.id).affinity;
            var res = sim.bonds.Give(npc, loved);
            Assert.IsTrue(res.success);
            Assert.AreEqual(0, sim.Player.ItemCount(loved.id));
            float gained = sim.Player.GetRelationship(npc.id).affinity - before;
            Assert.Greater(gained, 8f);
            Assert.IsTrue(sim.bonds.Knows(npc, loved.gift), "now the player knows");
            StringAssert.Contains("adora", res.message);

            before = sim.Player.GetRelationship(npc.id).affinity;
            sim.bonds.Give(npc, hated);
            Assert.Less(sim.Player.GetRelationship(npc.id).affinity - before, gained * 0.5f);
            Assert.IsTrue(sim.bonds.Knows(npc, hated.gift));
            // What the player knows survives the save.
            var again = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.IsTrue(again.bonds.Knows(again.GetCharacter(npc.id), loved.gift));
        }

        [Test]
        public void BeingHurtTurnsIntoAGrudgeThatChangesHowTheyTreatThePlayer()
        {
            var sim = Adult();
            var npc = Someone(sim, 60);
            npc.personality.kindness = 0.3f;
            Assert.IsFalse(sim.bonds.Holds(npc));
            Assert.GreaterOrEqual((int)sim.npcs.AttitudeToPlayer(npc), (int)NpcAttitude.Warm);

            sim.relationships.Converse(npc, -7f, "você marcou e não apareceu");
            sim.relationships.Converse(npc, -7f, "você marcou e não apareceu");
            Assert.IsTrue(sim.bonds.Holds(npc), "stood up twice: hurt");
            Assert.AreEqual("você marcou e não apareceu", npc.mind.grudgeText);
            Assert.LessOrEqual((int)sim.npcs.AttitudeToPlayer(npc), (int)NpcAttitude.Cold);
            Assert.AreNotEqual("", sim.initiative.InviteBlock(npc), "will not go out");

            // Kindness counts for half while the grudge lasts.
            float before = sim.Player.GetRelationship(npc.id).affinity;
            sim.relationships.Converse(npc, 4f);
            Assert.AreEqual(2f, sim.Player.GetRelationship(npc.id).affinity - before, 0.01f);

            var options = new List<InteractionOption>();
            sim.relationships.CollectActions(npc, options);
            Assert.IsTrue(options.Exists(o => o.id == "apologize"));
            Assert.IsFalse(options.Exists(o => o.id.StartsWith("gift_")), "first make peace");
        }

        [Test]
        public void AGrudgeCoolsDownAloneAndFasterInKindPeople()
        {
            var sim = Adult();
            var kind = Someone(sim, 50, 0);
            var harsh = Someone(sim, 50, 1);
            kind.personality.kindness = 0.9f;
            harsh.personality.kindness = 0.1f;
            kind.mind.grudge = harsh.mind.grudge = 18f;
            kind.mind.grudgeDay = harsh.mind.grudgeDay = sim.Today;
            int weeksKind = 0, weeksHarsh = 0;
            for (int w = 1; w <= 12; w++)
            {
                sim.bonds.WeekTick(sim.Today + w * 7);
                if (sim.bonds.Holds(kind)) weeksKind = w;
                if (sim.bonds.Holds(harsh)) weeksHarsh = w;
            }
            Assert.Less(weeksKind, weeksHarsh);
            Assert.IsFalse(sim.bonds.Holds(harsh), "even the harsh one lets go in the end");
        }

        [Test]
        public void HurtPeopleTalkAndTheNeighbourhoodListens()
        {
            var sim = Adult();
            var npc = Someone(sim, 50, 0);
            var friend = Someone(sim, 50, 1);
            sim.relationships.Link(npc, friend, RelationKind.Friend, RelationKind.Friend, 70);
            npc.mind.grudge = BondSystem.GrudgeGossip + 6f;
            npc.mind.grudgeDay = sim.Today;
            npc.mind.grudgeText = "você espalhou um segredo";
            float reputation = sim.Player.attr.reputation = 50;
            float friendBefore = sim.Player.GetRelationship(friend.id).affinity;
            sim.bonds.WeekTick(sim.Today + 7);
            Assert.IsTrue(npc.mind.gossiped);
            Assert.Less(sim.Player.attr.reputation, reputation);
            Assert.Less(sim.Player.GetRelationship(friend.id).affinity, friendBefore);
            // Only once per grudge.
            reputation = sim.Player.attr.reputation;
            npc.mind.grudge = BondSystem.GrudgeGossip + 6f;
            sim.bonds.WeekTick(sim.Today + 14);
            Assert.GreaterOrEqual(sim.Player.attr.reputation, reputation - 0.0001f, "no second round of gossip about the same thing");
        }

        [Test]
        public void AnApologyCanEndAGrudgeAndFailsMoreWithHarshPeople()
        {
            int kindOk = 0, harshOk = 0;
            for (int seed = 0; seed < 30; seed++)
            {
                var sim = TestSupport.NewGame(100 + seed);
                TestSupport.LiveDays(sim, 3);
                foreach (bool isKind in new[] { true, false })
                {
                    var npc = Someone(sim, 45, isKind ? 0 : 1);
                    npc.personality.kindness = isKind ? 0.95f : 0.05f;
                    npc.mind.grudge = 20f;
                    npc.mind.grudgeDay = sim.Today;
                    Assert.IsTrue(sim.bonds.CanApologize(npc, out _));
                    var res = sim.bonds.Apologize(npc);
                    Assert.IsTrue(res.success);
                    Assert.IsFalse(sim.bonds.CanApologize(npc, out _), "either forgiven or asked to wait");
                    if (!sim.bonds.Holds(npc)) { if (isKind) kindOk++; else harshOk++; }
                    else Assert.Less(npc.mind.grudge, 20f, "even a refused apology helps a little");
                }
            }
            Assert.Greater(kindOk, harshOk);
            Assert.Greater(kindOk, 12);
            Assert.Less(harshOk, 20);
        }

        [Test]
        public void ThePlayerCanAskSomeoneOutAndThePlaceMatters()
        {
            var sim = Adult(33);
            // Morning, so there is time to arrange something for today.
            sim.routine.RunUntil((sim.Today + 1) * GameCalendar.MinutesPerDay + 9 * 60);
            TestSupport.ResolvePending(sim);
            var npc = Someone(sim, 90);
            npc.personality.extroversion = 1f;
            Assert.AreEqual("", sim.initiative.InviteBlock(npc));
            var places = sim.initiative.InviteOptions(npc);
            Assert.Greater(places.Count, 0, "somewhere to go");
            var options = new List<InteractionOption>();
            sim.relationships.CollectActions(npc, options);
            var ask = options.Find(o => o.id == "invite");
            Assert.IsNotNull(ask);
            Assert.AreEqual(places.Count, ask.children().Count);

            var res = sim.initiative.Invite(npc, places[0]);
            Assert.IsTrue(res.success);
            var open = sim.initiative.Open();
            var mine = open.Find(i => i.npcId == npc.id);
            Assert.IsNotNull(mine, "with this much affinity the answer is yes: " + res.message);
            Assert.IsTrue(mine.byPlayer);
            Assert.AreEqual(InviteStatus.Accepted, mine.status);
            Assert.AreNotEqual("", sim.initiative.InviteBlock(npc), "one thing at a time with the same person");

            // A stranger says they hardly know each other.
            var stranger = Someone(sim, 10, 1);
            Assert.IsFalse(sim.initiative.Invite(stranger, places[0]).success);
        }

        [Test]
        public void GiftsOnSaleSpeakToTastesThatExist()
        {
            var content = TestSupport.Content();
            Assert.GreaterOrEqual(content.tasteList.Count, 12);
            int gifts = 0;
            foreach (var i in content.itemList)
            {
                if (i.category != "presentes") continue;
                gifts++;
                if (i.gift != "") Assert.IsTrue(content.tastes.ContainsKey(i.gift), i.id);
            }
            Assert.GreaterOrEqual(gifts, 12);
            foreach (var t in content.tasteList)
            {
                Assert.IsFalse(string.IsNullOrEmpty(t.name), t.id);
                Assert.Greater(t.places.Count, 0, t.id + ": a taste needs a place where it shows");
            }
        }
    }
}
