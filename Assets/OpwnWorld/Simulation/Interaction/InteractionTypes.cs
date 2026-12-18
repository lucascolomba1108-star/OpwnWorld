using System;
using System.Collections.Generic;
using System.Globalization;

namespace OpwnWorld.Sim
{
    public class ActionResult
    {
        public bool success;
        public string message = "";
        public List<string> deltas = new List<string>();

        public static ActionResult Ok(string message = "") => new ActionResult { success = true, message = message };
        public static ActionResult Fail(string message) => new ActionResult { success = false, message = message };
    }

    public enum TargetKind { Place, Npc, Object }

    /// <summary>What the player tapped: an establishment, a person or an object inside a place.</summary>
    public class InteractionTarget
    {
        public TargetKind kind;
        public string placeId = "";
        public string npcId = "";
        public string objectType = "";
        public string objectOwner = "";
        /// <summary>Map cell of the tapped object (-1 when unknown): tells apart two objects of the same type.</summary>
        public int objectX = -1, objectZ = -1;

        public static InteractionTarget Place(string placeId) => new InteractionTarget { kind = TargetKind.Place, placeId = placeId };
        public static InteractionTarget Npc(string npcId, string placeId = "") => new InteractionTarget { kind = TargetKind.Npc, npcId = npcId, placeId = placeId };
        public static InteractionTarget Object(string placeId, string objectType, string owner = "", int cellX = -1, int cellZ = -1) =>
            new InteractionTarget { kind = TargetKind.Object, placeId = placeId, objectType = objectType, objectOwner = owner, objectX = cellX, objectZ = cellZ };
    }

    /// <summary>One entry of the contextual panel. Either executes an action or opens a nested list.</summary>
    public class InteractionOption
    {
        public string id = "";
        public string label = "";
        public string detail = "";
        public bool enabled = true;
        public string section = "";
        public string progressVerb = "";       // text shown while the action plays, e.g. "Trabalhando"
        public Func<ActionResult> execute;
        public Func<List<InteractionOption>> children;
        /// <summary>Set on "talk" options: the interface opens a conversation with this NPC instead of running <see cref="execute"/>.</summary>
        public string dialogueNpcId = "";
        /// <summary>Runs at once, without the "doing it" moment and without time passing (opening a mode, not an activity).</summary>
        public bool instant;
        /// <summary>Opens a screen of its own (a computer, a counter with a catalogue) instead of running an action.</summary>
        public Func<UiPage> page;

        // UI discovery only. Keep disabled entries in the simulation for diagnostics
        // and for rechecking an action when a planned sequence runs.
        internal bool knownNonempty;
        public bool Available => HasAction(0);

        bool HasAction(int depth)
        {
            if(!enabled || depth>12) return false;
            if(children==null) return execute!=null || page!=null;
            // Social lists are populated from awake residents, each with a talk action.
            // Expanding them for a visibility check would create relationships on sight.
            if(knownNonempty) return true;
            var nested=children();
            if(nested!=null)
                foreach(var item in nested)
                    if(item!=null && item.HasAction(depth+1)) return true;
            return false;
        }

        public static InteractionOption Disabled(string label, string reason) => new InteractionOption { label = label, detail = reason, enabled = false };
    }

    /// <summary>Systems plug their interactions here; places and objects never hard-code what they offer.</summary>
    public interface IInteractionProvider
    {
        void Collect(InteractionTarget target, List<InteractionOption> into);
    }

    /// <summary>Before/after snapshot of the player used to report what an action changed.</summary>
    public class Snapshot
    {
        readonly Dictionary<string, float> values = new Dictionary<string, float>();
        double money;

        public static Snapshot Take(Simulation sim)
        {
            var s = new Snapshot();
            var p = sim.Player;
            foreach (var k in Needs.Keys) s.values["n:" + k] = p.needs.Get(k);
            foreach (var k in Attributes.Keys) s.values["a:" + k] = p.attr.Get(k);
            foreach (var kv in p.skills) s.values["s:" + kv.Key] = kv.Value;
            s.money = sim.PlayerMoney;
            return s;
        }

        public List<string> Diff(Simulation sim, int max = 6)
        {
            var list = new List<KeyValuePair<float, string>>();
            var p = sim.Player;
            double dm = sim.PlayerMoney - money;
            var result = new List<string>();
            if (Math.Abs(dm) >= 0.01) result.Add((dm > 0 ? "+" : "−") + GameCalendar.Money(Math.Abs(dm)));
            foreach (var k in Needs.Keys)
            {
                float d = p.needs.Get(k) - values["n:" + k];
                if (Math.Abs(d) >= 1f) list.Add(new KeyValuePair<float, string>(Math.Abs(d) * 0.5f, Fmt(d, "0") + " " + Needs.Label(k)));
            }
            foreach (var k in Attributes.Keys)
            {
                float d = p.attr.Get(k) - values["a:" + k];
                if (Math.Abs(d) >= 0.05f) list.Add(new KeyValuePair<float, string>(Math.Abs(d) * 20f, Fmt(d, "0.0") + " " + Attributes.Label(k)));
            }
            foreach (var kv in p.skills)
            {
                float d = kv.Value - (values.TryGetValue("s:" + kv.Key, out var b) ? b : 0);
                if (Math.Abs(d) >= 0.05f) list.Add(new KeyValuePair<float, string>(Math.Abs(d) * 20f, Fmt(d, "0.0") + " " + sim.content.SkillName(kv.Key)));
            }
            list.Sort((x, y) => y.Key.CompareTo(x.Key));
            foreach (var kv in list) { if (result.Count >= max) break; result.Add(kv.Value); }
            return result;
        }

        static string Fmt(float d, string format) =>
            (d > 0 ? "+" : "−") + Math.Abs(d).ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
    }
}
