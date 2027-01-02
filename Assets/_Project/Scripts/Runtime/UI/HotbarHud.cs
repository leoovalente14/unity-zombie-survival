using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Hotbar embaixo, no meio da tela: teclas 1 a 6 usam o item do espaço (comida, remédio) ou põem a arma na mão.
    /// Só mostra e pede ao servidor; os atalhos moram no inventário (InventoryModel.SetHotbar).
    /// Com o inventário aberto ela some, e a InventoryView mostra a dela, onde se montam os atalhos.
    /// </summary>
    public sealed class HotbarHud : MonoBehaviour
    {
        private const float SlotSize = 80f;
        /// <summary>Altura do meio dos ícones de vida e do item na mão (StatusHud, HeldItemHud): a hotbar fica na mesma linha.</summary>
        private const float CenterLine = 65f;
        private const float Gap = 8f;
        private const float FlashSeconds = 0.25f;

        /// <summary>Item que acabou: o desenho fica apagado, esperando o jogador achar outro.</summary>
        public const float EmptyAlpha = 0.3f;

        private static readonly Color BackColor = new Color(0.16f, 0.18f, 0.19f, 0.5f);
        private static readonly Color LineColor = new Color(1f, 1f, 1f, 0.22f);

        private sealed class Slot
        {
            public RectTransform Root;
            public Image Outline;
            public Image Icon;
            public Text Name;
            public Text Number;
            public Text Count;
            public WearBar Wear;
            public float FlashUntil;
        }

        private readonly Slot[] _slots = new Slot[InventoryModel.MaxHotbarSlots];
        private CanvasGroup _group;
        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private bool _dirty;

        public static HotbarHud Create(Transform canvas, int siblingIndex)
        {
            RectTransform rt = UiFactory.Rect("HUD_Hotbar", canvas, Vector2.zero, Vector2.zero);
            UiFactory.Anchor(rt, new Vector2(0.5f, 0f), new Vector2(InventoryModel.MaxHotbarSlots * (SlotSize + Gap), SlotSize), new Vector2(0f, CenterLine - SlotSize * 0.5f));
            rt.SetSiblingIndex(siblingIndex);
            return rt.gameObject.AddComponent<HotbarHud>();
        }

        /// <summary>Tecla 1 a 6 apertada neste quadro (de 0 a 5), ou -1.</summary>
        public static int PressedSlot(Keyboard kb)
        {
            if (kb == null)
                return -1;
            for (int i = 0; i < InventoryModel.MaxHotbarSlots; i++)
            {
                KeyControl key = kb[Key.Digit1 + i];
                if (key.wasPressedThisFrame)
                    return i;
            }
            return -1;
        }

        private void Awake()
        {
            _group = gameObject.AddComponent<CanvasGroup>();
            Vector2 size = Vector2.one * SlotSize;
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot s = new Slot();
                Image back = UiShapes.Fill($"Espaco_{i + 1}", transform, Vector2.zero, size, BackColor, 6);
                s.Root = back.rectTransform;
                s.Outline = UiShapes.Outline("Contorno", s.Root, Vector2.zero, size, LineColor, 6);
                s.Icon = UiFactory.Image("Icone", s.Root, Vector2.zero, size, Color.white);
                s.Icon.preserveAspect = true;
                UiFactory.Center(s.Icon.rectTransform, size - Vector2.one * 8f);
                s.Name = UiFactory.Text("Nome", s.Root, new Vector2(3f, SlotSize * 0.5f - 12f), new Vector2(SlotSize - 6f, 24f), 12, TextAnchor.MiddleCenter);
                s.Number = UiFactory.Text("Tecla", s.Root, new Vector2(6f, 3f), new Vector2(20f, 20f), 15, TextAnchor.UpperLeft);
                s.Number.text = (i + 1).ToString();
                s.Count = UiFactory.Text("Qtd", s.Root, new Vector2(0f, SlotSize - 23f), new Vector2(SlotSize - 6f, 20f), 16, TextAnchor.LowerRight);
                s.Wear = new WearBar(s.Root, new Vector2(8f, SlotSize - 8f), new Vector2(SlotSize - 16f, 4f));
                _slots[i] = s;
            }
        }

        private void OnDestroy() => Bind(null);

        private void Bind(PlayerInventory inventory)
        {
            if (_inventory != null)
                _inventory.Changed -= OnChanged;
            _inventory = inventory;
            if (_inventory != null)
                _inventory.Changed += OnChanged;
            _dirty = true;
        }

        private void OnChanged() => _dirty = true;

        private void Update()
        {
            if (_vitals != PlayerVitals.Local)
            {
                _vitals = PlayerVitals.Local;
                Bind(_vitals != null ? _vitals.GetComponent<PlayerInventory>() : null);
            }

            bool menu = PlayerCameraRig.Instance != null && PlayerCameraRig.Instance.MenuOpen;
            bool visible = _inventory != null && _inventory.Model != null && !_vitals.IsDead && !menu;
            _group.alpha = visible ? 1f : 0f;
            if (!visible)
                return;

            int pressed = PressedSlot(Keyboard.current);
            if (pressed >= 0)
                Use(pressed);

            if (_dirty)
                Redraw();

            int heldUid = _inventory.Model.HeldUid;
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot s = _slots[i];
                if (!s.Root.gameObject.activeSelf)
                    continue;
                bool held = heldUid != 0 && _inventory.Model.GetHotbarItem(i)?.Uid == heldUid;
                float flash = Mathf.Clamp01((s.FlashUntil - Time.time) / FlashSeconds);
                s.Outline.color = Color.Lerp(held ? HudRules.White : LineColor, HudRules.Yellow, flash);
            }
        }

        private void Use(int slot)
        {
            ItemDefinition def = _inventory.Model.GetHotbarDefinition(slot);
            if (def == null)
                return; // livre ou ainda bloqueado
            if (_inventory.Model.GetHotbarItem(slot) == null)
            {
                NoticeHud.Show($"Você não tem mais: {def.displayName}", NoticeHud.Bad, 2.5f);
                return;
            }
            _slots[slot].FlashUntil = Time.time + FlashSeconds;
            _inventory.RequestUseHotbar(slot);
        }

        private void Redraw()
        {
            _dirty = false;
            InventoryModel model = _inventory.Model;
            int count = model.HotbarSlots;
            float total = ((RectTransform)transform).sizeDelta.x;
            float left = (total - (count * SlotSize + (count - 1) * Gap)) * 0.5f; // sempre no meio, com 3 ou com 6
            for (int i = 0; i < _slots.Length; i++)
            {
                Slot s = _slots[i];
                s.Root.gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                s.Root.anchoredPosition = new Vector2(left + i * (SlotSize + Gap), 0f);

                ItemDefinition def = model.GetHotbarDefinition(i);
                ItemInstance item = model.GetHotbarItem(i);
                float alpha = item != null ? 1f : EmptyAlpha;
                s.Icon.enabled = def != null && def.icon != null;
                s.Icon.sprite = def != null ? def.icon : null;
                s.Icon.color = new Color(1f, 1f, 1f, alpha);
                s.Name.text = def != null && def.icon == null ? def.Label : string.Empty;
                s.Wear.Set(def, item != null ? item.Wear : 0f);
                s.Name.color = new Color(1f, 1f, 1f, alpha);
                s.Number.color = new Color(1f, 1f, 1f, def != null ? 0.9f : 0.45f);
                // Soma todas as pilhas: é quanto ainda dá para usar por esta tecla.
                int amount = def != null ? model.CountOf(def) : 0;
                s.Count.text = amount > 1 ? "x" + amount : string.Empty;
            }
        }
    }
}
