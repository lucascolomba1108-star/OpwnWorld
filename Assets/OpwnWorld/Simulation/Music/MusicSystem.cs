using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The musical career: instruments and voice with a level of their own, songs the player writes, appearances in
    /// public from the street corner to the festival, fans and fame, a record label, records and the charts, songs sold to
    /// other artists, a band and the doors (opportunities) that open to whoever prepared. Everything the clock does by
    /// itself (shows missed, sales, rights, the band, the charts) uses luck taken from hashes, never the game's dice.
    /// </summary>
    public partial class MusicSystem : IInteractionProvider
    {
        readonly Simulation sim;
        public MusicSystem(Simulation sim) { this.sim = sim; }

        MusicCareerState S => sim.state.music;
        CharacterState P => sim.Player;
        EconomyState Eco => sim.state.economy;
        MusicFile M => sim.content.music;
        MusicBalance B => sim.content.music.balance;

        /// <summary>Marks this system gives by itself.</summary>
        public static readonly string[] CodeMarks = { "m_primeiro_show", "m_primeiro_sucesso", "m_disco_lancado", "m_idolo" };

        public const int SoloCap = 75;
        public const float CoverCap = 45f;

        // ------------------------------------------------------------------ lookups

        public InstrumentDef Instrument(string id) => M.Instrument(id);
        public TierDef Tier(string id) => M.Tier(id);
        public LabelDef Label(string id) => M.Label(id);
        public MusicCareerState State => S;

        string PlayerTown
        {
            get
            {
                string d = sim.state.meta.districtId;
                return string.IsNullOrEmpty(d) ? sim.content.world.startDistrict : d;
            }
        }

        string TownOf(CharacterState c) => sim.world.DistrictOf(c.homePlaceId);

        /// <summary>Luck of a player's action: from a counter kept in the save, so it is the same in a loaded game.</summary>
        float Luck(string key) => Rng.Hash01(S.salt + (++S.rolls) * 7919L + sim.Today, Rng.StableHash(key));

        /// <summary>Luck of the clock: depends only on what is being decided.</summary>
        float Roll(string key, long n) => Rng.Hash01(n * 40503L + S.salt, Rng.StableHash(key));

        public void Ensure()
        {
            if (S.salt == 0 && P != null) S.salt = Rng.StableHash("music" + P.FullName) ^ (P.birthDay * 6151L) | 1L;
            foreach (var l in M.labels) EnsureAccount(l);
        }

        string LabelAccount(LabelDef l) => "acc_label_" + l.id;

        void EnsureAccount(LabelDef l)
        {
            // A fixed id: a label's account must not move the ids of whoever is born later.
            if (sim.GetAccount(LabelAccount(l)) == null)
                sim.Register(new AccountState { id = LabelAccount(l), ownerKind = "label", ownerId = l.id, name = l.name, balance = 0 });
        }

        // ------------------------------------------------------------------ levels, fame

        public float Level(string instrumentId) => instrumentId != null && S.levels.TryGetValue(instrumentId, out var v) ? v : 0f;

        public bool Owns(InstrumentDef i) => i != null && (i.voice || P.HasItem(i.item));

        /// <summary>The best level among what the player can play today (the voice always can).</summary>
        public float BestLevel(out InstrumentDef which)
        {
            which = null;
            float best = 0;
            foreach (var i in M.instruments)
            {
                if (!Owns(i)) continue;
                float l = Level(i.id);
                if (which == null || l > best) { best = l; which = i; }
            }
            return best;
        }

        public float BestLevel() => BestLevel(out _);

        /// <summary>What the player brings to the stage: the best of what they play, plus a little for each other string to the bow.</summary>
        public float PerformLevel()
        {
            float best = 0, second = 0;
            foreach (var i in M.instruments)
            {
                if (!Owns(i)) continue;
                float l = Level(i.id);
                if (l > best) { second = best; best = l; }
                else if (l > second) second = l;
            }
            return MathUtil.Clamp100(best + 0.1f * second);
        }

        public bool IsMusician => BestLevel() >= 8f || S.songs.Count > 0 || S.shows > 0;

        public float Fans => S.fans;
        public int FansCount => (int)Math.Round(S.fans);

        public float FansScore => MathUtil.Clamp100(25f * (float)Math.Log10(1f + S.fans / 10f));

        public float Fame => MathUtil.Clamp100(B.fameFans * FansScore + B.fameReputation * P.attr.reputation + B.fameRepertoire * Repertoire(3));

        public int StageIndex(float fame)
        {
            int idx = 0;
            for (int i = 0; i < M.fame.Count; i++) if (fame >= M.fame[i].min) idx = i;
            return idx;
        }

        public FameStageDef Stage => M.fame[StageIndex(Fame)];
        public FameStageDef NextStage { get { int i = StageIndex(Fame); return i + 1 < M.fame.Count ? M.fame[i + 1] : null; } }

        /// <summary>Gives fans (or takes them) and tells the player when a step of the ladder is reached.</summary>
        void AddFans(float n)
        {
            if (n == 0) return;
            S.fans = Math.Max(0, S.fans + n);
            if (n > 0) sim.state.meta.AddStat("followers", n * B.followersPerFan);
            int idx = StageIndex(Fame);
            if (idx > S.stage)
            {
                S.stage = idx;
                var st = M.fame[idx];
                string text = "Sua carreira subiu um degrau: " + st.name + ".";
                sim.Log(LogKind.Career, text, true);
                if (idx >= 2) sim.phone.AddNews(P.firstName + ": " + st.name, text);
                if (st.id == "idolo" || S.fans >= B.idolFans) sim.events.SetMark("m_idolo");
            }
        }

        /// <summary>Fans that come from publishing on Pixy (called when a post of the player gains followers).</summary>
        public void OnPublish(float followersGained)
        {
            if (followersGained <= 0 || !IsMusician) return;
            AddFansQuiet(followersGained * B.fansPerPost);
        }

        void AddFansQuiet(float n) { S.fans += n; }

        // ------------------------------------------------------------------ songs

        public List<SongState> Songs(bool usableOnly)
        {
            var list = new List<SongState>();
            foreach (var s in S.songs) if (!usableOnly || !s.sold) list.Add(s);
            return list;
        }

        public SongState Song(string id) { foreach (var s in S.songs) if (s.id == id) return s; return null; }

        /// <summary>A song is played better the more it was played: up to 8 points over what it was written with.</summary>
        public float Effective(SongState s) => Math.Min(100f, s.quality + Math.Min(8f, s.plays * 0.8f));

        /// <summary>Average quality of the best <paramref name="n"/> songs the player can play (0 with no songs).</summary>
        public float Repertoire(int n)
        {
            var q = new List<float>();
            foreach (var s in S.songs) if (!s.sold) q.Add(Effective(s));
            if (q.Count == 0) return 0f;
            q.Sort((a, b) => b.CompareTo(a));
            float sum = 0;
            int k = Math.Min(n, q.Count);
            for (int i = 0; i < k; i++) sum += q[i];
            return sum / k;
        }

        public int SongCount => Songs(true).Count;

        string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        public string MakeTitle(string style, long seed)
        {
            var w = M.words;
            var pool = new List<string>(w.nouns);
            if (w.styleNouns.TryGetValue(style ?? "", out var extra)) pool.AddRange(extra);
            int Pick(int count, string key) => Math.Min(count - 1, (int)(Rng.Hash01(seed, Rng.StableHash(key)) * count));
            string pattern = w.patterns[Pick(w.patterns.Count, "p")];
            string n = pool[Pick(pool.Count, "n")], n2 = pool[Pick(pool.Count, "n2")];
            if (n2 == n) n2 = pool[(pool.IndexOf(n) + 1) % pool.Count];
            string title = pattern.Replace("{N}", Cap(n)).Replace("{n2}", n2).Replace("{n}", n).Replace("{a}", w.adjectives[Pick(w.adjectives.Count, "a")])
                                  .Replace("{c}", w.cities[Pick(w.cities.Count, "c")]);
            return Cap(title);
        }

        string UniqueTitle(string style)
        {
            long seed = S.salt + (S.seq + 1) * 104729L;
            string title = MakeTitle(style, seed);
            for (int k = 2; TitleTaken(title) && k < 60; k++) title = MakeTitle(style, seed + k * 7919L);
            if (TitleTaken(title)) title += " " + (S.seq + 1);
            return title;
        }

        bool TitleTaken(string title) { foreach (var s in S.songs) if (s.title == title) return true; foreach (var r in S.releases) if (r.title == title) return true; return false; }

        /// <summary>How good a song would come out today: the craft (skill), the instrument or voice, the creativity and the mood.</summary>
        public float ComposeQuality(InstrumentDef inst, string style, float luck01)
        {
            float fit = inst != null && inst.styles.TryGetValue(style, out var f) ? f : 0.6f;
            float level = inst != null ? Level(inst.id) : 0f;
            float mood = P.needs.happiness * 0.6f + (100f - P.needs.stress) * 0.4f;
            float q = 4f + 0.28f * P.Skill("musica") + 0.30f * level * (0.6f + 0.4f * fit) + 0.18f * P.attr.creativity + 0.10f * mood
                    + Math.Min(10f, S.inspiration) + (luck01 - 0.5f) * 8f;
            return MathUtil.Clamp(q, 1f, 100f);
        }

        public bool CanCompose(InstrumentDef inst, out string reason)
        {
            reason = "";
            if (sim.PlayerAge < 10) { reason = "A partir dos 10 anos"; return false; }
            if (inst == null || !Owns(inst)) { reason = inst != null ? "Você precisa de: " + sim.content.items[inst.item].name : "Escolha um instrumento ou a voz"; return false; }
            if (Level(inst.id) < 3f) { reason = "Aprenda o básico de " + inst.name.ToLowerInvariant() + " antes (nível 3)"; return false; }
            if (S.songs.Count >= B.songLimit) { reason = "O caderno está cheio (" + B.songLimit + " canções): descarte alguma"; return false; }
            if (P.needs.energy < 10) { reason = "Você está cansado demais para compor"; return false; }
            return true;
        }

        /// <summary>Sits down and writes a song. Composing is a craft: the same afternoon is worth more to who prepared.</summary>
        public ActionResult Compose(string styleId, string instrumentId)
        {
            Ensure();
            var inst = Instrument(instrumentId);
            if (PhoneMedia.StyleOf(styleId) == null) return ActionResult.Fail("Escolha um estilo");
            if (!CanCompose(inst, out string reason)) return ActionResult.Fail(reason);
            sim.activities.Perform(sim.content.activities["musica_compor"], B.composeMinutes, null, true);
            if (!P.alive) return ActionResult.Ok("");
            float q = ComposeQuality(inst, styleId, Luck("compose"));
            var song = new SongState { id = "song_" + (++S.seq), style = styleId, instrument = inst.id, quality = (float)Math.Round(q, 1), day = sim.Today };
            song.title = UniqueTitle(styleId);
            S.songs.Add(song);
            S.inspiration = 0;
            P.attr.Add("creativity", 0.08f);
            P.needs.Add("happiness", 2f + q / 20f);
            string msg = "Nova canção: \"" + song.title + "\" (" + PhoneMedia.StyleOf(styleId).name + "), qualidade " + Math.Round(q) + ".";
            sim.Log(LogKind.Life, msg, q >= 70f);
            return ActionResult.Ok(msg);
        }

        public ActionResult Discard(string songId)
        {
            var s = Song(songId);
            if (s == null) return ActionResult.Fail("Essa canção não existe mais");
            if (s.released) return ActionResult.Fail("Uma canção que já saiu em disco fica no catálogo");
            if (s.sold && s.rightsLeft > 0) return ActionResult.Fail("Os direitos ainda estão rendendo");
            S.songs.Remove(s);
            return ActionResult.Ok("Você rasgou a página de \"" + s.title + "\".");
        }

        // ------------------------------------------------------------------ learning

        /// <summary>Residents of the player's town who can teach: musicians by trade or by gift.</summary>
        public List<CharacterState> Teachers()
        {
            var list = new List<CharacterState>();
            foreach (var c in sim.state.characters)
            {
                if (!c.alive || c == P || c.AgeYears(sim.Today) < 16) continue;
                bool trade = c.job != null && c.job.professionId == "musico";
                if (!trade && c.Skill("musica") < 30f) continue;
                if (TownOf(c) != PlayerTown) continue;
                list.Add(c);
            }
            list.Sort((a, b) => { int d = b.Skill("musica").CompareTo(a.Skill("musica")); return d != 0 ? d : string.CompareOrdinal(a.id, b.id); });
            if (list.Count > 6) list.RemoveRange(6, list.Count - 6);
            return list;
        }

        public double LessonPrice(InstrumentDef inst, CharacterState teacher) =>
            sim.economy.Price(inst.lessonPrice * (0.6f + 0.8f * (teacher != null ? teacher.Skill("musica") : 0f) / 100f));

        float GainFactor(float level) => (1f - Math.Min(level, 100f) / 100f * 0.6f) * (0.7f + 0.3f * P.attr.discipline / 100f);

        public bool CanLearn(InstrumentDef inst, out string reason)
        {
            reason = "";
            if (inst == null) { reason = "Escolha o que aprender"; return false; }
            if (sim.PlayerAge < 8) { reason = "A partir dos 8 anos"; return false; }
            if (!Owns(inst)) { reason = "Você precisa de: " + sim.content.items[inst.item].name + " (vendido em lojas e na casa de penhores)"; return false; }
            if (Level(inst.id) >= B.levelCap) { reason = "Nível máximo"; return false; }
            if (P.needs.energy < 10) { reason = "Você está cansado demais"; return false; }
            return true;
        }

        /// <summary>An hour alone with the instrument: slower than a lesson and it stops at <see cref="SoloCap"/>.</summary>
        public ActionResult Practice(string instrumentId)
        {
            Ensure();
            var inst = Instrument(instrumentId);
            if (!CanLearn(inst, out string reason)) return ActionResult.Fail(reason);
            if (Level(inst.id) >= SoloCap) return ActionResult.Fail("Daqui para a frente só com um professor");
            sim.activities.Perform(sim.content.activities["practice_music"], B.practiceMinutes, null, true);
            if (!P.alive) return ActionResult.Ok("");
            float gain = B.practiceGain * GainFactor(Level(inst.id));
            S.levels[inst.id] = Math.Min(B.levelCap, Level(inst.id) + gain);
            return ActionResult.Ok(inst.name + ": +" + gain.ToString("0.0") + " (nível " + Math.Round(Level(inst.id)) + ").");
        }

        public bool CanTakeLesson(InstrumentDef inst, CharacterState teacher, out string reason)
        {
            if (!CanLearn(inst, out reason)) return false;
            if (teacher == null || !teacher.alive || teacher == P) { reason = "Escolha um professor"; return false; }
            if (TownOf(teacher) != PlayerTown) { reason = "O professor mora em " + sim.travel.DistrictName(TownOf(teacher)); return false; }
            if (Level(inst.id) >= teacher.Skill("musica") + B.lessonCapMargin) { reason = teacher.firstName + " já não tem o que ensinar a você"; return false; }
            double price = LessonPrice(inst, teacher);
            if (sim.PlayerMoney < price) { reason = "A aula custa " + GameCalendar.Money(price); return false; }
            return true;
        }

        /// <summary>A private lesson with a musician of the town: paid to them, worth about three hours alone, and as far as they can take you.</summary>
        public ActionResult Lesson(string instrumentId, CharacterState teacher)
        {
            Ensure();
            var inst = Instrument(instrumentId);
            if (!CanTakeLesson(inst, teacher, out string reason)) return ActionResult.Fail(reason);
            sim.relationships.Ensure(teacher);
            double price = LessonPrice(inst, teacher);
            if (!sim.economy.Transfer(P.accountId, teacher.accountId, price, "Aula de " + inst.name.ToLowerInvariant() + ": " + teacher.firstName)) return ActionResult.Fail("Dinheiro insuficiente");
            sim.activities.Perform(sim.content.activities["musica_aula"], B.lessonMinutes, null, true);
            if (!P.alive) return ActionResult.Ok("");
            float gain = B.lessonGain * GainFactor(Level(inst.id));
            S.levels[inst.id] = Math.Min(B.levelCap, Level(inst.id) + gain);
            sim.relationships.Adjust("npc", teacher.id, 1.2f);
            return ActionResult.Ok("Aula com " + teacher.firstName + ": " + inst.name + " +" + gain.ToString("0.0") + " (nível " + Math.Round(Level(inst.id)) + ").");
        }

        // ------------------------------------------------------------------ conditions, effects and doors

        /// <summary>One thing that makes a door likelier, 0..1 (used by opportunities.json as "music.x").</summary>
        public float Boost(string key)
        {
            switch (key)
            {
                case "fame": return Fame / 100f;
                case "fans": return FansScore / 100f;
                case "repertoire": return Repertoire(5) / 100f;
                case "level": return BestLevel() / 100f;
                case "shows": return MathUtil.Clamp01(S.shows / 20f);
                case "band": return S.band != null ? 1f : 0f;
            }
            return 0f;
        }

        /// <summary>Conditions of content: musician, fansAbove, fameAbove, signed, songsAbove, songQualityAbove, inBand, released, instrumentAbove, show.</summary>
        public bool Check(ConditionDef c)
        {
            bool want = c.value != 0;
            switch (c.type)
            {
                case "musician": return IsMusician == want;
                case "fansAbove": return S.fans >= c.value;
                case "fameAbove": return Fame >= c.value;
                case "signed": return (S.contract != null) == want;
                case "songsAbove": return SongCount >= c.value;
                case "songQualityAbove": return Repertoire(3) >= c.value;
                case "inBand": return (S.band != null) == want;
                case "released": return S.releases.Count >= c.value;
                case "instrumentAbove":
                {
                    if (string.IsNullOrEmpty(c.key) || c.key == "any") return BestLevel() >= c.value;
                    var inst = Instrument(c.key);
                    return inst != null && Owns(inst) && Level(c.key) >= c.value;
                }
                case "show":
                {
                    // The key may list several kinds of show: "palco|abertura|festival".
                    bool on = false;
                    if (S.show != null) foreach (string t in (c.key ?? "").Split('|')) if (t == S.show.tier) on = true;
                    return on == want;
                }
            }
            return false;
        }

        /// <summary>
        /// Effect "music": key "" points of the show in progress, "crowd" percent of audience, "fans" fans, "muse" inspiration
        /// for the next song, "level:x" level of an instrument, "offer:x" a door that opens (scout, demo, opening, festival,
        /// teaching, band).
        /// </summary>
        public void ApplyEffect(EffectDef e, float v, string npcId)
        {
            Ensure();
            string key = e.key ?? "";
            var show = S.show;
            if (key.StartsWith("level:"))
            {
                var inst = Instrument(key.Substring(6));
                if (inst != null && Owns(inst)) S.levels[inst.id] = MathUtil.Clamp(Level(inst.id) + v, 0f, B.levelCap);
                return;
            }
            if (key.StartsWith("offer:")) { Offer(key.Substring(6)); return; }
            switch (key)
            {
                case "crowd": if (show != null) show.crowd = MathUtil.Clamp(show.crowd + v, -60f, 80f); break;
                case "fans": if (show != null) show.fans += (int)Math.Round(v); else AddFans(v); break;
                case "muse": S.inspiration = MathUtil.Clamp(S.inspiration + v, 0f, 40f); break;
                default: if (show != null) show.points = MathUtil.Clamp(show.points + v, -5f, 5f); break;
            }
        }

        // ------------------------------------------------------------------ clock

        public void DayStart(long day)
        {
            Ensure();
            if (P == null || !P.alive) return;
            if (S.gigs.Count == 0) return;
            foreach (var g in S.gigs)
                if (g.day == day)
                    sim.phone.notices.Add("musica", "Hoje tem show", Tier(g.tier).name + " em " + sim.content.PlaceName(g.placeId) + ", às " + g.hour + "h.");
        }

        /// <summary>End of a day: a date that was kept in the agenda and not played is lost, with the damage to the name that comes with it.</summary>
        public void DayEnd(long day)
        {
            if (S.gigs.Count == 0 || P == null || !P.alive) return;
            for (int i = S.gigs.Count - 1; i >= 0; i--)
            {
                var g = S.gigs[i];
                if (g.day > day) continue;
                if (S.show != null && S.show.gigId == g.id) continue;
                S.gigs.RemoveAt(i);
                if (g.day < day) continue;
                S.until["ask:" + g.placeId] = day + 28;
                P.attr.Add("reputation", -1f);
                AddFans(B.missedFame * 5f);
                sim.Log(LogKind.Career, "Você faltou ao show em " + sim.content.PlaceName(g.placeId) + ". A casa não vai esquecer.", true);
            }
        }

        /// <summary>The weekly close: sales, rights, the contract, the band and the fans that drift away.</summary>
        public void SeasonTick(long day)
        {
            Ensure();
            if (P == null || !P.alive) return;
            S.weekFees = 0;
            S.taughtThisWeek = 0;
            if (!IsMusician && S.releases.Count == 0 && S.contract == null) return;
            if (S.offer != null && S.offer.until < day) { S.offer = null; sim.Log(LogKind.Career, "A proposta da gravadora venceu sem resposta.", false); }
            if (sim.Today - S.lastShowDay > B.fanDecayDays && S.fans > 0) S.fans = (float)Math.Round(S.fans * B.fanDecay, 2);
            if (S.inspiration > 0) S.inspiration = Math.Max(0, S.inspiration - 3f);
            SettleSeason(day);
            BandSeason(day);
            foreach (var l in M.labels)
            {
                var acc = sim.GetAccount(LabelAccount(l));
                double cushion = Math.Round(sim.economy.Wage(B.labelCushion));
                if (acc != null && acc.balance > cushion) sim.economy.Transfer(acc.id, Eco.worldAccountId, acc.balance - cushion, "Investimentos da gravadora");
            }
        }

        /// <summary>The story passed to somebody else of the family: a new life starts without the career of the parent.</summary>
        public static void OnNewPlayer(GameState st)
        {
            long salt = st.music.salt;
            st.music = new MusicCareerState { salt = salt };
        }
    }
}
