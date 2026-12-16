using UnityEngine;

namespace OpwnWorld.Game
{
    // One reversible tween per view. UI stays responsive while the simulation is paused.
    public sealed class MenuMotion : MonoBehaviour
    {
        CanvasGroup group;
        RectTransform panel;
        float fraction;
        bool opening;
        Vector2 offset;

        public static void Show(RectTransform panel, float horizontal = 0)
        {
            if (!panel.TryGetComponent<MenuMotion>(out var motion)) motion = panel.gameObject.AddComponent<MenuMotion>();
            motion.panel = panel;
            if (!panel.TryGetComponent<CanvasGroup>(out motion.group)) motion.group = panel.gameObject.AddComponent<CanvasGroup>();
            motion.offset = horizontal == 0 ? new Vector2(0, -92) : new Vector2(horizontal, 0);
            if (!motion.enabled || !panel.gameObject.activeSelf || motion.opening) motion.fraction = 0;
            motion.opening = true;
            motion.group.blocksRaycasts = motion.group.interactable = true;
            panel.gameObject.SetActive(true);
            motion.enabled = true;
            motion.Apply();
        }

        public static void Hide(RectTransform panel)
        {
            if (!panel.gameObject.activeSelf) return;
            if (!panel.TryGetComponent<MenuMotion>(out var motion)) { panel.gameObject.SetActive(false); return; }
            motion.opening = false;
            motion.enabled = true;
            motion.group.blocksRaycasts = motion.group.interactable = false;
        }

        void Apply()
        {
            float left = 1 - fraction;
            var delta = offset * (left * left * left);
            // A scroll viewport can have an offset for the header. Only animate the requested axis.
            panel.anchoredPosition = offset.x != 0
                ? new Vector2(delta.x, panel.anchoredPosition.y)
                : new Vector2(panel.anchoredPosition.x, delta.y);
            group.alpha = 1 - left * left;
        }

        void Update()
        {
            float end = opening ? 1 : 0;
            fraction = Mathf.MoveTowards(fraction, end, Time.unscaledDeltaTime / (opening ? .21f : .14f));
            Apply();
            if (fraction != end) return;
            enabled = false;
            if (!opening) gameObject.SetActive(false);
        }
    }
}
