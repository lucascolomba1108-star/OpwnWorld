using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>The business of music: pay and tax, the band, the labels and their contracts, records and sales, the charts, songs sold to other artists.</summary>
    public partial class MusicSystem
    {
        // ------------------------------------------------------------------ pay

        /// <summary>
        /// Pays the player a gross amount from an account, with the income tax withheld. The tax is the share of the week's pay
        /// that this amount adds (the brackets are weekly), so shows and sales of the same week add up as one pay.
        /// </summary>
        double Pay(string from, double gross, string memo)
        {
            gross = MathUtil.Round2(gross);
            if (gross <= 0) return 0;
            double tax = Math.Min(gross, Math.Max(0, sim.economy.IncomeTax(S.weekFees + gross) - sim.economy.IncomeTax(S.weekFees)));
            double net = gross - tax;
            double paid = sim.economy.TransferUpTo(from, P.accountId, net, memo);
            if (paid >= net - 0.5) sim.economy.TransferUpTo(from, Eco.treasuryAccountId, tax, "Imposto sobre a renda");
            S.weekFees += gross;
            if (paid > 0) { S.earned += paid; sim.economy.NoteEarned(paid); }
            return paid;
        }

        // ------------------------------------------------------------------ the band

        public List<CharacterState> BandMembers()
        {
            var list = new List<CharacterState>();
            if (S.band == null) return list;
            foreach (var id in S.band.members) { var c = sim.GetCharacter(id); if (c != null && c.alive) list.Add(c); }
            return list;
        }

        public float BandSkill()
        {
            var m = BandMembers();
            if (m.Count == 0) return 0f;
            float sum = 0;
            foreach (var c in m) sum += c.Skill("musica");
            return sum / m.Count;
        }

        /// <summary>How well the band plays together, 0..100: the affinity of the player with each one, and the rehearsals.</summary>
        public float Chemistry()
        {
            var m = BandMembers();
            if (m.Count == 0) return 0f;
            float sum = 0;
            foreach (var c in m) { var r = P.GetRelationship(c.id); sum += r != null ? r.affinity : 25f; }
            return MathUtil.Clamp100(sum / m.Count * 0.7f + Math.Min(30f, S.band.rehearsals * 1.5f));
        }

        public List<CharacterState> BandCandidates()
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P || c.AgeYears(sim.Today) < 14 || TownOf(c) != PlayerTown) continue;
                if (S.band != null && S.band.members.Contains(c.id)) continue;
                var r = P.GetRelationship(c.id);
                bool friend = r != null && (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend);
                if (!friend && c.Skill("musica") < 15f) continue;
                list.Add(c);
            }
            list.Sort((a, b) => { int d = CandidateScore(b).CompareTo(CandidateScore(a)); return d != 0 ? d : string.CompareOrdinal(a.id, b.id); });
            if (list.Count > 8) list.RemoveRange(8, list.Count - 8);
            return list;
        }

        float CandidateScore(CharacterState c) { var r = P.GetRelationship(c.id); return c.Skill("musica") + (r != null ? r.affinity : 0f) * 0.5f; }

        public float InviteOdds(CharacterState c)
        {
            var r = P.GetRelationship(c.id);
            return MathUtil.Clamp(0.2f + (r != null ? r.affinity : 20f) / 100f * 0.5f + c.Skill("musica") / 100f * 0.2f, 0.1f, 0.9f);
        }

        public bool CanInvite(CharacterState c, out string reason)
        {
            reason = "";
            if (c == null || !c.alive) { reason = "Escolha alguém"; return false; }
            if (sim.PlayerAge < 12) { reason = "A partir dos 12 anos"; return false; }
            if (S.band != null && S.band.members.Count >= B.bandMax) { reason = "A banda está completa (" + (B.bandMax + 1) + " pessoas)"; return false; }
            if (S.band != null && S.band.members.Contains(c.id)) { reason = "Já está na banda"; return false; }
            if (S.until.TryGetValue("invite:" + c.id, out long until) && until > sim.Today) { reason = "Tente de novo em " + (until - sim.Today) + " dias"; return false; }
            if (BestLevel() < 5f) { reason = "Aprenda o básico antes de montar uma banda (nível 5)"; return false; }
            return true;
        }

        void Join(CharacterState c)
        {
            if (S.band == null)
            {
                int a = (int)(Rng.Hash01(S.salt, Rng.StableHash("bandA")) * M.words.actFirst.Count) % M.words.actFirst.Count;
                int b = (int)(Rng.Hash01(S.salt + S.seq, Rng.StableHash("bandB")) * M.words.actSecond.Count) % M.words.actSecond.Count;
                S.band = new BandState { name = M.words.actFirst[a] + " " + M.words.actSecond[b], since = sim.Today };
            }
            S.band.members.Add(c.id);
            sim.relationships.Ensure(c);
        }

        public ActionResult Invite(CharacterState c, float? roll = null)
        {
            Ensure();
            if (!CanInvite(c, out string reason)) return ActionResult.Fail(reason);
            sim.relationships.Ensure(c);
            sim.time.Advance(30);
            if ((roll ?? Luck("invite")) < InviteOdds(c))
            {
                Join(c);
                string msg = c.firstName + " entrou para a banda " + S.band.name + ".";
                sim.Log(LogKind.Social, msg, true);
                sim.relationships.Adjust("npc", c.id, 2f);
                return ActionResult.Ok(msg);
            }
            S.until["invite:" + c.id] = sim.Today + B.bandInviteCooldown;
            return ActionResult.Fail(c.firstName + " agradeceu o convite, mas não pode agora.");
        }

        public ActionResult LeaveBand(string memberId = "")
        {
            if (S.band == null) return ActionResult.Fail("Você não tem banda");
            if (memberId == "")
            {
                string name = S.band.name;
                S.band = null;
                sim.Log(LogKind.Social, "A banda " + name + " acabou.", true);
                return ActionResult.Ok("A banda " + name + " acabou.");
            }
            var c = sim.GetCharacter(memberId);
            if (!S.band.members.Remove(memberId)) return ActionResult.Fail("Essa pessoa não está na banda");
            if (c != null) sim.relationships.Adjust("npc", memberId, -2f);
            if (S.band.members.Count == 0) S.band = null;
            return ActionResult.Ok((c != null ? c.firstName : "O músico") + " deixou a banda.");
        }

        public bool CanRehearse(out string reason)
        {
            reason = "";
            if (BandMembers().Count == 0) { reason = "Você não tem banda"; return false; }
            if (S.until.TryGetValue("rehearse", out long d) && d >= sim.Today) { reason = "Já ensaiou hoje"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>A rehearsal: the people of the band get to know each other, and play better together.</summary>
        public ActionResult Rehearse()
        {
            Ensure();
            if (!CanRehearse(out string reason)) return ActionResult.Fail(reason);
            S.until["rehearse"] = sim.Today;
            sim.activities.Perform(sim.content.activities["musica_ensaio"], 90, null, true);
            if (!P.alive || S.band == null) return ActionResult.Ok("");
            S.band.rehearsals++;
            foreach (var c in BandMembers()) sim.relationships.Adjust("npc", c.id, 1f);
            return ActionResult.Ok("Ensaio com " + S.band.name + ": entrosamento " + Math.Round(Chemistry()) + ".");
        }

        void BandSeason(long day)
        {
            if (S.band == null) return;
            long week = day / GameCalendar.DaysPerWeek;
            for (int i = S.band.members.Count - 1; i >= 0; i--)
            {
                string id = S.band.members[i];
                var c = sim.GetCharacter(id);
                string why = "";
                if (c == null || !c.alive) why = "";
                else if (TownOf(c) != PlayerTown) why = " se mudou";
                else
                {
                    var r = P.GetRelationship(id);
                    float aff = r != null ? r.affinity : 25f;
                    float chance = 0.03f + (Chemistry() < 30f ? 0.1f : 0f) + (aff < 25f ? 0.12f : 0f);
                    if (Roll("band:" + id, week) >= chance) continue;
                    why = " saiu da banda";
                }
                S.band.members.RemoveAt(i);
                if (c != null && c.alive) sim.Log(LogKind.Social, c.firstName + why + ".", true);
            }
            if (S.band.members.Count == 0) { sim.Log(LogKind.Social, "A banda " + S.band.name + " acabou: não sobrou ninguém.", true); S.band = null; }
        }

        // ------------------------------------------------------------------ labels and contracts

        /// <summary>What a label asks of an artist before it signs them: a name, a repertoire, fans.</summary>
        public bool Prepared(LabelDef l, out string why)
        {
            why = "";
            if (Fame < l.minFame) { why = "nome (fama " + Math.Round(Fame) + " de " + Math.Round(l.minFame) + ")"; return false; }
            if (SongCount < l.minSongs) { why = "repertório (" + SongCount + " de " + l.minSongs + " canções)"; return false; }
            if (Repertoire(l.minSongs) < l.minQuality) { why = "qualidade das canções (" + Math.Round(Repertoire(l.minSongs)) + " de " + Math.Round(l.minQuality) + ")"; return false; }
            if (S.fans < l.minFans) { why = "público (" + FansCount + " de " + l.minFans + " fãs)"; return false; }
            return true;
        }

        public LabelDef BestLabel()
        {
            LabelDef best = null;
            foreach (var l in M.labels) if (Prepared(l, out _) && (best == null || l.minFame > best.minFame)) best = l;
            return best;
        }

        public double AdvanceFor(LabelDef l) => Math.Round(sim.economy.Wage(l.advance * (0.6f + 0.8f * Fame / 100f)));

        public ContractState Contract => S.contract;
        public OfferState CurrentOffer => S.offer;

        string PickPlace(params string[] types)
        {
            foreach (string type in types)
                foreach (var p in sim.content.placeList)
                    if (p.type == type && sim.world.DistrictOf(p.id) == PlayerTown) return p.id;
            return null;
        }

        long NextWeekday(int weekday, int minAhead)
        {
            long d = sim.Today + minAhead;
            while (GameCalendar.Weekday(d) != weekday || S.gigs.Exists(g => g.day == d)) d++;
            return d;
        }

        /// <summary>A door of the opportunities opens: the effect of an opportunity of the domain "musica".</summary>
        void Offer(string kind)
        {
            switch (kind)
            {
                case "scout":
                case "demo":
                {
                    if (S.contract != null || S.offer != null) { sim.Log(LogKind.Career, "A gravadora ouviu o seu material, mas você já tem um caminho em andamento.", false); return; }
                    var l = BestLabel();
                    if (l == null)
                    {
                        // The ear is there, the name is not: what is missing comes with the answer.
                        var first = M.labels[0];
                        Prepared(first, out string why);
                        sim.Log(LogKind.Career, "A gravadora ouviu você e gostou, mas ainda falta: " + why + ".", true);
                        S.inspiration = Math.Min(40f, S.inspiration + 6f);
                        return;
                    }
                    S.offer = new OfferState { label = l.id, until = sim.Today + 21, advance = AdvanceFor(l), share = l.share };
                    string text = l.name + " quer assinar com você: adiantamento de " + GameCalendar.Money(S.offer.advance) + " e " + Math.Round(l.share * 100) + "% das vendas. O contrato está no aplicativo Carreira musical.";
                    sim.Log(LogKind.Career, text, true);
                    sim.phone.notices.Add("musica", "Proposta de gravadora", text);
                    return;
                }
                case "opening":
                {
                    if (S.gigs.Count >= B.gigsMax) { sim.Log(LogKind.Career, "O convite para abrir um show chegou, mas a sua agenda está cheia.", false); return; }
                    string place = PickPlace("venue", "theater", "nightclub");
                    if (place == null) return;
                    var g = Book("abertura", place, NextWeekday(4, 3), "convite");
                    sim.Log(LogKind.Career, "Você vai abrir um show em " + sim.content.PlaceName(place) + ", " + GameCalendar.FormatDay(g.day) + " às " + g.hour + "h.", true);
                    return;
                }
                case "festival":
                {
                    if (S.gigs.Count >= B.gigsMax) { sim.Log(LogKind.Career, "O convite do festival chegou, mas a sua agenda está cheia.", false); return; }
                    string place = PickPlace("plaza");
                    if (place == null) return;
                    var g = Book("festival", place, NextWeekday(5, 5), "convite");
                    sim.Log(LogKind.Career, "Você vai tocar no festival de " + sim.content.PlaceName(place) + ", " + GameCalendar.FormatDay(g.day) + " às " + g.hour + "h.", true);
                    return;
                }
                case "teaching":
                    S.teaching = true;
                    sim.Log(LogKind.Career, "Você agora dá aulas de música. O aplicativo Carreira musical mostra os horários.", true);
                    return;
                case "band":
                {
                    int formed = 0;
                    foreach (var c in BandCandidates())
                    {
                        if (S.band != null && S.band.members.Count >= B.bandMax) break;
                        if (formed >= 2) break;
                        Join(c);
                        formed++;
                        sim.Log(LogKind.Social, c.firstName + " entrou para a banda " + S.band.name + ".", true);
                    }
                    return;
                }
            }
        }

        public bool CanSign(out string reason)
        {
            reason = "";
            if (S.contract != null) { reason = "Você já tem contrato"; return false; }
            if (S.offer == null) { reason = "Não há proposta na mesa"; return false; }
            var l = Label(S.offer.label);
            if (l == null) { reason = "A gravadora não existe mais"; return false; }
            if (!Prepared(l, out string why)) { reason = "A gravadora recuou: falta " + why; return false; }
            return true;
        }

        public ActionResult AcceptOffer()
        {
            Ensure();
            if (!CanSign(out string reason)) { if (S.offer != null && reason.StartsWith("A gravadora recuou")) S.offer = null; return ActionResult.Fail(reason); }
            var l = Label(S.offer.label);
            double advance = S.offer.advance;
            string acc = LabelAccount(l);
            sim.economy.Transfer(Eco.worldAccountId, acc, advance, "Capital para o adiantamento");
            double paid = Pay(acc, advance, "Adiantamento: " + l.name);
            S.contract = new ContractState { label = l.id, since = sim.Today, seasonsLeft = l.termSeasons, share = S.offer.share, advance = advance, unrecouped = advance };
            S.offer = null;
            P.needs.Add("happiness", 12f);
            P.attr.Add("reputation", 1f);
            string msg = "Contrato assinado com " + l.name + ": adiantamento de " + GameCalendar.Money(paid) + " (já com o imposto), " + Math.Round(S.contract.share * 100) + "% das vendas depois que ele for recuperado.";
            sim.Log(LogKind.Career, msg, true);
            sim.phone.AddNews(P.firstName + " assina com a " + l.name, "A gravadora anunciou o novo contrato.");
            return ActionResult.Ok(msg);
        }

        public ActionResult DeclineOffer()
        {
            if (S.offer == null) return ActionResult.Fail("Não há proposta na mesa");
            S.offer = null;
            return ActionResult.Ok("Você recusou a proposta.");
        }

        public ActionResult Terminate()
        {
            Ensure();
            var c = S.contract;
            if (c == null) return ActionResult.Fail("Você não tem contrato");
            var l = Label(c.label);
            if (c.unrecouped > 0)
            {
                if (l == null || !sim.economy.Transfer(P.accountId, LabelAccount(l), c.unrecouped, "Rescisão: devolução do adiantamento"))
                    return ActionResult.Fail("Para rescindir é preciso devolver o adiantamento que falta recuperar: " + GameCalendar.Money(c.unrecouped));
            }
            S.contract = null;
            string msg = "Contrato com " + (l != null ? l.name : "a gravadora") + " rescindido.";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }

        // ------------------------------------------------------------------ records

        public double ReleaseCost(string kind) => sim.economy.Price(kind == "album" ? B.albumCost : B.singleCost);

        public bool CanRelease(string kind, List<SongState> songs, out string reason)
        {
            reason = "";
            if (kind != "single" && kind != "album") { reason = "Escolha single ou álbum"; return false; }
            int min = kind == "single" ? 1 : B.albumMin, max = kind == "single" ? 1 : B.albumMax;
            if (songs.Count < min) { reason = kind == "single" ? "Escolha uma canção" : "Um álbum leva de " + B.albumMin + " a " + B.albumMax + " canções"; return false; }
            if (songs.Count > max) { reason = "Canções demais para um " + kind; return false; }
            foreach (var s in songs)
            {
                if (s.sold) { reason = "\"" + s.title + "\" foi vendida a outro artista"; return false; }
                if (s.released) { reason = "\"" + s.title + "\" já saiu em disco"; return false; }
            }
            if (S.releases.Count >= 30) { reason = "O catálogo está cheio"; return false; }
            if (S.contract == null && sim.PlayerMoney < ReleaseCost(kind)) { reason = "Lançar por conta própria custa " + GameCalendar.Money(ReleaseCost(kind)); return false; }
            return true;
        }

        /// <summary>Puts a single or an album out. With a contract the label pays for it and reaches more people; alone, the player pays and keeps what is made.</summary>
        public ActionResult Release(string kind, List<string> songIds)
        {
            Ensure();
            var songs = new List<SongState>();
            foreach (var id in songIds ?? new List<string>()) { var s = Song(id); if (s != null && !songs.Contains(s)) songs.Add(s); }
            if (!CanRelease(kind, songs, out string reason)) return ActionResult.Fail(reason);
            var contract = S.contract;
            var label = contract != null ? Label(contract.label) : null;
            if (label == null && !sim.economy.Transfer(P.accountId, Eco.worldAccountId, ReleaseCost(kind), "Estúdio e prensagem")) return ActionResult.Fail("Dinheiro insuficiente");
            float sum = 0;
            foreach (var s in songs) sum += s.quality;
            var r = new ReleaseState
            {
                id = "rel_" + (++S.seq), kind = kind, day = sim.Today, label = label != null ? label.id : "",
                share = label != null ? contract.share : 1f - B.distributionFee,
                quality = MathUtil.Clamp100(sum / songs.Count + (label != null ? 5f : 0f)),
                buzz = label != null ? label.buzz : 0f
            };
            r.title = kind == "single" ? songs[0].title : MakeTitle(songs[0].style, S.salt + S.seq * 31L);
            foreach (var s in songs) { s.released = true; r.songs.Add(s.id); }
            S.releases.Add(r);
            if (contract != null) contract.releases++;
            sim.events.SetMark("m_disco_lancado");
            P.needs.Add("happiness", 8f);
            string msg = (kind == "album" ? "Álbum \"" : "Single \"") + r.title + "\" lançado" + (label != null ? " pela " + label.name : " por conta própria") + ".";
            sim.Log(LogKind.Career, msg, true);
            sim.phone.AddNews(P.firstName + " lança \"" + r.title + "\"", "Novo " + (kind == "album" ? "álbum" : "single") + " de " + ActNameOfPlayer() + ".");
            return ActionResult.Ok(msg);
        }

        public ActionResult Promote(string releaseId, double money)
        {
            ReleaseState r = null;
            foreach (var x in S.releases) if (x.id == releaseId) r = x;
            if (r == null || !r.active) return ActionResult.Fail("Só se divulga um disco que ainda está nas lojas");
            if (r.buzz >= B.promoMaxBuzz) return ActionResult.Fail("A divulgação já está no máximo");
            if (!sim.economy.Transfer(P.accountId, Eco.worldAccountId, money, "Divulgação: " + r.title)) return ActionResult.Fail("Dinheiro insuficiente");
            r.buzz = Math.Min(B.promoMaxBuzz, r.buzz + (float)(money / sim.economy.Price(B.promoPerBuzz)));
            return ActionResult.Ok("Divulgação de \"" + r.title + "\": " + Math.Round(r.buzz) + " de " + B.promoMaxBuzz + ".");
        }

        string ActNameOfPlayer() => S.band != null ? S.band.name : P.FullName;

        public ReleaseState Release(string id) { foreach (var x in S.releases) if (x.id == id) return x; return null; }

        /// <summary>Units a record sells in a season: the fans, the reach of the label, the quality and the publicity, wearing off with the weeks.</summary>
        public long Units(ReleaseState r, long season)
        {
            var label = r.label != "" ? Label(r.label) : null;
            float reach = label != null ? label.reach : B.independentReach;
            bool single = r.kind == "single";
            float pool = S.fans * (single ? 0.35f : 0.14f) + reach * (0.5f + Fame / 100f);
            float appeal = 0.2f + (float)Math.Pow(r.quality / 100f, 1.6);
            float decay = (float)Math.Pow(single ? 0.5 : 0.72, r.seasons);
            float luck = 0.8f + 0.4f * Roll(r.id, season);
            return (long)Math.Round(pool * appeal * (1f + r.buzz / 100f) * decay * luck);
        }

        /// <summary>The season that ended: what each record sold, who got paid, the charts, the rights, the end of the contract.</summary>
        void SettleSeason(long day)
        {
            long season = GameCalendar.SeasonIndex(day) - 1;
            var contract = S.contract;
            double seasonGross = 0;
            foreach (var r in S.releases)
            {
                if (!r.active) continue;
                long units = Units(r, season);
                r.lastUnits = units; r.lastSeason = season; r.units += units; r.seasons++;
                r.buzz *= 0.75f;
                double price = r.kind == "album" ? B.albumPrice : B.singlePrice;
                double gross = MathUtil.Round2(sim.economy.Price(price) * units);
                r.revenue += gross;
                seasonGross += gross;
                var label = r.label != "" ? Label(r.label) : null;
                if (gross > 0 && label != null)
                {
                    string acc = LabelAccount(label);
                    sim.economy.Transfer(Eco.worldAccountId, acc, gross, "Vendas: " + r.title);
                    double mine = MathUtil.Round2(gross * r.share);
                    if (contract != null && contract.label == label.id && contract.unrecouped > 0)
                    {
                        double recoup = Math.Min(mine, contract.unrecouped);
                        contract.unrecouped = MathUtil.Round2(contract.unrecouped - recoup);
                        mine -= recoup;
                    }
                    if (mine > 0) Pay(acc, mine, "Direitos de venda: " + r.title);
                }
                else if (gross > 0) Pay(Eco.worldAccountId, gross * r.share, "Vendas: " + r.title);
                if (units > 0) AddFans(units * (label != null ? 0.05f : 0.04f));
            }
            S.lastSales = seasonGross;

            // The chart of the week, and the records that made it.
            var chart = BuildChart(season, true);
            foreach (var e in chart)
            {
                if (!e.mine) continue;
                foreach (var r in S.releases)
                {
                    if (r.title != e.title || r.lastSeason != season) continue;
                    if (r.peak == 0 || e.rank < r.peak) r.peak = e.rank;
                    if (e.rank <= B.chartHit && e.units > 0)
                    {
                        if (S.hits == 0) { sim.Log(LogKind.Career, "\"" + r.title + "\" entrou entre os " + B.chartHit + " primeiros da parada de sucessos.", true); sim.phone.AddNews("\"" + r.title + "\" é sucesso", ActNameOfPlayer() + " chega ao topo da parada."); }
                        S.hits++;
                        sim.events.SetMark("m_primeiro_sucesso");
                        AddFans(e.units * 0.3f);
                    }
                }
            }
            foreach (var r in S.releases)
                if (r.active && (r.seasons >= (r.kind == "single" ? 6 : 12) || (r.lastSeason == season && r.lastUnits < 3))) r.active = false;

            // The rights of songs sold to other artists.
            for (int i = S.songs.Count - 1; i >= 0; i--)
            {
                var s = S.songs[i];
                if (!s.sold || s.rightsLeft <= 0) continue;
                double pay = Math.Round(sim.economy.Wage(s.rights * Math.Pow(0.88, B.rightsSeasons - s.rightsLeft)));
                Pay(Eco.worldAccountId, pay, "Direitos de \"" + s.title + "\"");
                if (--s.rightsLeft == 0) S.songs.RemoveAt(i);
            }

            if (contract != null && --contract.seasonsLeft <= 0)
            {
                var l = Label(contract.label);
                string name = l != null ? l.name : "a gravadora";
                S.contract = null;
                if (contract.releases == 0 && contract.unrecouped > 0 && l != null)
                {
                    // Nothing was delivered: the label asks for its advance back, as far as the artist can give it.
                    double back = sim.economy.TransferUpTo(P.accountId, LabelAccount(l), contract.unrecouped, "Adiantamento não cumprido");
                    P.attr.Add("reputation", -1f);
                    sim.Log(LogKind.Career, "O contrato com " + name + " acabou sem nenhum disco: a gravadora cobrou o adiantamento de volta (" + GameCalendar.Money(back) + ").", true);
                }
                else sim.Log(LogKind.Career, "O contrato com " + name + " chegou ao fim. O que ainda estava por recuperar foi perdoado.", true);
            }
            while (S.releases.Count > 30) S.releases.RemoveAt(0);
        }

        // ------------------------------------------------------------------ the charts

        public string ActName(long seed)
        {
            var w = M.words;
            int a = Math.Min(w.actFirst.Count - 1, (int)(Rng.Hash01(seed, Rng.StableHash("af")) * w.actFirst.Count));
            int b = Math.Min(w.actSecond.Count - 1, (int)(Rng.Hash01(seed, Rng.StableHash("as")) * w.actSecond.Count));
            return w.actFirst[a] + " " + w.actSecond[b];
        }

        public const int ChartActs = 14;

        /// <summary>The chart of a season: imaginary acts that come and go (all drawn from hashes) against the player's records.</summary>
        public List<ChartEntry> BuildChart(long season, bool all = false)
        {
            var list = new List<ChartEntry>();
            long era = season / 8;
            for (int i = 0; i < ChartActs; i++)
            {
                float h = Rng.Hash01(S.salt + season * 131L + i, Rng.StableHash("chartunits"));
                long units = (long)Math.Round(20f + 1500f * Math.Pow(h, 3.2));
                list.Add(new ChartEntry { act = ActName(S.salt + era * 977L + i * 131L), title = MakeTitle(i % 6 == 0 ? "agito" : "pop", S.salt + (season / 3) * 7919L + i * 104729L), units = units });
            }
            foreach (var r in S.releases)
                if (r.lastSeason == season && r.lastUnits > 0)
                    list.Add(new ChartEntry { act = ActNameOfPlayer(), title = r.title, units = r.kind == "album" ? r.lastUnits / 2 : r.lastUnits, mine = true });
            list.Sort((a, b) =>
            {
                int d = b.units.CompareTo(a.units);
                if (d != 0) return d;
                if (a.mine != b.mine) return a.mine ? 1 : -1;
                return string.CompareOrdinal(a.act, b.act);
            });
            for (int i = 0; i < list.Count; i++) list[i].rank = i + 1;
            if (!all && list.Count > B.chartSize) list.RemoveRange(B.chartSize, list.Count - B.chartSize);
            return list;
        }

        /// <summary>The chart of the last full season.</summary>
        public List<ChartEntry> Chart() => BuildChart(GameCalendar.SeasonIndex(sim.Today) - 1);

        // ------------------------------------------------------------------ selling a song

        public double SongPrice(SongState s) =>
            Math.Round(sim.economy.Wage(B.songSalePrice * (0.3f + 2.2f * (float)Math.Pow(s.quality / 100f, 1.5)) * (0.6f + 1.4f * Fame / 100f)));

        public bool CanSell(SongState s, out string reason)
        {
            reason = "";
            if (s == null) { reason = "Essa canção não existe"; return false; }
            if (s.sold) { reason = "Já foi vendida"; return false; }
            if (s.released) { reason = "Já saiu em disco"; return false; }
            if (s.quality < 25f) { reason = "Nenhum artista compra uma canção ainda crua (qualidade 25)"; return false; }
            if (sim.PlayerAge < 16) { reason = "A partir dos 16 anos"; return false; }
            return true;
        }

        /// <summary>Sells a song to another artist: money now, and a share of what it earns every week afterwards. The song leaves the player's set.</summary>
        public ActionResult SellSong(string songId)
        {
            Ensure();
            var s = Song(songId);
            if (!CanSell(s, out string reason)) return ActionResult.Fail(reason);
            double price = SongPrice(s);
            s.buyer = ActName(S.salt + Rng.StableHash(s.id));
            double got = Pay(Eco.worldAccountId, price, "Venda da canção \"" + s.title + "\"");
            s.sold = true;
            s.rights = B.rightsPerSeason * (float)Math.Pow(s.quality / 100f, 2) * (0.5f + Fame / 100f);
            s.rightsLeft = B.rightsSeasons;
            string msg = "\"" + s.title + "\" foi vendida para " + s.buyer + ": " + GameCalendar.Money(got) + " na hora e direitos a cada semana pelas próximas " + B.rightsSeasons + ".";
            sim.Log(LogKind.Career, msg, true);
            return ActionResult.Ok(msg);
        }
    }
}
