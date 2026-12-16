using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Code-only uGUI factory. Every screen of the game is assembled from these few pieces, so the look lives in
    /// one place (<see cref="Theme"/>, <see cref="Sprites"/>) and no prefab or scene wiring is needed.
    /// Sizes are in reference units (1080 wide, portrait).
    /// </summary>
    public static class Ui
    {
        const int UiLayer = 5;
        /// <summary>How far backgrounds extend past the safe area so notches and home bars are covered.</summary>
        internal const float Bleed = 600f;

        // ------------------------------------------------------------------ canvas

        /// <summary>
        /// Screen-space canvas scaled from the 1080x1920 reference. On phones (16:9 and taller) this matches width;
        /// on wider screens (tablets, editor) it matches height instead so nothing is cut off.
        /// Interactive canvases also make sure an EventSystem exists.
        /// </summary>
        public static Canvas CreateCanvas(string name, int sortOrder, bool interactive = true)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UiLayer;
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortOrder;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Theme.RefWidth, Theme.RefHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referencePixelsPerUnit = 100f;
            if (interactive)
            {
                go.AddComponent<GraphicRaycaster>();
                EnsureEventSystem();
            }
            return canvas;
        }

        /// <summary>Child of the canvas that tracks <see cref="Screen.safeArea"/>; build HUD and screens inside it.</summary>
        public static RectTransform SafeRoot(Canvas canvas)
        {
            var existing = canvas.transform.Find("SafeArea");
            if (existing != null) return (RectTransform)existing;
            var rt = Stretch(Rect("SafeArea", canvas.transform));
            rt.gameObject.AddComponent<SafeAreaFitter>();
            return rt;
        }

        public static EventSystem EnsureEventSystem()
        {
            var current = EventSystem.current;
            if (current != null) return current;
            var go = new GameObject("EventSystem");
            var es = go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
            // The default threshold (10 px) turns taps into drags on dense phone screens.
            es.pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Mathf.Max(Screen.width, Screen.height) * 0.012f));
            return es;
        }

        /// <summary>True when the pointer (mouse or any touch) is over an interactive UI element this frame.</summary>
        public static bool PointerOverUi()
        {
            var es = EventSystem.current;
            if (es == null) return false;
            if (Input.touchCount > 0)
            {
                for (int i = 0; i < Input.touchCount; i++)
                    if (es.IsPointerOverGameObject(Input.GetTouch(i).fingerId)) return true;
                return false;
            }
            return es.IsPointerOverGameObject();
        }

        // ------------------------------------------------------------------ rects and anchors

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = UiLayer;
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Fills the parent, inset by the given margins.</summary>
        public static RectTransform Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Full width strip glued to the top of the parent.</summary>
        public static RectTransform AnchorTop(RectTransform rt, float height, float left = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Full width strip glued to the bottom of the parent.</summary>
        public static RectTransform AnchorBottom(RectTransform rt, float height, float left = 0f, float right = 0f, float bottom = 0f)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, bottom + height);
            return rt;
        }

        /// <summary>Fixed-size rect pinned to a point of the parent (anchor and pivot share the same normalized point).</summary>
        public static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Sets layout sizes (negative = leave untouched). Width/height set both minimum and preferred.</summary>
        public static LayoutElement Size(Component target, float width = -1f, float height = -1f, float flexWidth = -1f, float flexHeight = -1f)
        {
            var le = target.GetComponent<LayoutElement>();
            if (le == null) le = target.gameObject.AddComponent<LayoutElement>();
            if (width >= 0f) { le.minWidth = width; le.preferredWidth = width; }
            if (height >= 0f) { le.minHeight = height; le.preferredHeight = height; }
            if (flexWidth >= 0f) le.flexibleWidth = flexWidth;
            if (flexHeight >= 0f) le.flexibleHeight = flexHeight;
            return le;
        }

        /// <summary>Removes every child now (hidden immediately, destroyed at end of frame).</summary>
        public static void Clear(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        internal static int ActiveChildCount(Transform parent)
        {
            int n = 0;
            for (int i = 0; i < parent.childCount; i++)
                if (parent.GetChild(i).gameObject.activeSelf) n++;
            return n;
        }

        /// <summary>
        /// Root for a full-screen overlay. Under a canvas it adds its own safe-area rect; under a safe-area rect it
        /// reports how far backgrounds must bleed; anywhere else (a framed panel) it simply fills the parent.
        /// </summary>
        internal static RectTransform Host(string name, Transform parent, out RectTransform safe, out float bleed)
        {
            var root = Stretch(Rect(name, parent));
            safe = root;
            bleed = 0f;
            if (parent == null) return root;
            var canvas = parent.GetComponent<Canvas>();
            if (canvas != null && canvas.isRootCanvas)
            {
                safe = Stretch(Rect("Safe", root));
                safe.gameObject.AddComponent<SafeAreaFitter>();
                bleed = Bleed;
            }
            else if (parent.GetComponent<SafeAreaFitter>() != null)
            {
                bleed = Bleed;
            }
            return root;
        }

        // ------------------------------------------------------------------ primitives

        /// <summary>Rounded surface. Radius 0 gives a plain rectangle.</summary>
        public static Image Panel(Transform parent, Color color, int radius = Theme.Radius, string name = "Panel")
        {
            var img = Rect(name, parent).gameObject.AddComponent<Image>();
            if (radius > 0)
            {
                img.sprite = Sprites.Rounded(radius);
                img.type = Image.Type.Sliced;
            }
            img.color = color;
            return img;
        }

        /// <summary>Hairline rounded border stretched over <paramref name="parent"/> (ignored by layout groups).</summary>
        public static Image Outline(Transform parent, Color color, int radius = Theme.Radius, int thickness = 2)
        {
            var img = Stretch(Rect("Outline", parent)).gameObject.AddComponent<Image>();
            img.sprite = Sprites.RoundedOutline(radius, thickness);
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return img;
        }

        /// <summary>
        /// Soft shadow filling <paramref name="parent"/> and spilling <paramref name="blur"/> units around it.
        /// Create it before the surface it sits behind (siblings draw in order).
        /// </summary>
        public static Image Shadow(Transform parent, int radius = Theme.Radius, int blur = 28)
        {
            var rt = Stretch(Rect("Shadow", parent), -blur, -blur * 1.3f, -blur, -blur * 0.7f);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Sprites.Shadow(radius, blur);
            img.type = Image.Type.Sliced;
            img.color = Color.white;
            img.raycastTarget = false;
            img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            return img;
        }

        /// <summary>Text label. Wraps inside the width it is given; never blocks touches.</summary>
        public static Text Label(Transform parent, string text, int size = Theme.FontBody, Color? color = null,
                                 TextAnchor align = TextAnchor.MiddleLeft, bool bold = false)
        {
            var label = Rect("Label", parent).gameObject.AddComponent<Text>();
            label.font = Theme.Font;
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.color = color ?? Theme.Ink;
            label.alignment = align;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.supportRichText = false;
            label.raycastTarget = false;
            label.text = text ?? "";
            return label;
        }

        public static Image Icon(Transform parent, IconId id, float size = 48f, Color? color = null)
        {
            var rt = Rect("Icon", parent);
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Sprites.Icon(id);
            img.preserveAspect = true;
            img.color = color ?? Theme.Ink;
            img.raycastTarget = false;
            Size(img, size, size);
            return img;
        }

        /// <summary>Text button. Primary = accent fill; secondary = quiet surface.</summary>
        public static Button Button(Transform parent, string text, Action onClick, bool primary = true, float height = 104f)
        {
            var bg = Panel(parent, primary ? Theme.Accent : Theme.PanelAlt, Theme.Radius, "Button");
            var button = bg.gameObject.AddComponent<Button>();
            Wire(button, bg, onClick);
            var label = Label(bg.transform, text, Theme.FontBody, primary ? Theme.White : Theme.Ink, TextAnchor.MiddleCenter, true);
            Stretch(label.rectTransform, Theme.PadSmall, 0f, Theme.PadSmall, 0f);
            bg.rectTransform.sizeDelta = new Vector2(320f, height);
            Size(bg, -1f, height, 1f);
            return button;
        }

        /// <summary>Round icon button. The background is transparent unless a color is given; the whole circle is tappable.</summary>
        public static Button IconButton(Transform parent, IconId id, Action onClick, float size = Theme.IconButtonSize,
                                        Color? iconColor = null, Color? background = null)
        {
            var rt = Rect("IconButton", parent);
            rt.sizeDelta = new Vector2(size, size);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = Sprites.Circle;
            bg.color = background ?? Theme.Clear;
            Size(bg, size, size);

            var icon = Icon(rt, id, size * 0.5f, iconColor ?? Theme.Ink);
            icon.GetComponent<LayoutElement>().ignoreLayout = true;
            Place(icon.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));

            // With no visible background the press feedback goes on the icon itself.
            var button = rt.gameObject.AddComponent<Button>();
            if (background.HasValue) Wire(button, bg, onClick);
            else Wire(button, icon, onClick, new Color(1f, 1f, 1f, 0.4f));
            return button;
        }

        /// <summary>Progress bar (0..1). Change it later through <see cref="UiBar.Value"/>.</summary>
        public static UiBar Bar(Transform parent, float value01, Color? fill = null, float height = 14f)
        {
            int radius = Mathf.Max(2, Mathf.RoundToInt(height * 0.5f));
            var track = Panel(parent, Theme.Line, radius, "Bar");
            track.raycastTarget = false;
            track.rectTransform.sizeDelta = new Vector2(200f, height);
            Size(track, -1f, height, 1f);

            var fillImage = Panel(track.transform, fill ?? Theme.Accent, radius, "Fill");
            fillImage.raycastTarget = false;
            var frt = fillImage.rectTransform;
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;

            var bar = track.gameObject.AddComponent<UiBar>();
            bar.track = track;
            bar.fill = fillImage;
            bar.Value = value01;
            return bar;
        }

        /// <summary>One pixel-ish divider. Horizontal by default (full width); vertical when asked.</summary>
        public static Image Line(Transform parent, float thickness = 2f, bool vertical = false)
        {
            var img = Panel(parent, Theme.Line, 0, "Line");
            img.raycastTarget = false;
            if (vertical) Size(img, thickness, -1f, -1f, 1f);
            else Size(img, -1f, thickness, 1f);
            return img;
        }

        /// <summary>Empty gap inside a stack. Pass a negative size to make that axis flexible instead.</summary>
        public static RectTransform Spacer(Transform parent, float width = 0f, float height = 0f)
        {
            var rt = Rect("Spacer", parent);
            Size(rt, Mathf.Max(0f, width), Mathf.Max(0f, height), width < 0f ? 1f : -1f, height < 0f ? 1f : -1f);
            return rt;
        }

        // ------------------------------------------------------------------ layout containers

        /// <summary>
        /// Vertical stack: children get the full width and their preferred height.
        /// Set <paramref name="fit"/> when the stack is not itself inside a layout group and must grow with its content.
        /// </summary>
        public static RectTransform VStack(Transform parent, float spacing = Theme.Gap, int padX = 0, int padY = 0,
                                           TextAnchor align = TextAnchor.UpperLeft, bool fit = false)
        {
            var rt = Rect("VStack", parent);
            var group = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing;
            group.padding = new RectOffset(padX, padX, padY, padY);
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            if (fit) rt.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        /// <summary>Horizontal stack: children keep their preferred width unless they declare a flexible one.</summary>
        public static RectTransform HStack(Transform parent, float spacing = Theme.Gap, int padX = 0, int padY = 0,
                                           TextAnchor align = TextAnchor.MiddleLeft, bool fit = false)
        {
            var rt = Rect("HStack", parent);
            var group = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.padding = new RectOffset(padX, padX, padY, padY);
            group.childAlignment = align;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            if (fit) rt.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            return rt;
        }

        /// <summary>Vertical scrolling list filling the parent. Returns the content stack to add rows to.</summary>
        public static RectTransform ScrollList(Transform parent, float spacing = Theme.Gap, int padX = Theme.Pad, int padY = Theme.PadSmall)
        {
            return ScrollList(parent, out _, spacing, padX, padY);
        }

        public static RectTransform ScrollList(Transform parent, out ScrollRect scroll, float spacing = Theme.Gap,
                                               int padX = Theme.Pad, int padY = Theme.PadSmall)
        {
            var view = Stretch(Rect("Scroll", parent));
            var hit = view.gameObject.AddComponent<Image>();     // invisible, but lets empty space be dragged
            hit.color = Theme.Clear;
            view.gameObject.AddComponent<RectMask2D>();
            Size(view, -1f, -1f, 1f, 1f);

            var content = VStack(view, spacing, padX, padY, TextAnchor.UpperLeft, true);
            content.name = "Content";
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;

            scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.08f;
            scroll.decelerationRate = 0.135f;
            scroll.scrollSensitivity = 40f;
            return content;
        }

        // ------------------------------------------------------------------ composites

        /// <summary>Full-screen dim layer that swallows touches and reports a tap (used behind sheets and dialogs).</summary>
        public static Button Backdrop(Transform parent, Action onTap, Color? color = null)
        {
            var img = Panel(parent, color ?? Theme.Dim, 0, "Backdrop");
            Stretch(img.rectTransform);
            var button = img.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onTap != null) button.onClick.AddListener(() => onTap());
            return button;
        }

        /// <summary>
        /// Card-style list row: optional icon, title, optional detail line, optional right-aligned value and a chevron.
        /// Disabled rows are muted, show a lock and ignore taps.
        /// </summary>
        public static Button ListButton(Transform parent, string title, string detail, bool enabled, Action onClick,
                                        IconId? icon = null, string value = null)
        {
            var card = Panel(parent, enabled ? Theme.White : Theme.PanelAlt, Theme.Radius, "ListButton");
            var button = card.gameObject.AddComponent<Button>();
            Wire(button, card, enabled ? onClick : null);
            button.interactable = enabled;

            var group = card.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(28, 24, 22, 22);
            group.spacing = 20f;
            group.childAlignment = TextAnchor.MiddleLeft;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            card.gameObject.AddComponent<LayoutElement>().minHeight = Theme.RowMinHeight;

            if (enabled) Outline(card.transform, Theme.Line);
            if (icon.HasValue) Icon(card.transform, icon.Value, 52f, enabled ? Theme.Accent : Theme.InkMuted);

            var texts = VStack(card.transform, 4f);
            Size(texts, -1f, -1f, 1f);
            Label(texts, title, Theme.FontBody, enabled ? Theme.Ink : Theme.InkMuted, TextAnchor.MiddleLeft, true);
            if (!string.IsNullOrEmpty(detail))
                Label(texts, detail, Theme.FontSmall, enabled ? Theme.InkSoft : Theme.InkMuted);

            if (!string.IsNullOrEmpty(value))
                KeepWidth(Label(card.transform, value, Theme.FontBody, enabled ? Theme.Ink : Theme.InkMuted, TextAnchor.MiddleRight, true), 380f);

            Icon(card.transform, enabled ? IconId.Chevron : IconId.Lock, 34f, Theme.InkMuted);
            return button;
        }

        /// <summary>Stops a short label (a value, a price) from being squeezed by a long neighbour in an HStack.</summary>
        public static void KeepWidth(Text label, float max)
        {
            float width = Mathf.Min(max, Mathf.Ceil(label.preferredWidth) + 2f);
            var le = Size(label);
            le.minWidth = width;
            le.preferredWidth = width;
        }

        static void Wire(Button button, Graphic target, Action onClick, Color? pressed = null)
        {
            button.targetGraphic = target;
            button.transition = Selectable.Transition.ColorTint;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = pressed ?? new Color(0.86f, 0.86f, 0.86f, 1f);
            colors.disabledColor = Color.white;
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.06f;
            button.colors = colors;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            if (onClick != null) button.onClick.AddListener(() => { if (Atmosphere.Active != null) Atmosphere.Active.Click(); onClick(); });
        }
    }
}
