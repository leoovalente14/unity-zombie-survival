using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Diseases;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Doenças na HUD (apresentação pura), acima da temperatura:
    /// "Infecção 42% (moderada) · Intoxicação 20% (leve)". Fica vazio quando o jogador está saudável.
    /// Também avisa no meio da tela quando algo acontece (mordida infectou, passou mal, remédio curou, piorou de estágio).
    /// </summary>
    public sealed class DiseaseHud : MonoBehaviour
    {
        [Min(0f)] [SerializeField] private float noticeSeconds = 5f;

        private Text _line;
        private Text _notice;
        private float _noticeTimer;
        private InfectionStage _lastInfection;
        private PoisonStage _lastPoison;
        private PlayerDisease _bound;

        private void Awake()
        {
            _line = UiFactory.Text("Doencas", transform, Vector2.zero, Vector2.zero, 18, TextAnchor.LowerLeft);
            UiFactory.Anchor(_line.rectTransform, Vector2.zero, new Vector2(900f, 26f), new Vector2(24f, 218f));
            _line.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.8f);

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
                _line.text = string.Empty;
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

            string text = string.Empty;
            if (inf != InfectionStage.Nenhuma)
            {
                text = $"<color={InfectionColor(inf)}>Infecção {d.Infection:0}% ({DiseaseLogic.StageName(inf)})</color>";
                if (d.InfectionHoldSeconds > 0.5f)
                    text += $" <color=#9fe0a0>parada {Mathf.CeilToInt(d.InfectionHoldSeconds / 60f)} min</color>";
            }
            if (poison != PoisonStage.Nenhuma)
            {
                if (text.Length > 0) text += "  ·  ";
                text += $"<color={PoisonColor(poison)}>Intoxicação {d.Poison:0}% ({DiseaseLogic.StageName(poison)})</color>";
            }
            _line.text = text;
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

        private static string InfectionColor(InfectionStage s)
        {
            switch (s)
            {
                case InfectionStage.Leve: return "#d8e070";
                case InfectionStage.Moderada: return "#f0a040";
                default: return "#ff5a4a";
            }
        }

        private static string PoisonColor(PoisonStage s) => s == PoisonStage.Grave ? "#ff5a4a" : "#c0d060";
    }
}
