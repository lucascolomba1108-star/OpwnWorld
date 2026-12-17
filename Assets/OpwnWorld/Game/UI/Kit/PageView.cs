using System;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// The single renderer for every list-style screen described by the simulation as a <see cref="UiPage"/>:
    /// phone apps, character sheet, sub-menus. Keeps a navigation stack; a tapped button either pushes the page
    /// it returns or, when it returns null, refreshes the current one.
    /// </summary>
    public class PageView : MonoBehaviour
    {
        /// <summary>Raised once whenever the view closes (close button, backing out of the root page, or <see cref="Close"/>).</summary>
        public event Action Closed;
        public Action<InteractionOption> runWorld;

        /// <summary>Optional hook run after every render with the (already cleared) footer, to add extra buttons.</summary>
        public Action<RectTransform> footerBuilder;

        readonly List<UiPage> stack = new List<UiPage>();
        readonly List<float> scrollMemory = new List<float>();

        RectTransform body, content, footer, titleBox;
        ScrollRect scroll;
        Text title, subtitle;
        Button backButton;

        /// <summary>Stack pinned under the list. Filled by <see cref="footerBuilder"/> or directly; hidden while empty.</summary>
        public RectTransform Footer => footer;
        public bool IsOpen => stack.Count > 0;
        public int Depth => stack.Count;
        public UiPage Current => stack.Count > 0 ? stack[stack.Count - 1] : null;

        public static PageView Create(Transform parent)
        {
            var root = Ui.Host("PageView", parent, out var safe, out float bleed);
            var view = root.gameObject.AddComponent<PageView>();
            view.Build(root, safe, bleed);
            root.gameObject.SetActive(false);
            return view;
        }

        // ------------------------------------------------------------------ navigation

        /// <summary>Shows the view with <paramref name="root"/> as the first page, replacing whatever was open.</summary>
        public void Open(UiPage root) => Open(root,0,null);

        Action<float> rememberRoot;

        void RememberRoot()
        {
            if(stack.Count>0)
                rememberRoot?.Invoke(scrollMemory.Count==0?ScrollOffset:scrollMemory[0]);
            rememberRoot=null;
        }

        public void Open(UiPage root,float offset,Action<float> remember)
        {
            if (root == null) return;
            RememberRoot();
            rememberRoot=remember;
            stack.Clear();
            scrollMemory.Clear();
            stack.Add(root);
            MenuMotion.Show((RectTransform)transform);
            transform.SetAsLastSibling();
            Render(offset);
        }

        /// <summary>Navigates to a sub-page; <see cref="Back"/> returns to the current one.</summary>
        public void Push(UiPage page)
        {
            if (page == null) return;
            if (stack.Count == 0) { Open(page); return; }
            scrollMemory.Add(ScrollOffset);
            stack.Add(page);
            MenuMotion.Show((RectTransform)transform, 112);
            Render(0f);
        }

        /// <summary>Goes up one page (rebuilding it, since state may have changed), or closes at the root.</summary>
        public void Back()
        {
            if (stack.Count <= 1) { Close(); return; }
            stack.RemoveAt(stack.Count - 1);
            float offset = scrollMemory.Count > 0 ? scrollMemory[scrollMemory.Count - 1] : 0f;
            if (scrollMemory.Count > 0) scrollMemory.RemoveAt(scrollMemory.Count - 1);
            Rebuild();
            Render(offset);
            MenuMotion.Show((RectTransform)transform, -90);
        }

        public void Close()
        {
            bool wasOpen = stack.Count > 0;
            RememberRoot();
            stack.Clear();
            scrollMemory.Clear();
            MenuMotion.Hide((RectTransform)transform);
            if (wasOpen) Closed?.Invoke();
        }

        /// <summary>Rebuilds the current page from live state and redraws it, keeping the scroll position.</summary>
        public void Refresh()
        {
            if (stack.Count == 0) return;
            float offset = ScrollOffset;
            Rebuild();
            Render(offset);
        }

        void Rebuild()
        {
            int top = stack.Count - 1;
            var fresh = stack[top].rebuild?.Invoke();
            if (fresh != null) stack[top] = fresh;
        }

        void Tap(UiItem item)
        {
            if (item.onTap == null || !item.enabled) return;
            if(item.worldAction!=null && runWorld!=null)
            {
                runWorld(item.worldAction);
                return;
            }
            int depth = stack.Count;
            var page = Current;
            var next = item.onTap();
            // The action may have closed or re-opened the view itself; only continue if we are still where we were.
            if (stack.Count != depth || Current != page) return;
            if (next != null) Push(next);
            else Refresh();
        }

        // ------------------------------------------------------------------ construction

        void Build(RectTransform root, RectTransform safe, float bleed)
        {
            var bg = Ui.Panel(safe, Theme.Panel, 0, "Background");       // also blocks touches to the world behind
            Ui.Stretch(bg.rectTransform, -bleed, -bleed, -bleed, -bleed);

            var header = Ui.AnchorTop(Ui.Rect("Header", safe), Theme.HeaderHeight);
            backButton = Ui.IconButton(header, IconId.Back, Back);
            Ui.Place((RectTransform)backButton.transform, new Vector2(0f, 0.5f), new Vector2(14f, 0f),
                     new Vector2(Theme.IconButtonSize, Theme.IconButtonSize));
            var close = Ui.IconButton(header, IconId.Close, Close, Theme.IconButtonSize, Theme.InkSoft);
            Ui.Place((RectTransform)close.transform, new Vector2(1f, 0.5f), new Vector2(-14f, 0f),
                     new Vector2(Theme.IconButtonSize, Theme.IconButtonSize));

            titleBox = Ui.VStack(header, 2f, 0, 0, TextAnchor.MiddleLeft);
            titleBox.name = "Title";
            title = Ui.Label(titleBox, "", Theme.FontTitle, Theme.Ink, TextAnchor.MiddleLeft, true);
            title.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(title, -1f, 58f);
            subtitle = Ui.Label(titleBox, "", Theme.FontSmall, Theme.InkSoft);
            subtitle.verticalOverflow = VerticalWrapMode.Truncate;
            Ui.Size(subtitle, -1f, 36f);

            var line = Ui.Line(header);
            line.GetComponent<LayoutElement>().ignoreLayout = true;
            Ui.AnchorBottom(line.rectTransform, 2f);

            body = Ui.VStack(safe, 0f);
            body.name = "Body";
            Ui.Stretch(body, 0f, 0f, 0f, Theme.HeaderHeight);
            content = Ui.ScrollList(body, out scroll, Theme.Gap, Theme.Pad, Theme.Pad);
            footer = Ui.VStack(body, Theme.Gap, Theme.Pad, Theme.PadSmall);
            footer.name = "Footer";
            footer.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            // The footer can also be filled from outside at any time; show it only while it has something in it.
            bool wanted = Ui.ActiveChildCount(footer) > 0;
            if (footer.gameObject.activeSelf != wanted) footer.gameObject.SetActive(wanted);
        }

        float ScrollOffset => content != null ? content.anchoredPosition.y : 0f;

        // ------------------------------------------------------------------ rendering

        void Render(float scrollOffset)
        {
            var page = Current;
            if (page == null) return;

            bool canGoBack = stack.Count > 1;
            backButton.gameObject.SetActive(canGoBack);
            Ui.Stretch(titleBox, canGoBack ? 14f + Theme.IconButtonSize + 6f : Theme.Pad, 0f, 14f + Theme.IconButtonSize + 6f, 0f);
            title.text = page.title ?? "";
            bool hasSubtitle = !string.IsNullOrEmpty(page.subtitle);
            subtitle.text = hasSubtitle ? page.subtitle : "";
            subtitle.gameObject.SetActive(hasSubtitle);

            Ui.Clear(content);
            if (page.items != null)
                foreach (var item in page.items)
                    if (item != null) Add(item);

            if (footerBuilder != null)
            {
                Ui.Clear(footer);
                footerBuilder(footer);
            }
            footer.gameObject.SetActive(Ui.ActiveChildCount(footer) > 0);

            // Restore the scroll position against the new content height.
            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(body);
            float max = Mathf.Max(0f, content.rect.height - ((RectTransform)scroll.transform).rect.height);
            content.anchoredPosition = new Vector2(0f, Mathf.Clamp(scrollOffset, 0f, max));
        }

        void Add(UiItem item)
        {
            switch (item.kind)
            {
                case UiKind.Header: AddHeader(item); break;
                case UiKind.Text: AddText(item); break;
                case UiKind.Row: AddRow(item); break;
                case UiKind.Stat: AddStat(item); break;
                case UiKind.Button: AddButton(item); break;
            }
        }

        void AddHeader(UiItem item)
        {
            var box = Ui.VStack(content, 0f, 0, 0);
            box.name = "Header";
            box.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, Ui.ActiveChildCount(content) > 1 ? 18 : 0, 0);
            Ui.Label(box, (item.title ?? "").ToUpperInvariant(), Theme.FontTiny, Theme.Accent, TextAnchor.LowerLeft, true);
        }

        void AddText(UiItem item)
        {
            var label = Ui.Label(content, item.title, Theme.FontBody, Theme.InkSoft, TextAnchor.UpperLeft);
            label.lineSpacing = 1.1f;
            if (!string.IsNullOrEmpty(item.detail))
                Ui.Label(content, item.detail, Theme.FontSmall, Theme.InkMuted, TextAnchor.UpperLeft);
        }

        void AddRow(UiItem item)
        {
            if (item.onTap != null)
            {
                // A row that leads somewhere is drawn as a card so it reads as tappable.
                Ui.ListButton(content, item.title, item.detail, item.enabled, () => Tap(item), null, item.value);
                return;
            }

            var box = Ui.VStack(content, 6f, 0, 0);
            box.name = "Row";
            box.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 6, 0);
            var top = Ui.HStack(box, Theme.Gap);
            var name = Ui.Label(top, item.title, Theme.FontBody, Theme.Ink);
            Ui.Size(name, -1f, -1f, 1f);
            if (!string.IsNullOrEmpty(item.value))
                Ui.KeepWidth(Ui.Label(top, item.value, Theme.FontBody, Theme.Ink, TextAnchor.MiddleRight, true), 520f);
            if (item.bar >= 0f) Ui.Bar(box, item.bar);
            if (!string.IsNullOrEmpty(item.detail))
                Ui.Label(box, item.detail, Theme.FontSmall, Theme.InkMuted, TextAnchor.UpperLeft);
            Ui.Spacer(box, 0f, 8f);
            Ui.Line(box);
        }

        void AddStat(UiItem item)
        {
            var box = Ui.VStack(content, 10f, 0, 0);
            box.name = "Stat";
            box.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(0, 0, 6, 10);
            var top = Ui.HStack(box, Theme.Gap);
            var name = Ui.Label(top, item.title, Theme.FontBody, Theme.Ink);
            Ui.Size(name, -1f, -1f, 1f);
            if (!string.IsNullOrEmpty(item.value))
                Ui.KeepWidth(Ui.Label(top, item.value, Theme.FontSmall, Theme.InkSoft, TextAnchor.MiddleRight), 420f);
            if (item.bar >= 0f) Ui.Bar(box, item.bar);
            if (!string.IsNullOrEmpty(item.detail))
                Ui.Label(box, item.detail, Theme.FontSmall, Theme.InkMuted, TextAnchor.UpperLeft);
        }

        void AddButton(UiItem item)
        {
            bool enabled = item.enabled && item.onTap != null;
            Ui.ListButton(content, item.title, item.detail, enabled, () => Tap(item), null, item.value);
        }
    }
}
