using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Keeps a stretched RectTransform inside <see cref="Screen.safeArea"/> (notches, rounded corners, home bar).</summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect applied = new Rect(-1f, -1f, -1f, -1f);
        int appliedWidth, appliedHeight;

        void OnEnable() { Apply(); }
        void Update() { Apply(); }

        void Apply()
        {
            var safe = Screen.safeArea;
            int w = Screen.width, h = Screen.height;
            if (safe == applied && w == appliedWidth && h == appliedHeight) return;
            if (w <= 0 || h <= 0) return;
            applied = safe;
            appliedWidth = w;
            appliedHeight = h;

            var rt = (RectTransform)transform;
            rt.anchorMin = new Vector2(Mathf.Clamp01(safe.xMin / w), Mathf.Clamp01(safe.yMin / h));
            rt.anchorMax = new Vector2(Mathf.Clamp01(safe.xMax / w), Mathf.Clamp01(safe.yMax / h));
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
