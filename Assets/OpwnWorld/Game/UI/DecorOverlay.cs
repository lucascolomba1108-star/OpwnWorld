using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The interface of the furniture mode: one card at the top saying what is in hand and whether the spot is good,
    /// and one bar at the bottom with the four things that can be done. It takes the place of the HUD while the mode
    /// is on, so the room stays in view.
    /// </summary>
    public class DecorOverlay : MonoBehaviour
    {
        const float Margin = 24f, TopHeight = 150f, BottomHeight = 132f;

        DecorController decor;
        RectTransform root;
        Text title, hint;
        Button rotate, store, confirm, back;
        Text confirmLabel, backLabel;

        public static DecorOverlay Create(RectTransform safe, DecorController decor)
        {
            var root = Ui.Stretch(Ui.Rect("Decor", safe));
            var view = root.gameObject.AddComponent<DecorOverlay>();
            view.root = root;
            view.decor = decor;
            view.Build();
            root.gameObject.SetActive(false);
            return view;
        }

        void Build()
        {
            var top = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.95f), Theme.RadiusLarge, "DecorTop");
            Ui.AnchorTop(top.rectTransform, TopHeight, Margin, Margin, 12f);
            var texts = Ui.VStack(top.transform, 4f, Theme.Pad, Theme.PadSmall, TextAnchor.MiddleLeft);
            Ui.Stretch(texts);
            title = Ui.Label(texts, "", Theme.FontBody, Theme.Ink, TextAnchor.MiddleLeft, true);
            Ui.Size(title, -1f, 46f);
            hint = Ui.Label(texts, "", Theme.FontSmall, Theme.InkSoft);
            Ui.Size(hint, -1f, 40f);

            var bottom = Ui.Panel(root, Theme.WithAlpha(Theme.Panel, 0.96f), Theme.RadiusLarge, "DecorBar");
            Ui.AnchorBottom(bottom.rectTransform, BottomHeight, Margin, Margin, 12f);
            var bar = Ui.HStack(bottom.transform, 12f, 16, 16);
            Ui.Stretch(bar);
            rotate = Ui.Button(bar, "Girar", () => decor.Rotate(), false, 100f);
            store = Ui.Button(bar, "Guardar", () => decor.StoreHeld(), false, 100f);
            confirm = Ui.Button(bar, "Colocar", () => decor.Confirm(), true, 100f);
            back = Ui.Button(bar, "Sair", () => decor.Back(), false, 100f);
            confirmLabel = confirm.GetComponentInChildren<Text>();
            backLabel = back.GetComponentInChildren<Text>();
            foreach (var b in new[] { rotate, store, confirm, back })
            {
                var label = b.GetComponentInChildren<Text>();
                if (label != null) { label.fontSize = Theme.FontSmall; label.horizontalOverflow = HorizontalWrapMode.Overflow; }
            }
        }

        public bool IsOpen => root.gameObject.activeSelf;

        public void Show()
        {
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Refresh();
        }

        public void Hide() => root.gameObject.SetActive(false);

        static void Enable(Button button, bool on)
        {
            if (button == null) return;
            button.interactable = on;
            var group = button.GetComponent<CanvasGroup>();
            if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
            group.alpha = on ? 1f : 0.4f;
        }

        public void Refresh()
        {
            var held = decor.Held;
            if (held == null)
            {
                title.text = "Arrumar a casa";
                hint.text = "Toque em um móvel para pegá-lo. Os guardados ficam no app Casa e móveis.";
                hint.color = Theme.InkSoft;
                Enable(rotate, false);
                Enable(store, false);
                Enable(confirm, false);
                confirmLabel.text = "Colocar";
                backLabel.text = "Sair";
                return;
            }
            title.text = held.name + "  ·  " + held.w + " × " + held.d + " m";
            bool unchanged = decor.Unchanged;
            if (decor.Valid)
            {
                hint.text = unchanged ? "Toque no chão para escolher outro lugar." : "Cabe aqui. Toque em Colocar para confirmar.";
                hint.color = unchanged ? Theme.InkSoft : Theme.Good;
            }
            else
            {
                hint.text = decor.Reason;
                hint.color = Theme.Danger;
            }
            Enable(rotate, held.w != held.d);
            Enable(store, decor.CanStoreHeld(out _));
            Enable(confirm, decor.Valid && !unchanged);
            confirmLabel.text = "Colocar";
            backLabel.text = "Soltar";
        }
    }
}
