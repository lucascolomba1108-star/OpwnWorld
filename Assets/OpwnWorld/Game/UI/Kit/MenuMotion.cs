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
        Vector2 offset, baseline;
        bool initialized;

        public static void Show(RectTransform panel, float horizontal = 0)
        {
            if (!panel.TryGetComponent<MenuMotion>(out var motion)) motion = panel.gameObject.AddComponent<MenuMotion>();
            motion.panel = panel;
            if(!motion.initialized || (!motion.enabled && motion.fraction==1))
                motion.baseline=panel.anchoredPosition;
            motion.initialized=true;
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
            var delta = offset * (left * left * left * (opening?1f:.65f));
            // A scroll viewport can have an offset for the header. Only animate the requested axis.
            var position=panel.anchoredPosition;
            if(offset.x!=0) position.x=baseline.x+delta.x;
            else position.y=baseline.y+delta.y;
            panel.anchoredPosition=position;
            panel.localScale = Vector3.one * (1f-.025f*left*left);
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
