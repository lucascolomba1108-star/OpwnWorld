using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>The screens of the phone: the state of the economy and of the world, and the broker (shares and currencies).</summary>
    public partial class MacroSystem
    {
        static string Signed(float v) => (v >= 0 ? "+" : "-") + EconomySystem.Pct(Math.Abs(v));

        static string Num(double v, string format = "0.00") => v.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');

        string CurrencyLabel(double fx) => fx >= 0.1 ? GameCalendar.Money(fx) : "$ " + Num(fx, "0.000");

        // ------------------------------------------------------------------ economy and the world

        /// <summary>Indicators, families of prices, the central bank, and the other countries.</summary>
        public UiPage Page()
        {
            var page = new UiPage { title = "Economia", subtitle = EconomySystem.PhaseName(Eco.phase) };
            page.rebuild = Page;
            if (!Enabled) { page.Text("Sem dados."); return page; }
            Ensure();

            page.Header("Indicadores");
            page.Row("Inflação (12 meses)", EconomySystem.Pct(YearInflation), "Ritmo atual: " + EconomySystem.Pct(Eco.inflation) + " ao ano · meta do Banco Central: " + EconomySystem.Pct(M.goal));
            page.Row("Juros", EconomySystem.Pct(Eco.interestRate), (S.lastDecision != "" ? S.lastDecision + " · " : "") + "próxima reunião em " + GameCalendar.FormatDay(S.nextMeetingDay));
            page.Row("Juro real", EconomySystem.Pct(RealRate), RealRate > M.neutralReal + 0.01f ? "Alto: segura preços e esfria a economia" : RealRate < M.neutralReal - 0.01f ? "Baixo: aquece a economia e os preços" : "Neutro");
            page.Row("Crescimento", EconomySystem.Pct(Eco.growth), "Desemprego em " + EconomySystem.Pct(Eco.unemployment));
            float fxMove = (float)(S.fxIndex / Math.Max(0.01, S.fxSeasonAgo) - 1.0);
            page.Row("Câmbio", Competitiveness > 0.05f ? "moeda fraca" : Competitiveness < -0.05f ? "moeda forte" : "moeda no lugar",
                "Moedas de fora " + Signed(fxMove) + " na temporada · moeda fraca encarece importados e ajuda quem exporta");
            page.Row(M.indexName, Num(S.index, "0"), "Hoje " + Signed(IndexMove(1)) + " · em 7 dias " + Signed(IndexMove(7)));

            page.Header("Preços que andam por conta própria");
            foreach (var g in M.groups)
            {
                float v = Group(g.id) - 1f;
                page.Stat(g.name, MathUtil.Clamp01(0.5f + v), Math.Abs(v) < 0.02f ? "junto com o resto" : v > 0 ? Signed(v) + " acima do índice geral" : Signed(v) + " abaixo do índice geral");
            }

            page.Header("O mundo");
            page.Text("Países com que o país negocia. Ainda não dá para viajar para eles, mas o que acontece lá chega aqui pelo câmbio, pelos preços e pelas exportações.");
            foreach (var def in M.countries)
            {
                var c = CountryNow(def.id);
                if (c == null) continue;
                var country = def;
                page.Button(def.name + " · 1 " + def.currency + " = " + CurrencyLabel(c.fx),
                    "Cresce " + EconomySystem.Pct(c.growth) + " · inflação " + EconomySystem.Pct(c.inflation) + " · juros " + EconomySystem.Pct(c.rate),
                    () => CountryPage(country));
            }
            return page;
        }

        UiPage CountryPage(CountryDef def)
        {
            var c = CountryNow(def.id);
            var page = new UiPage { title = def.name, subtitle = "Moeda: " + def.currency + " (" + def.code + ")" };
            page.rebuild = () => CountryPage(def);
            page.Text(def.profile);
            page.Row("Câmbio", "1 " + def.currency + " = " + CurrencyLabel(c.fx), "No começo valia " + CurrencyLabel(def.fx * (Eco.priceIndex / S.homeBase) / c.cpi) + " em preços de hoje");
            page.Row("Crescimento", EconomySystem.Pct(c.growth), "O normal de lá: " + EconomySystem.Pct(def.growth));
            page.Row("Inflação", EconomySystem.Pct(c.inflation), "O normal de lá: " + EconomySystem.Pct(def.inflation));
            page.Row("Juros", EconomySystem.Pct(c.rate));
            page.Row("Parte do comércio", EconomySystem.Pct(def.weight));
            var sells = new List<string>();
            foreach (string x in def.exports) sells.Add(ExportName(x));
            page.Row("O que vende", string.Join(", ", sells.ToArray()));
            page.Button("Voltar", "", Page);
            return page;
        }

        string ExportName(string id)
        {
            foreach (var c in M.commodities) if (c.id == id) return c.name.ToLowerInvariant();
            foreach (var g in M.groups) if (g.id == id) return g.name.ToLowerInvariant();
            foreach (var s in M.sectors) if (s.id == id) return s.name.ToLowerInvariant();
            return id;
        }

        // ------------------------------------------------------------------ the broker

        /// <summary>The investments app: what the player holds, the index, every company and every currency.</summary>
        public UiPage InvestPage()
        {
            var page = new UiPage { title = "Investimentos", subtitle = M.indexName + ": " + Num(State.index, "0") + " pontos" };
            page.rebuild = InvestPage;
            if (!CanInvest(out string why)) { page.Text(why + "."); return page; }

            page.Header("Sua carteira");
            double value = PortfolioValue;
            page.Row("Valor de hoje", GameCalendar.Money(value), "Na conta: " + GameCalendar.Money(sim.PlayerMoney));
            if (S.realized != 0 || S.dividends > 0)
                page.Row("Resultado já realizado", GameCalendar.Money(S.realized), "Dividendos recebidos: " + GameCalendar.Money(S.dividends) + " · impostos pagos: " + GameCalendar.Money(S.taxesPaid));
            foreach (var h in S.holdings)
            {
                double now = h.units * Quote(h.id);
                float change = h.cost > 0 ? (float)(now / h.cost - 1.0) : 0f;
                page.Row(NameOf(h.id), GameCalendar.Money(now), Num(h.units, IsCurrency(h.id) ? "0.00" : "0") + " · custo " + GameCalendar.Money(h.cost) + " · " + Signed(change));
            }
            if (S.holdings.Count == 0) page.Text("Você ainda não tem nada investido.");

            page.Header("Bolsa");
            page.Row(M.indexName, Num(S.index, "0"), "Hoje " + Signed(IndexMove(1)) + " · 7 dias " + Signed(IndexMove(7)) + " · 28 dias " + Signed(IndexMove(HistoryDays)));
            foreach (var def in M.companies)
            {
                var s = Stock(def.id);
                if (s == null) continue;
                var company = def;
                double held = Units(def.id);
                page.Button(def.name + " (" + def.id + ") · " + GameCalendar.Money(s.price),
                    SectorName(def.sector) + " · hoje " + Signed(Move(s, 1)) + " · 7 dias " + Signed(Move(s, 7)) + (held > 0 ? " · você tem " + Num(held, "0") : ""),
                    () => CompanyPage(company));
            }

            page.Header("Câmbio");
            page.Text("Comprar moeda de fora protege de uma moeda que perde valor aqui, e perde quando ela se recupera.");
            foreach (var def in M.countries)
            {
                var c = CountryNow(def.id);
                var country = def;
                double held = Units(CurrencyPrefix + def.id);
                page.Button(def.name + ": " + def.currency + " (" + def.code + ") · " + CurrencyLabel(c.fx),
                    "Juros de lá: " + EconomySystem.Pct(c.rate) + (held > 0 ? " · você tem " + Num(held) : ""), () => CurrencyPage(country));
            }
            return page;
        }

        UiPage CompanyPage(CompanyDef def)
        {
            var s = Stock(def.id);
            var page = new UiPage { title = def.name, subtitle = def.id + " · " + SectorName(def.sector) };
            page.rebuild = () => CompanyPage(def);
            page.Text(def.desc);
            float low = float.MaxValue, high = 0;
            foreach (float v in s.history) { low = Math.Min(low, v); high = Math.Max(high, v); }
            page.Row("Preço", GameCalendar.Money(s.price), "Hoje " + Signed(Move(s, 1)) + " · 7 dias " + Signed(Move(s, 7)) + " · 28 dias " + Signed(Move(s, HistoryDays)));
            page.Stat("Entre a mínima e a máxima de 28 dias", high > low ? (float)((s.price - low) / (high - low)) : 0.5f, GameCalendar.Money(low) + " a " + GameCalendar.Money(high));
            page.Row("Dividendos", def.yield > 0 ? EconomySystem.Pct(def.yield) + " ao ano" : "não paga", def.yield > 0 ? "Pagos a cada temporada, com " + EconomySystem.Pct(M.dividendTax) + " de imposto" : "Reinveste tudo no negócio");
            page.Row("O que mexe com ela", Drivers(def));
            var h = Holding(def.id);
            if (h != null) page.Row("Você tem", Num(h.units, "0") + " ações", "Valem " + GameCalendar.Money(h.units * s.price) + " · custaram " + GameCalendar.Money(h.cost));

            page.Header("Comprar");
            foreach (int n in new[] { 1, 10, 100 })
            {
                int units = n;
                double cost = MathUtil.Round2(units * AskPrice(def.id));
                page.Button("Comprar " + units, GameCalendar.Money(cost) + " (com a taxa da corretora)", () => { sim.Notify(Buy(def.id, units).message); return null; }, sim.PlayerMoney >= cost);
            }
            if (h != null)
            {
                page.Header("Vender");
                foreach (double part in new[] { 0.25, 0.5, 1.0 })
                {
                    double units = Math.Max(1, Math.Floor(h.units * part));
                    if (part < 1 && units >= h.units) continue;
                    page.Button(part >= 1 ? "Vender tudo (" + Num(units, "0") + ")" : "Vender " + Num(units, "0"), GameCalendar.Money(units * BidPrice(def.id)) + " · ganho paga " + EconomySystem.Pct(M.gainTax) + " de imposto",
                        () => { sim.Notify(Sell(def.id, units).message); return Holding(def.id) == null ? CompanyPage(def) : null; });
                }
            }
            page.Button("Voltar", "", InvestPage);
            return page;
        }

        string Drivers(CompanyDef c)
        {
            var parts = new List<string>();
            parts.Add(c.growth >= 1.2f ? "sobe e cai forte com a economia" : c.growth <= 0.5f ? "pouco sensível à economia" : "acompanha a economia");
            if (c.rate <= -0.9f) parts.Add("sofre muito com juros altos"); else if (c.rate < -0.3f) parts.Add("sofre com juros altos"); else if (c.rate > 0.1f) parts.Add("ganha com juros altos");
            if (c.fx >= 0.4f) parts.Add("ganha com moeda fraca"); else if (c.fx <= -0.4f) parts.Add("perde com moeda fraca");
            return string.Join("; ", parts.ToArray());
        }

        UiPage CurrencyPage(CountryDef def)
        {
            string id = CurrencyPrefix + def.id;
            var c = CountryNow(def.id);
            var page = new UiPage { title = def.currency + " (" + def.code + ")", subtitle = def.name };
            page.rebuild = () => CurrencyPage(def);
            page.Row("Cotação", "1 " + def.currency + " = " + CurrencyLabel(c.fx), "Compra a " + CurrencyLabel(AskPrice(id)) + " · venda a " + CurrencyLabel(BidPrice(id)));
            page.Row("Juros de lá", EconomySystem.Pct(c.rate), "Aqui: " + EconomySystem.Pct(Eco.interestRate) + " · dinheiro corre para onde rende mais");
            page.Row("Inflação de lá", EconomySystem.Pct(c.inflation), "Aqui: " + EconomySystem.Pct(Eco.inflation) + " · a moeda de quem tem mais inflação perde valor com o tempo");
            var h = Holding(id);
            if (h != null) page.Row("Você tem", Num(h.units) + " " + def.currencyPlural, "Valem " + GameCalendar.Money(h.units * c.fx) + " · custaram " + GameCalendar.Money(h.cost));
            page.Header("Comprar");
            foreach (double amount in new[] { 100.0, 1000.0, 10000.0 })
            {
                double money = Math.Round(sim.economy.Price(amount) / 10) * 10;
                page.Button("Trocar " + GameCalendar.Money(money), "Recebe cerca de " + Num(money / AskPrice(id)) + " " + def.currencyPlural, () => { sim.Notify(BuyFor(id, money).message); return null; }, sim.PlayerMoney >= money);
            }
            if (h != null)
            {
                page.Header("Vender");
                page.Button("Vender metade", GameCalendar.Money(h.units / 2 * BidPrice(id)), () => { sim.Notify(Sell(id, Units(id) / 2).message); return null; }, h.units >= 0.02);
                page.Button("Vender tudo", GameCalendar.Money(h.units * BidPrice(id)), () => { sim.Notify(Sell(id, Units(id)).message); return Holding(id) == null ? CurrencyPage(def) : null; });
            }
            page.Button("Voltar", "", InvestPage);
            return page;
        }
    }
}
