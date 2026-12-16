using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>Appearances in public: busking, open mic, paid shows, openings and festivals. Each one is decided in one or two moments (events of context "show").</summary>
    public partial class MusicSystem
    {
        public const int ArriveBefore = 60, ArriveAfter = 60;   // minutes around the hour of a booked show
        public const int StreetPerDay = 2;

        string PlaceType(string placeId) => placeId != null && sim.content.places.TryGetValue(placeId, out var p) ? p.type : "";

        public GigState GigAt(string placeId, long day)
        {
            foreach (var g in S.gigs) if (g.placeId == placeId && g.day == day) return g;
            return null;
        }

        public GigState Gig(string id) { foreach (var g in S.gigs) if (g.id == id) return g; return null; }

        /// <summary>The tier an open appearance at a place would be (street, open mic), or null when the place only has booked shows.</summary>
        public TierDef OpenTierAt(string placeId)
        {
            string type = PlaceType(placeId);
            var t = type == "plaza" ? Tier("rua") : type == "bar" ? Tier("microfone") : null;
            return t;
        }

        int Capacity(TierDef tier, string placeId) => tier.CapacityAt(PlaceType(placeId));

        // ------------------------------------------------------------------ pay of the house

        /// <summary>What a house pays for a night: its base pay, grown by the name of the artist (fame) and the kind of house.</summary>
        public double FeeFor(TierDef tier, string placeId)
        {
            float f = Fame / 80f;
            float scale = 0.8f + 5f * (float)Math.Pow(MathUtil.Clamp01(f), 1.5);
            string type = PlaceType(placeId);
            float house = type == "stadium" ? 4f : type == "venue" ? 1.6f : type == "theater" ? 1.4f : 1f;
            if (tier.id == "festival") { scale = 0.6f + 0.8f * scale / 2f; house = 1f; }
            if (tier.id == "abertura") { scale = 1f + scale * 0.15f; house = 1f; }
            return Math.Round(sim.economy.Wage(tier.fee * scale * house));
        }

        // ------------------------------------------------------------------ asking for a date

        public bool CanAsk(string placeId, out string reason)
        {
            reason = "";
            var tier = Tier("palco");
            string type = PlaceType(placeId);
            if (!tier.places.Contains(type)) { reason = "Aqui não há shows"; return false; }
            if (sim.PlayerAge < 16) { reason = "As casas só marcam artistas a partir dos 16 anos"; return false; }
            if (S.gigs.Count >= B.gigsMax) { reason = "A agenda já está cheia (" + B.gigsMax + " datas)"; return false; }
            foreach (var g in S.gigs) if (g.placeId == placeId) { reason = "Já há uma data marcada aqui: " + GameCalendar.FormatDay(g.day); return false; }
            if (S.until.TryGetValue("ask:" + placeId, out long until) && until > sim.Today) { reason = "Tente de novo em " + (until - sim.Today) + " dias"; return false; }
            if (PerformLevel() < tier.minLevel) { reason = "Chegue ao nível " + tier.minLevel + " no seu instrumento ou voz"; return false; }
            float need = tier.MinFameAt(type);
            if (Fame < need) { reason = "A casa só marca quem já tem público (nome de " + Math.Round(need) + " pontos; o seu: " + Math.Round(Fame) + "). Toque na praça e nos bares"; return false; }
            return true;
        }

        public float AskOdds(string placeId)
        {
            var tier = Tier("palco");
            float need = Math.Max(1f, tier.MinFameAt(PlaceType(placeId)));
            float r = 0.35f * MathUtil.Clamp01(Fame / (2f * need)) + 0.35f * MathUtil.Clamp01(Repertoire(4) / 70f) + 0.30f * MathUtil.Clamp01(PerformLevel() / 70f);
            return MathUtil.Clamp(0.1f + 0.8f * r, 0.05f, 0.95f);
        }

        long NextFreeDay(int minAhead, bool weekendOnly)
        {
            for (int pass = 0; pass < 2; pass++)
                for (long d = sim.Today + minAhead; d < sim.Today + minAhead + 21; d++)
                {
                    int wd = GameCalendar.Weekday(d);
                    bool good = wd >= 3 && wd <= 5 || (pass == 1 && !weekendOnly);
                    if (!good) continue;
                    bool taken = false;
                    foreach (var g in S.gigs) if (g.day == d) taken = true;
                    if (!taken) return d;
                }
            return sim.Today + minAhead;
        }

        GigState Book(string tierId, string placeId, long day, string origin)
        {
            var tier = Tier(tierId);
            var g = new GigState { id = "gig_" + (++S.seq), tier = tierId, placeId = placeId, day = day, hour = tier.from + 1, origin = origin, fee = FeeFor(tier, placeId) };
            S.gigs.Add(g);
            S.gigs.Sort((a, b) => a.day != b.day ? a.day.CompareTo(b.day) : string.CompareOrdinal(a.id, b.id));
            return g;
        }

        /// <summary>Goes to the house and asks for a date. <paramref name="roll"/> fixes the luck (tests).</summary>
        public ActionResult AskForDate(string placeId, float? roll = null)
        {
            Ensure();
            if (!CanAsk(placeId, out string reason)) return ActionResult.Fail(reason);
            sim.time.Advance(30);
            S.until["ask:" + placeId] = sim.Today + B.askCooldown;
            if ((roll ?? Luck("ask")) < AskOdds(placeId))
            {
                var g = Book("palco", placeId, NextFreeDay(2, false), "pedido");
                string msg = "Data marcada em " + sim.content.PlaceName(placeId) + ": " + GameCalendar.FormatDay(g.day) + ", às " + g.hour + "h, cachê de " + GameCalendar.Money(g.fee) + ".";
                sim.Log(LogKind.Career, msg, true);
                return ActionResult.Ok(msg);
            }
            P.needs.Add("happiness", -2);
            return ActionResult.Fail("A casa agradeceu, mas a agenda está fechada. Volte com mais repertório e mais público.");
        }

        // ------------------------------------------------------------------ playing

        public bool CanPlay(TierDef tier, string placeId, out string reason)
        {
            reason = "";
            if (tier == null) { reason = "Aqui não há como se apresentar"; return false; }
            if (S.show != null) { reason = "Você já está no palco"; return false; }
            if (sim.PlayerAge < (tier.id == "rua" ? 10 : 16)) { reason = tier.id == "rua" ? "A partir dos 10 anos" : "A partir dos 16 anos"; return false; }
            if (sim.world.DistrictOf(placeId) != PlayerTown) { reason = "Fica em " + sim.travel.DistrictName(sim.world.DistrictOf(placeId)); return false; }
            if (PerformLevel() < tier.minLevel) { reason = "Chegue ao nível " + tier.minLevel + " em um instrumento (ou na voz)"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            var gig = GigAt(placeId, sim.Today);
            if (tier.id == "rua" || tier.id == "microfone")
            {
                if (hour < tier.from || hour >= tier.to) { reason = "Das " + tier.from + "h às " + tier.to + "h"; return false; }
                if (tier.id == "rua" && S.streetDay == sim.Today && S.streetToday >= StreetPerDay) { reason = "Hoje já foram duas apresentações na rua"; return false; }
                if (tier.id == "microfone" && S.micDay == sim.Today) { reason = "Hoje você já subiu ao microfone"; return false; }
                return true;
            }
            if (gig == null || gig.tier != tier.id) { reason = "Não há data marcada hoje"; return false; }
            long start = gig.day * GameCalendar.MinutesPerDay + gig.hour * 60;
            if (sim.Now < start - ArriveBefore) { reason = "A passagem de som começa às " + (gig.hour - 1) + "h"; return false; }
            if (sim.Now > start + ArriveAfter) { reason = "O show começou sem você"; return false; }
            return true;
        }

        /// <summary>Goes on stage. The time of the show passes and the moments come as decisions; the night is settled after the last one.</summary>
        public ActionResult Play(string tierId, string placeId)
        {
            Ensure();
            var tier = Tier(tierId);
            if (!CanPlay(tier, placeId, out string reason)) return ActionResult.Fail(reason);
            var gig = GigAt(placeId, sim.Today);
            if (tier.id != "rua" && tier.id != "microfone" && gig != null)
            {
                long start = gig.day * GameCalendar.MinutesPerDay + gig.hour * 60;
                if (sim.Now < start) sim.time.Advance((int)(start - sim.Now), sim.content.activities["rest"]);
            }
            if (tier.id == "rua") { if (S.streetDay != sim.Today) { S.streetDay = sim.Today; S.streetToday = 0; } S.streetToday++; }
            if (tier.id == "microfone") S.micDay = sim.Today;
            S.show = new ShowPlay { tier = tier.id, placeId = placeId, gigId = gig != null && gig.tier == tier.id ? gig.id : "", moments = tier.moments, fee = gig != null ? gig.fee : 0 };
            sim.activities.Perform(sim.content.activities[tier.activity], tier.minutes, placeId, true);
            if (!P.alive || S.show == null) return ActionResult.Ok("O show terminou.");
            if (S.show.moments > 0 && AskNext(tier, placeId)) return ActionResult.Ok("As luzes se apagam em " + sim.content.PlaceName(placeId) + ".");
            return ActionResult.Ok(Conclude());
        }

        string MomentPerson(string placeId)
        {
            if (S.band != null)
                foreach (var id in S.band.members) { var c = sim.GetCharacter(id); if (c != null && c.alive) return c.id; }
            var biz = sim.BusinessAt(placeId);
            if (biz != null)
                foreach (var id in biz.employeeIds) { var c = sim.GetCharacter(id); if (c != null && c.alive && c != P) return c.id; }
            return "";
        }

        bool AskNext(TierDef tier, string placeId)
        {
            var play = S.show;
            if (play == null || sim.events.HasPending) return false;
            var pool = new List<EventDef>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != "show" || play.used.Contains(ev.id) || ev.choices.Count < 2) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                pool.Add(ev);
                total += Math.Max(0.01f, ev.weight);
            }
            if (pool.Count == 0) return false;
            float r = Luck("moment") * total;
            EventDef pick = pool[pool.Count - 1];
            foreach (var ev in pool) { r -= Math.Max(0.01f, ev.weight); if (r <= 0) { pick = ev; break; } }
            play.used.Add(pick.id);
            sim.events.Ask(pick, MomentPerson(placeId));
            return true;
        }

        /// <summary>A moment of the show was decided: the next comes, or the night closes. Returns what to tell the player.</summary>
        public string AfterMoment()
        {
            var play = S.show;
            if (play == null) return "";
            play.asked++;
            if (play.asked < play.moments && !sim.state.meta.gameOver && AskNext(Tier(play.tier), play.placeId)) return "";
            return Conclude();
        }

        /// <summary>How well the night went, 0..100: the player's level, the set, charisma and mood, the band, and what the moments decided.</summary>
        float ShowScore(TierDef tier, ShowPlay play, List<SongState> set, out float coverShare)
        {
            float perf = PerformLevel();
            float coverQ = Math.Min(CoverCap, 0.55f * perf);
            float sum = 0;
            foreach (var s in set) sum += Effective(s);
            int covers = Math.Max(0, tier.songs - set.Count);
            coverShare = tier.songs > 0 ? covers / (float)tier.songs : 0f;
            float repertoire = (sum + covers * coverQ) / Math.Max(1, tier.songs);
            float mood = P.needs.happiness * 0.6f + (100f - P.needs.stress) * 0.4f;
            float own = 0.40f * perf + 0.35f * repertoire + 0.15f * P.attr.charisma + 0.10f * mood;
            if (BandMembers().Count > 0) own = 0.6f * own + 0.4f * BandSkill() + (Chemistry() - 40f) / 12f;
            return MathUtil.Clamp100(own + play.points * 3f);
        }

        List<SongState> SetFor(TierDef tier)
        {
            var list = new List<SongState>();
            foreach (var s in S.songs) if (!s.sold) list.Add(s);
            list.Sort((a, b) => { int d = Effective(b).CompareTo(Effective(a)); return d != 0 ? d : string.CompareOrdinal(a.id, b.id); });
            if (list.Count > tier.songs) list.RemoveRange(tier.songs, list.Count - tier.songs);
            return list;
        }

        /// <summary>How much the town likes the kind of music being played, -1..1 (people who love its taste against those who dislike it).</summary>
        float TasteMatch(string style)
        {
            var st = PhoneMedia.StyleOf(style);
            if (st == null) return 0f;
            int n = 0, score = 0;
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P || c.AgeYears(sim.Today) < 14 || TownOf(c) != PlayerTown) continue;
                score += sim.bonds.Feeling(c, st.taste);
                if (++n >= 30) break;
            }
            return n > 0 ? score / (float)n : 0f;
        }

        string DominantStyle(List<SongState> set)
        {
            var weight = new Dictionary<string, float>();
            foreach (var s in set) weight[s.style] = (weight.TryGetValue(s.style, out var w) ? w : 0f) + Effective(s);
            string best = "pop";
            float top = -1;
            foreach (var kv in weight) if (kv.Value > top || (kv.Value == top && string.CompareOrdinal(kv.Key, best) < 0)) { best = kv.Key; top = kv.Value; }
            return best;
        }

        /// <summary>Pays an amount shared with the band: each member gets an equal part, the rest is the player's.</summary>
        double Disburse(string from, double total, string memo, bool house)
        {
            var members = BandMembers();
            double mine = total;
            if (members.Count > 0)
            {
                double each = Math.Floor(total / (members.Count + 1) * 100) / 100;
                foreach (var m in members) sim.economy.TransferUpTo(from, m.accountId, each, memo);
                mine = total - each * members.Count;
            }
            if (house) return Pay(from, mine, memo);
            double got = sim.economy.TransferUpTo(from, P.accountId, mine, memo);
            if (got > 0) { sim.economy.NoteEarned(got); S.earned += got; }
            return got;
        }

        /// <summary>The night is over: crowd, money, fans, name.</summary>
        string Conclude()
        {
            var play = S.show;
            S.show = null;
            if (play == null) return "";
            var tier = Tier(play.tier);
            if (tier == null) return "";
            string type = PlaceType(play.placeId);
            var set = SetFor(tier);
            float score = ShowScore(tier, play, set, out float coverShare);
            string style = DominantStyle(set);

            int cap = Capacity(tier, play.placeId);
            float fansEq = S.fans + 0.1f * sim.state.meta.Stat("followers");
            float occupancy = MathUtil.Clamp(0.10f + 0.55f * MathUtil.Clamp01(fansEq / (cap * 1.5f)) + 0.20f * score / 100f + 0.08f * TasteMatch(style), 0.05f, 1f);
            int bandSize = BandMembers().Count;
            int audience = (int)Math.Round(cap * occupancy * (1f + play.crowd / 100f) * (1f + 0.1f * bandSize));
            audience = Math.Max(1, Math.Min((int)(cap * 1.15f), audience));

            double index = Eco.priceIndex;
            double tips = MathUtil.Round2(audience * tier.tip * (0.4 + score / 100.0 * 1.2) * index);
            double spend = MathUtil.Round2(audience * tier.spend * index);
            var biz = sim.BusinessAt(play.placeId);
            string houseAccount = biz != null ? biz.accountId : Eco.worldAccountId;
            if (spend > 0 && biz != null && sim.economy.Transfer(Eco.worldAccountId, biz.accountId, spend, "Consumo durante o show")) biz.weekRevenue += spend;
            double got = 0;
            if (tips > 0)
            {
                got += TipsTo(tips);
            }
            double fee = 0;
            var gig = play.gigId != "" ? Gig(play.gigId) : null;
            if (gig != null)
            {
                fee = Math.Round(gig.fee * (0.85 + 0.4 * score / 100.0) * (1 + 0.2 * bandSize));
                if (biz == null) houseAccount = Eco.worldAccountId;
                got += Disburse(houseAccount, fee, "Cachê: " + sim.content.PlaceName(play.placeId), true);
            }

            // However loyal the house, one in five came for the first time (a room full of one's own fans still wins a few).
            float existing = Math.Min(audience * 0.8f, S.fans * 0.35f);
            float newFans = (audience - existing) * tier.convert * (0.3f + 1.2f * score / 100f) * (1f - 0.35f * coverShare) + play.fans;
            newFans = Math.Max(0, newFans);
            AddFans(newFans);

            foreach (var s in set) s.plays++;
            S.shows++;
            S.lastShowDay = sim.Today;
            S.bestCrowd = Math.Max(S.bestCrowd, audience);
            if (gig != null) S.gigs.Remove(gig);
            if (S.band != null) S.band.shows++;
            bool first = !sim.events.HasMark("m_primeiro_show");
            sim.events.SetMark("m_primeiro_show");
            P.needs.Add("happiness", 2f + score / 12f);
            P.attr.Add("reputation", tier.rep * score / 60f);
            P.attr.Add("charisma", 0.03f);
            if (score >= 60f && tier.id != "rua") sim.relationships.Adjust("friends", null, 0.4f);

            string where = sim.content.PlaceName(play.placeId);
            string text = tier.name + " (" + where + "): " + audience + (audience == 1 ? " pessoa" : " pessoas") + ", nota " + Math.Round(score) + ".";
            if (got > 0) text += " Você recebeu " + GameCalendar.Money(got) + ".";
            if (newFans >= 0.5f) text += " Ganhou cerca de " + (int)Math.Round(newFans) + (Math.Round(newFans) == 1 ? " fã." : " fãs.");
            if (first) text += " Foi o seu primeiro show.";
            sim.Log(LogKind.Career, text, tier.id != "rua");
            return text;
        }

        double TipsTo(double tips)
        {
            // Gorjetas come from the crowd (the rest of the city) and are shared with the band like any pay.
            return Disburse(Eco.worldAccountId, tips, "Gorjetas", false);
        }

        // ------------------------------------------------------------------ teaching

        public bool CanTeach(out string reason)
        {
            reason = "";
            if (!S.teaching) { reason = "Ninguém ainda chama você para dar aulas"; return false; }
            if (sim.PlayerAge < 18) { reason = "A partir dos 18 anos"; return false; }
            int week = (int)(sim.Today / GameCalendar.DaysPerWeek);
            if (S.teachWeek != week) { S.teachWeek = week; S.taughtThisWeek = 0; }
            if (S.taughtThisWeek >= B.teachPerWeek) { reason = "A agenda de alunos desta semana está completa"; return false; }
            int hour = GameCalendar.MinuteOfDay(sim.Now) / 60;
            if (hour < 9 || hour >= 20) { reason = "Aulas das 9h às 20h"; return false; }
            if (P.needs.energy < 15) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>An hour with a student: the pay comes from the families of the town (the world), taxed as work.</summary>
        public ActionResult Teach()
        {
            Ensure();
            if (!CanTeach(out string reason)) return ActionResult.Fail(reason);
            sim.activities.Perform(sim.content.activities["musica_ensinar"], B.teachMinutes, null, true);
            if (!P.alive) return ActionResult.Ok("");
            S.taughtThisWeek++;
            double pay = Math.Round(sim.economy.Wage(B.teachPay * (0.6f + 0.4f * PerformLevel() / 100f)));
            double got = Pay(Eco.worldAccountId, pay, "Aula de música");
            P.attr.Add("reputation", 0.05f);
            return ActionResult.Ok("Aula dada: " + GameCalendar.Money(got) + ".");
        }
    }
}
