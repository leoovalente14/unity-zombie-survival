using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.World;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Relógio no topo da tela ("Dia 2 · 06:30 · Manhã") e aviso quando anoitece/amanhece.
    /// Apresentação pura: só lê o DayNightCycle da cena. No futuro pode exigir um relógio no inventário.
    /// </summary>
    public sealed class ClockHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 4f;

        private Text _clock;
        private Text _notice;
        private float _noticeTimer;

        private void Awake()
        {
            _clock = UiFactory.Text("Relogio", transform, Vector2.zero, Vector2.zero, 24, TextAnchor.UpperCenter);
            UiFactory.Anchor(_clock.rectTransform, new Vector2(0.5f, 1f), new Vector2(700f, 36f), new Vector2(0f, -56f));

            _notice = UiFactory.Text("Aviso_DiaNoite", transform, Vector2.zero, Vector2.zero, 22, TextAnchor.UpperCenter, new Color(0.75f, 0.85f, 1f));
            UiFactory.Anchor(_notice.rectTransform, new Vector2(0.5f, 1f), new Vector2(900f, 36f), new Vector2(0f, -92f));
        }

        private void OnEnable() => DayNightCycle.NightChanged += OnNightChanged;

        private void OnDisable() => DayNightCycle.NightChanged -= OnNightChanged;

        private void OnNightChanged(bool night)
        {
            _notice.text = night
                ? "Anoiteceu. Os zumbis enxergam menos, mas correm mais rápido."
                : "Amanheceu.";
            _noticeTimer = noticeSeconds;
        }

        private void Update()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            if (cycle == null || cycle.Settings == null)
            {
                _clock.text = string.Empty;
                _notice.text = string.Empty;
                return;
            }

            string text = $"{DayNightLogic.FormatClock(cycle.TotalHours)}  ·  {DayNightLogic.PhaseName(cycle.Phase)}";
            if (cycle.Speed > 1f)
                text += $"  <color=#ffd060>(tempo x{cycle.Speed:0})</color>";
            _clock.text = text;

            if (_noticeTimer > 0f)
            {
                _noticeTimer -= Time.deltaTime;
                if (_noticeTimer <= 0f)
                    _notice.text = string.Empty;
            }
        }
    }
}
