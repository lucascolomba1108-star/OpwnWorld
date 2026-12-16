using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What the player sees of the coach's and the agent's careers: options at the grounds and the sections of the Sports app.</summary>
    public partial class SportsSystem
    {
        // ------------------------------------------------------------------ at the ground

        void CollectCoaching(TeamState t, TeamDef def, SportDef sport, List<InteractionOption> into)
        {
            if (CoachTeam == t)
            {
                if (IsHeadCoach)
                {
                    var f = FixtureOn(t.id, sim.Today);
                    if (f != null && !f.played)
                    {
                        bool can = CanCoachMatch(out string why);
                        into.Add(new InteractionOption
                        {
                            id = "coach_match_" + t.id, label = "Comandar o time: " + TeamName(f.home) + " × " + TeamName(f.away),
                            detail = can ? StageName(f.stage) + " · às " + Hour(sport.hour) + " · decisões à beira do campo" : why,
                            enabled = can, progressVerb = "No banco", execute = () => CoachMatch()
                        });
                    }
                }
                bool session = CanSession(out string no);
                into.Add(new InteractionOption
                {
                    id = "coach_session_" + t.id, label = IsHeadCoach ? "Dirigir o treino do " + def.name : "Auxiliar no treino do " + def.name,
                    detail = session ? "1 h 30 · " + (IsHeadCoach ? "o foco da semana rende mais" : "o treinador repara em quem aparece") : no,
                    enabled = session, progressVerb = "Treinando o elenco", execute = () => CoachSession()
                });
            }
            else if (VacancyOpen(t))
            {
                bool can = CanApply(t, out string why);
                into.Add(new InteractionOption
                {
                    id = "apply_" + t.id, label = "Candidatar-se a treinador do " + def.name,
                    detail = can ? "O cargo está vago · " + (Coaching.role == "auxiliar" && Coaching.teamId == t.id ? "você já está na casa · " : "") + "chance " + Pct(WinChance(t)) : why,
                    enabled = can, progressVerb = "Na entrevista", execute = () => Apply(t)
                });
            }
        }

        void CollectAgency(TeamState t, TeamDef def, SportDef sport, List<InteractionOption> into)
        {
            if (sim.PlayerAge < 18) return;
            bool scout = CanScout(t, out string why);
            into.Add(new InteractionOption
            {
                id = "scout_" + t.id, label = "Observar o treino do " + def.name + " (olheiro)",
                detail = scout ? "1 h 30 · a reputação no ramo cresce, e dá para conhecer os atletas" : why,
                enabled = scout, progressVerb = "Observando", execute = () => Scout(t)
            });
            if (!Agency.started) return;
            foreach (var c in Squad(t))
            {
                var who = c;
                var client = ClientOf(who.id);
                if (client != null)
                {
                    bool visit = CanVisit(client, out string no);
                    into.Add(new InteractionOption
                    {
                        id = "visit_" + who.id, label = "Visitar o seu cliente " + who.FullName, detail = visit ? "1 h · confiança +" + AG.contactTrust : no,
                        enabled = visit, progressVerb = "Conversando", execute = () => Visit(who.id)
                    });
                    continue;
                }
                bool can = CanSign(who, out string reason);
                into.Add(new InteractionOption
                {
                    id = "sign_" + who.id, label = "Propor representação a " + who.FullName,
                    detail = can ? "Nível " + Math.Round(MemberLevel(who, t, sport)) + " · " + who.AgeYears(sim.Today) + " anos · chance " + Pct(SignOdds(who)) : reason,
                    enabled = can, progressVerb = "Negociando", execute = () => Sign(who)
                });
            }
        }

        // ------------------------------------------------------------------ the sections of the app

        void CoachSection(UiPage page)
        {
            page.Header("Comissão técnica");
            var t = CoachTeam;
            if (t == null)
            {
                if (sim.PlayerAge < CC.minAge)
                {
                    page.Text("Os clubes contratam treinadores a partir dos " + CC.minAge + " anos. A porta de entrada é auxiliar técnico, a partir dos 18, pelo aplicativo Oportunidades.");
                    return;
                }
                page.Row("Sua nota para a comissão técnica", Math.Round(CoachNota()).ToString(), "Cada clube pede um mínimo; o resto é preparo");
                page.Button("Seu currículo", "O que pesa na nota: carreira de atleta, estudo, habilidades e reputação", () => ResumePage());
                if (Coaching.fired > 0) page.Text("Você já foi demitido " + Coaching.fired + (Coaching.fired == 1 ? " vez" : " vezes") + ". Clubes não esquecem.");
                bool any = false;
                foreach (var team in S.teams)
                {
                    var def = Def(team.id);
                    if (def == null || def.town != PlayerTown || !VacancyOpen(team)) continue;
                    any = true;
                    var tm = team;
                    bool can = CanApply(tm, out string why);
                    page.Button("Candidatar-se: " + def.name, can ? "Cargo de treinador vago · chance " + Pct(WinChance(tm)) : why, () => { sim.Notify(Apply(tm).message); return null; }, can);
                }
                if (!any) page.Text("Nenhum clube da cidade procura treinador agora. Quando o cargo ficar vago, ele aparece aqui. Para começar, ofereça-se como auxiliar técnico no aplicativo Oportunidades.");
                return;
            }
            var d = Def(t.id);
            page.Row(d.name, RoleName(Coaching.role), (IsHeadCoach ? "Confiança da diretoria " + Math.Round(Coaching.trust) : "Confiança do treinador " + Math.Round(Coaching.merit)) + " · " + GameCalendar.Money(sim.economy.Wage(Coaching.pay)) + " por estação");
            page.Button("Abrir a comissão técnica", IsHeadCoach ? "Foco do treino, escalação, decisões e diretoria" : "Treinos e o caminho até o cargo de treinador", () => CoachPage());
        }

        public UiPage ResumePage()
        {
            var page = new UiPage { title = "Currículo" };
            page.rebuild = ResumePage;
            page.Header("O que pesa na sua nota");
            foreach (var kv in CoachNotaParts()) page.Row(kv.Key, kv.Value.ToString("0.0"));
            page.Row("Nota", Math.Round(CoachNota()).ToString(), "De 0 a 100");
            page.Header("O que cada clube pede");
            foreach (var team in S.teams)
            {
                var def = Def(team.id);
                if (def == null || def.town != PlayerTown) continue;
                page.Row(def.name, Math.Round(CoachBar(team)).ToString(), (VacancyOpen(team) ? "Cargo vago" : IsPlayerCoached(team) ? "Você treina" : "Tem treinador") + " · " + sim.content.sports[def.sport].name);
            }
            page.Text("Quem já está na comissão técnica do clube leva uma vantagem: foi visto trabalhando.");
            return page;
        }

        public UiPage CoachPage()
        {
            var page = new UiPage { title = "Comissão técnica" };
            page.rebuild = CoachPage;
            var t = CoachTeam;
            if (t == null) { page.Text("Você não trabalha numa comissão técnica."); return page; }
            var def = Def(t.id);
            var sport = Sport(def.sport);
            bool head = IsHeadCoach;
            page.Row(def.name, RoleName(Coaching.role), sport.name + " · " + Position(t) + "º na tabela (a diretoria esperava " + t.expectedPos + "º)");
            page.Row("Salário", GameCalendar.Money(sim.economy.Wage(Coaching.pay)), "Por estação, pago pelo caixa do clube, com imposto de renda");
            if (head)
            {
                page.Stat("Confiança da diretoria", Coaching.trust / 100f, Math.Round(Coaching.trust) + " de 100");
                page.Stat("Força do time", (t.rating - 35f) / 50f);
                page.Stat("Moral", (t.morale - 20f) / 60f);
                page.Stat("Condição física", Coaching.condition / CC.statCap);
                page.Stat("Entrosamento tático", Coaching.tactics / CC.statCap);
                page.Row("Campanha como treinador", Coaching.wins + "V " + Coaching.draws + "E " + Coaching.losses + "D", Coaching.titles + (Coaching.titles == 1 ? " título" : " títulos"));
                if (Coaching.hurt.Count > 0) page.Text("Desfalques por lesão: " + Coaching.hurt.Count + ".");
                if (Coaching.seasonAbsences > 0) page.Text("Jogos em que você faltou nesta temporada: " + Coaching.seasonAbsences + ". A diretoria anota.");
                page.Header("Foco do treino da semana");
                foreach (var focus in new[] { "fisico", "tatico", "descanso", "base" })
                {
                    var f = focus;
                    page.Button((Coaching.focus == f ? "● " : "") + FocusName(f), FocusDetail(f), () => { sim.Notify(SetFocus(f).message); return null; });
                }
                page.Button("Escalação", Coaching.bench.Count + " no banco de até " + CC.maxBench + " · quem começa muda a força do time", () => LineupPage());
                if (Coaching.offerTeam != "" && Team(Coaching.offerTeam) != null)
                {
                    page.Header("Convite");
                    page.Button("Aceitar o convite do " + TeamName(Coaching.offerTeam), "Clube mais forte da cidade · salário maior · a confiança recomeça", () => { sim.Notify(AcceptCoachOffer().message); return null; });
                    page.Button("Recusar o convite", "Você fica onde está", () => { Coaching.offerTeam = ""; return null; });
                }
            }
            else
            {
                page.Stat("Confiança do treinador", Coaching.merit / 100f, Math.Round(Coaching.merit) + " de 100");
                var head2 = Coach(t);
                page.Row("Treinador", head2 != null ? head2.FullName : "Cargo vago", head2 != null ? WorkLifeSystem.StyleName(sim.work.StyleOf(head2)) : "A diretoria escolhe em breve");
                if (Coaching.weeksWithout > 0) page.Text("Semanas seguidas sem treinar com o elenco: " + Coaching.weeksWithout + " de " + CC.assistantFireWeeks + ".");
                page.Row("Seu currículo", Math.Round(CoachNota()).ToString(), "O mínimo do " + def.name + ": " + Math.Round(CoachBar(t) - Insider(t)) + " (já descontada a vantagem de estar na casa)");
                if (VacancyOpen(t))
                {
                    bool can = CanApply(t, out string why);
                    page.Button("Candidatar-se a treinador do " + def.name, can ? "Você já está na casa · chance " + Pct(WinChance(t)) : why, () => { sim.Notify(Apply(t).message); return null; }, can);
                }
            }
            bool session = CanSession(out string no);
            page.Button(head ? "Dirigir o treino" : "Auxiliar no treino", session ? "1 h 30 · " + (head ? "o foco da semana rende mais" : "mostra serviço ao treinador") : no, () => { sim.Notify(CoachSession().message); return null; }, session);
            var next = NextFixture(t.id);
            if (next != null)
                page.Row("Próximo jogo", GameCalendar.FormatDay(next.day), (next.stage == "liga" ? "" : StageName(next.stage) + ": ") + TeamName(next.home) + " × " + TeamName(next.away) + ", às " + Hour(sport.hour));
            page.Button(S.auto ? "Ir aos jogos sozinho: ligado" : "Ir aos jogos sozinho: desligado",
                S.auto ? "Sem você no banco, o jogo é acompanhado sem decisões" : "Faltar a um jogo custa confiança da diretoria", () => { S.auto = !S.auto; return null; });
            page.Button("Deixar a comissão técnica", "Você sai do " + def.name + " hoje", () => { sim.Notify(LeavePost().message); return null; });
            return page;
        }

        public UiPage LineupPage()
        {
            var page = new UiPage { title = "Escalação" };
            page.rebuild = LineupPage;
            var t = CoachTeam;
            if (!IsHeadCoach || t == null) { page.Text("Só o treinador escala o time."); return page; }
            var sport = Sport(Def(t.id).sport);
            page.Text("Quem fica no banco não entra na conta da força do time; lesionados também ficam de fora, e os melhores do banco os substituem. O banco comporta " + CC.maxBench + " nomes.");
            page.Row("Força do time", Strength(t).ToString("0.0"), "Nível dos titulares " + Math.Round(SquadAbility(t)));
            foreach (var c in Squad(t))
            {
                var who = c;
                bool hurt = Coaching.hurt.ContainsKey(c.id), bench = Coaching.bench.Contains(c.id);
                string state = hurt ? "Lesionado até " + GameCalendar.FormatDay(Coaching.hurt[c.id]) : bench ? "No banco" : "Titular";
                page.Button(c.FullName + " · nível " + Math.Round(MemberLevel(c, t, sport)), state + " · " + c.AgeYears(sim.Today) + " anos", () => { sim.Notify(ToggleBench(who.id).message); return null; }, !hurt);
            }
            return page;
        }

        void AgencySection(UiPage page)
        {
            page.Header("Meus atletas");
            if (sim.PlayerAge < 18)
            {
                page.Text("Representar atletas é coisa de gente de 18 anos para cima.");
                return;
            }
            if (!Agency.started)
            {
                page.Text("Todo empresário começa como olheiro: vá aos treinos dos times (nos campos e quadras) e observe. Depois, proponha representação a quem se destaca.");
                page.Button("Atletas da cidade", "Ver os times e propor representação", () => MarketTownPage());
                return;
            }
            page.Row(AgentStageName, "Reputação " + Math.Round(Agency.reputation), Agency.clients.Count + " de " + ClientCap + " clientes · comissão de " + Pct(CommissionRate));
            page.Stat("Reputação no ramo", Agency.reputation / 100f);
            foreach (var cl in Agency.clients)
            {
                var client = cl;
                var a = sim.GetCharacter(cl.id);
                if (a == null) continue;
                page.Button(a.FullName + " · " + TeamName(cl.teamId), "Confiança " + Math.Round(cl.trust) + (cl.pay > 0 ? " · contrato de " + GameCalendar.Money(sim.economy.Wage(cl.pay)) + " por estação" : " · sem contrato profissional"), () => ClientPage(client.id));
            }
            if (Agency.prospect != "" && Agency.prospectUntil >= sim.Today && sim.GetCharacter(Agency.prospect) != null)
                page.Text("Talento à vista: " + sim.GetCharacter(Agency.prospect).FullName + " (até " + GameCalendar.FormatDay(Agency.prospectUntil) + "), mais aberto a ouvir você.");
            if (Agency.request != "" && Agency.requestUntil >= sim.Today)
                page.Text("O " + TeamName(Agency.request) + " procura um reforço (até " + GameCalendar.FormatDay(Agency.requestUntil) + "): uma transferência para lá tem mais chance e comissão maior.");
            page.Button("Atletas da cidade", "Ver os times e propor representação", () => MarketTownPage());
        }

        public UiPage MarketTownPage()
        {
            var page = new UiPage { title = "Atletas da cidade" };
            page.rebuild = MarketTownPage;
            page.Text("Representar um atleta exige uma conversa de uma hora, no time dele, na sua cidade. A chance depende da sua reputação, da sua negociação, do quanto ele conhece você e do nível dele.");
            foreach (var t in S.teams)
            {
                var def = Def(t.id);
                if (def == null || def.town != PlayerTown) continue;
                var team = t;
                page.Button(def.name, sim.content.sports[def.sport].name, () => MarketPage(team));
            }
            return page;
        }

        public UiPage MarketPage(TeamState t)
        {
            var def = Def(t.id);
            var sport = Sport(def.sport);
            var page = new UiPage { title = def.name };
            page.rebuild = () => MarketPage(t);
            page.Row("Caixa do clube", GameCalendar.Money(ClubCash(t)), sport.name);
            foreach (var c in Squad(t))
            {
                var who = c;
                var client = ClientOf(c.id);
                string head = c.FullName + " · nível " + Math.Round(MemberLevel(c, t, sport)) + " · " + c.AgeYears(sim.Today) + " anos";
                if (client != null) { page.Row(head, "Seu cliente", "Confiança " + Math.Round(client.trust)); continue; }
                bool can = CanSign(c, out string why);
                page.Button(head, can ? "Propor representação · chance " + Pct(SignOdds(c)) : why, () => { sim.Notify(Sign(who).message); return null; }, can);
            }
            return page;
        }

        public UiPage ClientPage(string clientId)
        {
            var cl = ClientOf(clientId);
            var page = new UiPage { title = "Cliente" };
            page.rebuild = () => ClientPage(clientId);
            var a = sim.GetCharacter(clientId);
            var t = TeamOfAthlete(clientId);
            if (cl == null || a == null || t == null) { page.Text("Ele não é mais seu cliente."); return page; }
            var sport = Sport(Def(t.id).sport);
            page.Row(a.FullName, a.AgeYears(sim.Today) + " anos", TeamName(t.id) + " · " + sport.name + " · nível " + Math.Round(MemberLevel(a, t, sport)));
            page.Stat("Confiança em você", cl.trust / 100f, Math.Round(cl.trust) + " de 100");
            page.Row("Contrato profissional", cl.pay > 0 ? GameCalendar.Money(sim.economy.Wage(cl.pay)) : "Nenhum", cl.pay > 0 ? "Por estação, pago pelo clube · a sua comissão é de " + Pct(CommissionRate) : "O clube ainda não paga salário a ele");
            page.Row("Caixa do " + TeamName(t.id), GameCalendar.Money(ClubCash(t)), "O clube só paga o que o caixa sustenta");
            bool can = CanNegotiate(cl, out string why);
            float odds = ContractOdds(cl, false, out string note), oddsAsk = ContractOdds(cl, true, out string noteAsk);
            string what = cl.pay > 0 ? "Pedir aumento" : "Negociar contrato profissional";
            page.Button(what, can ? (odds > 0 ? "Salário de " + GameCalendar.Money(sim.economy.Wage(ContractPay(cl, false))) + " · chance " + Pct(odds) : note) : why, () => { sim.Notify(NegotiateContract(clientId, false).message); return null; }, can && odds > 0);
            page.Button(what + ", pedindo mais", can ? (oddsAsk > 0 ? "Salário de " + GameCalendar.Money(sim.economy.Wage(ContractPay(cl, true))) + " · chance " + Pct(oddsAsk) + " · se falhar, ele perde a confiança" : noteAsk) : why, () => { sim.Notify(NegotiateContract(clientId, true).message); return null; }, can && oddsAsk > 0);
            bool tr = CanTransfer(cl, out string whyT);
            page.Button("Negociar transferência", tr ? "Para outro time do mesmo esporte · a taxa vai do clube comprador ao vendedor" : whyT, () => TransferPage(clientId), tr);
            bool visit = CanVisit(cl, out string noV);
            page.Button("Visitar no time", visit ? "1 h · confiança +" + AG.contactTrust : noV, () => { sim.Notify(Visit(clientId).message); return null; }, visit);
            page.Button("Encerrar a parceria", cl.pay > 0 ? "O contrato negociado por você deixa de ser pago" : "Ele deixa a sua carteira", () => { sim.Notify(Release(clientId).message); return MarketTownPage(); });
            return page;
        }

        public UiPage TransferPage(string clientId)
        {
            var cl = ClientOf(clientId);
            var page = new UiPage { title = "Transferência" };
            page.rebuild = () => TransferPage(clientId);
            var a = sim.GetCharacter(clientId);
            if (cl == null || a == null) { page.Text("Ele não é mais seu cliente."); return page; }
            double fee = TransferFee(cl);
            page.Row(a.FullName, "Taxa " + GameCalendar.Money(fee), "Paga pelo clube comprador ao vendedor; a sua comissão sai do comprador");
            foreach (var to in Destinations(cl))
            {
                var dest = to;
                float odds = TransferOdds(cl, dest, out string note);
                bool wanted = Agency.request == dest.id && Agency.requestUntil >= sim.Today;
                page.Button(TeamName(dest.id), odds > 0 ? "Chance " + Pct(odds) + " · caixa " + GameCalendar.Money(ClubCash(dest)) + (wanted ? " · procura reforço" : "") : note,
                    () => { sim.Notify(NegotiateTransfer(clientId, dest.id).message); return null; }, odds > 0);
            }
            return page;
        }
    }
}
