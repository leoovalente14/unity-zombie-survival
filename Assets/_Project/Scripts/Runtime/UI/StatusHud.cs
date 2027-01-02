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
    /// HUD minimalista no canto inferior esquerdo, só com ícones (apresentação pura).
    /// Sempre na tela: vida, fome, sede e temperatura. Depois do traço, só o que estiver acontecendo:
    /// sangramento, infecção, peso... Uma linha fina mostra a stamina quando ela não está cheia.
    /// Os valores exatos ficam no inventário. Quem cria este objeto é a VitalsHud, então vale em todas as cenas.
    /// Sistemas novos entram implementando IStatusSource num componente do jogador.
    /// </summary>
    public sealed class StatusHud : MonoBehaviour
    {
        private const float Spacing = 66f;
        private const float IconTop = 18f;
        private const float FixedWidth = Spacing * 3f + HudIcon.Size;
        private const float ProblemsLeft = Spacing * 4f;
        private const float WetVisibleAt = 0.1f;

        private static readonly Color ColdColor = new Color(0.56f, 0.8f, 1f);

        private readonly List<StatusEntry> _entries = new List<StatusEntry>();
        private readonly List<HudIcon> _problems = new List<HudIcon>();
        private readonly Dictionary<StatusKind, Sprite> _icons = new Dictionary<StatusKind, Sprite>();
        private readonly TrendTracker _healthTrend = new TrendTracker();
        private readonly TrendTracker _hungerTrend = new TrendTracker();
        private readonly TrendTracker _thirstTrend = new TrendTracker();

        private CanvasGroup _group;
        private HudIcon _health;
        private HudIcon _hunger;
        private HudIcon _thirst;
        private HudIcon _heat;
        private Image _separator;
        private Image _staminaBack;
        private Image _staminaFill;

        private PlayerVitals _vitals;
        private PlayerMotor _motor;
        private PlayerInventory _inventory;
        private PlayerDisease _disease;
        private PlayerTemperature _temperature;
        private IStatusSource[] _sources = System.Array.Empty<IStatusSource>();

        /// <summary>A HUD desta máquina (null fora das cenas de jogo).</summary>
        public static StatusHud Instance { get; private set; }

        /// <summary>O que está afetando o jogador agora, para o inventário mostrar com os números.</summary>
        public IReadOnlyList<StatusEntry> Problems => _entries;

        public static StatusHud Create(Transform canvas, int siblingIndex)
        {
            RectTransform rt = UiFactory.Rect("HUD_Status", canvas, Vector2.zero, Vector2.zero);
            UiFactory.Anchor(rt, Vector2.zero, new Vector2(1200f, 90f), new Vector2(40f, 14f));
            rt.SetSiblingIndex(siblingIndex);
            return rt.gameObject.AddComponent<StatusHud>();
        }

        private void Awake()
        {
            Instance = this;
            _group = gameObject.AddComponent<CanvasGroup>();
            _staminaBack = UiFactory.Image("Stamina_Fundo", transform, Vector2.zero, new Vector2(FixedWidth, 4f), new Color(0f, 0f, 0f, 0.55f));
            _staminaFill = UiFactory.Image("Stamina", transform, Vector2.zero, new Vector2(FixedWidth, 4f), HudRules.White);
            _health = new HudIcon("Vida", transform, new Vector2(0f, IconTop));
            _hunger = new HudIcon("Fome", transform, new Vector2(Spacing, IconTop));
            _thirst = new HudIcon("Sede", transform, new Vector2(Spacing * 2f, IconTop));
            _heat = new HudIcon("Temperatura", transform, new Vector2(Spacing * 3f, IconTop));
            _separator = UiFactory.Image("Traco", transform, new Vector2((FixedWidth + ProblemsLeft) * 0.5f - 1f, IconTop + 4f), new Vector2(2f, 34f), new Color(1f, 1f, 1f, 0.35f));
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_vitals != PlayerVitals.Local)
                Bind(PlayerVitals.Local);

            _entries.Clear();
            bool visible = _vitals != null && _vitals.Settings != null && !_vitals.IsDead;
            _group.alpha = visible ? 1f : 0f;
            if (!visible)
            {
                ClearTrends();
                return;
            }

            VitalsSettings s = _vitals.Settings;
            ShowNeed(_health, StatusKind.Vida, _vitals.Health / _vitals.MaxHealth, _healthTrend);
            ShowNeed(_hunger, StatusKind.Fome, _vitals.Hunger / s.maxHunger, _hungerTrend);
            ShowNeed(_thirst, StatusKind.Sede, _vitals.Thirst / s.maxThirst, _thirstTrend);
            ShowTemperature();
            ShowStamina();
            ShowProblems();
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
            ClearTrends();
        }

        private void ClearTrends()
        {
            _healthTrend.Clear();
            _hungerTrend.Clear();
            _thirstTrend.Clear();
        }

        // ------------------------------------------------------------------ Fixos

        private void ShowNeed(HudIcon icon, StatusKind kind, float fraction, TrendTracker trend)
        {
            trend.Add(Time.time, fraction);
            icon.Show(IconOf(kind), fraction, HudRules.FillColor(fraction), HudRules.IsCritical(fraction),
                -HudRules.LossArrows(trend.ChangePerSecond));
        }

        private void ShowTemperature()
        {
            bool has = _temperature != null && _temperature.Settings != null;
            _heat.Visible = has;
            if (!has)
                return;

            StatusKind kind = StatusKind.Calor;
            Color color = HudRules.White;
            TemperatureStatus status = _temperature.Status;
            switch (status)
            {
                case TemperatureStatus.Frio: kind = StatusKind.Frio; color = ColdColor; break;
                case TemperatureStatus.Hipotermia: kind = StatusKind.Frio; color = HudRules.Red; break;
                case TemperatureStatus.Calor: color = HudRules.Yellow; break;
                case TemperatureStatus.Insolacao: color = HudRules.Red; break;
            }
            bool critical = status == TemperatureStatus.Hipotermia || status == TemperatureStatus.Insolacao;
            _heat.Show(IconOf(kind), 1f, color, critical,
                HudRules.TemperatureArrows(_temperature.Body, _temperature.RatePerMinute, _temperature.Settings));
        }

        private void ShowStamina()
        {
            float max = _motor != null && _motor.StaminaSettings != null ? StaminaLogic.Max(_motor.State.Stamina, _motor.StaminaSettings) : 0f;
            float fraction = max > 0f ? Mathf.Clamp01(_motor.State.Stamina.Current / max) : 1f;
            bool show = fraction < 0.995f;
            _staminaBack.enabled = _staminaFill.enabled = show;
            if (!show)
                return;
            _staminaFill.rectTransform.sizeDelta = new Vector2(FixedWidth * fraction, 4f);
            // Zerou: fica vermelha até dar para correr de novo.
            _staminaFill.color = _motor.State.Stamina.Exhausted ? HudRules.Red : HudRules.FillColor(fraction);
        }

        // ------------------------------------------------------------------ Só quando acontecem

        private void ShowProblems()
        {
            Collect();
            _separator.enabled = _entries.Count > 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (i == _problems.Count)
                    _problems.Add(new HudIcon($"Problema_{i + 1}", transform, new Vector2(ProblemsLeft + i * Spacing, IconTop)));
                StatusEntry e = _entries[i];
                _problems[i].Show(IconOf(e.Kind), 1f, StatusRules.ColorOf(e.Kind, e.Severity), e.Severity == StatusSeverity.Grave);
            }
            for (int i = _entries.Count; i < _problems.Count; i++)
                _problems[i].Visible = false;
        }

        private void Collect()
        {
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

            if (_temperature != null && _temperature.Settings != null && _temperature.Wetness >= WetVisibleAt)
                Add(StatusKind.Molhado, StatusSeverity.Leve, $"{_temperature.Wetness * 100f:0}%");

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

        private Sprite IconOf(StatusKind kind)
        {
            if (!_icons.TryGetValue(kind, out Sprite sprite))
                _icons[kind] = sprite = Resources.Load<Sprite>(StatusRules.IconPath(kind));
            return sprite;
        }
    }
}
