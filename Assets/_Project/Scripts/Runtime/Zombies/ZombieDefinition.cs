using UnityEngine;

namespace ZombieSurvival.Zombies
{
    /// <summary>
    /// Ficha de um tipo de zumbi (comum, corredor, brutamonte/chefe...). Dados, não lógica: Data/Zombies/*.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "Zombie", menuName = "Zombie Survival/Zombie")]
    public sealed class ZombieDefinition : ScriptableObject
    {
        public string displayName = "Zumbi";
        public Color color = new Color(0.35f, 0.6f, 0.3f);
        [Tooltip("Tamanho do corpo (1 = altura de uma pessoa).")]
        [Min(0.5f)] public float scale = 1f;
        [Tooltip("Chefe: mais vida/dano, aparece com nome na tela no futuro.")]
        public bool isBoss;

        [Header("Vida")]
        [Min(1f)] public float maxHealth = 100f;

        [Header("Movimento (m/s)")]
        [Min(0.1f)] public float walkSpeed = 0.6f;
        [Min(0.1f)] public float chaseSpeed = 4.2f;

        [Header("Sentidos")]
        [Tooltip("Até onde enxerga o jogador de pé.")]
        [Min(0f)] public float sightRange = 18f;
        [Tooltip("Ângulo de visão (graus). 120 = enxerga bem à frente, não atrás.")]
        [Range(10f, 360f)] public float fieldOfView = 120f;
        [Tooltip("Jogador agachado é visto só a esta fração da distância.")]
        [Range(0.1f, 1f)] public float crouchSightMultiplier = 0.5f;
        [Tooltip("Mais que 1 = escuta barulhos de mais longe.")]
        [Min(0f)] public float hearingMultiplier = 1f;
        [Tooltip("Mais perto que isto ele percebe o jogador mesmo de costas.")]
        [Min(0f)] public float closeAwarenessRange = 2.5f;

        [Header("Noite")]
        [Tooltip("À noite enxerga só esta fração da distância (escuro). 1 = igual ao dia.")]
        [Range(0.1f, 1f)] public float nightSightMultiplier = 0.6f;
        [Tooltip("À noite corre esta vez mais rápido ao perseguir. 1 = igual ao dia.")]
        [Range(0.5f, 2f)] public float nightChaseSpeedMultiplier = 1.15f;

        [Header("Grito")]
        [Tooltip("Segundos parado gritando quando vê o jogador, antes de correr atrás. 0 = não grita.")]
        [Min(0f)] public float screamSeconds = 1.6f;
        [Tooltip("Depois de gritar, só grita de novo depois deste tempo (s).")]
        [Min(0f)] public float screamCooldown = 12f;

        [Header("Ataque")]
        [Min(0.5f)] public float attackRange = 1.6f;
        [Min(0f)] public float attackDamage = 12f;
        [Tooltip("Segundos entre ataques.")]
        [Min(0.1f)] public float attackCooldown = 1.2f;

        [Header("Infecção (Sistema 11)")]
        [Tooltip("Chance (0 a 1) de cada golpe que acerta infectar o jogador.")]
        [Range(0f, 1f)] public float infectionChance = 0.3f;
        [Tooltip("Quanto de infecção (%) cada golpe infectado dá.")]
        [Min(0f)] public float infectionAmount = 20f;

        [Header("Sangramento (Sistema 12)")]
        [Tooltip("Chance (0 a 1) de cada golpe que acerta abrir um ferimento.")]
        [Range(0f, 1f)] public float bleedingChance = 0.35f;
        [Tooltip("Quanto de sangramento (%) o golpe dá. A partir de 50% é grave.")]
        [Min(0f)] public float bleedingAmount = 30f;

        [Header("Níveis (Sistema 15)")]
        [Tooltip("XP para quem der o último golpe.")]
        [Min(0f)] public float xpReward = 10f;

        [Header("Comportamento")]
        [Tooltip("Segundos que continua perseguindo depois de perder o jogador de vista.")]
        [Min(0f)] public float loseTargetSeconds = 4f;
        [Tooltip("Segundos procurando no lugar do barulho antes de desistir.")]
        [Min(0f)] public float searchSeconds = 5f;
        [Tooltip("Distância máxima que anda à toa a partir de onde nasceu.")]
        [Min(0f)] public float wanderRadius = 8f;
        [Min(0.5f)] public float wanderIntervalMin = 4f;
        [Min(0.5f)] public float wanderIntervalMax = 9f;
    }
}
