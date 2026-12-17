using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The world outside and the levers of the economy inside: other countries with their own growth, inflation, interest
    /// and currencies; an exchange rate that answers to all of it; a central bank that meets and moves the interest rate;
    /// families of prices (food, fuel, energy, imported goods) that drift apart from the general index; and news that
    /// change those numbers and set off other news. Everything here feeds what already existed (the cycle, prices, loans,
    /// the sales of every business) and the stock market (see StockMarket).
    ///
    /// The clock never draws from the game's random sequence here: every roll is a hash of the day, so the same world
    /// lives the same history whatever the player does with their time.
    /// </summary>
    public partial class MacroSystem
    {
        readonly Simulation sim;
        public MacroSystem(Simulation sim) { this.sim = sim; }

        MacroFile M => sim.content.macro;
        MacroState S => sim.state.macro;
        EconomyState Eco => sim.state.economy;
        public MacroState State { get { Ensure(); return S; } }
        public bool Enabled => M.countries.Count > 0;

        // ------------------------------------------------------------------ founding

        /// <summary>The first morning (or the first one after loading a save from before all this): everything starts from where the economy is.</summary>
        void Ensure()
        {
            if (S.founded || !Enabled) return;
            S.founded = true;
            S.homeBase = Eco.priceIndex;
            foreach (var c in M.countries)
                S.countries.Add(new CountryState { id = c.id, growth = c.growth, inflation = c.inflation, rate = c.rate, fx = c.fx, cpi = 1 });
            foreach (var g in M.groups) S.groups[g.id] = 1f;
            S.priceHistory.Add(Eco.priceIndex);
            S.nextMeetingDay = sim.Today;   // the committee meets at the first turn of a season
            FoundMarket();
        }

        public CountryDef Country(string id) { foreach (var c in M.countries) if (c.id == id) return c; return null; }
        public CountryState CountryNow(string id) { Ensure(); foreach (var c in S.countries) if (c.id == id) return c; return null; }

        // ------------------------------------------------------------------ what news set in motion

        Dictionary<string, float> levelNow;
        long levelDay = long.MinValue;

        /// <summary>Everything that is still pushing on a number today: what stays for good, plus what is fading out.</summary>
        public float Level(string key)
        {
            if (levelNow == null || levelDay != sim.Today)
            {
                levelNow = new Dictionary<string, float>();
                levelDay = sim.Today;
                foreach (var kv in S.levels) levelNow[kv.Key] = kv.Value;
                foreach (var s in S.shocks)
                {
                    float left = s.days <= 0 ? 0f : 1f - (sim.Today - s.fromDay) / (float)s.days;
                    if (left <= 0) continue;
                    levelNow[s.key] = (levelNow.TryGetValue(s.key, out float v) ? v : 0f) + s.value * left;
                }
            }
            return levelNow.TryGetValue(key ?? "", out float value) ? value : 0f;
        }

        void Push(string key, float value, int days)
        {
            if (value == 0 || string.IsNullOrEmpty(key)) return;
            if (days <= 0) S.levels[key] = MathUtil.Clamp((S.levels.TryGetValue(key, out float v) ? v : 0f) + value, -1f, 1f);
            else S.shocks.Add(new ShockState { key = key, value = value, fromDay = sim.Today, days = days });
            levelNow = null;
        }

        // ------------------------------------------------------------------ exchange

        /// <summary>What one unit of a country's currency costs today.</summary>
        public double Fx(string countryId) => CountryNow(countryId)?.fx ?? 0;

        /// <summary>What the price of a currency would be if only prices here and there counted.</summary>
        double FairFx(CountryDef def, CountryState c) => def.fx * (Eco.priceIndex / S.homeBase) / c.cpi;

        void ExchangeDay(long day)
        {
            double index = 0, real = 0, weights = 0;
            float home = Level("fx");
            foreach (var c in S.countries)
            {
                var def = Country(c.id);
                if (def == null) continue;
                long salt = Rng.StableHash("fx:" + c.id);
                float noise = (Rng.Hash01(day, salt) + Rng.Hash01(day, salt + 7919) - 1f) * M.fxNoise * def.vol;
                double fair = FairFx(def, c);
                double target = fair * Math.Exp(home + 0.1f * sim.politics.Deficit - Level("fx:" + c.id));   // public accounts in the red weigh on the currency
                double carry = M.fxCarry * (c.rate - Eco.interestRate) / GameCalendar.DaysPerYear;
                c.fx *= Math.Exp(carry + M.fxReversion * Math.Log(target / c.fx) + noise);
                index += def.weight * c.fx / def.fx;
                real += def.weight * c.fx / fair;
                weights += def.weight;
            }
            if (weights <= 0) return;
            S.fxIndex = index / weights;
            S.realFx = real / weights;
        }

        /// <summary>How far the currency is from where prices alone would put it (above zero: weak, goods from here are cheap abroad).</summary>
        public float Competitiveness { get { Ensure(); return (float)(S.realFx - 1.0); } }

        /// <summary>How much faster (or slower) than usual the countries that buy from here are growing.</summary>
        public float ForeignDemandGap
        {
            get
            {
                Ensure();
                float gap = 0, weights = 0;
                foreach (var c in S.countries) { var def = Country(c.id); if (def == null) continue; gap += def.weight * (c.growth - def.growth); weights += def.weight; }
                return weights > 0 ? gap / weights : 0f;
            }
        }

        // ------------------------------------------------------------------ families of prices

        /// <summary>A family of prices against the general index (1: it moves with everything else).</summary>
        public float Group(string id)
        {
            if (!Enabled) return 1f;
            Ensure();
            return S.groups.TryGetValue(id ?? "", out float v) ? v : 1f;
        }

        void GroupsDay()
        {
            foreach (var g in M.groups)
            {
                float target = 1f + g.commodityWeight * Level("commodity:" + g.commodity) + g.fxWeight * Competitiveness + Level("group:" + g.id) + Level("tariff") * g.fxWeight;
                float now = S.groups.TryGetValue(g.id, out float v) ? v : 1f;
                S.groups[g.id] = MathUtil.Clamp(now + (target - now) * 0.15f, 0.6f, 2.2f);
            }
        }

        /// <summary>Prices over the last year, from the general index at the start of each season.</summary>
        public float YearInflation
        {
            get
            {
                Ensure();
                if (S.priceHistory.Count < 2) return Eco.inflation;
                double first = S.priceHistory[0];
                int seasons = S.priceHistory.Count - 1;
                return (float)(Math.Pow(Eco.priceIndex / first, GameCalendar.SeasonsPerYear / (double)Math.Max(1, seasons)) - 1.0);
            }
        }

        // ------------------------------------------------------------------ what the rest of the economy asks

        public float RealRate => Eco.interestRate - Eco.inflation;

        /// <summary>Added to where growth tends to: buyers abroad, a cheap or dear currency, the cost of money, and the news.</summary>
        public float GrowthPush
        {
            get
            {
                if (!Enabled) return 0f;
                Ensure();
                float push = 0.25f * (ForeignDemandGap + 0.3f * Competitiveness) - 0.5f * (RealRate - M.neutralReal) - 0.15f * WorldRateGap + Level("growth") - 0.1f * Level("tariff") + 0.02f * sim.politics.Deficit;
                return MathUtil.Clamp(push, -0.05f, 0.04f);
            }
        }

        /// <summary>Added to where inflation tends to: dearer food, fuel, energy and imports, the cost of money, and the news.</summary>
        public float InflationPush
        {
            get
            {
                if (!Enabled) return 0f;
                Ensure();
                float basket = 0;
                foreach (var g in M.groups) basket += g.basket * (Group(g.id) - 1f);
                // A government that spends more than it collects heats prices; one that collects more cools them.
                float push = M.passThrough * basket * 2f - 0.3f * (RealRate - M.neutralReal) + Level("inflation") + 0.03f * sim.politics.Deficit;
                return MathUtil.Clamp(push, -0.03f, 0.10f);
            }
        }

        ExposureDef Exposure(string placeType) => placeType != null && M.exposure.TryGetValue(placeType, out var e) ? e : null;

        public string SectorOf(string placeType) => Exposure(placeType)?.sector ?? "";

        public string SectorName(string id) { foreach (var s in M.sectors) if (s.id == id) return s.name; return id; }

        /// <summary>What the world does to the sales of a kind of business this week (1: nothing).</summary>
        public float DemandFactor(string placeType)
        {
            var e = Exposure(placeType);
            if (e == null || !Enabled) return 1f;
            Ensure();
            float f = 1f + e.export * (0.8f * Competitiveness + 4f * ForeignDemandGap - Level("tariff")) + Level("sector:" + e.sector);
            return MathUtil.Clamp(f, 0.6f, 1.5f);
        }

        /// <summary>What the world does to what a kind of business pays its suppliers (1: nothing).</summary>
        public float SupplyFactor(string placeType)
        {
            var e = Exposure(placeType);
            if (e == null || !Enabled) return 1f;
            Ensure();
            return MathUtil.Clamp(1f + e.import * 0.8f * (Competitiveness + Level("tariff")), 0.7f, 1.6f);
        }

        // ------------------------------------------------------------------ the central banks of the others

        /// <summary>How far above (or below) their usual level the interest rates of the countries the trade is with are, together.</summary>
        public float WorldRateGap
        {
            get
            {
                Ensure();
                float gap = 0, weights = 0;
                foreach (var c in S.countries) { var def = Country(c.id); if (def == null) continue; gap += def.weight * (c.rate - def.rate); weights += def.weight; }
                return weights > 0 ? gap / weights : 0f;
            }
        }

        /// <summary>
        /// A foreign central bank meets: its rate moves by quarter points towards what its own prices and growth ask for.
        /// A move is a headline here, and it is felt here at once: money leaves for where it earns more (the exchange
        /// rate), shares everywhere are worth less when money is dear, and the committee here comes under pressure to follow.
        /// </summary>
        void ForeignMeeting(CountryDef def, CountryState c)
        {
            float target = c.inflation + (def.rate - def.inflation) + 0.5f * (c.inflation - def.inflation) + 0.3f * (c.growth - def.growth) + Level("c.rate:" + c.id);
            float step = Step(target - c.rate, c.lastMove, 0.01f);
            float after = MathUtil.Clamp(c.rate + step, 0.0025f, 0.8f);
            step = after - c.rate;
            c.rate = after;
            if (step != 0) c.lastMove = step;
            if (Math.Abs(step) < 0.0024f) return;
            Push("sentiment", -step * 6f * def.weight, 7);
            // Only what the big ones do, or a big move of a small one, is news here.
            if (def.weight < 0.2f && Math.Abs(step) < 0.0074f) return;
            string rate = EconomySystem.Pct(c.rate);
            if (step > 0)
                sim.phone.AddNews("Banco central de " + def.name + " sobe os juros para " + rate,
                    "Dinheiro do mundo tende a ir para onde rende mais: o " + def.currency + " ganha força, as bolsas sentem e cresce a pressão para o Banco Central daqui acompanhar.", "mundo");
            else
                sim.phone.AddNews("Banco central de " + def.name + " corta os juros para " + rate,
                    "Com o dinheiro rendendo menos por lá, parte dele procura outros mercados: alívio para as bolsas e para a moeda daqui, e mais espaço para juros menores.", "mundo");
        }

        // ------------------------------------------------------------------ the central bank

        /// <summary>Where the committee would like the rate to be, given prices, the cycle and the currency.</summary>
        public float RateTarget()
        {
            Ensure();
            float slide = (float)Math.Max(0, S.fxIndex / Math.Max(0.01, S.fxSeasonAgo) - 1.03);
            float cycle = Eco.phase == 2 ? -0.01f : Eco.phase == 0 ? 0.005f : 0f;
            // Rates abroad count too: when the big economies pay more, holding the rate here means watching money leave.
            return Eco.inflation + M.neutralReal + (Eco.inflation - M.goal) + cycle + 0.25f * slide + 0.4f * WorldRateGap + 0.02f * sim.politics.Deficit + Level("rate");
        }

        /// <summary>
        /// How a committee moves: half the way to where it would like the rate, in quarter points, nothing at all for a gap
        /// under half a point, and never straight back the way it came from unless the gap is wide (a committee that
        /// raised last time does not cut this time over a small change in the numbers).
        /// </summary>
        public static float Step(float gap, float lastMove, float maxStep)
        {
            if (Math.Abs(gap) < 0.005f) return 0f;
            bool turning = lastMove != 0 && Math.Sign(gap) != Math.Sign(lastMove);
            if (turning && Math.Abs(gap) < 0.0125f) return 0f;
            return MathUtil.Clamp((float)Math.Round(gap * 0.5f / 0.0025f) * 0.0025f, -maxStep, maxStep);
        }

        /// <summary>The committee meets: the rate goes up, down or stays, half the way to where it would like it, a quarter point at a time.</summary>
        public void Meeting(long day)
        {
            float before = Eco.interestRate;
            float step = Step(RateTarget() - before, S.lastMove, M.maxStep);
            float after = MathUtil.Clamp(before + step, M.rateFloor, M.rateCeiling);
            after = (float)Math.Round(after / 0.0025f) * 0.0025f;
            step = after - before;
            Eco.interestRate = after;
            if (step != 0) S.lastMove = step;
            S.meetings++;
            S.nextMeetingDay = day + M.meetingEveryDays;

            string rate = EconomySystem.Pct(after);
            string title, why;
            if (step > 0.0001f)
            {
                title = "Banco Central sobe os juros para " + rate;
                why = Eco.inflation > M.goal + 0.01f ? "A inflação está acima da meta de " + EconomySystem.Pct(M.goal) + "."
                    : WorldRateGap > 0.008f ? "Os juros subiram nas maiores economias e o comitê acompanhou para o dinheiro não sair do país."
                    : S.fxIndex / Math.Max(0.01, S.fxSeasonAgo) > 1.03 ? "A moeda perdeu valor depressa e o comitê quer segurar a saída de dinheiro."
                    : "O comitê vê a economia aquecida demais.";
                why += " Empréstimos e financiamentos ficam mais caros; a poupança rende mais.";
            }
            else if (step < -0.0001f)
            {
                title = "Banco Central corta os juros para " + rate;
                why = Eco.phase == 2 ? "Com a economia em recessão, o comitê barateia o crédito para reanimar as vendas."
                    : WorldRateGap < -0.008f ? "Com os juros em queda lá fora, o comitê viu espaço para cortar sem assustar o câmbio."
                    : "A inflação cedeu e abriu espaço para juros menores.";
                why += " Empréstimos e financiamentos ficam mais baratos; a poupança rende menos.";
            }
            else
            {
                title = "Banco Central mantém os juros em " + rate;
                why = "O comitê preferiu esperar os próximos números de preços e de atividade.";
            }
            S.lastDecision = title;
            sim.phone.AddNews(title, why, "economia");
            if (Math.Abs(step) >= 0.0075f) sim.Log(LogKind.Economy, title + ". " + why, false);
            // Dearer money takes air out of the market at once; cheaper money puts it back.
            if (step != 0) Push("sentiment", -step * 4f, 7);
        }

        // ------------------------------------------------------------------ what the government does

        /// <summary>A law moved taxes or public spending for the whole country: the market reads it the same day.</summary>
        public void PolicyMoved(string lever, float moved)
        {
            if (!Enabled || Math.Abs(moved) < 0.001f) return;
            Ensure();
            bool up = moved > 0;
            switch (lever)
            {
                case "businessTax":
                    Push("sentiment", -moved * 0.4f, 21);
                    sim.phone.AddNews(up ? "Bolsa recua com imposto maior sobre empresas" : "Bolsa sobe com imposto menor sobre empresas",
                        up ? "Com mais imposto sobre o lucro, sobra menos para os acionistas e para novos investimentos." : "Com menos imposto sobre o lucro, as empresas prometem investir e contratar.", "economia");
                    break;
                case "incomeTax":
                    Push("sector:varejo", -moved * 0.3f, 28);
                    Push("sector:lazer", -moved * 0.2f, 28);
                    sim.phone.AddNews(up ? "Imposto de renda maior esfria o comércio" : "Imposto de renda menor anima o comércio",
                        up ? "Com menos dinheiro no bolso, as famílias adiam compras. As contas públicas melhoram." : "Com mais dinheiro no bolso, as famílias voltam às lojas. As contas públicas pioram.", "economia");
                    break;
                case "spending":
                    Push("sector:construcao", moved * 0.4f, 42);
                    Push("growth", moved * 0.02f, 42);
                    sim.phone.AddNews(up ? "Governo abre os cofres" : "Governo corta gastos",
                        up ? "Mais obras e mais contratos públicos aquecem a economia. Economistas alertam para a inflação e para o câmbio." : "Menos obras e contratos esfriam a economia agora. Economistas veem alívio para a inflação e para os juros.", "economia");
                    break;
            }
        }

        /// <summary>A year in which the country chooses who governs: until it is decided, money waits.</summary>
        public void ElectionAhead()
        {
            if (!Enabled) return;
            Ensure();
            Push("sentiment", -0.03f, 20);
            Push("fx", 0.02f, 20);
            sim.phone.AddNews("Incerteza eleitoral segura os investimentos", "Sem saber quem vai governar, empresas adiam planos e parte do dinheiro espera fora do país.", "economia");
        }

        /// <summary>The country has a president: whoever it is, the doubt is over.</summary>
        public void ElectionDecided()
        {
            if (!Enabled) return;
            Ensure();
            Push("sentiment", 0.03f, 14);
            sim.phone.AddNews("Mercado respira depois da eleição", "Com o resultado conhecido, as empresas voltam a fazer planos.", "economia");
        }

        // ------------------------------------------------------------------ the clock

        /// <summary>Every morning: currencies, families of prices, the market, and whatever the world has in store.</summary>
        public void DayStart(long day)
        {
            if (!Enabled) return;
            Ensure();
            for (int i = S.shocks.Count - 1; i >= 0; i--) if (day - S.shocks[i].fromDay >= S.shocks[i].days) S.shocks.RemoveAt(i);
            levelNow = null;
            ExchangeDay(day);
            GroupsDay();
            WorldDay(day);
            MarketDay(day);
        }

        /// <summary>Once a season, before the cycle of the economy turns: the other countries move, and the committee meets.</summary>
        public void SeasonTick(long day)
        {
            if (!Enabled) return;
            Ensure();
            float world = Level("world.growth");
            foreach (var c in S.countries)
            {
                var def = Country(c.id);
                if (def == null) continue;
                long salt = Rng.StableHash("country:" + c.id);
                float n1 = (Rng.Hash01(day, salt) - 0.5f) * 0.008f * def.vol, n2 = (Rng.Hash01(day, salt + 31) - 0.5f) * 0.006f * def.vol;
                // Dear money slows a country down, as it does here.
                float tight = (c.rate - c.inflation) - (def.rate - def.inflation);
                c.growth = MathUtil.Clamp(MathUtil.Lerp(c.growth, def.growth + world + Level("c.growth:" + c.id) - 0.4f * tight, 0.3f) + n1, -0.08f, 0.10f);
                c.inflation = MathUtil.Clamp(MathUtil.Lerp(c.inflation, def.inflation + Level("c.inflation:" + c.id), 0.3f) + n2, 0f, 0.6f);
                c.cpi *= 1.0 + c.inflation / GameCalendar.SeasonsPerYear;
                ForeignMeeting(def, c);
            }
            S.realGrowth *= 1.0 + Eco.growth / GameCalendar.SeasonsPerYear;
            S.priceHistory.Add(Eco.priceIndex);
            while (S.priceHistory.Count > GameCalendar.SeasonsPerYear + 1) S.priceHistory.RemoveAt(0);
            if (S.nextMeetingDay < 0 || day >= S.nextMeetingDay) Meeting(day);
            S.fxSeasonAgo = S.fxIndex;
            Dividends(day);
        }
    }
}
