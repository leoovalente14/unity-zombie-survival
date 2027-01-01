using UnityEngine;

namespace ZombieSurvival.Bleeding
{
    /// <summary>
    /// Números do sangramento (dados, não lógica). Ajuste no Inspector: Data/BleedingSettings.asset.
    ///
    /// Como funciona, em resumo:
    /// 1. Golpe de zumbi pode fazer SANGRAR (chance e quantidade ficam no ZombieDefinition).
    ///    Sangrando, a vida cai e não regenera. Sangramento LEVE estanca sozinho, devagar; GRAVE não.
    /// 2. BANDAGEM (limpa ou suja) estanca na hora e é gasta. A SUJA pode causar INFECÇÃO (Sistema 11).
    /// 3. Bandagens são achadas limpas ou sujas. Depois de limpa, não suja de novo.
    /// 4. Kit médico também estanca.
    /// </summary>
    [CreateAssetMenu(fileName = "BleedingSettings", menuName = "Zombie Survival/Bleeding Settings")]
    public sealed class BleedingSettings : ScriptableObject
    {
        [Header("Sangramento (%)")]
        [Tooltip("A partir disto: sangramento GRAVE (não estanca sozinho).")]
        [Range(0f, 100f)] public float severeAt = 50f;
        [Tooltip("Vida perdida por segundo com sangramento leve.")]
        [Min(0f)] public float lightDamagePerSecond = 0.25f;
        [Tooltip("Vida perdida por segundo com sangramento grave.")]
        [Min(0f)] public float severeDamagePerSecond = 0.8f;
        [Tooltip("Quanto o sangramento LEVE diminui sozinho por minuto.")]
        [Min(0f)] public float clotPerMinute = 15f;

        [Header("Bandagem suja")]
        [Tooltip("Chance (0 a 1) de infectar ao usar uma bandagem suja.")]
        [Range(0f, 1f)] public float dirtyInfectionChance = 0.6f;
        [Tooltip("Infecção (%) que ela dá, se o sorteio acontecer.")]
        [Min(0f)] public float dirtyInfectionAmount = 15f;

        public const float Max = 100f;
    }
}
