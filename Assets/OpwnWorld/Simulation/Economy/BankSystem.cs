using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Money the player owes: a personal loan or the financing of a home.</summary>
    public class LoanState
    {
        public string id = "", kind = "", label = "", placeId = "";
        public double balance;        // still owed
        public double installment;    // due at each settlement (once a season)
        public float rate;            // interest per season
        public int left;              // installments left
        public int missed;            // installments missed in a row
        public long startDay;
    }

    /// <summary>A home the player owns.</summary>
    public class PropertyState
    {
        public string placeId = "";
        public double price;          // what was paid for it
        public long boughtDay;
        public bool let;              // offered for rent while the player does not live there
        public bool occupied;         // a tenant is living there
        public double lastIncome;     // rent received at the last settlement, after costs
    }

    public class CreditState
    {
        /// <summary>0..1000: how much banks trust the player. Built by paying on time, lost by missing payments.</summary>
        public float score = 500;
        public List<LoanState> loans = new List<LoanState>();
        public List<PropertyState> properties = new List<PropertyState>();
        /// <summary>Neighbourhood -> price factor of its homes (1 = the catalogue price). Moves every season.</summary>
        public Dictionary<string, float> market = new Dictionary<string, float>();
        /// <summary>Neighbourhood -> change of the factor at the last settlement.</summary>
        public Dictionary<string, float> trend = new Dictionary<string, float>();
        public int paidOnTime, missedTotal;
        public long lastRequestDay = -100000;
        /// <summary>Three installments missed in a row: no bank lends until the debt is settled.</summary>
        public bool defaulted;
        /// <summary>The will: heir (character id, or "caridade") -> share. Empty: the law decides.</summary>
        public Dictionary<string, float> will = new Dictionary<string, float>();
    }

    /// <summary>
    /// Credit and property. A score that follows how the player pays; personal loans whose limit and interest depend on
    /// it; homes that can be bought in cash or financed, lived in, let or sold, at prices that move with the economy;
    /// and a will. Every amount moves between accounts: nothing is created or destroyed here.
    /// </summary>
    public class BankSystem
    {
        readonly Simulation sim;
        public BankSystem(Simulation sim) { this.sim = sim; }

        CreditState C => sim.state.credit;
        CharacterState P => sim.Player;
        EconomyState Eco => sim.state.economy;

        public const float MinScore = 0, MaxScore = 1000, LendingScore = 300, FinancingScore = 400, GoodScore = 700;
        public const int AdultAge = 18, MissesToDefault = 3;
        /// <summary>Catalogue price of a home, in weekly rents (about fifteen years of rent in the short year).</summary>
        public const float PriceToRent = 60f;
        public const float ClosingTax = 0.03f, SaleFee = 0.05f, GainTax = 0.10f, ForcedSale = 0.85f;
        public const float CondoShare = 0.12f, PropertyTaxPerSeason = 0.003f, LettingFee = 0.10f;
        public const float MarketMin = 0.55f, MarketMax = 1.9f;
        public static readonly int[] LoanTerms = { 4, 8, 12, 16 };
        public static readonly int[] MortgageTerms = { 20, 40, 60, 80 };
        public static readonly float[] LoanShares = { 0.25f, 0.5f, 1f };
        public const string Charity = "caridade";

        // ------------------------------------------------------------------ score

        public float Score => C.score;

        public static string ScoreName(float score) =>
            score < LendingScore ? "Ruim" : score < 500 ? "Baixo" : score < GoodScore ? "Bom" : score < 850 ? "Muito bom" : "Excelente";

        public void AddScore(float delta) => C.score = MathUtil.Clamp(C.score + delta, MinScore, MaxScore);

        /// <summary>What reaches the player's account in a normal week: pay after tax, the pension, rent from tenants.</summary>
        public double WeeklyIncome()
        {
            double income = 0;
            if (P.job != null)
            {
                double gross = sim.career.WeeklyGross(P);
                income += gross - sim.economy.IncomeTax(gross);
            }
            else if (P.retired) income += sim.economy.Wage(sim.content.economy.pension);
            foreach (var pr in C.properties) if (pr.let && pr.occupied) income += Math.Max(0, pr.lastIncome);
            return Math.Max(0, income);
        }

        public double DebtTotal() { double t = 0; foreach (var l in C.loans) t += l.balance; return MathUtil.Round2(t); }
        public double InstallmentsTotal() { double t = 0; foreach (var l in C.loans) t += Math.Min(l.installment, l.balance * (1 + l.rate)); return MathUtil.Round2(t); }
        double PersonalDebt() { double t = 0; foreach (var l in C.loans) if (l.kind == "pessoal") t += l.balance; return t; }

        static float Lerp(float a, float b, float t) => a + (b - a) * MathUtil.Clamp01(t);
        float Trust => MathUtil.Clamp01((C.score - LendingScore) / (MaxScore - LendingScore));

        /// <summary>Interest per season of a personal loan: the base rate plus what the bank charges for the risk.</summary>
        public float PersonalRate() => (Eco.interestRate + Lerp(0.60f, 0.10f, Trust)) / GameCalendar.SeasonsPerYear;

        /// <summary>Interest per season of a home loan: the home is the guarantee, so the risk costs far less.</summary>
        public float MortgageRate() => (Eco.interestRate + Lerp(0.10f, 0.02f, Trust)) / GameCalendar.SeasonsPerYear;

        /// <summary>
        /// How much more the bank lends without a guarantee: from half a pay to a whole year of pays, by score, less what
        /// is already owed. (Pay comes once a season, and so do the installments.)
        /// </summary>
        public double PersonalLimit()
        {
            if (C.score < LendingScore || C.defaulted) return 0;
            double pays = Lerp(0.5f, GameCalendar.SeasonsPerYear, Trust);
            return Math.Max(0, Math.Floor(WeeklyIncome() * pays - PersonalDebt()));
        }

        /// <summary>The fixed installment that pays a debt in n settlements at a rate per settlement.</summary>
        public static double Installment(double amount, float rate, int n)
        {
            if (n <= 0) return amount;
            if (rate <= 0) return MathUtil.Round2(amount / n);
            double f = Math.Pow(1 + rate, n);
            return MathUtil.Round2(amount * rate * f / (f - 1));
        }

        string BankAccount(double amount)
        {
            var bank = sim.BusinessAt("banco");
            var acc = bank != null ? sim.GetAccount(bank.accountId) : null;
            return acc != null && acc.balance >= amount ? acc.id : Eco.worldAccountId;
        }

        string BankIn()
        {
            var bank = sim.BusinessAt("banco");
            return bank != null ? bank.accountId : Eco.worldAccountId;
        }

        // ------------------------------------------------------------------ personal loans

        public LoanState RuralQuote(FarmPlot plot)
        {
            double amount=sim.economy.Price(120);
            float rate=MortgageRate();
            return new LoanState { kind="rural",label="Custeio · "+sim.content.PlaceName(plot.placeId),placeId=plot.placeId,
                balance=amount,rate=rate,installment=Installment(amount,rate,4),left=4,startDay=sim.Today };
        }

        public bool CanFinance(FarmPlot plot)=>plot.mill && plot.ownerId==P.id && sim.PlayerAge>=18 &&
            sim.state.farms.Contains(plot) && !C.defaulted && !C.loans.Exists(l=>l.missed>0 || (l.kind=="rural" && l.placeId==plot.placeId));

        internal ActionResult FinanceFarm(FarmPlot plot,LoanState offer)
        {
            var loan=RuralQuote(plot);
            if(!CanFinance(plot) || offer.balance!=loan.balance || offer.rate!=loan.rate || loan.balance<=0 ||
                !sim.economy.Transfer(BankAccount(loan.balance),P.accountId,loan.balance,loan.label))
                return ActionResult.Fail("A proposta mudou ou o crédito não foi liberado.");
            loan.id=sim.NewId("loan");
            C.loans.Add(loan);
            plot.version++;
            sim.time.Advance(15);
            return ActionResult.Ok("Crédito liberado. Acompanhe as parcelas no banco.");
        }

        public bool CanBorrow(double amount, int seasons, out string reason)
        {
            reason = "";
            if (sim.PlayerAge < AdultAge) { reason = "Crédito só para maiores de " + AdultAge + " anos"; return false; }
            if (C.defaulted) { reason = "Seu nome está na lista de maus pagadores: regularize as dívidas primeiro"; return false; }
            if (C.score < LendingScore) { reason = "Score de crédito muito baixo (" + Math.Round(C.score) + ")"; return false; }
            double income = WeeklyIncome();
            if (income <= 0) { reason = "O banco exige uma renda comprovada"; return false; }
            if (amount < 1) { reason = "Valor inválido"; return false; }
            if (amount > PersonalLimit()) { reason = "Acima do seu limite de " + GameCalendar.Money(PersonalLimit()); return false; }
            double total = InstallmentsTotal() + Installment(amount, PersonalRate(), seasons);
            if (total > income * 0.35) { reason = "As parcelas passariam de 35% da sua renda"; return false; }
            return true;
        }

        public ActionResult Borrow(double amount, int seasons)
        {
            amount = Math.Floor(amount);
            if (!CanBorrow(amount, seasons, out string reason)) return ActionResult.Fail(reason);
            // Asking again and again in a few days looks like trouble.
            if (sim.Today - C.lastRequestDay < GameCalendar.DaysPerSeason) AddScore(-5);
            C.lastRequestDay = sim.Today;
            float rate = PersonalRate();
            if (!sim.economy.Transfer(BankAccount(amount), P.accountId, amount, "Empréstimo pessoal")) return ActionResult.Fail("O banco não liberou o dinheiro.");
            var loan = new LoanState
            {
                id = sim.NewId("loan"), kind = "pessoal", label = "Empréstimo pessoal", balance = amount, rate = rate, left = seasons,
                installment = Installment(amount, rate, seasons), startDay = sim.Today
            };
            C.loans.Add(loan);
            string msg = "Empréstimo de " + GameCalendar.Money(amount) + " liberado: " + seasons + " parcelas de " + GameCalendar.Money(loan.installment) + ", uma por semana de acerto.";
            sim.Log(LogKind.Money, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>Pays what is left of a loan at once: the interest of the remaining installments is not charged.</summary>
        public ActionResult PayOff(LoanState loan)
        {
            if (loan == null || !C.loans.Contains(loan)) return ActionResult.Fail("Dívida não encontrada.");
            double owed = MathUtil.Round2(loan.balance);
            if (!sim.economy.Transfer(P.accountId, BankIn(), owed, "Quitação: " + loan.label)) return ActionResult.Fail("Você precisa de " + GameCalendar.Money(owed) + " para quitar.");
            Close(loan, true);
            return ActionResult.Ok("Dívida quitada: " + loan.label + ".");
        }

        void Close(LoanState loan, bool early)
        {
            C.loans.Remove(loan);
            AddScore(early ? 10 : 15);
            sim.Log(LogKind.Money, "Você terminou de pagar: " + loan.label + ".", true);
            if (C.defaulted && !C.loans.Exists(l => l.missed > 0))
            {
                C.defaulted = false;
                sim.Log(LogKind.Money, "Seu nome saiu da lista de maus pagadores.", true);
            }
        }

        // ------------------------------------------------------------------ the property market

        public float MarketFactor(string district) => C.market.TryGetValue(district ?? "", out float f) ? f : 1f;
        public float MarketTrend(string district) => C.trend.TryGetValue(district ?? "", out float t) ? t : 0f;

        public static string TrendName(float trend) => trend > 0.008f ? "em alta" : trend < -0.008f ? "em queda" : "estável";

        /// <summary>What a home is worth today: its catalogue price, the prices of the day and the mood of its neighbourhood.</summary>
        public double Value(PlaceDef place) =>
            place == null ? 0 : Math.Round(sim.economy.Price(place.rent * PriceToRent) * MarketFactor(place.district));

        public PropertyState Owned(string placeId) => C.properties.Find(p => p.placeId == placeId);
        public bool Owns(string placeId) => Owned(placeId) != null;
        public bool LivesIn(PropertyState pr) => pr != null && sim.housing.PlayerHome == pr.placeId && !sim.PlayerIsDependent;
        LoanState MortgageOf(string placeId) => C.loans.Find(l => l.kind == "imovel" && l.placeId == placeId);

        /// <summary>Smallest down payment the bank accepts (share of the price), or 1 when it does not finance at all.</summary>
        public float MinDownPayment() => C.defaulted || C.score < FinancingScore ? 1f : C.score >= GoodScore ? 0.10f : 0.20f;

        /// <summary>Prices of every neighbourhood move a little each season: with the economy, against interest, and back to normal.</summary>
        void MoveMarket()
        {
            var districts = new List<string>();
            foreach (var place in sim.content.placeList)
                if (place.rentable && !districts.Contains(place.district)) districts.Add(place.district);
            districts.Sort(string.CompareOrdinal);
            float cycle = Eco.phase == 0 ? 0.012f : Eco.phase == 2 ? -0.018f : 0.002f;
            float credit = -(Eco.interestRate - 0.10f) * 0.08f;
            foreach (var d in districts)
            {
                float f = MarketFactor(d);
                float drift = cycle + credit + sim.Rng.Noise(0.012f) + (1f - f) * 0.03f;
                float moved = MathUtil.Clamp(f * (1f + drift), MarketMin, MarketMax);
                C.trend[d] = moved / f - 1f;
                C.market[d] = moved;
            }
        }

        public bool CanBuy(PlaceDef place, float downShare, int seasons, out string reason)
        {
            reason = "";
            if (place == null || !place.rentable) { reason = "Este imóvel não está à venda"; return false; }
            if (sim.PlayerAge < AdultAge) { reason = "Apenas maiores de " + AdultAge + " anos"; return false; }
            if (Owns(place.id)) { reason = "Este imóvel já é seu"; return false; }
            if (sim.housing.PlayerHome != place.id && !sim.housing.IsVacant(place)) { reason = "Imóvel ocupado"; return false; }
            double price = Value(place), tax = Math.Round(price * ClosingTax);
            bool financed = seasons > 0 && downShare < 1f;
            if (financed)
            {
                float min = MinDownPayment();
                if (min >= 1f) { reason = C.defaulted ? "Com o nome na lista de maus pagadores, só à vista" : "Score de crédito baixo demais para financiar (" + Math.Round(C.score) + ")"; return false; }
                if (downShare < min - 0.001f) { reason = "Entrada mínima de " + Math.Round(min * 100) + "% para o seu score"; return false; }
                double income = WeeklyIncome();
                if (income <= 0) { reason = "O banco exige uma renda comprovada"; return false; }
                double part = Installment(price * (1 - downShare), MortgageRate(), seasons);
                if (InstallmentsTotal() + part > income * 0.40) { reason = "As parcelas passariam de 40% da sua renda"; return false; }
            }
            double upfront = Math.Round(price * (financed ? downShare : 1f)) + tax;
            if (sim.PlayerMoney < upfront) { reason = "Precisa de " + GameCalendar.Money(upfront) + (financed ? " (entrada e impostos)" : " (preço e impostos)"); return false; }
            return true;
        }

        /// <summary>Buys a home, in cash (seasons 0) or with a down payment and the rest financed.</summary>
        public ActionResult Buy(PlaceDef place, float downShare = 1f, int seasons = 0)
        {
            if (!CanBuy(place, downShare, seasons, out string reason)) return ActionResult.Fail(reason);
            bool financed = seasons > 0 && downShare < 1f;
            double price = Value(place), tax = Math.Round(price * ClosingTax);
            double down = Math.Round(price * (financed ? downShare : 1f));
            // The seller is the rest of the city; the financed part goes from the bank to the seller and never passes here.
            sim.economy.Transfer(P.accountId, Eco.worldAccountId, down, (financed ? "Entrada: " : "Compra: ") + place.name);
            sim.economy.Transfer(P.accountId, Eco.treasuryAccountId, tax, "Imposto de transmissão");
            var pr = new PropertyState { placeId = place.id, price = price, boughtDay = sim.Today };
            C.properties.Add(pr);
            if (financed)
            {
                float rate = MortgageRate();
                double owed = price - down;
                C.loans.Add(new LoanState
                {
                    id = sim.NewId("loan"), kind = "imovel", label = "Financiamento: " + place.name, placeId = place.id, balance = owed, rate = rate,
                    left = seasons, installment = Installment(owed, rate, seasons), startDay = sim.Today
                });
            }
            // Bought the roof over one's own head: the rent ends here.
            var h = sim.HouseholdOf(P);
            if (LivesIn(pr) && h != null) h.rent = 0;
            P.needs.Add("happiness", 12);
            string msg = "Você comprou " + place.name + " por " + GameCalendar.Money(price) + (financed ? ", com " + GameCalendar.Money(down) + " de entrada e " + seasons + " parcelas." : " à vista.");
            sim.Log(LogKind.Life, msg, true);
            return ActionResult.Ok(msg);
        }

        public bool CanSell(PropertyState pr, out string reason)
        {
            reason = "";
            if (pr == null || !C.properties.Contains(pr)) { reason = "Imóvel não encontrado"; return false; }
            if (LivesIn(pr)) { reason = "Você mora aqui: mude-se antes de vender"; return false; }
            return true;
        }

        /// <summary>What a sale would leave in the player's pocket today: price, less the agent, the tax on the gain and the loan.</summary>
        public double SaleProceeds(PropertyState pr, float share = 1f)
        {
            var place = sim.content.places.TryGetValue(pr.placeId, out var pl) ? pl : null;
            double price = Math.Round(Value(place) * share);
            double fee = Math.Round(price * SaleFee), gain = Math.Round(Math.Max(0, price - pr.price) * GainTax);
            var loan = MortgageOf(pr.placeId);
            return price - fee - gain - (loan != null ? loan.balance : 0);
        }

        public ActionResult Sell(PropertyState pr)
        {
            if (!CanSell(pr, out string reason)) return ActionResult.Fail(reason);
            double left = Liquidate(pr, 1f);
            var place = sim.content.places[pr.placeId];
            string msg = "Você vendeu " + place.name + ". " + (left >= 0 ? "Sobraram " + GameCalendar.Money(left) + " depois de taxas" + (left < Value(place) * 0.9 ? " e do financiamento." : ".") : "A venda não cobriu a dívida.");
            sim.Log(LogKind.Life, msg, true);
            return ActionResult.Ok(msg);
        }

        /// <summary>Turns a home into money: the buyer (the rest of the city) pays, then the agent, the tax and the bank are paid.</summary>
        double Liquidate(PropertyState pr, float share)
        {
            var place = sim.content.places.TryGetValue(pr.placeId, out var pl) ? pl : null;
            double price = Math.Round(Value(place) * share);
            double fee = Math.Round(price * SaleFee), gain = Math.Round(Math.Max(0, price - pr.price) * GainTax);
            sim.economy.Transfer(Eco.worldAccountId, P.accountId, price - fee, "Venda: " + (place != null ? place.name : "imóvel"));
            if (gain > 0) sim.economy.TransferUpTo(P.accountId, Eco.treasuryAccountId, gain, "Imposto sobre o ganho");
            double left = price - fee - gain;
            var loan = MortgageOf(pr.placeId);
            if (loan != null)
            {
                double paid = sim.economy.TransferUpTo(P.accountId, BankIn(), loan.balance, "Quitação: " + loan.label);
                left -= loan.balance;
                loan.balance = MathUtil.Round2(loan.balance - paid);
                if (loan.balance <= 0.5) { C.loans.Remove(loan); if (C.defaulted && !C.loans.Exists(l => l.missed > 0)) C.defaulted = false; }
                else { loan.kind = "pessoal"; loan.placeId = ""; loan.label = "Saldo do financiamento"; }   // the home is gone, the rest of the debt is not
            }
            C.properties.Remove(pr);
            return left;
        }

        /// <summary>Moves into a home the player owns: no deposit and no rent, only the costs of owning.</summary>
        public ActionResult MoveIn(PropertyState pr)
        {
            if (pr == null || !C.properties.Contains(pr)) return ActionResult.Fail("Imóvel não encontrado.");
            if (LivesIn(pr)) return ActionResult.Fail("Você já mora aqui.");
            if (!sim.content.places.TryGetValue(pr.placeId, out var place)) return ActionResult.Fail("Imóvel não encontrado.");
            pr.let = false; pr.occupied = false; pr.lastIncome = 0;
            sim.housing.Settle(place, 0);
            sim.Log(LogKind.Life, "Você se mudou para " + place.name + ", que é seu: nada de aluguel, só condomínio e imposto.", true);
            return ActionResult.Ok("Mudança feita! A casa é sua.");
        }

        public ActionResult SetLet(PropertyState pr, bool let)
        {
            if (pr == null || !C.properties.Contains(pr)) return ActionResult.Fail("Imóvel não encontrado.");
            if (let && LivesIn(pr)) return ActionResult.Fail("Você mora aqui.");
            pr.let = let;
            if (!let) { pr.occupied = false; pr.lastIncome = 0; }
            return ActionResult.Ok(let ? "Imóvel anunciado para alugar. O inquilino aparece conforme a procura no bairro." : "Imóvel retirado do mercado de aluguel.");
        }

        /// <summary>Costs of owning for one season: the building's fee and the property tax.</summary>
        public double Upkeep(PropertyState pr)
        {
            var place = sim.content.places.TryGetValue(pr.placeId, out var pl) ? pl : null;
            return place == null ? 0 : Math.Round(sim.economy.Price(place.rent * CondoShare)) + Math.Round(Value(place) * PropertyTaxPerSeason);
        }

        void SettleProperties()
        {
            var h = sim.HouseholdOf(P);
            foreach (var pr in C.properties)
            {
                if (!sim.content.places.TryGetValue(pr.placeId, out var place)) continue;
                double condo = Math.Round(sim.economy.Price(place.rent * CondoShare)), tax = Math.Round(Value(place) * PropertyTaxPerSeason);
                bool home = LivesIn(pr);
                if (home) { pr.let = false; pr.occupied = false; }
                pr.lastIncome = 0;
                if (pr.let)
                {
                    // A tenant comes and goes with the demand in the neighbourhood; an empty home still costs.
                    float demand = MathUtil.Clamp01(0.5f + (MarketFactor(place.district) - 1f) * 0.6f + MarketTrend(place.district) * 6f);
                    pr.occupied = pr.occupied ? sim.Rng.Chance(0.88f + demand * 0.1f) : sim.Rng.Chance(0.35f + demand * 0.4f);
                    if (pr.occupied)
                    {
                        double rent = Math.Round(sim.economy.Price(place.rent) * (1f - LettingFee));
                        sim.economy.Transfer(Eco.worldAccountId, P.accountId, rent, "Aluguel recebido: " + place.name);
                        sim.economy.NoteEarned(rent);
                        pr.lastIncome = rent;
                    }
                }
                double condoPaid = sim.economy.TransferUpTo(P.accountId, Eco.worldAccountId, condo, "Condomínio: " + place.name);
                double paid = condoPaid + sim.economy.TransferUpTo(P.accountId, Eco.treasuryAccountId, tax, "Imposto do imóvel: " + place.name);
                pr.lastIncome -= pr.let ? condo + tax : 0;
                double unpaid = condo + tax - paid;
                if (unpaid > 0.5)
                {
                    if (h != null && h.accountId == P.accountId)
                    {
                        h.debt = MathUtil.Round2(h.debt + unpaid);
                        h.condoArrears = MathUtil.Round2(h.condoArrears + condo - condoPaid);
                    }
                    AddScore(-10);
                    sim.Log(LogKind.Money, "Faltou dinheiro para o condomínio e o imposto de " + place.name + ": " + GameCalendar.Money(unpaid) + " ficaram em atraso.", true);
                }
            }
        }

        // ------------------------------------------------------------------ settlement

        /// <summary>Once a season, after wages and bills: prices move, homes cost and earn, and installments fall due.</summary>
        public void SeasonTick(long day)
        {
            MoveMarket();
            if (P == null || !P.alive) return;
            SettleProperties();
            foreach (var loan in C.loans.ToArray())
            {
                double interest = MathUtil.Round2(loan.balance * loan.rate);
                double due = Math.Min(loan.installment, MathUtil.Round2(loan.balance + interest));
                double paid = sim.economy.TransferUpTo(P.accountId, BankIn(), due, "Parcela: " + loan.label);
                loan.balance = MathUtil.Round2(loan.balance + interest - paid);
                if (paid >= due - 0.5)
                {
                    loan.left = Math.Max(0, loan.left - 1);
                    loan.missed = 0;
                    C.paidOnTime++;
                    AddScore(3);
                    if (loan.balance <= 0.5) { Close(loan, false); continue; }
                    if (loan.left == 0) loan.left = 1;   // late fees of the past left a tail
                }
                else
                {
                    loan.missed++;
                    C.missedTotal++;
                    loan.balance = MathUtil.Round2(loan.balance + (due - paid) * 0.02);
                    AddScore(-35);
                    P.needs.Add("stress", 6);
                    sim.Log(LogKind.Money, "Parcela em atraso: " + loan.label + " (" + GameCalendar.Money(due - paid) + " ficaram por pagar).", true);
                    if (loan.missed >= MissesToDefault) Default(loan);
                }
            }
            if (C.defaulted && !C.loans.Exists(l => l.missed > 0))
            {
                C.defaulted = false;
                sim.Log(LogKind.Money, "Seu nome saiu da lista de maus pagadores.", true);
            }
            // The quiet part of a good name: a steady job, money put aside, bills in order.
            if (sim.PlayerAge >= AdultAge)
            {
                var h = sim.HouseholdOf(P);
                bool heads = h != null && h.accountId == P.accountId;
                if (heads && h.weeksInArrears > 0) AddScore(-12);
                else
                {
                    float gain = 0;
                    if (P.job != null && day - P.job.startDay >= GameCalendar.DaysPerYear) gain += 1.5f;
                    var acc = sim.AccountOf(P);
                    if (acc != null && acc.savings >= WeeklyIncome() * 4 && acc.savings > 0) gain += 1f;
                    if (heads) gain += 0.5f;
                    if (C.score < 650 || C.loans.Count > 0) AddScore(gain);   // beyond "good", only credit paid on time proves more
                }
            }
        }

        /// <summary>Three installments in a row unpaid. A home loan takes the home; any other puts the name on the list.</summary>
        void Default(LoanState loan)
        {
            AddScore(-150);
            if(loan.kind=="rural")
            {
                var plot=sim.state.farms.Find(x=>x.ownerId==P.id && x.placeId==loan.placeId);
                if(plot!=null && plot.mill)
                {
                    plot.mill=false;
                    plot.version++;
                    loan.balance=Math.Max(0,MathUtil.Round2(loan.balance-sim.economy.Price(95)));
                    sim.Notify("Moinho retomado pelo banco. Saldo da dívida "+GameCalendar.Money(loan.balance)+".");
                    if(loan.balance<=0) { Close(loan,false); return; }
                    loan.kind="pessoal";
                    loan.label="Saldo de custeio";
                }
            }
            if (loan.kind == "imovel")
            {
                var pr = Owned(loan.placeId);
                if (pr != null)
                {
                    var place = sim.content.places.TryGetValue(pr.placeId, out var pl) ? pl : null;
                    bool home = LivesIn(pr);
                    double left = Liquidate(pr, ForcedSale);
                    // The former owner stays as a tenant of the bank: nobody is put out in the street.
                    var h = sim.HouseholdOf(P);
                    if (home && h != null && place != null) { h.rent = place.rent; sim.economy.WriteRent(h); }
                    sim.Log(LogKind.Life, "O banco tomou " + (place != null ? place.name : "o imóvel") + " por falta de pagamento e o vendeu às pressas."
                        + (left > 0 ? " Sobraram " + GameCalendar.Money(left) + "." : "") + (home ? " Você continua morando lá, agora de aluguel." : ""), true);
                    P.needs.Add("happiness", -15);
                    return;
                }
            }
            if (!C.defaulted)
            {
                C.defaulted = true;
                P.attr.Add("reputation", -2);
                sim.Log(LogKind.Money, "Três parcelas sem pagar: seu nome entrou na lista de maus pagadores. Nenhum banco empresta até você regularizar.", true);
            }
        }

        /// <summary>Homes at today's value, less everything owed.</summary>
        public double Equity()
        {
            double v = 0;
            foreach (var pr in C.properties) if (sim.content.places.TryGetValue(pr.placeId, out var place)) v += Value(place);
            return v - DebtTotal();
        }

        // ------------------------------------------------------------------ the will

        /// <summary>Who may be named in the will: partner, children, parents and siblings alive, and charity.</summary>
        public List<CharacterState> Heirs()
        {
            var list = new List<CharacterState>();
            foreach (var r in P.relationships)
            {
                bool close = r.kind == RelationKind.Partner || r.kind == RelationKind.Spouse || r.kind == RelationKind.Child || r.kind == RelationKind.Mother
                          || r.kind == RelationKind.Father || r.kind == RelationKind.Sibling;
                var c = close ? sim.GetCharacter(r.otherId) : null;
                if (c != null && c.alive && !list.Contains(c)) list.Add(c);
            }
            return list;
        }

        /// <summary>Whom the law gives the estate to when there is no will: partner and children; failing them, parents and siblings.</summary>
        public Dictionary<string, float> LegalHeirs()
        {
            var first = new List<string>();
            var second = new List<string>();
            foreach (var r in P.relationships)
            {
                var c = sim.GetCharacter(r.otherId);
                if (c == null || !c.alive) continue;
                if (r.kind == RelationKind.Spouse || r.kind == RelationKind.Partner || r.kind == RelationKind.Child) { if (!first.Contains(c.id)) first.Add(c.id); }
                else if (r.kind == RelationKind.Mother || r.kind == RelationKind.Father || r.kind == RelationKind.Sibling) { if (!second.Contains(c.id)) second.Add(c.id); }
            }
            var heirs = first.Count > 0 ? first : second;
            var shares = new Dictionary<string, float>();
            foreach (var id in heirs) shares[id] = 1f / heirs.Count;
            return shares;
        }

        /// <summary>The will as it stands: what the player wrote, without those who died since, or else the law.</summary>
        public Dictionary<string, float> EffectiveWill()
        {
            var shares = new Dictionary<string, float>();
            float total = 0;
            foreach (var kv in C.will)
            {
                if (kv.Value <= 0) continue;
                if (kv.Key != Charity) { var c = sim.GetCharacter(kv.Key); if (c == null || !c.alive) continue; }
                shares[kv.Key] = kv.Value; total += kv.Value;
            }
            if (total <= 0) return LegalHeirs();
            var norm = new Dictionary<string, float>();
            foreach (var kv in shares) norm[kv.Key] = kv.Value / total;
            return norm;
        }

        public ActionResult SetShare(string heirId, float share)
        {
            if (sim.PlayerAge < AdultAge) return ActionResult.Fail("Testamento só para maiores de " + AdultAge + " anos.");
            if (heirId != Charity) { var c = sim.GetCharacter(heirId); if (c == null || !c.alive) return ActionResult.Fail("Herdeiro inválido."); }
            if (share <= 0) MathUtil.Drop(ref C.will, heirId); else C.will[heirId] = share;
            return ActionResult.Ok("Testamento atualizado.");
        }

        /// <summary>
        /// The player died: homes are sold, debts are paid and what is left goes to the heirs. Those who were left out
        /// by a will, and those it favoured, remember it.
        /// </summary>
        public void SettleEstate()
        {
            var kin = sim.state.kin;
            kin.familyHome = null;
            kin.heldFor.Clear();
            var home = sim.HouseholdOf(P);
            bool familyStays = false;
            if (home != null && home.accountId == P.accountId)
                foreach (var id in home.memberIds) { var m = sim.GetCharacter(id); if (m != null && m.alive && m != P) familyStays = true; }
            foreach (var pr in C.properties.ToArray())
            {
                // The home the family lives in stays with whoever lives there; everything else is sold.
                if (familyStays && LivesIn(pr)) { kin.familyHome = pr; C.properties.Remove(pr); continue; }
                Liquidate(pr, 0.9f);
            }
            foreach (var loan in C.loans.ToArray())
            {
                double paid = sim.economy.TransferUpTo(P.accountId, BankIn(), loan.balance, "Espólio: " + loan.label);
                loan.balance = MathUtil.Round2(loan.balance - paid);
            }
            C.loans.Clear();   // what the estate could not pay dies with the debtor
            SettleBusinesses();
            var acc = sim.AccountOf(P);
            if (acc == null) return;
            acc.balance = MathUtil.Round2(acc.balance + acc.savings);
            acc.savings = 0;
            double estate = Math.Floor(acc.balance);
            bool written = C.will.Count > 0;
            var shares = EffectiveWill();
            if (estate <= 0) { sim.Log(LogKind.Life, "Não ficou herança para dividir.", true); return; }
            if (shares.Count == 0)
            {
                sim.economy.Transfer(acc.id, Eco.treasuryAccountId, estate, "Herança sem herdeiros");
                sim.Log(LogKind.Life, "Sem herdeiros, os " + GameCalendar.Money(estate) + " que ficaram foram para o poder público.", true);
                return;
            }
            var parts = new List<string>();
            foreach (var kv in shares)
            {
                double amount = Math.Floor(estate * kv.Value);
                if (amount <= 0) continue;
                if (kv.Key == Charity)
                {
                    sim.economy.Transfer(acc.id, Eco.worldAccountId, amount, "Doação em testamento");
                    parts.Add(GameCalendar.Money(amount) + " para a caridade");
                    continue;
                }
                var heir = sim.GetCharacter(kv.Key);
                if (heir == null) continue;
                var to = sim.GetAccount(heir.accountId);
                if (to == null) continue;
                // A child's part is kept by the family they live with until they can look after it themselves.
                bool shared = to.ownerKind != "character" || to.id == acc.id;
                if (shared) kin.heldFor[heir.id] = amount;
                if (to.id != acc.id) sim.economy.Transfer(acc.id, to.id, amount, "Herança de " + P.firstName);
                parts.Add(GameCalendar.Money(amount) + " para " + heir.firstName);
                if (written && kv.Value >= 0.5f && shares.Count > 1) sim.npcs.Remember(heir, "você me deixou a maior parte no testamento", 6f);
            }
            if (written)
                foreach (var c in Heirs())
                    if (!shares.ContainsKey(c.id)) sim.npcs.Remember(c, "você me deixou fora do testamento", -8f);
            sim.Log(LogKind.Life, (written ? "Testamento cumprido: " : "Herança dividida conforme a lei: ") + string.Join(", ", parts) + ".", true);
        }

        /// <summary>
        /// The player's businesses: the adult who inherits the most takes them over; with nobody to take them, they
        /// are sold to outside investors and the money joins the estate.
        /// </summary>
        void SettleBusinesses()
        {
            CharacterState taker = null;
            float best = 0;
            foreach (var kv in EffectiveWill())
            {
                var c = sim.GetCharacter(kv.Key);
                if (c == null || !c.alive || c.AgeYears(sim.Today) < AdultAge || kv.Value <= best) continue;
                best = kv.Value; taker = c;
            }
            foreach (var b in sim.state.businesses)
            {
                if (b.ownerId != P.id) continue;
                b.manualHiring = false;
                if (taker != null)
                {
                    b.ownerId = taker.id;
                    sim.npcs.Remember(taker, "me deixou " + b.name, 8f);
                    sim.Log(LogKind.Life, taker.firstName + " herdou " + b.name + ".", true);
                    continue;
                }
                double price = sim.business.SalePrice(b);
                sim.economy.Transfer(Eco.worldAccountId, P.accountId, price, "Venda: " + b.name);
                b.ownerId = "corp";
                b.wageFactor = 1f; b.marketing = 0; b.payoutShare = 0.7f;
                sim.career.StopOwning(b);
                sim.Log(LogKind.Life, b.name + " foi vendida por " + GameCalendar.Money(price) + ", e o dinheiro entrou na herança.", true);
            }
        }

        // ------------------------------------------------------------------ pages

        public void AddTo(UiPage page)
        {
            if (sim.PlayerAge < AdultAge) return;
            page.Header("Crédito");
            page.Row("Score de crédito", Math.Round(C.score) + " — " + ScoreName(C.score), C.defaulted ? "Nome na lista de maus pagadores" : "Sobe quando você paga em dia");
            if (C.loans.Count > 0) page.Row("Dívidas", GameCalendar.Money(DebtTotal()), "Parcelas de " + GameCalendar.Money(InstallmentsTotal()) + " por semana de acerto");
            page.Button("Empréstimos e financiamentos", "Limite sem garantia: " + GameCalendar.Money(PersonalLimit()), CreditPage);
            page.Button("Testamento", C.will.Count == 0 ? "Sem testamento, a lei divide" : "Escrito", WillPage);
        }

        public UiPage CreditPage()
        {
            var page = new UiPage { title = "Crédito", subtitle = "Score " + Math.Round(C.score) + " — " + ScoreName(C.score) };
            page.Text("O score sobe com parcelas e contas pagas em dia, emprego estável e dinheiro guardado. Cai com atrasos. Quanto maior, maior o limite e menores os juros.");
            page.Row("Renda semanal considerada", GameCalendar.Money(WeeklyIncome()));
            page.Row("Juros do empréstimo pessoal", EconomySystem.Pct(PersonalRate()) + " por parcela");
            page.Row("Juros do financiamento de imóvel", EconomySystem.Pct(MortgageRate()) + " por parcela", MinDownPayment() >= 1f ? "Indisponível para o seu score" : "Entrada mínima de " + Math.Round(MinDownPayment() * 100) + "%");
            page.Header("Suas dívidas");
            if (C.loans.Count == 0) page.Text("Nenhuma dívida.");
            foreach (var l in C.loans)
            {
                var loan = l;
                page.Row(loan.label, GameCalendar.Money(loan.balance), loan.left + " parcelas de " + GameCalendar.Money(loan.installment) + (loan.missed > 0 ? " · " + loan.missed + " em atraso" : ""));
                page.Button("Quitar " + loan.label, "Paga " + GameCalendar.Money(loan.balance) + " agora e encerra a dívida", () => { sim.Notify(PayOff(loan).message); return CreditPage(); }, sim.PlayerMoney >= loan.balance);
            }
            page.Header("Pedir empréstimo");
            double limit = PersonalLimit();
            if (limit < 1) { CanBorrow(1, LoanTerms[0], out string why); page.Text(why != "" ? why + "." : "Sem limite disponível no momento."); }
            else
                foreach (float share in LoanShares)
                    foreach (int n in LoanTerms)
                    {
                        double amount = Math.Floor(limit * share);
                        int seasons = n;
                        if (amount < 1) continue;
                        bool can = CanBorrow(amount, seasons, out string reason);
                        page.Button(GameCalendar.Money(amount) + " em " + seasons + " parcelas", can ? "Parcela de " + GameCalendar.Money(Installment(amount, PersonalRate(), seasons)) : reason,
                            () => { sim.Notify(Borrow(amount, seasons).message); return CreditPage(); }, can);
                    }
            return page;
        }

        /// <summary>Rows for the homes app: what the player owns, then the page of a home on the market.</summary>
        public void AddOwnedTo(UiPage page)
        {
            if (C.properties.Count == 0) return;
            page.Header("Seus imóveis");
            foreach (var p in C.properties)
            {
                var pr = p;
                if (!sim.content.places.TryGetValue(pr.placeId, out var place)) continue;
                string state = LivesIn(pr) ? "Você mora aqui" : pr.let ? (pr.occupied ? "Alugado" : "Anunciado, sem inquilino") : "Vazio";
                page.Button(place.name + " — " + GameCalendar.MoneyShort(Value(place)), state + " · toque para administrar", () => PropertyPage(place));
            }
        }

        public UiPage PropertyPage(PlaceDef place)
        {
            var page = new UiPage { title = place.name };
            var pr = Owned(place.id);
            float trend = MarketTrend(place.district);
            page.Row("Valor de mercado", GameCalendar.Money(Value(place)), "Bairro " + TrendName(trend) + " (" + (trend >= 0 ? "+" : "") + EconomySystem.Pct(trend) + " na estação)");
            page.Row("Aluguel equivalente", GameCalendar.Money(sim.economy.Price(place.rent)) + " por semana");
            page.Stat("Conforto", place.comfort);
            if (pr != null)
            {
                var loan = MortgageOf(place.id);
                page.Row("Comprado por", GameCalendar.Money(pr.price));
                page.Row("Custos por semana de acerto", GameCalendar.Money(Upkeep(pr)), "Condomínio e imposto");
                if (loan != null) page.Row("Financiamento", GameCalendar.Money(loan.balance), loan.left + " parcelas de " + GameCalendar.Money(loan.installment));
                if (LivesIn(pr)) page.Text("Você mora aqui e não paga aluguel.");
                else
                {
                    page.Button("Mudar para cá", "Sem caução nem aluguel", () => { sim.Notify(MoveIn(pr).message); return PropertyPage(place); });
                    page.Button(pr.let ? "Tirar do aluguel" : "Pôr para alugar",
                        pr.let ? (pr.occupied ? "Rendeu " + GameCalendar.Money(pr.lastIncome) + " líquidos na última estação" : "Ainda sem inquilino") : "Rende o aluguel, menos " + Math.Round(LettingFee * 100) + "% da administradora",
                        () => { sim.Notify(SetLet(pr, !pr.let).message); return PropertyPage(place); });
                    page.Button("Vender", "Fica com cerca de " + GameCalendar.Money(SaleProceeds(pr)) + " depois de taxas" + (loan != null ? " e do financiamento" : ""),
                        () => { sim.Notify(Sell(pr).message); return null; });
                }
                return page;
            }
            page.Header("Comprar");
            bool cash = CanBuy(place, 1f, 0, out string cashReason);
            double tax = Math.Round(Value(place) * ClosingTax);
            page.Button("Comprar à vista", cash ? GameCalendar.Money(Value(place) + tax) + " com impostos" : cashReason, () => { sim.Notify(Buy(place).message); return PropertyPage(place); }, cash);
            float min = MinDownPayment();
            if (min >= 1f) { CanBuy(place, 0.2f, MortgageTerms[0], out string why); page.Text("Financiamento: " + why + "."); }
            else
                foreach (float d in new[] { min, 0.3f, 0.5f })
                {
                    if (d < min - 0.001f || (d != min && Math.Abs(d - min) < 0.001f)) continue;
                    foreach (int n in MortgageTerms)
                    {
                        float down = d;
                        int seasons = n;
                        bool can = CanBuy(place, down, seasons, out string reason);
                        double part = Installment(Value(place) * (1 - down), MortgageRate(), seasons);
                        page.Button("Entrada de " + Math.Round(down * 100) + "% e " + seasons + " parcelas",
                            can ? GameCalendar.Money(Math.Round(Value(place) * down) + tax) + " agora, depois " + GameCalendar.Money(part) + " por semana de acerto" : reason,
                            () => { sim.Notify(Buy(place, down, seasons).message); return PropertyPage(place); }, can);
                    }
                }
            return page;
        }

        public UiPage WillPage()
        {
            var page = new UiPage { title = "Testamento" };
            page.Text("Quem recebe o que você deixar. Sem testamento, a lei divide entre cônjuge e filhos; na falta deles, pais e irmãos. Quem ficar de fora vai se lembrar.");
            var now = EffectiveWill();
            page.Header(C.will.Count > 0 ? "Como está escrito" : "Como a lei dividiria");
            if (now.Count == 0) page.Text("Ninguém: o que você deixar vai para o poder público.");
            foreach (var kv in now)
            {
                var c = kv.Key == Charity ? null : sim.GetCharacter(kv.Key);
                page.Row(kv.Key == Charity ? "Caridade" : c != null ? c.FullName : "?", Math.Round(kv.Value * 100) + "%");
            }
            page.Header("Mudar");
            var names = new List<KeyValuePair<string, string>>();
            foreach (var c in Heirs()) names.Add(new KeyValuePair<string, string>(c.id, c.FullName));
            names.Add(new KeyValuePair<string, string>(Charity, "Caridade"));
            foreach (var kv in names)
            {
                string id = kv.Key;
                float has = C.will.TryGetValue(id, out float s) ? s : 0;
                page.Button(kv.Value + ": " + (has <= 0 ? "fora" : has + (has == 1 ? " parte" : " partes")), "Toque para mudar (fora, 1, 2 ou 3 partes)",
                    () => { SetShare(id, has >= 3 ? 0 : has + 1); return WillPage(); });
            }
            if (C.will.Count > 0) page.Button("Rasgar o testamento", "Volta a valer a divisão da lei", () => { C.will.Clear(); return WillPage(); });
            return page;
        }
    }
}
