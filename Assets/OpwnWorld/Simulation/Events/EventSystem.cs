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
        /// short year (content), and the daily draw is tuned so that, on average, something happens every two days or so.
        /// </summary>
        public const float DailyChance = 0.75f;

        public bool HasPending => sim.state.events.pending != null;

        /// <summary>True when a decision event already came up today: there is never more than one per day.</summary>
        public bool DecidedToday(long day) => sim.state.events.lastDecisionDay == day;

        public void DailyRoll(long day)
        {
            if (HasPending || sim.state.meta.gameOver || DecidedToday(day)) return;
            if (!sim.Rng.Chance(DailyChance)) return;
            var ev = Pick("life", day, out string npcId);
            if (ev != null) Fire(ev, npcId, day);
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
                if (sim.state.events.lastFired.TryGetValue(ev.id, out long last) && day - last < ev.cooldownDays) continue;
                if (!Conditions.Check(sim, ev.conditions)) continue;
                string npc = null;
                if (ev.npcRole != "")
                {
                    npc = sim.relationships.PickByRole(ev.npcRole);
                    if (npc == null) continue;
                }
                float w = ev.weight;
                if (ev.weightKey != "")
                {
                    float v = ev.weightKey.StartsWith("need.") ? sim.Player.needs.Get(ev.weightKey.Substring(5))
                            : ev.weightKey.StartsWith("attr.") ? sim.Player.attr.Get(ev.weightKey.Substring(5)) : 50;
                    w *= (ev.weightInvert ? 100 - v : v) / 50f;
                }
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

        void Fire(EventDef ev, string npcId, long day)
        {
            sim.state.events.lastFired[ev.id] = day;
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
            text = text.Replace("{npc}", npc != null ? npc.firstName : "alguém").Replace("{player}", sim.Player.firstName);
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
            sim.npcs.OnEventChoice(choice, pe.npcId);
            string result = Format(choice.result, pe.npcId);
            sim.Log(ev.context == "life" || ev.context == "street" ? LogKind.Life : LogKind.Career, ev.title + ": " + (result != "" ? result : Format(choice.label, pe.npcId)), true);
            return result;
        }
    }
}
