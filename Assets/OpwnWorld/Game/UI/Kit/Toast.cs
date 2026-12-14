using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Brief stacked messages near the top of the screen ("Salário recebido", "Loja fechada").
    /// Lives on its own canvas above everything, never blocks touches, and fades on unscaled time so it
    /// behaves the same while the game clock is paused or fast-forwarding.
    /// </summary>
    public static class Toast
    {
        /// <summary>Distance from the top of the safe area, in reference units (leave room for the HUD's top bar).</summary>
        public static float TopOffset = 210f;
        /// <summary>Seconds a message stays fully visible.</summary>
        public static float Duration = 2.6f;
        public static int SortOrder = 900;
        public static int MaxVisible = 4;

        static ToastHost host;

        public static void Show(string message)
        {
            Show(message, Duration);
        }

        public static void Show(string message, float seconds)
        {
            if (string.IsNullOrEmpty(message)) return;
            if (host == null) host = ToastHost.Create();
            host.Add(message, seconds);
        }

        /// <summary>Removes every message immediately (scene changes, loading a save).</summary>
        public static void ClearAll()
        {
            if (host != null) host.ClearAll();
        }
    }

    /// <summary>Owns the toast canvas and animates its entries. Created on demand by <see cref="Toast"/>.</summary>
    public class ToastHost : MonoBehaviour
    {
        const float FadeIn = 0.16f, FadeOut = 0.35f;

        class Entry
        {
            public string message;
            public GameObject go;
            public CanvasGroup group;
            public float age, life;
        }

        readonly List<Entry> entries = new List<Entry>();
        RectTransform stack;

        internal static ToastHost Create()
        {
            var canvas = Ui.CreateCanvas("ToastCanvas", Toast.SortOrder, false);
            var toastHost = canvas.gameObject.AddComponent<ToastHost>();
            var safe = Ui.SafeRoot(canvas);
            toastHost.stack = Ui.VStack(safe, 12f, 48, 0, TextAnchor.UpperCenter, true);
            toastHost.stack.name = "Toasts";
            toastHost.stack.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = false;
            Ui.AnchorTop(toastHost.stack, 0f, 0f, 0f, Toast.TopOffset);
            return toastHost;
        }

        internal void Add(string message, float seconds)
        {
            // Repeating the newest message just keeps it alive instead of stacking copies.
            if (entries.Count > 0)
            {
                var last = entries[entries.Count - 1];
                if (last.message == message && last.age < last.life - FadeOut)
                {
                    last.age = Mathf.Min(last.age, FadeIn);
                    last.life = FadeIn + seconds + FadeOut;
                    return;
                }
            }

            var pill = Ui.Panel(stack, Theme.ToastBack, Theme.Radius, "Toast");
            pill.raycastTarget = false;
            var group = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(40, 40, 22, 22);
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = false;
            group.childForceExpandHeight = false;
            Ui.Label(pill.transform, message, Theme.FontSmall, Theme.White, TextAnchor.MiddleCenter);
            var fade = pill.gameObject.AddComponent<CanvasGroup>();
            fade.alpha = 0f;
            fade.blocksRaycasts = false;
            fade.interactable = false;

            entries.Add(new Entry { message = message, go = pill.gameObject, group = fade, age = 0f, life = FadeIn + Mathf.Max(0.5f, seconds) + FadeOut });

            // Too many at once: hurry the oldest ones out.
            int extra = entries.Count - Mathf.Max(1, Toast.MaxVisible);
            for (int i = 0; i < extra; i++)
                entries[i].age = Mathf.Max(entries[i].age, entries[i].life - FadeOut);

            ((RectTransform)stack).anchoredPosition = new Vector2(0f, -Toast.TopOffset);
        }

        internal void ClearAll()
        {
            foreach (var e in entries)
                if (e.go != null) Destroy(e.go);
            entries.Clear();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.go == null) { entries.RemoveAt(i); continue; }
                e.age += dt;
                if (e.age >= e.life)
                {
                    Destroy(e.go);
                    entries.RemoveAt(i);
                    continue;
                }
                float a = e.age < FadeIn ? e.age / FadeIn : Mathf.Clamp01((e.life - e.age) / FadeOut);
                e.group.alpha = a;
            }
        }
    }
}
