using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Diseases;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Avisos de doença no meio da tela (apresentação pura): mordida infectou, passou mal, remédio curou, piorou de estágio.
    /// A porcentagem e a gravidade aparecem nos ícones de status (StatusHud).
    /// </summary>
    public sealed class DiseaseHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 5f;

        private Text _notice;
        private float _noticeTimer;
        private InfectionStage _lastInfection;
        private PoisonStage _lastPoison;
        private PlayerDisease _bound;

        private void Awake()
        {
            _notice = UiFactory.Text("Aviso_Doencas", transform, Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter);
            UiFactory.Center(_notice.rectTransform, new Vector2(1000f, 40f), new Vector2(0f, 275f));
            _notice.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);
        }

        private void OnEnable() => PlayerDisease.Notice += ShowNotice;
        private void OnDisable() => PlayerDisease.Notice -= ShowNotice;

        private void Update()
        {
            PlayerDisease d = PlayerDisease.Local;
            if (d == null || d.Settings == null)
            {
                _bound = null;
                TickNotice();
                return;
            }

            InfectionStage inf = d.InfectionStage;
            PoisonStage poison = d.PoisonStage;
            if (_bound != d)
            {
                _bound = d;
                _lastInfection = inf;
                _lastPoison = poison;
            }
            else
            {
                // Só avisa quando PIORA de estágio (melhoras já vêm com o aviso do remédio).
                if (inf > _lastInfection && inf >= InfectionStage.Moderada)
                    ShowNotice(inf == InfectionStage.Grave ? "Infecção GRAVE! Você está perdendo vida. Tome antibiótico!"
                        : "A infecção piorou: sua vida parou de regenerar.");
                else if (poison > _lastPoison && poison == PoisonStage.Grave)
                    ShowNotice("Intoxicação GRAVE! Você está perdendo vida. Beba água e tome carvão ativado.");
                _lastInfection = inf;
                _lastPoison = poison;
            }

            TickNotice();
        }

        private void TickNotice()
        {
            if (_noticeTimer <= 0f)
                return;
            _noticeTimer -= Time.deltaTime;
            if (_noticeTimer <= 0f)
                _notice.text = string.Empty;
        }

        private void ShowNotice(string message)
        {
            _notice.text = message;
            bool good = message.Contains("CURADA") || message.Contains("caiu") || message.Contains("tomado");
            _notice.color = good ? new Color(0.7f, 1f, 0.7f) : new Color(1f, 0.55f, 0.45f);
            _noticeTimer = noticeSeconds;
        }
    }
}
