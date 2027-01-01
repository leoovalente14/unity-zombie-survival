using UnityEngine;
using ZombieSurvival.Temperature;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Avisa quando o estado da temperatura muda (com frio, hipotermia...). Apresentação pura.
    /// O ícone aparece na StatusHud e os graus no inventário.
    /// </summary>
    public sealed class TemperatureHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 4f;

        private TemperatureStatus _lastStatus;
        private PlayerTemperature _bound;

        private void Update()
        {
            PlayerTemperature t = PlayerTemperature.Local;
            if (t == null || t.Settings == null)
            {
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
            NoticeHud.Show(text, now == TemperatureStatus.Normal ? NoticeHud.Good : ColorOf(now), noticeSeconds);
        }

        private static Color ColorOf(TemperatureStatus s)
        {
            switch (s)
            {
                case TemperatureStatus.Frio: return new Color(0.56f, 0.78f, 1f);
                case TemperatureStatus.Calor: return new Color(1f, 0.69f, 0.44f);
                default: return NoticeHud.Bad;
            }
        }
    }
}
