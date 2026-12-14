using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    /// <summary>
    /// Static checks of dialogues.json, run when content loads: unknown ids, placeholders nobody fills, replies that
    /// could leave the player without an answer, adult content reachable by children, money moved outside the closed loop.
    /// </summary>
    public static class DialogueValidator
    {
        public static readonly string[] Roles = { "opener", "body", "closer" };
        public static readonly string[] EffectTypes = { "need", "attr", "skill", "knowledge", "perf", "stat" };
        public static readonly string[] Actions = { "", "lend", "repay", "forgive", "tip", "gossip" };
        public static readonly string[] Moods = { "happy", "ok", "sad", "stressed" };
        public static readonly string[] Dayparts = { "morning", "afternoon", "evening", "night" };
        public static readonly string[] NpcEvents = { "any", "job_new", "job_lost", "promoted", "graduated", "retired", "dating", "married", "baby", "grief" };
        public static readonly string[] PlayerEvents =
        {
            "promotion", "job_new", "job_lost", "school_pass", "school_fail", "course_done", "birthday", "hospital", "dating", "married",
            "breakup", "moved", "grief", "bought_business"
        };
        public static readonly string[] Traits = { "extroversion", "kindness", "ambition", "diligence" };
        /// <summary>Categories that only exist between adults.</summary>
        public static readonly string[] AdultCategories = { "flirt", "romance" };

        static bool In(string[] set, string v) => Array.IndexOf(set, v) >= 0;

        /// <summary>Throws with every problem found, so a content mistake surfaces at load time and not mid-conversation.</summary>
        public static void Validate(ContentDatabase db)
        {
            var problems = Check(db);
            if (problems.Count > 0) throw new FormatException("dialogues.json: " + string.Join("; ", problems.ToArray()));
        }

        public static List<string> Check(ContentDatabase db)
        {
            var errors = new List<string>();
            var file = db.dialogues;
            var cfg = file.settings;
            if (cfg.minExchanges < 2 || cfg.maxExchanges < cfg.minExchanges || cfg.maxExchanges > 4) errors.Add("settings: a conversation must last 2 to 4 exchanges");
            if (cfg.maxReplies < 2 || cfg.maxReplies > 4) errors.Add("settings: maxReplies must be between 2 and 4");
            if (cfg.minutesPerExchange <= 0) errors.Add("settings: minutesPerExchange must be positive");

            var topics = new Dictionary<string, DialogueTopicDef>();
            var bodyCategories = new HashSet<string>();
            var remembered = new HashSet<string> { "loan" };   // set by the "lend" action
            foreach (var t in file.topics)
            {
                if (string.IsNullOrEmpty(t.id)) { errors.Add("topic without id"); continue; }
                if (topics.ContainsKey(t.id)) errors.Add("duplicate topic id '" + t.id + "'");
                topics[t.id] = t;
                if (t.role == "body") bodyCategories.Add(t.category);
                foreach (var r in t.replies) foreach (var f in DialogueSystem.Flags(r.remember)) remembered.Add(f);
            }

            bool openerFallback = false, bodyFallback = false, closerFallback = false;
            foreach (var t in file.topics)
            {
                string at = "topic '" + t.id + "'";
                if (!In(Roles, t.role)) errors.Add(at + ": unknown role '" + t.role + "'");
                if (!file.categories.ContainsKey(t.category)) errors.Add(at + ": unknown category '" + t.category + "'");
                if (t.kidSafe && t.adult) errors.Add(at + ": cannot be both kidSafe and adult");
                if (In(AdultCategories, t.category) && !t.adult) errors.Add(at + ": category '" + t.category + "' must be adult");
                if (t.weight <= 0) errors.Add(at + ": weight must be positive");
                CheckWhen(db, t.when, at, t.role == "closer", t.adult, remembered, errors);
                if (t.lines.Count == 0) errors.Add(at + ": has no lines");

                var ids = new HashSet<string>();
                bool plainLine = false;
                foreach (var l in t.lines)
                {
                    string lat = at + " line '" + l.id + "'";
                    if (l.id == "" || !ids.Add(l.id)) errors.Add(lat + ": missing or duplicate id");
                    CheckText(l.text, lat, t, errors);
                    CheckWhen(db, l.when, lat, t.role == "closer", t.adult, remembered, errors);
                    if (l.when.Specificity() == 0 && AlwaysResolves(l.text)) plainLine = true;
                }

                if (t.role == "closer")
                {
                    if (t.replies.Count > 0) errors.Add(at + ": a closer has no replies");
                }
                else
                {
                    int always = 0, alwaysOpen = 0;
                    ids.Clear();
                    foreach (var r in t.replies)
                    {
                        string rat = at + " reply '" + r.id + "'";
                        if (r.id == "" || !ids.Add(r.id)) errors.Add(rat + ": missing or duplicate id");
                        CheckText(r.text, rat, t, errors);
                        bool adult = t.adult || r.adult;
                        CheckWhen(db, r.when, rat, false, adult, remembered, errors);
                        CheckReply(db, t, r, rat, bodyCategories, topics, errors);
                        foreach (var x in r.reactions)
                        {
                            CheckText(x.text, rat + " reaction", t, errors);
                            CheckWhen(db, x.when, rat + " reaction", false, adult, remembered, errors);
                        }
                        if (!r.adult && r.when.Specificity() == 0 && AlwaysResolves(r.text))
                        {
                            always++;
                            if (r.requires.IsEmpty) alwaysOpen++;
                        }
                    }
                    // Whatever the context, the player can always see two answers and say at least one of them.
                    if (always < 2 || alwaysOpen < 1) errors.Add(at + ": needs two unconditional replies, one of them without requirements");
                }

                bool fallback = t.kidSafe && !t.adult && t.when.Specificity() == 0 && plainLine;
                if (fallback && t.role == "opener") openerFallback = true;
                if (fallback && t.role == "body") bodyFallback = true;
                if (fallback && t.role == "closer") closerFallback = true;
            }
            // A conversation can always start, continue and end, whoever the two people are.
            if (!openerFallback) errors.Add("no unconditional kid-safe opener");
            if (!bodyFallback) errors.Add("no unconditional kid-safe body topic");
            if (!closerFallback) errors.Add("no unconditional kid-safe closer");
            return errors;
        }

        /// <summary>True when the text only uses placeholders that have a value in every context.</summary>
        static bool AlwaysResolves(string text)
        {
            var tokens = DialogueContext.Tokens(text);
            if (tokens == null) return false;
            foreach (var tk in tokens)
                if (!In(DialogueContext.AlwaysAvailable, DialogueContext.TokenName(tk))) return false;
            return true;
        }

        static void CheckText(string text, string at, DialogueTopicDef topic, List<string> errors)
        {
            if (string.IsNullOrEmpty(text) || text.Trim() != text) { errors.Add(at + ": empty or untrimmed text"); return; }
            var tokens = DialogueContext.Tokens(text);
            if (tokens == null) { errors.Add(at + ": unbalanced braces"); return; }
            foreach (var tk in tokens)
            {
                if (!DialogueContext.IsGenderForm(tk) && !In(DialogueContext.Placeholders, tk)) errors.Add(at + ": unknown placeholder {" + tk + "}");
                if (tk == "amount" && topic.amount <= 0) errors.Add(at + ": {amount} needs a topic amount");
                if (tk == "loan" && topic.when.flag != "loan") errors.Add(at + ": {loan} needs the topic to require the 'loan' flag");
            }
        }

        static void CheckReply(ContentDatabase db, DialogueTopicDef t, DialogueReplyDef r, string at, HashSet<string> bodyCategories,
                               Dictionary<string, DialogueTopicDef> topics, List<string> errors)
        {
            if (!In(Actions, r.action)) errors.Add(at + ": unknown action '" + r.action + "'");
            if (r.minutes < 0) errors.Add(at + ": negative minutes");
            if (r.ends && t.role == "opener") errors.Add(at + ": an opener reply cannot end the conversation");
            if (r.ends && r.leads != "") errors.Add(at + ": a reply cannot both end and lead somewhere");
            if (r.leads != "" && !bodyCategories.Contains(r.leads) && !(topics.TryGetValue(r.leads, out var target) && target.role == "body"))
                errors.Add(at + ": leads to unknown body topic or category '" + r.leads + "'");
            foreach (var e in r.effects)
            {
                if (!In(EffectTypes, e.type)) errors.Add(at + ": effect type '" + e.type + "' is not allowed in dialogue");
                if (e.type == "need" && Array.IndexOf(Needs.Keys, e.key) < 0) errors.Add(at + ": unknown need '" + e.key + "'");
                if (e.type == "attr" && Array.IndexOf(Attributes.Keys, e.key) < 0) errors.Add(at + ": unknown attribute '" + e.key + "'");
                if (e.type == "skill" && !db.skillNames.ContainsKey(e.key)) errors.Add(at + ": unknown skill '" + e.key + "'");
            }
            foreach (var kv in r.requires.attr) if (Array.IndexOf(Attributes.Keys, kv.Key) < 0) errors.Add(at + ": requires unknown attribute '" + kv.Key + "'");
            foreach (var kv in r.requires.need) if (Array.IndexOf(Needs.Keys, kv.Key) < 0) errors.Add(at + ": requires unknown need '" + kv.Key + "'");

            // Money only changes hands between two separate accounts, for an amount the content declares.
            bool money = r.action == "lend" || r.action == "repay" || r.action == "tip";
            if (money && t.when.sameHousehold != "no") errors.Add(at + ": money actions need sameHousehold = no on the topic");
            if ((r.action == "lend" || r.action == "tip") && t.amount <= 0) errors.Add(at + ": action '" + r.action + "' needs a topic amount");
            if (r.action == "lend" && r.requires.money < t.amount) errors.Add(at + ": lending must require the money");
            if (r.action == "lend" && t.when.notFlag != "loan") errors.Add(at + ": only one loan at a time (topic needs notFlag = loan)");
            if ((r.action == "repay" || r.action == "forgive") && t.when.flag != "loan") errors.Add(at + ": needs the topic to require the 'loan' flag");
            if (r.action == "gossip" && t.when.gossip != "yes" && t.when.gossip != "death") errors.Add(at + ": needs the topic to require gossip = yes or death");
        }

        static void CheckWhen(ContentDatabase db, DialogueWhen w, string at, bool closer, bool adult, HashSet<string> remembered, List<string> errors)
        {
            var scratch = new List<RelationKind>();
            foreach (var k in w.kinds) if (!DialogueContext.ExpandKind(k, scratch)) errors.Add(at + ": unknown kind '" + k + "'");
            foreach (var k in w.notKinds) if (!DialogueContext.ExpandKind(k, scratch)) errors.Add(at + ": unknown kind '" + k + "'");
            if (w.affinityMin > w.affinityMax || w.npcAgeMin > w.npcAgeMax || w.playerAgeMin > w.playerAgeMax || w.talksMin > w.talksMax || w.flagDaysMin > w.flagDaysMax)
                errors.Add(at + ": empty range");
            foreach (var kv in w.traitMin) if (!In(Traits, kv.Key)) errors.Add(at + ": unknown trait '" + kv.Key + "'");
            foreach (var kv in w.traitMax) if (!In(Traits, kv.Key)) errors.Add(at + ": unknown trait '" + kv.Key + "'");
            foreach (var kv in w.needMin) if (Array.IndexOf(Needs.Keys, kv.Key) < 0) errors.Add(at + ": unknown need '" + kv.Key + "'");
            foreach (var kv in w.needMax) if (Array.IndexOf(Needs.Keys, kv.Key) < 0) errors.Add(at + ": unknown need '" + kv.Key + "'");
            if (w.npcJob != "" && w.npcJob != "any" && w.npcJob != "none" && w.npcJob != "retired" && !db.professions.ContainsKey(w.npcJob)) errors.Add(at + ": unknown npcJob '" + w.npcJob + "'");
            if (w.playerJob != "" && w.playerJob != "any" && w.playerJob != "none" && !db.professions.ContainsKey(w.playerJob)) errors.Add(at + ": unknown playerJob '" + w.playerJob + "'");
            if (w.playerSchool != "" && w.playerSchool != "basic" && w.playerSchool != "course" && w.playerSchool != "any" && w.playerSchool != "none") errors.Add(at + ": unknown playerSchool '" + w.playerSchool + "'");
            foreach (var m in w.npcMood) if (!In(Moods, m)) errors.Add(at + ": unknown mood '" + m + "'");
            foreach (var d in w.dayparts) if (!In(Dayparts, d)) errors.Add(at + ": unknown daypart '" + d + "'");
            foreach (var p in w.places) if (!db.placeTypes.ContainsKey(p)) errors.Add(at + ": unknown place type '" + p + "'");
            if (w.npcEvent != "" && !In(NpcEvents, w.npcEvent)) errors.Add(at + ": unknown npcEvent '" + w.npcEvent + "'");
            if (w.playerEvent != "" && !In(PlayerEvents, w.playerEvent)) errors.Add(at + ": unknown playerEvent '" + w.playerEvent + "'");
            if (!YesNo(w.npcAtWork) || !YesNo(w.sameHousehold) || !(YesNo(w.gossip) || w.gossip == "death")) errors.Add(at + ": yes/no fields accept only \"yes\", \"no\" or \"\"");
            if (w.economy != "" && w.economy != "recession" && w.economy != "stable" && w.economy != "expansion") errors.Add(at + ": unknown economy '" + w.economy + "'");
            if (w.tone != "" && w.tone != "good" && w.tone != "bad") errors.Add(at + ": unknown tone '" + w.tone + "'");
            if (w.tone != "" && !closer) errors.Add(at + ": tone can only filter closing lines");
            if (w.romanceOk && !adult) errors.Add(at + ": romanceOk is only allowed in adult content");
            if (w.flag != "" && !remembered.Contains(w.flag)) errors.Add(at + ": flag '" + w.flag + "' is never remembered by any reply");
            if (w.notFlag != "" && !remembered.Contains(w.notFlag)) errors.Add(at + ": flag '" + w.notFlag + "' is never remembered by any reply");
            if ((w.flagDaysMin > 0 || w.flagDaysMax < int.MaxValue) && w.flag == "") errors.Add(at + ": flagDays without a flag");
        }

        static bool YesNo(string v) => v == "" || v == "yes" || v == "no";
    }
}
