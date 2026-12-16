using System;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// A conversation with an NPC: who is speaking, what was just said and the answers the player may give.
    /// It only draws the <see cref="DialogueView"/> of the simulation and forwards the chosen reply; every rule
    /// (what can be said, what it costs, what changes) lives in <see cref="DialogueSystem"/>.
    /// The card sits at the bottom so the person stays visible in the world, and disappears when the talk ends.
    /// </summary>
    public class DialogueOverlay : MonoBehaviour
    {
        GameController game;
        GameUI ui;
        RectTransform root, content;

        public bool IsOpen => root.gameObject.activeSelf;

        public static DialogueOverlay Create(RectTransform safe, GameController game, GameUI ui)
        {
            var root = Ui.Stretch(Ui.Rect("DialogueOverlay", safe));
            var view = root.gameObject.AddComponent<DialogueOverlay>();
            view.game = game;
            view.ui = ui;
            view.root = root;
            var dim = Ui.Backdrop(root, null, Theme.WithAlpha(Theme.Dim, 0.28f));
            Ui.Stretch((RectTransform)dim.transform, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed, -Ui.Bleed);

            var card = Ui.Panel(root, Theme.Panel, Theme.RadiusLarge, "Card");
            var rt = card.rectTransform;
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(32f, 40f);
            rt.offsetMax = new Vector2(-32f, 40f);
            var group = card.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(Theme.Pad, Theme.Pad, Theme.Pad, Theme.Pad);
            group.spacing = Theme.Gap;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            view.content = rt;
            root.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Starts a conversation with the NPC. Returns false when there is nothing to open (the caller falls back to the quick action).</summary>
        public bool Open(string npcId)
        {
            var sim = game.Sim;
            if (sim == null || game.Busy) return false;
            var npc = sim.GetCharacter(npcId);
            if (npc == null) return false;
            DialogueView view = null;
            try { ui.Quietly(() => view = sim.dialogue.Start(npc)); }
            catch (Exception e) { Debug.LogException(e); return false; }
            if (view == null) return false;

            game.Player.Stop();
            game.Npcs.Engage(npcId);
            game.Rig.ActionFocus = game.Player.Model.transform;
            game.Rig.Partner = game.Npcs.AvatarOf(npcId);
            MenuMotion.Show(root);
            root.SetAsLastSibling();
            Render(view);
            return true;
        }

        void Render(DialogueView view)
        {
            Ui.Clear(content);
            Ui.Label(content, view.speaker, Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            if (view.subtitle != "") Ui.Label(content, view.subtitle, Theme.FontSmall, Theme.InkSoft);
            Ui.Line(content);

            if (view.playerSaid != "") Ui.Label(content, "Você: " + view.playerSaid, Theme.FontSmall, Theme.InkMuted);
            foreach (var line in view.lines) Ui.Label(content, line, Theme.FontBody, Theme.Ink);
            foreach (var notice in view.notices) Ui.Label(content, notice, Theme.FontSmall, Theme.Accent);

            if (view.ended)
            {
                if (view.summary != "") Ui.Label(content, view.summary, Theme.FontSmall, Theme.InkSoft);
                if (view.deltas.Count > 0) Ui.Label(content, string.Join("  ·  ", view.deltas.ToArray()), Theme.FontSmall, Theme.Accent);
                Ui.Spacer(content, 0f, 8f);
                Ui.Button(content, "Continuar", Close, true, 108f);
                return;
            }

            Ui.Spacer(content, 0f, 4f);
            for (int i = 0; i < view.replies.Count; i++)
            {
                int index = i;
                var reply = view.replies[i];
                Ui.ListButton(content, reply.text, reply.detail, reply.enabled, () => Choose(index), IconId.Chat);
            }
            Ui.Button(content, "Encerrar conversa", Leave, false, 88f);
        }

        void Choose(int index) => Step(sim => sim.dialogue.Choose(index));

        void Leave() => Step(sim => sim.dialogue.Leave());

        void Step(Func<Simulation, DialogueView> step)
        {
            var sim = game.Sim;
            if (sim == null) { Close(); return; }
            DialogueView view = null;
            try { ui.Quietly(() => view = step(sim)); }
            catch (Exception e) { Debug.LogException(e); }
            if (view == null) { Close(); return; }
            ui.RefreshHud();   // the talk took a few minutes of the day
            Render(view);
        }

        void Close()
        {
            Hide();
            game.AfterTimeChanged(true);
        }

        /// <summary>Takes the overlay off the screen; a conversation still waiting for an answer is ended politely.</summary>
        public void Hide()
        {
            if (IsOpen)
            {
                game.Rig.ActionFocus = null;
                game.Rig.Partner = null;
                game.Npcs.Engage(null);
            }
            var sim = game.Sim;
            if (sim != null && sim.dialogue.Active)
            {
                try { ui.Quietly(() => sim.dialogue.Leave()); }
                catch (Exception e) { Debug.LogException(e); }
            }
            root.gameObject.SetActive(false);
        }
    }
}
