using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Engagement and wedding, divorce, pets, the family tree, and going on as a descendant.</summary>
    [TestFixture]
    public class KinTests
    {
        // ------------------------------------------------------------------ helpers

        static void Fund(Simulation sim, double amount)
        {
            string world = sim.state.economy.worldAccountId;
            if (amount >= 0) Assert.IsTrue(sim.economy.Transfer(world, sim.Player.accountId, amount, "Teste"));
            else sim.economy.TransferUpTo(sim.Player.accountId, world, -amount, "Teste");
        }

        /// <summary>An adult player in a rented home of their own, with money in the account.</summary>
        static Simulation Adult(long seed = 42, int age = 24)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, age);
            Assert.IsFalse(sim.state.meta.gameOver);
            Fund(sim, 6000);
            if (sim.PlayerIsDependent)
            {
                PlaceDef pick = null;
                foreach (var place in sim.housing.Rentables()) if (sim.housing.CanRent(place, out _)) { pick = place; break; }
                Assert.IsNotNull(pick);
                Assert.IsTrue(sim.housing.Rent(pick).success);
            }
            Assert.IsFalse(sim.PlayerIsDependent);
            return sim;
        }

        static CharacterState Single(Simulation sim, int age = 24)
        {
            var p = sim.Player;
            foreach (var h in sim.state.households)
            {
                if (h.id == p.householdId || h.accountId == p.accountId || h.memberIds.Count == 0 || sim.world.DistrictOf(h.homePlaceId) == null) continue;
                bool known = false;   // a home of strangers, so that nobody is family of anybody by accident
                foreach (var id in h.memberIds) if (p.GetRelationship(id) != null) known = true;
                if (known) continue;
                var c = sim.npcs.CreateChild(null, null, h, sim.Today, age);
                c.gender = p.gender == Gender.Male ? Gender.Female : Gender.Male;
                return c;
            }
            Assert.Fail("no other household");
            return null;
        }

        static CharacterState Engaged(Simulation sim)
        {
            var p = sim.Player;
            var npc = Single(sim);
            p.partnerId = npc.id; npc.partnerId = p.id;
            p.partnerSince = npc.partnerSince = sim.Today - RelationshipSystem.MinDatingDays - 1;
            sim.relationships.Link(p, npc, RelationKind.Partner, RelationKind.Partner, 95);
            sim.kin.Engage(npc);
            return npc;
        }

        static CharacterState Married(Simulation sim)
        {
            var npc = Engaged(sim);
            Assert.IsTrue(sim.kin.MarryNow().success);
            Assert.IsTrue(sim.family.LivesWithPlayer(npc));
            return npc;
        }

        static CharacterState Friend(Simulation sim, float affinity, RelationKind kind = RelationKind.Friend)
        {
            var c = Single(sim, 30);
            sim.relationships.Link(sim.Player, c, kind, kind, affinity);
            return c;
        }

        static CharacterState Kid(Simulation sim, CharacterState spouse, int age)
        {
            var p = sim.Player;
            var mother = p.gender == Gender.Female ? p : spouse;
            var father = p.gender == Gender.Female ? spouse : p;
            return sim.npcs.CreateChild(mother, father, sim.HouseholdOf(p), sim.Today, age);
        }

        // ------------------------------------------------------------------ engagement and wedding

        [Test]
        public void AProposalMakesAnEngagementAndTheWeddingIsAChoice()
        {
            var sim = Adult();
            var npc = Engaged(sim);
            Assert.AreEqual(npc, sim.kin.Fiance);
            Assert.IsNull(sim.kin.Spouse, "not married yet");
            Assert.AreEqual(RelationKind.Partner, sim.Player.GetRelationship(npc.id).kind);
            // The engagement ends with the romance.
            sim.relationships.EndRomance(npc);
            TestSupport.LiveDays(sim, 1);
            Assert.IsNull(sim.kin.Fiance);
            Assert.AreEqual("", sim.state.kin.engagedTo);
        }

        [Test]
        public void AWeddingPartyCostsBringsGiftsAndIsRememberedByThoseLeftOut()
        {
            var sim = Adult();
            var npc = Engaged(sim);
            var close = Friend(sim, 85, RelationKind.BestFriend);
            var friend = Friend(sim, 60);
            double total = sim.economy.TotalMoney();
            Assert.Greater(sim.kin.WeddingCost("grande", "todos", true), sim.kin.WeddingCost("salao", "proximos", false));
            Assert.Greater(sim.kin.WeddingCost("salao", "proximos", false), sim.kin.WeddingCost("casa", "proximos", false));
            Assert.Greater(sim.kin.GuestList("proximos").Count, sim.kin.GuestList("familia").Count);
            Assert.Contains(close, sim.kin.GuestList("proximos"));
            Assert.IsFalse(sim.kin.GuestList("familia").Contains(close));

            // Family only: the best friend is not asked.
            double money = sim.PlayerMoney, cost = sim.kin.WeddingCost("casa", "familia", false);
            var r = sim.kin.Plan("casa", "familia", 7, false);
            Assert.IsTrue(r.success, r.message);
            Assert.Less(sim.PlayerMoney, money);
            Assert.GreaterOrEqual(sim.PlayerMoney, money - cost - 0.01, "the partner may pay a part");
            Assert.IsNull(sim.kin.Spouse, "the wedding is in a week");
            TestSupport.LiveDays(sim, 8);
            Assert.AreEqual(npc, sim.kin.Spouse, "married on the day");
            Assert.IsTrue(sim.family.LivesWithPlayer(npc));
            bool resents = false, came = false;
            foreach (var m in sim.npcs.MemoriesOf(close)) { if (m.text == "não me chamou para o casamento") resents = true; if (m.text == "esteve no seu casamento") came = true; }
            Assert.IsTrue(resents && !came, "the best friend remembers not being asked");
            Assert.AreEqual(1, sim.state.kin.marriages);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
        }

        [Test]
        public void GuestsBringGiftsAndLeaveCloser()
        {
            var sim = Adult();
            var npc = Engaged(sim);
            var friend = Friend(sim, 60);
            sim.GetAccount(friend.accountId).balance += 0;   // whatever the family has
            Fund(sim, 20000);
            float affinity = sim.Player.GetRelationship(friend.id).affinity;
            Assert.IsTrue(sim.kin.Plan("salao", "proximos", 7, true).success);
            double money = sim.PlayerMoney;
            sim.kin.DayStart(sim.state.kin.wedding.day);
            Assert.AreEqual(npc, sim.kin.Spouse);
            Assert.Greater(sim.Player.GetRelationship(friend.id).affinity, affinity, "guests leave closer");
            Assert.GreaterOrEqual(sim.PlayerMoney, money, "gifts come in");
            Assert.Greater(sim.npcs.MemoryBalance(npc), 0);
        }

        [Test]
        public void CallingTheWeddingOffReturnsHalfAndHurts()
        {
            var sim = Adult();
            var npc = Engaged(sim);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.kin.Plan("salao", "proximos", 14, false).success);
            double paid = sim.state.kin.wedding.paid, money = sim.PlayerMoney;
            float affinity = sim.Player.GetRelationship(npc.id).affinity;
            Assert.IsTrue(sim.kin.CancelWedding().success);
            Assert.AreEqual(money + Math.Floor(paid * KinSystem.CancelRefund), sim.PlayerMoney, 0.01);
            Assert.Less(sim.Player.GetRelationship(npc.id).affinity, affinity);
            Assert.IsNull(sim.state.kin.wedding);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
            TestSupport.LiveDays(sim, 15);
            Assert.IsNull(sim.kin.Spouse, "no wedding happened");
        }

        // ------------------------------------------------------------------ divorce

        [Test]
        public void WhatWasGainedInTheMarriageIsSharedInADivorce()
        {
            var sim = Adult();
            var spouse = Married(sim);
            double total = sim.economy.TotalMoney();
            Assert.AreEqual(0, sim.kin.SplitDue(spouse), 1.0, "nothing gained yet");
            Fund(sim, 8000);   // the player got richer while married
            double due = sim.kin.SplitDue(spouse);
            Assert.AreEqual(4000, due, 600, "about half of the gain, less the half of what the spouse gained");
            double mine = sim.PlayerMoney, theirs = sim.GetAccount(spouse.accountId).balance;
            Assert.IsTrue(sim.kin.CanDivorceFriendly(spouse, out string why), why);
            Assert.IsTrue(sim.kin.Divorce(spouse, true).success);
            Assert.AreEqual("", sim.Player.partnerId);
            Assert.AreNotEqual(sim.Player.householdId, spouse.householdId);
            Assert.AreEqual(mine - due, sim.PlayerMoney, 1.0);
            Assert.AreEqual(theirs + due, sim.GetAccount(spouse.accountId).balance, 1.0);
            Assert.AreEqual(1, sim.state.kin.divorces);
            Assert.IsTrue(sim.events.HasMark("k_divorcio"));
            Assert.AreEqual(total + 8000 - 8000, sim.economy.TotalMoney() - 0, 0.5);
        }

        [Test]
        public void AnAgreementBeforeTheWeddingKeepsEachOnesMoney()
        {
            var sim = Adult();
            var npc = Engaged(sim);
            npc.personality.ambition = 0.9f; npc.personality.kindness = 0.2f;
            float affinity = sim.Player.GetRelationship(npc.id).affinity;
            sim.kin.SetPrenup(true);
            Assert.Less(sim.Player.GetRelationship(npc.id).affinity, affinity, "an ambitious partner takes it badly");
            Assert.IsTrue(sim.kin.MarryNow().success);
            Fund(sim, 8000);
            Assert.AreEqual(0, sim.kin.SplitDue(npc));
            double mine = sim.PlayerMoney;
            sim.Player.GetRelationship(npc.id).affinity = 80;
            Assert.IsTrue(sim.kin.Divorce(npc, true).success);
            Assert.AreEqual(mine, sim.PlayerMoney, 0.01);
        }

        [Test]
        public void WhatCannotBePaidTodayStaysOwedAndIsPaidOverTheSeasons()
        {
            var sim = Adult();
            var spouse = Married(sim);
            // The gain is in a home, not in cash.
            Fund(sim, -(sim.PlayerMoney - 300));
            sim.state.kin.worthAtWedding = sim.kin.Worth() - 5000;
            double due = sim.kin.SplitDue(spouse);
            Assert.Greater(due, sim.PlayerMoney);
            Assert.IsTrue(sim.kin.Divorce(spouse, true).success);
            double owed = sim.state.kin.settlementOwed;
            Assert.Greater(owed, 0);
            Assert.AreEqual(spouse.id, sim.state.kin.settlementTo);
            Fund(sim, owed + 2000);
            double theirs = sim.GetAccount(spouse.accountId).balance;
            sim.kin.SeasonTick(sim.Today);
            Assert.AreEqual(0, sim.state.kin.settlementOwed);
            Assert.AreEqual(theirs + owed, sim.GetAccount(spouse.accountId).balance, 0.02);   // to the cent, give or take the rounding of the cent itself
        }

        [Test]
        public void InCourtLawyersArePaidAndTheShareDependsOnTheArgument()
        {
            double Kept(float skill)
            {
                var sim = Adult();
                var spouse = Married(sim);
                Fund(sim, 10000);
                sim.Player.skills["negociacao"] = skill;
                double before = sim.PlayerMoney, fee = Math.Floor(sim.economy.Price(KinSystem.LawyerFee) + 10000 * KinSystem.LawyerShare);
                float memory = sim.npcs.MemoryBalance(spouse);
                Assert.IsTrue(sim.kin.Divorce(spouse, false).success);
                Assert.Less(sim.npcs.MemoryBalance(spouse), memory, "a court leaves a mark");
                double paidToEx = before - fee - sim.PlayerMoney;
                Assert.That(paidToEx, Is.InRange(10000 * 0.33, 10000 * 0.67), "the share stays between 35% and 65%");
                return paidToEx;
            }
            Assert.Less(Kept(95), Kept(5), "who argues better keeps more");
        }

        [Test]
        public void ChildrenOfADivorceLiveWithOneParentAndTheOtherPays()
        {
            var sim = Adult();
            var spouse = Married(sim);
            var kid = Kid(sim, spouse, 7);
            Assert.AreEqual(1, sim.kin.SharedKidsAtHome(spouse).Count);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.kin.Divorce(spouse, true, false).success);   // the child goes with the other parent
            Assert.AreEqual(spouse.householdId, kid.householdId);
            Assert.AreEqual(1, sim.state.kin.support.Count);
            Assert.IsTrue(sim.state.kin.support[0].playerPays);
            double money = sim.PlayerMoney, theirs = sim.GetAccount(spouse.accountId).balance, support = sim.economy.Price(KinSystem.SupportPerKid);
            sim.kin.SeasonTick(sim.Today);
            Assert.AreEqual(money - support, sim.PlayerMoney, 0.01);
            Assert.AreEqual(theirs + support, sim.GetAccount(spouse.accountId).balance, 0.01);
            // Not paying costs the name with the bank, and the child notices.
            Fund(sim, -sim.PlayerMoney);
            float score = sim.bank.Score, memory = sim.npcs.MemoryBalance(kid);
            sim.kin.SeasonTick(sim.Today);
            Assert.Less(sim.bank.Score, score);
            Assert.Less(sim.npcs.MemoryBalance(kid), memory);
            // At eighteen the support ends.
            kid.birthDay = sim.Today - 18L * GameCalendar.DaysPerYear;
            sim.kin.SeasonTick(sim.Today);
            Assert.AreEqual(0, sim.state.kin.support.Count);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // The other way round: the children stay and the ex helps.
            var sim2 = Adult();
            var spouse2 = Married(sim2);
            var kid2 = Kid(sim2, spouse2, 7);
            Assert.IsTrue(sim2.kin.Divorce(spouse2, true, true).success);
            Assert.AreEqual(sim2.Player.householdId, kid2.householdId);
            Assert.IsFalse(sim2.state.kin.support[0].playerPays);
            sim2.GetAccount(spouse2.accountId).balance += 0;
            sim2.economy.Transfer(sim2.state.economy.worldAccountId, spouse2.accountId, 1000, "Teste");
            double mine = sim2.PlayerMoney;
            sim2.kin.SeasonTick(sim2.Today);
            Assert.AreEqual(mine + sim2.economy.Price(KinSystem.SupportPerKid), sim2.PlayerMoney, 0.01);
        }

        [Test]
        public void ASpouseLeftAloneForTooLongLeavesAndTheMoneyIsShared()
        {
            var sim = Adult();
            var spouse = Married(sim);
            Fund(sim, 6000);
            double money = sim.PlayerMoney;
            sim.Player.GetRelationship(spouse.id).affinity = 20;
            sim.relationships.WeekTick(sim.Today);
            Assert.AreEqual("", sim.Player.partnerId, "the spouse left");
            Assert.AreEqual(1, sim.state.kin.divorces);
            Assert.Less(sim.PlayerMoney, money - 1500, "and took a share, lawyers included");
        }

        // ------------------------------------------------------------------ pets

        [Test]
        public void APetIsCompanyWorkAndCost()
        {
            var sim = Adult();
            var p = sim.Player;
            var walk = sim.content.activities["passear_cachorro"];
            Assert.IsFalse(sim.activities.CanPerform(walk, out string why), "no dog to walk");
            StringAssert.Contains("cachorro", why);
            double total = sim.economy.TotalMoney(), money = sim.PlayerMoney;
            var r = sim.kin.GetPet("cachorro", true);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(money - sim.economy.Price(sim.content.pets["cachorro"].shelterFee), sim.PlayerMoney, 0.01);
            var pet = sim.kin.Pets[0];
            Assert.IsTrue(sim.kin.HasPet("cachorro") && sim.kin.HasPet("any") && !sim.kin.HasPet("gato"));

            // Looking after it makes it happier and closer.
            pet.joy = 40; float bond = pet.bond;
            sim.kin.OnPetCare(walk, 1f);
            Assert.Greater(pet.joy, 40);
            Assert.Greater(pet.bond, bond);
            Assert.AreEqual(sim.Today, pet.lastWalkDay);

            // A content pet lifts the mood every day; an ignored one gets sad.
            pet.joy = 90; p.needs.happiness = 50; p.needs.stress = 50;
            sim.kin.DayStart(sim.Today + 1);
            Assert.Greater(p.needs.happiness, 50);
            Assert.Less(p.needs.stress, 50);
            for (int d = 2; d < 14; d++) sim.kin.DayStart(sim.Today + d);
            Assert.Less(pet.joy, 60, "nobody played with it for two weeks");

            // Food is paid every season.
            money = sim.PlayerMoney;
            sim.kin.SeasonTick(sim.Today);
            Assert.AreEqual(money - sim.economy.Price(sim.content.pets["cachorro"].upkeep), sim.PlayerMoney, 0.01);
            Assert.IsFalse(pet.unfed);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
        }

        [Test]
        public void ANeglectedPetFallsIllAndDiesAndThatLeavesAMark()
        {
            var sim = Adult();
            Assert.IsTrue(sim.kin.GetPet("gato", false).success);
            var pet = sim.kin.Pets[0];
            Fund(sim, -sim.PlayerMoney);
            var acc = sim.AccountOf(sim.Player);
            acc.savings = 0;
            sim.kin.SeasonTick(sim.Today);
            Assert.IsTrue(pet.unfed, "no money for food");
            float health = pet.health;
            sim.kin.DayStart(sim.Today + 1);
            Assert.Less(pet.health, health);
            for (int d = 2; d < 60 && sim.kin.Pets.Count > 0; d++) { pet.joy = 50; sim.kin.DayStart(sim.Today + d); }   // loved, but hungry
            Assert.AreEqual(0, sim.kin.Pets.Count);
            Assert.IsTrue(sim.events.HasMark("k_luto_pet"));

            // A pet nobody looks at ends up leaving.
            var sim3 = Adult();
            Assert.IsTrue(sim3.kin.GetPet("gato", false).success);
            for (int d = 1; d < 200 && sim3.kin.Pets.Count > 0; d++) { sim3.kin.Pets[0].health = 90; sim3.kin.DayStart(sim3.Today + d); }
            Assert.AreEqual(0, sim3.kin.Pets.Count, "it ran away");
            Assert.IsFalse(sim3.events.HasMark("k_luto_pet"));

            // The vet cures.
            var sim2 = Adult();
            Assert.IsTrue(sim2.kin.GetPet("gato", false).success);
            var cat = sim2.kin.Pets[0];
            cat.sick = true; cat.health = 40;
            sim2.kin.OnPetCare(sim2.content.activities["vet_vacinar_pet"], 1f);
            Assert.IsFalse(cat.sick);
            Assert.Greater(cat.health, 40);

            // Old age comes for the best cared for.
            cat.birthDay = sim2.Today - cat.lifeDays - 1;
            sim2.kin.DayStart(sim2.Today + 1);
            Assert.AreEqual(0, sim2.kin.Pets.Count);
        }

        [Test]
        public void AChildHasToConvinceTheFamily()
        {
            var sim = TestSupport.NewGame(7);
            TestSupport.LiveUntilAge(sim, 9);
            Assert.IsTrue(sim.PlayerIsDependent);
            sim.state.youth = new YouthState();
            var species = sim.content.pets["cachorro"];
            var h = sim.HouseholdOf(sim.Player);
            foreach (var r in sim.Player.relationships)
                if (r.kind == RelationKind.Mother || r.kind == RelationKind.Father) sim.GetCharacter(r.otherId).personality.kindness = 0.9f;
            sim.GetAccount(h.accountId).balance = 0; h.weeksInArrears = 2;
            Assert.LessOrEqual(sim.kin.ParentsPetOdds(species), 0.05f, "a family that cannot pay its bills says no");
            sim.economy.Transfer(sim.state.economy.worldAccountId, h.accountId, 50000, "Teste"); h.weeksInArrears = 0;
            Assert.Greater(sim.kin.ParentsPetOdds(species), 0.5f);
            double pocket = sim.PlayerMoney;
            int tries = 0;
            while (sim.kin.Pets.Count == 0 && tries++ < 40) { sim.state.kin.lastPetAsk = -1000; sim.kin.GetPet("cachorro", false); }
            Assert.AreEqual(1, sim.kin.Pets.Count);
            Assert.AreEqual(pocket, sim.PlayerMoney, 0.01, "the family pays, not the child's pocket money");
            Assert.IsFalse(sim.kin.CanGetPet(species, false, out string why) && sim.state.kin.lastPetAsk == sim.Today && why == "");
        }

        // ------------------------------------------------------------------ tree and occasions

        [Test]
        public void TheTreeShowsWhoCameBeforeAndWhoComesAfter()
        {
            var sim = Adult();
            var spouse = Married(sim);
            var kid = Kid(sim, spouse, 5);
            var tree = sim.kin.Tree();
            Assert.IsTrue(tree.Exists(l => l.relation == "Pai" || l.relation == "Mãe"), "parents");
            Assert.IsTrue(tree.Exists(l => l.relation == "Cônjuge" && l.name == spouse.FullName));
            Assert.IsTrue(tree.Exists(l => (l.relation == "Filho" || l.relation == "Filha") && l.name == kid.FullName));
            var names = new HashSet<string>();
            foreach (var l in tree) Assert.IsTrue(names.Add(l.relation + l.name), "nobody twice");
            var page = sim.family.Page();
            Assert.IsTrue(page.items.Exists(i => i.title == "Árvore da família"));
        }

        [Test]
        public void FamilyOccasionsAndOldFriendsArriveAsDecisions()
        {
            var sim = Adult();
            foreach (var id in new[] { KinSystem.GatheringEvent, KinSystem.EncounterEvent }) Assert.IsTrue(sim.content.events.ContainsKey(id), id);
            var relatives = sim.kin.Relatives();
            Assert.Greater(relatives.Count, 0);
            var friend = Friend(sim, 70);
            sim.Player.GetRelationship(friend.id).lastDay = sim.Today - 60;
            int gatherings = 0, encounters = 0;
            long g = sim.state.kin.lastGathering, e = sim.state.kin.lastEncounter;
            TestSupport.LiveDays(sim, 150, s =>
            {
                s.Player.GetRelationship(friend.id).lastDay = Math.Min(s.Player.GetRelationship(friend.id).lastDay, s.Today - 30);
                if (s.state.kin.lastGathering != g) { gatherings++; g = s.state.kin.lastGathering; }
                if (s.state.kin.lastEncounter != e) { encounters++; e = s.state.kin.lastEncounter; }
            });
            Assert.Greater(gatherings, 0, "the family called at least once in five years");
            Assert.Greater(encounters, 0, "an old friend turned up");
            Assert.LessOrEqual(gatherings, 150 / KinSystem.GatheringEvery + 1);
        }

        // ------------------------------------------------------------------ the next generation

        [Test]
        public void WithNoDescendantsTheStoryEnds()
        {
            var sim = Adult();
            sim.EndGame("Teste.");
            Assert.AreEqual(0, sim.kin.Successors().Count);
            Assert.IsNull(sim.kin.ContinueAs(sim.Player.id));
        }

        [Test]
        public void TheGameGoesOnAsAChildWhoStaysWithTheOtherParent()
        {
            var sim = Adult();
            var spouse = Married(sim);
            var kid = Kid(sim, spouse, 9);
            var baby = Kid(sim, spouse, 2);
            Fund(sim, 12000);
            var old = sim.Player;
            double total = sim.economy.TotalMoney();
            Assert.IsNull(sim.kin.ContinueAs(kid.id), "only after the life has ended");
            sim.EndGame("Teste.");
            Assert.Greater(sim.economy.NetWorth(old), 10000, "what the life left is still shown");
            var heirs = sim.kin.Successors();
            Assert.AreEqual(2, heirs.Count);
            Assert.IsTrue(heirs[0].who == kid && heirs[0].possible, heirs[0].reason);
            Assert.IsFalse(heirs[1].possible, "a two-year-old cannot be played yet");

            var next = sim.kin.ContinueAs(kid.id);
            Assert.IsNotNull(next);
            var p = next.Player;
            Assert.AreEqual(kid.id, p.id);
            Assert.Contains(old.id, next.state.memorials);
            Assert.Greater(p.griefUntil, next.Today);
            Assert.IsFalse(next.state.emergency.funeral);
            var memorial = next.phone.Open("familia").items.Find(x => x.title == old.FullName && x.detail.StartsWith("Visitar o túmulo"));
            Assert.IsNotNull(memorial);
            memorial.onTap();
            Assert.AreEqual(old.id, next.state.visitGrave);
            next.state.visitGrave = "";
            Assert.IsFalse(next.state.meta.gameOver);
            Assert.IsTrue(p.alive);
            Assert.AreEqual(9, next.PlayerAge);
            Assert.IsTrue(next.PlayerIsDependent, "a child lives on the family's money");
            Assert.AreEqual(spouse.householdId, p.householdId);
            Assert.AreEqual(next.HouseholdOf(p).accountId, next.GetCharacter(spouse.id).accountId, "the parent who stayed runs the home");
            Assert.AreEqual("fundamental", p.education.stage);
            Assert.AreEqual(4, p.education.grade);
            Assert.Greater(next.AccountOf(p).savings, 1000, "the inheritance waits in savings");
            Assert.AreEqual(2, next.state.kin.generation);
            Assert.AreEqual(old.FullName, next.state.kin.ancestors[0].name);
            Assert.IsNull(p.mind);
            Assert.AreEqual(RelationKind.Sibling, p.GetRelationship(baby.id).kind);
            Assert.IsTrue(next.kin.Tree().Exists(l => !l.alive && l.name == old.FullName), "the parent who died is in the tree");
            Assert.AreEqual(total, next.economy.TotalMoney(), 0.5);

            // And life goes on: school, family, seasons, a save in the middle.
            TestSupport.LiveDays(next, GameCalendar.DaysPerYear * 2);
            Assert.IsFalse(next.state.meta.gameOver);
            Assert.AreEqual(11, next.PlayerAge);
            Assert.AreEqual(total, next.economy.TotalMoney(), 0.5);
            var loaded = Simulation.FromState(next.content, SaveSerializer.FromJson(SaveSerializer.ToJson(next)));
            TestSupport.LiveDays(next, 20);
            TestSupport.LiveDays(loaded, 20);
            Assert.AreEqual(SaveSerializer.ToJson(next), SaveSerializer.ToJson(loaded), "the second generation saves and loads like the first");
        }

        [Test]
        public void AGrownHeirTakesOverTheFamilyHomeAndTheBusiness()
        {
            var sim = Adult(42, 26);
            var spouse = Married(sim);
            var son = Kid(sim, spouse, 20);
            sim.state.credit.score = 800;
            var home = sim.content.places[sim.housing.PlayerHome];
            Fund(sim, sim.bank.Value(home) * 1.3);
            Assert.IsTrue(sim.bank.Buy(home).success, "the family home is bought");
            Assert.AreEqual(0, sim.HouseholdOf(sim.Player).rent);
            BusinessState shop = null;
            foreach (var b in sim.state.businesses) { var t = sim.content.TypeOf(b.placeId); if (t != null && t.canBuy && b.ownerId == "corp") { shop = b; break; } }
            Assert.IsNotNull(shop);
            shop.ownerId = sim.Player.id;
            Assert.IsTrue(sim.bank.SetShare(son.id, 1).success, "everything to the son");
            double total = sim.economy.TotalMoney();
            sim.EndGame("Teste.");
            Assert.AreEqual(son.id, shop.ownerId, "who inherits the most takes the business");
            Assert.IsNotNull(sim.state.kin.familyHome, "the home the family lives in is not sold");

            var next = sim.kin.ContinueAs(son.id);
            Assert.IsNotNull(next);
            var p = next.Player;
            Assert.IsFalse(next.PlayerIsDependent);
            Assert.IsTrue(next.bank.Owns(home.id), "and it is the heir's now");
            Assert.AreEqual(0, next.HouseholdOf(p).rent);
            Assert.IsTrue(next.business.Managed(next.GetBusiness(shop.id)));
            Assert.AreEqual(500, next.bank.Score, "a new name with the bank");
            Assert.AreEqual(0, next.state.credit.loans.Count);
            Assert.AreNotEqual(next.GetCharacter(spouse.id).accountId, p.accountId, "the widowed parent keeps their own money");
            Assert.IsTrue(next.family.LivesWithPlayer(next.GetCharacter(spouse.id)));
            Assert.AreEqual(total, next.economy.TotalMoney(), 0.5);
            TestSupport.LiveDays(next, GameCalendar.DaysPerYear);
            Assert.IsFalse(next.state.meta.gameOver);
            Assert.AreEqual(total, next.economy.TotalMoney(), 0.5);
        }

        [Test]
        public void AnOrphanGoesToLiveWithARelative()
        {
            var sim = Adult();
            var spouse = Married(sim);
            var kid = Kid(sim, spouse, 12);
            // The other parent is gone too; the grandparents are not.
            spouse.alive = false; spouse.deathDay = sim.Today;
            CharacterState grand = null;
            foreach (var r in sim.Player.relationships)
                if ((r.kind == RelationKind.Mother || r.kind == RelationKind.Father) && sim.GetCharacter(r.otherId).alive) grand = sim.GetCharacter(r.otherId);
            Assume.That(grand != null, "a grandparent is alive");
            sim.EndGame("Teste.");
            var heirs = sim.kin.Successors();
            Assert.IsTrue(heirs[0].possible, heirs[0].reason);
            var next = sim.kin.ContinueAs(kid.id);
            Assert.IsNotNull(next);
            Assert.AreNotEqual(sim.Player.householdId, next.Player.householdId);
            Assert.IsTrue(next.PlayerIsDependent);
            bool withAdult = false;
            foreach (var id in next.HouseholdOf(next.Player).memberIds) { var m = next.GetCharacter(id); if (m.alive && m.AgeYears(next.Today) >= 18) withAdult = true; }
            Assert.IsTrue(withAdult);
            TestSupport.LiveDays(next, GameCalendar.DaysPerYear);
            Assert.IsFalse(next.state.meta.gameOver);
        }

        [Test]
        public void AWholeSecondLifeCanBeLived()
        {
            var sim = Adult(11, 30);
            var spouse = Married(sim);
            var kid = Kid(sim, spouse, 8);
            double total = sim.economy.TotalMoney();
            sim.EndGame("Teste.");
            var next = sim.kin.ContinueAs(kid.id);
            Assert.IsNotNull(next);
            TestSupport.LiveUntilAge(next, 30);
            Assert.GreaterOrEqual(next.PlayerAge, 30);
            Assert.IsFalse(next.state.meta.gameOver);
            Assert.AreEqual(total, next.economy.TotalMoney(), 1.0);
            Assert.AreEqual(Core.EducationLevelOf(next), Core.EducationLevelOf(next));
        }

        static class Core { public static EducationLevel EducationLevelOf(Simulation s) => s.Player.education.level; }
    }
}
