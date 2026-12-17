using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// The Messages app: one conversation per contact (what the player can say depends on the bond, on what the person
    /// likes, on recent memories and on grudges) and groups that exist while the situation lasts (family, class, work,
    /// close friends). People post in the groups on their own; the player reacts, answers or stays silent.
    /// </summary>
    public class PhoneChat
    {
        readonly Simulation sim;
        public PhoneChat(Simulation sim) { this.sim = sim; }

        PhoneExtras X => sim.state.phone.extras;
        CharacterState P => sim.Player;

        public const int MaxLines = 12, MaxThreads = 40, MaxMembers = 8, DailyTalks = 3, PromptDays = 2, TalkMinutes = 3, MinAge = 10;
        public const float GroupPostChance = 0.35f;

        // ------------------------------------------------------------------ threads

        public ChatThread Find(string id)
        {
            foreach (var t in X.threads) if (t.id == id) return t;
            return null;
        }

        public ChatThread DirectWith(CharacterState npc)
        {
            string id = "dm:" + npc.id;
            var t = Find(id);
            if (t != null) return t;
            t = new ChatThread { id = id, kind = "dm", title = npc.FullName, lastDay = sim.Today };
            t.memberIds.Add(npc.id);
            X.threads.Add(t);
            // The list of conversations stays short: the quietest ones, read ones first, make room.
            while (X.threads.Count > MaxThreads)
            {
                ChatThread old = null;
                foreach (var c in X.threads)
                {
                    if (c == t || c.kind != "dm") continue;
                    if (old == null || (c.unread == 0 ? 0 : 1) < (old.unread == 0 ? 0 : 1) || ((c.unread == 0) == (old.unread == 0) && c.lastDay < old.lastDay)) old = c;
                }
                if (old == null) break;
                X.threads.Remove(old);
            }
            return t;
        }

        public int Unread
        {
            get { int n = 0; foreach (var t in X.threads) n += t.unread; return n; }
        }

        public void Add(ChatThread t, bool mine, string who, string text)
        {
            PhoneKit.AddCapped(t.lines, new ChatLine { day = sim.Today, mine = mine, who = who, text = text }, MaxLines);
            t.lastDay = sim.Today;
        }

        /// <summary>A message an NPC sent (called by <see cref="PhoneSystem.AddMessage"/>): it lands in their conversation.</summary>
        public void Receive(CharacterState from, string text)
        {
            if (from == null || from == P) return;
            var t = DirectWith(from);
            Add(t, false, from.firstName, text);
            t.unread = Math.Min(MaxLines, t.unread + 1);
        }

        // ------------------------------------------------------------------ the app

        public UiPage Page()
        {
            var page = new UiPage { title = "Mensagens" };
            sim.initiative.AddTo(page);

            var threads = new List<ChatThread>(X.threads);
            threads.Sort((a, b) =>
            {
                int c = (b.unread > 0 ? 1 : 0).CompareTo(a.unread > 0 ? 1 : 0);
                if (c != 0) return c;
                c = b.lastDay.CompareTo(a.lastDay);
                return c != 0 ? c : string.CompareOrdinal(a.id, b.id);
            });
            page.Header("Conversas");
            if (threads.Count == 0) page.Text("Nenhuma conversa ainda. Escolha um contato abaixo.");
            foreach (var th in threads)
            {
                var t = th;
                string last = t.lines.Count > 0 ? t.lines[t.lines.Count - 1].text : "";
                string kind = t.kind == "group" ? "Grupo · " : "";
                page.Button(t.title + (t.unread > 0 ? " (" + t.unread + " novas)" : ""), kind + (last.Length > 70 ? last.Substring(0, 70) + "..." : last), () => ThreadPage(t));
            }

            bool any = false;
            for (int i = sim.state.phone.messages.Count - 1, shown = 0; i >= 0 && shown < 5; i--)
            {
                var m = sim.state.phone.messages[i];
                if (m.fromId != "") continue;
                if (!any) { page.Header("Avisos do sistema"); any = true; }
                page.Row(m.from, GameCalendar.FormatDay(m.day), m.text);
                m.read = true;
                shown++;
            }

            page.Header("Contatos");
            var rels = new List<Relationship>(P.relationships);
            rels.Sort((a, b) => b.affinity.CompareTo(a.affinity));
            int listed = 0;
            foreach (var r in rels)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(sim.Today) < 8) continue;
                if (listed++ >= 25) break;
                var person = npc;
                var rel = r;
                var thread = Find("dm:" + person.id);
                bool full = thread != null && thread.talkDay == sim.Today && thread.talkCount >= DailyTalks;
                page.Button(person.FullName, RelationshipSystem.KindLabel(rel.kind) + " · afinidade " + rel.affinity.ToString("0") + (full ? " · já conversaram bastante hoje" : " · abrir conversa"), () => ThreadPage(DirectWith(person)));
            }
            return page;
        }

        internal UiPage ThreadPage(ChatThread t)
        {
            t.unread = 0;
            var page = new UiPage { title = t.title };
            page.rebuild = () => ThreadPage(t);
            if (t.kind == "group")
            {
                var names = new List<string>();
                foreach (var m in Members(t)) names.Add(m.firstName);
                page.subtitle = "Grupo · " + PhoneKit.Join(names);
            }
            var npc = t.kind == "dm" && t.memberIds.Count > 0 ? sim.GetCharacter(t.memberIds[0]) : null;
            if (npc != null)
            {
                foreach (var m in sim.state.phone.messages) if (m.fromId == npc.id) m.read = true;
                var rel = P.GetRelationship(npc.id);
                page.subtitle = (rel != null ? RelationshipSystem.KindLabel(rel.kind) + " · afinidade " + rel.affinity.ToString("0") + " · " : "") + sim.npcs.MoodLabel(npc);
            }
            if (t.lines.Count == 0) page.Text("Nenhuma mensagem ainda.");
            for (int i = Math.Max(0, t.lines.Count - 8); i < t.lines.Count; i++)
            {
                var l = t.lines[i];
                page.Row(l.mine ? "Você" : (l.who != "" ? l.who : "Grupo"), GameCalendar.FormatDay(l.day), l.text);
            }
            if (t.kind == "group") GroupOptions(page, t);
            else if (npc != null) DirectOptions(page, t, npc);
            return page;
        }

        // ------------------------------------------------------------------ one to one

        class Opt
        {
            public string id, label, detail;
            public bool enabled = true;
        }

        TasteDef LovedKnownTaste(CharacterState npc)
        {
            foreach (var taste in sim.bonds.KnownOf(npc)) if (sim.bonds.Feeling(npc, taste.id) > 0) return taste;
            return null;
        }

        NpcMemory RecentMemory(CharacterState npc, bool good, int days)
        {
            NpcMemory found = null;
            foreach (var m in sim.npcs.MemoriesOf(npc))
                if (sim.Today - m.day <= days && (good ? m.impact >= 3f : m.impact <= -2.5f) && (found == null || m.day >= found.day)) found = m;
            return found;
        }

        HistoryEntry RecentNews(CharacterState npc)
        {
            for (int i = npc.history.Count - 1; i >= 0; i--)
                if (sim.Today - npc.history[i].day <= 4) return npc.history[i];
            return null;
        }

        /// <summary>The taste of the style the player is listening to right now ("" = nothing playing).</summary>
        string PlayingTaste() => sim.phone.media.PlayingTaste();

        /// <summary>The 3 or 4 things worth saying to this person right now.</summary>
        List<Opt> OptionsFor(CharacterState npc)
        {
            var list = new List<Opt>();
            var rel = sim.relationships.Ensure(npc);
            bool hold = sim.bonds.Holds(npc);
            int age = npc.AgeYears(sim.Today);
            if (hold || RecentMemory(npc, false, 14) != null)
            {
                bool can = sim.bonds.CanApologize(npc, out string why);
                if (!hold) can = false;
                list.Add(new Opt { id = "apologize", label = "Pedir desculpas", enabled = can, detail = hold ? (can ? "15 min · " + (npc.mind.grudgeText != "" ? "por " + npc.mind.grudgeText : "há mágoa entre vocês") : why) : "Não há mágoa a resolver" });
            }
            var news = RecentNews(npc);
            if (!hold && news != null) list.Add(new Opt { id = "congrats", label = "Comentar a novidade", detail = npc.firstName + " " + news.text });
            if (!hold && npc.needs.happiness < NpcSystem.SadMood) list.Add(new Opt { id = "comfort", label = "Perguntar se está tudo bem", detail = npc.firstName + " parece desanimado(a)" });
            var good = RecentMemory(npc, true, 10);
            if (!hold && good != null) list.Add(new Opt { id = "thanks", label = "Agradecer de novo", detail = npc.firstName + " guardou: \"" + good.text + "\"" });
            var taste = LovedKnownTaste(npc);
            if (!hold && taste != null) list.Add(new Opt { id = "taste", label = "Falar sobre " + taste.name, detail = npc.firstName + " adora" });
            if (!hold && sim.initiative.InviteBlock(npc) == "")
            {
                string place = InvitePlace(npc);
                if (place != null) list.Add(new Opt { id = "invite", label = "Chamar para sair: " + sim.content.PlaceName(place), detail = "Combina horário na agenda" });
            }
            if (!hold && P.needs.stress >= 50 && rel.affinity >= 25) list.Add(new Opt { id = "vent", label = "Desabafar", detail = "Seu estresse está alto" });
            if (rel.affinity >= 15 || age < 13) list.Add(new Opt { id = "ask", label = "Perguntar como foi o dia", detail = "" });
            if (!hold) list.Add(new Opt { id = "joke", label = "Contar uma piada", detail = "Depende do seu carisma e da sua criatividade" });
            list.Add(new Opt { id = "greet", label = "Mandar um oi", detail = "" });
            if (list.Count > 4) list.RemoveRange(4, list.Count - 4);
            string music = PlayingTaste();
            if (music != "" && sim.bonds.Feeling(npc, music) > 0)
                foreach (var o in list) if (o.id != "apologize" && o.detail == "") o.detail = "Você está ouvindo algo de que " + npc.firstName + " gosta";
            return list;
        }

        string InvitePlace(CharacterState npc)
        {
            string pick = null;
            foreach (var id in sim.initiative.InviteOptions(npc))
            {
                if (pick == null) pick = id;
                if (sim.bonds.PlaceFeeling(npc, sim.content.TypeOf(id)?.id, out _) > 0) return id;
            }
            return pick;
        }

        void DirectOptions(UiPage page, ChatThread t, CharacterState npc)
        {
            bool full = t.talkDay == sim.Today && t.talkCount >= DailyTalks;
            page.Header("Responder");
            if (full) page.Text("Vocês já conversaram bastante hoje. Amanhã tem mais assunto.");
            else if (t.talkDay == sim.Today && t.talkCount >= 1) page.Text("Já conversaram hoje: o que vier agora vale menos.");
            foreach (var o in OptionsFor(npc))
            {
                var opt = o;
                page.Button(opt.label, opt.detail, () => { Say(Talk(t, npc, opt.id)); return null; }, opt.enabled && !full);
            }
        }

        void Say(ActionResult r) { if (r != null && r.message != "") sim.Notify(PhoneKit.WithDeltas(r)); }

        static readonly Dictionary<string, string> Lines = new Dictionary<string, string>
        {
            { "greet", "Oi! Tudo bem?" },
            { "ask", "Me conta, como foi o seu dia?" },
            { "joke", "Você não vai acreditar na cena que eu vi hoje..." },
            { "comfort", "Percebi que você não está bem. Quer conversar?" },
            { "vent", "Preciso desabafar um pouco. Tem um minuto?" },
            { "thanks", "Queria agradecer de novo por tudo o que você fez." },
            { "apologize", "Queria pedir desculpas pelo que houve." },
        };

        static readonly Dictionary<string, string[][]> Replies = new Dictionary<string, string[][]>
        {
            { "greet", new[] { new[] { "Oi.", "Olá.", "Oi, tudo." }, new[] { "Oi! Tudo bem por aqui.", "Olá! E você, como está?", "Oi, tudo certo. E aí?" }, new[] { "Oi! Que bom falar com você!", "Ei, estava pensando em você.", "Que alegria! Como você está?" } } },
            { "ask", new[] { new[] { "Normal.", "Foi o de sempre.", "Sem novidade." }, new[] { "Foi corrido, mas deu para levar. E o seu?", "Tranquilo por aqui. Conta do seu!", "Teve de tudo um pouco." }, new[] { "Foi ótimo, e melhor agora! Depois te conto tudo.", "Aconteceu bastante coisa, quero te contar pessoalmente.", "Foi bom! E o seu, como foi?" } } },
            { "joke", new[] { new[] { "Ah, tá.", "Hm, engraçado.", "Se você diz." }, new[] { "Hahaha, essa foi boa.", "Boa! Ri aqui.", "Ok, essa me pegou." }, new[] { "Hahaha! Você sempre me faz rir!", "Chorei de rir aqui!", "Essa vai para a lista das melhores." } } },
            { "taste", new[] { new[] { "Ah, é? Legal.", "Hm, interessante.", "Pode ser." }, new[] { "Você lembrou! Gosto muito disso.", "Que legal você ter lembrado.", "Adoro esse assunto, vamos conversar mais." }, new[] { "Você me conhece bem demais! Amei.", "Isso é a minha cara. Obrigado(a) por lembrar!", "Passaria horas falando disso com você." } } },
            { "congrats", new[] { new[] { "Obrigado(a).", "Valeu.", "Ah, sim." }, new[] { "Obrigado(a)! Fico feliz que tenha notado.", "Valeu pela mensagem!", "Foi uma boa notícia mesmo." }, new[] { "Obrigado(a)! Vindo de você significa muito.", "Você é demais, nem acredito que lembrou!", "Quero comemorar com você em breve!" } } },
            { "thanks", new[] { new[] { "De nada.", "Tranquilo.", "Imagina." }, new[] { "De nada, foi um prazer.", "Que isso, não foi nada.", "Fico feliz que tenha ajudado." }, new[] { "Faria tudo de novo por você!", "Amigos são para isso. Conta comigo.", "Que coisa boa de ouvir, obrigado(a) você." } } },
            { "comfort", new[] { new[] { "Estou bem.", "Não é nada.", "Depois a gente fala." }, new[] { "Dias difíceis, mas passa. Obrigado(a) por perguntar.", "Estava mesmo precisando de alguém perguntando.", "Estou meio para baixo, mas vou ficar bem." }, new[] { "Você é a única pessoa que percebeu... Obrigado(a), de verdade.", "Foi bom demais ouvir isso agora. Vamos conversar?", "Estava mesmo mal. Falar com você já ajuda." } } },
            { "vent", new[] { new[] { "Hm, boa sorte com isso.", "Todo mundo tem seus problemas.", "Não sei o que dizer." }, new[] { "Pode falar, estou ouvindo.", "Sinto muito. Quer contar mais?", "Respira, vai dar certo." }, new[] { "Pode contar comigo para tudo. Fala, estou aqui.", "Poxa, vem cá. Vamos resolver juntos.", "Estou aqui, pode desabafar o quanto quiser." } } },
        };

        static readonly string[] DryAnswers = { "Hm. Entendi.", "Tá.", "Depois a gente conversa, tá?" };

        static readonly Dictionary<string, float> BaseDelta = new Dictionary<string, float>
        {
            { "greet", 1.0f }, { "ask", 1.4f }, { "joke", 1.8f }, { "taste", 2.4f }, { "congrats", 2.2f }, { "thanks", 2.0f }, { "comfort", 2.8f }, { "vent", 1.6f },
        };

        float SuccessChance(CharacterState npc, string id, float affinity)
        {
            float basis;
            switch (id)
            {
                case "greet": basis = 0.85f; break;
                case "ask": basis = 0.8f; break;
                case "joke": basis = 0.35f + (P.attr.charisma + P.attr.creativity) / 400f; break;
                case "vent": basis = 0.5f; break;
                case "comfort": basis = 0.75f; break;
                default: basis = 0.9f; break;
            }
            float chance = basis + (affinity - 35f) / 180f + npc.personality.kindness * 0.2f - 0.1f + (npc.needs.happiness - 50f) / 250f;
            return MathUtil.Clamp(chance, 0.1f, 0.95f);
        }

        public ActionResult Talk(ChatThread t, CharacterState npc, string id)
        {
            if (t.talkDay == sim.Today && t.talkCount >= DailyTalks) return ActionResult.Fail("Vocês já conversaram bastante hoje.");
            var snap = Snapshot.Take(sim);
            var rel = sim.relationships.Ensure(npc);
            bool hold = sim.bonds.Holds(npc);
            int mood = hold ? 0 : rel.affinity >= 55 ? 2 : rel.affinity >= 25 ? 1 : 0;
            float scale = t.talkDay != sim.Today ? 1f : t.talkCount == 0 ? 1f : t.talkCount == 1 ? 0.6f : 0.3f;
            if (t.talkDay != sim.Today) { t.talkDay = sim.Today; t.talkCount = 0; }
            t.talkCount++;
            string reply, extra = "";

            if (id == "apologize")
            {
                Add(t, true, "Você", Lines["apologize"]);
                var r = sim.bonds.Apologize(npc);
                reply = r.message;
                Add(t, false, npc.firstName, reply);
                return Finish(t, ActionResult.Ok(reply), snap);
            }
            if (id == "invite")
            {
                string place = InvitePlace(npc);
                if (place == null) return ActionResult.Fail("Nenhum lugar aberto nesse horário.");
                Add(t, true, "Você", "Vamos sair? Que tal " + sim.content.PlaceName(place) + "?");
                var r = sim.initiative.Invite(npc, place);
                // The invitation texts the thread by itself when accepted; the answer is the same either way.
                if (!r.success) { t.talkCount--; return r; }
                Add(t, false, npc.firstName, r.message);
                return Finish(t, ActionResult.Ok(r.message), snap);
            }

            string said;
            switch (id)
            {
                case "taste": { var taste = LovedKnownTaste(npc); said = "Vi uma coisa sobre " + (taste != null ? taste.name : "isso") + " e lembrei de você."; break; }
                case "congrats": { var n = RecentNews(npc); said = "Soube da novidade: " + (n != null ? n.text : "parabéns") + ". Parabéns!"; break; }
                default: said = Lines.TryGetValue(id, out var s) ? s : "Oi!"; break;
            }
            Add(t, true, "Você", said);

            bool musicShared = false;
            string playing = PlayingTaste();
            if (playing != "" && sim.bonds.Feeling(npc, playing) > 0) musicShared = true;
            float chance = SuccessChance(npc, id, rel.affinity) + (musicShared ? 0.06f : 0f);
            bool ok = sim.Rng.Value() < chance;
            float delta;
            if (ok)
            {
                delta = BaseDelta[id] * (1f + npc.personality.extroversion * 0.2f) * scale;
                if (musicShared) { delta += 0.8f * scale; extra = " Vocês dois estão curtindo o mesmo tipo de música."; }
                reply = PhoneKit.Pick(Replies[id][mood], npc.id, sim.Now + t.talkCount);
                string memory = id == "congrats" ? "você deu os parabéns pela novidade" : id == "comfort" ? "você perguntou se eu estava bem" : id == "taste" ? "você lembrou do que eu gosto" : null;
                sim.relationships.Converse(npc, delta, delta >= 2.5f ? memory : null);
                P.needs.Add("happiness", id == "joke" ? 1.5f : 0.5f);
                if (id == "vent") P.needs.Add("stress", -6f * scale);
                if (id == "congrats") sim.npcs.Cheer(npc, 3);
                else if (id == "comfort") sim.npcs.Cheer(npc, 4);
                else if (id == "joke") sim.npcs.Cheer(npc, 1.5f);
                string told = sim.bonds.MaybeReveal(npc, 1f);
                if (told != null) extra += " " + told;
            }
            else
            {
                delta = id == "greet" || id == "ask" ? 0.2f : -0.6f * scale;
                reply = id == "joke" ? "Não entendi a graça." : PhoneKit.Pick(DryAnswers, npc.id, sim.Now + t.talkCount);
                sim.relationships.Converse(npc, delta);
                P.needs.Add("stress", 1f);
            }
            Add(t, false, npc.firstName, reply);
            return Finish(t, ActionResult.Ok(npc.firstName + ": \"" + reply + "\"" + extra), snap);
        }

        ActionResult Finish(ChatThread t, ActionResult r, Snapshot snap)
        {
            t.unread = 0;
            sim.time.Advance(TalkMinutes);
            r.deltas = snap.Diff(sim, 3);
            return r;
        }

        // ------------------------------------------------------------------ groups

        public List<CharacterState> Members(ChatThread t)
        {
            var list = new List<CharacterState>();
            foreach (var id in t.memberIds) { var c = sim.GetCharacter(id); if (c != null && c.alive) list.Add(c); }
            return list;
        }

        struct Wanted { public string id, title; public List<string> members; }

        List<string> RelatedIds(Func<Relationship, CharacterState, bool> pick, int min)
        {
            var rels = new List<Relationship>(P.relationships);
            rels.Sort((a, b) => b.affinity != a.affinity ? b.affinity.CompareTo(a.affinity) : string.CompareOrdinal(a.otherId, b.otherId));
            var ids = new List<string>();
            foreach (var r in rels)
            {
                var npc = sim.GetCharacter(r.otherId);
                if (npc == null || !npc.alive || npc.AgeYears(sim.Today) < 6 || !pick(r, npc)) continue;
                ids.Add(npc.id);
                if (ids.Count >= MaxMembers) break;
            }
            return ids.Count >= min ? ids : null;
        }

        /// <summary>The groups the player's situation calls for today: created when it starts, dissolved when it ends.</summary>
        public void SyncGroups()
        {
            var wanted = new List<Wanted>();
            if (sim.PlayerAge >= MinAge)
            {
                var family = RelatedIds((r, n) => RelationshipSystem.IsFamily(r.kind) || r.kind == RelationKind.Spouse, 2);
                if (family != null) wanted.Add(new Wanted { id = "g:familia", title = "Família", members = family });
                if (P.education.InBasicSchool)
                {
                    var klass = RelatedIds((r, n) => r.kind == RelationKind.Classmate && n.AgeYears(sim.Today) < 18, 3);
                    if (klass != null) wanted.Add(new Wanted { id = "g:turma", title = "Turma da escola", members = klass });
                }
                if (P.job != null && !string.IsNullOrEmpty(P.job.businessId))
                {
                    string biz = P.job.businessId;
                    // A friend or relative may also work here. Membership follows current employment.
                    var work = RelatedIds((r, n) => n.job != null && n.job.businessId == biz, 2);
                    if (work != null) wanted.Add(new Wanted { id = "g:trabalho", title = "Trabalho", members = work });
                }
                var friends = RelatedIds((r, n) => (r.kind == RelationKind.Friend || r.kind == RelationKind.BestFriend) && r.affinity >= 55, 3);
                if (friends != null) wanted.Add(new Wanted { id = "g:amigos", title = "Amigos próximos", members = friends });
            }
            foreach (var w in wanted)
            {
                var t = Find(w.id);
                if (t == null)
                {
                    t = new ChatThread { id = w.id, kind = "group", title = w.title, lastDay = sim.Today };
                    X.threads.Add(t);
                    Add(t, false, "", "Grupo criado: " + w.title + ".");
                    sim.Log(LogKind.Social, "Você entrou no grupo \"" + w.title + "\".", false);
                }
                t.memberIds = w.members;
            }
            foreach (var t in new List<ChatThread>(X.threads))
            {
                if (t.kind != "group" || wanted.Exists(w => w.id == t.id)) continue;
                X.threads.Remove(t);
                sim.Log(LogKind.Social, "O grupo \"" + t.title + "\" acabou: a situação mudou.", false);
            }
        }

        /// <summary>Start of a day: groups follow the situation, old posts that nobody answered lapse, people post.</summary>
        public void DayStart(long day)
        {
            if (P == null || !P.alive) return;
            SyncGroups();
            foreach (var t in new List<ChatThread>(X.threads))
            {
                if (t.kind != "group") continue;
                if (t.prompt != null && day - t.prompt.day > PromptDays) { AnswerPrompt(t, 2, true); continue; }
                if (t.prompt != null) continue;
                if (PhoneKit.Roll(t.id, day) >= GroupPostChance) continue;
                var p = Scenario(t, day);
                if (p == null) continue;
                t.prompt = p;
                var poster = sim.GetCharacter(p.fromId);
                Add(t, false, poster != null ? poster.firstName : "", p.text);
                t.unread++;
            }
            while (X.chatDone.Count > 40) X.chatDone.RemoveAt(0);
        }

        CharacterState PickOther(List<CharacterState> members, CharacterState except, long day)
        {
            var others = members.FindAll(m => m != except);
            return others.Count == 0 ? null : others[(int)(PhoneKit.Roll(except.id, day, 3) * others.Count) % others.Count];
        }

        static bool Bad(string what) => what.Contains("perdeu") || what.Contains("faleceu") || what.Contains("doente");

        ChatPrompt Scenario(ChatThread t, long day)
        {
            var members = Members(t);
            if (members.Count == 0) return null;
            foreach (var m in members)
            {
                int d = PhoneKit.DaysToBirthday(m, day);
                if (d > 1 || day <= m.birthDay) continue;
                string key = "bday:" + m.id + ":" + GameCalendar.YearOf(day + d);
                if (X.chatDone.Contains(key)) continue;
                X.chatDone.Add(key);
                var poster = PickOther(members, m, day) ?? m;
                string text = poster == m ? (d == 0 ? "Pessoal, hoje é meu aniversário!" : "Amanhã é meu aniversário, hein!")
                    : (d == 0 ? "Hoje é aniversário de " + m.firstName + "! Vamos mandar os parabéns?" : "Amanhã é aniversário de " + m.firstName + ". Ninguém esquece, hein!");
                return new ChatPrompt { kind = "birthday", fromId = poster.id, aboutId = m.id, text = text, day = day };
            }
            foreach (var m in members)
            {
                HistoryEntry h = null;
                for (int i = m.history.Count - 1; i >= 0; i--) if (day - m.history[i].day <= 3) { h = m.history[i]; break; }
                if (h == null) continue;
                string key = "news:" + m.id + ":" + h.day + ":" + h.text.Length;
                if (X.chatDone.Contains(key)) continue;
                X.chatDone.Add(key);
                var poster = PickOther(members, m, day) ?? m;
                bool bad = Bad(h.text);
                string text = bad ? "Soube que " + m.firstName + " " + h.text + ". Vamos dar uma força?" : m.firstName + " " + h.text + "! Vamos dar os parabéns?";
                return new ChatPrompt { kind = bad ? "support" : "news", fromId = poster.id, aboutId = m.id, text = text, day = day };
            }
            // Gossip about somebody the player knows, from something that really happened to them.
            CharacterState subject = null; HistoryEntry about = null;
            foreach (var r in P.relationships)
            {
                var o = sim.GetCharacter(r.otherId);
                if (o == null || !o.alive || members.Contains(o) || o.AgeYears(day) < 10) continue;
                for (int i = o.history.Count - 1; i >= 0; i--)
                {
                    var h = o.history[i];
                    if (day - h.day > 20) break;
                    string key = "gossip:" + o.id + ":" + h.day + ":" + h.text.Length;
                    if (X.chatDone.Contains(key)) continue;
                    if (about == null || h.day > about.day) { subject = o; about = h; }
                    break;
                }
            }
            bool party = members.Count >= 2 && !sim.youth.Grounded;
            if (subject != null && (!party || PhoneKit.Roll(t.id, day, 5) < 0.5f))
            {
                X.chatDone.Add("gossip:" + subject.id + ":" + about.day + ":" + about.text.Length);
                var poster = members[(int)(PhoneKit.Roll(t.id, day, 7) * members.Count) % members.Count];
                return new ChatPrompt { kind = "gossip", fromId = poster.id, aboutId = subject.id, text = "Vocês ficaram sabendo? " + subject.FullName + " " + about.text + ".", day = day };
            }
            if (party)
            {
                CharacterState host = members[0];
                foreach (var m in members) if (m.personality.extroversion > host.personality.extroversion) host = m;
                return new ChatPrompt { kind = "party", fromId = host.id, aboutId = host.id, text = "Gente, vou chamar o pessoal para sair nos próximos dias. Quem topa?", day = day };
            }
            return null;
        }

        void Others(ChatThread t, string exceptId, float delta)
        {
            foreach (var m in Members(t)) if (m.id != exceptId) sim.relationships.Nudge(m, delta);
        }

        void GroupOptions(UiPage page, ChatThread t)
        {
            var p = t.prompt;
            if (p == null) { page.Text("Nada novo no grupo por enquanto."); return; }
            var about = sim.GetCharacter(p.aboutId);
            string name = about != null ? about.firstName : "a pessoa";
            page.Header("Sua resposta");
            string[] labels, details;
            switch (p.kind)
            {
                case "birthday":
                    labels = new[] { "Mandar parabéns", "Reagir com um coração", "Ficar em silêncio" };
                    details = new[] { name + " e o grupo vão notar", "Pouco, mas conta", "Quem gosta de você nota" }; break;
                case "news":
                    labels = new[] { "Dar os parabéns", "Pedir para contar mais", "Ficar em silêncio" };
                    details = new[] { name + " vai gostar de saber que você lembrou", "Mostra interesse", "Quem gosta de você nota" }; break;
                case "support":
                    labels = new[] { "Mandar mensagem de apoio", "Oferecer ajuda", "Ficar em silêncio" };
                    details = new[] { "Faz diferença para " + name, "Mais do que palavras", "Quem gosta de você nota" }; break;
                case "party":
                    labels = new[] { "Eu vou!", "Talvez", "Não vai dar" };
                    details = new[] { "Pode virar um convite de verdade", "Sem compromisso", "Quem é próximo sente falta" }; break;
                default:
                    labels = new[] { "Entrar na conversa", "Defender " + name, "Mudar de assunto" };
                    details = new[] { "Rende risadas, mas pega mal para " + name, "Pode gerar atrito com quem falou", "Sem confusão" }; break;
            }
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                page.Button(labels[i], details[i], () => { var r = AnswerPrompt(t, idx, false); if (r != null) sim.Notify(PhoneKit.WithDeltas(r)); return null; });
            }
        }

        /// <summary>The player answers what was posted in a group (choice 2 is silence, also what happens when it lapses).</summary>
        public ActionResult AnswerPrompt(ChatThread t, int choice, bool lapsed)
        {
            var p = t.prompt;
            if (p == null) return ActionResult.Fail("Não há nada para responder.");
            var snap = Snapshot.Take(sim);
            t.prompt = null;
            t.unread = 0;
            var about = sim.GetCharacter(p.aboutId);
            var poster = sim.GetCharacter(p.fromId);
            bool klass = t.id == "g:turma";
            var known = about != null ? P.relationships.Find(x => x.otherId == about.id) : null;   // never create a bond just by looking
            float aff = known != null && !lapsed ? known.affinity : 0f;
            string mine, reaction = "";
            switch (p.kind)
            {
                case "birthday":
                    if (choice == 0) { mine = "Parabéns, " + (about != null ? about.firstName : "") + "! Muitas felicidades!"; Warm(about, 1.8f, "você me deu os parabéns no grupo"); Others(t, p.aboutId, 0.3f); if (klass) sim.youth.AddPopularity(0.5f); reaction = "Valeu!"; }
                    else if (choice == 1) { mine = "(coração)"; Warm(about, 0.8f, null); }
                    else { mine = lapsed ? "(sem resposta)" : "(em silêncio)"; if (about != null && aff >= 40) { sim.relationships.Nudge(about, -0.6f); } }
                    break;
                case "news":
                case "support":
                    if (choice == 0) { mine = p.kind == "news" ? "Que notícia boa, parabéns!" : "Estou com você, qualquer coisa me chama."; Warm(about, 1.8f, p.kind == "news" ? "você deu os parabéns pela novidade" : "você mandou apoio"); Others(t, p.aboutId, 0.3f); if (p.kind == "support" && about != null) sim.npcs.Cheer(about, 3); }
                    else if (choice == 1) { mine = p.kind == "news" ? "Conta mais! Como foi?" : "Se precisar de alguma coisa, é só falar."; Warm(about, 1.2f, null); if (p.kind == "support" && about != null) sim.npcs.Cheer(about, 2); }
                    else { mine = lapsed ? "(sem resposta)" : "(em silêncio)"; if (about != null && aff >= 40) sim.relationships.Nudge(about, p.kind == "support" ? -1.0f : -0.5f); }
                    break;
                case "party":
                    if (choice == 0)
                    {
                        mine = "Eu vou!";
                        Warm(about, 1.0f, null); Others(t, p.aboutId, 0.3f);
                        if (klass) sim.youth.AddPopularity(1f);
                        var inv = about != null ? sim.initiative.Propose(about, sim.Today, InviteKind.Outing) : null;
                        reaction = inv != null ? "Mandei o convite no seu celular!" : "Combinamos os detalhes depois!";
                    }
                    else if (choice == 1) { mine = "Talvez, me avisem."; Warm(about, 0.3f, null); }
                    else { mine = lapsed ? "(sem resposta)" : "Não vai dar dessa vez."; if (about != null && aff >= 55) sim.relationships.Nudge(about, -0.5f); }
                    break;
                default:
                    if (choice == 0)
                    {
                        mine = "Nossa, nem me fale!";
                        if (poster != null) sim.relationships.Nudge(poster, 0.8f);
                        if (about != null)
                        {
                            sim.relationships.Nudge(about, -2f);
                            if (sim.Rng.Chance(0.35f)) sim.bonds.Hurt(about, 4f, "falaram de mim num grupo");
                        }
                        P.attr.Add("reputation", -0.3f);
                        if (klass) sim.youth.AddPopularity(1f);
                        reaction = "Hahaha, é isso mesmo.";
                    }
                    else if (choice == 1)
                    {
                        mine = "Calma, não é bem assim. Vamos dar uma chance.";
                        if (about != null) sim.relationships.Nudge(about, 1.5f);
                        if (poster != null) sim.relationships.Nudge(poster, -0.8f);
                        P.attr.Add("reputation", 0.3f);
                        if (klass) sim.youth.AddPopularity(-0.5f);
                        reaction = "Ok, ok, só comentei.";
                    }
                    else { mine = "Gente, mudando de assunto..."; if (!lapsed) P.needs.Add("stress", -0.5f); }
                    break;
            }
            Add(t, true, "Você", mine);
            if (reaction != "") Add(t, false, poster != null ? poster.firstName : "", reaction);
            if (!lapsed) sim.time.Advance(2);   // a lapsed post is settled in the background: the clock must not move inside the day rollover
            var r = ActionResult.Ok(lapsed ? "Você deixou passar uma mensagem do grupo " + t.title + "." : "Você respondeu no grupo " + t.title + ".");
            r.deltas = snap.Diff(sim, 3);
            return r;
        }

        void Warm(CharacterState npc, float delta, string memory)
        {
            if (npc != null) sim.relationships.Converse(npc, delta, memory);
            P.needs.Add("happiness", 0.4f);
        }
    }
}
