using System;
using System.Collections.Generic;

namespace OpwnWorld.Sim
{
    public enum UiKind { Header, Text, Stat, Button, Row, FieldMap }

    /// <summary>
    /// Engine-agnostic view model for list-style screens (phone apps, character sheet, sub-menus).
    /// Systems describe what to show; the Unity layer has a single renderer for all of them.
    /// </summary>
    public class UiItem
    {
        public UiKind kind;
        public string title = "";
        public string detail = "";
        public string value = "";
        public float bar = -1;                 // 0..1 draws a progress bar
        public bool enabled = true;
        /// <summary>Runs when tapped. Returns the page to navigate to, or null to refresh the current page.</summary>
        public Func<UiPage> onTap;
        public InteractionOption worldAction;
        public UiItem[] parcels;
    }

    public class UiPage
    {
        public string title = "";
        public string subtitle = "";
        public List<UiItem> items = new List<UiItem>();
        /// <summary>Rebuilds this page from current state (used to refresh after an action).</summary>
        public Func<UiPage> rebuild;

        public UiPage Header(string title) { items.Add(new UiItem { kind = UiKind.Header, title = title }); return this; }
        public UiPage Text(string text) { items.Add(new UiItem { kind = UiKind.Text, title = text }); return this; }
        public UiPage Row(string title, string value, string detail = "") { items.Add(new UiItem { kind = UiKind.Row, title = title, value = value, detail = detail }); return this; }
        public UiPage Stat(string title, float value01, string value = "") { items.Add(new UiItem { kind = UiKind.Stat, title = title, bar = MathUtil.Clamp01(value01), value = value }); return this; }
        // A headless consumer can still tap directly. The game presents the same command in the world first.
        public UiPage WorldButton(Simulation sim, string id, string title, string detail, Func<ActionResult> execute, bool enabled=true)
        {
            Button(title,detail,()=>{ sim.Notify(execute().message); return null; },enabled);
            items[items.Count-1].worldAction=new InteractionOption{ id=id,label=title,execute=execute,enabled=enabled };
            return this;
        }

        public UiPage Button(string title, string detail, Func<UiPage> onTap, bool enabled = true)
        {
            items.Add(new UiItem { kind = UiKind.Button, title = title, detail = detail, onTap = onTap, enabled = enabled });
            return this;
        }
    }
}
