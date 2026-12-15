using System;
using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Running a business the player owns: staff, pay policy, publicity, renovations, cash and sale.</summary>
    public class BusinessManagementTests
    {
        /// <summary>An adult player who has just bought a business that employs people.</summary>
        static Simulation Owner(out BusinessState biz, long seed = 42)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 20);
            biz = null;
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || !type.canBuy || type.jobs.Count == 0) continue;
                if (sim.business.Staff(b).Count >= 2 && (biz == null || sim.business.Valuation(b) < sim.business.Valuation(biz))) biz = b;
            }
            Assert.IsNotNull(biz, "a business with staff is for sale");
            Fund(sim, sim.business.Valuation(biz) + 3000);
            Assert.IsTrue(sim.business.Buy(biz));
            Assert.IsTrue(sim.business.Managed(biz));
            // The cheapest shop in town may come with an empty till: the new owner brings two payrolls of working capital.
            double bill = sim.business.WageBill(biz);
            if (sim.GetAccount(biz.accountId).balance < bill)
            {
                Fund(sim, bill * 2);
                Assert.IsTrue(sim.business.Deposit(biz, bill * 2).success);
            }
            return sim;
        }

        static void Fund(Simulation sim, double amount)
        {
            var world = sim.GetAccount(sim.state.economy.worldAccountId);
            Assert.IsTrue(sim.economy.Transfer(world.id, sim.Player.accountId, amount, "Teste"));
        }

        [Test]
        public void Dismissing_pays_severance_and_opens_a_vacancy_the_owner_can_fill()
        {
            var sim = Owner(out var biz);
            biz.manualHiring = true;
            var staff = sim.business.Staff(biz);
            var out1 = staff[0];
            string profession = out1.job.professionId;
            int before = sim.business.Vacancies(biz);
            double total = sim.economy.TotalMoney(), wage = sim.career.WeeklyGross(out1), had = sim.GetAccount(out1.accountId).balance;
            Assert.IsTrue(sim.business.Dismiss(biz, out1).success);
            Assert.IsNull(out1.job);
            Assert.AreEqual(before + 1, sim.business.Vacancies(biz));
            Assert.AreEqual(had + wage, sim.GetAccount(out1.accountId).balance, 0.01, "one week of salary as severance");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);

            var candidates = sim.business.Candidates(biz);
            Assert.IsNotEmpty(candidates, "somebody can take the post");
            foreach (var c in candidates) Assert.AreNotEqual(sim.Player, c.person);
            var pick = candidates[0];
            Assert.IsTrue(sim.business.HireFor(biz, pick.person, pick.profession).success);
            Assert.AreEqual(biz.id, pick.person.job.businessId);
            Assert.AreEqual(before, sim.business.Vacancies(biz));
            Assert.IsFalse(sim.business.HireFor(biz, out1, sim.content.professions[profession]).success && sim.business.Vacancies(biz) < 0, "no hiring beyond the posts");
        }

        [Test]
        public void Manual_hiring_keeps_vacancies_for_the_owner()
        {
            var sim = Owner(out var biz, 7);
            biz.manualHiring = true;
            foreach (var e in sim.business.Staff(biz)) sim.business.Dismiss(biz, e);
            Assert.AreEqual(0, sim.business.Staff(biz).Count);
            TestSupport.LiveDays(sim, GameCalendar.DaysPerSeason * 6);
            Assert.AreEqual(0, sim.business.Staff(biz).Count, "nobody walks in while the owner hires by hand");
            Assert.Less(sim.business.StaffFactor(biz), 0.6f, "an empty shop sells about half");

            // Automatic hiring recruits by itself; with everybody in town employed, better pay is what brings people over
            // (they may still leave later for a job their new diploma opens, as any resident does).
            biz.manualHiring = false;
            biz.wageFactor = 1.25f;
            int hired = 0;
            sim.OnLog += e => { if (e.text.StartsWith(biz.name + " contratou")) hired++; };
            int candidateDays = 0;
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 2, x => { if (x.business.Candidates(biz).Count > 0) candidateDays++; });
            // Either the shop took somebody on at its weekly settlement, or people looking for work walked in by themselves.
            if (candidateDays > 0)
                Assert.IsTrue(hired > 0 || sim.business.Staff(biz).Count > 0, "with automatic hiring the posts get filled by whoever is available");
        }

        [Test]
        public void Wage_policy_changes_pay_and_marketing_and_renovation_change_demand()
        {
            var sim = Owner(out var biz);
            var e = sim.business.Staff(biz)[0];
            double normal = sim.career.WeeklyGross(e);
            biz.wageFactor = 1.25f;
            Assert.AreEqual(normal * 1.25, sim.career.WeeklyGross(e), 1.0);
            biz.wageFactor = 1f;

            float baseDemand = sim.business.DemandFactor(biz);
            biz.marketing = 2;
            Assert.AreEqual(baseDemand * 1.15f, sim.business.DemandFactor(biz), 0.001f);
            biz.marketing = 0;

            sim.business.Deposit(biz, 2500);
            double total = sim.economy.TotalMoney();
            Assert.IsTrue(sim.business.CanUpgrade(biz, out string why), why);
            Assert.IsTrue(sim.business.Upgrade(biz).success);
            Assert.AreEqual(1, biz.upgradeLevel);
            Assert.AreEqual(baseDemand * 1.10f, sim.business.DemandFactor(biz), 0.001f);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01, "the renovation is paid to the outside economy");

            string profession = e.job.professionId;
            int vac = sim.business.Vacancies(biz);
            if (sim.business.CanAddSlot(biz, profession, out _))
            {
                Assert.IsTrue(sim.business.AddSlot(biz, profession).success);
                Assert.AreEqual(vac + 1, sim.business.Vacancies(biz));
            }
        }

        [Test]
        public void Promotion_bonus_and_cash_moves_keep_the_books_balanced()
        {
            var sim = Owner(out var biz);
            sim.business.Deposit(biz, 1500);
            double total = sim.economy.TotalMoney();
            CharacterState promoted = null;
            foreach (var e in sim.business.Staff(biz))
                if (sim.business.CanPromote(e, out _)) { promoted = e; break; }
            if (promoted != null)
            {
                int level = promoted.job.level;
                double pay = sim.career.WeeklyGross(promoted);
                Assert.IsTrue(sim.business.Promote(biz, promoted).success);
                Assert.AreNotEqual(level, promoted.job.level);
                Assert.GreaterOrEqual(sim.career.WeeklyGross(promoted), pay);
            }
            var first = sim.business.Staff(biz)[0];
            float perf = first.job.performance;
            Assert.IsTrue(sim.business.Bonus(biz, first).success);
            Assert.GreaterOrEqual(first.job.performance, perf);
            double mine = sim.PlayerMoney, free = sim.business.Withdrawable(biz);
            Assert.Greater(free, 0);
            Assert.IsTrue(sim.business.Withdraw(biz, free + 5000).success, "asks for more than allowed: gets what is free");
            Assert.AreEqual(mine + free, sim.PlayerMoney, 0.01);
            Assert.GreaterOrEqual(sim.GetAccount(biz.accountId).balance, sim.business.WageBill(biz), "the payroll stays covered");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
        }

        [Test]
        public void Underpaid_staff_leave_and_well_paid_staff_raise_quality()
        {
            var sim = Owner(out var low, 3);
            low.manualHiring = true;
            low.wageFactor = 0.9f;
            int before = sim.business.Staff(low).Count;
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 3);
            Assert.Less(sim.business.Staff(low).Count, before, "below-market pay makes people resign");

            var sim2 = Owner(out var high, 3);
            high.wageFactor = 1.25f;
            TestSupport.LiveDays(sim2, GameCalendar.DaysPerYear * 2);
            if (sim2.business.Managed(high) && sim2.business.Staff(high).Count > 0) Assert.Greater(high.quality, 1.0f, "a well-paid team lifts the place");
        }

        [Test]
        public void Selling_returns_the_business_to_investors_and_pays_the_owner()
        {
            var sim = Owner(out var biz);
            double total = sim.economy.TotalMoney(), mine = sim.PlayerMoney, price = sim.business.SalePrice(biz);
            Assert.IsTrue(sim.business.Sell(biz).success);
            Assert.IsFalse(sim.business.Managed(biz));
            Assert.AreEqual(mine + price, sim.PlayerMoney, 0.01);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.01);
            Assert.IsTrue(sim.Player.job == null || sim.Player.job.businessId != biz.id, "the owner's occupation ends");
            TestSupport.LiveDays(sim, 14);
            Assert.IsFalse(sim.state.meta.gameOver);
        }

        [Test]
        public void Owner_pages_work_and_survive_a_save()
        {
            var sim = Owner(out var biz);
            biz.wageFactor = 1.1f; biz.marketing = 1; biz.payoutShare = 0.5f; biz.extraSlots["x"] = 1; biz.manualHiring = true;
            var root = sim.phone.Open("empresas");
            UiPage manage = null;
            foreach (var item in root.items) if (item.kind == UiKind.Button && item.title.StartsWith(biz.name)) manage = item.onTap();
            Assert.IsNotNull(manage, "the Companies app opens the management page");
            int buttons = 0;
            var random = new Random(1);
            // Tap every button of the management page and of the pages it opens: nothing throws.
            var queue = new List<UiPage> { manage };
            for (int i = 0; i < queue.Count && i < 30; i++)
                foreach (var item in queue[i].items)
                {
                    if (item.kind != UiKind.Button || !item.enabled || item.title.StartsWith("Vender") || item.title.StartsWith("Confirmar")) continue;
                    buttons++;
                    var next = item.onTap();
                    if (next != null && queue.Count < 30) queue.Add(next);
                }
            Assert.Greater(buttons, 8);
            var loaded = Simulation.FromState(TestSupport.Content(), SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            var same = loaded.GetBusiness(biz.id);
            Assert.AreEqual(biz.wageFactor, same.wageFactor);
            Assert.AreEqual(biz.marketing, same.marketing);
            Assert.AreEqual(biz.payoutShare, same.payoutShare);
            Assert.AreEqual(biz.manualHiring, same.manualHiring);
            Assert.AreEqual(1, same.extraSlots["x"]);
        }

        [Test]
        public void A_managed_business_runs_for_years_without_creating_money()
        {
            var sim = Owner(out var biz, 9);
            biz.marketing = 3; biz.wageFactor = 1.1f;
            double world0 = sim.GetAccount(sim.state.economy.worldAccountId).balance;
            double total = sim.economy.TotalMoney();
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 3);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 1.0, "money only moves between accounts");
            Assert.Greater(biz.lastRevenue, 0);
            // Publicity comes out of the till every week; a shop that spends all it earns on wages has nothing left for it.
            if (sim.business.Managed(biz))
                Assert.IsTrue(biz.lastMarketing > 0 || sim.GetAccount(biz.accountId).balance < 1, "publicity is paid whenever there is cash: " + biz.name);
            foreach (var a in sim.state.accounts)
                if (a.id != sim.state.economy.worldAccountId) Assert.GreaterOrEqual(a.balance, -0.01, a.name);
        }
    }
}
