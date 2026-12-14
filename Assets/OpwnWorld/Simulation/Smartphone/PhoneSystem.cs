using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class PhoneAppView
    {
        public PhoneAppDef def;
        public bool unlocked;
        public string lockReason = "";
        public int badge;
    }

    /// <summary>
    /// The in-game smartphone: the main management interface. Apps unlock with age and possessions; each app is a page
    /// builder over simulation state, rendered by a single generic view on the Unity side.
    /// </summary>
    public class PhoneSystem
    {
        readonly Simulation sim;
        readonly Dictionary<string, Func<UiPage>> builders = new Dictionary<string, Func<UiPage>>();

        public PhoneSystem(Simulation sim)
        {
            this.sim = sim;
            builders["banco"] = Bank;
            builders["mensagens"] = Messages;
            builders["empregos"] = Jobs;
            builders["educacao"] = Education;
            builders["saude"] = Health;
            builders["noticias"] = News;
            builders["agenda"] = Agenda;
            builders["social"] = Social;
            builders["imoveis"] = Housing;
            builders["empresas"] = Businesses;
        }

        PhoneState Phone => sim.state.phone;

        public List<PhoneAppView> GetApps()
        {
            var list = new List<PhoneAppView>();
            int age = sim.PlayerAge;
            foreach (var def in sim.content.apps)
            {
                var v = new PhoneAppView { def = def, unlocked = true };
                if (def.soon || !builders.ContainsKey(def.id)) { v.unlocked = false; v.lockReason = "Em breve"; }
                else if (age < def.minAge) { v.unlocked = false; v.lockReason = "Aos " + def.minAge + " anos"; }
                else if (def.requiresItem != "" && !sim.Player.HasItem(def.requiresItem))
                {
                    v.unlocked = false;
                    v.lockReason = "Requer " + (sim.content.items.TryGetValue(def.requiresItem, out var it) ? it.name.ToLowerInvariant() : def.requiresItem);
                }
                if (def.id == "mensagens") foreach (var m in Phone.messages) if (!m.read) v.badge++;
                list.Add(v);
            }
            return list;
        }

        public UiPage Open(string appId)
        {
            if (!builders.TryGetValue(appId, out var build)) return null;
            var page = build();
            page.rebuild = build;
            return page;
        }

        public void AddMessage(CharacterState from, string text)
        {
            Phone.messages.Add(new PhoneMessage { day = sim.Today, fromId = from != null ? from.id : "", from = from != null ? from.firstName : "Sistema", text = text });
            if (Phone.messages.Count > 60) Phone.messages.RemoveAt(0);
        }

        public void AddNews(string title, string body)
        {
            Phone.news.Add(new NewsItem { day = sim.Today, title = title, body = body });
            if (Phone.news.Count > 40) Phone.news.RemoveAt(0);
        }

        public void MonthTick(long day)
        {
            // Followers drift away from inactive profiles.
            var meta = sim.state.meta;
            if (meta.Stat("followers") > 0 && meta.Stat("postedThisMonth") <= 0) meta.stats["followers"] = (float)Math.Floor(meta.Stat("followers") * 0.97f);
            meta.stats["postedThisMonth"] = 0;
        }

        // ------------------------------------------------------------------ apps

        UiPage Bank()
        {
            var p = sim.Player;
            var acc = sim.AccountOf(p);
            var page = new UiPage { title = "Banco", subtitle = sim.PlayerAge < 18 ? "Conta Jovem" : "Conta Corrente" };
            page.Row("Saldo disponível", GameCalendar.Money(acc.balance));
            page.Row("Poupança", GameCalendar.Money(acc.savings), "Rende " + EconomySystem.Pct(sim.economy.SavingsYearlyYield) + " ao ano");
            page.Row("Patrimônio total", GameCalendar.Money(sim.economy.NetWorth(p)));
            page.Header("Poupança");
            foreach (double v in new[] { 50.0, 500.0, 5000.0 })
            {
                double amount = v;
                page.Button("Guardar " + GameCalendar.Money(amount), "", () => { sim.economy.Deposit(amount); return null; }, acc.balance >= amount);
            }
            page.Button("Guardar tudo", "", () => { sim.economy.Deposit(Math.Floor(acc.balance)); return null; }, acc.balance >= 1);
            page.Button("Resgatar tudo", "", () => { sim.economy.Withdraw(acc.savings); return null; }, acc.savings > 0);
            page.Header("Orçamento mensal");
            var meta = sim.state.meta;
            page.Text("Todo mês, parte do que você ganha sai sozinha para o seu dia a dia. Um padrão de vida apertado economiza, mas pesa no bem-estar.");
            page.Button("Padrão de vida: " + EconomySystem.LifestyleNames[Math.Max(0, Math.Min(2, meta.lifestyle))],
                Math.Round(sim.economy.LifestyleShare(meta.lifestyle) * 100) + "% da renda em gastos pessoais. Toque para mudar.",
                () => { meta.lifestyle = (meta.lifestyle + 1) % 3; return null; });
            if (sim.PlayerIsDependent && sim.PlayerAge >= 14)
            {
                page.Button("Ajuda em casa: " + Math.Round(meta.homeShare * 100) + "% da renda",
                    "Sua família conta com você. Toque para mudar.",
                    () =>
                    {
                        var opts = EconomySystem.HomeShareOptions;
                        int i = 0;
                        for (int k = 0; k < opts.Length; k++) if (Math.Abs(opts[k] - meta.homeShare) < 0.01f) i = k;
                        meta.homeShare = opts[(i + 1) % opts.Length];
                        return null;
                    });
            }
            page.Header("Extrato");
            if (acc.statement.Count == 0) page.Text("Nenhuma movimentação ainda.");
            for (int i = acc.statement.Count - 1; i >= 0 && i >= acc.statement.Count - 15; i--)
            {
                var t = acc.statement[i];
                page.Row(t.memo, (t.amount >= 0 ? "+" : "−") + GameCalendar.Money(Math.Abs(t.amount)), GameCalendar.FormatDay(t.day));
            }
            return page;
        }

        UiPage Messages()
        {
            var p = sim.Player;
            var page = new UiPage { title = "Mensagens" };
            page.Header("Recebidas");
            if (Phone.messages.Count == 0) page.Text("Nenhuma mensagem.");
            for (int i = Phone.messages.Count - 1; i >= 0 && i >= Phone.messages.Count - 12; i--)
            {
                var m = Phone.messages[i];
                page.Row(m.from, GameCalendar.FormatDay(m.day), m.text);
                m.read = true;
            }
            page.Header("Contatos");
            var rels = new List<Relationship>(p.relationships);
            rels.Sort((a, b) => b.affinity.CompareTo(a.affinity));
            foreach (var r in rels)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(sim.Today) < 8) continue;
                var person = npc;
                var rel = r;
                string key = "msg:" + person.id;
                bool cooled = sim.state.meta.cooldowns.TryGetValue(key, out long until) && until > sim.Today;
                page.Button(person.FullName, RelationshipSystem.KindLabel(rel.kind) + " · afinidade " + rel.affinity.ToString("0") + (cooled ? " · já conversaram hoje" : " · mandar mensagem (5 min)"), () =>
                {
                    sim.state.meta.cooldowns[key] = sim.Today + 1;
                    sim.time.Advance(5);
                    sim.relationships.Adjust("npc", person.id, 1.2f);
                    sim.Notify(person.firstName + " respondeu sua mensagem.");
                    return null;
                }, !cooled);
            }
            return page;
        }

        UiPage Jobs()
        {
            var p = sim.Player;
            var page = new UiPage { title = "Empregos" };
            if (p.job != null)
            {
                var prof = sim.career.Prof(p);
                page.Header("Seu trabalho");
                var biz = sim.GetBusiness(p.job.businessId);
                page.Row(sim.career.Title(p), prof.selfEmployed ? "" : GameCalendar.Money(sim.career.MonthlyGross(p)) + "/mês", biz != null ? biz.name : "Por conta própria");
                if (!prof.selfEmployed)
                {
                    page.Stat("Desempenho", p.job.performance / 100f, p.job.performance.ToString("0"));
                    page.Row("Presença no mês", p.job.monthWorked + "/" + p.job.monthWorkdays + " dias", p.job.partTime ? "Meio período (13h–17h)" : "Período integral (8h–17h)");
                    if (p.job.level < prof.levels.Count - 1 && !p.job.apprentice)
                    {
                        var next = prof.levels[p.job.level + 1];
                        float exp = p.experience.TryGetValue(prof.id, out var e) ? e : 0;
                        page.Row("Próximo cargo", next.title, "Exige " + next.minExperience.ToString("0") + " meses de experiência (você: " + exp.ToString("0") + "), "
                            + sim.content.SkillName(prof.mainSkill) + " " + next.minSkill.ToString("0") + " (você: " + p.Skill(prof.mainSkill).ToString("0") + ") e desempenho 60+");
                    }
                    page.Button("Pedir demissão", "Você deixa o cargo imediatamente", () => { sim.career.Quit(p); return null; });
                }
            }
            string pension = GameCalendar.Money(sim.economy.Wage(sim.content.economy.pension));
            if (p.retired)
            {
                page.Header("Aposentadoria");
                page.Row("Aposentado", pension + "/mês", "Paga pelo governo todo mês. Aceitar um emprego suspende o benefício.");
            }
            else if (sim.career.CanRetire(p))
            {
                page.Header("Aposentadoria");
                page.Button("Pedir aposentadoria", "Você para de trabalhar e passa a receber " + pension + " por mês", () => { sim.career.Retire(p); return null; });
            }
            page.Header("Vagas abertas");
            var openings = sim.career.GetOpenings(p);
            if (openings.Count == 0) page.Text("Nenhuma vaga no momento. O mercado muda a cada mês.");
            foreach (var o in openings)
            {
                var opening = o;
                string where = o.placeName + (sim.world.IsOnMap(sim.GetBusiness(o.businessId).placeId) ? "" : " (Centro)");
                page.Button(o.title + " — " + GameCalendar.Money(o.salary) + "/mês", o.eligible ? where + " · " + (o.partTime ? "meio período" : "integral") + " · candidatar-se (1 h)" : where + " · " + o.reason, () =>
                {
                    var r = sim.career.Apply(opening);
                    sim.Notify(r.message);
                    return null;
                }, o.eligible);
            }
            return page;
        }

        UiPage Education()
        {
            var p = sim.Player;
            var e = p.education;
            var page = new UiPage { title = "Educação", subtitle = sim.education.Describe(p) };
            page.Row("Escolaridade", EducationSystem.LevelName(e.level));
            if (e.InBasicSchool)
            {
                page.Header("Boletim — " + e.grade + "º ano");
                for (int i = 0; i < e.exams.Count; i++) page.Row((i + 1) + "º bimestre", e.exams[i].ToString("0.0"));
                if (e.exams.Count == 0) page.Text("Nenhuma prova neste ano ainda. As provas acontecem no fim de abril, junho, setembro e novembro.");
                page.Row("Frequência", e.yearSchoolDays > 0 ? (100f * e.yearAttended / e.yearSchoolDays).ToString("0") + "%" : "—", "Mínimo de 75% para passar de ano");
                float expected = e.periodSchoolDays > 0 ? e.knowledge / (e.periodSchoolDays * 1.15f) * 8f : 0;
                page.Stat("Preparo para a próxima prova", expected / 10f, e.periodSchoolDays > 0 ? "nota estimada " + MathUtil.Clamp(expected, 0, 10).ToString("0.0") : "");
                page.Text(sim.education.InTerm(sim.Today) ? "Aulas de segunda a sexta, das 7h às 12h." : "Período de férias.");
                if (sim.education.CanDropOut) page.Button("Abandonar a escola", "Decisão séria: fecha portas e decepciona a família", () => { sim.education.DropOut(); return null; });
            }
            if (e.InCourse)
            {
                var c = sim.content.courses[e.courseId];
                page.Header("Curso atual");
                page.Stat(c.name, e.courseMonthsDone / c.months, e.courseMonthsDone.ToString("0") + "/" + c.months + " meses");
                page.Row("Mensalidade", e.scholarship || c.tuition <= 0 ? "Gratuito" : GameCalendar.Money(sim.economy.Price(c.tuition)));
                page.Button("Trancar o curso", "", () => { sim.education.LeaveCourse(); return null; });
            }
            if (e.transcript.Count > 0)
            {
                page.Header("Histórico escolar");
                for (int i = e.transcript.Count - 1; i >= 0 && i >= e.transcript.Count - 12; i--)
                {
                    var y = e.transcript[i];
                    page.Row(y.year + " — " + y.grade + "º ano " + (y.stage == "medio" ? "EM" : "EF"), y.finalGrade.ToString("0.0"), y.passed ? "Aprovado" : "Reprovado");
                }
            }
            if (e.completedCourses.Count > 0)
            {
                page.Header("Cursos concluídos");
                foreach (var id in e.completedCourses) if (sim.content.courses.TryGetValue(id, out var c)) page.Text(c.name);
            }
            if (sim.PlayerAge >= 12 && !e.InCourse)
            {
                page.Header("Cursos disponíveis");
                foreach (var o in EducationInteractions.CourseOptions(sim))
                {
                    var opt = o;
                    page.Button(o.label, o.detail, () => { var r = opt.execute(); sim.Notify(r.message); return null; }, o.enabled);
                }
            }
            return page;
        }

        UiPage Health()
        {
            var p = sim.Player;
            var page = new UiPage { title = "Saúde", subtitle = CharacterState.StageLabel(p.Stage(sim.Today)) + " · " + sim.PlayerAge + " anos" };
            foreach (var k in Needs.Keys)
                page.Stat(Needs.Label(k), p.needs.Get(k) / 100f, NeedsSystem.Describe(k, p.needs.Get(k)));
            page.Header("Dicas");
            if (p.needs.satiety < 35) page.Text("Você está com fome. Coma em casa ou compre um lanche.");
            if (p.needs.energy < 30) page.Text("Pouca energia. Dormir de noite recupera muito mais do que descansar.");
            if (p.needs.hygiene < 35) page.Text("Um banho cairia bem.");
            if (p.needs.stress > 65) page.Text("Estresse alto. Reserve tempo na rotina para descansar e ver os amigos.");
            if (p.needs.health < 50) page.Text("Saúde baixa. Procure o hospital (pelo ponto de ônibus) e cuide das necessidades básicas.");
            if (page.items.Count == Needs.Keys.Length + 1) page.Text("Tudo em ordem. Continue cuidando de sono, alimentação e lazer.");
            return page;
        }

        UiPage News()
        {
            var e = sim.state.economy;
            var page = new UiPage { title = "Notícias", subtitle = "Economia: " + EconomySystem.PhaseName(e.phase) };
            page.Row("Inflação (12 meses)", EconomySystem.Pct(e.inflation));
            page.Row("Desemprego", EconomySystem.Pct(e.unemployment));
            page.Row("Juros", EconomySystem.Pct(e.interestRate));
            page.Row("Crescimento", EconomySystem.Pct(e.growth));
            page.Row("Custo de vida", "×" + e.priceIndex.ToString("0.00"), "Em relação a " + GameCalendar.StartYear);
            page.Header("Manchetes");
            if (Phone.news.Count == 0) page.Text("Sem novidades por enquanto.");
            for (int i = Phone.news.Count - 1; i >= 0 && i >= Phone.news.Count - 10; i--)
                page.Row(Phone.news[i].title, GameCalendar.FormatDay(Phone.news[i].day), Phone.news[i].body);
            return page;
        }

        UiPage Agenda()
        {
            var p = sim.Player;
            var page = new UiPage { title = "Agenda", subtitle = GameCalendar.FormatDate(sim.Now) };
            page.Header("Hoje");
            for (int i = 0; i < 4; i++) page.Row(GameCalendar.PeriodName((DayPeriod)i), sim.routine.Describe(sim.Today, (DayPeriod)i));
            page.Header("Próximos compromissos");
            long since = (sim.Today - p.birthDay) % GameCalendar.DaysPerYear;
            page.Row("Seu aniversário", "em " + (GameCalendar.DaysPerYear - since) + " dias");
            if (p.job != null && sim.career.HasShiftJob(p))
                page.Row("Próximo pagamento", "em " + (GameCalendar.DaysPerMonth - GameCalendar.DayOfMonth(sim.Today) + 1) + " dias", GameCalendar.Money(sim.career.MonthlyGross(p)) + " brutos");
            if (p.education.InBasicSchool)
            {
                long day = sim.Today;
                for (int k = 0; k < GameCalendar.DaysPerYear; k++, day++)
                {
                    int m = GameCalendar.MonthOf(day);
                    if (GameCalendar.DayOfMonth(day) == 26 && (m == 4 || m == 6 || m == 9 || m == 11)) { page.Row("Próxima prova", "em " + k + " dias", GameCalendar.FormatDay(day)); break; }
                }
            }
            page.Text("Use o botão Agenda na tela principal para montar sua rotina semanal.");
            return page;
        }

        UiPage Social()
        {
            var p = sim.Player;
            var page = new UiPage { title = "Pixy", subtitle = "@" + p.firstName.ToLowerInvariant() };
            float followers = sim.state.meta.Stat("followers");
            page.Row("Seguidores", followers.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', '.'));
            page.Row("Receita mensal estimada", followers >= 1000 ? GameCalendar.Money(Math.Round(followers * 0.03 * sim.state.economy.priceIndex)) : "A partir de 1.000 seguidores");
            var act = sim.activities.Get("create_content");
            if (act != null)
            {
                bool can = sim.activities.CanPerform(act, out string reason);
                page.Button("Publicar conteúdo", can ? "1 h · criatividade e carisma atraem seguidores" : reason, () =>
                {
                    float before = sim.state.meta.Stat("followers");
                    sim.activities.PerformManual(act);
                    sim.Notify("+" + (sim.state.meta.Stat("followers") - before).ToString("0") + " seguidores");
                    return null;
                }, can);
            }
            page.Text("Perfis parados perdem seguidores. Dá para agendar \"Criar conteúdo\" na rotina.");
            return page;
        }

        UiPage Housing()
        {
            var page = new UiPage { title = "Imóveis" };
            var home = sim.content.places.TryGetValue(sim.housing.PlayerHome, out var h) ? h : null;
            var hh = sim.HouseholdOf(sim.Player);
            page.Row("Moradia atual", home != null ? home.name : "—", sim.PlayerIsDependent ? "Você mora com a família" : "Aluguel de " + GameCalendar.Money(sim.economy.Price(hh.rent)) + "/mês");
            page.Stat("Conforto", sim.needs.HomeComfort(sim.Player));
            page.Header("Para alugar");
            foreach (var place in sim.housing.Rentables())
            {
                var pl = place;
                bool can = sim.housing.CanRent(pl, out string reason);
                page.Button(pl.name + " — " + GameCalendar.Money(sim.economy.Price(pl.rent)) + "/mês", can ? "Caução de um aluguel · você passa a pagar as próprias contas" : reason, () =>
                {
                    var r = sim.housing.Rent(pl);
                    sim.Notify(r.message);
                    return null;
                }, can);
            }
            page.Text("Móveis e reformas vendidos no bazar aumentam o conforto da casa.");
            return page;
        }

        UiPage Businesses()
        {
            var page = new UiPage { title = "Empresas" };
            var owned = sim.business.OwnedBy(sim.Player.id);
            page.Header("Seus negócios");
            if (owned.Count == 0) page.Text("Você ainda não é dono de nenhum negócio. Visite um estabelecimento e escolha \"Comprar estabelecimento\".");
            foreach (var b in owned)
            {
                page.Row(b.name, GameCalendar.MoneyShort(sim.business.Valuation(b)), b.employeeIds.Count + " funcionários");
                page.Row("  Receita / lucro do mês", GameCalendar.MoneyShort(b.lastRevenue) + " / " + GameCalendar.MoneyShort(b.lastProfit));
                page.Stat("  Qualidade", (b.quality - 0.6f) / 0.9f);
            }
            page.Header("À venda");
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || !type.canBuy || b.ownerId == sim.Player.id) continue;
                page.Row(b.name, GameCalendar.MoneyShort(sim.business.Valuation(b)), "Lucro mensal médio: " + GameCalendar.MoneyShort(b.trailingProfit));
            }
            return page;
        }
    }
}
