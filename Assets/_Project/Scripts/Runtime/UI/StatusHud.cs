using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Diseases;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Fileira de quadradinhos de status acima das barras (apresentação pura): fome, sede, doenças, frio, peso...
    /// Só aparece o que está afetando o jogador. Quem cria este objeto é a VitalsHud, então vale em todas as cenas.
    /// Sistemas novos entram implementando IStatusSource num componente do jogador.
    /// </summary>
    public sealed class StatusHud : MonoBehaviour
    {
        private const float SlotWidth = 82f;
        private const float SquareSize = 52f;
        private const float IconSize = 40f;
        private const float WetVisibleAt = 0.1f;

        private sealed class Slot
        {
            public GameObject Root;
            public Image Back;
            public Image Frame;
            public Image Icon;
            public Text Name;
            public Text Detail;
        }

        private readonly List<StatusEntry> _entries = new List<StatusEntry>();
        private readonly List<Slot> _slots = new List<Slot>();
        private readonly Dictionary<StatusKind, Sprite> _icons = new Dictionary<StatusKind, Sprite>();

        private PlayerVitals _vitals;
        private PlayerMotor _motor;
        private PlayerInventory _inventory;
        private PlayerDisease _disease;
        private PlayerTemperature _temperature;
        private IStatusSource[] _sources = System.Array.Empty<IStatusSource>();

        /// <summary>Cria a fileira dentro do Canvas da HUD, logo depois das barras (fica atrás do inventário).</summary>
        public static StatusHud Create(Transform canvas, int siblingIndex)
        {
            RectTransform rt = new GameObject("HUD_Status", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(canvas, false);
            UiFactory.Anchor(rt, Vector2.zero, new Vector2(SlotWidth * 12f, 90f), new Vector2(24f, 222f));
            rt.SetSiblingIndex(siblingIndex);
            return rt.gameObject.AddComponent<StatusHud>();
        }

        private void Update()
        {
            if (_vitals != PlayerVitals.Local)
                Bind(PlayerVitals.Local);

            _entries.Clear();
            if (_vitals != null && _vitals.Settings != null && !_vitals.IsDead)
                Collect();

            for (int i = 0; i < _entries.Count; i++)
            {
                if (i == _slots.Count)
                    _slots.Add(CreateSlot(i));
                Show(_slots[i], _entries[i]);
            }
            for (int i = _entries.Count; i < _slots.Count; i++)
            {
                if (_slots[i].Root.activeSelf)
                    _slots[i].Root.SetActive(false);
            }
        }

        private void Bind(PlayerVitals vitals)
        {
            _vitals = vitals;
            bool has = vitals != null;
            _motor = has ? vitals.GetComponent<PlayerMotor>() : null;
            _inventory = has ? vitals.GetComponent<PlayerInventory>() : null;
            _disease = has ? vitals.GetComponent<PlayerDisease>() : null;
            _temperature = has ? vitals.GetComponent<PlayerTemperature>() : null;
            _sources = has ? vitals.GetComponents<IStatusSource>() : System.Array.Empty<IStatusSource>();
        }

        // ------------------------------------------------------------------ O que mostrar

        private void Collect()
        {
            VitalsSettings s = _vitals.Settings;
            Add(StatusKind.Vida, StatusRules.Health(_vitals.Health, s.maxHealth));
            Add(StatusKind.Fome, StatusRules.Need(_vitals.Hunger, s.maxHunger));
            Add(StatusKind.Sede, StatusRules.Need(_vitals.Thirst, s.maxThirst));

            if (_motor != null && _motor.StaminaSettings != null && _motor.State.Stamina.Exhausted)
                Add(StatusKind.Stamina, StatusSeverity.Moderada);

            if (_disease != null && _disease.Settings != null)
            {
                // InfectionStage e StatusSeverity têm os mesmos degraus; a intoxicação pula o do meio.
                string held = _disease.InfectionHoldSeconds > 0.5f
                    ? $"{_disease.Infection:0}% parada" // antibiótico segurando
                    : $"{_disease.Infection:0}%";
                Add(StatusKind.Infeccao, (StatusSeverity)_disease.InfectionStage, held);
                PoisonStage poison = _disease.PoisonStage;
                Add(StatusKind.Intoxicacao, poison == PoisonStage.Grave ? StatusSeverity.Grave
                    : poison == PoisonStage.Leve ? StatusSeverity.Leve : StatusSeverity.Nenhuma, $"{_disease.Poison:0}%");
            }

            if (_temperature != null && _temperature.Settings != null)
            {
                switch (_temperature.Status)
                {
                    case TemperatureStatus.Frio: Add(StatusKind.Frio, StatusSeverity.Leve); break;
                    case TemperatureStatus.Hipotermia: Add(StatusKind.Frio, StatusSeverity.Grave, "hipotermia"); break;
                    case TemperatureStatus.Calor: Add(StatusKind.Calor, StatusSeverity.Leve); break;
                    case TemperatureStatus.Insolacao: Add(StatusKind.Calor, StatusSeverity.Grave, "insolação"); break;
                }
                if (_temperature.Wetness >= WetVisibleAt)
                    Add(StatusKind.Molhado, StatusSeverity.Leve, $"{_temperature.Wetness * 100f:0}%");
            }

            if (_inventory != null && _inventory.Settings != null)
            {
                LoadLevel load = _inventory.Load;
                Add(StatusKind.Peso, load == LoadLevel.Sobrecarregado ? StatusSeverity.Grave
                    : load == LoadLevel.Pesado ? StatusSeverity.Leve : StatusSeverity.Nenhuma);
            }

            foreach (IStatusSource source in _sources)
                source.GetStatuses(_entries);

            _entries.RemoveAll(e => e.Severity == StatusSeverity.Nenhuma);
            _entries.Sort((a, b) => a.Kind.CompareTo(b.Kind)); // ordem fixa: os ícones não trocam de lugar quando pioram
        }

        private void Add(StatusKind kind, StatusSeverity severity, string detail = null) =>
            _entries.Add(new StatusEntry(kind, severity, detail));

        // ------------------------------------------------------------------ Desenho

        private Slot CreateSlot(int index)
        {
            RectTransform root = UiFactory.Rect($"Status_{index + 1}", transform, new Vector2(index * SlotWidth, 0f), new Vector2(SlotWidth, 90f));
            const float left = (SlotWidth - SquareSize) * 0.5f;
            Vector2 square = new Vector2(SquareSize, SquareSize);
            Slot slot = new Slot
            {
                Root = root.gameObject,
                Back = UiShapes.Fill("Fundo", root, new Vector2(left, 0f), square, Color.black, 7),
                Frame = UiShapes.Outline("Borda", root, new Vector2(left, 0f), square, Color.white, 7),
            };
            float inset = (SquareSize - IconSize) * 0.5f;
            slot.Icon = UiFactory.Image("Icone", root, new Vector2(left + inset, inset), new Vector2(IconSize, IconSize), Color.white);
            slot.Icon.preserveAspect = true;
            slot.Name = UiFactory.Text("Nome", root, new Vector2(0f, SquareSize + 3f), new Vector2(SlotWidth, 18f), 14, TextAnchor.UpperCenter);
            slot.Detail = UiFactory.Text("Detalhe", root, new Vector2(0f, SquareSize + 20f), new Vector2(SlotWidth, 18f), 14, TextAnchor.UpperCenter);
            slot.Name.horizontalOverflow = slot.Detail.horizontalOverflow = HorizontalWrapMode.Overflow;
            // Contorno escuro: o texto fica legível também em cima de chão ou parede clara.
            slot.Name.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            slot.Detail.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            return slot;
        }

        private void Show(Slot slot, in StatusEntry e)
        {
            if (!slot.Root.activeSelf)
                slot.Root.SetActive(true);

            Color color = StatusRules.ColorOf(e.Kind, e.Severity);
            float pulse = e.Severity == StatusSeverity.Grave ? 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) : 1f;

            slot.Back.color = new Color(0.05f + color.r * 0.16f * pulse, 0.05f + color.g * 0.16f * pulse, 0.05f + color.b * 0.16f * pulse, 0.8f);
            slot.Frame.color = new Color(color.r, color.g, color.b, pulse);
            slot.Icon.sprite = IconOf(e.Kind);
            slot.Icon.enabled = slot.Icon.sprite != null;
            slot.Icon.color = color;
            slot.Name.text = StatusRules.NameOf(e.Kind);
            slot.Detail.text = e.Detail ?? string.Empty;
            slot.Detail.color = color;
        }

        private Sprite IconOf(StatusKind kind)
        {
            if (!_icons.TryGetValue(kind, out Sprite sprite))
                _icons[kind] = sprite = Resources.Load<Sprite>(StatusRules.IconPath(kind));
            return sprite;
        }
    }
}
