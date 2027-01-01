using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Bleeding
{
    /// <summary>
    /// Números do sangramento (dados, não lógica). Ajuste no Inspector: Data/BleedingSettings.asset.
    ///
    /// Como funciona, em resumo:
    /// 1. Golpe de zumbi pode abrir um FERIMENTO que sangra (chance e quantidade ficam no ZombieDefinition).
    ///    Sangrando, a vida cai e não regenera. Sangramento LEVE estanca sozinho, devagar; GRAVE não.
    /// 2. BANDAGEM estanca na hora e fica no ferimento até ele fechar.
    /// 3. A bandagem SUJA com o tempo. Suja no ferimento, de tempos em tempos pode causar INFECÇÃO (Sistema 11).
    ///    Troque por uma limpa; a suja volta para o inventário e pode ser lavada com uma garrafa de água limpa.
    /// 4. Usar uma bandagem já suja também estanca, mas com risco de infecção na hora.
    /// 5. Kit médico fecha o ferimento de vez.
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

        [Header("Bandagem")]
        [Tooltip("Segundos com bandagem até o ferimento fechar.")]
        [Min(1f)] public float healSeconds = 300f;
        [Tooltip("Segundos até a bandagem do ferimento ficar suja.")]
        [Min(1f)] public float cleanSeconds = 180f;
        [Tooltip("Item devolvido quando a bandagem sai do ferimento (bandagem suja).")]
        public ItemDefinition dirtyBandage;

        [Header("Infecção por bandagem suja")]
        [Tooltip("Chance (0 a 1) de infectar ao COLOCAR uma bandagem suja.")]
        [Range(0f, 1f)] public float dirtyApplyChance = 0.6f;
        [Tooltip("Infecção (%) ao colocar uma bandagem suja, se o sorteio acontecer.")]
        [Min(0f)] public float dirtyApplyInfection = 15f;
        [Tooltip("Com a bandagem suja no ferimento, sorteia a infecção a cada estes segundos.")]
        [Min(1f)] public float dirtyCheckSeconds = 30f;
        [Tooltip("Chance (0 a 1) de infectar em cada um desses sorteios.")]
        [Range(0f, 1f)] public float dirtyWearChance = 0.35f;
        [Tooltip("Infecção (%) de cada sorteio que acontece.")]
        [Min(0f)] public float dirtyWearInfection = 8f;

        public const float Max = 100f;
    }
}
