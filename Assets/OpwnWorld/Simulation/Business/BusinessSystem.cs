using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Establishments as economic agents: revenue from customers, costs with staff and suppliers, taxes and profit.
    /// A business can be owned by a character (including the player), by the government or by anonymous shareholders.
    /// </summary>
    public partial class BusinessSystem
    {
        readonly Simulation sim;
        public BusinessSystem(Simulation sim) { this.sim = sim; }

        EconomyState Eco => sim.state.economy;

        public BusinessState Create(PlaceDef place, PlaceTypeDef type)
        {
            var b = new BusinessState { id = "biz_" + place.id, placeId = place.id, name = place.name, ownerId = type.publicFunded ? "gov" : "corp" };
            sim.Register(b);
            // Opening cash is capital injected by the owners (treasury for public institutions, the world for private ones).
            var acc = sim.economy.CreateAccount("business", b.id, place.name, 0);
            b.accountId = acc.id;
            sim.economy.Transfer(type.publicFunded ? Eco.treasuryAccountId : Eco.worldAccountId, acc.id, type.startCash, "Capital inicial");
            return b;
        }

        public double WageBill(BusinessState b)
        {
            double total = 0;
            foreach (var id in b.employeeIds)
            {
                var c = sim.GetCharacter(id);
                if (c?.job != null) total += sim.career.WeeklyGross(c);
            }
            return total;
        }

        /// <summary>Share of what experience adds to the wage bill that comes back as more business.</summary>
        public const double SeniorityReturn = 0.95;

        /// <summary>
        /// Experienced people bring business: what the team earns above entry pay comes back, almost whole, as sales
        /// (after suppliers). Without it a small shop could never afford the careers of its own staff: it would
        /// promote them, run dry and dismiss them.
        /// </summary>
        public double SeniorityRevenue(BusinessState b, PlaceTypeDef type)
        {
            if (type == null || type.publicFunded) return 0;
            double above = 0;
            foreach (var id in b.employeeIds)
            {
                var c = sim.GetCharacter(id);
                if (c?.job != null) above += sim.career.PayAboveEntry(c);
            }
            return above * SeniorityReturn / Math.Max(0.2, 1.0 - type.supplyRatio);
        }

        /// <summary>Customers from the rest of the city (the world account) and public funding.</summary>
        public void CollectRevenue(long day)
        {
            var rivalGains = RivalGains();
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null) continue;
                if (type.publicFunded)
                {
                    double budget = Math.Round(WageBill(b) * 1.12 + sim.economy.Price(type.externalRevenue) * sim.politics.SpendingFactor);
                    sim.economy.Transfer(Eco.treasuryAccountId, b.accountId, budget, "Orçamento público");
                    b.weekRevenue += budget;
                    continue;
                }
                // Outside customers spend out of their income, so sales follow nominal wages rather than prices alone.
                double rev = type.externalRevenue * Eco.wageIndex * (1.0 + Eco.growth * 2.0) * b.quality * sim.Rng.Range(0.94f, 1.06f);
                if (Managed(b)) rev *= DemandFactor(b) * CompetitionFactor(b);   // the owner's team, publicity and renovations, and whoever is fighting for the same customers
                else if (rivalGains != null && rivalGains.TryGetValue(b.id, out float gain)) rev *= 1.0 + gain;
                rev *= sim.macro.DemandFactor(type.id);   // buyers abroad, the exchange rate and the news about the sector
                rev += SeniorityRevenue(b, type); // All customers face the same prices, including those drawn by experienced staff.
                rev *= PriceRevenueFactor(b, type);       // the owner's price list (1 for everybody else)
                rev = Math.Round(rev);
                if (SetsPrices(b, type)) b.weekPricedRevenue += rev;   // already at the owner's prices; what the town buys over the week is priced in Settle
                sim.economy.Transfer(Eco.worldAccountId, b.accountId, rev, "Vendas");
                b.weekRevenue += rev;
                SellProducts(b, day);
            }
        }

        /// <summary>After payroll: suppliers, taxes, profit distribution and week rollover (once per season).</summary>
        public void Settle(long day)
        {
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null) continue;
                var acc = sim.GetAccount(b.accountId);
                PriceTownSales(b, type);   // what the households bought at the counter, at the owner's prices
                double supplies = type.publicFunded ? 0 : Math.Round(SuppliedRevenue(b, type) * type.supplyRatio * sim.macro.SupplyFactor(type.id));   // products pay for their own materials
                supplies = sim.economy.TransferUpTo(b.accountId, Eco.worldAccountId, supplies, "Fornecedores");
                b.weekCosts += supplies;
                PayMarketing(b);
                double profit = b.weekRevenue - b.weekCosts;
                if (!type.publicFunded && profit > 0)
                {
                    double tax = sim.economy.TransferUpTo(b.accountId, Eco.treasuryAccountId, profit * sim.content.economy.businessTaxRate * sim.politics.BusinessTaxFactor, "Impostos");
                    profit -= tax;
                    b.weekCosts += tax;
                }
                var owner = sim.GetCharacter(b.ownerId);
                if (owner != null && owner.alive && profit > 0)
                {
                    double payout = sim.economy.TransferUpTo(b.accountId, owner.accountId, profit * b.payoutShare, "Lucro: " + b.name);
                    if (owner == sim.Player && payout > 0)
                        sim.Log(LogKind.Money, b.name + " distribuiu " + GameCalendar.Money(payout) + " de lucro para você.");
                }
                else
                {
                    // Retained earnings above a working-capital cushion leave as dividends (or return to the treasury).
                    double cushion = type.startCash + b.weekCosts * 2;
                    if (acc.balance > cushion)
                        sim.economy.Transfer(b.accountId, type.publicFunded ? Eco.treasuryAccountId : Eco.worldAccountId, acc.balance - cushion, "Dividendos");
                }
                b.lastRevenue = b.weekRevenue;
                b.lastCosts = b.weekCosts;
                b.lastProfit = profit;
                b.trailingProfit = b.trailingProfit == 0 ? profit : b.trailingProfit * 0.8 + profit * 0.2;
                b.lastProductRevenue = b.weekProductRevenue;
                b.weekProductRevenue = 0;
                b.weekRevenue = 0;
                b.weekCosts = 0;
                if (Managed(b)) TeamWeek(b);
                else b.quality = MathUtil.Lerp(b.quality, 1f, 0.05f);
            }
        }

        /// <summary>Weeks of smoothed profit a buyer pays for (a stock: a twelfth of the former forty months of monthly profit).</summary>
        public const double ValuationWeeks = 40.0 / GameCalendar.MonthsPerSeason;

        public double Valuation(BusinessState b)
        {
            var type = sim.content.TypeOf(b.placeId);
            double baseValue = type != null ? type.startCash * 2.0 * Eco.priceIndex : 0;
            var acc = sim.GetAccount(b.accountId);
            // About forty months of profit, as before; in the short year that is forty-thirds weeks of the weekly profit.
            return Math.Round(Math.Max(baseValue, b.trailingProfit * ValuationWeeks) + Math.Max(0, acc != null ? acc.balance : 0));
        }

        public bool CanBuy(BusinessState b, out string reason)
        {
            reason = "";
            var type = sim.content.TypeOf(b.placeId);
            if (type == null || !type.canBuy) { reason = "Não está à venda"; return false; }
            if (b.ownerId == sim.Player.id) { reason = "Você já é o dono"; return false; }
            if (sim.PlayerAge < 18) { reason = "Apenas maiores de 18 anos"; return false; }
            double price = Valuation(b);
            if (sim.PlayerMoney < price) { reason = "Precisa de " + GameCalendar.MoneyShort(price); return false; }
            return true;
        }

        public bool Buy(BusinessState b)
        {
            if (!CanBuy(b, out _)) return false;
            double price = Valuation(b);
            var previous = sim.GetCharacter(b.ownerId);
            string to = previous != null ? previous.accountId : Eco.worldAccountId;
            if (!sim.economy.Transfer(sim.Player.accountId, to, price, "Compra: " + b.name)) return false;
            b.ownerId = sim.Player.id;
            sim.Log(LogKind.Career, "Você comprou " + b.name + " por " + GameCalendar.Money(price) + " e agora é o proprietário.", true);
            sim.Player.attr.Add("reputation", 6);
            sim.career.BecomeOwner(b);
            return true;
        }

        public List<BusinessState> OwnedBy(string characterId)
        {
            var list = new List<BusinessState>();
            foreach (var b in sim.state.businesses) if (b.ownerId == characterId) list.Add(b);
            return list;
        }
    }
}
