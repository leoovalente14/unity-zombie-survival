using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Items;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Para o sistema de armas de fogo (ainda não existe) informar o pente e o modo de tiro sem mexer na HUD:
    /// um componente do jogador implementa isto e a HUD acha sozinha.
    /// </summary>
    public interface IFirearmStatus
    {
        /// <returns>false se o que está na mão não é uma arma de fogo.</returns>
        bool TryGetFirearm(out int loaded, out string fireMode);
    }

    /// <summary>
    /// O que está na mão, no canto inferior direito (apresentação pura): desenho, nome e, em arma de fogo, a munição.
    /// De mãos vazias não mostra nada.
    /// </summary>
    public sealed class HeldItemHud : MonoBehaviour
    {
        private static readonly Vector2 IconBox = new Vector2(132f, 66f);
        private const float TextWidth = 360f;
        private const float Gap = 16f;

        // PROVISÓRIO: só visual, até existir o sistema de tiro (IFirearmStatus).
        private const int ExampleLoaded = 30;
        private const string ExampleFireMode = "Auto";

        private CanvasGroup _group;
        private Image _icon;
        private Shadow _iconShadow;
        private Material _silhouette;
        private Text _name;
        private Text _ammo;

        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private IFirearmStatus _firearm;

        public static HeldItemHud Create(Transform canvas, int siblingIndex)
        {
            RectTransform rt = UiFactory.Rect("HUD_Mao", canvas, Vector2.zero, Vector2.zero);
            UiFactory.Anchor(rt, new Vector2(1f, 0f), new Vector2(TextWidth + Gap + IconBox.x, IconBox.y), new Vector2(-40f, 32f));
            rt.SetSiblingIndex(siblingIndex);
            return rt.gameObject.AddComponent<HeldItemHud>();
        }

        private void Awake()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            _name = UiFactory.Text("Nome", transform, new Vector2(0f, 8f), new Vector2(TextWidth, 24f), 18, TextAnchor.MiddleRight, HudRules.White);
            _ammo = UiFactory.Text("Municao", transform, new Vector2(0f, 30f), new Vector2(TextWidth, 36f), 18, TextAnchor.MiddleRight);
            _icon = UiFactory.Image("Icone", transform, Vector2.zero, IconBox, HudRules.White);
            // O shader de texto usa só o recorte da imagem: o desenho colorido vira silhueta branca, como os ícones da esquerda.
            _silhouette = new Material(UiFactory.Font.material.shader) { hideFlags = HideFlags.HideAndDontSave };
            _icon.material = _silhouette;
            _iconShadow = _icon.gameObject.AddComponent<Shadow>();
            _iconShadow.effectColor = new Color(0f, 0f, 0f, 0.7f);
        }

        private void OnDestroy() => Destroy(_silhouette);

        private void Update()
        {
            if (_vitals != PlayerVitals.Local)
            {
                _vitals = PlayerVitals.Local;
                _inventory = _vitals != null ? _vitals.GetComponent<PlayerInventory>() : null;
                _firearm = _vitals != null ? _vitals.GetComponent<IFirearmStatus>() : null;
            }

            InventoryModel model = _inventory != null ? _inventory.Model : null;
            ItemDefinition held = model?.HeldItem?.Definition;
            bool visible = held != null && !_vitals.IsDead;
            _group.alpha = visible ? 1f : 0f;
            if (!visible)
                return;

            ShowIcon(held);
            _name.text = held.displayName;
            ShowAmmo(held, model);
            // Sem a linha da munição, o nome fica no meio da altura do desenho.
            _name.rectTransform.anchoredPosition = new Vector2(0f, held.ammo != null ? -4f : -21f);
        }

        /// <summary>Os desenhos são em pé, como na grade; taco, faca e machado deitam para ficarem maiores aqui.</summary>
        private void ShowIcon(ItemDefinition held)
        {
            _icon.sprite = held.icon;
            _icon.enabled = held.icon != null;
            if (held.icon == null)
                return;

            Vector2 size = held.icon.rect.size;
            bool upright = size.y > size.x;
            float w = upright ? size.y : size.x, h = upright ? size.x : size.y;
            float scale = Mathf.Min(IconBox.x / w, IconBox.y / h);
            UiFactory.Anchor(_icon.rectTransform, new Vector2(1f, 0.5f), size * scale, new Vector2(-w * scale * 0.5f, 0f));
            _icon.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, upright ? 90f : 0f);
            _iconShadow.effectDistance = new Vector2(upright ? -1.5f : 1.5f, -1.5f); // gira junto: assim cai sempre para baixo
            // O texto encosta no desenho, que pode ser mais estreito que a caixa.
            float textWidth = TextWidth + IconBox.x - w * scale;
            _name.rectTransform.sizeDelta = new Vector2(textWidth, 24f);
            _ammo.rectTransform.sizeDelta = new Vector2(textWidth, 36f);
        }

        private void ShowAmmo(ItemDefinition held, InventoryModel model)
        {
            _ammo.enabled = held.ammo != null;
            if (held.ammo == null)
                return;

            if (_firearm == null || !_firearm.TryGetFirearm(out int loaded, out string fireMode))
            {
                loaded = ExampleLoaded;
                fireMode = ExampleFireMode;
            }
            _ammo.text = HudRules.AmmoText(loaded, model.CountOf(held.ammo), fireMode);
            _ammo.color = loaded == 0 ? HudRules.Red : HudRules.White;
        }
    }
}
