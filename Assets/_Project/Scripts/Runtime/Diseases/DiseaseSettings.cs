using UnityEngine;

namespace ZombieSurvival.Diseases
{
    /// <summary>
    /// Números das doenças (dados, não lógica). Ajuste no Inspector: Data/DiseaseSettings.asset.
    ///
    /// Como funciona, em resumo:
    /// 1. INFECÇÃO (0 a 100%): vem da mordida/soco de zumbi (chance por golpe, no ZombieDefinition).
    ///    Ela NÃO passa sozinha: cresce devagar até você tomar antibiótico.
    ///    Leve = só aviso; Moderada = a vida não regenera; Grave = perde vida (cada vez mais rápido).
    /// 2. INTOXICAÇÃO (0 a 100%): vem de comida estragada e água suja (chance ao consumir, no item).
    ///    O corpo se recupera sozinho aos poucos; carvão ativado acelera.
    ///    Leve = fome e sede caem mais rápido e a vida não regenera; Grave = também perde vida.
    /// </summary>
    [CreateAssetMenu(fileName = "DiseaseSettings", menuName = "Zombie Survival/Disease Settings")]
    public sealed class DiseaseSettings : ScriptableObject
    {
        [Header("Infecção (%)")]
        [Tooltip("Quanto a infecção cresce por minuto enquanto não for tratada.")]
        [Min(0f)] public float infectionGrowthPerMinute = 1.5f;
        [Tooltip("A partir disto: infecção MODERADA (a vida para de regenerar).")]
        [Range(0f, 100f)] public float infectionModerateAt = 35f;
        [Tooltip("A partir disto: infecção GRAVE (perde vida).")]
        [Range(0f, 100f)] public float infectionSevereAt = 70f;
        [Tooltip("Dano por segundo assim que a infecção fica grave.")]
        [Min(0f)] public float infectionDamagePerSecond = 0.15f;
        [Tooltip("Dano por segundo com infecção em 100%.")]
        [Min(0f)] public float infectionMaxDamagePerSecond = 0.6f;
        [Tooltip("Depois de tomar antibiótico, a infecção fica parada (não cresce) por estes minutos.")]
        [Min(0f)] public float antibioticHoldMinutes = 4f;

        [Header("Intoxicação (%)")]
        [Tooltip("Quanto a intoxicação cai sozinha por minuto (o corpo se recupera).")]
        [Min(0f)] public float poisonRecoveryPerMinute = 5f;
        [Tooltip("A partir disto: intoxicação GRAVE (perde vida).")]
        [Range(0f, 100f)] public float poisonSevereAt = 60f;
        [Tooltip("Intoxicado, a fome cai esta quantidade de vezes mais rápido.")]
        [Min(1f)] public float poisonHungerMultiplier = 1.5f;
        [Tooltip("Intoxicado, a sede cai esta quantidade de vezes mais rápido (vômito, diarreia).")]
        [Min(1f)] public float poisonThirstMultiplier = 2f;
        [Tooltip("Dano por segundo com intoxicação grave.")]
        [Min(0f)] public float poisonDamagePerSecond = 0.3f;

        public const float Max = 100f;
    }
}
