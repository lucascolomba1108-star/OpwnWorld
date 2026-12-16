using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What the player sees of the sports: the options at a team's ground and the pages of the Sports app.</summary>
    public partial class SportsSystem
    {
        static string OddsWord(float odds) => odds >= 0.75f ? "chance alta" : odds >= 0.5f ? "boa chance" : odds >= 0.3f ? "chance média" : odds >= 0.12f ? "chance baixa" : "quase impossível";

        // ------------------------------------------------------------------ at the ground

        public void Collect(InteractionTarget target, List<InteractionOption> into)
        {
            if (target.kind != TargetKind.Place || S.yearStart < 0) return;
            foreach (var def in sim.content.teamList)
            {
                if (def.home != target.placeId) continue;
                var t = Team(def.id);
                var sport = Sport(def.sport);
                if (t == null || sport == null) continue;
                var team = t;
                bool member = Me.teamId == t.id;

                // A match here today, for whoever wants a seat.
                var home = FixtureOn(t.id, sim.Today);
                if (home != null && home.home == t.id && !home.played && !(member && !Injured))
                {
                    var fixture = home;
                    bool can = CanWatch(fixture, out string why);
                    into.Add(new InteractionOption
                    {
                        id = "watch_" + t.id, label = "Assistir: " + TeamName(fixture.home) + " × " + TeamName(fixture.away),
                        detail = can ? sport.name + " · " + GameCalendar.Money(TicketPrice(sport)) + " · às " + Hour(sport.hour) : why,
                        enabled = can, progressVerb = "Torcendo", execute = () => Watch(fixture)
                    });
                }

                if (member)
                {
                    var f = FixtureOn(t.id, sim.Today);
                    if (f != null && !f.played)
                    {
                        bool can = CanPlay(out string why);
                        bool away = f.away == t.id;
                        into.Add(new InteractionOption
                        {
                            id = "play_" + t.id, label = (away ? "Ir com o time: " : "Jogar: ") + TeamName(f.home) + " × " + TeamName(f.away),
                            detail = can ? StageName(f.stage) + " · às " + Hour(sport.hour) + (IsStarter ? " · você começa jogando" : " · você começa no banco") : why,
                            enabled = can, progressVerb = "Jogando", execute = () => PlayMatch()
                        });
                    }
                    bool train = CanTrain(out string no);
                    into.Add(new InteractionOption
                    {
                        id = "train_" + t.id, label = "Treinar com o " + def.name, detail = train ? "1 h 30 · conta com o treinador e mantém o ritmo de jogo" : no,
                        enabled = train, progressVerb = "Treinando", execute = () => Train()
                    });
                }
                else
                {
                    bool can = CanTryout(t, out string why);
                    into.Add(new InteractionOption
                    {
                        id = "tryout_" + t.id, label = "Peneira do " + def.name, detail = can ? sport.name + " · 1 h 30 · " + OddsWord(TryoutOdds(t)) : why,
                        enabled = can, progressVerb = "Na peneira", execute = () => Tryout(team)
                    });
                }
                CollectCoaching(t, def, sport, into);
                CollectAgency(t, def, sport, into);
                bool fan = FanOf(sport.id) == t.id;
                into.Add(new InteractionOption
                {
                    id = "fan_" + t.id, label = fan ? "Deixar de torcer pelo " + def.name : "Torcer pelo " + def.name,
                    detail = fan ? "Os resultados deixam de mexer com você" : "Vitórias e títulos dele passam a alegrar você", instant = true, execute = () => Support(team.id)
                });
            }
        }

        // ------------------------------------------------------------------ the Sports app

        public UiPage Page()
        {
            Ensure(sim.Today);
            var page = new UiPage { title = "Esportes" };
            page.rebuild = Page;
            var t = MyTeam;
            page.Header("Meu time");
            if (t == null)
            {
                page.Text(sim.PlayerAge < 16
                    ? "Os times da cidade aceitam jogadores a partir dos 16 anos. Até lá, o caminho é o time da escola."
                    : "Você não joga em nenhum time. As peneiras acontecem nos campos e quadras de cada time.");
                if (Me.matches > 0) page.Row("Carreira", Me.matches + " partidas", Me.titles + (Me.titles == 1 ? " título" : " títulos"));
            }
            else AthleteRows(page, t);

            CoachSection(page);
            AgencySection(page);

            page.Header("Campeonatos");
            foreach (var sport in sim.content.sportList)
            {
                var s = sport;
                var table = Table(sport.id);
                if (table.Count == 0) continue;
                string fan = FanOf(sport.id);
                page.Button(sport.name, "Líder: " + TeamName(table[0].id) + " (" + table[0].points + " pts)" + (fan != "" ? " · você torce pelo " + TeamName(fan) : ""), () => SportPage(s));
            }
            return page;
        }

        void AthleteRows(UiPage page, TeamState t)
        {
            var def = Def(t.id);
            var sport = Sport(def.sport);
            var coach = Coach(t);
            page.Row(def.name, sport.name, (Me.pro ? "Profissional" : "Amador") + " · " + Position(t) + "º na tabela" + (coach != null ? " · treinador: " + coach.FullName : ""));
            page.Stat("Conceito com o treinador", Me.standing / 100f, IsStarter ? "Titular" : "Reserva");
            page.Stat("Ritmo de jogo", Me.form / 100f);
            if (Me.seasonMatches > 0)
                page.Row("Temporada", Me.seasonMatches + (Me.seasonMatches == 1 ? " partida" : " partidas"), Me.seasonUnits + " " + sport.units + " · nota média " + (Me.seasonRating / Me.seasonMatches).ToString("0.0"));
            page.Row("Carreira", Me.matches + (Me.matches == 1 ? " partida" : " partidas"), Me.units + " " + sport.units + " · " + Me.titles + (Me.titles == 1 ? " título" : " títulos"));
            if (Me.pro) page.Row("Contrato", GameCalendar.Money(sim.economy.Wage(Me.pay)), "Por estação, pago pelo clube");
            if (Injured) page.Text("Em recuperação até " + GameCalendar.FormatDay(Me.injuredUntil) + ": sem treinos nem jogos.");
            if (Me.absences > 0) page.Text("Faltas a jogos nesta temporada: " + Me.absences + " de " + MaxAbsences + ".");
            var next = NextFixture(t.id);
            if (next != null)
                page.Row("Próximo jogo", GameCalendar.FormatDay(next.day), (next.stage == "liga" ? "" : StageName(next.stage) + ": ") + TeamName(next.home) + " × " + TeamName(next.away) + ", às " + Hour(sport.hour));
            if (Me.offerPay > 0)
                page.Button("Assinar contrato profissional", GameCalendar.Money(sim.economy.Wage(Me.offerPay)) + " por estação · as faltas passam a pesar mais", () => { sim.Notify(SignContract().message); return null; });
            if (Me.invite != "" && Team(Me.invite) != null)
            {
                page.Button("Aceitar o convite do " + TeamName(Me.invite), "Time mais forte da mesma cidade" + (Me.pro ? " · salário 15% maior" : ""), () => { sim.Notify(AcceptInvite().message); return null; });
                page.Button("Recusar o convite", "Você fica onde está", () => { Me.invite = ""; return null; });
            }
            page.Button(S.auto ? "Ir aos jogos sozinho: ligado" : "Ir aos jogos sozinho: desligado",
                S.auto ? "Quando você não vai jogar por conta própria, o personagem vai, sem decidir os lances" : "Um jogo a que você não for conta como falta",
                () => { S.auto = !S.auto; return null; });
            page.Button("Sair do time", "Você deixa o " + def.name + " hoje", () => { sim.Notify(Leave().message); return null; });
        }

        public UiPage SportPage(SportDef sport)
        {
            var page = new UiPage { title = sport.name };
            page.rebuild = () => SportPage(sport);
            page.Header("Classificação");
            var table = Table(sport.id);
            for (int i = 0; i < table.Count; i++)
            {
                var t = table[i];
                int diff = t.scored - t.conceded;
                page.Button((i + 1) + ". " + TeamName(t.id) + (Me.teamId == t.id ? " (você)" : FanOf(sport.id) == t.id ? " ★" : ""),
                    t.points + " pts · " + t.played + "J " + t.wins + "V " + (sport.kind == "goals" ? t.draws + "E " : "") + t.losses + "D · saldo " + (diff > 0 ? "+" : "") + diff, () => TeamPage(t));
            }
            page.Text("Os quatro primeiros vão às semifinais; os vencedores decidem o título.");

            var fixtures = FixturesOf(sport.id);
            bool header = false;
            foreach (var f in fixtures)
            {
                if (f.played || f.day < sim.Today) continue;
                if (!header) { page.Header("Próximos jogos"); header = true; }
                page.Row(TeamName(f.home) + " × " + TeamName(f.away), GameCalendar.FormatDay(f.day), StageName(f.stage) + " · às " + Hour(sport.hour) + " · " + sim.content.PlaceName(Def(f.home).home));
            }
            header = false;
            int shown = 0;
            for (int i = fixtures.Count - 1; i >= 0 && shown < 6; i--)
            {
                var f = fixtures[i];
                if (!f.played) continue;
                if (!header) { page.Header("Últimos resultados"); header = true; }
                page.Row(ScoreLine(f), "", StageName(f.stage) + " · " + GameCalendar.FormatDay(f.day));
                shown++;
            }
            header = false;
            shown = 0;
            for (int i = S.titles.Count - 1; i >= 0 && shown < 8; i--)
            {
                if (S.titles[i].sport != sport.id) continue;
                if (!header) { page.Header("Campeões"); header = true; }
                page.Row(S.titles[i].year.ToString(), TeamName(S.titles[i].team));
                shown++;
            }
            return page;
        }

        public UiPage TeamPage(TeamState t)
        {
            var def = Def(t.id);
            var sport = Sport(def.sport);
            var page = new UiPage { title = def.name };
            page.rebuild = () => TeamPage(t);
            page.Row(sport.name, sim.travel.DistrictName(def.town), "Joga em " + sim.content.PlaceName(def.home));
            page.Row("Títulos", t.titles.ToString());
            page.Stat("Força", (t.rating - 35f) / 50f);
            page.Stat("Moral", (t.morale - 20f) / 60f);
            var coach = Coach(t);
            if (coach != null) page.Row("Treinador", coach.FullName, WorkLifeSystem.StyleName(sim.work.StyleOf(coach)));
            page.Header("Elenco");
            foreach (var c in Squad(t)) page.Row(c.FullName, c.AgeYears(sim.Today) + " anos", "Nível " + Math.Round(MemberLevel(c, t, sport)));
            if (Me.teamId == t.id) page.Row(P.FullName + " (você)", sim.PlayerAge + " anos", "Nível " + Math.Round(Ability(P, sport)));
            if (sim.PlayerAge >= 18) page.Button("Atletas do time (empresário)", "Propor representação a quem joga aqui", () => MarketPage(t));
            if (VacancyOpen(t)) page.Row("Cargo de treinador", "Vago", "Candidaturas pelo aplicativo, na seção Comissão técnica");
            bool fan = FanOf(sport.id) == t.id;
            page.Button(fan ? "Deixar de torcer por este time" : "Torcer por este time", fan ? "" : "Vitórias e títulos dele passam a alegrar você", () => { sim.Notify(Support(t.id).message); return null; });
            if (Me.teamId != t.id)
            {
                bool can = CanTryout(t, out string why);
                page.Text(can ? "Peneira: vá até " + sim.content.PlaceName(def.home) + " (" + OddsWord(TryoutOdds(t)) + ")." : "Peneira: " + why + ".");
            }
            return page;
        }
    }
}
