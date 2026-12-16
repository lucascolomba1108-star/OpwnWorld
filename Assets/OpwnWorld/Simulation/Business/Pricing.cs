using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>How much the customers of each kind of business mind the price (pricing.json).</summary>
    public class PricingFile
    {
        /// <summary>Elasticity of a kind of business that is not listed below.</summary>
        public float defaultElasticity = 1.5f;
        /// <summary>By place type: customers = usual customers * realPrice ^ -elasticity. Essentials are low, luxuries high.</summary>
        public Dictionary<string, float> elasticity = new Dictionary<string, float>();

        public float For(string placeType) => elasticity.TryGetValue(placeType ?? "", out float e) ? e : defaultElasticity;

        /// <summary>Throws FormatException for a place type that does not exist or an elasticity that makes no sense.</summary>
        public void Validate(Func<string, bool> placeTypeExists)
        {
            if (defaultElasticity <= 0 || defaultElasticity > 5) throw new FormatException("pricing.json: defaultElasticity must be between 0 and 5");
            foreach (var kv in elasticity)
            {
                if (!placeTypeExists(kv.Key)) throw new FormatException("pricing.json: unknown place type '" + kv.Key + "'");
                if (kv.Value <= 0 || kv.Value > 5) throw new FormatException("pricing.json: elasticity of '" + kv.Key + "' must be between 0 and 5");
            }
        }
    }

    /// <summary>
    /// The prices of a business the player runs. The owner writes a price list: a level against the going price of the
    /// street (1 = the same) at the general price index of that day. The list is nominal: it stays where it was written
    /// until the owner readjusts it, so with inflation the real price falls every season (more customers, thinner margin,
    /// because wages and suppliers follow the indexes). Customers follow the real price by the elasticity of the kind of
    /// business; supplies follow the customers, not the revenue.
    /// Businesses the player does not run have a real price of exactly 1 and behave as they always did.
    /// </summary>
    public partial class BusinessSystem
    {
        public const float MinPriceLevel = 0.7f, MaxPriceLevel = 1.5f;
        /// <summary>A raise of the real price above this, in one go, upsets the customers.</summary>
        public const double JumpLimit = 0.10;
        public const float ComplaintBase = 0.04f, ComplaintPerExcess = 0.5f, ComplaintMax = 0.15f;
        public static readonly float[] LevelSteps = { 0.90f, 0.95f, 1.05f, 1.10f };
        /// <summary>Seasons of history kept to tell how the last year went (a year back is four seasons).</summary>
        const int HistoryKept = GameCalendar.SeasonsPerYear + 1;

        double ElasticityOf(PlaceTypeDef type) => type == null ? 1.5 : sim.content.pricing.For(type.id);

        /// <summary>Elasticity of this business's kind of customers (0 when it does not set prices).</summary>
        public double Elasticity(BusinessState b)
        {
            var type = b != null ? sim.content.TypeOf(b.placeId) : null;
            return type == null || type.publicFunded ? 0 : ElasticityOf(type);
        }

        bool SetsPrices(BusinessState b, PlaceTypeDef type) => type != null && !type.publicFunded && Managed(b);

        // ------------------------------------------------------------------ the real price

        /// <summary>The price list today, against the going price of the street: 1 for everybody but the player's businesses.</summary>
        public double RealPrice(BusinessState b)
        {
            var type = b != null ? sim.content.TypeOf(b.placeId) : null;
            if (!SetsPrices(b, type)) return 1.0;
            if (AtWar(b) && b.matching) return 1.0;   // the rival's price is the street's
            return ListedPrice(b);
        }

        /// <summary>What the list says, whatever a price war is doing.</summary>
        double ListedPrice(BusinessState b)
        {
            double index = b.priceIndexAtSet > 0 ? b.priceIndexAtSet : Eco.priceIndex;
            return Math.Max(0.4, Math.Min(2.5, b.priceLevel * index / Eco.priceIndex));
        }

        /// <summary>
        /// Most customers a shop can serve beyond its usual ones: a cheaper shop fills up, and the people who do not fit
        /// go elsewhere. Without it, pricing below the street would never cost anything.
        /// </summary>
        public const double CapacityLimit = 1.08;
        /// <summary>Every renovation makes room for more of them: selling cheap to many only pays in a shop that can hold many.</summary>
        public const double CapacityPerUpgrade = 0.10;

        /// <summary>Most customers this shop can serve, against its usual ones.</summary>
        public double Capacity(BusinessState b) => CapacityLimit + CapacityPerUpgrade * (b != null ? b.upgradeLevel : 0);

        /// <summary>Customers against the street at a real price (1 at the going price): by the elasticity, up to what the shop can serve.</summary>
        public double CustomerFactor(BusinessState b, double real) => Math.Min(Capacity(b), Math.Pow(real, -Elasticity(b)));

        /// <summary>Revenue against the street at a real price: customers times price.</summary>
        double PriceRevenueFactor(BusinessState b, PlaceTypeDef type)
        {
            if (!SetsPrices(b, type)) return 1.0;
            double real = RealPrice(b);
            return CustomerFactor(b, real) * real;   // customers times price
        }

        /// <summary>
        /// What the households of the town bought at the counter during the week was paid at the street's prices (their
        /// budgets do not know the owner's list): the difference to the owner's prices is settled with the rest of the
        /// city, as customers who bought more or fewer things, or paid more or less for them. At the start of Settle.
        /// </summary>
        void PriceTownSales(BusinessState b, PlaceTypeDef type)
        {
            double priced = b.weekPricedRevenue;
            b.weekPricedRevenue = 0;
            if (!SetsPrices(b, type)) return;
            double town = Math.Max(0, b.weekRevenue - b.weekProductRevenue - priced);
            double extra = Math.Round(town * (PriceRevenueFactor(b, type) - 1.0));
            if (extra > 0 && sim.economy.Transfer(Eco.worldAccountId, b.accountId, extra, "Vendas")) b.weekRevenue += extra;
            else if (extra < 0) b.weekRevenue -= sim.economy.TransferUpTo(b.accountId, Eco.worldAccountId, -extra, "Descontos");
        }

        /// <summary>Revenue that was bought at the shop's prices (the factory's products carry a price of their own), brought back to the street's prices: the supplies follow the customers, not the revenue.</summary>
        double SuppliedRevenue(BusinessState b, PlaceTypeDef type)
        {
            double sold = Math.Max(0, b.weekRevenue - b.weekProductRevenue);
            return SetsPrices(b, type) ? sold / RealPrice(b) : sold;
        }

        /// <summary>Margin of each sale against the street's (the street pays suppliers the share <c>supplyRatio</c> of its price).</summary>
        public double MarginFactor(BusinessState b, double real)
        {
            var type = sim.content.TypeOf(b.placeId);
            if (type == null || type.supplyRatio >= 1) return 1;
            return (real - type.supplyRatio) / (1.0 - type.supplyRatio);
        }

        public bool HasManager(BusinessState b)
        {
            foreach (var e in Staff(b)) if (sim.career.IsManager(e)) return true;
            return false;
        }

        // ------------------------------------------------------------------ the owner's decisions

        /// <summary>Writes the list again at today's index with the given level. A big raise of the real price upsets the customers.</summary>
        string WriteList(BusinessState b, float level)
        {
            double before = RealPrice(b);
            b.priceLevel = MathUtil.Clamp(level, MinPriceLevel, MaxPriceLevel);
            b.priceIndexAtSet = Eco.priceIndex;
            b.priceListDay = sim.Today;
            double jump = RealPrice(b) / before - 1.0;
            if (jump <= JumpLimit + 1e-6) return "";
            float loss = Math.Min(ComplaintMax, ComplaintBase + ComplaintPerExcess * (float)(jump - JumpLimit));
            b.quality = Math.Max(0.6f, b.quality - loss);
            string text = "Os clientes reclamaram do aumento em " + b.name + ": os preços subiram " + Pct(jump) + " de uma vez e parte da clientela perdeu a confiança.";
            sim.Log(LogKind.Economy, text, true);
            return " " + text;
        }

        static string Pct(double v) => Math.Round(v * 100).ToString("0") + "%";

        /// <summary>"Reajustar pela inflação": the list is written again at today's prices, keeping the level.</summary>
        public ActionResult ReadjustPrices(BusinessState b)
        {
            if (!Managed(b)) return ActionResult.Fail("A empresa não é sua");
            if (b.priceIndexAtSet > 0 && Math.Abs(b.priceIndexAtSet / Eco.priceIndex - 1.0) < 0.0005) return ActionResult.Fail("A tabela já está em dia com a inflação.");
            string extra = WriteList(b, b.priceLevel);
            return ActionResult.Ok("Tabela de preços reajustada pela inflação." + extra);
        }

        /// <summary>Raises or lowers the level by a step (see <see cref="LevelSteps"/>); the list is written again at today's index.</summary>
        public ActionResult StepPrices(BusinessState b, float factor)
        {
            if (!Managed(b)) return ActionResult.Fail("A empresa não é sua");
            float level = (float)Math.Round(MathUtil.Clamp(b.priceLevel * factor, MinPriceLevel, MaxPriceLevel), 3);
            if (Math.Abs(level - b.priceLevel) < 0.0005f) return ActionResult.Fail("O preço já está no limite: " + (factor > 1 ? "+" : "-") + Pct(factor > 1 ? MaxPriceLevel - 1 : 1 - MinPriceLevel) + " sobre a rua.");
            string extra = WriteList(b, level);
            return ActionResult.Ok((factor > 1 ? "Preços aumentados" : "Preços reduzidos") + ": agora " + LevelWords(b.priceLevel) + "." + extra);
        }

        /// <summary>Automatic readjustment: the list is written again at the start of every season. It needs a manager on the staff.</summary>
        public ActionResult SetAutoReadjust(BusinessState b, bool on)
        {
            if (!Managed(b)) return ActionResult.Fail("A empresa não é sua");
            if (on && !HasManager(b)) return ActionResult.Fail("O reajuste automático precisa de alguém em cargo de gerência na equipe. Sem isso, o reajuste é feito por você.");
            b.autoReadjust = on;
            if (on && b.priceIndexAtSet > 0 && Math.Abs(b.priceIndexAtSet / Eco.priceIndex - 1.0) >= 0.0005) WriteList(b, b.priceLevel);
            return ActionResult.Ok(on ? "Reajuste automático ligado: a tabela acompanha a inflação a cada estação." : "Reajuste automático desligado: o reajuste volta a ser feito por você.");
        }

        static string LevelWords(float level)
        {
            double gap = level - 1.0;
            return Math.Abs(gap) < 0.005 ? "no preço da rua" : Pct(Math.Abs(gap)) + (gap > 0 ? " acima" : " abaixo") + " da rua";
        }

        // ------------------------------------------------------------------ the clock

        /// <summary>
        /// At the start of every season, before the sales: the list of a business that has just become the player's is
        /// written; whoever lost the manager goes back to readjusting by hand; automatic lists are written again; and the
        /// price index and the wage bill of the last seasons are kept to show how the year went.
        /// </summary>
        public void PricingSeason(long day)
        {
            foreach (var b in sim.state.businesses)
            {
                if (!Managed(b))
                {
                    if (b.priceIndexAtSet > 0 || b.autoReadjust || b.priceLevel != 1f || b.pricePast.Count > 0)
                    {
                        b.priceIndexAtSet = 0; b.autoReadjust = false; b.priceLevel = 1f; b.pricePast.Clear(); b.billPast.Clear();
                    }
                    continue;
                }
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || type.publicFunded) continue;
                if (b.priceIndexAtSet <= 0) { b.priceIndexAtSet = Eco.priceIndex; b.priceListDay = day; }
                b.pricePast.Add(Eco.priceIndex);
                b.billPast.Add(WageBill(b));
                while (b.pricePast.Count > HistoryKept) { b.pricePast.RemoveAt(0); b.billPast.RemoveAt(0); }
                if (!b.autoReadjust) continue;
                if (!HasManager(b))
                {
                    b.autoReadjust = false;
                    sim.Log(LogKind.Economy, b.name + " ficou sem gerente: o reajuste automático dos preços foi desligado e agora é com você.", true);
                    continue;
                }
                if (Math.Abs(b.priceIndexAtSet / Eco.priceIndex - 1.0) >= 0.0005) WriteList(b, b.priceLevel);
            }
        }

        // ------------------------------------------------------------------ the page

        /// <summary>How the wage bill and the prices moved over the last year (or since the owner took over, if shorter).</summary>
        public bool YearOfCosts(BusinessState b, out double billRise, out double priceRise, out int seasons)
        {
            billRise = priceRise = 0; seasons = 0;
            if (b.pricePast.Count < 2 || b.billPast.Count != b.pricePast.Count) return false;
            seasons = b.pricePast.Count - 1;
            double bill0 = b.billPast[0], price0 = b.pricePast[0];
            if (bill0 <= 0 || price0 <= 0) return false;
            billRise = WageBill(b) / bill0 - 1.0;
            priceRise = Eco.priceIndex / price0 - 1.0;
            return true;
        }

        string ElasticityWords(double e, double room)
        {
            double lose = 1.0 - Math.Pow(1.1, -e);
            string kind = e < 1.5 ? "Boa parte do que se vende aqui é necessidade: os clientes reclamam do preço, mas voltam"
                : e < 2.2 ? "Os clientes comparam preços e trocam de lugar com facilidade"
                : "Os clientes são muito sensíveis ao preço: qualquer aumento manda gente para a concorrência";
            return kind + ". Cada 10% a mais no preço real tira cerca de " + Pct(lose) + " dos clientes, mas deixa mais em cada venda; cada 10% a menos traz cerca de "
                   + Pct(Math.Min(room, Math.Pow(0.9, -e)) - 1.0) + " (a casa não comporta mais que " + Pct(room - 1.0) + " além do normal; cada reforma abre espaço para mais) e aperta a margem.";
        }

        string Effect(BusinessState b, double real, double now)
        {
            double customers = CustomerFactor(b, real) / CustomerFactor(b, now) - 1.0;
            double margin = MarginFactor(b, real) / Math.Max(0.01, MarginFactor(b, now)) - 1.0;
            string s = "Preço real " + (real >= now ? "+" : "-") + Pct(Math.Abs(real / now - 1.0)) + " · clientes " + (customers >= 0 ? "+" : "-") + Pct(Math.Abs(customers))
                       + " · margem por venda " + (margin >= 0 ? "+" : "-") + Pct(Math.Abs(margin));
            if (real / now - 1.0 > JumpLimit + 1e-6) s += " · aumento grande de uma vez: os clientes reclamam e a qualidade cai por um tempo";
            return s;
        }

        void PricingSection(UiPage page, BusinessState b)
        {
            var type = sim.content.TypeOf(b.placeId);
            if (!SetsPrices(b, type)) return;
            double real = RealPrice(b), listed = ListedPrice(b), index = b.priceIndexAtSet > 0 ? b.priceIndexAtSet : Eco.priceIndex;
            double e = ElasticityOf(type);
            double stale = Eco.priceIndex / index - 1.0;
            int seasonsOld = (int)Math.Max(0, (sim.Today - b.priceListDay) / GameCalendar.DaysPerSeason);

            page.Header("Preços");
            double gap = real - 1.0;
            string value = gap > 0.005 ? Pct(gap) + " acima da concorrência" : gap < -0.005 ? Pct(-gap) + " abaixo da concorrência" : "no preço da rua";
            string why;
            if (AtWar(b) && b.matching) why = "você está igualando os preços do rival";
            else if (stale > 0.005 && Math.Abs(b.priceLevel - 1f) < 0.005f) why = gap < 0 ? "por falta de reajuste" : "";
            else if (stale > 0.005) why = "você cobra " + LevelWords(b.priceLevel) + " e a tabela não acompanhou a inflação";
            else why = Math.Abs(b.priceLevel - 1f) < 0.005f ? "tabela em dia com a inflação" : "por escolha sua: tabela em dia, " + LevelWords(b.priceLevel);
            page.Row("Seus preços hoje", value, why);
            page.Row("Inflação desde a última tabela", "+" + Pct(Math.Max(0, stale)), seasonsOld <= 0 ? "A tabela foi escrita hoje" : "Tabela escrita há " + seasonsOld + (seasonsOld == 1 ? " estação" : " estações") + (b.autoReadjust ? " · reajuste automático ligado" : ""));
            double customers = CustomerFactor(b, real) - 1.0, margin = MarginFactor(b, real) - 1.0;
            page.Stat("Clientes em relação à rua", (float)(CustomerFactor(b, real) / 2.0), (customers >= 0 ? "+" : "-") + Pct(Math.Abs(customers)));
            page.Row("Margem por venda", (margin >= 0 ? "+" : "-") + Pct(Math.Abs(margin)) + " sobre a rua", "Os fornecedores cobram por cliente atendido, não pelo preço que você escreve na tabela");
            if (YearOfCosts(b, out double bill, out double prices, out int seasons))
                page.Row("Folha de pagamento " + (seasons >= GameCalendar.SeasonsPerYear ? "no último ano" : "nas últimas " + seasons + " estações"), (bill >= 0 ? "+" : "-") + Pct(Math.Abs(bill)),
                    "Inflação dos preços no período: " + (prices >= 0 ? "+" : "-") + Pct(Math.Abs(prices)) + ". Salários e fornecedores acompanham os índices; a sua tabela só se mexe quando você reajusta.");
            page.Text(ElasticityWords(e, Capacity(b)));

            double stepNow = real;
            page.Button("Reajustar pela inflação", stale < 0.0005 ? "A tabela já está em dia" : "Escreve a tabela de novo com os preços de hoje, mantendo o seu nível. " + Effect(b, b.priceLevel, stepNow),
                () => { sim.Notify(ReadjustPrices(b).message); return null; }, stale >= 0.0005);
            foreach (float step in LevelSteps)
            {
                float f = step;
                float level = (float)Math.Round(MathUtil.Clamp(b.priceLevel * f, MinPriceLevel, MaxPriceLevel), 3);
                bool can = Math.Abs(level - b.priceLevel) >= 0.0005f;
                string title = (f > 1 ? "Aumentar " : "Reduzir ") + Pct(Math.Abs(f - 1f)) + " os preços";
                page.Button(title, can ? "Passa para " + LevelWords(level) + " e escreve a tabela com os preços de hoje. " + Effect(b, level, stepNow) : "Limite do nível de preços: de " + Pct(1 - MinPriceLevel) + " abaixo a " + Pct(MaxPriceLevel - 1) + " acima da rua",
                    () => { sim.Notify(StepPrices(b, f).message); return null; }, can);
            }
            bool manager = HasManager(b);
            page.Button("Reajuste automático: " + (b.autoReadjust ? "ligado" : "desligado"),
                manager ? (b.autoReadjust ? "A tabela é reescrita no começo de cada estação. Toque para voltar ao reajuste manual." : "A tabela passa a ser reescrita no começo de cada estação, mantendo o seu nível: o preço real não se desgasta.")
                        : "Precisa de alguém em cargo de gerência na equipe; sem isso, o reajuste é com você.",
                () => { sim.Notify(SetAutoReadjust(b, !b.autoReadjust).message); return null; }, manager || b.autoReadjust);
        }
    }
}
