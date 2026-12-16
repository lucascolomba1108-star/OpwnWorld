using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Someone the owner may hire for a vacancy.</summary>
    public class Candidate
    {
        public CharacterState person;
        public ProfessionDef profession;
        public float score;          // how well they would do the job, 0..100
        public double salary;        // weekly pay they would get
        public bool employed;        // would leave another job for this one
    }

    /// <summary>
    /// Running a business the player owns: who works there, how much they are paid, publicity, renovations and the
    /// cash that stays in the till. A well-staffed, well-paid team sells more; a neglected one loses customers.
    /// </summary>
    public partial class BusinessSystem
    {
        public static readonly float[] WageOptions = { 0.9f, 1f, 1.1f, 1.25f };
        public static readonly string[] WageNames = { "Abaixo do mercado", "Salário de mercado", "Acima do mercado", "Os melhores salários" };
        public static readonly float[] MarketingCost = { 0f, 0.03f, 0.06f, 0.10f };    // share of the week's revenue
        public static readonly float[] MarketingBoost = { 0f, 0.09f, 0.15f, 0.20f };   // extra customers
        public static readonly string[] MarketingNames = { "Sem divulgação", "Panfletos e redes", "Anúncios na cidade", "Campanha grande" };
        public static readonly float[] PayoutOptions = { 0.3f, 0.5f, 0.7f, 1f };
        public const int MaxUpgrade = 3, MaxExtraSlots = 2;
        public const float UpgradeBoost = 0.10f;

        /// <summary>True when the player owns and therefore runs this business.</summary>
        public bool Managed(BusinessState b) => b != null && b.ownerId == sim.Player.id;

        // ------------------------------------------------------------------ staff

        public int Slots(BusinessState b, JobSlotDef slot) =>
            slot.slots + (b.extraSlots.TryGetValue(slot.profession, out int extra) ? extra : 0);

        public int CountIn(BusinessState b, string professionId)
        {
            int n = 0;
            foreach (var id in b.employeeIds) { var e = sim.GetCharacter(id); if (e != null && e.alive && e.job != null && e.job.professionId == professionId) n++; }
            return n;
        }

        public List<CharacterState> Staff(BusinessState b)
        {
            var list = new List<CharacterState>();
            foreach (var id in b.employeeIds)
            {
                var e = sim.GetCharacter(id);
                if (e != null && e.alive && e.job != null && e != sim.Player) list.Add(e);
            }
            return list;
        }

        public int Vacancies(BusinessState b)
        {
            var type = sim.content.TypeOf(b.placeId);
            int n = 0;
            if (type != null) foreach (var slot in type.jobs) n += Math.Max(0, Slots(b, slot) - CountIn(b, slot.profession));
            return n;
        }

        /// <summary>How much of its potential the business sells with the team it has: empty posts cost sales, extra hands add some.</summary>
        public float StaffFactor(BusinessState b)
        {
            var type = sim.content.TypeOf(b.placeId);
            if (type == null) return 1f;
            int baseSlots = 0, staffedBase = 0, extra = 0;
            foreach (var slot in type.jobs)
            {
                var prof = sim.content.professions[slot.profession];
                if (prof.selfEmployed) continue;
                int n = CountIn(b, slot.profession);
                baseSlots += slot.slots;
                staffedBase += Math.Min(n, slot.slots);
                extra += Math.Max(0, n - slot.slots);
            }
            if (baseSlots == 0) return 1f;
            return 0.5f + 0.5f * staffedBase / baseSlots + Math.Min(0.25f, extra * 0.06f);
        }

        /// <summary>Customers a managed business attracts compared with an ordinary one of the same kind.</summary>
        public float DemandFactor(BusinessState b) =>
            StaffFactor(b) * (1f + MarketingBoost[Level(b.marketing, MarketingBoost.Length)]) * (1f + UpgradeBoost * b.upgradeLevel);

        static int Level(int v, int count) => Math.Max(0, Math.Min(count - 1, v));

        float AveragePerformance(BusinessState b)
        {
            var staff = Staff(b);
            if (staff.Count == 0) return 0;
            float sum = 0;
            foreach (var e in staff) sum += e.job.performance;
            return sum / staff.Count;
        }

        /// <summary>People who could fill the open posts, best first (at most <paramref name="perPost"/> for each profession).</summary>
        public List<Candidate> Candidates(BusinessState b, int perPost = 4)
        {
            var result = new List<Candidate>();
            var type = sim.content.TypeOf(b.placeId);
            if (type == null) return result;
            long day = sim.Today;
            string city = sim.world.DistrictOf(b.placeId);
            foreach (var slot in type.jobs)
            {
                var prof = sim.content.professions[slot.profession];
                if (prof.selfEmployed || CountIn(b, prof.id) >= Slots(b, slot)) continue;
                double offer = Math.Round(sim.economy.Wage(prof.levels[0].salary) * b.wageFactor);
                var found = new List<Candidate>();
                foreach (var c in sim.state.characters)
                {
                    if (!c.alive || c == sim.Player || c.retired) continue;
                    int age = c.AgeYears(day);
                    if (age < 16 || age >= 60) continue;   // close to retirement nobody changes jobs
                    string lives = sim.world.DistrictOf(c.homePlaceId);
                    if (city != null && lives != null && lives != city) continue;   // nobody commutes to another city every day
                    if (c.job != null && (c.job.businessId == b.id || sim.career.WeeklyGross(c) >= offer)) continue;
                    if (!sim.career.CheckRequirements(c, prof, out _, out bool apprentice) || apprentice) continue;
                    found.Add(new Candidate { person = c, profession = prof, score = sim.career.InterviewScore(c, prof), salary = offer, employed = c.job != null });
                }
                found.Sort((x, y) => y.score.CompareTo(x.score));
                for (int i = 0; i < found.Count && i < perPost; i++) result.Add(found[i]);
            }
            return result;
        }

        public ActionResult HireFor(BusinessState b, CharacterState c, ProfessionDef prof)
        {
            if (!Managed(b)) return ActionResult.Fail("Você não é o dono.");
            var type = sim.content.TypeOf(b.placeId);
            JobSlotDef slot = null;
            if (type != null) foreach (var s in type.jobs) if (s.profession == prof.id) slot = s;
            if (slot == null || CountIn(b, prof.id) >= Slots(b, slot)) return ActionResult.Fail("Não há vaga para esse cargo.");
            if (c == null || !c.alive || c.retired || !sim.career.CheckRequirements(c, prof, out _, out bool apprentice) || apprentice) return ActionResult.Fail("A pessoa não pode assumir o cargo.");
            sim.career.Hire(c, b, prof, 0, false, false);
            sim.npcs.Notable(c, "foi contratado(a) como " + prof.levels[0].title + " em " + b.name);
            sim.Log(LogKind.Career, "Você contratou " + c.FullName + " como " + prof.levels[0].title + " em " + b.name + ".");
            return ActionResult.Ok(c.firstName + " começa a trabalhar em " + b.name + ".");
        }

        /// <summary>Lets an employee go, paying one week of salary as severance out of the till.</summary>
        public ActionResult Dismiss(BusinessState b, CharacterState c)
        {
            if (!Managed(b) || c?.job == null || c.job.businessId != b.id) return ActionResult.Fail("Não é possível demitir.");
            double severance = sim.economy.TransferUpTo(b.accountId, c.accountId, sim.career.WeeklyGross(c), "Rescisão: " + b.name);
            b.weekCosts += severance;
            string title = sim.career.Title(c);
            sim.career.Fire(c, "Decisão do proprietário.");
            var rel = sim.Player.GetRelationship(c.id);
            if (rel != null) sim.relationships.Converse(c, -15f, "você o(a) demitiu");
            foreach (var other in Staff(b)) other.job.performance = MathUtil.Clamp100(other.job.performance - 2);
            sim.Log(LogKind.Career, "Você demitiu " + c.FullName + " (" + title + ") de " + b.name + ". Rescisão paga: " + GameCalendar.Money(severance) + ".");
            return ActionResult.Ok(c.firstName + " foi desligado(a).");
        }

        public bool CanPromote(CharacterState c, out int nextLevel)
        {
            nextLevel = -1;
            var prof = sim.career.Prof(c);
            if (prof == null || c.job == null) return false;
            var options = sim.career.NextLevels(prof, Math.Min(c.job.level, prof.levels.Count - 1));
            if (options.Count == 0) return false;
            nextLevel = options[0];
            return true;
        }

        public ActionResult Promote(BusinessState b, CharacterState c)
        {
            if (!Managed(b) || c?.job == null || c.job.businessId != b.id || !CanPromote(c, out int next)) return ActionResult.Fail("Não há cargo acima.");
            var prof = sim.career.Prof(c);
            c.job.level = next;
            c.job.monthsInLevel = 0;
            c.job.performance = MathUtil.Clamp100(c.job.performance + 8);
            if (sim.Player.GetRelationship(c.id) != null) sim.relationships.Converse(c, 6f, "você o(a) promoveu");
            sim.npcs.Notable(c, "foi promovido(a) a " + prof.levels[next].title);
            sim.Log(LogKind.Career, "Você promoveu " + c.FullName + " a " + prof.levels[next].title + ".");
            return ActionResult.Ok(c.firstName + " agora é " + prof.levels[next].title + ".");
        }

        /// <summary>A bonus of half a week of salary: a quick lift in the employee's effort.</summary>
        public ActionResult Bonus(BusinessState b, CharacterState c)
        {
            if (!Managed(b) || c?.job == null || c.job.businessId != b.id) return ActionResult.Fail("Não é possível.");
            double amount = Math.Round(sim.career.WeeklyGross(c) * 0.5);
            if (amount <= 0 || !sim.economy.Transfer(b.accountId, c.accountId, amount, "Bônus: " + b.name)) return ActionResult.Fail("O caixa da empresa não cobre o bônus.");
            b.weekCosts += amount;
            c.job.performance = MathUtil.Clamp100(c.job.performance + 10);
            if (sim.Player.GetRelationship(c.id) != null) sim.relationships.Converse(c, 4f, "recebeu um bônus");
            return ActionResult.Ok(c.firstName + " recebeu " + GameCalendar.Money(amount) + " de bônus.");
        }

        // ------------------------------------------------------------------ investment and cash

        public double ExtraSlotCost(BusinessState b)
        {
            var type = sim.content.TypeOf(b.placeId);
            return Math.Round(sim.economy.Price((type != null ? type.startCash : 1000) * 0.15));
        }

        public bool CanAddSlot(BusinessState b, string professionId, out string reason)
        {
            reason = "";
            if (!Managed(b)) { reason = "Você não é o dono"; return false; }
            if ((b.extraSlots.TryGetValue(professionId, out int extra) ? extra : 0) >= MaxExtraSlots) { reason = "Equipe no tamanho máximo"; return false; }
            var acc = sim.GetAccount(b.accountId);
            if (acc == null || acc.balance < ExtraSlotCost(b)) { reason = "O caixa precisa de " + GameCalendar.MoneyShort(ExtraSlotCost(b)); return false; }
            return true;
        }

        /// <summary>Opens one more post of a profession (equipment and space paid out of the till).</summary>
        public ActionResult AddSlot(BusinessState b, string professionId)
        {
            if (!CanAddSlot(b, professionId, out string reason)) return ActionResult.Fail(reason);
            double cost = ExtraSlotCost(b);
            if (!sim.economy.Transfer(b.accountId, Eco.worldAccountId, cost, "Ampliação da equipe")) return ActionResult.Fail("Caixa insuficiente.");
            b.weekCosts += cost;
            b.extraSlots[professionId] = (b.extraSlots.TryGetValue(professionId, out int extra) ? extra : 0) + 1;
            return ActionResult.Ok("Nova vaga aberta em " + b.name + ".");
        }

        public double UpgradeCost(BusinessState b)
        {
            var type = sim.content.TypeOf(b.placeId);
            return Math.Round(sim.economy.Price((type != null ? type.startCash : 1000) * 0.5 * (b.upgradeLevel + 1)));
        }

        public bool CanUpgrade(BusinessState b, out string reason)
        {
            reason = "";
            if (!Managed(b)) { reason = "Você não é o dono"; return false; }
            if (b.upgradeLevel >= MaxUpgrade) { reason = "Já está no melhor padrão"; return false; }
            var acc = sim.GetAccount(b.accountId);
            if (acc == null || acc.balance < UpgradeCost(b)) { reason = "O caixa precisa de " + GameCalendar.MoneyShort(UpgradeCost(b)); return false; }
            return true;
        }

        /// <summary>A renovation paid out of the till: permanently more customers.</summary>
        public ActionResult Upgrade(BusinessState b)
        {
            if (!CanUpgrade(b, out string reason)) return ActionResult.Fail(reason);
            double cost = UpgradeCost(b);
            if (!sim.economy.Transfer(b.accountId, Eco.worldAccountId, cost, "Reforma: " + b.name)) return ActionResult.Fail("Caixa insuficiente.");
            b.weekCosts += cost;
            b.upgradeLevel++;
            b.quality = MathUtil.Clamp(b.quality + 0.05f, 0.6f, 1.5f);
            sim.Log(LogKind.Career, "Você reformou " + b.name + " (padrão " + b.upgradeLevel + " de " + MaxUpgrade + ").", true);
            return ActionResult.Ok("Reforma concluída: mais clientes daqui para a frente.");
        }

        /// <summary>The owner puts personal money into the till.</summary>
        public ActionResult Deposit(BusinessState b, double amount)
        {
            if (!Managed(b) || amount <= 0) return ActionResult.Fail("Não é possível.");
            if (!sim.economy.Transfer(sim.Player.accountId, b.accountId, amount, "Aporte em " + b.name)) return ActionResult.Fail("Dinheiro insuficiente.");
            return ActionResult.Ok("Você colocou " + GameCalendar.Money(amount) + " no caixa de " + b.name + ".");
        }

        /// <summary>What can leave the till without putting the next payroll at risk.</summary>
        public double Withdrawable(BusinessState b)
        {
            var acc = sim.GetAccount(b.accountId);
            return acc == null ? 0 : Math.Max(0, Math.Floor(acc.balance - WageBill(b) * 1.5));
        }

        public ActionResult Withdraw(BusinessState b, double amount)
        {
            if (!Managed(b) || amount <= 0) return ActionResult.Fail("Não é possível.");
            amount = Math.Min(amount, Withdrawable(b));
            if (amount <= 0 || !sim.economy.Transfer(b.accountId, sim.Player.accountId, amount, "Retirada de " + b.name)) return ActionResult.Fail("O caixa precisa cobrir a folha de pagamento.");
            return ActionResult.Ok("Você retirou " + GameCalendar.Money(amount) + " do caixa.");
        }

        public double SalePrice(BusinessState b) => Math.Round(Valuation(b) * 0.9);

        /// <summary>Sells the business to outside investors for a little under its valuation.</summary>
        public ActionResult Sell(BusinessState b)
        {
            if (!Managed(b)) return ActionResult.Fail("Você não é o dono.");
            double price = SalePrice(b);
            if (!sim.economy.Transfer(Eco.worldAccountId, sim.Player.accountId, price, "Venda: " + b.name)) return ActionResult.Fail("A venda não foi concluída.");
            b.ownerId = "corp";
            b.manualHiring = false; b.wageFactor = 1f; b.marketing = 0; b.payoutShare = 0.7f;
            sim.career.StopOwning(b);
            sim.Log(LogKind.Career, "Você vendeu " + b.name + " por " + GameCalendar.Money(price) + ".", true);
            return ActionResult.Ok("Negócio vendido por " + GameCalendar.Money(price) + ".");
        }

        // ------------------------------------------------------------------ weekly settlement of a managed business

        /// <summary>Publicity bought for the week, as a share of what was sold.</summary>
        void PayMarketing(BusinessState b)
        {
            b.lastMarketing = 0;
            int level = Level(b.marketing, MarketingCost.Length);
            if (!Managed(b) || level == 0) return;
            b.lastMarketing = sim.economy.TransferUpTo(b.accountId, Eco.worldAccountId, Math.Round(b.weekRevenue * MarketingCost[level]), "Publicidade");
            b.weekCosts += b.lastMarketing;
        }

        /// <summary>The team reacts to how it is paid and led: effort, resignations and the reputation of the place.</summary>
        void TeamWeek(BusinessState b)
        {
            var staff = Staff(b);
            foreach (var e in staff)
            {
                e.job.performance = MathUtil.Clamp100(e.job.performance + (b.wageFactor - 1f) * 30f);
                if (b.wageFactor < 1f && sim.Rng.Chance(0.10f))
                {
                    string title = sim.career.Title(e);
                    sim.career.Quit(e);
                    sim.Log(LogKind.Career, e.FullName + " (" + title + ") pediu demissão de " + b.name + ": o salário estava abaixo do mercado.", true);
                }
            }
            // With automatic hiring the place recruits by itself: about every other week the best candidate is taken on.
            if (!b.manualHiring && Vacancies(b) > 0 && sim.Rng.Chance(0.5f))
            {
                var found = Candidates(b, 1);
                if (found.Count > 0)
                {
                    var pick = found[0];
                    sim.career.Hire(pick.person, b, pick.profession, 0, false, false);
                    sim.npcs.Notable(pick.person, "foi contratado(a) como " + pick.profession.levels[0].title + " em " + b.name);
                    sim.Log(LogKind.Career, b.name + " contratou " + pick.person.FullName + " como " + pick.profession.levels[0].title + ".");
                    staff = Staff(b);
                }
            }
            float target = staff.Count == 0 ? 0.7f : MathUtil.Clamp(0.7f + AveragePerformance(b) / 100f * 0.6f + (b.wageFactor - 1f) * 0.4f, 0.6f, 1.5f);
            b.quality = MathUtil.Lerp(b.quality, target, 0.15f);
        }

        // ------------------------------------------------------------------ phone pages

        public UiPage ManagePage(BusinessState b)
        {
            var page = new UiPage { title = b.name };
            page.rebuild = () => Managed(b) ? ManagePage(b) : sim.phone.Open("empresas");
            var type = sim.content.TypeOf(b.placeId);
            var acc = sim.GetAccount(b.accountId);
            page.Header("Resultado da última semana");
            page.Row("Receita", GameCalendar.Money(b.lastRevenue));
            page.Row("Custos", GameCalendar.Money(b.lastCosts), b.lastMarketing > 0 ? "Inclui " + GameCalendar.Money(b.lastMarketing) + " de publicidade" : "Salários, fornecedores e impostos");
            page.Row("Lucro", GameCalendar.Money(b.lastProfit), Math.Round(b.payoutShare * 100) + "% do lucro vai para você");
            page.Row("Caixa da empresa", GameCalendar.Money(acc != null ? acc.balance : 0), "Folha semanal: " + GameCalendar.Money(WageBill(b)));
            page.Row("Valor estimado", GameCalendar.MoneyShort(Valuation(b)));
            page.Stat("Qualidade", (b.quality - 0.6f) / 0.9f);
            page.Stat("Movimento", DemandFactor(b) / 1.8f, Math.Round(DemandFactor(b) * 100) + "%");
            CompetitionRows(page, b);
            PricingSection(page, b);

            page.Header("Equipe");
            var staff = Staff(b);
            if (staff.Count == 0) page.Text("Ninguém trabalha aqui. Sem equipe, o movimento cai pela metade.");
            foreach (var e in staff)
            {
                var emp = e;
                page.Button(emp.FullName + " — " + sim.career.Title(emp), GameCalendar.Money(sim.career.WeeklyGross(emp)) + " por semana · desempenho " + Math.Round(emp.job.performance), () => EmployeePage(b, emp));
            }
            int vacancies = Vacancies(b);
            page.Button("Contratar" + (vacancies > 0 ? " (" + vacancies + (vacancies == 1 ? " vaga)" : " vagas)") : ""), vacancies > 0 ? "Ver candidatos" : "Não há vagas abertas", () => HirePage(b), vacancies > 0);
            page.Button("Contratação: " + (b.manualHiring ? "só você contrata" : "automática"), b.manualHiring ? "As vagas esperam a sua escolha" : "A empresa recruta sozinha o melhor candidato disponível", () => { b.manualHiring = !b.manualHiring; return null; });
            if (type != null)
                foreach (var slot in type.jobs)
                {
                    var prof = sim.content.professions[slot.profession];
                    if (prof.selfEmployed) continue;
                    string pid = prof.id;
                    bool can = CanAddSlot(b, pid, out string why);
                    page.Button("Abrir vaga: " + prof.levels[0].title, can ? CountIn(b, pid) + " de " + Slots(b, slot) + " · custa " + GameCalendar.MoneyShort(ExtraSlotCost(b)) + " do caixa" : why, () => { sim.Notify(AddSlot(b, pid).message); return null; }, can);
                }

            if (IsFactory(b)) ProductionSection(page, b);

            page.Header("Gestão");
            int w = Array.IndexOf(WageOptions, b.wageFactor); if (w < 0) w = 1;
            page.Button("Salários: " + WageNames[w], "Pagar mais melhora o desempenho; pagar menos faz gente sair. Toque para mudar.", () => { b.wageFactor = WageOptions[(w + 1) % WageOptions.Length]; return null; });
            int m = Level(b.marketing, MarketingNames.Length);
            page.Button("Divulgação: " + MarketingNames[m], m == 0 ? "Toque para investir em publicidade" : "Custa " + Math.Round(MarketingCost[m] * 100) + "% da receita · +" + Math.Round(MarketingBoost[m] * 100) + "% de clientes", () => { b.marketing = (m + 1) % MarketingNames.Length; return null; });
            int po = Array.IndexOf(PayoutOptions, b.payoutShare); if (po < 0) po = 2;
            page.Button("Distribuição de lucro: " + Math.Round(PayoutOptions[po] * 100) + "%", "O restante fica no caixa para investir. Toque para mudar.", () => { b.payoutShare = PayoutOptions[(po + 1) % PayoutOptions.Length]; return null; });
            bool canUp = CanUpgrade(b, out string upWhy);
            page.Button("Reformar (padrão " + b.upgradeLevel + " de " + MaxUpgrade + ")", canUp ? "Custa " + GameCalendar.MoneyShort(UpgradeCost(b)) + " do caixa · +" + Math.Round(UpgradeBoost * 100) + "% de clientes para sempre" : upWhy, () => { sim.Notify(Upgrade(b).message); return null; }, canUp);

            page.Header("Caixa");
            double step = Math.Max(50, Math.Round(sim.economy.Price(200)));
            page.Button("Colocar " + GameCalendar.Money(step) + " no caixa", "Do seu dinheiro para a empresa", () => { sim.Notify(Deposit(b, step).message); return null; }, sim.PlayerMoney >= step);
            double free = Withdrawable(b);
            page.Button("Retirar " + GameCalendar.Money(Math.Min(step, free)), free > 0 ? "Disponível sem comprometer a folha: " + GameCalendar.Money(free) : "O caixa precisa cobrir a folha de pagamento", () => { sim.Notify(Withdraw(b, step).message); return null; }, free > 0);
            page.Button("Vender o negócio", "Investidores pagam " + GameCalendar.MoneyShort(SalePrice(b)), () => SellPage(b));
            return page;
        }

        UiPage EmployeePage(BusinessState b, CharacterState e)
        {
            var page = new UiPage { title = e.FullName };
            page.rebuild = () => e.job != null && e.job.businessId == b.id && Managed(b) ? EmployeePage(b, e) : ManagePage(b);
            var prof = sim.career.Prof(e);
            page.Row("Cargo", sim.career.Title(e), e.AgeYears(sim.Today) + " anos");
            page.Row("Salário", GameCalendar.Money(sim.career.WeeklyGross(e)) + " por semana");
            page.Stat("Desempenho", e.job.performance / 100f, Math.Round(e.job.performance).ToString());
            if (prof != null) page.Row("Experiência", Math.Round(sim.career.EffectiveExperience(e, prof)) + " meses");
            bool canPromote = CanPromote(e, out int next);
            page.Button("Promover", canPromote ? "Novo cargo: " + prof.levels[next].title + " · salário maior" : "Não há cargo acima", () => { sim.Notify(Promote(b, e).message); return null; }, canPromote);
            double bonus = Math.Round(sim.career.WeeklyGross(e) * 0.5);
            var acc = sim.GetAccount(b.accountId);
            page.Button("Dar bônus de " + GameCalendar.Money(bonus), "Sai do caixa da empresa · melhora o desempenho", () => { sim.Notify(Bonus(b, e).message); return null; }, acc != null && acc.balance >= bonus && bonus > 0);
            page.Button("Demitir", "Rescisão de uma semana de salário", () => { sim.Notify(Dismiss(b, e).message); return null; });
            return page;
        }

        UiPage HirePage(BusinessState b)
        {
            var page = new UiPage { title = "Contratar — " + b.name };
            page.rebuild = () => Managed(b) ? HirePage(b) : sim.phone.Open("empresas");
            var list = Candidates(b);
            if (list.Count == 0) page.Text(Vacancies(b) == 0 ? "Não há vagas abertas." : "Ninguém qualificado está disponível agora. Salários maiores atraem quem já tem emprego.");
            string lastProf = null;
            foreach (var cand in list)
            {
                var c = cand;
                if (c.profession.id != lastProf) { page.Header(c.profession.levels[0].title + " — " + GameCalendar.Money(c.salary) + " por semana"); lastProf = c.profession.id; }
                page.Button(c.person.FullName + ", " + c.person.AgeYears(sim.Today) + " anos", "Avaliação " + Math.Round(c.score) + (c.employed ? " · hoje é " + sim.career.Title(c.person) : " · sem emprego"), () => { sim.Notify(HireFor(b, c.person, c.profession).message); return null; });
            }
            return page;
        }

        UiPage SellPage(BusinessState b)
        {
            var page = new UiPage { title = "Vender " + b.name };
            page.rebuild = () => Managed(b) ? SellPage(b) : sim.phone.Open("empresas");
            page.Text("Investidores de fora pagam " + GameCalendar.Money(SalePrice(b)) + " pelo negócio, com o caixa e a equipe. A venda não pode ser desfeita.");
            page.Button("Confirmar a venda", "Você recebe " + GameCalendar.Money(SalePrice(b)), () => { sim.Notify(Sell(b).message); return null; });
            return page;
        }
    }
}
