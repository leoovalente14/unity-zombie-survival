using UnityEngine;

namespace ZombieSurvival.Vitals
{
    /// <summary>
    /// Números de vida, fome e sede (dados, não lógica). Ajuste no Inspector: Data/VitalsSettings.asset.
    /// Fome e sede vão de 0 (vazio, passando mal) até o máximo (satisfeito).
    /// </summary>
    [CreateAssetMenu(fileName = "VitalsSettings", menuName = "Zombie Survival/Vitals Settings")]
    public sealed class VitalsSettings : ScriptableObject
    {
        [Header("Máximos")]
        [Min(1f)] public float maxHealth = 100f;
        [Min(1f)] public float maxHunger = 100f;
        [Min(1f)] public float maxThirst = 100f;

        [Header("Fome e sede (quanto cai por minuto)")]
        [Tooltip("2 por minuto = de cheio a vazio em ~50 minutos.")]
        [Min(0f)] public float hungerPerMinute = 2f;
        [Tooltip("3 por minuto = de cheio a vazio em ~33 minutos (sede cai mais rápido que a fome).")]
        [Min(0f)] public float thirstPerMinute = 3f;
        [Tooltip("Correndo, fome e sede caem esta quantidade de vezes mais rápido.")]
        [Min(1f)] public float runningDrainMultiplier = 2f;

        [Header("Passando fome / sede")]
        [Tooltip("Dano por segundo com a fome zerada.")]
        [Min(0f)] public float starvingDamagePerSecond = 0.5f;
        [Tooltip("Dano por segundo com a sede zerada.")]
        [Min(0f)] public float dehydrationDamagePerSecond = 1f;

        [Header("Regeneração de vida")]
        [Tooltip("Vida recuperada por segundo quando está bem alimentado e hidratado.")]
        [Min(0f)] public float healthRegenPerSecond = 0.5f;
        [Tooltip("Fome mínima (em %, 0 a 1) para regenerar vida.")]
        [Range(0f, 1f)] public float regenMinHunger = 0.6f;
        [Tooltip("Sede mínima (em %, 0 a 1) para regenerar vida.")]
        [Range(0f, 1f)] public float regenMinThirst = 0.6f;
        [Tooltip("Segundos sem levar dano antes de começar a regenerar.")]
        [Min(0f)] public float regenDelayAfterDamage = 10f;

        [Header("Testes")]
        [Tooltip("Permite os atalhos de teste (F1..F5). Desligue numa versão de verdade.")]
        public bool allowDebugCommands = true;
    }
}
