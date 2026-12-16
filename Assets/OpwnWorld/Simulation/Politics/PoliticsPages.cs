using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What the player sees of public life: the options at squares, community centres and the town hall, and the Politics app.</summary>
    public partial class PoliticsSystem
    {
        static string OddsWord(float odds) => odds >= 0.75f ? "chance alta" : odds >= 0.5f ? "boa chance" : odds >= 0.3f ? "chance média" : odds >= 0.12f ? "chance baixa" : "quase impossível";
        static string Percent(float share) => Math.Round(share * 100) + "%";
        static string Signed(float v) => (v > 0 ? "+" : "") + Math.Round(v * 100) + "%";

        // ------------------------------------------------------------------ in the street

        public void Collect(InteractionTarget target, List<InteractionOption> into)
        {
            if (target.kind != TargetKind.Place || !S.founded) return;
            if (!sim.content.places.TryGetValue(target.placeId ?? "", out var place)) return;
            string placeId = place.id;
            if (place.type == "community_center")
            {
                foreach (var party in sim.content.partyList)
                {
                    if (InParty && S.partyId != party.id) continue;
                    var p = party;
                    bool can = CanAttend(p.id, out string why);
                    into.Add(new InteractionOption
                    {
                        id = "meeting_" + p.id, label = "Reunião da " + p.name, detail = can ? "2 h · " + p.motto : why, enabled = can,
                        progressVerb = "Em reunião", execute = () => AttendMeeting(p.id, placeId)
                    });
                }
            }
            if (place.type == "plaza")
            {
                if (InParty && S.member)
                {
                    bool can = CanLeaflet(out string why);
                    into.Add(new InteractionOption { id = "leaflet", label = "Panfletar pela " + MyParty.name, detail = can ? "2 h · conta no partido" : why, enabled = can, progressVerb = "Panfletando", execute = () => Leaflet(placeId) });
                }
                if (Campaigning)
                {
                    string key = S.campaign.scope == Country ? sim.world.DistrictOf(placeId) : place.district;
                    if (key != null && ReachKeys(S.campaign.scope).Contains(key))
                    {
                        bool rally = CanRally(key, out string no);
                        into.Add(new InteractionOption { id = "rally", label = "Fazer um comício aqui", detail = rally ? "3 h · " + GameCalendar.Money(RallyCost) + " do caixa da campanha" : no, enabled = rally, progressVerb = "Discursando", execute = () => Rally(key, placeId) });
                        bool door = CanCanvass(key, out string why);
                        into.Add(new InteractionOption { id = "canvass", label = "Campanha de porta em porta", detail = door ? "2 h · não custa nada" : why, enabled = door, progressVerb = "Conversando", execute = () => Canvass(key, placeId) });
                    }
                }
            }
            // The town hall of each city, the national assembly and the seat of the government.
            if (place.type == "city_hall" || place.type == "parliament" || place.type == "palace")
            {
                if (S.mandate != null)
                {
                    bool can = CanServe(out string why);
                    into.Add(new InteractionOption { id = "serve", label = "Atender os moradores", detail = can ? "2 h · o trabalho que aparece" : why, enabled = can, progressVerb = "Atendendo", execute = () => Serve(placeId) });
                }
                if (S.ticket != "" && Office(S.ticket) != null)
                {
                    var office = Office(S.ticket);
                    bool can = CanRegister(office, out string why);
                    into.Add(new InteractionOption { id = "register", label = "Registrar candidatura a " + office.name.ToLowerInvariant(), detail = can ? "Taxa de " + GameCalendar.Money(sim.economy.Price(office.fee)) : why, enabled = can, instant = true, execute = () => Register(office) });
                }
                if (Campaigning && DebateDay(sim.Today))
                {
                    bool can = CanDebate(out string why);
                    into.Add(new InteractionOption { id = "debate", label = "Ir ao debate", detail = can ? "Às 19h · 2 h" : why, enabled = can, progressVerb = "Debatendo", execute = () => Debate() });
                }
            }
        }

        // ------------------------------------------------------------------ the Politics app

        public UiPage Page()
        {
            Ensure(sim.Today);
            var page = new UiPage { title = "Política" };
            page.rebuild = Page;
            if (S.mandate != null) MandateRows(page);
            if (S.campaign != null) CampaignRows(page);
            PartyRows(page);
            ElectionRows(page);
            page.Button("Seu nome", "Reputação " + Math.Round(P.attr.reputation) + " · feitos " + Math.Round(Record()) + " · credibilidade " + Percent(Credibility()), () => NamePage());
            page.Button("Quem governa", GovernLine(), () => GovernmentPage());
            return page;
        }

        string GovernLine()
        {
            var mayor = Holder("mayor", PlayerTown);
            var president = Holder("president", Country);
            return "Prefeito: " + (mayor != null ? mayor.FullName : "vago") + " · Presidente: " + (president != null ? president.FullName : "vago");
        }

        void PartyRows(UiPage page)
        {
            page.Header("Partido");
            if (!InParty)
            {
                page.Text(sim.PlayerAge < MeetAge ? "As reuniões dos partidos são para quem tem " + MeetAge + " anos ou mais." : "Você não frequenta nenhum partido. Tudo começa indo às reuniões.");
                foreach (var party in sim.content.partyList)
                {
                    var p = party;
                    bool can = CanAttend(p.id, out string why);
                    page.Button("Ir à reunião da " + p.name, can ? "2 h · " + p.motto : why, () => { sim.Notify(AttendMeeting(p.id).message); return null; }, can);
                }
                return;
            }
            var mine = MyParty;
            page.Row(mine.name, RankName, mine.motto);
            page.Stat("Prestígio no partido", S.standing / 100f, Math.Round(S.standing).ToString());
            if (!S.member)
            {
                bool join = CanJoin(out string no);
                page.Button("Filiar-se", join ? "Taxa de " + GameCalendar.Money(sim.economy.Price(JoinFee)) + " · sem filiação o prestígio não passa de " + FrequenterCap : no, () => { sim.Notify(Join().message); return null; }, join);
            }
            bool meet = CanAttend(mine.id, out string why2);
            page.Button("Ir à reunião", meet ? "2 h · é assim que se fica conhecido" : why2, () => { sim.Notify(AttendMeeting(mine.id).message); return null; }, meet);
            if (S.member)
            {
                bool leaflet = CanLeaflet(out string why3);
                page.Button("Panfletar", leaflet ? "2 h" : why3, () => { sim.Notify(Leaflet().message); return null; }, leaflet);
                double gift = Math.Round(sim.economy.Price(GiftStep));
                page.Button("Contribuir com " + GameCalendar.Money(gift), "Conta no partido, até certo ponto por estação", () => { sim.Notify(Give(gift).message); return null; }, sim.PlayerMoney >= gift);
                bool organize = CanOrganize(out string why4);
                page.Button("Organizar um evento do partido", organize ? "4 h · " + GameCalendar.Money(sim.economy.Price(EventCost)) + " · pode encher a casa ou não" : why4, () => { sim.Notify(Organize().message); return null; }, organize);
            }
            if (S.mandate == null) page.Button("Sair do partido", "Prestígio e indicação ficam para trás", () => { sim.Notify(LeaveParty().message); return null; });
        }

        void ElectionRows(UiPage page)
        {
            page.Header("Eleições");
            page.Row("Cidades", GameCalendar.FormatDay(NextElectionDay("town", sim.Today)), "Conselheiros e prefeitos");
            page.Row("País", GameCalendar.FormatDay(NextElectionDay(Country, sim.Today)), "Deputados, senadores e presidente");
            if (S.barredUntil > sim.Today) page.Text("Você está impedido de se candidatar até " + GameCalendar.FormatDay(S.barredUntil) + ".");
            var e = S.election;
            bool running = e != null && !e.closed;
            // Offices of the election under way (or of the next one of each level, to show what they ask for).
            foreach (var office in sim.content.officeList)
            {
                if (office.appointed) continue;
                var o = office;
                bool open = running && e.level == office.level;
                var race = open ? Race(office.id, RaceScope(office)) : null;
                string need = "Prestígio " + (NominationNeed(office.id) - 10f) + " no partido · " + office.minAge + " anos · reputação " + office.minReputation + " · feitos " + office.minRecord;
                if (race != null) page.Button(office.name + " de " + ScopeName(race.scope), RaceLine(race), () => RacePage(o.id, RaceScope(o)));
                else page.Row(office.name, GameCalendar.Money(sim.economy.Wage(office.salary)) + " por estação", need);
                if (S.campaign != null || !InParty || !S.member) continue;
                if (S.ticket == office.id)
                {
                    bool can = CanRegister(office, out string why);
                    page.Button("Registrar candidatura a " + office.name.ToLowerInvariant(), can ? "Taxa de " + GameCalendar.Money(sim.economy.Price(office.fee)) : why, () => { sim.Notify(Register(o).message); return null; }, can);
                }
                else if (open)
                {
                    bool can = CanSeekNomination(office, out string why);
                    page.Button("Pedir ao partido a indicação a " + office.name.ToLowerInvariant(), can ? "1 h · " + OddsWord(NominationOdds(office)) : why, () => { sim.Notify(SeekNomination(o).message); return null; }, can);
                }
            }
        }

        string RaceLine(RaceState race)
        {
            if (race.decided)
            {
                var w = race.candidates.Find(c => c.elected);
                return "Decidida" + (w != null && Office(race.office).executive ? ": " + CandidateName(w) : "");
            }
            return race.candidates.Count + " candidatos" + (race.round == 2 ? " · segundo turno" : "");
        }

        public UiPage RacePage(string officeId, string scope)
        {
            var race = Race(officeId, scope);
            var office = Office(officeId);
            var page = new UiPage { title = office.name + " de " + ScopeName(scope) };
            page.rebuild = () => RacePage(officeId, scope);
            if (race == null) { page.Text("Esta disputa já foi encerrada."); return page; }
            if (!office.executive) page.Text("São " + office.seats + " cadeiras: entram os mais votados.");
            var shares = race.decided ? null : Poll(race);
            int total = Math.Max(1, race.turnout);
            bool vote = CanVote(race, out string why);
            string ballot = S.election.ballot.TryGetValue(race.office + ":" + race.scope, out var b) ? b : "";
            for (int i = 0; i < race.candidates.Count; i++)
            {
                var c = race.candidates[i];
                string id = c.id;
                string name = CandidateName(c) + (c.id == P.id ? " (você)" : "") + " · " + Party(c.party)?.tag;
                string value = race.decided ? Percent(c.votes / (float)total) + (c.elected ? " · eleito" : "") : "pesquisa " + Percent(shares[i]);
                if (vote && c.id != P.id) page.Button((ballot == id ? "✓ " : "Votar em ") + name, value, () => { sim.Notify(Vote(race, id).message); return null; });
                else page.Row(name, value, c.incumbent ? "No cargo hoje" : "");
            }
            if (!race.decided && !vote) page.Text("Seu voto: " + why + ".");
            return page;
        }

        void CampaignRows(UiPage page)
        {
            var c = S.campaign;
            var office = Office(c.office);
            var race = MyRace;
            page.Header("Sua campanha");
            if (race == null || race.decided) { page.Text("A disputa terminou."); return; }
            var shares = Poll(race);
            int me = race.candidates.FindIndex(x => x.id == P.id);
            page.Row(office.name + " de " + ScopeName(c.scope), me >= 0 ? "pesquisa " + Percent(shares[me]) : "", "Eleição em " + GameCalendar.FormatDay(race.round == 2 ? S.election.runoffDay : S.election.day) + (office.executive ? "" : " · " + office.seats + " cadeiras para " + race.candidates.Count + " candidatos"));
            page.Row("Caixa da campanha", GameCalendar.Money(FundBalance), "Arrecadado " + GameCalendar.Money(c.raised) + " · gasto " + GameCalendar.Money(c.spent));
            page.Button("Adversários e pesquisa", race.candidates.Count + " candidatos", () => RacePage(c.office, c.scope));
            page.Button("Onde fazer campanha", "Comícios e porta em porta, por " + (c.scope == Country ? "cidade" : "bairro"), () => ReachPage());
            bool ads = CanAdvertise(out string why);
            page.Button("Contratar propaganda", ads ? GameCalendar.Money(AdsCost) + " · chega a todo lugar, um pouco" : why, () => { sim.Notify(Advertise().message); return null; }, ads);
            bool fund = CanFundraise(out string why2);
            page.Button("Pedir doações", fund ? "2 h · depende do seu nome e do partido" : why2, () => { sim.Notify(Fundraise().message); return null; }, fund);
            double own = Math.Round(sim.economy.Price(100));
            page.Button("Pôr " + GameCalendar.Money(own) + " do seu bolso", "", () => { sim.Notify(SelfFund(own).message); return null; }, sim.PlayerMoney >= own);
            page.Button("Promessas de campanha", c.promises.Count + " de 2 · serão cobradas no mandato", () => PromisesPage());
            if (DebateDay(sim.Today))
            {
                bool debate = CanDebate(out string why3);
                page.Button("Ir ao debate", debate ? "Às 19h · 2 h · faltar custa votos" : why3, () => { sim.Notify(Debate().message); return null; }, debate);
            }
            page.Button("Desistir da candidatura", "O partido não esquece", () => { sim.Notify(Withdraw().message); return null; });
        }

        public UiPage ReachPage()
        {
            var page = new UiPage { title = "Campanha na rua" };
            page.rebuild = ReachPage;
            var c = S.campaign;
            if (!Campaigning) { page.Text("Você não está em campanha."); return page; }
            page.Text("Caixa: " + GameCalendar.Money(FundBalance) + ". Um comício custa " + GameCalendar.Money(RallyCost) + "; porta em porta só custa tempo.");
            foreach (var key in ReachKeys(c.scope))
            {
                string k = key;
                float reach = c.reach.TryGetValue(k, out float r) ? r : 0f;
                page.Stat(ReachKeyName(k), reach / 100f, Math.Round(reach).ToString());
                bool rally = CanRally(k, out string why);
                page.Button("Comício em " + ReachKeyName(k), rally ? "3 h · " + GameCalendar.Money(RallyCost) : why, () => { sim.Notify(Rally(k).message); return null; }, rally);
                bool door = CanCanvass(k, out string why2);
                page.Button("Porta em porta em " + ReachKeyName(k), door ? "2 h" : why2, () => { sim.Notify(Canvass(k).message); return null; }, door);
            }
            return page;
        }

        public UiPage PromisesPage()
        {
            var page = new UiPage { title = "Promessas" };
            page.rebuild = PromisesPage;
            var c = S.campaign;
            if (!Campaigning) { page.Text("Você não está em campanha."); return page; }
            var office = Office(c.office);
            page.Text("Até duas. Agradam a quem pensa parecido e afastam quem pensa o contrário. No mandato, cada uma só conta como cumprida se a alavanca andar.");
            foreach (var promise in sim.content.promiseList)
            {
                if (promise.level != office.level) continue;
                var p = promise;
                bool made = c.promises.Contains(p.id);
                bool can = CanPromise(p, out string why);
                page.Button((made ? "✓ " : "") + p.name, can ? p.text : why, () => { sim.Notify(TogglePromise(p).message); return null; }, can);
            }
            return page;
        }

        void MandateRows(UiPage page)
        {
            var m = S.mandate;
            var office = Office(m.office);
            page.Header("Seu mandato");
            page.Row(office.name + " de " + ScopeName(m.scope), GameCalendar.Money(sim.economy.Wage(office.salary)) + " por estação",
                (office.appointed ? "Enquanto durar o governo" : "Até " + GameCalendar.FormatDay(m.ends)) + (m.terms > 1 ? " · " + m.terms + "º mandato seguido" : ""));
            page.Stat("Aprovação", m.approval / 100f, Math.Round(m.approval) + "%");
            if (S.exposure >= 20f) page.Text(S.exposure >= 60f ? "Há coisa demais que pode vir à tona." : "Há coisas que seria melhor ninguém descobrir.");
            foreach (var t in m.promises)
                if (sim.content.promises.TryGetValue(t.id, out var p)) page.Row("Promessa: " + p.name, t.kept ? "cumprida" : "em aberto");

            string id = m.bill != "" ? m.bill : m.sent;
            if (id != "" && sim.content.bills.TryGetValue(id, out var bill))
            {
                bool signs = m.sent != "";
                page.Header(signs ? "Para a sua assinatura" : "Em votação esta semana");
                page.Row(bill.title, bill.lever != "" ? LeverName(bill.lever) + " " + (bill.delta > 0 ? "sobe" : "desce") : "", bill.text);
                float street = StreetFor(bill, m.scope);
                page.Text((street >= 1.5f ? "A rua é a favor." : street <= -1.5f ? "A rua é contra." : "A rua está dividida.") + " O seu partido vota " + (PartyFor(bill, S.partyId) ? "a favor." : "contra."));
                page.Button((m.vote == "yes" ? "✓ " : "") + (signs ? "Sancionar" : "Votar a favor"), "", () => { sim.Notify(Cast("yes").message); return null; });
                page.Button((m.vote == "no" ? "✓ " : "") + (signs ? "Vetar" : "Votar contra"), "", () => { sim.Notify(Cast("no").message); return null; });
                if (!signs) page.Button((m.vote == "abstain" ? "✓ " : "") + "Abster-se", "Ninguém gosta, mas ninguém briga", () => { sim.Notify(Cast("abstain").message); return null; });
            }
            if (Proposes && m.options.Count > 0)
            {
                page.Header("Propor à câmara");
                foreach (var optionId in m.options)
                {
                    if (!sim.content.bills.TryGetValue(optionId, out var option)) continue;
                    string oid = optionId;
                    page.Button((m.proposal == oid ? "✓ " : "") + option.title, option.text, () => { sim.Notify(Propose(oid).message); return null; });
                }
            }
            bool serve = CanServe(out string why);
            page.Button("Atender os moradores", serve ? "2 h · melhora a aprovação (as duas primeiras vezes da semana)" : why, () => { sim.Notify(Serve().message); return null; }, serve);
            page.Button(S.autoVote ? "Votar com o partido quando eu não votar: ligado" : "Votar com o partido quando eu não votar: desligado",
                S.autoVote ? "Uma semana sem o seu voto segue a orientação do partido, com metade do efeito" : "Uma semana sem o seu voto conta como falta", () => { S.autoVote = !S.autoVote; return null; });
            page.Button("Renunciar", "Você deixa o cargo hoje", () => { sim.Notify(Resign().message); return null; });
        }

        public UiPage GovernmentPage()
        {
            var page = new UiPage { title = "Quem governa" };
            page.rebuild = GovernmentPage;
            string town = PlayerTown;
            page.Header(sim.travel.DistrictName(town));
            ExecutiveRow(page, "mayor", town);
            SeatsRow(page, "council", town);
            page.Row("Policiamento", Signed(Police(town) * 0.15f), "O que os conselhos decidiram até hoje");
            page.Row("Verba das escolas", Signed(Schools(town) * 0.08f), "");
            page.Header("O país");
            ExecutiveRow(page, "president", Country);
            SeatsRow(page, "deputy", Country);
            SeatsRow(page, "senator", Country);
            page.Row("Imposto de renda", Signed(S.policy.incomeTax), "Em relação à tabela de sempre");
            page.Row("Imposto das empresas", Signed(S.policy.businessTax), "");
            page.Row("Gasto público", Signed(S.policy.spending), Deficit > 0.12f ? "As contas estão no vermelho" : "");
            bool header = false;
            for (int i = S.history.Count - 1, shown = 0; i >= 0 && shown < 8; i--)
            {
                var h = S.history[i];
                var office = Office(h.office);
                if (office == null || !office.executive) continue;
                if (!header) { page.Header("Últimas eleições"); header = true; }
                page.Row(h.year + " · " + office.name + " de " + ScopeName(h.scope), Percent(h.share), h.winner + " (" + Party(h.party)?.tag + ")");
                shown++;
            }
            return page;
        }

        /// <summary>What the player has to show: voters weigh the name before they listen to the campaign.</summary>
        public UiPage NamePage()
        {
            var page = new UiPage { title = "Seu nome" };
            page.rebuild = NamePage;
            page.Text("Ninguém se elege só com campanha. O eleitor olha primeiro quem você é e o que já fez; a campanha só convence na medida dessa credibilidade.");
            page.Stat("Reputação", P.attr.reputation / 100f, Math.Round(P.attr.reputation).ToString());
            page.Stat("Feitos", Record() / 100f, Math.Round(Record()).ToString());
            page.Stat("Credibilidade", Credibility(), Percent(Credibility()));
            page.Text("Com a credibilidade de hoje, cada ponto de campanha vale " + Percent(0.35f + 0.65f * Credibility()) + " do que valeria para um nome consagrado.");
            var deeds = Deeds();
            page.Header("O que conta a seu favor");
            bool any = false;
            foreach (var d in deeds) if (d.points > 0) { page.Row(d.text, "+" + d.points.ToString("0.#")); any = true; }
            if (!any) page.Text("Nada ainda. Trabalho, estudo, voluntariado, um negócio, títulos, vida no partido e mandatos bem cumpridos entram aqui.");
            any = false;
            foreach (var d in deeds)
            {
                if (d.points >= 0) continue;
                if (!any) { page.Header("O que pesa contra"); any = true; }
                page.Row(d.text, d.points.ToString("0.#"));
            }
            page.Header("O que cada cargo pede");
            foreach (var office in sim.content.officeList)
            {
                if (office.appointed) continue;
                bool ok = Qualifies(office, out string why);
                page.Row(office.name, ok ? "ao alcance" : "ainda não", ok ? "Reputação " + office.minReputation + " · feitos " + office.minRecord : why);
            }
            return page;
        }

        void ExecutiveRow(UiPage page, string officeId, string scope)
        {
            var office = Office(officeId);
            var ch = Chamber(officeId, scope);
            if (office == null || ch == null) return;
            var holder = ch.holderId == P.id ? P : sim.GetCharacter(ch.holderId);
            page.Row(office.name, holder != null ? holder.FullName + (holder == P ? " (você)" : "") : "vago", holder != null ? Party(ch.holderParty)?.name + " · até " + GameCalendar.FormatDay(ch.termEnd) : "");
        }

        void SeatsRow(UiPage page, string officeId, string scope)
        {
            var office = Office(officeId);
            var ch = Chamber(officeId, scope);
            if (office == null || ch == null) return;
            page.Row(SeatsTitle(office), office.seats + " cadeiras", SeatsLine(ch));
        }
    }
}
