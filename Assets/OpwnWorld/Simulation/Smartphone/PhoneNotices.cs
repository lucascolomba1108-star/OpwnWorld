using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class CalendarEntry
    {
        public long day;
        public string kind = "", title = "", detail = "";
    }

    /// <summary>
    /// The notification centre (fed only by facts of the simulation) and the calendar behind the Agenda app: everything
    /// that has a date, plus reminders the player creates and the notice that warns on the day.
    /// </summary>
    public class PhoneNotices
    {
        readonly Simulation sim;
        public PhoneNotices(Simulation sim) { this.sim = sim; }

        PhoneExtras X => sim.state.phone.extras;
        CharacterState P => sim.Player;

        public const int Cap = 40, MaxReminders = 12, CalendarDays = 14;
        public static readonly string[] ReminderTexts = { "Pagar as contas", "Estudar para a prova", "Ligar para a família", "Encontro marcado", "Fazer as compras" };

        StreetEventSystem street;

        // ------------------------------------------------------------------ the centre

        public void Add(string kind, string title, string text)
        {
            PhoneKit.AddCapped(X.notices, new PhoneNotice { day = sim.Today, minute = GameCalendar.MinuteOfDay(sim.Now), kind = kind, title = title, text = text }, Cap);
        }

        public int Unread { get { int n = 0; foreach (var x in X.notices) if (!x.read) n++; return n; } }

        public UiPage Page()
        {
            var page = new UiPage { title = "Avisos", subtitle = Unread > 0 ? Unread + " novos" : "Tudo em dia" };
            page.rebuild = Page;
            if (X.notices.Count == 0) page.Text("Nenhum aviso ainda. A cidade ainda não deu notícias.");
            // Marked as read after the page is built, so the new ones still show as new this time.
            var fresh = new List<PhoneNotice>();
            for (int i = X.notices.Count - 1, shown = 0; i >= 0 && shown < 25; i--, shown++)
            {
                var n = X.notices[i];
                page.Row(n.title + (n.read ? "" : " (novo)"), GameCalendar.FormatDay(n.day), n.text);
                if (!n.read) fresh.Add(n);
            }
            foreach (var n in fresh) n.read = true;
            if (X.notices.Count > 0) page.Button("Limpar avisos", "Apaga a lista", () => { X.notices.Clear(); return null; });
            return page;
        }

        // ------------------------------------------------------------------ the daily look at the world

        public void DayStart(long day)
        {
            if (P == null || !P.alive) return;
            Reminders(day);
            if (sim.PlayerAge < 8) return;

            // Economy: the phase of the cycle changed.
            var eco = sim.state.economy;
            if (X.lastEcoPhase >= 0 && X.lastEcoPhase != eco.phase)
                Add("economia", "A economia mudou", "O país entrou em " + EconomySystem.PhaseName(eco.phase).ToLowerInvariant() + ". Inflação " + EconomySystem.Pct(eco.inflation) + ", desemprego " + EconomySystem.Pct(eco.unemployment) + ".");
            X.lastEcoPhase = eco.phase;

            // Streets: what is happening in the neighbourhood today.
            if (street == null) street = new StreetEventSystem(sim);
            var titles = new List<string>();
            foreach (var s in street.Spots()) titles.Add(s.def.title);
            if (titles.Count > 0)
            {
                string area = street.Area;
                string name = sim.world.SectorName(area);
                if (name == "") name = sim.travel.DistrictName(sim.world.DistrictId);
                Add("rua", "Nas ruas de " + name, titles.Count + (titles.Count == 1 ? " acontecimento hoje: " : " acontecimentos hoje: ") + PhoneKit.Join(titles.GetRange(0, Math.Min(3, titles.Count))) + ".");
            }

            // Businesses that opened or closed.
            var ids = new List<string>();
            foreach (var b in sim.state.businesses) ids.Add(b.id);
            if (X.knownBusinesses.Count > 0)
            {
                foreach (var id in ids)
                    if (!X.knownBusinesses.Contains(id)) { var b = sim.GetBusiness(id); Add("negocio", "Novo estabelecimento", b.name + " abriu as portas."); }
                foreach (var id in X.knownBusinesses)
                    if (!ids.Contains(id)) Add("negocio", "Estabelecimento fechou", "Um estabelecimento da cidade fechou as portas.");
            }
            X.knownBusinesses = ids;

            // Work: on Mondays, vacancies that suit the player.
            if (GameCalendar.Weekday(day) == 0 && sim.PlayerAge >= 16 && P.job == null && !P.retired)
            {
                int n = 0; JobOpening top = null;
                foreach (var o in sim.career.GetOpenings(P))
                {
                    if (!o.eligible || o.freelance || o.shiftId != "") continue;
                    n++;
                    if (top == null || o.salary > top.salary) top = o;
                }
                if (n > 0) Add("emprego", n == 1 ? "1 vaga para o seu perfil" : n + " vagas para o seu perfil", top.placeName + " está contratando: " + top.title + ", " + GameCalendar.Money(top.salary) + " por semana.");
            }

            // Money days, tomorrow.
            if (GameCalendar.IsSeasonStart(day + 1))
            {
                var hh = sim.HouseholdOf(P);
                if (!sim.PlayerIsDependent && hh != null)
                {
                    double rent = sim.economy.Price(hh.rent);
                    Add("aluguel", "Aluguel vence amanhã", GameCalendar.Money(rent) + " mais as contas da casa." + (sim.PlayerMoney < rent ? " Seu saldo (" + GameCalendar.Money(sim.PlayerMoney) + ") não cobre o aluguel." : ""));
                }
                if (P.job != null && sim.career.HasShiftJob(P)) Add("pagamento", "Dia de pagamento amanhã", "Cerca de " + GameCalendar.Money(sim.career.WeeklyGross(P)) + " brutos.");
                double loans = sim.bank.InstallmentsTotal();
                if (loans > 0) Add("banco", "Parcelas do banco amanhã", GameCalendar.Money(loans) + " em parcelas de empréstimo.");
            }

            // School: exams.
            if (P.education.InBasicSchool)
            {
                if (sim.education.IsSchoolDay(day) && EducationSystem.IsExamDay(day)) Add("prova", "Hoje tem prova", "Boa sorte na prova de hoje.");
                else if (sim.education.IsSchoolDay(day + 1) && EducationSystem.IsExamDay(day + 1)) Add("prova", "Prova amanhã", "Descanse e revise o que estudou.");
            }
            if (GameCalendar.SeasonOf(day + 1) == GameCalendar.SeasonsPerYear && EducationSystem.IsExamDay(day + 1))
                foreach (var m in sim.youth.Memberships)
                    if (sim.content.clubs.TryGetValue(m.clubId, out var club) && club.finale != "none") Add("clube", "Final amanhã", club.finaleName + " (" + club.name + ").");

            // Birthdays of people who matter.
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(day) < 6 || day <= npc.birthDay) continue;
                if (r.affinity < 50 && !RelationshipSystem.IsFamily(r.kind)) continue;
                int d = PhoneKit.DaysToBirthday(npc, day);
                if (d == 1) Add("aniversario", "Aniversário amanhã", "Amanhã é aniversário de " + npc.FullName + ".");
                else if (d == 0) Add("aniversario", "Aniversário hoje", "Hoje é aniversário de " + npc.FullName + ".");
            }

            // Deliveries that should come today.
            foreach (var o in X.orders)
                if (o.kind == "shop" && (o.status == "preparing" || o.status == "shipped") && o.arriveAt / GameCalendar.MinutesPerDay == day)
                    Add("entrega", "Entrega prevista para hoje", o.itemName + " deve chegar hoje.");
        }

        void Reminders(long day)
        {
            for (int i = 0; i < X.reminders.Count; i++)
            {
                var r = X.reminders[i];
                if (r.day > day) continue;
                Add("lembrete", "Lembrete", r.text);
                sim.Notify("Lembrete: " + r.text);
                X.reminders.RemoveAt(i--);
            }
        }

        // ------------------------------------------------------------------ the calendar

        public List<CalendarEntry> Entries(int days)
        {
            long today = sim.Today;
            var list = new List<CalendarEntry>();
            void Put(long day, string kind, string title, string detail = "") => list.Add(new CalendarEntry { day = day, kind = kind, title = title, detail = detail });

            foreach (var i in sim.initiative.All)
            {
                if (i.status != InviteStatus.Accepted || i.kind == InviteKind.Dating || i.day < today || i.day > today + days) continue;
                var npc = sim.GetCharacter(i.npcId);
                Put(i.day, "convite", sim.initiative.KindLabel(i) + ": " + (npc != null ? npc.firstName : "") + " (" + sim.content.PlaceName(i.placeId) + ")", sim.initiative.When(i));
            }
            long since = ((today - P.birthDay) % GameCalendar.DaysPerYear + GameCalendar.DaysPerYear) % GameCalendar.DaysPerYear;
            long mine = today + GameCalendar.DaysPerYear - since;
            if (since == 0) mine = today;
            if (mine <= today + days) Put(mine, "aniversario", "Seu aniversário", "Você faz " + (sim.PlayerAge + (since == 0 ? 0 : 1)) + " anos");
            var hh = sim.HouseholdOf(P);
            for (long d = today; d <= today + days; d++)
            {
                if (GameCalendar.IsSeasonStart(d) && d > today)
                {
                    if (P.job != null && sim.career.HasShiftJob(P)) Put(d, "pagamento", "Pagamento", "Cerca de " + GameCalendar.Money(sim.career.WeeklyGross(P)) + " brutos");
                    if (!sim.PlayerIsDependent && hh != null) Put(d, "conta", "Aluguel e contas da casa", "Aluguel de " + GameCalendar.Money(sim.economy.Price(hh.rent)));
                    double loans = sim.bank.InstallmentsTotal();
                    if (loans > 0) Put(d, "banco", "Parcelas do banco", GameCalendar.Money(loans));
                }
                if (P.education.InBasicSchool && sim.education.IsSchoolDay(d) && EducationSystem.IsExamDay(d))
                    Put(d, "prova", "Prova na escola", GameCalendar.FormatDay(d));
                if (GameCalendar.SeasonOf(d) == GameCalendar.SeasonsPerYear && EducationSystem.IsExamDay(d))
                    foreach (var m in sim.youth.Memberships)
                        if (sim.content.clubs.TryGetValue(m.clubId, out var club) && club.finale != "none") Put(d, "clube", "Final: " + club.finaleName, club.name);
            }
            foreach (var r in P.relationships)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(today) < 6 || today <= npc.birthDay) continue;
                if (r.affinity < 50 && !RelationshipSystem.IsFamily(r.kind)) continue;
                int d = PhoneKit.DaysToBirthday(npc, today);
                if (d <= days) Put(today + d, "aniversario", "Aniversário de " + npc.FullName, RelationshipSystem.KindLabel(r.kind));
            }
            foreach (var o in X.orders)
            {
                if (o.status != "preparing" && o.status != "shipped" && o.status != "onway") continue;
                long d = o.arriveAt / GameCalendar.MinutesPerDay;
                if (d >= today && d <= today + days) Put(d, "entrega", "Entrega: " + o.itemName, o.delayed ? "atrasou" : "");
            }
            foreach (var r in X.reminders) if (r.day >= today && r.day <= today + days) Put(r.day, "lembrete", "Lembrete: " + r.text);
            list.Sort((a, b) => a.day.CompareTo(b.day));
            return list;
        }

        string When(long day)
        {
            long d = day - sim.Today;
            return d == 0 ? "hoje" : d == 1 ? "amanhã" : "em " + GameCalendar.FormatDays(d);
        }

        /// <summary>Rows of the agenda app: the calendar of the next two weeks and the reminders.</summary>
        public void AddTo(UiPage page, Func<UiPage> back)
        {
            var list = Entries(CalendarDays);
            if (list.Count == 0) page.Text("Nada marcado para os próximos " + CalendarDays + " dias.");
            foreach (var e in list) page.Row(e.title, When(e.day), e.detail);
            page.Header("Lembretes");
            if (X.reminders.Count == 0) page.Text("Nenhum lembrete. Crie um para não esquecer de algo.");
            foreach (var rem in X.reminders)
            {
                var r = rem;
                page.Button(r.text + " — " + When(r.day), "Toque para apagar", () => { X.reminders.Remove(r); return null; });
            }
            page.Button("Criar lembrete", X.reminders.Count >= MaxReminders ? "Limite de " + MaxReminders + " lembretes" : "Avisa na data escolhida", () => ReminderText(back), X.reminders.Count < MaxReminders);
        }

        UiPage ReminderText(Func<UiPage> back)
        {
            var page = new UiPage { title = "Novo lembrete", subtitle = "Do que lembrar?" };
            foreach (var t in ReminderTexts)
            {
                string text = t;
                page.Button(text, "Escolher o dia", () => ReminderDay(text, back));
            }
            return page;
        }

        UiPage ReminderDay(string text, Func<UiPage> back)
        {
            var page = new UiPage { title = text, subtitle = "Em que dia?" };
            for (int k = 1; k <= 7; k++)
            {
                long day = sim.Today + k;
                page.Button(k == 1 ? "Amanhã" : "Em " + k + " dias", GameCalendar.WeekdayLongName(GameCalendar.Weekday(day)) + ", " + GameCalendar.FormatDay(day), () =>
                {
                    var r = AddReminder(day, text);
                    sim.Notify(r.message);
                    return back();
                });
            }
            return page;
        }

        public ActionResult AddReminder(long day, string text)
        {
            if (X.reminders.Count >= MaxReminders) return ActionResult.Fail("Você já tem lembretes demais.");
            if (day <= sim.Today) return ActionResult.Fail("Escolha um dia no futuro.");
            X.reminders.Add(new Reminder { day = day, text = text });
            return ActionResult.Ok("Lembrete criado: " + text + ", " + When(day) + ".");
        }
    }
}
