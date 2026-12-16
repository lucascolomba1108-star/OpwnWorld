using System;
using System.Collections;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Owns the interface: the minimal HUD, the contextual bottom sheet and the full-screen panels opened from the
    /// five shortcuts. It only reads simulation state and forwards the player's choices; it holds no game rules.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        GameController game;
        RectTransform safe;
        HudView hud;
        BottomSheet sheet;
        PageView pages;
        ActionOverlay action;
        EventDialog eventDialog;
        DialogueOverlay dialogue;
        StartScreen start;
        GameOverScreen gameOver;
        PhoneScreen phone;
        AgendaScreen agenda;
        MapScreen map;
        SkipScreen skip;
        DecorOverlay decor;
        bool pickingOption, muteToasts;
        bool characterPageOpen;

        Simulation Sim => game.Sim;

        public RectTransform Safe => safe;
        public BottomSheet Sheet => sheet;
        public PageView Pages => pages;

        /// <summary>True while anything that should pause the exploration clock and block world taps is on screen.</summary>
        public bool ModalOpen =>
            sheet.IsOpen || pages.IsOpen || eventDialog.IsOpen || dialogue.IsOpen || start.IsOpen || gameOver.IsOpen
            || phone.IsOpen || agenda.IsOpen || map.IsOpen || skip.IsOpen;

        public static GameUI Create(GameController game)
        {
            var canvas = Ui.CreateCanvas("UI", 100);
            canvas.transform.SetParent(game.transform, false);
            var ui = canvas.gameObject.AddComponent<GameUI>();
            ui.game = game;
            ui.Build(canvas);
            return ui;
        }

        void Build(Canvas canvas)
        {
            safe = Ui.SafeRoot(canvas);
            hud = HudView.Create(safe, game, this);
            sheet = BottomSheet.Create(safe);
            sheet.Hidden += () => { if (!pickingOption && game.Npcs != null && !game.Busy) game.Npcs.Engage(null); };
            phone = PhoneScreen.Create(safe, game, this);
            agenda = AgendaScreen.Create(safe, game, this);
            map = MapScreen.Create(safe, game, this);
            skip = SkipScreen.Create(safe, game, this);
            pages = PageView.Create(safe);
            pages.footerBuilder = BuildPageFooter;
            pages.Closed += () => { characterPageOpen = false; RefreshHud(); };
            dialogue = DialogueOverlay.Create(safe, game, this);
            decor = DecorOverlay.Create(safe, game.Decor);
            action = ActionOverlay.Create(safe);
            eventDialog = EventDialog.Create(safe, game, this);
            gameOver = GameOverScreen.Create(safe, game, this);
            start = StartScreen.Create(safe, game, this);
            hud.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ session

        public void ShowStart(string saveSummary)
        {
            CloseAll();
            hud.gameObject.SetActive(false);
            start.Show(saveSummary);
        }

        public void OnSessionStarted()
        {
            CloseAll();
            Game.Toast.ClearAll();
            hud.gameObject.SetActive(true);
        }

        void CloseAll()
        {
            sheet.Hide();
            if (pages.IsOpen) pages.Close();
            eventDialog.Hide();
            dialogue.Hide();
            gameOver.Hide();
            phone.Hide();
            agenda.Hide();
            map.Hide();
            skip.Hide();
            start.Hide();
            action.Hide();
        }

        /// <summary>Closes every panel so the 3D world is in front (used when a mode of the world takes over).</summary>
        public void CloseForWorld()
        {
            sheet.Hide();
            if (pages.IsOpen) pages.Close();
            phone.Hide();
            agenda.Hide();
            map.Hide();
            skip.Hide();
        }

        /// <summary>The furniture mode replaces the HUD with its own bar while it is on.</summary>
        public void ShowDecor()
        {
            hud.gameObject.SetActive(false);
            decor.Show();
        }

        public void HideDecor()
        {
            decor.Hide();
            if (Sim != null && !Sim.state.meta.gameOver && !start.IsOpen) { hud.gameObject.SetActive(true); RefreshHud(); }
        }

        public void RefreshDecor() { if (decor.IsOpen) decor.Refresh(); }

        public void Stick(bool show, Vector2 point, Vector2 axis) => hud.Stick(show, point, axis);

        public void RefreshHud()
        {
            if (Sim != null && hud.gameObject.activeSelf) hud.Refresh();
        }

        public void Toast(string text)
        {
            if (muteToasts || string.IsNullOrEmpty(text)) return;
            Game.Toast.Show(text, Mathf.Clamp(1.8f + text.Length * 0.035f, 2.2f, 5f));
        }

        /// <summary>Runs code whose log lines are already shown some other way (dialog, summary screen).</summary>
        public void Quietly(Action body)
        {
            bool old = muteToasts;
            muteToasts = true;
            try { body(); } finally { muteToasts = old; }
        }

        // ------------------------------------------------------------------ contextual interaction

        public void ShowInteraction(InteractionTarget target, List<InteractionOption> options)
        {
            ShowOptions(Sim.interactions.Title(target), Sim.interactions.Subtitle(target), options, null);
        }

        void ShowOptions(string title, string subtitle, List<InteractionOption> options, Action back)
        {
            var rows = new List<SheetRow>();
            foreach (var o in options)
            {
                var option = o;
                rows.Add(new SheetRow(o.label, o.detail, () => Pick(option, title, subtitle, options, back), o.enabled));
            }
            if (rows.Count == 0) rows.Add(new SheetRow("Nada para fazer aqui agora", "", null, false));
            sheet.Show(title, subtitle, rows, back);
        }

        void Pick(InteractionOption option, string title, string subtitle, List<InteractionOption> siblings, Action back)
        {
            if (option.children != null)
            {
                var kids = option.children() ?? new List<InteractionOption>();
                ShowOptions(option.label, title, kids, () => ShowOptions(title, subtitle, siblings, back));
                return;
            }
            if (option.execute == null) return;
            pickingOption = true;
            sheet.Hide();
            pickingOption = false;
            if (option.instant)
            {
                var done = option.execute();
                if (done != null && !string.IsNullOrEmpty(done.message)) Toast(done.message);
                return;
            }
            // A conversation opens its own overlay; when it cannot (nothing to say, far away) the option runs as a quick action.
            if (option.dialogueNpcId != "" && dialogue.Open(option.dialogueNpcId)) return;
            game.RunAction(option);
        }

        public void HideInteraction() => sheet.Hide();

        // ------------------------------------------------------------------ actions

        public void ShowActionProgress(string verb, long clock) => action.Show(verb, clock);
        public IEnumerator PlayClockJump(long before, long after, ActionResult result) => action.Play(before, after, result);
        public void HideActionProgress() => action.Hide();

        // ------------------------------------------------------------------ events and endings

        public void ShowEventIfPending()
        {
            if (Sim == null || eventDialog.IsOpen || dialogue.IsOpen || start.IsOpen || skip.IsOpen || !Sim.events.HasPending) return;
            var view = Sim.events.GetPending();
            if (view == null) return;
            sheet.Hide();
            eventDialog.Show(view);
        }

        public void ShowGameOver()
        {
            if (gameOver.IsOpen) return;
            CloseAll();
            hud.gameObject.SetActive(false);
            gameOver.Show();
        }

        // ------------------------------------------------------------------ the five shortcuts

        public void OpenCharacter()
        {
            if (Sim == null || game.Busy) return;
            sheet.Hide();
            var page = CharacterPages.Build(Sim);
            if (page.rebuild == null) page.rebuild = () => CharacterPages.Build(Sim);
            characterPageOpen = true;
            pages.Open(page);
        }

        public void OpenPhone() { if (Sim != null && !game.Busy) { sheet.Hide(); phone.Show(); } }
        public void OpenMap() { if (Sim != null && !game.Busy) { sheet.Hide(); map.Show(); } }
        public void OpenAgenda() { if (Sim != null && !game.Busy) { sheet.Hide(); agenda.Show(); } }
        public void OpenSkip() { if (Sim != null && !game.Busy) { sheet.Hide(); skip.Show(); } }

        /// <summary>Opens a data page (phone app, sub-menu) on top of whatever is showing.</summary>
        public void OpenPage(UiPage page)
        {
            if (page == null) return;
            characterPageOpen = false;
            pages.Open(page);
        }

        void BuildPageFooter(RectTransform footer)
        {
            if (!characterPageOpen || pages.Depth != 1) return;
            var row = Ui.HStack(footer, Theme.Gap);
            Ui.Button(row, "Salvar jogo", () => { game.Save(); Toast("Jogo salvo."); }, true, 96f);
            Ui.Button(row, "Menu inicial", () =>
            {
                game.Save();
                ShowStart(SaveSerializer.ReadSummary(game.Storage));
            }, false, 96f);
        }
    }

    /// <summary>Shared chrome for the full-screen panels: opaque background, title, close button and a body area.</summary>
    public class ScreenFrame
    {
        public RectTransform root, body;
        public Text title, subtitle;

        public static ScreenFrame Create(Transform parent, string name, string titleText, Action onClose)
        {
            var f = new ScreenFrame();
            f.root = Ui.Host(name, parent, out var safe, out float bleed);
            var bg = Ui.Panel(safe, Theme.Panel, 0, "Background");
            Ui.Stretch(bg.rectTransform, -bleed, -bleed, -bleed, -bleed);

            var header = Ui.AnchorTop(Ui.Rect("Header", safe), Theme.HeaderHeight);
            var texts = Ui.VStack(header, 2f, 0, 0, TextAnchor.MiddleLeft);
            Ui.Stretch(texts, Theme.Pad, 0f, 14f + Theme.IconButtonSize + 8f, 0f);
            f.title = Ui.Label(texts, titleText, Theme.FontTitle, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(f.title, -1f, 58f);
            f.subtitle = Ui.Label(texts, "", Theme.FontSmall, Theme.InkSoft);
            Ui.Size(f.subtitle, -1f, 36f);
            f.subtitle.gameObject.SetActive(false);
            if (onClose != null)
            {
                var close = Ui.IconButton(header, IconId.Close, onClose, Theme.IconButtonSize, Theme.InkSoft);
                Ui.Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f),
                         new Vector2(Theme.IconButtonSize, Theme.IconButtonSize));
            }
            var line = Ui.Line(header);
            var le = line.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            Ui.AnchorBottom(line.rectTransform, 2f);

            f.body = Ui.Stretch(Ui.Rect("Body", safe), 0f, 0f, 0f, Theme.HeaderHeight);
            f.root.gameObject.SetActive(false);
            return f;
        }

        public bool IsOpen => root.gameObject.activeSelf;

        public void SetSubtitle(string text)
        {
            subtitle.text = text ?? "";
            subtitle.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        public void Show()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
        }

        public void Hide() => root.gameObject.SetActive(false);
    }
}
