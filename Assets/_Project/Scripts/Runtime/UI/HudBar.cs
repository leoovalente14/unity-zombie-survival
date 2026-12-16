using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Uma barra da HUD (apresentação pura): recebe valor e máximo e desenha.
    /// O preenchimento é um retângulo que estica da esquerda até a porcentagem.
    /// </summary>
    public sealed class HudBar : MonoBehaviour
    {
        [SerializeField] private string title = "Barra";
        [SerializeField] private RectTransform fill;
        [SerializeField] private Image fillImage;
        [SerializeField] private Text label;
        [SerializeField] private Color color = Color.white;
        [Tooltip("Abaixo desta porcentagem (0 a 1) a barra pisca para avisar.")]
        [SerializeField, Range(0f, 1f)] private float warningBelow = 0.2f;
        [SerializeField] private float smoothing = 10f;

        private float _shown = 1f;
        private float _target = 1f;

        /// <summary>Atualiza o valor mostrado. "extra" aparece depois dos números (ex.: "EXAUSTO").</summary>
        public void SetValue(float current, float max, string extra = null)
        {
            _target = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (label != null)
            {
                string text = $"{title}  {Mathf.CeilToInt(current)}/{Mathf.RoundToInt(max)}";
                label.text = string.IsNullOrEmpty(extra) ? text : text + "  " + extra;
            }
        }

        private void Update()
        {
            _shown = Mathf.MoveTowards(_shown, _target, Mathf.Max(0.01f, Mathf.Abs(_target - _shown)) * smoothing * Time.unscaledDeltaTime);

            if (fill != null)
                fill.anchorMax = new Vector2(_shown, 1f);

            if (fillImage != null)
            {
                bool warn = _target <= warningBelow;
                float pulse = warn ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) : 1f;
                fillImage.color = new Color(color.r * pulse, color.g * pulse, color.b * pulse, color.a);
            }
        }
    }
}
