using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Closed-loop money: every payment is a transfer between two accounts (people, households, businesses,
    /// the treasury and the "world" account that stands for the rest of the city). Nothing is created or destroyed.
    /// Also owns the macro cycle (prices, wages, unemployment, interest) that the other systems read.
    /// </summary>
    public partial class EconomySystem
    {
        readonly Simulation sim;
        public EconomySystem(Simulation sim) { this.sim = sim; }

        EconomyState Eco => sim.state.economy;
        EconomyConfig Cfg => sim.content.economy;

        /// <summary>Session counters for the time-skip summary (not saved).</summary>
        public double playerIncome, playerExpense;

        public AccountState CreateAccount(string ownerKind, string ownerId, string name, double balance)
        {
            var a = new AccountState { id = sim.NewId("acc"), ownerKind = ownerKind, ownerId = ownerId, name = name, balance = balance };
            sim.Register(a);
            return a;
        }

        public AccountState Treasury => sim.GetAccount(Eco.treasuryAccountId);
        public AccountState World => sim.GetAccount(Eco.worldAccountId);

        public double Price(double basePrice)
        {
            double v = basePrice * Eco.priceIndex;
            return v >= 20 ? Math.Round(v) : MathUtil.Round2(v);
        }

        public double Wage(double baseWage) => Math.Round(baseWage * Eco.wageIndex);

        /// <summary>Moves money between accounts. Returns false (and moves nothing) if the payer cannot afford it.</summary>
        public bool Transfer(string fromId, string toId, double amount, string memo)
        {
            amount = MathUtil.Round2(amount);
            if (amount <= 0) return true;
            var from = sim.GetAccount(fromId);
            var to = sim.GetAccount(toId);
            if (from == null || to == null || from == to) return false;
            bool unlimited = from.ownerKind == "treasury" || from.ownerKind == "world";
            if (!unlimited && from.balance + 1e-6 < amount) return false;
            from.balance = MathUtil.Round2(from.balance - amount);
            to.balance = MathUtil.Round2(to.balance + amount);
            Record(from, -amount, memo);
            Record(to, amount, memo);
            return true;
        }

        /// <summary>Pays as much as the payer can afford. Returns the amount actually paid.</summary>
        public double TransferUpTo(string fromId, string toId, double amount, string memo)
        {
            var from = sim.GetAccount(fromId);
            if (from == null) return 0;
            bool unlimited = from.ownerKind == "treasury" || from.ownerKind == "world";
            double pay = unlimited ? amount : Math.Min(amount, Math.Max(0, from.balance));
            pay = Math.Floor(pay * 100) / 100.0;
            return pay > 0 && Transfer(fromId, toId, pay, memo) ? pay : 0;
        }

        void Record(AccountState a, double amount, string memo)
        {
            bool isPlayer = sim.Player != null && a.id == sim.Player.accountId;
            if (isPlayer)
            {
                if (amount > 0) playerIncome += amount; else playerExpense -= amount;
            }
            if (a.ownerKind != "character" && a.ownerKind != "household") return;
            a.statement.Add(new Txn { day = sim.Today, amount = amount, memo = memo });
            // The player reads the statement in the bank app; for everybody else the last few lines are enough.
            if (a.statement.Count > (isPlayer ? 40 : 12)) a.statement.RemoveAt(0);
        }

        public double TotalMoney()
        {
            double t = 0;
            foreach (var a in sim.state.accounts) t += a.balance + a.savings;
            return t;
        }

        /// <summary>Player pays a business (or the world when there is no business) for a purchase.</summary>
        public bool PlayerPay(double amount, string placeId, string memo)
        {
            var biz = sim.BusinessAt(placeId);
            string to = biz != null ? biz.accountId : Eco.worldAccountId;
            if (!Transfer(sim.Player.accountId, to, amount, memo)) return false;
            if (biz != null) biz.weekRevenue += amount;
            return true;
        }

        public double NetWorth(CharacterState c)
        {
            // Once a life is over its estate has been handed on: what counts is what it left.
            if (c == sim.Player && sim.state.meta.gameOver) return sim.state.kin.estateLeft;
            var a = sim.AccountOf(c);
            double v = a != null ? a.balance + a.savings : 0;
            foreach (var kv in c.items)
                if (sim.content.items.TryGetValue(kv.Key, out var item)) v += item.price * Eco.priceIndex * 0.5 * kv.Value;
            foreach (var b in sim.state.businesses)
                if (b.ownerId == c.id) v += sim.business.Valuation(b);
            if (c == sim.Player) v += sim.bank.Equity();   // homes at today's value, less everything owed
            if (c == sim.Player) v += sim.macro.PortfolioValue;   // shares and foreign money at today's prices
            return v;
        }

        public bool Deposit(double amount)
        {
            var a = sim.AccountOf(sim.Player);
            amount = Math.Floor(amount);
            if (amount <= 0 || a.balance < amount) return false;
            a.balance = MathUtil.Round2(a.balance - amount);
            a.savings = MathUtil.Round2(a.savings + amount);
            return true;
        }

        public bool Withdraw(double amount)
        {
            var a = sim.AccountOf(sim.Player);
            amount = Math.Min(Math.Floor(amount), Math.Floor(a.savings));
            if (amount <= 0) { amount = a.savings; if (amount <= 0) return false; }
            a.savings = MathUtil.Round2(a.savings - amount);
            a.balance = MathUtil.Round2(a.balance + amount);
            return true;
        }

        /// <summary>Registers recurring income of the player (wages, allowance, pension, profit) for the weekly personal budget.</summary>
        public void NoteEarned(double amount) { if (amount > 0) sim.state.meta.earnedThisWeek += amount; }

        public static readonly string[] LifestyleNames = { "Econômico", "Normal", "Confortável" };
        public static readonly float[] HomeShareOptions = { 0f, 0.15f, 0.3f, 0.5f };

        public float LifestyleShare(int level)
        {
            var l = Cfg.lifestyleShare;
            return l.Count == 0 ? 0f : l[Math.Max(0, Math.Min(l.Count - 1, level))];
        }

        /// <summary>
        /// Once a week (at the start of each season) the player's own cost of living leaves the account automatically: personal spending in local
        /// businesses (according to the chosen lifestyle) and, while living with the family, a share for the house.
        /// </summary>
        public void PlayerBudget(long day)
        {
            var p = sim.Player;
            var meta = sim.state.meta;
            double earned = meta.earnedThisWeek;
            meta.earnedThisWeek = 0;
            if (p == null || !p.alive || earned <= 0) return;
            int age = p.AgeYears(day);
            var h = sim.HouseholdOf(p);
            bool withFamily = h != null && h.accountId != p.accountId;

            if (withFamily && age >= 14 && p.job != null && meta.homeShare > 0)
            {
                double help = TransferUpTo(p.accountId, h.accountId, Math.Round(earned * meta.homeShare), "Ajuda em casa");
                if (help > 0)
                {
                    sim.relationships.FamilyReaction(meta.homeShare >= 0.5f ? 1.5f : 0.8f);
                    sim.Log(LogKind.Money, "Você ajudou em casa com " + GameCalendar.Money(help) + ".");
                }
            }
            else if (withFamily && age >= 18 && p.job != null) sim.relationships.FamilyReaction(-1.5f);

            double personal = Math.Round(earned * LifestyleShare(meta.lifestyle));
            if (personal >= 1)
            {
                string[] spots = { "bazar", "lanchonete", "loja_centro", "restaurante_centro" };
                var spot = sim.BusinessAt(spots[(int)(GameCalendar.SeasonIndex(day) & 3)]);
                double paid = TransferUpTo(p.accountId, spot != null ? spot.accountId : Eco.worldAccountId, personal, age < 14 ? "Doces e passeios" : "Gastos pessoais");
                if (spot != null) spot.weekRevenue += paid;
            }
            if (meta.lifestyle == 0) p.needs.Add("happiness", -3);
            else if (meta.lifestyle >= 2) { p.needs.Add("happiness", 4); p.needs.Add("stress", -4); }
        }

        /// <summary>
        /// Income tax on one week of pay. Whoever earns more pays a larger share: the pay is cut in slices (economy.json,
        /// at wage index 1, so the slices follow the wages over the decades) and each slice has its own rate.
        /// </summary>
        public double IncomeTax(double gross)
        {
            var brackets = Cfg.taxBrackets;
            if (brackets == null || brackets.Count == 0)
                return Math.Round(Math.Max(0, gross - Wage(Cfg.taxFreeLimit)) * Cfg.incomeTaxRate * sim.politics.IncomeTaxFactor);
            double tax = 0;
            for (int i = 0; i < brackets.Count; i++)
            {
                double from = Wage(brackets[i].from);
                if (gross <= from) break;
                double to = i + 1 < brackets.Count ? Wage(brackets[i + 1].from) : double.MaxValue;
                tax += (Math.Min(gross, to) - from) * brackets[i].rate;
            }
            return Math.Round(tax * sim.politics.IncomeTaxFactor);   // what the governments of the country decided
        }

        /// <summary>Share of a weekly pay that goes in income tax (0..1), for the screens that explain a salary.</summary>
        public double IncomeTaxShare(double gross) => gross > 0 ? IncomeTax(gross) / gross : 0;

        public float SavingsYearlyYield => Eco.interestRate * Cfg.savingsSpread;

        /// <summary>Cash a household keeps untouched before spending on leisure (at price index 1; a stock, sized for the short year).</summary>
        public const float HouseholdReserve = 35;
        /// <summary>A family pays the allowance only while it holds at least this much (at price index 1).</summary>
        public const float AllowanceFloor = 20;

        // ------------------------------------------------------------------ once per season

        public static string PhaseName(int phase) => phase == 0 ? "Expansão" : phase == 2 ? "Recessão" : "Estabilidade";

        /// <summary>
        /// The macro cycle keeps its pace per YEAR: a season advances it by three monthly steps (phases, inflation, wages),
        /// so prices and wages at a given age are the same as with the former long year.
        /// </summary>
        public void MacroTick(long day)
        {
            for (int m = 0; m < GameCalendar.MonthsPerSeason; m++) MacroMonth();
            if (GameCalendar.SeasonOf(day) == 1)
            {
                var e = Eco;
                sim.phone.AddNews("Balanço do ano", "Inflação em " + Pct(e.inflation) + " ao ano, desemprego em " + Pct(e.unemployment) + " e juros em " + Pct(e.interestRate) + ".", "economia");
            }
        }

        void MacroMonth()
        {
            var e = Eco;
            var rng = sim.Rng;
            e.phaseMonthsLeft--;
            if (e.phaseMonthsLeft <= 0)
            {
                int old = e.phase;
                float r = rng.Value();
                if (e.phase == 1) e.phase = r < 0.45f ? 0 : (r < 0.72f ? 2 : 1);
                else if (e.phase == 0) e.phase = r < 0.68f ? 1 : 2;
                else e.phase = r < 0.75f ? 1 : 0;
                e.phaseMonthsLeft = e.phase == 2 ? rng.Range(5, 12) : rng.Range(8, 20);
                if (e.phase != old)
                {
                    string title = e.phase == 0 ? "Economia aquece" : e.phase == 2 ? "País entra em recessão" : "Economia se estabiliza";
                    string body = e.phase == 0 ? "Empresas voltam a contratar e os salários tendem a subir acima da inflação."
                        : e.phase == 2 ? "Vendas caem, demissões aumentam e as vagas ficam mais disputadas."
                        : "Indicadores voltam ao normal após período de turbulência.";
                    sim.phone.AddNews(title, body, "economia");
                    sim.Log(LogKind.Economy, title + ". " + body, e.phase == 2);
                }
            }
            // The world outside and the cost of money push on where growth and prices tend to (see Macro/MacroSystem).
            float tGrowth = (e.phase == 0 ? 0.045f : e.phase == 2 ? -0.03f : 0.02f) + sim.macro.GrowthPush;
            float tInfl = (e.phase == 0 ? 0.062f : e.phase == 2 ? 0.035f : 0.042f) + sim.macro.InflationPush;
            float tUnemp = e.phase == 0 ? 0.06f : e.phase == 2 ? 0.14f : 0.09f;
            e.growth = MathUtil.Lerp(e.growth, tGrowth, 0.25f) + rng.Noise(0.004f);
            e.inflation = MathUtil.Clamp(MathUtil.Lerp(e.inflation, tInfl, 0.2f) + rng.Noise(0.004f), 0.01f, 0.25f);
            e.unemployment = MathUtil.Clamp(MathUtil.Lerp(e.unemployment, tUnemp, 0.15f) + rng.Noise(0.003f), 0.03f, 0.25f);
            float tRate = MathUtil.Clamp(e.inflation + 0.045f + (e.phase == 0 ? 0.01f : e.phase == 2 ? -0.01f : 0f), 0.02f, 0.25f);
            if (!sim.macro.Enabled) e.interestRate = MathUtil.Lerp(e.interestRate, tRate, 0.2f);   // otherwise the central bank decides, meeting by meeting
            e.priceIndex *= 1.0 + e.inflation / 12.0;
            // Nominal wages follow inflation plus half of real growth: in recessions real wages fall.
            e.wageIndex *= 1.0 + (e.inflation + e.growth * 0.5) / 12.0;
        }

        public static string Pct(float v) => (v * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + "%";

        /// <summary>Pensions and informal income (odd jobs paid by the rest of the city).</summary>
        public void PublicTransfers(long day)
        {
            foreach (var c in sim.state.characters)
            {
                if (!c.alive) continue;
                double pension = Math.Round(Wage(Cfg.pension) * sim.politics.SpendingFactor);   // pensions follow what the country decided to spend
                if (c.retired && Transfer(Eco.treasuryAccountId, c.accountId, pension, "Aposentadoria") && c == sim.Player) NoteEarned(pension);
                if (c.informalIncome > 0 && c.job == null && !c.retired)
                {
                    float factor = (Eco.phase == 2 ? 0.7f : 1f) * sim.Rng.Range(0.6f, 1.25f);
                    Transfer(Eco.worldAccountId, c.accountId, Wage(c.informalIncome * factor), "Serviços avulsos");
                }
            }
        }

        public void HouseholdBills(long day)
        {
            double basket=FarmMarket.BasketFactor(sim);
            var player = sim.Player;
            foreach (var h in sim.state.households)
            {
                int members = 0;
                foreach (var id in h.memberIds) { var m = sim.GetCharacter(id); if (m != null && m.alive) members++; }
                if (members == 0) continue;
                bool isPlayers = h.accountId == player.accountId;
                double unpaid = 0, rentShortfall = 0;
                // The other adults of the player's home put in their part before anything is paid.
                if (isPlayers) sim.family.CollectShares(h, day);

                // 1. Rent
                if (h.rent > 0)
                {
                    double rent = RentOf(h);
                    var landlord = sim.BusinessAt("imobiliaria");
                    double paid = TransferUpTo(h.accountId, landlord != null ? landlord.accountId : Eco.worldAccountId, rent, "Aluguel");
                    if (landlord != null) landlord.weekRevenue += paid;
                    rentShortfall = rent - paid;
                    unpaid += rentShortfall;
                }
                // 2. Groceries: what the relatives ate last week leaves the pantry (the player's own meals are counted
                //    one by one as they happen), then the family restocks up to one week of meals.
                int others = members - (h.memberIds.Contains(player.id) && player.alive ? 1 : 0);
                h.foodStock = Math.Max(0, h.foodStock - others * 3 * GameCalendar.DaysPerSeason);
                float target = members * 3 * GameCalendar.DaysPerSeason;
                float missing = Math.Max(0, target - h.foodStock);
                if (missing > 0)
                {
                    double mealPrice = Cfg.mealCost * Eco.priceIndex * sim.macro.Group("food") * basket * (h.upgrades.Contains("geladeira") ? 0.9 : 1.0);
                    var market = sim.BusinessAt("supermarket");
                    double paid = TransferUpTo(h.accountId, market != null ? market.accountId : Eco.worldAccountId, missing * mealPrice, "Compras da semana");
                    if (market != null) market.weekRevenue += paid;
                    h.foodStock += (float)(paid / mealPrice);
                }
                // 3. Utilities
                double util = Math.Round(Price(Cfg.utilitiesPerPerson * members) * sim.macro.Group("energy"));
                double utilPaid = TransferUpTo(h.accountId, Eco.treasuryAccountId, util, "Água e luz");
                unpaid += util - utilPaid;
                if (isPlayers) sim.family.PayChildCosts(h, day);
                // 4. Old debt, then local leisure with what is left over a small reserve.
                if (h.debt > 0)
                {
                    // Pay the original creditors even if the family has moved. Old saves
                    // carry an undivided balance, which keeps its historic destination.
                    var agency = sim.BusinessAt("imobiliaria");
                    double rentDue = Math.Max(0, Math.Min(h.debt, h.rentArrears));
                    double condoDue = Math.Max(0, Math.Min(h.debt-rentDue, h.condoArrears));
                    double otherDue = MathUtil.Round2(h.debt-rentDue-condoDue);
                    double rentPaid = TransferUpTo(h.accountId, agency?.accountId ?? Eco.worldAccountId, rentDue, "Aluguel atrasado");
                    if (agency != null) agency.weekRevenue += rentPaid;
                    double condoPaid = TransferUpTo(h.accountId, Eco.worldAccountId, condoDue, "Condomínio atrasado");
                    double otherPaid = TransferUpTo(h.accountId, Eco.treasuryAccountId, otherDue, "Contas atrasadas");
                    h.rentArrears = MathUtil.Round2(rentDue-rentPaid);
                    h.condoArrears = MathUtil.Round2(condoDue-condoPaid);
                    h.debt = MathUtil.Round2(h.rentArrears+h.condoArrears+otherDue-otherPaid);
                }
                var acc = sim.GetAccount(h.accountId);
                if (!isPlayers && acc != null && acc.balance > Price(HouseholdReserve))
                {
                    double leisure = (acc.balance - Price(HouseholdReserve)) * Cfg.leisureShare;
                    string[] spots = { "bazar", "lanchonete", "loja_centro", "restaurante_centro" };
                    var spot = sim.BusinessAt(spots[(int)((GameCalendar.SeasonIndex(day) + Rng.StableHash(h.id)) & 3)]);
                    if (spot != null && Transfer(h.accountId, spot.accountId, leisure, "Lazer")) spot.weekRevenue += leisure;
                }

                if (unpaid > 0.5)
                {
                    h.debt = MathUtil.Round2(h.debt + unpaid);
                    h.rentArrears = MathUtil.Round2(h.rentArrears + rentShortfall);
                    h.weeksInArrears++;
                    if (h.id == player.householdId)
                        sim.Log(LogKind.Money, "Faltou dinheiro em casa: " + GameCalendar.Money(unpaid) + " em contas ficaram atrasadas.", true);
                }
                else if (h.debt <= 0) h.weeksInArrears = 0;

                // 5. Allowance for the player while a dependent child.
                if (h.id == player.householdId && !isPlayers && player.alive)
                {
                    int age = player.AgeYears(day);
                    var list = Cfg.allowanceByAge;
                    if (age < list.Count && list[age] > 0 && acc != null && acc.balance > Price(AllowanceFloor) && h.debt <= 0 && !sim.youth.AllowanceSuspended())
                    {
                        // The allowance is the base of the age times what the player negotiated with the parents (YouthSystem).
                        double allowance = sim.youth.AllowanceNow(age);
                        if (Transfer(h.accountId, player.accountId, allowance, "Mesada"))
                        {
                            NoteEarned(allowance);
                            sim.Log(LogKind.Money, "Você recebeu a mesada: " + GameCalendar.Money(allowance) + ".");
                        }
                    }
                }
            }
        }

        /// <summary>The bank pays interest on savings out of its own account.</summary>
        public void SavingsInterest(long day)
        {
            var bank = sim.BusinessAt("banco");
            double rate = SavingsYearlyYield / GameCalendar.SeasonsPerYear;
            foreach (var a in sim.state.accounts)
            {
                if (a.savings <= 0) continue;
                double interest = MathUtil.Round2(a.savings * rate);
                if (interest <= 0) continue;
                var payer = bank != null ? sim.GetAccount(bank.accountId) : World;
                if (payer.balance < interest) payer = World;
                payer.balance = MathUtil.Round2(payer.balance - interest);
                a.savings = MathUtil.Round2(a.savings + interest);
                if (bank != null && payer.id == bank.accountId) bank.weekCosts += interest;
                if (a.id == sim.Player.accountId)
                {
                    playerIncome += interest;
                    sim.Log(LogKind.Money, "Sua poupança rendeu " + GameCalendar.Money(interest) + ".");
                }
            }
        }
    }
}
