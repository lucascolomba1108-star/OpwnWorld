using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The stock market and the exchange desk. A share is worth what its company would be worth given prices, the size of
    /// the economy, the cost of money, the currency and the news about its sector; every day the price walks part of the
    /// way there, with noise of its own. The player buys and sells with the rest of the world: money leaves and comes
    /// back through the world's account, taxes go to the treasury, and nothing is made out of nothing.
    /// </summary>
    public partial class MacroSystem
    {
        public const int HistoryDays = 28;
        public const string CurrencyPrefix = "fx:";

        public CompanyDef Company(string id) { foreach (var c in M.companies) if (c.id == id) return c; return null; }
        public StockState Stock(string id) { Ensure(); foreach (var s in S.stocks) if (s.id == id) return s; return null; }

        void FoundMarket()
        {
            foreach (var c in M.companies)
            {
                double price = MathUtil.Round2(c.price * Eco.priceIndex);
                var s = new StockState { id = c.id, price = price, prevClose = price };
                s.history.Add((float)price);
                S.stocks.Add(s);
            }
            S.index = S.indexPrev = M.indexBase;
            S.indexHistory.Add((float)S.index);
        }

        /// <summary>What a share would be worth if the market had digested everything already.</summary>
        public double FairPrice(CompanyDef c)
        {
            Ensure();
            double value = c.price * Eco.priceIndex * Math.Pow(S.realGrowth, c.growth);
            value *= Math.Exp(c.growth * (Eco.growth - 0.02f) * 6f);
            value *= Math.Exp(c.rate * (RealRate - M.neutralReal) * 8f);
            value *= Math.Exp(c.rate * WorldRateGap * 5f);   // and the cost of money in the rest of the world: it prices shares everywhere
            value *= Math.Exp(c.fx * Competitiveness * 0.8f);
            value *= Math.Exp(Level("sector:" + c.sector) + Level("sentiment"));
            return value;
        }

        void MarketDay(long day)
        {
            if (S.stocks.Count == 0) return;
            float common = (Rng.Hash01(day, 9501) + Rng.Hash01(day, 9502) - 1f) * 0.008f;
            double sum = 0;
            foreach (var s in S.stocks)
            {
                var c = Company(s.id);
                if (c == null) continue;
                long salt = Rng.StableHash("stock:" + s.id);
                float noise = (Rng.Hash01(day, salt) + Rng.Hash01(day, salt + 101) - 1f) * c.vol * 2.4f + common * c.growth;
                s.prevClose = s.price;
                s.price = Math.Max(0.5, MathUtil.Round2(s.price * Math.Exp(0.12 * Math.Log(FairPrice(c) / s.price) + noise)));
                s.history.Add((float)s.price);
                while (s.history.Count > HistoryDays) s.history.RemoveAt(0);
                sum += s.price / (c.price * S.homeBase);
            }
            S.indexPrev = S.index;
            S.index = Math.Round(M.indexBase * sum / S.stocks.Count, 1);
            S.indexHistory.Add((float)S.index);
            while (S.indexHistory.Count > HistoryDays) S.indexHistory.RemoveAt(0);

            // A day the whole market remembers is news by itself.
            double move = S.indexPrev > 0 ? S.index / S.indexPrev - 1.0 : 0;
            if (Math.Abs(move) >= 0.03)
            {
                string pct = EconomySystem.Pct((float)Math.Abs(move));
                if (move < 0) sim.phone.AddNews("Bolsa despenca " + pct + " num só dia", "O " + M.indexName + " fechou em " + S.index.ToString("0") + " pontos. Quem tem ações acordou mais pobre.", "economia");
                else sim.phone.AddNews("Bolsa dispara " + pct + " num só dia", "O " + M.indexName + " fechou em " + S.index.ToString("0") + " pontos, com compras em quase todos os setores.", "economia");
            }
        }

        /// <summary>How dear the market is against what prices and the size of the economy would justify (1: about right).</summary>
        public float IndexLevel
        {
            get
            {
                Ensure();
                double fair = M.indexBase * (Eco.priceIndex / S.homeBase) * S.realGrowth;
                return fair > 0 ? (float)(S.index / fair) : 1f;
            }
        }

        /// <summary>The change of the index over the last days.</summary>
        public float IndexMove(int days)
        {
            Ensure();
            int n = S.indexHistory.Count;
            if (n < 2) return 0f;
            float then = S.indexHistory[Math.Max(0, n - 1 - days)];
            return then > 0 ? S.indexHistory[n - 1] / then - 1f : 0f;
        }

        public float Move(StockState s, int days)
        {
            int n = s.history.Count;
            if (n < 2) return 0f;
            float then = s.history[Math.Max(0, n - 1 - days)];
            return then > 0 ? (float)(s.price / then - 1.0) : 0f;
        }

        // ------------------------------------------------------------------ the player's holdings

        public HoldingState Holding(string id) { Ensure(); foreach (var h in S.holdings) if (h.id == id) return h; return null; }
        public double Units(string id) => Holding(id)?.units ?? 0;

        public static bool IsCurrency(string id) => id != null && id.StartsWith(CurrencyPrefix);

        /// <summary>Today's price of a share, or of one unit of a foreign currency.</summary>
        public double Quote(string id)
        {
            if (IsCurrency(id)) return Fx(id.Substring(CurrencyPrefix.Length));
            return Stock(id)?.price ?? 0;
        }

        /// <summary>What the player pays for one unit, with the broker's fee or the desk's spread.</summary>
        public double AskPrice(string id) => Quote(id) * (IsCurrency(id) ? 1.0 + M.fxSpread / 2 : 1.0 + M.tradeFee);
        /// <summary>What the player receives for one unit, before the tax on the gain.</summary>
        public double BidPrice(string id) => Quote(id) * (IsCurrency(id) ? 1.0 - M.fxSpread / 2 : 1.0 - M.tradeFee);

        public double PortfolioValue
        {
            get
            {
                if (!Enabled) return 0;
                Ensure();
                double v = 0;
                foreach (var h in S.holdings) v += h.units * Quote(h.id);
                return MathUtil.Round2(v);
            }
        }

        public bool CanInvest(out string why)
        {
            why = "";
            if (!Enabled) { why = "Indisponível"; return false; }
            if (sim.PlayerAge < M.minInvestAge) { why = "A partir dos " + M.minInvestAge + " anos"; return false; }
            if (sim.crime.Inside) { why = "Preso, você não opera"; return false; }
            return true;
        }

        string NameOf(string id)
        {
            if (IsCurrency(id)) { var c = Country(id.Substring(CurrencyPrefix.Length)); return c != null ? c.currencyPlural : id; }
            return Company(id)?.name ?? id;
        }

        /// <summary>Buys units (whole shares; a currency to two decimals). The money goes to the world.</summary>
        public ActionResult Buy(string id, double units)
        {
            if (!CanInvest(out string why)) return ActionResult.Fail(why);
            units = IsCurrency(id) ? Math.Floor(units * 100) / 100 : Math.Floor(units);
            double quote = Quote(id);
            if (units <= 0 || quote <= 0) return ActionResult.Fail("Nada a comprar");
            double total = MathUtil.Round2(units * AskPrice(id));
            if (sim.PlayerMoney < total) return ActionResult.Fail("Custa " + GameCalendar.Money(total));
            sim.economy.Transfer(sim.Player.accountId, Eco.worldAccountId, total, "Compra: " + NameOf(id));
            var h = Holding(id);
            if (h == null) { h = new HoldingState { id = id }; S.holdings.Add(h); }
            h.units += units;
            h.cost += total;
            return ActionResult.Ok("Comprado: " + Amount(id, units) + " por " + GameCalendar.Money(total) + ".");
        }

        /// <summary>Buys as much as a sum of money pays for.</summary>
        public ActionResult BuyFor(string id, double money)
        {
            double ask = AskPrice(id);
            if (ask <= 0) return ActionResult.Fail("Nada a comprar");
            return Buy(id, money / ask + 1e-9);
        }

        /// <summary>Sells units. The gain over what was paid is taxed; the tax goes to the treasury.</summary>
        public ActionResult Sell(string id, double units, bool force = false)
        {
            if (!force && !CanInvest(out string why)) return ActionResult.Fail(why);
            var h = Holding(id);
            if (h == null || h.units <= 0) return ActionResult.Fail("Você não tem isso");
            units = Math.Min(h.units, IsCurrency(id) ? Math.Floor(units * 100 + 1e-6) / 100 : Math.Floor(units + 1e-6));
            if (units <= 0) return ActionResult.Fail("Nada a vender");
            double proceeds = MathUtil.Round2(units * BidPrice(id));
            double paid = MathUtil.Round2(h.cost * units / h.units);
            double gain = proceeds - paid;
            double tax = gain > 0 ? MathUtil.Round2(gain * M.gainTax) : 0;
            sim.economy.Transfer(Eco.worldAccountId, sim.Player.accountId, proceeds - tax, "Venda: " + NameOf(id));
            if (tax > 0) sim.economy.Transfer(Eco.worldAccountId, Eco.treasuryAccountId, tax, "Imposto sobre ganho");
            h.units -= units;
            h.cost = MathUtil.Round2(h.cost - paid);
            if (h.units < 0.005) S.holdings.Remove(h);
            S.realized += gain - tax;
            S.taxesPaid += tax;
            string result = gain >= 0 ? "ganho de " + GameCalendar.Money(gain - tax) + (tax > 0 ? " (imposto de " + GameCalendar.Money(tax) + ")" : "") : "perda de " + GameCalendar.Money(-gain);
            return ActionResult.Ok("Vendido: " + Amount(id, units) + " por " + GameCalendar.Money(proceeds) + ", " + result + ".");
        }

        string Amount(string id, double units) =>
            IsCurrency(id) ? units.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " " + NameOf(id)
                           : units.ToString("0") + (units == 1 ? " ação de " : " ações de ") + NameOf(id);

        /// <summary>Everything is sold at today's prices (when the story ends: what was invested joins what is left behind).</summary>
        public void Liquidate()
        {
            if (!Enabled || !S.founded) return;
            for (int i = S.holdings.Count - 1; i >= 0; i--) Sell(S.holdings[i].id, S.holdings[i].units, true);
            S.holdings.Clear();
        }

        /// <summary>Once a season the companies pay their shareholders, with the tax taken at the source.</summary>
        void Dividends(long day)
        {
            if (sim.Player == null || !sim.Player.alive) return;
            double total = 0, taxes = 0;
            foreach (var h in S.holdings)
            {
                if (IsCurrency(h.id)) continue;
                var c = Company(h.id);
                var s = Stock(h.id);
                if (c == null || s == null || c.yield <= 0) continue;
                double gross = MathUtil.Round2(h.units * s.price * c.yield / GameCalendar.SeasonsPerYear);
                double tax = MathUtil.Round2(gross * M.dividendTax);
                total += gross - tax; taxes += tax;
            }
            if (total <= 0) return;
            sim.economy.Transfer(Eco.worldAccountId, sim.Player.accountId, total, "Dividendos");
            if (taxes > 0) sim.economy.Transfer(Eco.worldAccountId, Eco.treasuryAccountId, taxes, "Imposto sobre dividendos");
            S.dividends += total;
            S.taxesPaid += taxes;
            sim.economy.NoteEarned(total);
            sim.Log(LogKind.Money, "Suas ações pagaram " + GameCalendar.Money(total) + " em dividendos.");
        }

        /// <summary>A new life in the same family starts with no portfolio: what there was went into what was inherited.</summary>
        public static void OnNewPlayer(GameState st)
        {
            st.macro.holdings.Clear();
            st.macro.realized = 0; st.macro.dividends = 0; st.macro.taxesPaid = 0;
        }
    }
}
