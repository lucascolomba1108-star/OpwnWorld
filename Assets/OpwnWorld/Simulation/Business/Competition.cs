using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Competition between businesses of the same kind in the same town. A shop of the player that draws customers
    /// provokes its neighbours: one of them cuts prices and takes part of the clientele for some seasons. The owner
    /// answers by matching the prices (thinner margins, a shorter war), by investing in something the rival does not
    /// have (cash now, quality that stays), or by waiting it out.
    /// </summary>
    public partial class BusinessSystem
    {
        public const float WarPressure = 0.15f;       // share of the customers a price war takes
        public const int WarSeasons = 4;
        public const float MatchKeeps = 0.7f;         // how much of the lost clientele matching the prices brings back
        public const float MatchMargin = 0.07f;       // what selling cheaper costs
        public const float EdgeRelief = 0.10f;        // pressure removed by a differential
        public const float EdgeQuality = 0.05f;
        public const float EdgeBaseCost = 250f;
        public const float RivalTakes = 0.5f;         // how much of what the player loses ends up in the rival's till

        /// <summary>Private businesses of the same kind in the same town that belong to somebody else.</summary>
        public List<BusinessState> Rivals(BusinessState b)
        {
            var list = new List<BusinessState>();
            var place = b != null && sim.content.places.TryGetValue(b.placeId, out var pl) ? pl : null;
            var type = b != null ? sim.content.TypeOf(b.placeId) : null;
            if (place == null || type == null || type.publicFunded) return list;
            string town = sim.world.DistrictOf(b.placeId);
            foreach (var o in sim.state.businesses)
            {
                if (o == b || o.ownerId == b.ownerId && b.ownerId != "corp" || o.ownerId == "gov") continue;
                if (!sim.content.places.TryGetValue(o.placeId, out var op) || op.type != place.type) continue;
                if (sim.world.DistrictOf(o.placeId) != town) continue;
                list.Add(o);
            }
            return list;
        }

        public bool AtWar(BusinessState b) => b != null && b.warSeasons > 0 && b.rivalId != "" && sim.GetBusiness(b.rivalId) != null;

        /// <summary>What a price war leaves of the sales of a managed business (1 when nobody is attacking it).</summary>
        public float CompetitionFactor(BusinessState b)
        {
            if (!AtWar(b)) return 1f;
            return b.matching ? (1f - b.pressure * (1f - MatchKeeps)) * (1f - MatchMargin) : 1f - b.pressure;
        }

        /// <summary>The owner sells at the rival's prices while the war lasts (or stops doing so).</summary>
        public ActionResult MatchPrices(BusinessState b, bool on)
        {
            if (!Managed(b)) return ActionResult.Fail("A empresa não é sua");
            if (!AtWar(b)) return ActionResult.Fail("Ninguém está disputando os seus clientes agora");
            b.matching = on;
            return ActionResult.Ok(on ? "Preços igualados: a margem aperta, mas os clientes ficam." : "Preços de volta ao normal.");
        }

        public double EdgeCost(BusinessState b) => Math.Round(sim.economy.Price(EdgeBaseCost * (1 + b.upgradeLevel)));

        public bool CanDifferentiate(BusinessState b, out string reason)
        {
            reason = "";
            if (!Managed(b)) { reason = "A empresa não é sua"; return false; }
            if (!AtWar(b)) { reason = "Ninguém está disputando os seus clientes agora"; return false; }
            if (b.pressure <= WarPressure - EdgeRelief + 0.001f) { reason = "Você já respondeu com um diferencial"; return false; }
            var acc = sim.GetAccount(b.accountId);
            if (acc == null || acc.balance < EdgeCost(b)) { reason = "O caixa da empresa não cobre " + GameCalendar.Money(EdgeCost(b)); return false; }
            return true;
        }

        /// <summary>Spends on something the rival does not have: most of the customers come back and the quality stays.</summary>
        public ActionResult Differentiate(BusinessState b)
        {
            if (!CanDifferentiate(b, out string reason)) return ActionResult.Fail(reason);
            double cost = EdgeCost(b);
            sim.economy.Transfer(b.accountId, Eco.worldAccountId, cost, "Diferencial contra a concorrência");
            b.weekCosts += cost;
            b.pressure = Math.Max(0f, b.pressure - EdgeRelief);
            b.quality = Math.Min(1.5f, b.quality + EdgeQuality);
            sim.Log(LogKind.Economy, b.name + " investiu " + GameCalendar.Money(cost) + " para se diferenciar da concorrência.", true);
            return ActionResult.Ok("Investimento feito: os clientes notaram a diferença.");
        }

        /// <summary>What the rivals of the player's businesses are taking this season, by rival.</summary>
        Dictionary<string, float> RivalGains()
        {
            Dictionary<string, float> gains = null;
            foreach (var b in sim.state.businesses)
            {
                if (!Managed(b) || !AtWar(b)) continue;
                float lost = 1f - CompetitionFactor(b);
                if (lost <= 0) continue;
                if (gains == null) gains = new Dictionary<string, float>();
                gains[b.rivalId] = (gains.TryGetValue(b.rivalId, out float g) ? g : 0f) + lost * RivalTakes;
            }
            return gains;
        }

        /// <summary>Once per season, after the books are closed: wars begin, go on and end.</summary>
        public void CompetitionSeason(long day)
        {
            foreach (var b in sim.state.businesses)
            {
                if (b.warSeasons > 0 && (!Managed(b) || sim.GetBusiness(b.rivalId) == null)) { EndWar(b, day, false, true); continue; }
                if (!Managed(b)) continue;
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || type.publicFunded) continue;
                if (b.warSeasons > 0)
                {
                    b.warSeasons -= b.matching ? 2 : 1;
                    if (b.warSeasons <= 0) EndWar(b, day, b.matching || b.pressure <= WarPressure - EdgeRelief + 0.001f, false);
                    continue;
                }
                if (day - b.warEndDay < GameCalendar.DaysPerYear) continue;
                var rivals = Rivals(b);
                if (rivals.Count == 0) continue;
                // A full shop is what makes the neighbours move.
                float chance = Math.Min(0.35f, 0.05f + Math.Max(0f, DemandFactor(b) - 1f) * 0.4f);
                if (!sim.Rng.Chance(chance)) continue;
                var rival = sim.Rng.Pick(rivals);
                b.rivalId = rival.id;
                b.warSeasons = WarSeasons;
                b.pressure = WarPressure;
                b.matching = false;
                string text = rival.name + " baixou os preços para tirar os clientes de " + b.name + ". Responda pelo aplicativo Empresas.";
                sim.Log(LogKind.Economy, text, true);
                sim.Notify(text);
            }
        }

        void EndWar(BusinessState b, long day, bool won, bool quiet)
        {
            var rival = sim.GetBusiness(b.rivalId);
            if (!quiet)
            {
                if (won)
                {
                    b.warsWon++;
                    if (rival != null) rival.quality = Math.Max(0.6f, rival.quality - 0.03f);
                    sim.Log(LogKind.Economy, (rival != null ? rival.name : "A concorrência") + " desistiu da guerra de preços contra " + b.name + ".", true);
                }
                else
                {
                    b.warsLost++;
                    b.quality = Math.Max(0.6f, b.quality - 0.02f);
                    sim.Log(LogKind.Economy, "A guerra de preços acabou, mas parte da clientela de " + b.name + " não voltou.", true);
                }
            }
            b.rivalId = "";
            b.warSeasons = 0;
            b.pressure = 0f;
            b.matching = false;
            b.warEndDay = day;
        }

        /// <summary>Rows of the owner's page about who else sells the same thing in town.</summary>
        void CompetitionRows(UiPage page, BusinessState b)
        {
            var rivals = Rivals(b);
            if (rivals.Count == 0) return;
            page.Header("Concorrência");
            page.Row("Concorrentes na cidade", rivals.Count.ToString(), b.warsWon + b.warsLost > 0 ? "Guerras de preço: " + b.warsWon + " vencidas, " + b.warsLost + " perdidas" : "Uma casa cheia chama a atenção deles");
            if (!AtWar(b)) return;
            var rival = sim.GetBusiness(b.rivalId);
            page.Row(rival.name + " baixou os preços", "-" + Math.Round((1f - CompetitionFactor(b)) * 100) + "% nas vendas",
                (b.warSeasons == 1 ? "Dura mais 1 estação" : "Dura mais " + b.warSeasons + " estações") + (b.matching ? " · você está igualando os preços" : ""));
            if (!b.matching) page.Button("Igualar os preços", "Margem " + Math.Round(MatchMargin * 100) + "% menor; a maioria dos clientes fica e a guerra dura a metade", () => { sim.Notify(MatchPrices(b, true).message); return null; });
            else page.Button("Voltar aos preços normais", "Os clientes voltam a escolher pelo preço do concorrente", () => { sim.Notify(MatchPrices(b, false).message); return null; });
            bool can = CanDifferentiate(b, out string why);
            page.Button("Investir num diferencial", can ? GameCalendar.Money(EdgeCost(b)) + " do caixa: os clientes voltam e a qualidade sobe" : why, () => { sim.Notify(Differentiate(b).message); return null; }, can);
        }
    }
}
