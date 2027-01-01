using System;
using UnityEngine;

namespace ZombieSurvival.Firearms
{
    public enum FireMode : byte
    {
        /// <summary>Um tiro por clique.</summary>
        Semi,
        /// <summary>Atira enquanto o botão estiver apertado.</summary>
        Auto,
    }

    /// <summary>Números de uma arma de fogo. Fica dentro da ficha do item (ItemDefinition), ajustável no Inspector.</summary>
    [Serializable]
    public sealed class FirearmStats
    {
        [Header("Pente e cadência")]
        [Tooltip("Balas no pente. 0 = arma ainda não configurada (não atira).")]
        [Min(0)] public int magazineSize;
        [Tooltip("Tiros por minuto no automático (também limita a velocidade do clique).")]
        [Min(1f)] public float roundsPerMinute = 700f;
        [Min(0.1f)] public float reloadSeconds = 2.4f;
        [Tooltip("Modos de tiro, na ordem em que o B troca. O primeiro é o inicial.")]
        public FireMode[] fireModes = { FireMode.Auto, FireMode.Semi };

        [Header("Dano")]
        [Min(0f)] public float damage = 34f;
        [Min(1f)] public float headshotMultiplier = 3f;
        [Tooltip("Até esta distância (m) o dano é cheio.")]
        [Min(0f)] public float fullDamageRange = 40f;
        [Tooltip("Desta distância (m) em diante o dano é o mínimo.")]
        [Min(0f)] public float minDamageRange = 120f;
        [Tooltip("Dano mínimo, como fração do dano cheio.")]
        [Range(0f, 1f)] public float minDamageFraction = 0.6f;
        [Min(1f)] public float maxRange = 250f;

        [Header("Espalhamento (graus)")]
        [Min(0f)] public float hipSpread = 1.4f;
        [Min(0f)] public float aimSpread = 0.05f;
        [Tooltip("Somado quando o jogador está andando (mirando, conta só 40%).")]
        [Min(0f)] public float movingSpread = 1.2f;
        [Tooltip("Somado quando o jogador está no ar.")]
        [Min(0f)] public float airborneSpread = 4f;
        [Tooltip("Quanto cada tiro seguido piora (mirando, conta só 40%).")]
        [Min(0f)] public float spreadPerShot = 0.22f;
        [Min(0f)] public float maxSpreadFromShots = 1.8f;
        [Tooltip("Quanto melhora por segundo sem atirar.")]
        [Min(0.1f)] public float spreadRecovery = 6f;

        [Header("Recuo (graus por tiro)")]
        [Min(0f)] public float recoilUp = 0.6f;
        [Min(0f)] public float recoilSide = 0.35f;
        [Tooltip("Mirando, o recuo é multiplicado por isto.")]
        [Range(0f, 1f)] public float aimRecoilMultiplier = 0.7f;
        [Tooltip("Quão rápido a mira volta depois de parar de atirar.")]
        [Min(0.1f)] public float recoilRecovery = 9f;

        [Header("Mira")]
        [Tooltip("Campo de visão vertical mirando (menor = mais zoom).")]
        [Range(10f, 90f)] public float aimFov = 32f;
        [Tooltip("Tem luneta: em 1ª pessoa, mirar mostra a visão dela na tela inteira.")]
        public bool scoped = true;
        [Tooltip("Segundos para levantar a mira.")]
        [Min(0.01f)] public float aimSeconds = 0.18f;

        [Header("Barulho")]
        [Tooltip("Até onde os zumbis escutam o tiro, em metros.")]
        [Min(0f)] public float noiseRadius = 60f;

        [Header("Modelo na mão")]
        [Tooltip("Ponta do cano no modelo (X = para a frente, Y = para cima), a partir da pegada.")]
        public Vector3 muzzle = new Vector3(0.61f, 0.062f, 0f);
        [Tooltip("Posição da pegada em relação à câmera, sem mirar.")]
        public Vector3 hipPosition = new Vector3(0.2f, -0.2f, 0.42f);
        [Tooltip("Posição da pegada em relação à câmera, mirando (com luneta, a arma some quando a visão dela aparece).")]
        public Vector3 aimPosition = new Vector3(0f, -0.128f, 0.32f);

        public float ShotInterval => 60f / Mathf.Max(1f, roundsPerMinute);

        /// <summary>Modo de tiro pelo índice (dá a volta; sem lista = semi).</summary>
        public FireMode ModeAt(int index) => fireModes == null || fireModes.Length == 0 ? FireMode.Semi : fireModes[index % fireModes.Length];
    }
}
