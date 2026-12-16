using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>What the player sees of the musical career: the options at places and the pages of the "Carreira musical" app.</summary>
    public partial class MusicSystem
    {
        static string OddsWord(float odds) => odds >= 0.75f ? "chance alta" : odds >= 0.5f ? "boa chance" : odds >= 0.3f ? "chance média" : odds >= 0.12f ? "chance baixa" : "quase impossível";

        /// <summary>The style an instrument suits best (the first by name when two tie).</summary>
        public string BestStyle(InstrumentDef inst)
        {
            string best = PhoneMedia.Styles[0].id;
            float top = -1;
            foreach (var st in PhoneMedia.Styles)
            {
                float v = inst.styles.TryGetValue(st.id, out var f) ? f : 0f;
                if (v > top) { top = v; best = st.id; }
            }
            return best;
        }

        // ------------------------------------------------------------------ at places and people

        public void Collect(InteractionTarget target, List<InteractionOption> into)
        {
            if (P == null || !P.alive || sim.PlayerAge < 8) return;
            if (target.kind == TargetKind.Place) CollectPlace(target.placeId, into);
            else if (target.kind == TargetKind.Npc) CollectNpc(target.npcId, into);
        }

        void CollectPlace(string placeId, List<InteractionOption> into)
        {
            Ensure();
            string type = PlaceType(placeId);
            bool plays = BestLevel() > 0f || S.shows > 0 || S.songs.Count > 0;

            var open = OpenTierAt(placeId);
            var gig = GigAt(placeId, sim.Today);
            if (plays && open != null && sim.PlayerAge >= 10)
            {
                var tier = open;
                bool can = CanPlay(tier, placeId, out string why);
                into.Add(new InteractionOption
                {
                    id = "music_" + tier.id, label = tier.name,
                    detail = can ? GameCalendar.FormatDuration(tier.minutes) + " · " + (tier.tip > 0 ? "gorjetas e " : "") + "fãs · " + tier.moments + (tier.moments == 1 ? " decisão" : " decisões") : why,
                    enabled = can, progressVerb = "Tocando", execute = () => Play(tier.id, placeId)
                });
            }
            if (gig != null)
            {
                var tier = Tier(gig.tier);
                bool can = CanPlay(tier, placeId, out string why);
                into.Add(new InteractionOption
                {
                    id = "music_gig", label = "Subir ao palco: " + tier.name,
                    detail = can ? "às " + gig.hour + "h · cachê " + GameCalendar.Money(gig.fee) + " · " + tier.moments + " decisões" : why,
                    enabled = can, progressVerb = "No palco", execute = () => Play(tier.id, placeId)
                });
            }
            else if (plays && Tier("palco").places.Contains(type) && sim.PlayerAge >= 16)
            {
                bool can = CanAsk(placeId, out string why);
                into.Add(new InteractionOption
                {
                    id = "music_ask", label = "Pedir uma data de show",
                    detail = can ? "30 min · " + OddsWord(AskOdds(placeId)) + " · cachê de cerca de " + GameCalendar.Money(FeeFor(Tier("palco"), placeId)) : why,
                    enabled = can, progressVerb = "Falando com a casa", execute = () => AskForDate(placeId)
                });
            }

            bool home = P.homePlaceId == placeId;
            if (plays && (home || type == "plaza" || type == "park"))
            {
                var list = new List<InteractionOption>();
                foreach (var inst in M.instruments)
                {
                    if (!Owns(inst) || Level(inst.id) < 3f) continue;
                    var i = inst;
                    string style = BestStyle(i);
                    bool can = CanCompose(i, out string why);
                    list.Add(new InteractionOption
                    {
                        id = "compose_" + i.id, label = "Compor com " + i.name.ToLowerInvariant(), enabled = can, progressVerb = "Compondo",
                        detail = can ? "1 h 30 · estilo " + PhoneMedia.StyleOf(style).name + " (outros estilos no aplicativo) · qualidade esperada " + Math.Round(ComposeQuality(i, style, 0.5f)) : why,
                        execute = () => Compose(style, i.id)
                    });
                }
                if (list.Count == 0) list.Add(InteractionOption.Disabled("Compor uma canção", "Chegue ao nível 3 em um instrumento ou na voz"));
                into.Add(new InteractionOption { id = "music_compose", label = "Compor uma canção", detail = "Você escreve uma canção que fica no seu repertório", children = () => list });
            }
            if (plays && home)
            {
                var list = new List<InteractionOption>();
                foreach (var inst in M.instruments)
                {
                    var i = inst;
                    bool can = CanLearn(i, out string why);
                    if (can && Level(i.id) >= SoloCap) { can = false; why = "Daqui para a frente só com um professor"; }
                    list.Add(new InteractionOption
                    {
                        id = "practice_" + i.id, label = "Praticar " + i.name.ToLowerInvariant(), enabled = can, progressVerb = "Praticando",
                        detail = can ? "1 h · nível " + Math.Round(Level(i.id)) : why, execute = () => Practice(i.id)
                    });
                }
                into.Add(new InteractionOption { id = "music_practice", label = "Praticar música", detail = "Sozinho é mais devagar do que com um professor", children = () => list });
                if (BandMembers().Count > 0)
                {
                    bool can = CanRehearse(out string why);
                    into.Add(new InteractionOption { id = "music_rehearse", label = "Ensaiar com a banda", detail = can ? "1 h 30 · entrosamento " + Math.Round(Chemistry()) : why, enabled = can, progressVerb = "Ensaiando", execute = () => Rehearse() });
                }
            }
            if (S.teaching && (home || type == "community_center" || type == "school"))
            {
                bool can = CanTeach(out string why);
                into.Add(new InteractionOption { id = "music_teach", label = "Dar uma aula de música", detail = can ? "1 h · " + GameCalendar.Money(Math.Round(sim.economy.Wage(B.teachPay * (0.6f + 0.4f * PerformLevel() / 100f)))) : why, enabled = can, progressVerb = "Dando aula", execute = () => Teach() });
            }
        }

        void CollectNpc(string npcId, List<InteractionOption> into)
        {
            var npc = sim.GetCharacter(npcId);
            if (npc == null || !npc.alive || npc == P) return;
            Ensure();
            if (Teachers().Contains(npc))
            {
                var list = new List<InteractionOption>();
                foreach (var inst in M.instruments)
                {
                    var i = inst;
                    bool can = CanTakeLesson(i, npc, out string why);
                    list.Add(new InteractionOption
                    {
                        id = "lesson_" + i.id, label = "Aula de " + i.name.ToLowerInvariant(), enabled = can, progressVerb = "Em aula",
                        detail = can ? "1 h · " + GameCalendar.Money(LessonPrice(i, npc)) + " · nível " + Math.Round(Level(i.id)) : why, execute = () => Lesson(i.id, npc)
                    });
                }
                into.Add(new InteractionOption { id = "music_lessons", label = "Pedir uma aula de música", detail = npc.firstName + " toca bem: " + Math.Round(npc.Skill("musica")) + " de 100", children = () => list });
            }
            if (BestLevel() >= 5f && (npc.Skill("musica") >= 15f || P.GetRelationship(npc.id)?.kind == RelationKind.Friend))
            {
                bool can = CanInvite(npc, out string why);
                into.Add(new InteractionOption
                {
                    id = "music_invite", label = "Chamar para a banda", detail = can ? "30 min · " + OddsWord(InviteOdds(npc)) : why, enabled = can,
                    progressVerb = "Convidando", execute = () => Invite(npc)
                });
            }
        }

        // ------------------------------------------------------------------ the app

        string Plural(long n, string one, string many) => n + " " + (n == 1 ? one : many);

        public UiPage Page()
        {
            Ensure();
            var page = new UiPage { title = "Carreira musical" };
            page.rebuild = Page;
            var stage = Stage;
            page.subtitle = stage.name;
            page.Header("Seu nome");
            page.Row("Fama", stage.name, Math.Round(Fame) + " de 100 · " + FansCount + (FansCount == 1 ? " fã" : " fãs") + " · " + Math.Round(sim.state.meta.Stat("followers")) + " seguidores no Pixy");
            var next = NextStage;
            if (next != null) page.Stat("Rumo a: " + next.name, MathUtil.Clamp01((Fame - stage.min) / Math.Max(1f, next.min - stage.min)), Math.Round(Fame) + "/" + Math.Round(next.min));
            page.Row("Apresentações", S.shows.ToString(), "Maior plateia: " + S.bestCrowd + (S.hits > 0 ? " · " + Plural(S.hits, "semana de sucesso", "semanas de sucesso") : ""));
            if (S.earned > 0) page.Row("Ganhos com música", GameCalendar.Money(Math.Round(S.earned)), "Gorjetas, cachês, direitos e vendas, já com o imposto");
            if (!IsMusician) page.Text("Comece por um instrumento (violão, teclado ou bateria, vendidos em lojas e na casa de penhores) ou pela voz: pratique, tenha aulas e toque na praça.");

            page.Header("Carreira");
            page.Button("Instrumentos e voz", "Níveis, prática e aulas", () => InstrumentsPage());
            page.Button("Canções (" + SongCount + ")", "Compor, lançar e vender", () => SongsPage());
            page.Button("Agenda de shows", S.gigs.Count == 0 ? "Nenhuma data marcada" : Plural(S.gigs.Count, "data marcada", "datas marcadas"), () => GigsPage());
            page.Button("Banda", S.band != null ? S.band.name : "Montar uma banda", () => BandPage());
            page.Button("Gravadora e discos", S.contract != null ? "Contrato com " + Label(S.contract.label)?.name : S.offer != null ? "Há uma proposta na mesa" : "Contrato, lançamentos e vendas", () => LabelPage());
            page.Button("Parada de sucessos", "Os discos mais vendidos da semana", () => ChartPage());
            if (S.teaching)
            {
                bool can = CanTeach(out string why);
                page.Button("Dar uma aula", can ? "1 h · alunos desta semana: " + S.taughtThisWeek + " de " + B.teachPerWeek : why, () => { sim.Notify(Teach().message); return null; }, can);
            }
            return page;
        }

        public UiPage InstrumentsPage()
        {
            var page = new UiPage { title = "Instrumentos e voz" };
            page.rebuild = InstrumentsPage;
            var teachers = Teachers();
            foreach (var inst in M.instruments)
            {
                var i = inst;
                page.Header(i.name);
                page.Stat("Nível", Level(i.id) / 100f, Math.Round(Level(i.id)).ToString());
                if (!Owns(i)) { page.Text("Você precisa de: " + sim.content.items[i.item].name + ". Vendido em lojas, no shopping e na casa de penhores."); continue; }
                bool can = CanLearn(i, out string why);
                if (can && Level(i.id) >= SoloCap) { can = false; why = "Daqui para a frente só com um professor"; }
                page.Button("Praticar sozinho", can ? "1 h · mais devagar que uma aula" : why, () => { sim.Notify(Practice(i.id).message); return null; }, can);
                int shown = 0;
                foreach (var t in teachers)
                {
                    if (shown >= 3) break;
                    var teacher = t;
                    bool ok = CanTakeLesson(i, teacher, out string reason);
                    page.Button("Aula com " + teacher.FullName, ok ? GameCalendar.Money(LessonPrice(i, teacher)) + " · 1 h · ensina até o nível " + Math.Round(teacher.Skill("musica") + B.lessonCapMargin) : reason,
                        () => { sim.Notify(Lesson(i.id, teacher).message); return null; }, ok);
                    shown++;
                }
                if (teachers.Count == 0) page.Text("Não há ninguém na cidade que ensine música além de você: pratique sozinho.");
            }
            return page;
        }

        public UiPage SongsPage()
        {
            var page = new UiPage { title = "Canções" };
            page.rebuild = SongsPage;
            page.Row("Caderno", S.songs.Count + " de " + B.songLimit, "Repertório: qualidade média das três melhores " + Math.Round(Repertoire(3)));
            page.Header("Compor");
            bool any = false;
            foreach (var inst in M.instruments)
            {
                var i = inst;
                if (!Owns(i)) continue;
                bool can = CanCompose(i, out string why);
                if (Level(i.id) >= 3f) any = true;
                page.Button("Compor com " + i.name.ToLowerInvariant(), can ? "1 h 30 · escolha o estilo" : why, () => ComposePage(i), can);
            }
            if (!any) page.Text("É preciso nível 3 em um instrumento (ou na voz) para escrever uma canção.");
            page.Header("Seu repertório");
            if (S.songs.Count == 0) page.Text("Nenhuma canção ainda.");
            for (int k = S.songs.Count - 1; k >= 0; k--)
            {
                var s = S.songs[k];
                var song = s;
                string state = s.sold ? "vendida para " + s.buyer : s.released ? "em disco" : s.plays > 0 ? Plural(s.plays, "apresentação", "apresentações") : "inédita";
                page.Button(s.title, PhoneMedia.StyleOf(s.style)?.name + " · qualidade " + Math.Round(s.quality) + " · " + state, () => SongPage(song));
            }
            var free = FreeSongs();
            if (free.Count >= B.albumMin)
            {
                int n = Math.Min(B.albumMax, free.Count);
                var picked = free.GetRange(0, n);
                bool contract = S.contract != null;
                bool can = CanRelease("album", picked, out string why);
                page.Header("Álbum");
                page.Button("Lançar um álbum com as " + n + " melhores", can ? (contract ? "A gravadora paga o estúdio" : "Custa " + GameCalendar.Money(ReleaseCost("album"))) : why,
                    () => { sim.Notify(Release("album", Ids(picked)).message); return null; }, can);
            }
            return page;
        }

        List<SongState> FreeSongs()
        {
            var list = new List<SongState>();
            foreach (var s in S.songs) if (!s.sold && !s.released) list.Add(s);
            list.Sort((a, b) => { int d = b.quality.CompareTo(a.quality); return d != 0 ? d : string.CompareOrdinal(a.id, b.id); });
            return list;
        }

        static List<string> Ids(List<SongState> songs) { var l = new List<string>(); foreach (var s in songs) l.Add(s.id); return l; }

        UiPage ComposePage(InstrumentDef inst)
        {
            var page = new UiPage { title = "Compor com " + inst.name.ToLowerInvariant() };
            page.rebuild = () => ComposePage(inst);
            page.Text("Cada estilo combina de um jeito com o instrumento. A qualidade depende da sua habilidade, do nível, da criatividade e do seu humor.");
            foreach (var st in PhoneMedia.Styles)
            {
                var style = st;
                float fit = inst.styles.TryGetValue(style.id, out var f) ? f : 0f;
                page.Button(style.name, "Combina " + Math.Round(fit * 100) + "% · qualidade esperada " + Math.Round(ComposeQuality(inst, style.id, 0.5f)),
                    () => { sim.Notify(Compose(style.id, inst.id).message); return null; });
            }
            return page;
        }

        UiPage SongPage(SongState s)
        {
            var page = new UiPage { title = s.title };
            page.rebuild = () => Song(s.id) == null ? SongsPage() : SongPage(s);
            page.Row("Estilo", PhoneMedia.StyleOf(s.style)?.name ?? s.style, "Escrita com " + (Instrument(s.instrument)?.name.ToLowerInvariant() ?? "a voz") + " em " + GameCalendar.FormatDay(s.day));
            page.Stat("Qualidade", s.quality / 100f, Math.Round(s.quality).ToString());
            page.Row("Tocada ao vivo", s.plays.ToString(), "Quanto mais toca, melhor sai (até +8)");
            if (s.sold) { page.Row("Vendida", s.buyer, s.rightsLeft + " semanas de direitos por receber"); return page; }
            if (s.released) { page.Text("Já saiu em disco."); return page; }
            var self = s;
            bool can = CanRelease("single", new List<SongState> { s }, out string why);
            page.Button("Lançar como single", can ? (S.contract != null ? "A gravadora paga o estúdio" : "Custa " + GameCalendar.Money(ReleaseCost("single"))) : why,
                () => { sim.Notify(Release("single", new List<string> { self.id }).message); return null; }, can);
            bool sell = CanSell(s, out string no);
            page.Button("Vender para outro artista", sell ? GameCalendar.Money(SongPrice(s)) + " na hora e direitos a cada semana" : no, () => { sim.Notify(SellSong(self.id).message); return null; }, sell);
            page.Button("Descartar", "A canção sai do caderno", () => { sim.Notify(Discard(self.id).message); return null; });
            return page;
        }

        public UiPage GigsPage()
        {
            var page = new UiPage { title = "Agenda de shows" };
            page.rebuild = GigsPage;
            page.Header("Datas marcadas");
            if (S.gigs.Count == 0) page.Text("Nenhuma data. Casas de shows, boates e teatros marcam quem já tem público: peça uma data no balcão.");
            foreach (var g in S.gigs)
                page.Row(sim.content.PlaceName(g.placeId), GameCalendar.FormatDay(g.day), Tier(g.tier).name + " · às " + g.hour + "h · cachê " + GameCalendar.Money(g.fee));
            page.Header("Como crescer");
            foreach (var t in M.tiers)
            {
                if (t.id == "abertura" || t.id == "festival") continue;
                string where = "";
                foreach (var p in t.places) where += (where == "" ? "" : ", ") + (sim.content.placeTypes.TryGetValue(p, out var pt) ? pt.name.ToLowerInvariant() : p);
                page.Row(t.name, "nível " + t.minLevel + (t.minFame > 0 ? " · nome " + Math.Round(t.minFame) : ""), where + " · " + (t.fee > 0 ? "pago pela casa" : "gorjetas"));
            }
            page.Text("Convites para abrir shows de nomes maiores e para festivais chegam pela aba Oportunidades, para quem tem público e repertório.");
            page.Row("Seu nome", Stage.name, "Fama " + Math.Round(Fame) + " · repertório " + Math.Round(Repertoire(4)));
            return page;
        }

        public UiPage BandPage()
        {
            var page = new UiPage { title = "Banda" };
            page.rebuild = BandPage;
            if (S.band == null) page.Text("Você ainda não tem banda. Chame amigos ou músicos da cidade: o cachê é dividido por igual, o público cresce e a música fica melhor quando o grupo se dá bem.");
            else
            {
                page.Row(S.band.name, Plural(S.band.shows, "show", "shows"), "Entrosamento " + Math.Round(Chemistry()) + " · " + Plural(S.band.rehearsals, "ensaio", "ensaios"));
                foreach (var m in BandMembers())
                {
                    var member = m;
                    var r = P.GetRelationship(m.id);
                    page.Row(m.FullName, "música " + Math.Round(m.Skill("musica")), "Afinidade " + Math.Round(r != null ? r.affinity : 25f));
                    page.Button("Dispensar " + m.firstName, "Ele deixa a banda", () => { sim.Notify(LeaveBand(member.id).message); return null; });
                }
                bool can = CanRehearse(out string why);
                page.Button("Ensaiar", can ? "1 h 30 · sobe o entrosamento" : why, () => { sim.Notify(Rehearse().message); return null; }, can);
                page.Button("Acabar com a banda", "Cada um segue o seu caminho", () => { sim.Notify(LeaveBand().message); return null; });
            }
            page.Header("Quem poderia tocar com você");
            var cands = BandCandidates();
            if (cands.Count == 0) page.Text("Ninguém por perto com habilidade em música. Converse com as pessoas da cidade e faça amigos.");
            foreach (var c in cands)
            {
                var cand = c;
                bool can = CanInvite(cand, out string why);
                page.Button(cand.FullName, can ? "música " + Math.Round(cand.Skill("musica")) + " · " + OddsWord(InviteOdds(cand)) : why, () => { sim.Notify(Invite(cand).message); return null; }, can);
            }
            return page;
        }

        public UiPage LabelPage()
        {
            var page = new UiPage { title = "Gravadora e discos" };
            page.rebuild = LabelPage;
            page.Header("Contrato");
            var c = S.contract;
            if (c != null)
            {
                var l = Label(c.label);
                page.Row(l?.name ?? "Gravadora", Math.Round(c.share * 100) + "% das vendas", "Restam " + Plural(c.seasonsLeft, "semana", "semanas") + " de contrato");
                page.Row("Adiantamento", GameCalendar.Money(c.advance), c.unrecouped > 0 ? "Falta recuperar " + GameCalendar.Money(c.unrecouped) + " com as vendas" : "Recuperado: as vendas já chegam ao seu bolso");
                page.Button("Rescindir o contrato", c.unrecouped > 0 ? "É preciso devolver " + GameCalendar.Money(c.unrecouped) : "Sem custo", () => { sim.Notify(Terminate().message); return null; });
            }
            else page.Text("Sem contrato: você lança por conta própria, paga o estúdio e fica com as vendas (menos a taxa de distribuição), mas alcança menos gente.");
            if (S.offer != null)
            {
                var l = Label(S.offer.label);
                page.Header("Proposta na mesa");
                page.Row(l?.name ?? "Gravadora", GameCalendar.Money(S.offer.advance), Math.Round(S.offer.share * 100) + "% das vendas · vale até " + GameCalendar.FormatDay(S.offer.until));
                bool can = CanSign(out string why);
                page.Button("Assinar o contrato", can ? "O adiantamento entra na hora (com imposto)" : why, () => { sim.Notify(AcceptOffer().message); return null; }, can);
                page.Button("Recusar", "", () => { sim.Notify(DeclineOffer().message); return null; });
            }
            page.Header("As gravadoras");
            foreach (var l in M.labels)
            {
                bool ready = Prepared(l, out string why);
                page.Row(l.name, ready ? "pronto para assinar" : "falta: " + why, "Pede nome " + Math.Round(l.minFame) + ", " + l.minSongs + " canções de qualidade " + Math.Round(l.minQuality) + ", " + l.minFans + " fãs");
            }
            page.Text("Olheiros aparecem em shows; você também pode bater na porta enviando uma demo, na aba Oportunidades.");
            page.Header("Discos");
            if (S.releases.Count == 0) page.Text("Nenhum disco lançado. Escolha canções na aba Canções.");
            for (int i = S.releases.Count - 1; i >= 0; i--)
            {
                var r = S.releases[i];
                var rel = r;
                page.Row(r.title, r.kind == "album" ? "álbum" : "single", r.units + " vendidos · " + (r.peak > 0 ? "melhor posição " + r.peak + "º" : "fora da parada") + (r.active ? " · nas lojas" : " · fora de catálogo"));
                if (r.active && r.buzz < B.promoMaxBuzz)
                {
                    double cost = sim.economy.Price(B.promoPerBuzz * 10);
                    bool can = sim.PlayerMoney >= cost;
                    page.Button("Divulgar \"" + r.title + "\"", GameCalendar.Money(cost) + " · divulgação " + Math.Round(r.buzz), () => { sim.Notify(Promote(rel.id, cost).message); return null; }, can);
                }
            }
            return page;
        }

        public UiPage ChartPage()
        {
            var page = new UiPage { title = "Parada de sucessos" };
            page.rebuild = ChartPage;
            page.Text("As vendas da última semana. Os outros artistas são fictícios e mudam com o tempo.");
            foreach (var e in Chart())
                page.Row(e.rank + ". " + e.title + (e.mine ? " (você)" : ""), e.units + " vendas", e.act);
            return page;
        }
    }
}
