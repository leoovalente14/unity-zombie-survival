using UnityEngine;

namespace ZombieSurvival.Temperature
{
    /// <summary>
    /// Números da temperatura (dados, não lógica). Ajuste no Inspector: Data/TemperatureSettings.asset.
    ///
    /// Como funciona, em resumo:
    /// 1. O AR tem uma temperatura que muda com o horário (mais frio de madrugada, mais quente à tarde).
    /// 2. A SENSAÇÃO TÉRMICA é o ar mais/menos o que está em volta: abrigo, fogueira, água, roupa molhada, correr, roupas.
    /// 3. O CORPO (37 °C) esfria se a sensação está abaixo da faixa de conforto e esquenta se está acima.
    /// 4. Corpo frio: stamina gasta mais; hipotermia: perde vida. Corpo quente: mais sede; insolação: perde vida.
    /// </summary>
    [CreateAssetMenu(fileName = "TemperatureSettings", menuName = "Zombie Survival/Temperature Settings")]
    public sealed class TemperatureSettings : ScriptableObject
    {
        [Header("Temperatura do ar (°C) ao longo do dia")]
        [Tooltip("Temperatura mais baixa do dia (de madrugada).")]
        public float airMin = 4f;
        [Tooltip("Temperatura mais alta do dia (à tarde).")]
        public float airMax = 24f;
        [Tooltip("Hora mais fria (0 a 24).")]
        [Range(0f, 24f)] public float coldestHour = 5f;
        [Tooltip("Hora mais quente (0 a 24).")]
        [Range(0f, 24f)] public float hottestHour = 15f;
        [Tooltip("Temperatura do ar em cenas sem ciclo de dia e noite.")]
        public float airWithoutDayNight = 20f;

        [Header("Conforto (sensação térmica, °C)")]
        [Tooltip("Abaixo disto o corpo começa a esfriar.")]
        public float comfortMin = 15f;
        [Tooltip("Acima disto o corpo começa a esquentar.")]
        public float comfortMax = 28f;

        [Header("O que muda a sensação térmica (°C)")]
        [Tooltip("Abrigo (dentro de casa): aproxima a sensação do conforto em até este tanto (protege do frio e do sol).")]
        [Min(0f)] public float shelterBonus = 7f;
        [Tooltip("Correndo, o corpo produz calor.")]
        [Min(0f)] public float runningBonus = 3f;
        [Tooltip("Totalmente molhado, a sensação cai este tanto.")]
        [Min(0f)] public float wetPenalty = 10f;
        [Tooltip("Totalmente molhado, as roupas esquentam só esta fração (0,5 = metade).")]
        [Range(0f, 1f)] public float wetClothingEfficiency = 0.5f;
        [Tooltip("No calor, cada °C de agasalho esquenta só esta fração (roupa quente no sol incomoda um pouco).")]
        [Range(0f, 1f)] public float clothingHeatFactor = 0.25f;

        [Header("Molhado")]
        [Tooltip("Quanto molha por segundo dentro da água (1 = encharcado em 1 segundo).")]
        [Min(0f)] public float wetPerSecondInWater = 0.5f;
        [Tooltip("Minutos para secar totalmente, sem fogueira.")]
        [Min(0.1f)] public float dryMinutes = 5f;
        [Tooltip("Perto de uma fogueira, seca esta quantidade de vezes mais rápido.")]
        [Min(1f)] public float dryNearFireMultiplier = 4f;
        [Tooltip("Calor mínimo de fogueira (°C) para contar como 'perto do fogo'.")]
        [Min(0f)] public float nearFireHeat = 4f;

        [Header("Refeição quente (Sistema 20)")]
        [Tooltip("Quantos °C a mais contra o frio enquanto dura o efeito (como uma roupa). Os minutos ficam em cada comida.")]
        [Min(0f)] public float mealWarmth = 6f;

        [Header("Corpo (°C)")]
        public float bodyNormal = 37f;
        [Tooltip("Quantos °C por minuto o corpo esfria para cada °C de sensação abaixo do conforto.")]
        [Min(0f)] public float coolingPerMinutePerDegree = 0.05f;
        [Tooltip("Quantos °C por minuto o corpo esquenta para cada °C de sensação acima do conforto.")]
        [Min(0f)] public float heatingPerMinutePerDegree = 0.05f;
        [Tooltip("Dentro do conforto, quantos °C por minuto o corpo volta ao normal.")]
        [Min(0f)] public float recoveryPerMinute = 0.6f;
        public float bodyMin = 31f;
        public float bodyMax = 42f;

        [Header("Limites e efeitos")]
        [Tooltip("Abaixo disto: FRIO (stamina gasta mais).")]
        public float coldBelow = 36f;
        [Tooltip("Abaixo disto: HIPOTERMIA (perde vida).")]
        public float hypothermiaBelow = 35f;
        [Tooltip("Acima disto: CALOR (mais sede).")]
        public float hotAbove = 37.8f;
        [Tooltip("Acima disto: INSOLAÇÃO (perde vida).")]
        public float heatstrokeAbove = 39f;
        [Min(1f)] public float coldStaminaCost = 1.3f;
        [Min(1f)] public float hypothermiaStaminaCost = 1.6f;
        [Min(1f)] public float hotThirstMultiplier = 1.6f;
        [Min(1f)] public float heatstrokeThirstMultiplier = 2.5f;
        [Tooltip("Dano por segundo assim que entra em hipotermia/insolação.")]
        [Min(0f)] public float damagePerSecond = 0.4f;
        [Tooltip("Dano extra por segundo para cada °C além do limite.")]
        [Min(0f)] public float extraDamagePerDegree = 0.4f;

        public float ComfortMid => (comfortMin + comfortMax) * 0.5f;
    }
}
