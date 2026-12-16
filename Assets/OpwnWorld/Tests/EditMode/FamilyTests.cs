using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>The player's own family: a partner who moves in, the shared budget, children and adoption.</summary>
    public class FamilyTests
    {
        /// <summary>An adult player living in a rented home of their own.</summary>
        static Simulation AdultWithHome(long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 22);
            Assert.IsFalse(sim.state.meta.gameOver, "the player reaches adulthood");
            Fund(sim, 4000);
            if (sim.PlayerIsDependent)
            {
                PlaceDef pick = null;
                foreach (var place in sim.housing.Rentables()) if (sim.housing.CanRent(place, out _)) { pick = place; break; }
                Assert.IsNotNull(pick, "there is a home to rent");
                Assert.IsTrue(sim.housing.Rent(pick).success);
            }
            Assert.IsFalse(sim.PlayerIsDependent);
            return sim;
        }

        /// <summary>Money for the test comes from the outside economy account, so totals stay comparable.</summary>
        static void Fund(Simulation sim, double amount)
        {
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            world.balance += amount;
            Assert.IsTrue(sim.economy.Transfer(world.id, sim.Player.accountId, amount, "Teste"));
        }

        /// <summary>A single adult of the other gender, not related to the player, who lives in another home of the city.</summary>
        static CharacterState FindSingle(Simulation sim)
        {
            var p = sim.Player;
            foreach (var h in sim.state.households)
            {
                if (h.id == p.householdId || h.accountId == p.accountId || h.memberIds.Count == 0) continue;
                var c = sim.npcs.CreateChild(null, null, h, sim.Today, 24);
                c.gender = p.gender == Gender.Male ? Gender.Female : Gender.Male;
                return c;
            }
            Assert.Fail("no other household found");
            return null;
        }

        static CharacterState Date(Simulation sim)
        {
            var p = sim.Player;
            var npc = FindSingle(sim);
            p.partnerId = npc.id; npc.partnerId = p.id;
            p.partnerSince = npc.partnerSince = sim.Today - RelationshipSystem.MinDatingDays - 1;
            sim.relationships.Link(p, npc, RelationKind.Partner, RelationKind.Partner, 95);
            return npc;
        }

        static InteractionOption Action(Simulation sim, CharacterState npc, string id)
        {
            var list = new List<InteractionOption>();
            sim.relationships.CollectActions(npc, list);
            foreach (var o in list) if (o.id == id) return o;
            return null;
        }

        static CharacterState Marry(Simulation sim)
        {
            var npc = Date(sim);
            var propose = Action(sim, npc, "propose");
            Assert.IsNotNull(propose);
            Assert.IsTrue(propose.enabled, propose.detail);
            Assert.IsTrue(propose.execute().success);
            Assert.AreEqual(npc, sim.kin.Fiance, "the proposal makes them engaged");
            var done = sim.kin.MarryNow();   // the two of them and a signature
            Assert.IsTrue(done.success, done.message);
            return npc;
        }

        [Test]
        public void Spouse_moves_in_and_keeps_a_personal_account()
        {
            var sim = AdultWithHome();
            double total = sim.economy.TotalMoney();
            var spouse = Marry(sim);
            var p = sim.Player;
            Assert.IsTrue(sim.family.IsSpouse(spouse));
            Assert.AreEqual(p.householdId, spouse.householdId, "the spouse lives in the player's home");
            Assert.AreEqual(p.homePlaceId, spouse.homePlaceId);
            Assert.AreNotEqual(p.accountId, spouse.accountId, "their money stays theirs");
            Assert.IsNotNull(sim.GetAccount(spouse.accountId));
            Assert.AreEqual(p.accountId, sim.HouseholdOf(p).accountId, "the home account is still the player's");
            Assert.IsFalse(sim.PlayerIsDependent);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "moving in only transfers money");
            Assert.Contains(spouse, sim.family.PayingAdults());
        }

        [Test]
        public void Partner_can_be_invited_to_live_together()
        {
            var sim = AdultWithHome(7);
            var partner = Date(sim);
            var invite = Action(sim, partner, "move_in");
            Assert.IsNotNull(invite);
            Assert.IsTrue(invite.enabled, invite.detail);
            invite.execute();
            Assert.IsTrue(sim.family.LivesWithPlayer(partner));
            Assert.IsNull(Action(sim, partner, "move_in"), "the invitation disappears once they live together");
        }

        [Test]
        public void Adults_of_the_home_share_the_bills_without_creating_money()
        {
            var sim = AdultWithHome();
            var spouse = Marry(sim);
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            world.balance += 500;
            sim.economy.Transfer(world.id, spouse.accountId, 500, "Teste");
            var h = sim.HouseholdOf(sim.Player);
            long day = sim.Today;

            sim.state.family.splitMode = 1;   // equal parts
            double total = sim.economy.TotalMoney();
            double before = sim.GetAccount(spouse.accountId).balance, mine = sim.PlayerMoney;
            sim.family.CollectShares(h, day);
            double paid = before - sim.GetAccount(spouse.accountId).balance;
            Assert.Greater(paid, 0, "the spouse pays a part");
            Assert.AreEqual(sim.family.WeeklyHomeCosts(h, day) / 2, paid, 0.02, "half of the home's weekly costs");
            Assert.AreEqual(mine + paid, sim.PlayerMoney, 0.01);
            Assert.AreEqual(paid, sim.state.family.lastPartnerShare, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            sim.state.family.splitMode = 2;   // the player pays everything
            before = sim.GetAccount(spouse.accountId).balance;
            sim.family.CollectShares(h, day);
            Assert.AreEqual(before, sim.GetAccount(spouse.accountId).balance, 0.001);

            sim.state.family.splitMode = 3;   // everything in common: all above a small personal reserve
            sim.family.CollectShares(h, day);
            Assert.AreEqual(sim.economy.Price(FamilySystem.PersonalReserve), sim.GetAccount(spouse.accountId).balance, 0.02);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void Pregnancy_ends_in_a_birth_in_the_players_home()
        {
            var sim = AdultWithHome();
            var spouse = Marry(sim);
            var p = sim.Player;
            Assert.IsTrue(sim.family.CanTryForBaby(out string why), why);
            int guard = 0;
            while (!sim.family.Expecting && guard++ < 60)
            {
                sim.state.family.lastTryDay = -1000;
                sim.relationships.Converse(spouse, 100);
                Assert.IsTrue(sim.family.TryForBaby().success);
            }
            Assert.IsTrue(sim.family.Expecting, "a pregnancy starts after some attempts");
            Assert.AreEqual(spouse.id, sim.state.family.pregnancy.motherId);
            Assert.IsFalse(sim.family.CanTryForBaby(out _), "no second pregnancy meanwhile");
            Assert.AreEqual(FamilySystem.PregnancyDays, sim.family.DaysUntilBirth);
            int kidsBefore = sim.family.Children().Count;

            // The game survives a save in the middle of the pregnancy.
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.IsTrue(loaded.family.Expecting);
            Assert.AreEqual(sim.state.family.pregnancy.dueDay, loaded.state.family.pregnancy.dueDay);

            TestSupport.LiveDays(sim, FamilySystem.PregnancyDays + 1, s => { if (s.Player.partnerId != "") s.relationships.Converse(spouse, 100); });
            Assert.IsFalse(sim.family.Expecting);
            var kids = sim.family.Children();
            Assert.AreEqual(kidsBefore + 1, kids.Count, "the baby was born");
            var baby = kids[kids.Count - 1];
            Assert.AreEqual(0, baby.AgeYears(sim.Today));
            Assert.AreEqual(p.householdId, baby.householdId);
            Assert.AreEqual(p.lastName, baby.lastName);
            Assert.AreEqual(RelationKind.Father, baby.GetRelationship(p.id).kind);
            Assert.AreEqual(RelationKind.Mother, baby.GetRelationship(spouse.id).kind);
            Assert.AreEqual(RelationKind.Child, spouse.GetRelationship(baby.id).kind);
            Assert.IsNotNull(Action(sim, baby, "care_child"), "parents can look after the baby");
            Assert.Greater(sim.family.WeeklyHomeCosts(sim.HouseholdOf(p), sim.Today), 0);
        }

        [Test]
        public void Children_cost_money_every_week_and_it_goes_somewhere()
        {
            var sim = AdultWithHome();
            var p = sim.Player;
            var h = sim.HouseholdOf(p);
            sim.npcs.CreateChild(null, p, h, sim.Today, 2);
            double total = sim.economy.TotalMoney(), before = sim.PlayerMoney;
            sim.family.PayChildCosts(h, sim.Today);
            Assert.AreEqual(sim.economy.Price(FamilySystem.ChildCost(2)), before - sim.PlayerMoney, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void Adoption_brings_a_child_home_after_the_wait()
        {
            var sim = AdultWithHome(11);
            var p = sim.Player;
            Assert.IsTrue(sim.family.CanAdopt(out string why), why);
            double total = sim.economy.TotalMoney(), before = sim.PlayerMoney;
            Assert.IsTrue(sim.family.StartAdoption().success);
            Assert.AreEqual(sim.economy.Price(FamilySystem.AdoptionFee), before - sim.PlayerMoney, 0.01, "the fee is paid");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsFalse(sim.family.CanAdopt(out _), "one process at a time");
            int age = sim.state.family.adoption.age;
            TestSupport.LiveDays(sim, FamilySystem.AdoptionWaitDays + 1);
            Assert.IsNull(sim.state.family.adoption);
            var kids = sim.family.Children();
            Assert.AreEqual(1, kids.Count);
            Assert.AreEqual(p.householdId, kids[0].householdId);
            Assert.AreEqual(p.lastName, kids[0].lastName);
            Assert.That(kids[0].AgeYears(sim.Today), Is.InRange(age, age + 1));
            Assert.AreEqual(RelationKind.Father, kids[0].GetRelationship(p.id).kind);
        }

        [Test]
        public void Divorce_sends_the_spouse_away_with_their_own_money()
        {
            var sim = AdultWithHome();
            var spouse = Marry(sim);
            var p = sim.Player;
            string account = spouse.accountId;
            double total = sim.economy.TotalMoney();
            var breakup = Action(sim, spouse, "breakup");
            Assert.IsNotNull(breakup);
            breakup.execute();
            Assert.AreEqual("", p.partnerId);
            Assert.AreNotEqual(p.householdId, spouse.householdId, "the ex moved out");
            Assert.AreEqual(account, spouse.accountId, "and took the personal account along");
            Assert.AreEqual(account, sim.HouseholdOf(spouse).accountId);
            Assert.IsFalse(sim.HouseholdOf(p).memberIds.Contains(spouse.id));
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            TestSupport.LiveDays(sim, 10);   // the ex lives on as an ordinary resident
            Assert.IsFalse(sim.state.meta.gameOver);
        }

        [Test]
        public void Family_moves_with_the_player_to_a_new_home()
        {
            var sim = AdultWithHome();
            var spouse = Marry(sim);
            var p = sim.Player;
            var kid = sim.npcs.CreateChild(spouse, p, sim.HouseholdOf(p), sim.Today, 5);
            PlaceDef next = null;
            foreach (var place in sim.housing.Rentables()) if (place.id != p.homePlaceId && sim.housing.CanRent(place, out _)) { next = place; break; }
            Assert.IsNotNull(next, "another home is available");
            Assert.IsTrue(sim.housing.Rent(next).success);
            Assert.AreEqual(next.id, p.homePlaceId);
            Assert.AreEqual(next.id, spouse.homePlaceId);
            Assert.AreEqual(next.id, kid.homePlaceId);
            Assert.AreEqual(p.householdId, spouse.householdId);
            Assert.AreEqual(p.householdId, kid.householdId);
        }

        [Test]
        public void A_family_lives_for_years_with_money_conserved_and_the_page_working()
        {
            var sim = AdultWithHome(5);
            var spouse = Marry(sim);
            sim.npcs.CreateChild(spouse, sim.Player, sim.HouseholdOf(sim.Player), sim.Today, 1);
            Assert.IsTrue(sim.phone.Open("familia").items.Count > 5, "the Family app shows couple, children and budget");
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(loaded.Player.householdId, loaded.GetCharacter(spouse.id).householdId);
            Assert.AreEqual(sim.state.family.splitMode, loaded.state.family.splitMode);

            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 3);
            Assert.IsFalse(sim.state.meta.gameOver);
            foreach (var a in sim.state.accounts)
                if (a.id != sim.state.economy.worldAccountId)   // the outside economy is the only account allowed to owe
                    Assert.GreaterOrEqual(a.balance, -0.01, "no account goes negative: " + a.name);
            if (sim.family.LivesWithPlayer(spouse)) Assert.Greater(sim.state.family.lastSharedCosts, 0);
            Assert.IsNotNull(sim.phone.Open("familia"));
        }
    }
}
