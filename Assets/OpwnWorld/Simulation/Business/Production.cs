using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Factories make products. Every factory has a line (food, furniture, electronics...) and a catalogue of products
    /// that sell each week to the rest of the country: how many depends on grade, price, quality and how new the product
    /// is, and never more than the people on the production line can make. Raw materials are bought from the city's
    /// warehouse, so the money stays in the loop. The owner develops new products, sets prices and retires old ones.
    /// </summary>
    public partial class BusinessSystem
    {
        public static readonly float[] PriceSteps = { 0.8f, 0.9f, 1f, 1.15f, 1.3f };
        public static readonly string[] PriceNames = { "Bem abaixo do sugerido", "Abaixo do sugerido", "Preço sugerido", "Acima do sugerido", "Preço alto" };
        public const float PriceElasticity = 1.6f;
        public const int MaxImprovements = 3;
        public const float LineUpgradeBoost = 0.15f;
        public const string LineWorker = "operario";

        ProductFile Products => sim.content.products;

        public bool IsFactory(BusinessState b)
        {
            if (b == null) return false;
            var type = sim.content.TypeOf(b.placeId);
            return type != null && type.id == "factory" && Products.lines.Count > 0;
        }

        FactoryDef FactoryOf(BusinessState b)
        {
            foreach (var f in Products.factories) if (f.place == b.placeId) return f;
            return null;
        }

        public ProductLineDef LineOf(BusinessState b)
        {
            var f = FactoryOf(b);
            return sim.content.ProductLine(f != null ? f.line : Products.defaultLine);
        }

        public string BrandOf(BusinessState b)
        {
            var f = FactoryOf(b);
            if (f != null && !string.IsNullOrEmpty(f.brand)) return f.brand;
            string n = b.name ?? "";
            return n.StartsWith("Fábrica ") ? n.Substring(8) : n;
        }

        ProductKindDef KindOf(ProductState p) => sim.content.ProductKind(p.line, p.kind);
        ProductStandardDef StandardOf(ProductState p) => sim.content.ProductStandard(p.standard);

        public bool Launched(ProductState p) => p.active && sim.Today >= p.launchDay;

        public double UnitPrice(ProductState p)
        {
            var k = KindOf(p); var s = StandardOf(p);
            if (k == null || s == null) return 0;
            return MathUtil.Round2(k.price * s.price * PriceSteps[Level(p.priceLevel, PriceSteps.Length)] * Eco.priceIndex);
        }

        public double UnitCost(ProductState p)
        {
            var k = KindOf(p); var s = StandardOf(p);
            return k == null || s == null ? 0 : k.cost * s.cost * Eco.priceIndex;
        }

        public float UnitWork(ProductState p)
        {
            var k = KindOf(p); var s = StandardOf(p);
            return k == null || s == null ? 0 : k.work * s.work;
        }

        /// <summary>0..1: the grade, the rounds of redesign and how well the factory is run.</summary>
        public float ProductQuality(BusinessState b, ProductState p)
        {
            var s = StandardOf(p);
            return MathUtil.Clamp01((s != null ? s.quality : 0.5f) + 0.08f * p.improvements + (b.quality - 1f) * 0.3f);
        }

        /// <summary>New products sell above their level for a couple of years, then slowly go out of fashion.</summary>
        public float Novelty(ProductState p, long day)
        {
            float weeks = Math.Max(0, day - Math.Max(p.launchDay, p.refreshDay)) / (float)GameCalendar.DaysPerWeek;
            if (weeks < 8f) return 1.3f - 0.3f * weeks / 8f;
            return Math.Max(0.7f, 1f - 0.3f * (weeks - 8f) / 40f);
        }

        /// <summary>Units the market would take this week if the line could make them all.</summary>
        public double Demand(BusinessState b, ProductState p, long day)
        {
            var k = KindOf(p); var s = StandardOf(p);
            if (k == null || s == null) return 0;
            double price = PriceSteps[Level(p.priceLevel, PriceSteps.Length)];
            double units = k.demand * s.demand * Math.Pow(price, -PriceElasticity) * (0.7 + 0.6 * ProductQuality(b, p)) * Novelty(p, day) * (1.0 + Eco.growth * 2.0);
            if (Managed(b)) units *= 1f + MarketingBoost[Level(b.marketing, MarketingBoost.Length)];
            return units;
        }

        /// <summary>Labour hours the line has in a week: the people on it, how hard they work and the machines they have.</summary>
        public double LineHours(BusinessState b)
        {
            // The owners and the foremen keep a minimum going even with nobody on the line.
            double hours = Products.hoursPerWorker;
            foreach (var e in Staff(b))
                if (e.job.professionId == LineWorker) hours += Products.hoursPerWorker * (0.7 + 0.6 * e.job.performance / 100.0);
            return hours * (1.0 + LineUpgradeBoost * b.upgradeLevel);
        }

        public int LineWorkers(BusinessState b) => CountIn(b, LineWorker);

        public List<ProductState> ActiveProducts(BusinessState b)
        {
            var list = new List<ProductState>();
            foreach (var p in b.products) if (p.active) list.Add(p);
            return list;
        }

        /// <summary>The catalogue a factory starts the game with: products that have been on sale for years.</summary>
        public void SeedProducts(BusinessState b)
        {
            if (!IsFactory(b) || b.products.Count > 0) return;
            var line = LineOf(b);
            if (line == null || line.kinds.Count == 0) return;
            var f = FactoryOf(b);
            var kinds = f != null && f.starts.Count > 0 ? f.starts : new List<string> { line.kinds[0].id };
            foreach (var kid in kinds)
            {
                var p = NewProduct(b, line, sim.content.ProductKind(line.id, kid), sim.content.ProductStandard("padrao") ?? Products.standards[0]);
                p.createdDay = p.launchDay = sim.Today - 10 * GameCalendar.DaysPerWeek;
            }
        }

        ProductState NewProduct(BusinessState b, ProductLineDef line, ProductKindDef kind, ProductStandardDef std)
        {
            b.productSeq++;
            var p = new ProductState
            {
                id = b.id + "_p" + b.productSeq, line = line.id, kind = kind.id, standard = std.id,
                name = ProductName(b, kind, std), createdDay = sim.Today, launchDay = sim.Today
            };
            b.products.Add(p);
            return p;
        }

        string ProductName(BusinessState b, ProductKindDef kind, ProductStandardDef std)
        {
            string name = kind.name + " " + BrandOf(b) + (string.IsNullOrEmpty(std.suffix) ? "" : " " + std.suffix);
            int n = 1;
            foreach (var p in b.products) if (p.kind == kind.id && p.standard == std.id) n++;
            return n > 1 ? name + " " + n : name;
        }

        // ------------------------------------------------------------------ the week

        /// <summary>Sells the week's production of one factory: money in from the market, raw materials paid to the warehouse.</summary>
        void SellProducts(BusinessState b, long day)
        {
            if (!IsFactory(b)) return;
            var selling = new List<ProductState>();
            double wanted = 0;
            foreach (var p in b.products)
            {
                p.lastUnits = 0; p.lastRevenue = 0; p.lastMaterials = 0;
                if (!p.active || day < p.launchDay) continue;
                selling.Add(p);
                wanted += Demand(b, p, day) * UnitWork(p);
            }
            b.lastCapacityUse = 0;
            if (selling.Count == 0 || wanted <= 0) return;
            double hours = LineHours(b);
            b.lastCapacityUse = (float)(wanted / Math.Max(1.0, hours));
            double share = Math.Min(1.0, hours / wanted);

            var supplier = sim.BusinessAt(Products.supplier);
            string supplierAccount = supplier != null && supplier.id != b.id ? supplier.accountId : Eco.worldAccountId;
            double revenue = 0, materials = 0;
            foreach (var p in selling)
            {
                double units = Math.Floor(Demand(b, p, day) * share * sim.Rng.Range(0.93f, 1.07f));
                if (units <= 0) continue;
                // Materials come first: what the till cannot pay for is not made.
                double unitCost = UnitCost(p);
                var acc = sim.GetAccount(b.accountId);
                if (unitCost > 0 && acc != null && acc.balance < units * unitCost) units = Math.Floor(Math.Max(0, acc.balance) / unitCost);
                if (units <= 0) continue;
                double paid = sim.economy.TransferUpTo(b.accountId, supplierAccount, MathUtil.Round2(units * unitCost), "Matéria-prima: " + b.name);
                if (supplier != null && supplierAccount == supplier.accountId) supplier.weekRevenue += paid;
                double sold = MathUtil.Round2(units * UnitPrice(p));
                sim.economy.Transfer(Eco.worldAccountId, b.accountId, sold, "Vendas: " + p.name);
                p.lastUnits = units; p.lastRevenue = sold; p.lastMaterials = paid;
                p.totalUnits += units; p.totalRevenue += sold;
                revenue += sold; materials += paid;
            }
            b.weekRevenue += revenue;
            b.weekProductRevenue += revenue;
            b.weekCosts += materials;
            b.lastMaterials = materials;
            if (Managed(b) && revenue > 0)
                sim.Log(LogKind.Money, b.name + " vendeu " + GameCalendar.Money(revenue) + " em produtos nesta semana" +
                    (b.lastCapacityUse > 1.05f ? " — a linha não deu conta de todos os pedidos." : "."));
        }

        // ------------------------------------------------------------------ the owner's decisions

        public double DevelopCost(ProductKindDef kind, ProductStandardDef std) =>
            Math.Round(sim.economy.Price(kind.price * std.price * kind.demand * std.demand * Products.developWeeksOfSales));

        public bool CanDevelop(BusinessState b, ProductKindDef kind, ProductStandardDef std, out string reason)
        {
            reason = "";
            if (!Managed(b) || !IsFactory(b)) { reason = "Você não é o dono da fábrica"; return false; }
            if (kind == null || std == null || sim.content.ProductKind(LineOf(b).id, kind.id) == null) { reason = "A fábrica não faz esse produto"; return false; }
            if (ActiveProducts(b).Count >= Products.maxProducts) { reason = "A fábrica já tem " + Products.maxProducts + " produtos: tire um de linha"; return false; }
            if (b.upgradeLevel < std.minUpgrade) { reason = "Precisa reformar a fábrica (padrão " + std.minUpgrade + ")"; return false; }
            foreach (var p in b.products)
                if (p.active && p.kind == kind.id && p.standard == std.id) { reason = "Já está no catálogo"; return false; }
            var acc = sim.GetAccount(b.accountId);
            if (acc == null || acc.balance < DevelopCost(kind, std)) { reason = "O caixa precisa de " + GameCalendar.MoneyShort(DevelopCost(kind, std)); return false; }
            return true;
        }

        /// <summary>Designs, tests and tools up a new product; it reaches the market a few days later.</summary>
        public ActionResult Develop(BusinessState b, ProductKindDef kind, ProductStandardDef std)
        {
            if (!CanDevelop(b, kind, std, out string reason)) return ActionResult.Fail(reason);
            double cost = DevelopCost(kind, std);
            if (!sim.economy.Transfer(b.accountId, Eco.worldAccountId, cost, "Desenvolvimento de produto")) return ActionResult.Fail("Caixa insuficiente.");
            b.weekCosts += cost;
            var p = NewProduct(b, LineOf(b), kind, std);
            p.launchDay = sim.Today + Products.developDays;
            sim.Log(LogKind.Career, b.name + " começou a desenvolver " + p.name + ". Chega ao mercado em " + Products.developDays + " dias.", true);
            return ActionResult.Ok(p.name + " entra em produção em " + Products.developDays + " dias.");
        }

        public double ImproveCost(ProductState p)
        {
            var k = KindOf(p); var s = StandardOf(p);
            return k == null || s == null ? 0 : Math.Round(DevelopCost(k, s) * 0.4 * (p.improvements + 1));
        }

        public bool CanImprove(BusinessState b, ProductState p, out string reason)
        {
            reason = "";
            if (!Managed(b) || !p.active) { reason = "Não é possível"; return false; }
            if (p.improvements >= MaxImprovements) { reason = "O produto já foi redesenhado " + MaxImprovements + " vezes"; return false; }
            var acc = sim.GetAccount(b.accountId);
            if (acc == null || acc.balance < ImproveCost(p)) { reason = "O caixa precisa de " + GameCalendar.MoneyShort(ImproveCost(p)); return false; }
            return true;
        }

        /// <summary>A redesign: better quality and the product is news again.</summary>
        public ActionResult Improve(BusinessState b, ProductState p)
        {
            if (!CanImprove(b, p, out string reason)) return ActionResult.Fail(reason);
            double cost = ImproveCost(p);
            if (!sim.economy.Transfer(b.accountId, Eco.worldAccountId, cost, "Redesenho: " + p.name)) return ActionResult.Fail("Caixa insuficiente.");
            b.weekCosts += cost;
            p.improvements++;
            p.refreshDay = sim.Today - 4 * GameCalendar.DaysPerWeek;   // back to the middle of the launch glow
            return ActionResult.Ok(p.name + " ficou melhor e voltou a chamar atenção.");
        }

        public ActionResult SetPrice(BusinessState b, ProductState p, int level)
        {
            if (!Managed(b)) return ActionResult.Fail("Você não é o dono.");
            p.priceLevel = Level(level, PriceSteps.Length);
            return ActionResult.Ok(p.name + ": " + GameCalendar.Money(UnitPrice(p)) + " a unidade.");
        }

        public ActionResult Discontinue(BusinessState b, ProductState p)
        {
            if (!Managed(b) || !p.active) return ActionResult.Fail("Não é possível.");
            p.active = false;
            if (p.totalUnits <= 0) b.products.Remove(p);
            sim.Log(LogKind.Career, b.name + " tirou " + p.name + " de linha.");
            return ActionResult.Ok(p.name + " saiu de linha.");
        }

        // ------------------------------------------------------------------ pages

        /// <summary>What anyone visiting the factory can read about what is made there.</summary>
        public List<string[]> Catalogue(BusinessState b)
        {
            var list = new List<string[]>();
            foreach (var p in b.products)
            {
                if (!p.active) continue;
                var s = StandardOf(p);
                list.Add(new[] { p.name, (s != null ? s.name : "") + " · " + GameCalendar.Money(UnitPrice(p)) + (Launched(p) ? "" : " · em desenvolvimento") });
            }
            return list;
        }

        void ProductionSection(UiPage page, BusinessState b)
        {
            var line = LineOf(b);
            page.Header("Produção — " + (line != null ? line.name : ""));
            double hours = LineHours(b);
            page.Row("Linha de produção", LineWorkers(b) + (LineWorkers(b) == 1 ? " operário" : " operários"), Math.Round(hours) + " horas por semana · reformas e mais operários aumentam");
            if (b.lastCapacityUse > 0) page.Stat("Uso da linha", b.lastCapacityUse, Math.Round(b.lastCapacityUse * 100) + "%");
            if (b.lastCapacityUse > 1.05f) page.Text("Os pedidos passaram do que a linha consegue fazer. Contrate operários, reforme a fábrica ou suba os preços.");
            page.Row("Produtos na última semana", GameCalendar.Money(b.lastProductRevenue), "Matéria-prima: " + GameCalendar.Money(b.lastMaterials));
            foreach (var product in b.products)
            {
                var p = product;
                if (!p.active) continue;
                string detail = !Launched(p)
                    ? "Em desenvolvimento · chega ao mercado em " + (p.launchDay - sim.Today) + " dias"
                    : Math.Round(p.lastUnits) + " unidades · " + GameCalendar.Money(p.lastRevenue) + " na última semana · " + GameCalendar.Money(UnitPrice(p)) + " cada";
                page.Button(p.name, detail, () => ProductPage(b, p));
            }
            int active = ActiveProducts(b).Count;
            page.Button("Criar um produto novo", active >= Products.maxProducts ? "Catálogo cheio (" + active + " de " + Products.maxProducts + ")" : "Escolha o que fabricar e em que padrão · " + active + " de " + Products.maxProducts,
                () => DevelopPage(b), active < Products.maxProducts);
        }

        UiPage ProductPage(BusinessState b, ProductState p)
        {
            var page = new UiPage { title = p.name };
            page.rebuild = () => Managed(b) && p.active ? ProductPage(b, p) : ManagePage(b);
            var s = StandardOf(p);
            page.Row("Padrão", s != null ? s.name : "", LineOf(b) != null ? LineOf(b).name : "");
            page.Stat("Qualidade", ProductQuality(b, p), Math.Round(ProductQuality(b, p) * 100).ToString());
            page.Stat("Novidade", (Novelty(p, sim.Today) - 0.7f) / 0.6f);
            double price = UnitPrice(p), cost = UnitCost(p);
            page.Row("Preço por unidade", GameCalendar.Money(price), "Matéria-prima: " + GameCalendar.Money(cost) + " · margem " + (price > 0 ? Math.Round((price - cost) / price * 100) : 0) + "%");
            if (!Launched(p)) page.Text("Em desenvolvimento: chega ao mercado em " + (p.launchDay - sim.Today) + " dias.");
            else
            {
                page.Row("Última semana", Math.Round(p.lastUnits) + " unidades", GameCalendar.Money(p.lastRevenue) + " em vendas");
                page.Row("Procura estimada", Math.Round(Demand(b, p, sim.Today)) + " unidades por semana", Math.Round(Demand(b, p, sim.Today) * UnitWork(p)) + " horas de linha");
                page.Row("Desde o lançamento", Math.Round(p.totalUnits) + " unidades", GameCalendar.MoneyShort(p.totalRevenue));
            }
            int lv = Level(p.priceLevel, PriceSteps.Length);
            page.Button("Preço: " + PriceNames[lv], "Mais caro vende menos e rende mais por unidade. Toque para mudar.", () => { SetPrice(b, p, (lv + 1) % PriceSteps.Length); return null; });
            bool can = CanImprove(b, p, out string why);
            page.Button("Redesenhar o produto (" + p.improvements + " de " + MaxImprovements + ")", can ? "Custa " + GameCalendar.MoneyShort(ImproveCost(p)) + " do caixa · mais qualidade e volta a ser novidade" : why,
                () => { sim.Notify(Improve(b, p).message); return null; }, can);
            page.Button("Tirar de linha", "Libera espaço no catálogo e horas da linha", () => { sim.Notify(Discontinue(b, p).message); return ManagePage(b); });
            return page;
        }

        UiPage DevelopPage(BusinessState b)
        {
            var page = new UiPage { title = "Novo produto — " + b.name };
            page.rebuild = () => Managed(b) ? DevelopPage(b) : sim.phone.Open("empresas");
            var line = LineOf(b);
            if (line == null) return page;
            page.Text("O desenvolvimento sai do caixa da fábrica e leva " + Products.developDays + " dias. Depois o produto vende toda semana, até onde a linha der conta.");
            foreach (var kind in line.kinds)
            {
                page.Header(kind.name);
                foreach (var standard in Products.standards)
                {
                    var k = kind; var s = standard;
                    bool can = CanDevelop(b, k, s, out string why);
                    double price = MathUtil.Round2(k.price * s.price * Eco.priceIndex);
                    page.Button(s.name + " — " + GameCalendar.Money(price) + " a unidade",
                        can ? "Desenvolver custa " + GameCalendar.MoneyShort(DevelopCost(k, s)) + " · cerca de " + Math.Round(k.demand * s.demand) + " unidades por semana" : why,
                        () => { sim.Notify(Develop(b, k, s).message); return ManagePage(b); }, can);
                }
            }
            return page;
        }
    }
}
