using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpwnWorld.Sim
{
    public class DialogueReplyView
    {
        public string id = "";
        public string text = "";
        public bool enabled = true;
        /// <summary>Why the reply is locked, or the skill that unlocked it.</summary>
        public string detail = "";
    }

    /// <summary>Engine-agnostic picture of a conversation at one moment: what the NPC just said and what the player may answer.</summary>
    public class DialogueView
    {
        public string npcId = "";
        public string speaker = "";
        public string subtitle = "";
        /// <summary>The player's previous reply ("" at the start).</summary>
        public string playerSaid = "";
        /// <summary>What the NPC says now: the reaction to the previous reply, then the new line.</summary>
        public List<string> lines = new List<string>();
        /// <summary>2 to 4 answers; empty once the conversation is over.</summary>
        public List<DialogueReplyView> replies = new List<DialogueReplyView>();
        public bool ended;
        /// <summary>Things that happened because of the previous reply (money lent, news learned).</summary>
        public List<string> notices = new List<string>();
        /// <summary>Filled when the conversation ends.</summary>
        public string summary = "";
        public List<string> deltas = new List<string>();
        public string topicId = "", lineId = "", category = "";
        /// <summary>1-based number of the exchange on screen.</summary>
        public int exchange;
    }

    /// <summary>
    /// Data-driven conversations with NPCs. A conversation is a short chain of exchanges (NPC line, player reply):
    /// an opener, then topics picked from the content by context, then a closing line. Each reply spends calendar
    /// time and has declared consequences (affinity, attributes, needs, favours, things the NPC will remember).
    /// The running conversation is transient; what the NPC remembers lives in <see cref="GameState.dialogue"/>.
    /// </summary>
    public class DialogueSystem
    {
        readonly Simulation sim;
        readonly Dictionary<string, DialogueTopicDef> index = new Dictionary<string, DialogueTopicDef>();
        Session session;

        class Session
        {
            public CharacterState npc;
            public string placeId = "";
            public int exchanges, target;
            public float net, startAffinity;
            public Snapshot snapshot;
            public DialogueTopicDef topic;
            public List<DialogueReplyDef> replies = new List<DialogueReplyDef>();
            public DialogueView view;
            public readonly List<string> used = new List<string>();
            public readonly List<string> categories = new List<string>();
            public readonly Dictionary<string, string> picks = new Dictionary<string, string>();
            public readonly List<string> notices = new List<string>();      // caused by the last reply
            public readonly List<string> happened = new List<string>();     // everything of note in this conversation
        }

        public DialogueSystem(Simulation sim)
        {
            this.sim = sim;
            foreach (var t in sim.content.dialogues.topics) index[t.id] = t;
        }

        DialogueFile Data => sim.content.dialogues;
        public DialogueSettings Settings => Data.settings;

        /// <summary>True while a conversation waits for the player's reply.</summary>
        public bool Active => session != null && !session.view.ended;
        public DialogueView Current => session?.view;

        public DialogueTopicDef Topic(string id) => id != null && index.TryGetValue(id, out var t) ? t : null;

        /// <summary>What an NPC remembers about its conversations with the player (created on first use).</summary>
        public DialogueMemory Memory(CharacterState npc)
        {
            var all = sim.state.dialogue.npcs;
            if (!all.TryGetValue(npc.id, out var m)) { m = new DialogueMemory(); all[npc.id] = m; }
            return m;
        }

        public DialogueContext BuildContext(CharacterState npc, string placeId = null) =>
            new DialogueContext(sim, npc, placeId ?? sim.npcs.PlaceAt(npc, sim.Now) ?? "");

        public bool CanTalk(CharacterState npc, out string reason)
        {
            reason = "";
            if (npc == null || !npc.alive || npc == sim.Player) { reason = "Não há com quem conversar"; return false; }
            if (sim.state.meta.gameOver) { reason = "Fim de jogo"; return false; }
            if (npc.AgeYears(sim.Today) < Settings.minNpcAge) { reason = npc.firstName + " ainda não sabe conversar"; return false; }
            if (sim.state.dialogue.npcs.TryGetValue(npc.id, out var m) && m.lastDay == sim.Today && m.talksToday >= Settings.maxTalksPerDay)
            {
                reason = "Vocês já conversaram bastante hoje";
                return false;
            }
            return true;
        }

        /// <summary>The "Conversar" entry of the contextual panel. The interface opens the conversation overlay for it;
        /// anything without one (tests, quick paths) runs the whole conversation through <see cref="RunAuto"/>.</summary>
        public InteractionOption TalkOption(CharacterState npc)
        {
            bool can = CanTalk(npc, out string reason);
            int a = Settings.minExchanges * Settings.minutesPerExchange, b = Settings.maxExchanges * Settings.minutesPerExchange;
            return new InteractionOption
            {
                id = "talk", label = "Conversar", detail = can ? a + " a " + b + " min" : reason, enabled = can,
                progressVerb = "Conversando", dialogueNpcId = npc.id, execute = () => RunAuto(npc)
            };
        }

        // ------------------------------------------------------------------ conversation flow

        /// <summary>Starts a conversation. Returns null when the NPC cannot talk now (or, with a forced topic, when that topic does not fit).</summary>
        /// <param name="forcedTopicId">Opens with this topic instead of picking one (debugging and tests).</param>
        /// <param name="keepReplyId">With a forced topic: a reply that must stay on screen when there are more than fit.</param>
        public DialogueView Start(CharacterState npc, string placeId = null, string forcedTopicId = null, string keepReplyId = null)
        {
            if (Active) Leave();   // never leave another conversation dangling
            session = null;
            if (!CanTalk(npc, out _)) return null;
            var s = new Session { npc = npc, placeId = placeId ?? sim.npcs.PlaceAt(npc, sim.Now) ?? "" };
            var ctx = Context(s);
            DialogueTopicDef topic;
            if (forcedTopicId != null)
            {
                topic = Topic(forcedTopicId);
                if (topic == null || topic.role == "closer" || !IsEligible(ctx, topic)) return null;
            }
            else topic = PickTopic(ctx, "opener", "", s);
            if (topic == null) return null;
            s.startAffinity = ctx.rel.affinity;
            s.snapshot = Snapshot.Take(sim);
            s.target = TargetExchanges(ctx);
            session = s;
            Present(s, ctx, topic, "", "", keepReplyId);
            return s.view;
        }

        /// <summary>Answers with one of the replies on screen and returns what comes next.</summary>
        public DialogueView Choose(int replyIndex)
        {
            var s = session;
            if (s == null) return null;
            if (s.view.ended || replyIndex < 0 || replyIndex >= s.replies.Count || !s.view.replies[replyIndex].enabled) return s.view;
            var reply = s.replies[replyIndex];
            var npc = s.npc;
            var mem = Memory(npc);
            string said = s.view.replies[replyIndex].text;

            // The NPC answers what was said in the situation it was said in, before the consequences land.
            var before = Context(s);
            before.amount = s.topic.amount;
            string reaction = PickReaction(before, reply);

            sim.relationships.Converse(npc, reply.affinity);
            s.net += reply.affinity;
            Effects.Apply(sim, reply.effects, npc.id);
            foreach (var f in Flags(reply.forget)) MathUtil.Drop(ref mem.flags, f);
            foreach (var f in Flags(reply.remember)) mem.flags[f] = sim.Today;
            s.notices.Clear();
            RunAction(s, before, reply, mem);
            s.happened.AddRange(s.notices);
            s.exchanges++;
            sim.time.Advance(Settings.minutesPerExchange + Math.Max(0, reply.minutes), sim.activities.Get("socialize"));

            // A reply that steers the talk somewhere earns one more exchange, up to the limit.
            if (reply.leads != "" && s.exchanges >= s.target) s.target = Math.Min(Settings.maxExchanges, s.exchanges + 1);
            bool over = reply.ends || s.exchanges >= s.target || !npc.alive || sim.state.meta.gameOver;
            if (!over)
            {
                var ctx = Context(s);
                var next = PickTopic(ctx, "body", reply.leads, s);
                if (next != null) { Present(s, ctx, next, reaction, said); return s.view; }
            }
            return Finish(s, said, reaction);
        }

        /// <summary>Ends the conversation politely before its natural end.</summary>
        public DialogueView Leave()
        {
            if (session == null) return null;
            if (session.view.ended) return session.view;
            session.notices.Clear();   // already shown with the exchange being left
            return Finish(session, "", "");
        }

        /// <summary>Plays a whole conversation without an interface, choosing among the open replies (kind ones more often).
        /// Returns null when no dialogue content fits, so the caller can fall back to something simpler.</summary>
        public ActionResult RunAuto(CharacterState npc, string placeId = null)
        {
            if (!CanTalk(npc, out string reason)) return ActionResult.Fail(reason);
            var view = Start(npc, placeId);
            if (view == null) return null;
            string opening = view.lines.Count > 0 ? view.lines[view.lines.Count - 1] : "";
            int guard = 0;
            while (!view.ended && guard++ < Settings.maxExchanges + 2)
            {
                int pick = AutoPick();
                view = pick < 0 ? Leave() : Choose(pick);
            }
            if (!view.ended) view = Leave();
            var res = ActionResult.Ok(npc.firstName + ": \"" + opening + "\"\n" + view.summary);
            res.deltas = view.deltas;
            return res;
        }

        int AutoPick()
        {
            var s = session;
            float total = 0;
            for (int i = 0; i < s.replies.Count; i++)
                if (s.view.replies[i].enabled) total += s.replies[i].affinity >= 0 ? 3f : 1f;
            if (total <= 0) return -1;
            float r = sim.Rng.Value() * total;
            int last = -1;
            for (int i = 0; i < s.replies.Count; i++)
            {
                if (!s.view.replies[i].enabled) continue;
                last = i;
                r -= s.replies[i].affinity >= 0 ? 3f : 1f;
                if (r <= 0) return i;
            }
            return last;
        }

        // ------------------------------------------------------------------ picking content

        DialogueContext Context(Session s)
        {
            var ctx = new DialogueContext(sim, s.npc, s.placeId, s.picks);
            ctx.tone = s.net > 0.5f ? "good" : s.net < -0.5f ? "bad" : "";
            return ctx;
        }

        int TargetExchanges(DialogueContext ctx)
        {
            int n = Settings.minExchanges;
            if (ctx.rel.affinity >= 40 || RelationshipSystem.IsFamily(ctx.rel.kind)) n++;
            if (ctx.npc.personality.extroversion >= 0.6f) n++;
            if (ctx.npcAtWork) n--;   // busy people keep it short
            return Math.Max(Settings.minExchanges, Math.Min(Settings.maxExchanges, n));
        }

        static bool LineFits(DialogueContext ctx, DialogueLineDef l) => ctx.Matches(l.when) && ctx.Resolve(l.text) != null;

        static bool ReplyVisible(DialogueContext ctx, DialogueReplyDef r) =>
            (!r.adult || ctx.bothAdults) && ctx.Matches(r.when) && ctx.Resolve(r.text) != null;

        /// <summary>True when the topic can come up in this context: audience, filter, a usable line and enough replies.</summary>
        public bool IsEligible(DialogueContext ctx, DialogueTopicDef t)
        {
            if (t.adult && !ctx.bothAdults) return false;
            if (ctx.childInvolved && !t.kidSafe) return false;
            if (!ctx.Matches(t.when)) return false;
            ctx.amount = t.amount;
            bool line = false;
            foreach (var l in t.lines) if (LineFits(ctx, l)) { line = true; break; }
            if (!line) return false;
            if (t.role == "closer") return true;
            int visible = 0;
            bool open = false;
            foreach (var r in t.replies)
            {
                if (!ReplyVisible(ctx, r)) continue;
                visible++;
                if (ctx.Allows(r.requires, out _, out _)) open = true;
            }
            return visible >= 2 && open;
        }

        DialogueTopicDef PickTopic(DialogueContext ctx, string role, string leads, Session s)
        {
            var candidates = new List<DialogueTopicDef>();
            foreach (var t in Data.topics)
                if (t.role == role && !s.used.Contains(t.id) && IsEligible(ctx, t)) candidates.Add(t);
            if (candidates.Count == 0) return null;
            if (!string.IsNullOrEmpty(leads))
            {
                var led = candidates.FindAll(t => t.id == leads);
                if (led.Count == 0) led = candidates.FindAll(t => t.category == leads);
                if (led.Count > 0) candidates = led;
            }
            if (role != "closer")
            {
                // The NPC does not bring up again what was discussed a few days ago, unless there is nothing else to say.
                long today = sim.Today;
                var fresh = candidates.FindAll(t => !ctx.memory.topics.TryGetValue(t.id, out long last) || today - last >= t.repeatDays);
                if (fresh.Count > 0) candidates = fresh;
            }
            float total = 0;
            foreach (var t in candidates) total += Math.Max(0.01f, t.weight);
            float r = sim.Rng.Value() * total;
            foreach (var t in candidates)
            {
                r -= Math.Max(0.01f, t.weight);
                if (r <= 0) return t;
            }
            return candidates[candidates.Count - 1];
        }

        DialogueLineDef PickLine(DialogueContext ctx, DialogueTopicDef topic)
        {
            ctx.amount = topic.amount;
            var fits = new List<DialogueLineDef>();
            var weights = new List<float>();
            float total = 0;
            foreach (var l in topic.lines)
            {
                if (!LineFits(ctx, l)) continue;
                // Lines written for this exact kind of person win over generic ones; a line said recently is avoided.
                float w = 1f + 2f * l.when.Specificity();
                if (ctx.memory.lines.Contains(topic.id + "/" + l.id)) w *= 0.1f;
                fits.Add(l); weights.Add(w); total += w;
            }
            if (fits.Count == 0) return null;
            float r = sim.Rng.Value() * total;
            for (int i = 0; i < fits.Count; i++)
            {
                r -= weights[i];
                if (r <= 0) return fits[i];
            }
            return fits[fits.Count - 1];
        }

        string PickReaction(DialogueContext ctx, DialogueReplyDef reply)
        {
            var best = new List<string>();
            int bestScore = -1;
            foreach (var l in reply.reactions)
            {
                if (!ctx.Matches(l.when)) continue;
                string text = ctx.Resolve(l.text);
                if (text == null) continue;
                int score = l.when.Specificity();
                if (score > bestScore) { best.Clear(); bestScore = score; }
                if (score == bestScore) best.Add(text);
            }
            return best.Count == 0 ? "" : sim.Rng.Pick(best);
        }

        void Present(Session s, DialogueContext ctx, DialogueTopicDef topic, string reaction, string said, string keepReplyId = null)
        {
            var mem = ctx.memory;
            var line = PickLine(ctx, topic);
            s.topic = topic;
            s.used.Add(topic.id);
            if (!s.categories.Contains(topic.category)) s.categories.Add(topic.category);
            mem.topics[topic.id] = sim.Today;
            string key = topic.id + "/" + line.id;
            mem.lines.Remove(key);
            mem.lines.Add(key);

            var visible = new List<DialogueReplyDef>();
            foreach (var r in topic.replies) if (ReplyVisible(ctx, r)) visible.Add(r);
            if (s.exchanges + 1 >= Settings.maxExchanges)
            {
                // Nothing can follow the last exchange, so replies that try to change the subject are left out when possible.
                var plain = visible.FindAll(r => r.leads == "");
                if (plain.Count >= 2 && plain.Exists(r => ctx.Allows(r.requires, out _, out _))) visible = plain;
            }
            // More answers than fit: drop some at random, generic ones first, never the last one the player can actually say.
            int max = Math.Max(2, Settings.maxReplies);
            while (visible.Count > max)
            {
                Predicate<DialogueReplyDef> removable = r => r.id != keepReplyId
                    && visible.Exists(o => o != r && ctx.Allows(o.requires, out _, out _));
                var pool = visible.FindAll(r => removable(r) && !r.adult && r.when.Specificity() == 0);
                if (pool.Count == 0) pool = visible.FindAll(removable);
                if (pool.Count == 0) pool = visible.FindAll(r => r.id != keepReplyId);
                visible.Remove(sim.Rng.Pick(pool));
            }
            s.replies = visible;

            var view = NewView(s, ctx, said);
            if (reaction != "") view.lines.Add(reaction);
            view.lines.Add(ctx.Resolve(line.text));
            view.topicId = topic.id;
            view.lineId = line.id;
            view.category = topic.category;
            view.exchange = s.exchanges + 1;
            foreach (var r in visible)
            {
                bool ok = ctx.Allows(r.requires, out string reason, out string badge);
                view.replies.Add(new DialogueReplyView { id = r.id, text = ctx.Resolve(r.text), enabled = ok, detail = ok ? badge : reason });
            }
            s.view = view;
        }

        DialogueView NewView(Session s, DialogueContext ctx, string said)
        {
            var view = new DialogueView
            {
                npcId = s.npc.id, speaker = s.npc.FullName, playerSaid = said,
                subtitle = RelationshipSystem.KindLabel(ctx.rel.kind) + " · " + DialogueContext.MoodLabel(ctx.mood, s.npc.gender)
            };
            view.notices.AddRange(s.notices);
            return view;
        }

        // ------------------------------------------------------------------ consequences

        void RunAction(Session s, DialogueContext ctx, DialogueReplyDef reply, DialogueMemory mem)
        {
            if (reply.action == "") return;
            var p = sim.Player;
            var npc = s.npc;
            bool separate = npc.accountId != p.accountId && sim.GetAccount(npc.accountId) != null;
            switch (reply.action)
            {
                case "lend":
                {
                    double amount = sim.economy.Price(s.topic.amount);
                    if (!separate || !sim.economy.Transfer(p.accountId, npc.accountId, amount, "Empréstimo para " + npc.firstName)) break;
                    mem.loan = MathUtil.Round2(mem.loan + amount);
                    mem.flags["loan"] = sim.Today;
                    s.notices.Add("Você emprestou " + GameCalendar.Money(amount) + " para " + npc.firstName + ".");
                    break;
                }
                case "repay":
                {
                    double paid = separate ? sim.economy.TransferUpTo(npc.accountId, p.accountId, mem.loan, "Devolução de " + npc.firstName) : 0;
                    mem.loan = MathUtil.Round2(mem.loan - paid);
                    if (paid > 0) s.notices.Add(npc.firstName + " devolveu " + GameCalendar.Money(paid) + ".");
                    if (mem.loan < 0.01) { mem.loan = 0; MathUtil.Drop(ref mem.flags, "loan"); }
                    else
                    {
                        mem.flags["loan"] = sim.Today;   // still short: the rest comes another day
                        s.notices.Add("Ainda faltam " + GameCalendar.Money(mem.loan) + ".");
                    }
                    break;
                }
                case "forgive":
                    mem.loan = 0;
                    MathUtil.Drop(ref mem.flags, "loan");
                    break;
                case "tip":
                {
                    var acc = sim.GetAccount(npc.accountId);
                    double amount = sim.economy.Price(s.topic.amount);
                    if (!separate || acc.balance < sim.economy.Price(25)) break;   // only from a home that can spare it
                    double paid = sim.economy.TransferUpTo(npc.accountId, p.accountId, amount, "Presente de " + npc.firstName);
                    if (paid > 0) s.notices.Add(npc.firstName + " te deu " + GameCalendar.Money(paid) + ".");
                    break;
                }
                case "gossip":
                {
                    var g = ctx.Gossip;
                    if (g == null) break;
                    mem.gossip.Add(g.key);
                    sim.Log(LogKind.Social, npc.firstName + " contou que " + g.who.firstName + " " + g.text + ".");
                    break;
                }
            }
        }

        DialogueView Finish(Session s, string said, string reaction)
        {
            var npc = s.npc;
            var p = sim.Player;
            var mem = Memory(npc);
            var ctx = Context(s);
            string bye = "";
            var closer = PickTopic(ctx, "closer", "", s);
            if (closer != null)
            {
                var line = PickLine(ctx, closer);
                bye = ctx.Resolve(line.text);
                string key = closer.id + "/" + line.id;
                mem.lines.Remove(key);
                mem.lines.Add(key);
            }

            var about = new List<string>();
            foreach (var c in s.categories)
                if (Data.categories.TryGetValue(c, out string label) && label != "" && !about.Contains(label)) about.Add(label);
            string subject = about.Count == 0 ? "" : " sobre " + Join(about);

            if (s.exchanges > 0)
            {
                // What any good chat gives, whatever was said.
                p.attr.Add("communication", 0.15f);
                if (s.net >= 0) p.needs.Add("happiness", 2);
                if (mem.lastDay != sim.Today) mem.talksToday = 0;
                mem.talks++;
                mem.talksToday++;
                mem.lastDay = sim.Today;
                if (npc.alive) sim.relationships.Converse(npc, 0f, "conversaram" + subject);
            }
            Prune(mem);
            if (s.exchanges >= 2 && npc.alive)
            {
                // People who enjoyed the talk sometimes let something personal slip.
                string told = sim.bonds.MaybeReveal(npc, s.net);
                if (told != null) s.happened.Add(told);
            }

            var view = NewView(s, ctx, said);
            if (reaction != "") view.lines.Add(reaction);
            if (bye != "") view.lines.Add(bye);
            view.ended = true;
            view.exchange = s.exchanges;
            view.category = "farewell";
            view.summary = s.exchanges == 0 ? "Vocês mal se falaram." : about.Count == 0 ? "Vocês trocaram algumas palavras." : "Vocês conversaram" + subject + ".";
            foreach (var n in s.happened) view.summary += " " + n;
            float gained = ctx.rel.affinity - s.startAffinity;
            if (Math.Abs(gained) >= 0.05f)
                view.deltas.Add((gained > 0 ? "+" : "−") + Math.Abs(gained).ToString("0.#", CultureInfo.InvariantCulture).Replace('.', ',') + " Afinidade");
            if (s.snapshot != null) view.deltas.AddRange(s.snapshot.Diff(sim, 4));
            s.replies = new List<DialogueReplyDef>();
            s.view = view;
            return view;
        }

        static readonly char[] FlagSeparators = { ' ', ',' };

        /// <summary>Splits a "remember"/"forget" value into flag names.</summary>
        public static string[] Flags(string value) =>
            string.IsNullOrEmpty(value) ? new string[0] : value.Split(FlagSeparators, StringSplitOptions.RemoveEmptyEntries);

        static string Join(List<string> parts)
        {
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " e " + parts[parts.Count - 1];
        }

        static void Prune(DialogueMemory mem)
        {
            while (mem.lines.Count > 40) mem.lines.RemoveAt(0);
            while (mem.gossip.Count > 60) mem.gossip.RemoveAt(0);
            while (mem.topics.Count > 80)
            {
                string oldest = null;
                long day = long.MaxValue;
                foreach (var kv in mem.topics) if (kv.Value < day) { day = kv.Value; oldest = kv.Key; }
                MathUtil.Drop(ref mem.topics, oldest);
            }
        }
    }
}
