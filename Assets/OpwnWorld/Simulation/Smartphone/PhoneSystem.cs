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

        // The apps beyond the first ones live in their own files (see Docs/CELULAR.md).
        public readonly PhoneChat chat;
        public readonly PhonePixy pixy;
        public readonly PhoneOrders orders;
        public readonly PhoneNotices notices;
        public readonly PhoneMedia media;

        public PhoneSystem(Simulation sim)
        {
            this.sim = sim;
            chat = new PhoneChat(sim);
            pixy = new PhonePixy(sim);
            orders = new PhoneOrders(sim);
            notices = new PhoneNotices(sim);
            media = new PhoneMedia(sim);
            builders["entregas"] = () => orders.FoodPage();
            builders["marketplace"] = () => orders.ShopPage();
            builders["corridas"] = () => orders.RidePage();
            builders["avisos"] = () => notices.Page();
            builders["musica"] = () => media.MusicPage();
            builders["galeria"] = () => media.GalleryPage();
            builders["esportes"] = () => sim.sports.Page();
            builders["carreira_musical"] = () => sim.music.Page();
            builders["politica"] = () => sim.politics.Page();
            builders["investimentos"] = () => sim.macro.InvestPage();
            builders["oportunidades"] = () => sim.opportunities.Page();
            builders["banco"] = Bank;
            builders["relacionamentos"] = Dates;
            builders["mensagens"] = () => chat.Page();
            builders["empregos"] = Jobs;
            builders["educacao"] = Education;
            builders["saude"] = Health;
            builders["noticias"] = News;
            builders["agenda"] = Agenda;
            builders["social"] = Social;
            builders["imoveis"] = Housing;
            builders["empresas"] = Businesses;
            builders["familia"] = () => sim.family.Page();
            builders["transporte"] = () => sim.vehicles.Page();
            builders["casa"] = () => sim.furniture.Page();
            builders["sombra"] = () => sim.crime.Page();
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
                if (def.id == "mensagens")
                {
                    foreach (var m in Phone.messages) if (!m.read && m.fromId == "") v.badge++;
                    v.badge += chat.Unread + sim.initiative.PendingCount;
                }
                else if (def.id == "social") v.badge = Math.Min(9, pixy.Unseen);
                else if (def.id == "avisos") v.badge = notices.Unread;
                else if (def.id == "entregas") v.badge = orders.ActiveCount;
                else if (def.id == "oportunidades") v.badge = sim.opportunities.OpenCount;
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
            chat.Receive(from, text);
        }

        public void AddNews(string title, string body, string topic = "")
        {
            Phone.news.Add(new NewsItem { day = sim.Today, title = title, body = body, topic = topic ?? "" });
            if (Phone.news.Count > 150) Phone.news.RemoveAt(0);   // about two years of headlines, now that the world makes news too
        }

        public void SeasonTick(long day)
        {
            // Followers drift away from inactive profiles (3% per month of life, so about 9% per idle season).
            var meta = sim.state.meta;
            if (meta.Stat("followers") > 0 && meta.Stat("postedThisWeek") <= 0) meta.stats["followers"] = (float)Math.Floor(meta.Stat("followers") * Math.Pow(0.97, GameCalendar.MonthsPerSeason));
            meta.stats["postedThisWeek"] = 0;
            media.SeasonTick(day);
        }

        /// <summary>Start of a day (called by the time system): groups, the feed, the notice centre, orders and photos catch up with the world.</summary>
        public void DayStart(long day)
        {
            chat.DayStart(day);
            pixy.DayStart(day);
            orders.DayStart(day);
            notices.DayStart(day);
            media.DayStart(day);
        }

        /// <summary>After every movement of the clock: deliveries that arrived and the music that played.</summary>
        public void Tick()
        {
            var x = Phone.extras;
            long from = x.lastTick;
            x.lastTick = sim.Now;
            if (sim.Player == null || !sim.Player.alive) return;
            orders.Tick();
            media.Tick(from, sim.Now);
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
            foreach (double v in new[] { 10.0, 50.0, 500.0 })
            {
                double amount = v;
                page.Button("Guardar " + GameCalendar.Money(amount), "", () => { sim.economy.Deposit(amount); return null; }, acc.balance >= amount);
            }
            page.Button("Guardar tudo", "", () => { sim.economy.Deposit(Math.Floor(acc.balance)); return null; }, acc.balance >= 1);
            page.Button("Resgatar tudo", "", () => { sim.economy.Withdraw(acc.savings); return null; }, acc.savings > 0);
            page.Header("Orçamento semanal");
            var meta = sim.state.meta;
            page.Text("Toda semana, parte do que você ganha sai sozinha para o seu dia a dia. Um padrão de vida apertado economiza, mas pesa no bem-estar.");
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
            sim.bank.AddTo(page);
            page.Header("Extrato");
            if (acc.statement.Count == 0) page.Text("Nenhuma movimentação ainda.");
            for (int i = acc.statement.Count - 1; i >= 0 && i >= acc.statement.Count - 15; i--)
            {
                var t = acc.statement[i];
                page.Row(t.memo, (t.amount >= 0 ? "+" : "−") + GameCalendar.Money(Math.Abs(t.amount)), GameCalendar.FormatDay(t.day));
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
                bool shiftJob = sim.career.HasShiftJob(p);
                bool freelance = CareerSystem.IsFreelance(prof);
                page.Header("Seu trabalho");
                var biz = sim.GetBusiness(p.job.businessId);
                page.Row(sim.career.Title(p), shiftJob ? (freelance ? "~" : "") + GameCalendar.Money(sim.career.WeeklyGross(p)) + " por semana" : "", biz != null ? biz.name : "Por conta própria");
                if (shiftJob)
                {
                    page.Stat("Desempenho", p.job.performance / 100f, p.job.performance.ToString("0"));
                    page.Row("Presença na semana", p.job.weekWorked + "/" + p.job.weekWorkdays + " dias", sim.career.ShiftLabel(p));
                    if (!p.job.apprentice)
                    {
                        // One next role is just information; at a fork the player picks the track to follow.
                        var next = sim.career.NextLevels(prof, p.job.level);
                        int target = sim.career.PromotionTarget(p);
                        float exp = sim.career.EffectiveExperience(p, prof);
                        foreach (int i in next)
                        {
                            var level = prof.levels[i];
                            string needs = "Exige " + GameCalendar.FormatMonths(level.minExperience) + " de experiência (você: " + (exp < 1 ? "nenhuma" : GameCalendar.FormatMonths(exp)) + "), "
                                + sim.content.SkillName(prof.mainSkill) + " " + level.minSkill.ToString("0") + " (você: " + p.Skill(prof.mainSkill).ToString("0") + ") e desempenho 60+";
                            if (next.Count == 1) { page.Row("Próximo cargo", level.title, needs); continue; }
                            string track = level.track;
                            page.Button((i == target ? "Plano de carreira: " : "Mudar o plano para: ") + level.title, needs, () => { sim.career.SetPath(p, track); return null; }, i != target);
                        }
                    }
                    var shifts = sim.career.ShiftOptions(p);
                    if (shifts.Count > 1)
                    {
                        string current = p.job.partTime ? "" : p.job.shift;
                        string following = shifts[(Math.Max(0, shifts.IndexOf(current)) + 1) % shifts.Count];
                        page.Button("Trocar de horário", "Próxima opção: " + sim.career.ShiftOptionLabel(p, following), () => { sim.career.SetShift(p, following); return null; });
                    }
                    if (freelance)
                    {
                        bool can = sim.career.CanWorkNow(out string why);
                        page.Button("Trabalhar agora", can ? "Atender os clientes de hoje (" + sim.career.ShiftHours(p) + ")" : why, () => { var r = sim.career.WorkNow(); sim.Notify(r.message); return null; }, can);
                    }
                    sim.work.AddTo(page);   // the boss, the team, offers from outside and days worked from home
                    if (!freelance) page.Header("Sair");
                    page.Button(freelance ? "Parar de trabalhar por conta própria" : "Pedir demissão", "Você deixa o cargo imediatamente", () => { sim.career.Quit(p); return null; });
                }
            }
            string pension = GameCalendar.Money(sim.economy.Wage(sim.content.economy.pension));
            if (p.retired)
            {
                page.Header("Aposentadoria");
                page.Row("Aposentado", pension + " por semana", "Paga pelo governo toda semana. Aceitar um emprego suspende o benefício.");
            }
            else if (sim.career.CanRetire(p))
            {
                page.Header("Aposentadoria");
                page.Button("Pedir aposentadoria", "Você para de trabalhar e passa a receber " + pension + " por semana", () => { sim.career.Retire(p); return null; });
            }

            // With dozens of professions the full list is unreadable: the best matches come first, the rest by area.
            var openings = sim.career.GetOpenings(p);
            var mine = RelevantOpenings(openings);
            page.Header("Vagas para você");
            if (openings.Count == 0) page.Text("Nenhuma vaga no momento. O mercado muda a cada semana.");
            else if (mine.Count == 0) page.Text("Nenhuma vaga para o seu perfil agora. Veja nas áreas abaixo o que cada vaga exige.");
            for (int i = 0; i < mine.Count && i < JobsShortList; i++) AddOpening(page, mine[i]);
            if (mine.Count > JobsShortList)
                page.Button("Ver todas as " + mine.Count + " vagas para você", "Em ordem de salário", () => JobsList(null));

            if (openings.Count > 0) page.Header("Vagas por área");
            foreach (var area in JobAreas(openings))
            {
                string id = area;
                int total = 0, eligible = 0;
                foreach (var o in openings)
                {
                    if (o.area != id || o.shiftId != "") continue;
                    total++;
                    if (o.eligible) eligible++;
                }
                page.Button(sim.content.AreaName(id), (total == 1 ? "1 vaga" : total + " vagas") + " · " + (eligible == 0 ? "nenhuma para o seu perfil" : eligible + " para o seu perfil"), () => JobsList(id));
            }
            return page;
        }

        const int JobsShortList = 6;

        /// <summary>Openings the player can take right now, best paid first. Experience in the field (own or related) counts in favour.</summary>
        List<JobOpening> RelevantOpenings(List<JobOpening> openings, string area = null, bool variants = false)
        {
            var p = sim.Player;
            var list = openings.FindAll(o => o.eligible && (variants || o.shiftId == "") && (area == null || o.area == area));
            var score = new Dictionary<JobOpening, double>();
            foreach (var o in list)
            {
                var prof = sim.content.professions[o.professionId];
                score[o] = o.salary * (1.0 + Math.Min(1f, sim.career.EffectiveExperience(p, prof) / 24f) * 0.5);
            }
            // Stable order: by relevance, ties keep the listing order of the establishments.
            var order = new List<JobOpening>(list);
            order.Sort((a, b) => { int c = score[b].CompareTo(score[a]); return c != 0 ? c : list.IndexOf(a).CompareTo(list.IndexOf(b)); });
            return order;
        }

        /// <summary>Areas that have openings, in the catalogue order (unknown areas last).</summary>
        List<string> JobAreas(List<JobOpening> openings)
        {
            var areas = new List<string>();
            foreach (var id in sim.content.areaList) if (openings.Exists(o => o.area == id)) areas.Add(id);
            foreach (var o in openings) if (!areas.Contains(o.area)) areas.Add(o.area);
            return areas;
        }

        string OpeningPlace(JobOpening o)
        {
            var biz = sim.GetBusiness(o.businessId);
            return o.placeName + (biz == null ? "" : sim.travel.Elsewhere(biz.placeId));
        }

        void AddOpening(UiPage page, JobOpening o)
        {
            var opening = o;
            string contract = o.shiftName.ToLowerInvariant() + ", " + o.hours;
            page.Button(o.title + " — " + GameCalendar.Money(o.salary) + " por semana",
                OpeningPlace(o) + " · " + (o.eligible ? contract + (o.freelance ? " · começar (1 h)" : " · candidatar-se (1 h)") : o.reason), () =>
                {
                    var r = sim.career.Interview(opening);
                    sim.Notify(r.message);
                    return null;
                }, o.eligible);
        }

        /// <summary>Sub-page of the Jobs app: every opening of one area (or, with no area, everything the player qualifies for).</summary>
        UiPage JobsList(string area)
        {
            var page = new UiPage { title = area == null ? "Vagas para você" : sim.content.AreaName(area), subtitle = "Empregos" };
            page.rebuild = () => JobsList(area);
            var openings = sim.career.GetOpenings(sim.Player);
            var mine = RelevantOpenings(openings, area, true);
            if (area != null) page.Header("Para o seu perfil");
            if (mine.Count == 0) page.Text("Nenhuma vaga desta área combina com o seu perfil agora.");
            foreach (var o in mine) AddOpening(page, o);
            if (area == null) return page;

            // Out-of-reach openings are summarized per profession, with what is missing.
            var seen = new List<string>();
            foreach (var o in openings)
            {
                if (o.area != area || o.eligible || seen.Contains(o.professionId)) continue;
                if (seen.Count == 0) page.Header("Fora do seu perfil");
                seen.Add(o.professionId);
                int places = 0;
                foreach (var other in openings) if (other.professionId == o.professionId && !other.eligible) places++;
                page.Row(o.title, GameCalendar.Money(o.salary) + " por semana", o.reason + " · " + OpeningPlace(o) + (places > 1 ? " e mais " + (places - 1) : ""));
            }
            return page;
        }

        UiPage Education()
        {
            var p = sim.Player;
            var e = p.education;
            var page = new UiPage { title = "Educação", subtitle = sim.education.Describe(p) };
            page.Row("Escolaridade", EducationSystem.LevelName(e.level));
            if(sim.PlayerAge>=6 && sim.PlayerAge<18)
            {
                page.Header("Projetos da turma");
                foreach(var activity in sim.content.activityList)
                {
                    if(activity.project=="" || activity.minAge>sim.PlayerAge) continue;
                    sim.state.youth.projects.TryGetValue(activity.project,out int done);
                    if(done==3 && activity.step==3) page.Row(activity.name,"Concluído");
                    if(activity.step!=done+1) continue;
                    string where=activity.places[0] switch {
                        "desk"=>"Escrivaninha ou mesa", "park"=>"Parque ou praça", "plaza"=>"Praça ou parque",
                        "bookshelf"=>"Estante ou biblioteca", "community_center"=>"Centro comunitário ou palco",
                        _=>"Escola"
                    };
                    page.Row(activity.name,activity.step+" / 3",where+" · "+GameCalendar.FormatDuration(activity.minutes));
                }
            }
            if (e.InBasicSchool)
            {
                page.Header("Boletim — " + e.grade + "º ano");
                for (int i = 0; i < e.exams.Count; i++) page.Row("Prova " + (i + 1) + " (" + GameCalendar.SeasonName(i + 1) + ")", e.exams[i].ToString("0.0"));
                if (e.exams.Count == 0) page.Text("Nenhuma prova neste ano ainda. As provas acontecem no fim de abril, junho, setembro e novembro.");
                page.Row("Frequência", e.yearSchoolDays > 0 ? (100f * e.yearAttended / e.yearSchoolDays).ToString("0") + "%" : "—", "Mínimo de 75% para passar de ano");
                float expected = e.periodSchoolDays > 0 ? e.knowledge / (e.periodSchoolDays * 1.15f) * 8f : 0;
                page.Stat("Preparo para a próxima prova", expected / 10f, e.periodSchoolDays > 0 ? "nota estimada " + MathUtil.Clamp(expected, 0, 10).ToString("0.0") : "");
                page.Text("Aulas de segunda a sexta, das 7h às 12h. Prova na sexta-feira de cada estação; o boletim do ano sai no Inverno.");
                if (sim.education.CanDropOut) page.Button("Abandonar a escola", "Decisão séria: fecha portas e decepciona a família", () => { sim.education.DropOut(); return null; });
            }
            if (e.InCourse)
            {
                var c = sim.content.courses[e.courseId];
                page.Header("Curso atual");
                page.Stat(c.name, e.courseMonthsDone / c.months, "faltam " + GameCalendar.FormatMonths(Math.Max(0, c.months - e.courseMonthsDone)) + " de " + GameCalendar.FormatMonths(c.months));
                page.Row("Pagamento semanal", e.scholarship || c.tuition <= 0 ? "Gratuito" : GameCalendar.Money(sim.economy.Price(c.tuition)));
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
            sim.state.emergency.Describe(sim,page);
            int beforeTips = page.items.Count;
            page.Header("Dicas");
            if (p.needs.satiety < 35) page.Text("Você está com fome. Coma em casa ou compre um lanche.");
            if (p.needs.energy < 30) page.Text("Pouca energia. Dormir de noite recupera muito mais do que descansar.");
            if (p.needs.hygiene < 35) page.Text("Um banho cairia bem.");
            if (p.needs.stress > 65) page.Text("Estresse alto. Reserve tempo na rotina para descansar e ver os amigos.");
            if (p.needs.health < 50) page.Text("Saúde baixa. Procure o hospital (pelo ponto de ônibus) e cuide das necessidades básicas.");
            if (page.items.Count == beforeTips + 1) page.Text("Continue cuidando de sono, alimentação e lazer.");
            return page;
        }

        UiPage News()
        {
            var e = sim.state.economy;
            var page = new UiPage { title = "Notícias", subtitle = "Economia: " + EconomySystem.PhaseName(e.phase) };
            page.Row("Inflação (ao ano)", EconomySystem.Pct(e.inflation));
            page.Row("Desemprego", EconomySystem.Pct(e.unemployment));
            page.Row("Juros", EconomySystem.Pct(e.interestRate));
            page.Row("Crescimento", EconomySystem.Pct(e.growth));
            page.Row("Custo de vida", "×" + e.priceIndex.ToString("0.00"), "Em relação a " + GameCalendar.StartYear);
            page.Button("Cidade em obras","Terrenos, construtora e aluguéis",sim.development.Page);
            page.Button("Laços e legado","Encontros, cuidados e sucessão",sim.legacy.Page);
            page.Button("Economia e mundo", "Câmbio, juros, preços e os países com que o país negocia", () => sim.macro.Page());
            if (Phone.news.Count == 0) { page.Header("Manchetes"); page.Text("Sem novidades por enquanto."); }
            // The country and the town first, then the economy and the world: each with its latest headlines.
            Headlines(page, "Manchetes", n => n.topic == "", 8);
            Headlines(page, "Economia", n => n.topic == "economia", 6);
            Headlines(page, "Mundo", n => n.topic == "mundo", 6);
            return page;
        }

        void Headlines(UiPage page, string header, Func<NewsItem, bool> which, int most)
        {
            int shown = 0;
            for (int i = Phone.news.Count - 1; i >= 0 && shown < most; i--)
            {
                if (!which(Phone.news[i])) continue;
                if (shown++ == 0) page.Header(header);
                page.Row(Phone.news[i].title, GameCalendar.FormatDay(Phone.news[i].day), Phone.news[i].body);
            }
        }

        UiPage Agenda()
        {
            var p = sim.Player;
            var page = new UiPage { title = "Agenda", subtitle = GameCalendar.FormatDate(sim.Now) };
            page.Button("Vida no bairro","Projetos, intercâmbio, convites e pintura",sim.neighborhood.Page);
            page.Header("Hoje");
            for (int i = 0; i < 4; i++) page.Row(GameCalendar.PeriodName((DayPeriod)i), sim.routine.Describe(sim.Today, (DayPeriod)i));
            page.Header("Próximos compromissos");
            notices.AddTo(page, Agenda);
            page.Text("Use o botão Agenda na tela principal para montar sua rotina semanal.");
            return page;
        }

        // Reuse known contacts, existing calendars and the normal invitation rules.
        // Browsing must not establish relationships or create conversations.
        bool CanShowDate(CharacterState person)
        {
            var player=sim.Player;
            if (person==null || person==player || !person.alive || sim.PlayerAge<18 || person.AgeYears(sim.Today)<18)
                return false;
            var r=player.GetRelationship(person.id);
            if (r==null || RelationshipSystem.IsFamily(r.kind) || r.kind==RelationKind.Rival) return false;
            if (player.partnerId!="") return player.partnerId==person.id;
            return person.partnerId=="" && person.householdId!=player.householdId && sim.initiative.CanRomance(person);
        }

        UiPage Dates()
        {
            var page=new UiPage { title="Encontros", subtitle="Conversas e convites" };
            if (sim.PlayerAge<18) return page.Text("Disponível a partir dos 18 anos.");
            var contacts=new List<Relationship>(sim.Player.relationships);
            contacts.Sort((a,b)=>b.affinity.CompareTo(a.affinity));
            foreach(var contact in contacts)
            {
                var person=sim.GetCharacter(contact.otherId);
                if(!CanShowDate(person)) continue;
                page.Button(person.FullName,person.AgeYears(sim.Today)+" anos · afinidade "+contact.affinity.ToString("0"),
                    ()=>DateProfile(person));
                if(page.items.Count>=25) break;
            }
            if(page.items.Count==0) page.Text("Conheça pessoas na cidade para encontrar contatos disponíveis aqui.");
            return page;
        }

        UiPage DateProfile(CharacterState person)
        {
            if(!CanShowDate(person)) return Dates();
            var page=new UiPage { title=person.FullName, rebuild=()=>DateProfile(person) };
            page.Button("Conversar","Abrir Mensagens",()=>CanShowDate(person)?chat.ThreadPage(chat.DirectWith(person)):Dates());
            string reason=sim.initiative.InviteBlock(person);
            if(reason!="") return page.Text(reason);
            page.Header("Convidar para sair");
            var options=sim.initiative.InviteOptions(person);
            if(options.Count==0) return page.Text("Nenhum lugar aberto no horário livre.");
            foreach(string place in options)
            {
                var area=sim.world.SectorOf(place);
                page.Button(sim.content.PlaceName(place),area==null?"Na cidade de origem":sim.world.SectorName(area),()=>
                {
                    if(!CanShowDate(person)) return Dates();
                    if(!sim.initiative.InviteOptions(person).Contains(place)) return DateProfile(person);
                    sim.Notify(sim.initiative.Invite(person,place).message);
                    return null;
                });
            }
            return page;
        }

        UiPage Social()
        {
            return pixy.Page(() =>
            {
                var extra = new UiPage();
                var act = sim.activities.Get("create_content");
                if (act != null)
                {
                    bool can = sim.activities.CanPerform(act, out string reason);
                    extra.Button("Gravar vídeo", can ? "1 h · criatividade e carisma atraem seguidores" : reason, () =>
                    {
                        float before = sim.state.meta.Stat("followers");
                        sim.activities.PerformManual(act);
                        float gained = sim.state.meta.Stat("followers") - before;
                        pixy.RegisterVideo(gained);
                        sim.Notify("+" + gained.ToString("0") + " seguidores");
                        return null;
                    }, can);
                }
                extra.Text("Perfis parados perdem seguidores. Dá para agendar \"Criar conteúdo\" na rotina.");
                return extra;
            });
        }

        UiPage Housing()
        {
            var page = new UiPage { title = "Imóveis" };
            var home = sim.content.places.TryGetValue(sim.housing.PlayerHome, out var h) ? h : null;
            var hh = sim.HouseholdOf(sim.Player);
            page.Row("Moradia atual", home != null ? home.name : "—", sim.PlayerIsDependent ? "Você mora com a família" : "Aluguel de " + GameCalendar.Money(sim.economy.RentOf(hh)) + " por semana");
            page.Stat("Conforto", sim.needs.HomeComfort(sim.Player));
            sim.bank.AddOwnedTo(page);
            page.Header("Para alugar ou comprar");
            foreach (var place in sim.housing.Rentables())
            {
                var pl = place;
                if (sim.bank.Owns(pl.id)) continue;
                bool can = sim.housing.CanRent(pl, out string reason);
                page.Button(pl.name + " — " + GameCalendar.Money(sim.economy.Price(pl.rent)) + " por semana", can ? "Caução de duas semanas · você passa a pagar as próprias contas" : reason, () =>
                {
                    var r = sim.housing.Rent(pl);
                    sim.Notify(r.message);
                    return null;
                }, can);
                if (sim.PlayerAge >= BankSystem.AdultAge && (sim.housing.IsVacant(pl) || sim.housing.PlayerHome == pl.id))
                    page.Button("  Comprar por " + GameCalendar.MoneyShort(sim.bank.Value(pl)), "Bairro " + BankSystem.TrendName(sim.bank.MarketTrend(pl.district)) + " · à vista ou financiado", () => sim.bank.PropertyPage(pl));
            }
            page.Text("Móveis e reformas vendidos na loja de móveis aumentam o conforto da casa.");
            return page;
        }

        UiPage Businesses()
        {
            var page = new UiPage { title = "Empresas" };
            var owned = sim.business.OwnedBy(sim.Player.id);
            page.Button("Cooperativa rural","Lotes, preços, prazos e fretes",()=>FarmLogistics.Page(sim));
            page.Header("Seus negócios");
            if (owned.Count == 0) page.Text("Você ainda não é dono de nenhum negócio. Visite um estabelecimento e escolha \"Comprar estabelecimento\".");
            foreach (var b in owned)
            {
                var biz = b;
                int staff = sim.business.Staff(biz).Count, open = sim.business.Vacancies(biz);
                page.Button(biz.name + " — " + GameCalendar.MoneyShort(sim.business.Valuation(biz)),
                    staff + (staff == 1 ? " funcionário" : " funcionários") + (open > 0 ? " · " + open + (open == 1 ? " vaga aberta" : " vagas abertas") : "") + " · toque para administrar", () => sim.business.ManagePage(biz));
                page.Row("  Receita / lucro da semana", GameCalendar.MoneyShort(b.lastRevenue) + " / " + GameCalendar.MoneyShort(b.lastProfit));
                page.Stat("  Qualidade", (b.quality - 0.6f) / 0.9f);
            }
            page.Header("À venda");
            foreach (var b in sim.state.businesses)
            {
                var type = sim.content.TypeOf(b.placeId);
                if (type == null || !type.canBuy || b.ownerId == sim.Player.id) continue;
                page.Row(b.name, GameCalendar.MoneyShort(sim.business.Valuation(b)), "Lucro semanal médio: " + GameCalendar.MoneyShort(b.trailingProfit));
            }
            return page;
        }
    }
}
