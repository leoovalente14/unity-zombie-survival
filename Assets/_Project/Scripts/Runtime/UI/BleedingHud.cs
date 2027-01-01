using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Bleeding;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Sangramento na HUD (apresentação pura), acima das doenças: "Sangrando 40% (leve)" ou
    /// "Bandagem limpa · suja em 2:10 · fecha em 4:10". Fica vazio sem ferimento.
    /// Provisório: os ícones de status vão substituir estes textos.
    /// </summary>
    public sealed class BleedingHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 5f;

        private Text _line;
        private Text _notice;
        private float _noticeTimer;

        private void Awake()
        {
            _line = UiFactory.Text("Sangramento", transform, Vector2.zero, Vector2.zero, 18, TextAnchor.LowerLeft);
            UiFactory.Anchor(_line.rectTransform, Vector2.zero, new Vector2(900f, 26f), new Vector2(24f, 246f));
            _line.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            _notice = UiFactory.Text("Aviso_Sangramento", transform, Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter);
            UiFactory.Center(_notice.rectTransform, new Vector2(1000f, 40f), new Vector2(0f, 320f));
            _notice.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        private void OnEnable() => PlayerBleeding.Notice += ShowNotice;
        private void OnDisable() => PlayerBleeding.Notice -= ShowNotice;

        private void Update()
        {
            PlayerBleeding b = PlayerBleeding.Local;
            _line.text = b != null && b.Settings != null ? Describe(b) : string.Empty;

            if (_noticeTimer <= 0f)
                return;
            _noticeTimer -= Time.deltaTime;
            if (_noticeTimer <= 0f)
                _notice.text = string.Empty;
        }

        private static string Describe(PlayerBleeding b)
        {
            switch (b.Bandage)
            {
                case BandageStatus.Limpa:
                    return $"<color=#9fe0a0>Bandagem limpa</color>  ·  suja em {Clock(b.CleanSeconds)}  ·  ferimento fecha em {Clock(b.HealSeconds)}";
                case BandageStatus.Suja:
                    return $"<color=#f0a040>Bandagem SUJA: risco de infecção</color>  ·  ferimento fecha em {Clock(b.HealSeconds)}";
            }
            switch (b.Stage)
            {
                case BleedingStage.Leve: return $"<color=#ff8a70>Sangrando {Mathf.CeilToInt(b.Bleeding)}% (leve)</color>";
                case BleedingStage.Grave: return $"<color=#ff4030><b>Sangrando {Mathf.CeilToInt(b.Bleeding)}% (GRAVE)</b></color>";
                default: return string.Empty;
            }
        }

        private static string Clock(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return $"{s / 60}:{s % 60:00}";
        }

        private void ShowNotice(string message, bool good)
        {
            _notice.text = message;
            _notice.color = good ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.45f, 0.4f);
            _noticeTimer = noticeSeconds;
        }
    }
}
