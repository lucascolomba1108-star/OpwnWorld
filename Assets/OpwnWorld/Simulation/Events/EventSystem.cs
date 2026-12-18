using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public class EventChoiceView
    {
        public string label;
        public bool enabled = true;
    }

    public class EventView
    {
        public string title, text;
        public List<EventChoiceView> choices = new List<EventChoiceView>();
    }

    /// <summary>
    /// Life and work events defined as data. Probability comes from the player's situation (age, needs, attributes,
    /// job, family finances), never from numbers unrelated to the rest of the simulation.
    /// Events with more than one possible choice wait for a decision and interrupt time skips.
    /// </summary>
    public class EventSystem
    {
        readonly Simulation sim;
        public EventSystem(Simulation sim) { this.sim = sim; }

        /// <summary>
        /// Chance that the day draws a life event. Life events keep their per-YEAR odds through cooldowns expressed in the
        /// short year (content), and the daily draw is tuned so that, on average, something happens every two days or so:
        /// with a catalogue large enough that some event is always possible, this chance IS the pace of the random ones
        /// (the consequences of past choices and what happens in the street come on top).
        /// </summary>
        public const float DailyChance = 0.62f;

        public bool HasPending => sim.state.events.pending != null;

        /// <summary>True when a decision event already came up today: there is never more than one per day.</summary>
        public bool DecidedToday(long day) => sim.state.events.lastDecisionDay == day;

        public void DailyRoll(long day)
        {
            if (!HasPending) sim.state.events.interview = null;   // an interview never outlives its questions
            if (HasPending || sim.state.meta.gameOver || DecidedToday(day)) return;
            if (sim.crime.Inside) return;   // behind bars the days belong to the prison: life outside waits
            // What past choices set in motion comes first: a consequence does not depend on the luck of the day.
            if (FireScheduled(day)) return;
            if (!sim.Rng.Chance(DailyChance)) return;
            var ev = Pick("life", day, out string npcId);
            if (ev == null) return;
            // When the best the day has to offer was already lived many times, the day may as well stay quiet.
            int times = sim.state.events.seen.TryGetValue(ev.id, out int n) ? n : 0;
            if (!sim.Rng.Chance(1f / (1f + Staleness * times))) return;
            Fire(ev, npcId, day);
        }

        /// <summary>Raises an event of a given context right now (used by manual work shifts and management).</summary>
        public bool TriggerContext(string context)
        {
            if (HasPending || sim.state.meta.gameOver || DecidedToday(sim.Today)) return false;
            var ev = Pick(context, sim.Today, out string npcId);
            if (ev == null) return false;
            Fire(ev, npcId, sim.Today);
            return true;
        }

        EventDef Pick(string context, long day, out string npcId)
        {
            npcId = null;
            var candidates = new List<EventDef>();
            var npcs = new List<string>();
            var weights = new List<float>();
            float total = 0;
            foreach (var ev in sim.content.eventList)
            {
                if (ev.context != context) continue;
                if (sim.state.events.lastFired.TryGetValue(ev.id, out long last) && (ev.once || day - last < ev.cooldownDays)) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                string npc = null;
                if (ev.npcRole != "")
                {
                    npc = sim.relationships.PickByRole(ev.npcRole);
                    if (npc == null) continue;
                }
                float w = ev.weight * Scale(ev.weightKey, ev.weightInvert) * Novelty(ev.id);
                if (w <= 0) continue;
                candidates.Add(ev); npcs.Add(npc); weights.Add(w); total += w;
            }
            if (candidates.Count == 0) return null;
            float r = sim.Rng.Value() * total;
            for (int i = 0; i < candidates.Count; i++)
            {
                r -= weights[i];
                if (r <= 0) { npcId = npcs[i]; return candidates[i]; }
            }
            npcId = npcs[candidates.Count - 1];
            return candidates[candidates.Count - 1];
        }

        /// <summary>
        /// How much a quality of the player pulls a weight: 1 at the middle of the scale, 0 at one end and 2 at the other.
        /// The key is "need.x", "attr.x", "skill.x", "trait.x" or "youth.popularity"; an empty key leaves the weight alone.
        /// </summary>
        float Scale(string key, bool invert, string npcId = null)
        {
            if (string.IsNullOrEmpty(key)) return 1f;
            var p = sim.Player;
            if (key.StartsWith("npc."))
            {
                // A trait of the person of the event: the same answer lands differently with different people.
                var npc = sim.GetCharacter(npcId);
                float t = npc != null ? Conditions.Trait(npc, key.Substring(4)) : 50f;
                return (invert ? 100 - t : t) / 50f;
            }
            float v = key.StartsWith("need.") ? p.needs.Get(key.Substring(5))
                    : key.StartsWith("attr.") ? p.attr.Get(key.Substring(5))
                    : key.StartsWith("skill.") ? p.Skill(key.Substring(6))
                    : key.StartsWith("trait.") ? Conditions.Trait(p, key.Substring(6))
                    : key == "youth.popularity" ? sim.youth.Popularity : 50f;
            v = MathUtil.Clamp100(v);
            return (invert ? 100 - v : v) / 50f;
        }

        // ------------------------------------------------------------------ life marks and consequences

        public bool HasMark(string id) => id != null && sim.state.events.flags.ContainsKey(id);

        /// <summary>The marks the player carries, oldest first.</summary>
        public List<MarkDef> Marks()
        {
            var list = new List<MarkDef>();
            foreach (var kv in sim.state.events.flags)
                if (sim.content.marks.TryGetValue(kv.Key, out var m)) list.Add(m);
            list.Sort((a, b) => sim.state.events.flags[a.id].CompareTo(sim.state.events.flags[b.id]));
            return list;
        }

        public void SetMark(string id)
        {
            if (string.IsNullOrEmpty(id) || HasMark(id)) return;
            sim.state.events.flags[id] = sim.Today;
            if (sim.content.marks.TryGetValue(id, out var m) && !m.hidden)
                sim.Log(LogKind.Life, "Marca da vida: " + m.name + (m.desc != "" ? " — " + m.desc : ""), true);
        }

        public void ClearMark(string id)
        {
            if (id != null) MathUtil.Drop(ref sim.state.events.flags, id);
        }

        /// <summary>Sets a follow-up event in motion: it comes by itself in <paramref name="days"/> days, with the same person.</summary>
        public void Schedule(string eventId, string npcId, int days)
        {
            if (!sim.content.events.TryGetValue(eventId ?? "", out var ev)) return;
            var list = sim.state.events.scheduled;
            // The same consequence is not queued twice.
            foreach (var s in list) if (s.eventId == eventId) return;
            if (list.Count >= MaxScheduled) return;
            list.Add(new ScheduledEvent { eventId = ev.id, npcId = npcId ?? "", dueDay = sim.Today + Math.Max(1, days) });
        }

        public const int MaxScheduled = 24;
        /// <summary>A consequence whose moment passed (its conditions never held) is dropped after this many days.</summary>
        public const int ScheduledGraceDays = 28;

        bool FireScheduled(long day)
        {
            var list = sim.state.events.scheduled;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s.dueDay > day) continue;
                bool known = sim.content.events.TryGetValue(s.eventId, out var ev);
                var npc = s.npcId != "" ? sim.GetCharacter(s.npcId) : null;
                bool personGone = s.npcId != "" && (npc == null || !npc.alive);
                if (!known || personGone || day - s.dueDay > ScheduledGraceDays) { list.RemoveAt(i--); continue; }
                if (!Conditions.Check(sim, ev.conditions)) continue;
                list.RemoveAt(i);
                Fire(ev, s.npcId, day);
                return true;
            }
            return false;
        }

        /// <summary>Start of a season: lasting marks weigh on the player (or help), and the passing ones wear off.</summary>
        public void SeasonTick(long day)
        {
            var flags = sim.state.events.flags;
            if (flags.Count == 0 || sim.Player == null || !sim.Player.alive) return;
            List<string> faded = null;
            foreach (var kv in flags)
            {
                if (!sim.content.marks.TryGetValue(kv.Key, out var m)) continue;
                if (m.fadeDays > 0 && day - kv.Value >= m.fadeDays) { (faded ?? (faded = new List<string>())).Add(kv.Key); continue; }
                if (m.seasonal.Count > 0) Effects.Apply(sim, m.seasonal, null);
            }
            if (faded != null) foreach (var id in faded) MathUtil.Drop(ref sim.state.events.flags, id);
        }

        /// <summary>Puts a given event in front of the player now (a question of an interview, a scripted moment).</summary>
        public void Ask(EventDef ev, string npcId)
        {
            if (ev == null || HasPending) return;
            Fire(ev, npcId, sim.Today);
        }

        /// <summary>How much each time an event was already lived takes from its odds of coming back.</summary>
        public const float Repetition = 0.6f;
        /// <summary>How much each time takes from the odds that the event happens at all once the day drew it.</summary>
        public const float Staleness = 0.12f;

        /// <summary>
        /// A long life draws from the same catalogue a thousand times: what already happened three times is three times
        /// less likely than what never did, so the years do not repeat themselves.
        /// </summary>
        float Novelty(string eventId) =>
            sim.state.events.seen.TryGetValue(eventId, out int times) ? 1f / (1f + Repetition * times) : 1f;

        void Fire(EventDef ev, string npcId, long day)
        {
            sim.state.events.lastFired[ev.id] = day;
            sim.state.events.seen[ev.id] = (sim.state.events.seen.TryGetValue(ev.id, out int times) ? times : 0) + 1;
            int available = 0, only = -1;
            for (int i = 0; i < ev.choices.Count; i++)
                if (Conditions.Check(sim, ev.choices[i].conditions)) { available++; only = i; }
            sim.state.events.pending = new PendingEvent { eventId = ev.id, npcId = npcId ?? "", day = day };
            // Nothing to decide: resolve on the spot and just report it.
            if (available <= 1) Resolve(Math.Max(0, only));
            else sim.state.events.lastDecisionDay = day;
        }

        string Format(string text, string npcId)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var npc = sim.GetCharacter(npcId);
            var interview = sim.state.events.interview;
            text = text.Replace("{npc}", npc != null ? npc.firstName : interview != null ? "o entrevistador" : "alguém").Replace("{player}", sim.Player.firstName);
            if (interview != null) text = text.Replace("{job}", interview.title).Replace("{place}", interview.placeName);
            if (text.Length > 0 && char.IsLower(text[0])) text = char.ToUpperInvariant(text[0]) + text.Substring(1);
            text = sim.crime.Fill(text);
            // {money:N} is rendered with the shared currency format so content never hardcodes a symbol.
            return System.Text.RegularExpressions.Regex.Replace(text, @"\{money:(\d+)\}",
                m => GameCalendar.Money(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)));
        }

        public EventView GetPending()
        {
            var pe = sim.state.events.pending;
            if (pe == null || !sim.content.events.TryGetValue(pe.eventId, out var ev)) { sim.state.events.pending = null; return null; }
            var view = new EventView { title = ev.title, text = Format(ev.text, pe.npcId) };
            foreach (var c in ev.choices)
                view.choices.Add(new EventChoiceView { label = Format(c.label, pe.npcId), enabled = Conditions.Check(sim, c.conditions) });
            return view;
        }

        /// <summary>Draws how a risky choice turns out: one of its outcomes, by weight, among those that are possible now.</summary>
        OutcomeDef Draw(ChoiceDef choice, string npcId)
        {
            if (choice.outcomes == null || choice.outcomes.Count == 0) return null;
            float total = 0;
            var weights = new float[choice.outcomes.Count];
            for (int i = 0; i < weights.Length; i++)
            {
                var o = choice.outcomes[i];
                weights[i] = Conditions.Check(sim, o.conditions) ? Math.Max(0f, o.weight * Scale(o.weightKey, o.weightInvert, npcId)) : 0f;
                total += weights[i];
            }
            if (total <= 0) return null;
            float r = sim.Rng.Value() * total;
            for (int i = 0; i < weights.Length; i++)
            {
                r -= weights[i];
                if (r <= 0 && weights[i] > 0) return choice.outcomes[i];
            }
            for (int i = weights.Length - 1; i >= 0; i--) if (weights[i] > 0) return choice.outcomes[i];
            return null;
        }

        /// <summary>Applies the chosen option and returns the narrated outcome.</summary>
        public string Resolve(int choiceIndex)
        {
            var pe = sim.state.events.pending;
            sim.state.events.pending = null;
            if (pe == null || !sim.content.events.TryGetValue(pe.eventId, out var ev)) return "";
            if (ev.choices.Count == 0)
            {
                sim.Log(LogKind.Life, ev.title + ": " + Format(ev.text, pe.npcId), true);
                return "";
            }
            var choice = ev.choices[Math.Min(Math.Max(0, choiceIndex), ev.choices.Count - 1)];
            Effects.Apply(sim, choice.effects, pe.npcId);
            sim.npcs.OnEventEffects(choice.effects, pe.npcId);
            string result = Format(choice.result, pe.npcId);
            if (choice.riskAssault)
            {
                Emergency.Treat(sim, new Emergency { source = "assalto" }, sim.Rng.Chance(.25f) ? 60 : 34, .05f);
                result += " " + sim.state.emergency.report;
            }
            var outcome = Draw(choice, pe.npcId);
            if (outcome != null)
            {
                Effects.Apply(sim, outcome.effects, pe.npcId);
                sim.npcs.OnEventEffects(outcome.effects, pe.npcId);
                string more = Format(outcome.result, pe.npcId);
                if (more != "") result = result != "" ? result + " " + more : more;
                if(ev.id=="y_intercambio_oferta" && outcome.effects!=null)
                    foreach(var effect in outcome.effects)
                        if(effect.type=="flag" && effect.key=="y_intercambio" && effect.value>0)
                            result+=" "+sim.neighborhood.AwardTrip();
            }
            if (ev.context == "youth")
            {
                string extra = sim.youth.AfterEvent(ev.id, Math.Min(Math.Max(0, choiceIndex), ev.choices.Count - 1));
                if (extra != "") result = result != "" ? result + " " + extra : extra;
            }
            if (ev.context == "match")
            {
                string whistle = sim.sports.AfterMoment();
                if (whistle != "") return result != "" ? result + " " + whistle : whistle;
                return result;
            }
            if (ev.context == "show")
            {
                string curtain = sim.music.AfterMoment();
                if (curtain != "") return result != "" ? result + " " + curtain : curtain;
                return result;
            }
            if (ev.context == "coach")
            {
                string whistle = sim.sports.AfterCoachMoment();
                if (whistle != "") return result != "" ? result + " " + whistle : whistle;
                return result;
            }
            if (ev.context == "debate")
            {
                string lights = sim.politics.AfterDebateMoment();
                if (lights != "") return result != "" ? result + " " + lights : lights;
                return result;
            }
            if (ev.context == "prison")
            {
                sim.Log(LogKind.Life, ev.title + ": " + (result != "" ? result : Format(choice.label, pe.npcId)), true);
                string next = sim.crime.AfterPrisonMoment();
                return next != "" ? (result != "" ? result + " " + next : next) : result;
            }
            if (ev.context == "interview")
            {
                string verdict = sim.career.AfterInterviewAnswer();
                if (verdict != "") return result != "" ? result + " " + verdict : verdict;
                return result;
            }
            sim.Log(ev.context == "life" || ev.context == "street" || ev.context == "followup" ? LogKind.Life : LogKind.Career, ev.title + ": " + (result != "" ? result : Format(choice.label, pe.npcId)), true);
            return result;
        }
    }
}
