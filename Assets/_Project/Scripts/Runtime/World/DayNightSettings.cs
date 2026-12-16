using UnityEngine;

namespace ZombieSurvival.World
{
    /// <summary>
    /// Ficha do ciclo de dia e noite (Data/DayNightSettings.asset). Dados, não lógica.
    /// O dia e a noite têm durações reais separadas, para a noite poder passar mais rápido.
    /// </summary>
    [CreateAssetMenu(fileName = "DayNightSettings", menuName = "Zombie Survival/Day Night Settings")]
    public sealed class DayNightSettings : ScriptableObject
    {
        [Header("Duração (minutos reais)")]
        [Tooltip("Quanto tempo real dura o dia (do nascer ao pôr do sol).")]
        [Min(0.1f)] public float dayRealMinutes = 20f;
        [Tooltip("Quanto tempo real dura a noite (do pôr ao nascer do sol).")]
        [Min(0.1f)] public float nightRealMinutes = 8f;

        [Header("Horário do jogo (0 a 24)")]
        [Tooltip("Hora em que um mundo novo começa.")]
        [Range(0f, 24f)] public float startHour = 7f;
        [Range(0f, 24f)] public float sunriseHour = 6f;
        [Range(0f, 24f)] public float sunsetHour = 19f;
        [Tooltip("Horas de transição (amanhecer/entardecer), centradas no nascer/pôr do sol.")]
        [Range(0.1f, 4f)] public float twilightHours = 1.5f;

        [Header("Sol e lua")]
        [Range(10f, 90f)] public float sunMaxElevation = 60f;
        [Tooltip("Gira o caminho do sol no céu (0 = nasce no leste, +X).")]
        public float sunPathYaw = 20f;
        [Min(0f)] public float sunIntensity = 1.2f;
        public Color sunNoonColor = new Color(1f, 0.96f, 0.88f);
        public Color sunHorizonColor = new Color(1f, 0.55f, 0.3f);
        [Range(10f, 90f)] public float moonMaxElevation = 50f;
        [Min(0f)] public float moonIntensity = 0.35f;
        public Color moonColor = new Color(0.55f, 0.65f, 0.95f);

        [Header("Luz ambiente")]
        public Color ambientDay = new Color(0.52f, 0.55f, 0.6f);
        public Color ambientTwilight = new Color(0.5f, 0.36f, 0.32f);
        public Color ambientNight = new Color(0.07f, 0.09f, 0.15f);

        [Header("Neblina")]
        public bool fog = true;
        public Color fogDay = new Color(0.68f, 0.75f, 0.82f);
        public Color fogTwilight = new Color(0.62f, 0.45f, 0.38f);
        public Color fogNight = new Color(0.02f, 0.03f, 0.06f);
        [Min(0f)] public float fogDensityDay = 0.004f;
        [Min(0f)] public float fogDensityNight = 0.015f;

        [Header("Céu")]
        [Min(0f)] public float skyExposureDay = 1.3f;
        [Min(0f)] public float skyExposureNight = 0.25f;

        [Header("Testes")]
        [Tooltip("Velocidade do tempo com o atalho T.")]
        [Min(1f)] public float debugFastMultiplier = 30f;
        [Tooltip("O atalho N pula para este tanto de horas antes do próximo amanhecer/anoitecer.")]
        [Min(0f)] public float debugSkipLeadHours = 0.75f;

        /// <summary>Horas de jogo com sol (nascer -> pôr).</summary>
        public float DayHours => Mathf.Clamp(sunsetHour - sunriseHour, 0.5f, 23.5f);

        /// <summary>Horas de jogo sem sol (pôr -> nascer).</summary>
        public float NightHours => 24f - DayHours;
    }
}
