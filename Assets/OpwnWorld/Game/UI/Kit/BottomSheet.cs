using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>One option of a <see cref="BottomSheet"/>.</summary>
    public class SheetRow
    {
        public string label = "";
        public string detail = "";
        public bool enabled = true;
        public Action onClick;
        public IconId? icon;

        public SheetRow() { }

        public SheetRow(string label, string detail, Action onClick, bool enabled = true, IconId? icon = null)
        {
            this.label = label;
            this.detail = detail;
            this.onClick = onClick;
            this.enabled = enabled;
            this.icon = icon;
        }
    }

    /// <summary>
    /// Contextual menu that slides up from the bottom when the player taps something in the world
    /// (a bed, a counter, a person). Never taller than 60% of the screen so the scene stays visible;
    /// tapping outside closes it. Rows do not close the sheet by themselves: an action either calls
    /// <see cref="Show"/> again (sub-menu) or <see cref="Hide"/>.
    /// </summary>
    public class BottomSheet : MonoBehaviour
    {
        const float SlideSeconds = 0.22f, MaxHeightShare = 0.6f, HandleSpace = 34f;

        /// <summary>Raised once each time the sheet is dismissed (tap outside or <see cref="Hide"/>).</summary>
        public event Action Hidden;

        RectTransform safe, sheet, header, titleBox, content, scrollView;
        CanvasGroup group;
        Image dim;
        Text title, subtitle;
        Button backButton;
        Action onBack;
        float bleed, shown, height;
        bool open;
        int resizeFrames;

        public bool IsOpen => open;

        public static BottomSheet Create(Transform parent)
        {
            var root = Ui.Host("BottomSheet", parent, out var safe, out float bleed);
            var view = root.gameObject.AddComponent<BottomSheet>();
            view.Build(root, safe, bleed);
            root.gameObject.SetActive(false);
            return view;
        }

        /// <summary>Opens the sheet, or swaps its content in place when it is already open.</summary>
        public void Show(string title, string subtitle, List<SheetRow> rows, Action onBack = null)
        {
            bool wasOpen = open && gameObject.activeSelf;
            open = true;
            this.onBack = onBack;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            group.blocksRaycasts = true;
            if (!wasOpen && shown <= 0f) Slide(0f);

            this.title.text = title ?? "";
            bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
            this.subtitle.text = hasSubtitle ? subtitle : "";
            this.subtitle.gameObject.SetActive(hasSubtitle);
            backButton.gameObject.SetActive(onBack != null);
            float headerHeight = hasSubtitle ? 150f : 112f;
            Ui.AnchorTop(header, headerHeight, 0f, 0f, HandleSpace);
            Ui.Stretch(titleBox, onBack != null ? 14f + Theme.IconButtonSize + 6f : Theme.Pad, 0f, Theme.Pad, 0f);
            Ui.Stretch(scrollView, 0f, 0f, 0f, HandleSpace + headerHeight);

            Ui.Clear(content);
            if (rows != null)
                foreach (var row in rows)
                {
                    if (row == null) continue;
                    var captured = row;
                    Ui.ListButton(content, row.label, row.detail, row.enabled && row.onClick != null,
                                  () => captured.onClick?.Invoke(), row.icon);
                }
            content.anchoredPosition = Vector2.zero;

            if (wasOpen) MenuMotion.Show(scrollView, 76);
            Resize();
            resizeFrames = 3;       // the canvas may not have its final size on the frame it was created
        }

        public void Hide()
        {
            if (!open) return;
            open = false;
            onBack = null;
            group.blocksRaycasts = false;
            if (!gameObject.activeInHierarchy)
            {
                shown = 0f;
                gameObject.SetActive(false);
            }
            Hidden?.Invoke();
        }

        // ------------------------------------------------------------------ construction

        void Build(RectTransform root, RectTransform safeRect, float bleedAmount)
        {
            safe = safeRect;
            bleed = bleedAmount;
            group = root.gameObject.AddComponent<CanvasGroup>();

            var backdrop = Ui.Backdrop(safe, Hide);
            dim = (Image)backdrop.targetGraphic;
            Ui.Stretch(dim.rectTransform, -bleed, -bleed, -bleed, -bleed);

            sheet = Ui.AnchorBottom(Ui.Rect("Sheet", safe), 600f);
            Ui.Shadow(sheet, Theme.RadiusLarge, 40);
            // The surface runs past the bottom edge so only the top corners look rounded and the home-bar area is covered.
            var surface = Ui.Panel(sheet, Theme.Panel, Theme.RadiusLarge, "Surface");
            Ui.Stretch(surface.rectTransform, 0f, bleed > 0f ? -bleed : 0f, 0f, 0f);

            var handle = Ui.Panel(sheet, Theme.Line, 4, "Handle");
            handle.raycastTarget = false;
            Ui.Place(handle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -14f), new Vector2(96f, 8f));

            header = Ui.Rect("Header", sheet);
            backButton = Ui.IconButton(header, IconId.Back, () => onBack?.Invoke());
            Ui.Place((RectTransform)backButton.transform, new Vector2(0f, 0.5f), new Vector2(14f, 0f),
                     new Vector2(Theme.IconButtonSize, Theme.IconButtonSize));
            titleBox = Ui.VStack(header, 2f, 0, 0, TextAnchor.MiddleLeft);
            titleBox.name = "Title";
            title = Ui.Label(titleBox, "", Theme.FontHeading, Theme.Ink, TextAnchor.MiddleLeft, true);
            title.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(title, -1f, 50f);
            subtitle = Ui.Label(titleBox, "", Theme.FontSmall, Theme.InkSoft);
            subtitle.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(subtitle, -1f, 36f);

            content = Ui.ScrollList(sheet, out var scroll, Theme.Gap, Theme.Pad, Theme.PadSmall);
            scrollView = (RectTransform)scroll.transform;
            content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(Theme.Pad, Theme.Pad, 8, Theme.Pad);
        }

        // ------------------------------------------------------------------ animation and sizing

        void Update()
        {
            if (resizeFrames > 0)
            {
                resizeFrames--;
                Resize();
            }

            float target = open ? 1f : 0f;
            if (!Mathf.Approximately(shown, target))
                Slide(Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / SlideSeconds));
            else if (!open)
                gameObject.SetActive(false);
        }

        void Slide(float value)
        {
            shown = Mathf.Clamp01(value);
            float inv = 1f - shown;
            float eased = 1f - inv * inv * inv;
            sheet.anchoredPosition = new Vector2(0f, -(1f - eased) * (height + 80f));
            var c = Theme.Dim;
            c.a *= eased;
            dim.color = c;
        }

        void Resize()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(content);
            float hostHeight = safe.rect.height;
            if (hostHeight < 10f) hostHeight = Theme.RefHeight;
            float chrome = HandleSpace + header.rect.height;
            float wanted = chrome + LayoutUtility.GetPreferredHeight(content);
            height = Mathf.Clamp(wanted, chrome + 80f, hostHeight * MaxHeightShare);
            sheet.sizeDelta = new Vector2(sheet.sizeDelta.x, height);
            Slide(shown);
        }
    }
}
