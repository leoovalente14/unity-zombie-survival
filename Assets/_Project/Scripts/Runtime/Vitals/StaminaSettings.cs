using UnityEngine;

namespace ZombieSurvival.Vitals
{
    /// <summary>
    /// Números da stamina (dados, não lógica). Ajuste no Inspector: Data/StaminaSettings.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "StaminaSettings", menuName = "Zombie Survival/Stamina Settings")]
    public sealed class StaminaSettings : ScriptableObject
    {
        [Min(1f)] public float maxStamina = 100f;

        [Header("Gasto")]
        [Tooltip("Quanto a corrida gasta por segundo. Com 100 de stamina e 12/s, dá ~8 segundos de corrida.")]
        [Min(0f)] public float runCostPerSecond = 12f;
        [Tooltip("Quanto cada pulo gasta. Sem stamina suficiente, não pula.")]
        [Min(0f)] public float jumpCost = 8f;

        [Header("Recuperação")]
        [Tooltip("Quanto recupera por segundo quando não está correndo.")]
        [Min(0f)] public float regenPerSecond = 20f;
        [Tooltip("Segundos de espera depois de gastar stamina antes de começar a recuperar.")]
        [Min(0f)] public float regenDelay = 1f;

        [Header("Exaustão")]
        [Tooltip("Ao zerar a stamina, o jogador fica exausto e só volta a correr quando recuperar até este valor.")]
        [Min(0f)] public float recoverFromExhaustionAt = 30f;
    }
}
