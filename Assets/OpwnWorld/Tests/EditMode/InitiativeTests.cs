using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>NPCs take the initiative: invitations, real appointments, no-shows, favours returned, dating.</summary>
    public class InitiativeTests
    {
        static long At(long day, int minute) => day * GameCalendar.MinutesPerDay + minute;

        static void AdvanceTo(Simulation sim, long clock)
        {
            Assert.GreaterOrEqual(clock, sim.Now);
            if (clock > sim.Now) sim.time.Advance((int)(clock - sim.Now));
        }

        /// <summary>Up to <paramref name="count"/> people outside the player's home, liked by the player.</summary>
        static List<CharacterState> Friends(Simulation sim, int count, float affinity = 80, Func<CharacterState, bool> filter = null)
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
            {
                if (list.Count >= count) break;
                if (c == sim.Player || !c.alive || c.householdId == sim.Player.householdId) continue;
                if (c.AgeYears(sim.Today) < 6) continue;
                if (filter != null && !filter(c)) continue;
                var r = sim.relationships.Ensure(c);
                if (RelationshipSystem.IsFamily(r.kind)) continue;
                r.affinity = affinity;
                r.lastDay = sim.Today;
                c.needs.happiness = 70;
                list.Add(c);
            }
            Assert.Greater(list.Count, 0, "there is someone to befriend");
            return list;
        }

        /// <summary>A healthy friend's proposal for tomorrow (so no test depends on the hour the game starts at).</summary>
        static Invitation Invite(Simulation sim, CharacterState npc, string kind)
        {
            Invitation inv = null;
            for (int k = 0; k < 20 && inv == null; k++)
            {
                inv = sim.initiative.Propose(npc, sim.Today, kind);
                if (inv != null && inv.day == sim.Today) { sim.initiative.Decline(inv); sim.relationships.Ensure(npc).affinity = 80; inv = null; }
            }
            Assert.IsNotNull(inv, "the friend proposes a " + kind);
            Assert.AreEqual(InviteStatus.Pending, inv.status);
            Assert.AreEqual(sim.Today + 1, inv.day);
            return inv;
        }

        static CharacterState Healthy(Simulation sim, long day, Func<CharacterState, bool> filter = null)
        {
            foreach (var c in Friends(sim, 12, 80, filter))
                if (!sim.npcs.IsSick(c, day) && !sim.npcs.IsSick(c, day + 1)) return c;
            Assert.Fail("someone is healthy");
            return null;
        }

        [Test]
        public void FriendsInviteThePlayerOverTheWeeks()
        {
            var sim = TestSupport.NewGame(7);
            Friends(sim, 5);
            int messages = sim.state.phone.messages.Count;
            for (int d = 0; d < 21; d++)
            {
                sim.time.Advance(GameCalendar.MinutesPerDay);
                TestSupport.ResolvePending(sim);
                Assert.LessOrEqual(sim.initiative.Open().Count, InitiativeSystem.MaxOpen);
            }
            Assert.Greater(sim.initiative.All.Count, 1, "with good friends, invitations come");
            Assert.Greater(sim.state.phone.messages.Count, messages, "they arrive as messages");
            foreach (var i in sim.initiative.All)
            {
                Assert.IsNotNull(sim.GetCharacter(i.npcId));
                Assert.IsNotEmpty(i.text);
                Assert.IsNotNull(sim.world.DistrictOf(i.placeId), "the place is on the walkable map");
            }
        }

        [Test]
        public void NobodyInvitesAStranger()
        {
            var sim = TestSupport.NewGame(7);
            foreach (var r in sim.Player.relationships) r.affinity = Math.Min(r.affinity, 20);
            for (int d = 0; d < 14; d++) { sim.time.Advance(GameCalendar.MinutesPerDay); TestSupport.ResolvePending(sim); }
            Assert.AreEqual(0, sim.initiative.All.Count);
        }

        [Test]
        public void AcceptedInvitationPutsTheNpcThere()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var inv = Invite(sim, npc, InviteKind.Outing);
            Assert.IsTrue(sim.initiative.Accept(inv).success);
            Assert.AreEqual(InviteStatus.Accepted, inv.status);
            var seg = sim.npcs.SegmentAt(npc, At(inv.day, inv.start + 30));
            Assert.AreEqual(inv.placeId, seg.placeId, "the NPC is where they said they would be");
            Assert.AreEqual(sim.state.playerId, seg.withId, "and is there for the player");
            Assert.AreEqual(inv.placeId, sim.npcs.PlaceAt(npc, At(inv.day, inv.end - 5)));
            // The plan stays a whole day of contiguous segments.
            var plan = sim.npcs.PlanFor(npc, inv.day);
            Assert.AreEqual(GameCalendar.MinutesPerDay, plan.segments[plan.count - 1].end);
            for (int k = 1; k < plan.count; k++) Assert.AreEqual(plan.segments[k - 1].end, plan.segments[k].start);
        }

        [Test]
        public void MeetingIsGoodForBothAndMoneyStaysInTheLoop()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var inv = Invite(sim, npc, InviteKind.Outing);
            sim.initiative.Accept(inv);
            AdvanceTo(sim, At(inv.day, inv.start + 5));
            TestSupport.ResolvePending(sim);
            Assert.AreEqual(InviteStatus.Accepted, inv.status);
            Assert.IsFalse(sim.initiative.CanMeetNow(inv, out _) && sim.state.meta.locationPlaceId != inv.placeId);
            sim.travel.Relocate(inv.placeId);
            Assert.IsTrue(sim.initiative.CanMeetNow(inv, out string why), why);

            var options = sim.interactions.GetOptions(InteractionTarget.Place(inv.placeId));
            Assert.IsTrue(options.Exists(o => o.id == "meet" && o.enabled), "the place offers the appointment");

            float before = sim.relationships.Ensure(npc).affinity;
            double total = sim.economy.TotalMoney();
            long clock = sim.Now;
            var r = sim.initiative.Meet(inv);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(InviteStatus.Done, inv.status);
            Assert.Greater(sim.Now, clock, "time together takes time");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.Greater(sim.relationships.Ensure(npc).affinity, Math.Min(99.9f, before) - 0.01f);
            Assert.IsFalse(sim.initiative.Meet(inv).success, "only once");
        }

        [Test]
        public void StandingSomeoneUpIsRemembered()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var inv = Invite(sim, npc, InviteKind.Outing);
            sim.initiative.Accept(inv);
            var rel = sim.relationships.Ensure(npc);
            rel.affinity = 70;
            int messages = sim.state.phone.messages.Count;
            AdvanceTo(sim, At(inv.day, inv.end + 1));
            Assert.AreEqual(InviteStatus.Missed, inv.status);
            Assert.Less(rel.affinity, 66f);
            Assert.Greater(sim.state.phone.messages.Count, messages, "they ask what happened");
        }

        [Test]
        public void SayingNoInTimeCostsLessThanIgnoringOrMissing()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var rel = sim.relationships.Ensure(npc);

            var declined = Invite(sim, npc, InviteKind.Outing);
            rel.affinity = 70;
            Assert.IsTrue(sim.initiative.Decline(declined).success);
            float afterNo = rel.affinity;
            Assert.AreEqual(InviteStatus.Declined, declined.status);

            var ignored = Invite(sim, npc, InviteKind.Outing);
            rel.affinity = 70;
            AdvanceTo(sim, At(ignored.day, ignored.start + 1));
            Assert.AreEqual(InviteStatus.Expired, ignored.status);
            float afterIgnore = rel.affinity;

            Assert.Less(afterNo, 70f);
            Assert.Less(afterIgnore, afterNo);
            Assert.Greater(afterIgnore, 70f - 7f, "ignoring is still milder than standing someone up");
        }

        [Test]
        public void TheRoutineKeepsWhatWasAgreed()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var inv = Invite(sim, npc, InviteKind.Outing);
            sim.initiative.Accept(inv);
            double total = sim.economy.TotalMoney();
            long target = At(inv.day + 1, 6 * 60);
            int guard = 0;
            while (sim.Now < target && guard++ < 50) { sim.routine.RunUntil(target); TestSupport.ResolvePending(sim); }
            Assert.IsFalse(sim.routine.Running);
            Assert.That(inv.status, Is.EqualTo(InviteStatus.Done).Or.EqualTo(InviteStatus.Declined), "kept, or called off when worn out: never a no-show");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void ALongSkipAnswersInvitationsByItself()
        {
            var sim = TestSupport.NewGame(7);
            Friends(sim, 6);
            sim.skipper.Begin(SkipKind.Week);
            int guard = 0;
            while (!sim.skipper.Step(1) && guard++ < 40) TestSupport.ResolvePending(sim);
            foreach (var i in sim.initiative.All)
                Assert.AreNotEqual(InviteStatus.Missed, i.status, "living on automatic never stands a friend up");
        }

        [Test]
        public void HelpingCreatesAFavourThatComesBack()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 16);
            Assert.IsFalse(sim.state.meta.gameOver);
            var npc = Healthy(sim, sim.Today, c => c.AgeYears(sim.Today) >= 16 && sim.world.DistrictOf(c.homePlaceId) != null);
            var inv = Invite(sim, npc, InviteKind.Help);
            Assert.AreEqual(npc.homePlaceId, inv.placeId);
            sim.initiative.Accept(inv);
            AdvanceTo(sim, At(inv.day, inv.start));
            TestSupport.ResolvePending(sim);
            sim.travel.Relocate(inv.placeId);
            var r = sim.initiative.Meet(inv);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(1, sim.initiative.FavorsOwedBy(npc));

            // A bad week: the friend who owes a favour shows up.
            foreach (var rel in sim.Player.relationships) if (rel.otherId != npc.id) rel.affinity = Math.Min(rel.affinity, 30);
            long since = sim.Today;
            for (int d = 0; d < 8 && sim.initiative.FavorsOwedBy(npc) > 0; d++)
            {
                sim.Player.needs.happiness = 15;
                AdvanceTo(sim, At(sim.Today + 1, 0));
                TestSupport.ResolvePending(sim);
            }
            Assert.AreEqual(0, sim.initiative.FavorsOwedBy(npc));
            Assert.IsTrue(sim.state.phone.messages.Exists(m => m.fromId == npc.id && m.day > since), "with a message of support");
        }

        [Test]
        public void AfterGoodDatesTheNpcAsksToDate()
        {
            var sim = TestSupport.NewGame(42);
            TestSupport.LiveUntilAge(sim, 20);
            Assert.IsFalse(sim.state.meta.gameOver);
            var p = sim.Player;
            if (p.partnerId != "") { var old = sim.GetCharacter(p.partnerId); if (old != null) old.partnerId = ""; p.partnerId = ""; }
            var npc = Healthy(sim, sim.Today, c => c.AgeYears(sim.Today) >= 18 && c.partnerId == "" && sim.initiative.CanRomance(c));
            // Whatever the two of them lived in the fourteen years before does not count: the dates start from zero here.
            sim.state.initiative.dates.Remove(npc.id);
            double total = sim.economy.TotalMoney();
            Invitation ask = null;
            for (int round = 0; round < 4 && ask == null; round++)
            {
                sim.relationships.Ensure(npc).affinity = 80;
                var inv = Invite(sim, npc, InviteKind.Date);
                sim.initiative.Accept(inv);
                AdvanceTo(sim, At(inv.day, inv.start));
                TestSupport.ResolvePending(sim);
                if (inv.status != InviteStatus.Accepted) continue;      // the NPC fell ill and called it off
                sim.travel.Relocate(inv.placeId);
                var r = sim.initiative.Meet(inv);
                Assert.IsTrue(r.success, r.message);
                foreach (var i in sim.initiative.Open()) if (i.kind == InviteKind.Dating && i.npcId == npc.id) ask = i;
                if (round == 0) Assert.IsNull(ask, "not after a single date");
            }
            Assert.IsNotNull(ask, "after two good dates the NPC asks");
            Assert.AreEqual(npc.id, ask.npcId);
            Assert.IsTrue(sim.initiative.Accept(ask).success);
            Assert.AreEqual(npc.id, p.partnerId);
            Assert.AreEqual(p.id, npc.partnerId);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "dinners are paid to the businesses");
        }

        [Test]
        public void FriendsComeOverToSayHelloButNotAllDay()
        {
            var sim = TestSupport.NewGame(11);
            var friends = Friends(sim, 12);
            foreach (var f in friends) f.personality.extroversion = 1f;
            AdvanceTo(sim, At(sim.Today + 1, 17 * 60));
            TestSupport.ResolvePending(sim);
            int greeted = 0;
            foreach (var f in friends)
            {
                if (!sim.initiative.WantsToGreet(f)) continue;
                Assert.IsNotEmpty(sim.initiative.Greet(f));
                Assert.IsFalse(sim.initiative.WantsToGreet(f), "once a day per person");
                greeted++;
            }
            Assert.Greater(greeted, 0);
            Assert.LessOrEqual(greeted, 2);
        }

        [Test]
        public void InvitationsSurviveSaveAndLoad()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var inv = Invite(sim, npc, InviteKind.Outing);
            sim.initiative.Accept(inv);
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var copy = loaded.initiative.Find(inv.id);
            Assert.IsNotNull(copy);
            Assert.AreEqual(InviteStatus.Accepted, copy.status);
            Assert.AreEqual(inv.placeId, copy.placeId);
            Assert.AreEqual(inv.start, copy.start);
            var other = loaded.GetCharacter(npc.id);
            Assert.AreEqual(inv.placeId, loaded.npcs.PlaceAt(other, At(inv.day, inv.start + 30)));
        }

        [Test]
        public void ThePhoneShowsInvitationsAndTheAgendaShowsAppointments()
        {
            var sim = TestSupport.NewGame(11);
            var npc = Healthy(sim, sim.Today);
            var inv = Invite(sim, npc, InviteKind.Outing);
            var page = new UiPage();
            sim.initiative.AddTo(page);
            Assert.IsTrue(page.items.Exists(i => i.title == "Aceitar"));
            Assert.AreEqual(1, sim.initiative.PendingCount);
            var inPerson = sim.interactions.GetOptions(InteractionTarget.Npc(npc.id));
            Assert.IsTrue(inPerson.Exists(o => o.id == "invite_yes"), "the answer can be given in person");
            sim.initiative.Accept(inv);
            var agenda = new UiPage();
            sim.initiative.AddToAgenda(agenda);
            Assert.AreEqual(1, agenda.items.Count);
            Assert.AreEqual(0, sim.initiative.PendingCount);
        }
    }
}
