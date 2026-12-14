using System;
using System.Collections.Generic;
using System.Text;

namespace OpwnWorld.Sim
{
    /// <summary>Fresh news about somebody else that an NPC can pass on.</summary>
    public class DialogueGossip
    {
        public CharacterState who;
        public string text;                    // third person, follows the name: "perdeu o emprego"
        public string tag;                     // see DialogueContext.NpcEventTag
        public string key;
    }

    /// <summary>
    /// Everything a line of dialogue may depend on, read from the simulation at one moment: who the two people are to
    /// each other, the NPC's personality, mood and recent life, where and when they are talking and what the NPC knows
    /// about the player. It evaluates <see cref="DialogueWhen"/> filters and fills the placeholders of a text.
    /// It only reads state; nothing here changes the world.
    /// </summary>
    public class DialogueContext
    {
        public readonly Simulation sim;
        public readonly CharacterState npc, player;
        public readonly Relationship rel;
        public readonly DialogueMemory memory;
        public readonly DialogueSettings settings;
        public readonly string placeId, placeType;
        public readonly int npcAge, playerAge;
        public readonly string daypart, mood;
        public readonly HashSet<string> npcEvents, playerEvents;
        public readonly bool knowsPlayerNews, sameHousehold, npcAtWork, bothAdults, childInvolved, romanceOk;
        /// <summary>"" | good | bad. Set by the running conversation.</summary>
        public string tone = "";
        /// <summary>Money involved in the topic being shown (price index 1).</summary>
        public float amount;

        readonly Dictionary<string, string> picks;
        DialogueGossip gossip;
        bool gossipSearched;

        public const int ChildAge = 13, AdultAge = 18, MaxRomanceAgeGap = 12;

        /// <param name="picks">People already chosen for placeholders in this conversation, so a name stays the same from line to line.</param>
        public DialogueContext(Simulation sim, CharacterState npc, string placeId, Dictionary<string, string> picks = null)
        {
            this.sim = sim;
            this.npc = npc;
            this.picks = picks ?? new Dictionary<string, string>();
            player = sim.Player;
            settings = sim.content.dialogues.settings;
            rel = sim.relationships.Ensure(npc);
            memory = sim.dialogue.Memory(npc);
            this.placeId = placeId ?? "";
            placeType = sim.content.TypeOf(this.placeId)?.id ?? "";
            long today = sim.Today;
            npcAge = npc.AgeYears(today);
            playerAge = sim.PlayerAge;
            daypart = DaypartOf(sim.Now);
            npcEvents = NpcEvents(sim, npc);
            mood = MoodOf(sim, npc, npcEvents);
            playerEvents = PlayerEvents(sim);
            sameHousehold = npc.householdId != null && npc.householdId == player.householdId;
            var biz = npc.job != null ? sim.GetBusiness(npc.job.businessId) : null;
            npcAtWork = biz != null && biz.placeId == this.placeId;
            bothAdults = npcAge >= AdultAge && playerAge >= AdultAge;
            childInvolved = npcAge < ChildAge || playerAge < ChildAge;
            romanceOk = bothAdults && !RelationshipSystem.IsFamily(rel.kind) && Math.Abs(npcAge - playerAge) <= MaxRomanceAgeGap
                        && (player.partnerId == "" || player.partnerId == npc.id) && (npc.partnerId == "" || npc.partnerId == player.id);
            var k = rel.kind;
            knowsPlayerNews = sameHousehold || RelationshipSystem.IsFamily(k) || k == RelationKind.Friend || k == RelationKind.BestFriend
                              || k == RelationKind.Partner || k == RelationKind.Spouse || k == RelationKind.Coworker || k == RelationKind.Boss
                              || k == RelationKind.Classmate || memory.talks >= 2 || rel.affinity >= 35;
        }

        // ------------------------------------------------------------------ derived facts

        public static string DaypartOf(long clock)
        {
            switch (GameCalendar.PeriodOf(GameCalendar.MinuteOfDay(clock)))
            {
                case DayPeriod.Morning: return "morning";
                case DayPeriod.Afternoon: return "afternoon";
                case DayPeriod.Evening: return "evening";
                default: return "night";
            }
        }

        /// <summary>Classifies a line of an NPC's life history (<see cref="CharacterState.history"/>). "" = nothing to talk about.</summary>
        public static string NpcEventTag(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.Contains("perdeu o emprego")) return "job_lost";
            if (text.Contains("conseguiu emprego")) return "job_new";
            if (text.Contains("promovid")) return "promoted";
            if (text.Contains("se formou")) return "graduated";
            if (text.Contains("aposentou")) return "retired";
            if (text.Contains("namorar")) return "dating";
            if (text.Contains("se casou")) return "married";
            if (text.Contains("bebê")) return "baby";
            if (text.Contains("faleceu")) return "died";
            return "";
        }

        /// <summary>Classifies an important entry of the player's history. "" = not something people comment on.</summary>
        public static string PlayerEventTag(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.Contains("Promoção")) return "promotion";
            if (text.Contains("começou a trabalhar") || text.Contains("efetivado")) return "job_new";
            if (text.Contains("demitido")) return "job_lost";
            if (text.Contains("Reprovado")) return "school_fail";
            if (text.Contains("Aprovado") || text.Contains("Formatura") || text.Contains("concluiu o Ensino")) return "school_pass";
            if (text.Contains("Você concluiu")) return "course_done";
            if (text.Contains("Aniversário")) return "birthday";
            if (text.Contains("internado")) return "hospital";
            if (text.Contains("começaram a namorar")) return "dating";
            if (text.Contains("se casaram")) return "married";
            if (text.Contains("divorci") || text.Contains("terminou o relacionamento") || text.Contains("terminou o namoro")) return "breakup";
            if (text.Contains("Você se mudou")) return "moved";
            if (text.Contains("faleceu")) return "grief";
            if (text.Contains("agora é o proprietário")) return "bought_business";
            return "";
        }

        public static HashSet<string> NpcEvents(Simulation sim, CharacterState npc)
        {
            var set = new HashSet<string>();
            var cfg = sim.content.dialogues.settings;
            long today = sim.Today;
            for (int i = npc.history.Count - 1; i >= 0; i--)
            {
                var h = npc.history[i];
                if (today - h.day > cfg.npcEventDays) break;
                string tag = NpcEventTag(h.text);
                if (tag != "" && tag != "died") set.Add(tag);
            }
            // Mourning: somebody of the same home died recently.
            foreach (var c in sim.state.characters)
                if (!c.alive && c != npc && c.householdId == npc.householdId && today - c.deathDay <= cfg.griefDays && today >= c.deathDay) { set.Add("grief"); break; }
            return set;
        }

        public static HashSet<string> PlayerEvents(Simulation sim)
        {
            var set = new HashSet<string>();
            var hist = sim.Player.history;
            long today = sim.Today;
            int days = sim.content.dialogues.settings.playerEventDays;
            for (int i = hist.Count - 1; i >= 0; i--)
            {
                if (today - hist[i].day > days) break;
                string tag = PlayerEventTag(hist[i].text);
                if (tag != "") set.Add(tag);
            }
            return set;
        }

        /// <summary>
        /// NPC needs are not simulated minute by minute, so their mood is derived: what happened to them lately, the
        /// bills at home, and a daily disposition that depends on personality. Stable for the whole day.
        /// </summary>
        public static string MoodOf(Simulation sim, CharacterState npc, HashSet<string> events = null)
        {
            if (events == null) events = NpcEvents(sim, npc);
            if (events.Contains("grief") || events.Contains("job_lost")) return "sad";
            if (events.Contains("job_new") || events.Contains("promoted") || events.Contains("graduated") || events.Contains("married")
                || events.Contains("baby") || events.Contains("dating")) return "happy";
            long day = sim.Today;
            int age = npc.AgeYears(day);
            var home = sim.HouseholdOf(npc);
            if (age >= AdultAge && home != null && home.monthsInArrears > 0) return "stressed";
            float roll = Rng.Hash01(Rng.StableHash(npc.id) + 7919, day);
            float gloom = 0.10f + (1f - npc.personality.kindness) * 0.06f + (age >= AdultAge && sim.state.economy.phase == 2 ? 0.08f : 0f);
            float cheer = 0.18f + npc.personality.extroversion * 0.15f + npc.personality.kindness * 0.07f;
            if (roll < gloom * 0.5f) return "sad";
            if (roll < gloom) return age >= ChildAge ? "stressed" : "sad";
            if (roll > 1f - cheer) return "happy";
            return "ok";
        }

        public static string MoodLabel(string mood, Gender g)
        {
            bool f = g == Gender.Female;
            switch (mood)
            {
                case "happy": return f ? "animada" : "animado";
                case "sad": return "triste";
                case "stressed": return f ? "estressada" : "estressado";
                default: return f ? "tranquila" : "tranquilo";
            }
        }

        /// <summary>Expands a kind name or group into relation kinds. Returns false for an unknown name.</summary>
        public static bool ExpandKind(string name, List<RelationKind> into)
        {
            switch (name)
            {
                case "family": into.Add(RelationKind.Mother); into.Add(RelationKind.Father); into.Add(RelationKind.Child); into.Add(RelationKind.Sibling); return true;
                case "parent": into.Add(RelationKind.Mother); into.Add(RelationKind.Father); return true;
                case "friends": into.Add(RelationKind.Friend); into.Add(RelationKind.BestFriend); return true;
                case "romance": into.Add(RelationKind.Partner); into.Add(RelationKind.Spouse); return true;
                case "work": into.Add(RelationKind.Coworker); into.Add(RelationKind.Boss); return true;
            }
            foreach (RelationKind k in Enum.GetValues(typeof(RelationKind)))
                if (k.ToString() == name) { into.Add(k); return true; }
            return false;
        }

        static readonly List<RelationKind> kindScratch = new List<RelationKind>();

        bool KindIn(List<string> names)
        {
            lock (kindScratch)
            {
                kindScratch.Clear();
                foreach (var n in names) ExpandKind(n, kindScratch);
                return kindScratch.Contains(rel.kind);
            }
        }

        public static float Trait(Personality p, string key)
        {
            switch (key)
            {
                case "extroversion": return p.extroversion;
                case "kindness": return p.kindness;
                case "ambition": return p.ambition;
                case "diligence": return p.diligence;
            }
            return 0.5f;
        }

        /// <summary>The freshest thing that happened to somebody else that this NPC has not told the player yet.</summary>
        public DialogueGossip Gossip
        {
            get
            {
                if (gossipSearched) return gossip;
                gossipSearched = true;
                long today = sim.Today, best = long.MinValue;
                foreach (var c in sim.state.characters)
                {
                    if (c == npc || c == player || c.householdId == npc.householdId || c.householdId == player.householdId) continue;
                    for (int i = c.history.Count - 1; i >= 0; i--)
                    {
                        var h = c.history[i];
                        if (today - h.day > settings.gossipDays) break;
                        string tag = NpcEventTag(h.text);
                        if (h.day <= best || tag == "") continue;
                        string key = c.id + ":" + h.day + ":" + tag;
                        if (memory.gossip.Contains(key)) continue;
                        best = h.day;
                        gossip = new DialogueGossip { who = c, key = key, tag = tag, text = h.text.Replace("o(a)", c.gender == Gender.Female ? "a" : "o") };
                    }
                }
                return gossip;
            }
        }

        // ------------------------------------------------------------------ filters

        public bool Matches(DialogueWhen w)
        {
            if (w == null) return true;
            if (w.kinds.Count > 0 && !KindIn(w.kinds)) return false;
            if (w.notKinds.Count > 0 && KindIn(w.notKinds)) return false;
            if (rel.affinity < w.affinityMin || rel.affinity > w.affinityMax) return false;
            if (npcAge < w.npcAgeMin || npcAge > w.npcAgeMax || playerAge < w.playerAgeMin || playerAge > w.playerAgeMax) return false;
            foreach (var kv in w.traitMin) if (Trait(npc.personality, kv.Key) < kv.Value) return false;
            foreach (var kv in w.traitMax) if (Trait(npc.personality, kv.Key) > kv.Value) return false;
            switch (w.npcJob)
            {
                case "": break;
                case "any": if (npc.job == null) return false; break;
                case "none": if (npc.job != null || npc.retired) return false; break;
                case "retired": if (!npc.retired) return false; break;
                default: if (npc.job == null || npc.job.professionId != w.npcJob) return false; break;
            }
            if (w.npcMood.Count > 0 && !w.npcMood.Contains(mood)) return false;
            if (w.npcEvent != "" && !(w.npcEvent == "any" ? npcEvents.Count > 0 : npcEvents.Contains(w.npcEvent))) return false;
            if (w.npcAtWork != "" && npcAtWork != (w.npcAtWork == "yes")) return false;
            if (w.places.Count > 0 && !w.places.Contains(placeType)) return false;
            if (w.dayparts.Count > 0 && !w.dayparts.Contains(daypart)) return false;
            switch (w.playerJob)
            {
                case "": break;
                case "any": if (player.job == null) return false; break;
                case "none": if (player.job != null) return false; break;
                default: if (player.job == null || player.job.professionId != w.playerJob) return false; break;
            }
            switch (w.playerSchool)
            {
                case "": break;
                case "basic": if (!player.education.InBasicSchool) return false; break;
                case "course": if (!player.education.InCourse) return false; break;
                case "any": if (!player.education.InBasicSchool && !player.education.InCourse) return false; break;
                case "none": if (player.education.InBasicSchool || player.education.InCourse) return false; break;
            }
            if (w.playerEvent != "" && !(knowsPlayerNews && playerEvents.Contains(w.playerEvent))) return false;
            foreach (var kv in w.needMin) if (player.needs.Get(kv.Key) < kv.Value) return false;
            foreach (var kv in w.needMax) if (player.needs.Get(kv.Key) > kv.Value) return false;
            if (memory.talks < w.talksMin || memory.talks > w.talksMax) return false;
            if (w.flag != "")
            {
                if (!memory.flags.TryGetValue(w.flag, out long since)) return false;
                long days = sim.Today - since;
                if (days < w.flagDaysMin || days > w.flagDaysMax) return false;
            }
            if (w.notFlag != "" && memory.flags.ContainsKey(w.notFlag)) return false;
            if (w.romanceOk && !romanceOk) return false;
            if (w.gossip != "")
            {
                // A death is news too, but it is never told in the tone of everyday gossip.
                var g = Gossip;
                bool death = g != null && g.tag == "died";
                if (w.gossip == "no" ? g != null : w.gossip == "death" ? !death : (g == null || death)) return false;
            }
            if (w.sameHousehold != "" && sameHousehold != (w.sameHousehold == "yes")) return false;
            if (w.economy != "")
            {
                int phase = sim.state.economy.phase;
                if ((w.economy == "recession") != (phase == 2) || (w.economy == "expansion") != (phase == 0)) return false;
            }
            if (w.tone != "" && w.tone != tone) return false;
            return true;
        }

        /// <summary>Checks a reply's lock. <paramref name="reason"/> is the text shown on the locked reply; <paramref name="badge"/> names the skill that unlocked it.</summary>
        public bool Allows(DialogueRequireDef req, out string reason, out string badge)
        {
            reason = "";
            badge = "";
            if (req == null) return true;
            foreach (var kv in req.attr)
            {
                badge = Attributes.Label(kv.Key);
                float have = player.attr.Get(kv.Key);
                if (have < kv.Value) { reason = "Requer " + Attributes.Label(kv.Key) + " " + kv.Value.ToString("0") + " (você tem " + Math.Floor(have).ToString("0") + ")"; return false; }
            }
            if (req.affinity > 0)
            {
                if (badge == "") badge = "Afinidade";
                if (rel.affinity < req.affinity) { reason = "Requer afinidade " + req.affinity.ToString("0") + " (vocês têm " + Math.Floor(rel.affinity).ToString("0") + ")"; return false; }
            }
            foreach (var kv in req.need)
                if (player.needs.Get(kv.Key) < kv.Value)
                {
                    reason = kv.Key == "energy" ? "Você está sem energia para isso" : "Requer " + Needs.Label(kv.Key) + " " + kv.Value.ToString("0");
                    return false;
                }
            if (req.money > 0)
            {
                double price = sim.economy.Price(req.money);
                if (sim.PlayerMoney + 1e-6 < price) { reason = "Você não tem " + GameCalendar.Money(price); return false; }
            }
            return true;
        }

        // ------------------------------------------------------------------ placeholders

        /// <summary>Every placeholder a text may use. Gendered endings use {p:o|a} (player), {n:..} (NPC), {g:..} (gossip subject), {c:..} (NPC's child), {f:..} (friend).</summary>
        public static readonly string[] Placeholders =
        {
            "npc", "player", "greeting", "place", "job", "workplace", "playerJob", "playerWorkplace", "goal", "partner", "partnerRole",
            "child", "playerParent", "friend", "gossipName", "gossipEvent", "amount", "loan"
        };

        /// <summary>Placeholders that always have a value, whoever is talking and wherever.</summary>
        public static readonly string[] AlwaysAvailable = { "npc", "player", "greeting", "p", "n" };

        public static bool IsGenderForm(string token) =>
            token.Length > 2 && token[1] == ':' && "pngcf".IndexOf(token[0]) >= 0 && token.IndexOf('|') > 1 && token.IndexOf('|') == token.LastIndexOf('|');

        /// <summary>Name of a placeholder token: "job" for {job}, "p" for {p:o|a}.</summary>
        public static string TokenName(string token) => IsGenderForm(token) ? token.Substring(0, 1) : token;

        /// <summary>Lists the tokens between braces of a text, or null when the braces are unbalanced.</summary>
        public static List<string> Tokens(string text)
        {
            var list = new List<string>();
            if (text == null) return list;
            int i = 0;
            while (i < text.Length)
            {
                char ch = text[i];
                if (ch == '}') return null;
                if (ch != '{') { i++; continue; }
                int end = text.IndexOf('}', i + 1);
                if (end < 0 || text.IndexOf('{', i + 1, end - i - 1) >= 0) return null;
                list.Add(text.Substring(i + 1, end - i - 1));
                i = end + 1;
            }
            return list;
        }

        CharacterState Picked(string name, Func<List<CharacterState>> candidates)
        {
            if (picks.TryGetValue(name, out string id))
            {
                var known = sim.GetCharacter(id);
                if (known != null) return known;
            }
            var list = candidates();
            if (list.Count == 0) return null;
            var pick = sim.Rng.Pick(list);
            picks[name] = pick.id;
            return pick;
        }

        CharacterState Partner()
        {
            if (npc.partnerId == "" || npc.partnerId == player.id) return null;
            var c = sim.GetCharacter(npc.partnerId);
            return c != null && c.alive ? c : null;
        }

        CharacterState Child() => Picked("child", () =>
        {
            var list = new List<CharacterState>();
            foreach (var r in npc.relationships)
            {
                if (r.kind != RelationKind.Child || r.otherId == player.id) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c != null && c.alive) list.Add(c);
            }
            return list;
        });

        static int AgeGroup(int age) => age < ChildAge ? 0 : age < AdultAge ? 1 : 2;

        /// <summary>Somebody both of them know: a person of the NPC's generation that the player has a bond with.</summary>
        CharacterState Friend() => Picked("friend", () =>
        {
            var list = new List<CharacterState>();
            long today = sim.Today;
            foreach (var r in player.relationships)
            {
                if (r.otherId == npc.id || RelationshipSystem.IsFamily(r.kind) || r.kind == RelationKind.Rival) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c != null && c.alive && AgeGroup(c.AgeYears(today)) == AgeGroup(npcAge)) list.Add(c);
            }
            return list;
        });

        CharacterState PlayerParent()
        {
            foreach (var r in player.relationships)
            {
                if ((r.kind != RelationKind.Mother && r.kind != RelationKind.Father) || r.otherId == npc.id) continue;
                var c = sim.GetCharacter(r.otherId);
                if (c != null && c.alive) return c;
            }
            return null;
        }

        string Value(string token)
        {
            if (IsGenderForm(token))
            {
                CharacterState who;
                switch (token[0])
                {
                    case 'p': who = player; break;
                    case 'n': who = npc; break;
                    case 'g': who = Gossip?.who; break;
                    case 'c': who = Child(); break;
                    default: who = Friend(); break;
                }
                if (who == null) return null;
                int bar = token.IndexOf('|');
                return who.gender == Gender.Female ? token.Substring(bar + 1) : token.Substring(2, bar - 2);
            }
            switch (token)
            {
                case "npc": return npc.firstName;
                case "player": return player.firstName;
                case "greeting": return daypart == "morning" ? "Bom dia" : daypart == "afternoon" ? "Boa tarde" : "Boa noite";
                case "place": { string n = sim.content.PlaceName(placeId); return n != "" ? n : null; }
                case "job": return npc.job != null && sim.career.Prof(npc) != null ? sim.career.Title(npc).ToLowerInvariant() : null;
                case "workplace": return npc.job != null ? sim.GetBusiness(npc.job.businessId)?.name : null;
                case "playerJob": return player.job != null && sim.career.Prof(player) != null ? sim.career.Title(player).ToLowerInvariant() : null;
                case "playerWorkplace": return player.job != null ? sim.GetBusiness(player.job.businessId)?.name : null;
                case "goal": return string.IsNullOrEmpty(npc.goal) ? null : npc.goal;
                case "partner": return Partner()?.firstName;
                case "partnerRole":
                {
                    var partner = Partner();
                    if (partner == null) return null;
                    var bond = npc.GetRelationship(partner.id);
                    bool married = bond != null && bond.kind == RelationKind.Spouse;
                    bool f = partner.gender == Gender.Female;
                    return married ? (f ? "minha esposa" : "meu marido") : (f ? "minha namorada" : "meu namorado");
                }
                case "child": return Child()?.firstName;
                case "playerParent": return PlayerParent()?.firstName;
                case "friend": return Friend()?.firstName;
                case "gossipName": return Gossip?.who.firstName;
                case "gossipEvent": return Gossip?.text;
                case "amount": return amount > 0 ? GameCalendar.Money(sim.economy.Price(amount)) : null;
                case "loan": return memory.loan > 0.005 ? GameCalendar.Money(memory.loan) : null;
            }
            return null;
        }

        /// <summary>Fills the placeholders of a text. Returns null when one of them has no value in this context (the line cannot be used).</summary>
        public string Resolve(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            if (text.IndexOf('{') < 0) return text;
            var sb = new StringBuilder(text.Length + 16);
            int i = 0;
            while (i < text.Length)
            {
                int open = text.IndexOf('{', i);
                if (open < 0) { sb.Append(text, i, text.Length - i); break; }
                int close = text.IndexOf('}', open + 1);
                if (close < 0) return null;
                sb.Append(text, i, open - i);
                string value = Value(text.Substring(open + 1, close - open - 1));
                if (value == null) return null;   // gendered endings may legitimately be empty ("professor{n:|a}")
                sb.Append(value);
                i = close + 1;
            }
            return sb.ToString();
        }
    }
}
