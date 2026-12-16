using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Something sold in the street without a receipt (trade.json). The names are made up; only the numbers matter.</summary>
    public class TradeProductDef
    {
        public string id, name, desc = "";
        public float cost;                     // a unit bought from the gang, at price index 1
        public float price;                    // a unit sold in an average neighbourhood
        public int severity = 2;               // 1..4, weighs on the sentence
        public int minRank = -1;               // -1: anybody the gang has heard of; otherwise the rank it takes
        public float heat = 1;                 // police attention every five units draw
        public float demand = 1;               // how many people want it, against the cheapest
    }

    public class TradeFile
    {
        public int carryBase = 20, carryPerRank = 10;
        public float outsiderMarkup = 1.5f;    // what somebody who is not of the gang pays over the price
        public float gangCut = 0.2f;           // of every sale by a member
        public int turfDays = 7;               // how long the gang stays angry at an outsider who sold on its streets
        public List<string> spots = new List<string>();        // place types where there are buyers
        public List<string> nightSpots = new List<string>();   // of those, the ones that are better at night
        public Dictionary<string, float> wealth = new Dictionary<string, float>();   // what a neighbourhood pays, against the average
        public List<TradeProductDef> products = new List<TradeProductDef>();
    }

    /// <summary>
    /// The street trade: stock is bought from the gang, carried, and sold where there are buyers. Rich neighbourhoods pay
    /// more and are better policed; a corner that was just worked pays less for a while; whoever sells on the gang's own
    /// streets without being one of them answers for it. Buyers are households of the neighbourhood: their money moves to
    /// the seller's hidden money, and the gang takes its part from its own.
    /// </summary>
    public partial class CrimeSystem
    {
        public const int SellMinutes = 45;
        public const float SaturationPerUnit = 0.04f;
        const float SaturationDecay = 0.7f;            // what is left of it every morning

        TradeFile Tx => sim.content.trade;

        public TradeProductDef Product(string id) { foreach (var p in Tx.products) if (p.id == id) return p; return null; }

        public int Stock(string productId) => S.stock.TryGetValue(productId ?? "", out int n) ? n : 0;

        public int Carrying { get { int n = 0; foreach (var kv in S.stock) n += kv.Value; return n; } }

        public int CarryLimit => Tx.carryBase + (S.member ? S.rank * Tx.carryPerRank : 0);

        public float Saturation(string sector) => S.turf.TryGetValue(sector ?? "", out float v) ? v : 0f;

        float Wealth(string sector) => sector != null && Tx.wealth.TryGetValue(sector, out float w) ? w : 1f;

        public bool IsSpot(string placeId) => Tx.spots.Contains(TypeId(placeId));

        // ------------------------------------------------------------------------------------------ buying

        public double UnitCost(TradeProductDef p) => MathUtil.Round2(sim.economy.Price(p.cost) * (S.member ? 1f : Tx.outsiderMarkup));

        public bool CanBuyStock(TradeProductDef p, int units, out string why)
        {
            why = "";
            if (!Available) { why = "A partir dos " + Cfg.minAge + " anos"; return false; }
            if (Busy) { why = "Agora não"; return false; }
            if (Hostile) { why = "A facção não vende para você"; return false; }
            if (p.minRank >= 0 && (!S.member || S.rank < p.minRank)) { why = "Só para " + RankName(p.minRank).ToLowerInvariant() + " ou acima"; return false; }
            if (!S.member && S.rep < Cfg.joinRep) { why = "Ninguém aqui conhece você (nome na rua " + S.rep.ToString("0") + " de " + Cfg.joinRep.ToString("0") + ")"; return false; }
            if (Carrying + units > CarryLimit) { why = "Não dá para carregar mais que " + CarryLimit + " unidades"; return false; }
            if (Dirty + sim.PlayerMoney + 1e-6 < UnitCost(p) * units) { why = "Custa " + GameCalendar.Money(UnitCost(p) * units); return false; }
            return true;
        }

        /// <summary>Buys units from the gang, with the hidden money first.</summary>
        public ActionResult BuyStock(TradeProductDef p, int units)
        {
            if (!CanBuyStock(p, units, out string why)) return ActionResult.Fail(why);
            double cost = MathUtil.Round2(UnitCost(p) * units);
            if (!Pay(cost, Gang.id, "Mercadoria")) return ActionResult.Fail("Custa " + GameCalendar.Money(cost));
            S.stock[p.id] = Stock(p.id) + units;
            sim.time.Advance(10);
            return ActionResult.Ok(units + " de " + p.name + " por " + GameCalendar.Money(cost) + ". Agora é achar quem compre.");
        }

        // ------------------------------------------------------------------------------------------ selling

        bool GoodHour(string placeId) => IsNight && Tx.nightSpots.Contains(TypeId(placeId));

        /// <summary>What a unit fetches here and now: the neighbourhood's pocket, less what the corner already bought.</summary>
        public double UnitPrice(TradeProductDef p, string placeId)
        {
            string sector = SectorOfPlace(placeId);
            return MathUtil.Round2(sim.economy.Price(p.price) * Wealth(sector) * (1f - 0.5f * Saturation(sector)));
        }

        /// <summary>How many units find a buyer in one go: a known name and a good talker sell more, a worked corner less.</summary>
        public int Demand(TradeProductDef p, string placeId)
        {
            float d = (3f + P.attr.charisma / 20f + P.Skill("negociacao") / 15f + Math.Min(S.rep, 120f) / 40f) * p.demand
                    * (1f - Saturation(SectorOfPlace(placeId))) * (GoodHour(placeId) ? 1.4f : 1f);
            return Math.Max(0, (int)Math.Round(d));
        }

        /// <summary>Odds that a sale of this size here ends with the police on top of it.</summary>
        public float BustRisk(int units, string placeId)
        {
            float risk = Presence(SectorOfPlace(placeId)) * 0.22f + S.heat / 350f + units * 0.008f - P.Skill("furtividade") / 500f - (IsNight ? 0.03f : 0f);
            return MathUtil.Clamp(risk, 0.02f, 0.6f);
        }

        /// <summary>An outsider on the gang's own streets.</summary>
        public bool OnGangTurf(string placeId) => !S.member && SectorOfPlace(placeId) == Cfg.gangSector;

        public bool CanSell(TradeProductDef p, string placeId, out string why)
        {
            why = "";
            if (!Available) { why = "A partir dos " + Cfg.minAge + " anos"; return false; }
            if (Busy) { why = "Agora não"; return false; }
            if (Held) { why = "A polícia já está com você"; return false; }
            if (!IsSpot(placeId)) { why = "Aqui não há quem compre"; return false; }
            if (Stock(p.id) <= 0) { why = "Você não tem " + p.name; return false; }
            if (!sim.interactions.IsOpen(placeId)) { why = "Está fechado"; return false; }
            if (Demand(p, placeId) <= 0) { why = "Hoje ninguém aqui quer mais"; return false; }
            return true;
        }

        /// <summary>Works the corner for a while. Buyers are households of the neighbourhood, each paying for what it takes.</summary>
        public ActionResult SellStock(TradeProductDef p, string placeId)
        {
            if (!CanSell(p, placeId, out string why)) return ActionResult.Fail(why);
            string sector = SectorOfPlace(placeId);
            int want = Math.Min(Stock(p.id), Demand(p, placeId));
            double unit = UnitPrice(p, placeId);
            float risk = BustRisk(want, placeId);
            sim.time.Advance(SellMinutes);
            S.crimes++;
            S.lastCrimeDay = sim.Today;

            if (sim.Rng.Chance(risk))
            {
                // A patrol car pulls over: the rest is a getaway, with the stock as what is at stake.
                StartChase(35f + P.Skill("furtividade") / 4f, "Uma viatura encosta devagar. Você larga a conversa e sai andando rápido.");
                S.chase.caseId = "trafico"; S.chase.caseTitle = "Venda de mercadoria proibida"; S.chase.caseSeverity = p.severity;
                return ActionResult.Ok("A polícia apareceu.");
            }

            var buyers = Buyers(sector, unit);
            int sold = 0;
            double got = 0;
            for (int i = 0; i < want && buyers.Count > 0; i++)
            {
                int at = sim.Rng.Range(0, buyers.Count);
                double paid = sim.economy.TransferUpTo(buyers[at].accountId, Stash.id, unit, "Compra na rua");
                if (paid + 0.005 >= unit) { sold++; got += paid; }
                else if (paid > 0) sim.economy.Transfer(Stash.id, buyers[at].accountId, paid, "Compra na rua");   // not enough for one: the deal is off
                if (sim.GetAccount(buyers[at].accountId).balance < unit * 3) buyers.RemoveAt(at);
            }
            if (sold == 0) return ActionResult.Ok("Ninguém por aqui tinha dinheiro para isso hoje.");

            S.stock[p.id] = Stock(p.id) - sold;
            if (S.stock[p.id] <= 0) MathUtil.Drop(ref S.stock, p.id);
            S.turf[sector ?? ""] = MathUtil.Clamp01(Saturation(sector) + sold * SaturationPerUnit);
            string text = sold + " de " + p.name + " por " + GameCalendar.Money(got) + ".";
            if (S.member)
            {
                double cut = sim.economy.TransferUpTo(Stash.id, Gang.id, MathUtil.Round2(got * Tx.gangCut), "Parte da facção");
                AddRep(sold * 0.08f);
                if (cut > 0) text += " A facção ficou com " + GameCalendar.Money(cut) + ".";
            }
            else if (OnGangTurf(placeId))
            {
                S.hostileUntilDay = Math.Max(S.hostileUntilDay, sim.Today + Tx.turfDays);
                AddRep(-2f);
                text += " Você vendeu nas ruas da facção sem ser de lá: eles ficaram sabendo.";
            }
            else AddRep(sold * 0.04f);
            AddHeat(p.heat * sold / 5f);
            OpenCase("trafico", "Venda de mercadoria proibida", false, p.severity, (1.5f + sold * 0.35f) * (0.5f + Presence(sector)));
            P.AddSkill("negociacao", 0.4f + sold * 0.05f);
            P.needs.Add("stress", 3);
            sim.Log(LogKind.Life, "Venda na rua: " + text);
            return ActionResult.Ok(text);
        }

        /// <summary>Households of the neighbourhood that can pay for a unit without feeling it; anywhere nobody lives, the whole town's.</summary>
        List<HouseholdState> Buyers(string sector, double unit)
        {
            var near = new List<HouseholdState>();
            var all = new List<HouseholdState>();
            foreach (var h in sim.state.households)
            {
                if (h.id == P.householdId || string.IsNullOrEmpty(h.accountId)) continue;
                if ((sim.GetAccount(h.accountId)?.balance ?? 0) < unit * 3) continue;
                all.Add(h);
                if (SectorOfPlace(h.homePlaceId) == sector) near.Add(h);
            }
            return near.Count >= 3 ? near : all;
        }

        // ------------------------------------------------------------------------------------------ the clock

        /// <summary>Every morning the corners forget a little of what was sold on them.</summary>
        void TradeDay()
        {
            if (S.turf.Count == 0) return;
            var keys = new List<string>(S.turf.Keys);
            foreach (string k in keys)
            {
                float v = S.turf[k] * SaturationDecay;
                if (v < 0.02f) MathUtil.Drop(ref S.turf, k); else S.turf[k] = v;
            }
        }

        /// <summary>Caught with stock: it is taken, and it is a case of its own.</summary>
        void SeizeStock()
        {
            if (S.stock.Count == 0) return;
            int worst = 1;
            foreach (var kv in S.stock) { var p = Product(kv.Key); if (p != null) worst = Math.Max(worst, p.severity); }
            var k = OpenCase("trafico", "Venda de mercadoria proibida", false, worst, 0);
            k.evidence = Math.Max(k.evidence, 90f);
            S.stock = new Dictionary<string, int>();
        }

        // ------------------------------------------------------------------------------------------ screens

        void TradeOptions(string place, string type, List<InteractionOption> list)
        {
            if (Tx.products.Count == 0) return;
            if (type == "hideout" && (S.member || S.rep >= Cfg.joinRep))
                list.Add(new InteractionOption { id = "trade_buy", label = "Comprar mercadoria para vender", detail = "Na mochila: " + Carrying + " de " + CarryLimit, page = () => SupplyPage(place) });
            if (IsSpot(place) && Carrying > 0)
                list.Add(new InteractionOption { id = "trade_sell", label = "Vender na rua", detail = "Na mochila: " + Carrying + " · " + DemandLabel(Saturation(SectorOfPlace(place))), page = () => CornerPage(place) });
        }

        static string DemandLabel(float saturation) => saturation < 0.2f ? "procura alta" : saturation < 0.5f ? "procura média" : saturation < 0.8f ? "procura baixa" : "ninguém quer mais";

        public UiPage SupplyPage(string place)
        {
            var page = new UiPage { title = "Mercadoria", subtitle = Cfg.gangName };
            page.rebuild = () => Busy ? OperationPage() : SupplyPage(place);
            page.Text(S.member ? "Preço de quem é da casa. De cada venda sua, " + Pct(Tx.gangCut) + " voltam para a facção." : "Você não é da facção: paga mais caro, e não venda nas ruas deles.");
            page.Stat("Na mochila", Carrying / (float)Math.Max(1, CarryLimit), Carrying + " de " + CarryLimit);
            page.Row("Dinheiro guardado", GameCalendar.Money(Dirty), "Usado primeiro; o resto sai da conta");
            foreach (var product in Tx.products)
            {
                var p = product;
                page.Header(p.name);
                page.Row(p.desc, GameCalendar.Money(UnitCost(p)) + " a unidade", "Na rua: cerca de " + GameCalendar.Money(sim.economy.Price(p.price)) + " · pena de gravidade " + p.severity + " de 4 · você tem " + Stock(p.id));
                foreach (int n in new[] { 5, 20 })
                {
                    int units = n;
                    bool can = CanBuyStock(p, units, out string why);
                    page.Button("Comprar " + units, can ? GameCalendar.Money(UnitCost(p) * units) : why, () => { Feedback(BuyStock(p, units)); return null; }, can);
                }
            }
            return page;
        }

        public UiPage CornerPage(string place)
        {
            if (Busy) return OperationPage();
            string sector = SectorOfPlace(place);
            var page = new UiPage { title = "Venda na rua", subtitle = sim.content.PlaceName(place) };
            page.rebuild = () => Busy ? OperationPage() : CornerPage(place);
            page.Stat("Procura por aqui", 1f - Saturation(sector), DemandLabel(Saturation(sector)));
            page.Row("O bairro paga", Wealth(sector) >= 1.25f ? "bem" : Wealth(sector) >= 0.95f ? "o normal" : "pouco", "Bairro rico paga mais e tem mais polícia");
            page.Row("Polícia na região", PresenceLabel(Presence(sector)), GoodHour(place) ? "De madrugada, aqui, há mais compradores" : "");
            if (OnGangTurf(place)) page.Text("Estas ruas são da facção. Vender aqui sem ser de lá tem troco.");
            foreach (var product in Tx.products)
            {
                var p = product;
                if (Stock(p.id) <= 0) continue;
                bool can = CanSell(p, place, out string why);
                int units = Math.Min(Stock(p.id), Demand(p, place));
                page.Button("Vender " + p.name + " (" + Stock(p.id) + ")",
                    can ? "Até " + units + " por " + GameCalendar.Money(UnitPrice(p, place)) + " cada · 45 min · risco de polícia " + Pct(BustRisk(units, place)) : why,
                    () => { var r = SellStock(p, place); sim.Notify(r.message); return Busy ? OperationPage() : null; }, can);
            }
            if (Carrying == 0) page.Text("A mochila está vazia.");
            return page;
        }
    }
}
