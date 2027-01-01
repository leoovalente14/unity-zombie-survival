using UnityEngine;
using ZombieSurvival.Diseases;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Avisos de doença (apresentação pura): mordida infectou, passou mal, remédio curou, piorou de estágio.
    /// O ícone aparece na StatusHud e a porcentagem no inventário.
    /// </summary>
    public sealed class DiseaseHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 5f;

        private InfectionStage _lastInfection;
        private PoisonStage _lastPoison;
        private PlayerDisease _bound;

        private void OnEnable() => PlayerDisease.Notice += ShowNotice;
        private void OnDisable() => PlayerDisease.Notice -= ShowNotice;

        private void Update()
        {
            PlayerDisease d = PlayerDisease.Local;
            if (d == null || d.Settings == null)
            {
                _bound = null;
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
        }

        private void ShowNotice(string message)
        {
            bool good = message.Contains("CURADA") || message.Contains("caiu") || message.Contains("tomado");
            NoticeHud.Show(message, good ? NoticeHud.Good : NoticeHud.Bad, noticeSeconds);
        }
    }
}
