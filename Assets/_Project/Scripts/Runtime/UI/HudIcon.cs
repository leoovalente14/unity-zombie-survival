using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>Um ícone da HUD que esvazia de cima para baixo, com até duas setinhas embaixo.</summary>
    public sealed class HudIcon
    {
        public const float Size = 42f;

        private static readonly Color EmptyColor = new Color(0.08f, 0.09f, 0.1f, 0.62f);

        private readonly Image _empty;
        private readonly Image _fill;
        private readonly Image[] _arrows = new Image[2];

        public HudIcon(string name, Transform parent, Vector2 pos)
        {
            Vector2 size = new Vector2(Size, Size);
            _empty = UiFactory.Image(name, parent, pos, size, EmptyColor);
            _empty.preserveAspect = true;
            AddShadow(_empty);

            _fill = UiFactory.Image("Cheio", _empty.transform, Vector2.zero, size, Color.white);
            _fill.preserveAspect = true;
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Vertical;
            _fill.fillOrigin = (int)Image.OriginVertical.Bottom;

            for (int i = 0; i < _arrows.Length; i++)
            {
                _arrows[i] = UiShapes.Chevron("Seta", _empty.transform, new Vector2(Size * 0.5f - 8f, Size + 6f + i * 7f), new Vector2(16f, 9f));
                AddShadow(_arrows[i]);
            }
        }

        public bool Visible
        {
            set
            {
                if (_empty.gameObject.activeSelf != value)
                    _empty.gameObject.SetActive(value);
            }
        }

        /// <param name="fraction">Quanto resta, de 0 a 1.</param>
        /// <param name="arrows">Setas: negativo aponta para baixo, positivo para cima.</param>
        public void Show(Sprite sprite, float fraction, Color color, bool pulsing, int arrows = 0)
        {
            Visible = true;
            float pulse = pulsing ? 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f;

            _empty.sprite = _fill.sprite = sprite;
            _empty.enabled = _fill.enabled = sprite != null;
            // Em alerta a parte vazia ganha a cor do aviso: o ícone não some no escuro quando está quase zerado.
            _empty.color = color == HudRules.White
                ? EmptyColor
                : new Color(color.r * 0.48f * pulse, color.g * 0.48f * pulse, color.b * 0.48f * pulse, 0.95f);
            _fill.fillAmount = Mathf.Clamp01(fraction);
            _fill.color = new Color(color.r * pulse, color.g * pulse, color.b * pulse, 1f);

            for (int i = 0; i < _arrows.Length; i++)
            {
                _arrows[i].enabled = i < Mathf.Abs(arrows);
                _arrows[i].color = color;
                _arrows[i].transform.localScale = new Vector3(1f, arrows > 0 ? -1f : 1f, 1f);
            }
        }

        private static void AddShadow(Image image)
        {
            Shadow shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
            shadow.effectDistance = new Vector2(1.2f, -1.2f);
        }
    }
}
