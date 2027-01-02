using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>Barrinha do estado da arma: branca, amarela e vermelha, como as barras da HUD. Arma nova não mostra nada.</summary>
    public sealed class WearBar
    {
        private readonly Image _back;
        private readonly Image _fill;
        private float _width;

        public WearBar(Transform parent, Vector2 pos, Vector2 size)
        {
            _back = UiFactory.Image("Estado", parent, pos, size, new Color(0f, 0f, 0f, 0.65f));
            _fill = UiFactory.Image("Cheio", _back.transform, Vector2.zero, size, Color.white);
            _width = size.x;
            _back.gameObject.SetActive(false);
        }

        public void Set(ItemDefinition def, float wear)
        {
            bool visible = def != null && def.HasDurability && wear > 0.005f;
            _back.gameObject.SetActive(visible);
            if (!visible)
                return;
            float condition = Mathf.Clamp01(1f - wear);
            RectTransform rt = _fill.rectTransform;
            rt.sizeDelta = new Vector2(_width * condition, rt.sizeDelta.y);
            // Quebrada: a barra inteira fica vermelha, senão ela pareceria vazia e sem aviso.
            bool broken = condition <= 0.0001f;
            _back.color = broken ? HudRules.Red : new Color(0f, 0f, 0f, 0.65f);
            _fill.color = HudRules.FillColor(condition);
        }
    }
}
