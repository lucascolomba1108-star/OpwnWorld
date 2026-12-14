using UnityEngine;
using UnityEngine.UI;

namespace OpwnWorld.Game
{
    /// <summary>Thin rounded progress bar. Created by <see cref="Ui.Bar"/>.</summary>
    public class UiBar : MonoBehaviour
    {
        public Image track;
        public Image fill;
        float value;

        public float Value
        {
            get => value;
            set
            {
                this.value = Mathf.Clamp01(value);
                if (fill == null) return;
                fill.rectTransform.anchorMax = new Vector2(this.value, 1f);
                fill.enabled = this.value > 0.004f;
            }
        }

        public Color Color
        {
            get => fill != null ? fill.color : Color.white;
            set { if (fill != null) fill.color = value; }
        }
    }
}
