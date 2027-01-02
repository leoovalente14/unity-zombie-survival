using UnityEngine;

namespace ZombieSurvival.Progression
{
    /// <summary>
    /// Números dos níveis (dados, não lógica). Ajuste no Inspector: Data/ProgressionSettings.asset.
    /// O XP por matar fica na ficha de cada zumbi (ZombieDefinition.xpReward).
    /// </summary>
    [CreateAssetMenu(fileName = "ProgressionSettings", menuName = "Zombie Survival/Progression Settings")]
    public sealed class ProgressionSettings : ScriptableObject
    {
        [Header("Ganhar XP")]
        [Tooltip("XP por minuto vivo.")]
        [Min(0f)] public float xpPerMinuteAlive = 10f;
        [Tooltip("XP por item fabricado.")]
        [Min(0f)] public float xpPerCraft = 2f;

        [Header("Níveis (cada nível dá 1 ponto)")]
        [Min(2)] public int maxLevel = 20;
        [Tooltip("XP para ir do nível 1 ao 2.")]
        [Min(1f)] public float firstLevelXp = 50f;
        [Tooltip("Quanto cada nível seguinte pede a mais que o anterior.")]
        [Min(0f)] public float extraXpPerLevel = 25f;

        [Header("Morte")]
        [Tooltip("Fração do nível perdida ao morrer (0.6 = 60%). O nível 1 nunca se perde.")]
        [Range(0f, 1f)] public float deathLevelLoss = 0.6f;

        [Header("Pontos")]
        [Tooltip("Quantos pontos cabem em cada atributo ou habilidade.")]
        [Range(1, 15)] public int maxRank = 5;
        [Tooltip("Vitalidade: vida máxima por ponto.")]
        [Min(0f)] public float healthPerRank = 10f;
        [Tooltip("Fôlego: stamina máxima por ponto.")]
        [Min(0f)] public float staminaPerRank = 10f;
        [Tooltip("Força: kg a mais por ponto (em todos os limites de peso).")]
        [Min(0f)] public float carryPerRank = 4f;
        [Tooltip("Mira: fração a menos de recuo e espalhamento por ponto.")]
        [Range(0f, 0.2f)] public float aimPerRank = 0.08f;
        [Tooltip("Artesanato: fração a menos de tempo para fabricar por ponto.")]
        [Range(0f, 0.2f)] public float craftPerRank = 0.1f;
        [Tooltip("Cozinha: fração a mais de fome e sede que as refeições quentes matam, por ponto.")]
        [Range(0f, 0.3f)] public float cookPerRank = 0.1f;
    }
}
