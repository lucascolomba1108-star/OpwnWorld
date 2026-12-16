using System.Collections.Generic;
using NUnit.Framework;
using OpwnWorld.Sim;

namespace OpwnWorld.Tests
{
    /// <summary>Credit score, loans, buying, financing, letting and selling homes, the property market and the will.</summary>
    [TestFixture]
    public class BankTests
    {
        /// <summary>An adult with a job, so that the bank has an income to look at.</summary>
        static Simulation Worker(long seed = 21)
        {
            var sim = TestSupport.NewGame(seed);
            TestSupport.LiveUntilAge(sim, 19);
            if (sim.Player.job == null || CareerSystem.IsFreelance(sim.career.Prof(sim.Player)))
                foreach (var o in sim.career.GetOpenings(sim.Player))
                {
                    if (!o.eligible || o.freelance) continue;
                    sim.career.Hire(sim.Player, sim.GetBusiness(o.businessId), sim.content.professions[o.professionId], o.level, o.partTime, o.apprentice, o.shiftId);
                    break;
                }
            Assert.IsNotNull(sim.Player.job, "no job to be had");
            Assert.Greater(sim.bank.WeeklyIncome(), 0);
            return sim;
        }

        /// <summary>Money from the rest of the city to the player (or back, when negative): nothing is created.</summary>
        static void Fund(Simulation sim, double amount)
        {
            string world = sim.state.economy.worldAccountId, me = sim.Player.accountId;
            if (amount >= 0) Assert.IsTrue(sim.economy.Transfer(world, me, amount, "teste"));
            else sim.economy.TransferUpTo(me, world, -amount, "teste");
        }

        static void Broke(Simulation sim)
        {
            var acc = sim.AccountOf(sim.Player);
            acc.balance += acc.savings; acc.savings = 0;
            Fund(sim, -acc.balance);
        }

        static PlaceDef CheapHome(Simulation sim, int skip = 0)
        {
            PlaceDef best = null;
            var homes = new List<PlaceDef>(sim.housing.Rentables());
            homes.Sort((a, b) => a.rent != b.rent ? a.rent.CompareTo(b.rent) : string.CompareOrdinal(a.id, b.id));
            foreach (var p in homes)
            {
                if (!sim.housing.IsVacant(p) || sim.bank.Owns(p.id)) continue;
                if (skip-- > 0) continue;
                best = p; break;
            }
            Assert.IsNotNull(best);
            return best;
        }

        [Test]
        public void ABetterNameBorrowsMoreAndPaysLess()
        {
            var sim = Worker();
            var c = sim.state.credit;
            c.score = 350;
            double lowLimit = sim.bank.PersonalLimit();
            float lowRate = sim.bank.PersonalRate(), lowHome = sim.bank.MortgageRate();
            c.score = 850;
            Assert.Greater(sim.bank.PersonalLimit(), lowLimit * 3);
            Assert.Less(sim.bank.PersonalRate(), lowRate);
            Assert.Less(sim.bank.MortgageRate(), lowHome);
            Assert.Less(sim.bank.MortgageRate(), sim.bank.PersonalRate(), "a home as guarantee costs less than a promise");
            Assert.AreEqual(0.10f, sim.bank.MinDownPayment(), 0.001f);
            c.score = 450;
            Assert.AreEqual(0.20f, sim.bank.MinDownPayment(), 0.001f);
            c.score = 250;
            Assert.AreEqual(0, sim.bank.PersonalLimit());
            Assert.IsFalse(sim.bank.CanBorrow(10, 4, out string why));
            StringAssert.Contains("Score", why);
            Assert.AreEqual(1f, sim.bank.MinDownPayment(), "no financing either");
            c.score = 700;
            sim.career.Quit(sim.Player);
            Assert.IsFalse(sim.bank.CanBorrow(10, 4, out why));
            StringAssert.Contains("renda", why);

            var kid = TestSupport.NewGame(4);
            TestSupport.LiveUntilAge(kid, 12);
            Assert.IsFalse(kid.bank.CanBorrow(10, 4, out why));
            Assert.IsFalse(kid.bank.CanBuy(CheapHome(kid), 1f, 0, out why));
        }

        [Test]
        public void ALoanIsPaidBackWithInterestAndMakesAName()
        {
            var sim = Worker();
            var c = sim.state.credit;
            c.score = 600;
            double total = sim.economy.TotalMoney();
            double amount = System.Math.Floor(sim.bank.PersonalLimit() * 0.25);
            Assert.Greater(amount, 1);
            double before = sim.PlayerMoney;
            var r = sim.bank.Borrow(amount, 4);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(before + amount, sim.PlayerMoney, 0.01);
            var loan = c.loans[0];
            Assert.Greater(loan.installment * 4, amount, "interest is charged");
            Assert.Less(loan.installment * 4, amount * 1.6);
            float score = c.score;
            Fund(sim, amount);   // whatever the routine spends, the installments can be paid
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear + 1);
            Assert.AreEqual(0, c.loans.Count, "four installments later the debt is gone");
            Assert.GreaterOrEqual(c.paidOnTime, 4);
            Assert.Greater(c.score, score);
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5, "lending and paying back only move money");
        }

        [Test]
        public void MissedInstallmentsCostTheScoreAndThenTheName()
        {
            var sim = Worker();
            var c = sim.state.credit;
            c.score = 700;
            Assert.IsTrue(sim.bank.Borrow(System.Math.Floor(sim.bank.PersonalLimit() * 0.5), 8).success);
            var loan = c.loans[0];
            double owed = loan.balance;
            for (int i = 1; i <= BankSystem.MissesToDefault; i++)
            {
                Broke(sim);
                float score = c.score;
                sim.bank.SeasonTick(sim.Today);
                Assert.Less(c.score, score - 20);
                Assert.AreEqual(i, loan.missed);
            }
            Assert.Greater(loan.balance, owed, "interest and late fees pile up");
            Assert.IsTrue(c.defaulted);
            Assert.IsFalse(sim.bank.CanBorrow(5, 4, out string why));
            StringAssert.Contains("maus pagadores", why);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "defaulted", value = 1 }));
            // Paying again clears the name; the score takes much longer.
            Fund(sim, loan.balance * 2);
            sim.bank.SeasonTick(sim.Today);
            Assert.AreEqual(0, loan.missed);
            Assert.IsFalse(c.defaulted);
            Assert.Less(c.score, 600);
        }

        [Test]
        public void AHomeBoughtInCashEndsTheRentButNotTheCosts()
        {
            var sim = Worker();
            var home = CheapHome(sim);
            Fund(sim, sim.bank.Value(home) * 1.2 + sim.economy.Price(home.rent) * 4);
            Assert.IsTrue(sim.housing.Rent(home).success);
            var h = sim.HouseholdOf(sim.Player);
            Assert.Greater(h.rent, 0);
            double worth = sim.economy.NetWorth(sim.Player), price = sim.bank.Value(home);
            var r = sim.bank.Buy(home);
            Assert.IsTrue(r.success, r.message);
            Assert.AreEqual(0, h.rent, "the owner pays no rent");
            Assert.IsTrue(sim.bank.Owns(home.id));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "ownsHome", value = 1 }));
            Assert.AreEqual(worth - price * BankSystem.ClosingTax, sim.economy.NetWorth(sim.Player), price * 0.01, "money became a home, less the tax");
            Assert.IsFalse(sim.housing.CanRent(home, out _));
            Assert.IsFalse(sim.bank.CanSell(sim.bank.Owned(home.id), out string why), "not while living there");
            double money = sim.PlayerMoney, upkeep = sim.bank.Upkeep(sim.bank.Owned(home.id));
            Assert.Greater(upkeep, 0);
            sim.bank.SeasonTick(sim.Today);
            Assert.AreEqual(money - upkeep, sim.PlayerMoney, 1.5, "the building's fee and the tax are due every season (each rounded to the unit on the day it is charged)");
        }

        [Test]
        public void AFinancedHomeIsPaidOverTheYearsAndCanBeLostToTheBank()
        {
            var sim = Worker();
            var c = sim.state.credit;
            c.score = 750;
            var home = CheapHome(sim);
            double price = sim.bank.Value(home);
            // An income that carries the installments.
            sim.Player.job.raise = (float)System.Math.Max(1.0, BankSystem.Installment(price * 0.8, sim.bank.MortgageRate(), 40) / (sim.bank.WeeklyIncome() * 0.3));
            Fund(sim, price * 0.4 + sim.economy.Price(home.rent) * 4);
            Assert.IsTrue(sim.housing.Rent(home).success);
            Assert.IsFalse(sim.bank.CanBuy(home, 0.05f, 40, out string why), "below the minimum down payment");
            var r = sim.bank.Buy(home, 0.2f, 40);
            Assert.IsTrue(r.success, r.message);
            var loan = c.loans[0];
            Assert.AreEqual("imovel", loan.kind);
            Assert.AreEqual(price * 0.8, loan.balance, 1.0);
            Assert.AreEqual(0, sim.HouseholdOf(sim.Player).rent);
            double owed = loan.balance;
            sim.bank.SeasonTick(sim.Today);
            Assert.Less(loan.balance, owed, "an installment paid takes from the debt");
            Assert.AreEqual(39, loan.left);

            for (int i = 0; i < BankSystem.MissesToDefault; i++) { Broke(sim); sim.bank.SeasonTick(sim.Today); }
            Assert.IsFalse(sim.bank.Owns(home.id), "three installments missed: the bank takes the home");
            Assert.AreEqual(home.rent, sim.HouseholdOf(sim.Player).rent, 0.001, "and the former owner stays as a tenant");
            Assert.AreEqual(home.id, sim.housing.PlayerHome);
            Assert.Less(c.score, 500);
        }

        [Test]
        public void AHomeTooDearForTheIncomeIsNotFinanced()
        {
            var sim = Worker();
            sim.state.credit.score = 800;
            PlaceDef dear = null;
            foreach (var p in sim.housing.Rentables()) if (sim.housing.IsVacant(p) && (dear == null || p.rent > dear.rent)) dear = p;
            Fund(sim, sim.bank.Value(dear));
            Assert.IsFalse(sim.bank.CanBuy(dear, 0.2f, 80, out string why));
            StringAssert.Contains("40%", why);
            Assert.IsTrue(sim.bank.CanBuy(dear, 1f, 0, out why) || why.Contains("Precisa"), "cash is another matter");
        }

        [Test]
        public void ASecondHomeCanBeLetAndSold()
        {
            var sim = Worker();
            var c = sim.state.credit;
            var home = CheapHome(sim);
            Fund(sim, sim.bank.Value(home) * 1.5);
            Assert.IsTrue(sim.bank.Buy(home).success);
            var pr = sim.bank.Owned(home.id);
            Assert.IsFalse(sim.bank.LivesIn(pr), "bought as an investment");
            Assert.IsTrue(sim.bank.SetLet(pr, true).success);
            double rents = 0;
            int seasonsLet = 0;
            const int seasons = 80;   // long enough for tenants to come and to go, whatever the luck of the first weeks
            for (int i = 0; i < seasons; i++)
            {
                double earned = sim.state.meta.earnedThisWeek;
                sim.bank.SeasonTick(sim.Today);
                if (pr.occupied)
                {
                    seasonsLet++;
                    Assert.Greater(sim.state.meta.earnedThisWeek, earned, "rent is income");
                    rents += sim.state.meta.earnedThisWeek - earned;
                }
                sim.state.meta.earnedThisWeek = earned;
            }
            Assert.Greater(seasonsLet, seasons / 4, "tenants show up");
            Assert.Less(seasonsLet, seasons, "and the place is not let every single week");
            Assert.AreEqual(sim.economy.Price(home.rent) * (1 - BankSystem.LettingFee) * seasonsLet, rents, seasonsLet * 1.0);

            c.market[home.district] = sim.bank.MarketFactor(home.district) * 1.5f;   // the neighbourhood became fashionable
            double money = sim.PlayerMoney, expected = sim.bank.SaleProceeds(pr), value = sim.bank.Value(home);
            Assert.Less(expected, value, "the agent and the tax on the gain take their part");
            Assert.IsTrue(sim.bank.Sell(pr).success);
            Assert.AreEqual(money + expected, sim.PlayerMoney, 1.0);
            Assert.IsFalse(sim.bank.Owns(home.id));
        }

        [Test]
        public void SellingPaysTheBankFirst()
        {
            var sim = Worker();
            var c = sim.state.credit;
            c.score = 800;
            var home = CheapHome(sim);
            double price = sim.bank.Value(home);
            sim.Player.job.raise = (float)System.Math.Max(1.0, BankSystem.Installment(price * 0.9, sim.bank.MortgageRate(), 40) / (sim.bank.WeeklyIncome() * 0.3));
            Fund(sim, price * 0.2);
            Assert.IsTrue(sim.bank.Buy(home, 0.1f, 40).success);
            double owed = c.loans[0].balance, money = sim.PlayerMoney;
            Assert.IsTrue(sim.bank.Sell(sim.bank.Owned(home.id)).success);
            Assert.AreEqual(0, c.loans.Count, "the loan is settled with the sale");
            Assert.AreEqual(money + price * (1 - BankSystem.SaleFee) - owed, sim.PlayerMoney, 2.0);
        }

        [Test]
        public void PricesFollowTheEconomyAndStayWithinBounds()
        {
            var sim = Worker();
            var home = CheapHome(sim);
            var eco = sim.state.economy;
            double start = sim.bank.Value(home);
            eco.phase = 0;
            for (int i = 0; i < 30; i++) sim.bank.SeasonTick(sim.Today);
            float boom = sim.bank.MarketFactor(home.district);
            Assert.Greater(boom, 1.05f, "years of expansion push prices up");
            Assert.Greater(sim.bank.Value(home), start);
            eco.phase = 2;
            for (int i = 0; i < 30; i++) sim.bank.SeasonTick(sim.Today);
            Assert.Less(sim.bank.MarketFactor(home.district), boom, "a recession brings them down");
            for (int i = 0; i < 400; i++) sim.bank.SeasonTick(sim.Today);
            foreach (var kv in sim.state.credit.market) Assert.That(kv.Value, Is.InRange(BankSystem.MarketMin, BankSystem.MarketMax), kv.Key);
            Assert.Greater(sim.state.credit.market.Count, 5, "every neighbourhood has its own market");
        }

        [Test]
        public void BuyingBorrowingAndSellingNeitherCreateNorDestroyMoney()
        {
            var sim = Worker();
            sim.state.credit.score = 800;
            double total = sim.economy.TotalMoney();
            var home = CheapHome(sim);
            Fund(sim, sim.bank.Value(home) * 2);
            sim.bank.Borrow(System.Math.Floor(sim.bank.PersonalLimit() * 0.25), 4);
            Assert.IsTrue(sim.bank.Buy(home).success);
            var second = CheapHome(sim);
            sim.bank.Buy(second, 0.5f, 20);
            sim.bank.SetLet(sim.bank.Owned(home.id), true);
            TestSupport.LiveDays(sim, GameCalendar.DaysPerYear * 2);
            sim.bank.Sell(sim.bank.Owned(home.id));
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);

            // And all of it is in the save.
            var loaded = Simulation.FromState(sim.content, SaveSerializer.FromJson(SaveSerializer.ToJson(sim)));
            Assert.AreEqual(sim.state.credit.score, loaded.state.credit.score);
            Assert.AreEqual(sim.state.credit.loans.Count, loaded.state.credit.loans.Count);
            Assert.AreEqual(sim.state.credit.properties.Count, loaded.state.credit.properties.Count);
            Assert.AreEqual(sim.bank.MarketFactor(home.district), loaded.bank.MarketFactor(home.district));
            Assert.AreEqual(sim.economy.NetWorth(sim.Player), loaded.economy.NetWorth(loaded.Player), 0.01);
        }

        [Test]
        public void TheWillDecidesWhoInheritsAndThoseLeftOutRemember()
        {
            var sim = Worker();
            var heirs = sim.bank.Heirs();
            Assert.Greater(heirs.Count, 0, "the player has family");
            var law = sim.bank.EffectiveWill();
            Assert.Greater(law.Count, 0, "without a will the law names the family");
            // Everything to charity: the family is left out.
            Assert.IsTrue(sim.bank.SetShare(BankSystem.Charity, 1).success);
            var will = sim.bank.EffectiveWill();
            Assert.AreEqual(1, will.Count);
            Assert.AreEqual(1f, will[BankSystem.Charity], 0.001f);
            var home = CheapHome(sim);
            Fund(sim, sim.bank.Value(home) * 1.5);
            Assert.IsTrue(sim.bank.Buy(home).success);
            double total = sim.economy.TotalMoney();
            var left = heirs[0];
            float before = sim.npcs.MemoryBalance(left);
            sim.EndGame("teste");
            Assert.Less(sim.AccountOf(sim.Player).balance, 1.0, "the estate was handed over, home included");
            Assert.AreEqual(0, sim.state.credit.properties.Count);
            Assert.Less(sim.npcs.MemoryBalance(left), before, "whoever was left out remembers");
            Assert.AreEqual(total, sim.economy.TotalMoney(), 0.5);
        }

        [Test]
        public void WithoutAWillTheFamilyInheritsInEqualParts()
        {
            var sim = Worker();
            var law = sim.bank.LegalHeirs();
            Assert.Greater(law.Count, 0);
            Fund(sim, 9000);
            var balances = new Dictionary<string, double>();
            foreach (var id in law.Keys) balances[sim.GetCharacter(id).accountId] = sim.GetAccount(sim.GetCharacter(id).accountId).balance;
            double estate = System.Math.Floor(sim.AccountOf(sim.Player).balance + sim.AccountOf(sim.Player).savings);
            sim.EndGame("teste");
            double received = 0;
            foreach (var kv in balances) received += sim.GetAccount(kv.Key).balance - kv.Value;
            Assert.AreEqual(estate, received, law.Count + 1.0);
        }

        [Test]
        public void EventsCanReadAndMoveTheScore()
        {
            var sim = Worker();
            sim.state.credit.score = 500;
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "credit", value = 40 } }, "");
            Assert.AreEqual(540, sim.bank.Score, 0.01);
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "creditAbove", value = 500 }));
            Assert.IsFalse(Conditions.Check(sim, new ConditionDef { type = "creditBelow", value = 500 }));
            Assert.IsTrue(Conditions.Check(sim, new ConditionDef { type = "inDebt", value = 0 }));
            Effects.Apply(sim, new List<EffectDef> { new EffectDef { type = "credit", value = -5000 } }, "");
            Assert.AreEqual(BankSystem.MinScore, sim.bank.Score);
        }
    }
}
