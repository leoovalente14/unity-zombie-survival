using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Temperature;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Temperatura na HUD (apresentação pura), logo acima das barras de vida/fome/sede/stamina:
    /// "Corpo 36,4 °C (esfriando) · COM FRIO" e, embaixo, a sensação térmica e o que está influenciando.
    /// Também avisa no meio da tela quando o estado muda (com frio, hipotermia...).
    /// </summary>
    public sealed class TemperatureHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 4f;

        private Text _body;
        private Text _details;
        private Text _notice;
        private float _noticeTimer;
        private TemperatureStatus _lastStatus;
        private PlayerTemperature _bound;

        private void Awake()
        {
            _body = UiFactory.Text("Temperatura_Corpo", transform, Vector2.zero, Vector2.zero, 20, TextAnchor.LowerLeft);
            UiFactory.Anchor(_body.rectTransform, Vector2.zero, new Vector2(700f, 28f), new Vector2(24f, 190f));
            _body.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            _details = UiFactory.Text("Temperatura_Detalhes", transform, Vector2.zero, Vector2.zero, 15, TextAnchor.LowerLeft, new Color(0.88f, 0.88f, 0.88f));
            UiFactory.Anchor(_details.rectTransform, Vector2.zero, new Vector2(900f, 24f), new Vector2(24f, 164f));
            _details.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            _notice = UiFactory.Text("Aviso_Temperatura", transform, Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter);
            UiFactory.Center(_notice.rectTransform, new Vector2(1000f, 40f), new Vector2(0f, 230f));
            _notice.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        private void Update()
        {
            PlayerTemperature t = PlayerTemperature.Local;
            if (t == null || t.Settings == null)
            {
                _body.text = _details.text = _notice.text = string.Empty;
                _bound = null;
                return;
            }

            TemperatureStatus status = t.Status;
            if (_bound != t)
            {
                _bound = t;
                _lastStatus = status;
            }
            else if (status != _lastStatus)
            {
                ShowNotice(status, _lastStatus);
                _lastStatus = status;
            }

            string trend = t.RatePerMinute < -0.05f ? "  <color=#8fc8ff>(esfriando)</color>"
                : t.RatePerMinute > 0.05f ? "  <color=#ffb070>(esquentando)</color>"
                : string.Empty;
            string state = status == TemperatureStatus.Normal ? string.Empty : $"  ·  <color={StatusColor(status)}><b>{TemperatureLogic.StatusName(status)}</b></color>";
            _body.text = $"Corpo <color={BodyColor(t.Body, t.Settings)}>{t.Body:0.0} °C</color>{trend}{state}";

            string details = $"Sensação {t.Felt:0} °C  (ar {t.Air:0} °C)";
            if (t.Sheltered) details += "  ·  abrigado";
            if (t.NearFire) details += "  ·  <color=#ffb060>perto do fogo</color>";
            if (t.InWater) details += "  ·  <color=#7fb8ff>na água</color>";
            if (t.Wetness > 0.01f) details += $"  ·  <color=#7fb8ff>molhado {t.Wetness * 100f:0}%</color>";
            if (t.Insulation > 0.01f) details += $"  ·  roupas +{t.Insulation:0} °C";
            _details.text = details;

            if (_noticeTimer > 0f)
            {
                _noticeTimer -= Time.deltaTime;
                if (_noticeTimer <= 0f)
                    _notice.text = string.Empty;
            }
        }

        private void ShowNotice(TemperatureStatus now, TemperatureStatus before)
        {
            string text;
            switch (now)
            {
                case TemperatureStatus.Frio: text = before == TemperatureStatus.Hipotermia ? "Está se aquecendo, mas ainda com frio." : "Você está com frio: correr cansa mais. Procure abrigo, fogo ou roupas."; break;
                case TemperatureStatus.Hipotermia: text = "HIPOTERMIA! Você está perdendo vida. Aqueça-se!"; break;
                case TemperatureStatus.Calor: text = before == TemperatureStatus.Insolacao ? "Está se refrescando, mas ainda com calor." : "Você está com calor: a sede aumenta. Procure sombra."; break;
                case TemperatureStatus.Insolacao: text = "INSOLAÇÃO! Você está perdendo vida. Saia do calor!"; break;
                default: text = "Temperatura do corpo normal."; break;
            }
            _notice.text = text;
            _notice.color = now == TemperatureStatus.Normal ? new Color(0.7f, 1f, 0.7f) : HexColor(StatusColor(now));
            _noticeTimer = noticeSeconds;
        }

        private static string StatusColor(TemperatureStatus s)
        {
            switch (s)
            {
                case TemperatureStatus.Frio: return "#8fc8ff";
                case TemperatureStatus.Hipotermia: return "#5f9dff";
                case TemperatureStatus.Calor: return "#ffb070";
                case TemperatureStatus.Insolacao: return "#ff6a50";
                default: return "#ffffff";
            }
        }

        private static string BodyColor(float body, TemperatureSettings s) =>
            StatusColor(TemperatureLogic.Status(body, s));

        private static Color HexColor(string hex) => ColorUtility.TryParseHtmlString(hex, out Color c) ? c : Color.white;
    }
}
