using UnityEngine;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Números do movimento do jogador (dados, não lógica).
    /// Fica num arquivo .asset para dar pra ajustar no Inspector sem mexer em código.
    /// </summary>
    [CreateAssetMenu(fileName = "MovementSettings", menuName = "Zombie Survival/Movement Settings")]
    public sealed class MovementSettings : ScriptableObject
    {
        [Header("Velocidades (metros por segundo)")]
        [Min(0f)] public float walkSpeed = 4f;
        [Min(0f)] public float runSpeed = 7f;
        [Min(0f)] public float crouchSpeed = 2f;

        [Header("Aceleração")]
        [Tooltip("Quão rápido o jogador chega na velocidade desejada no chão.")]
        [Min(0f)] public float groundAcceleration = 40f;
        [Tooltip("Controle no ar (0 = nenhum, valores menores que o chão deixam o pulo mais 'pesado').")]
        [Min(0f)] public float airAcceleration = 8f;

        [Header("Pulo e gravidade")]
        [Tooltip("Altura máxima do pulo em metros.")]
        [Min(0f)] public float jumpHeight = 1.2f;
        [Tooltip("Gravidade (negativa). A da Terra é -9.81; jogos costumam usar mais para o pulo não parecer lento.")]
        public float gravity = -20f;
        [Tooltip("Velocidade máxima de queda.")]
        [Min(0f)] public float maxFallSpeed = 40f;

        [Header("Corpo (metros)")]
        [Min(0.5f)] public float standingHeight = 1.8f;
        [Min(0.5f)] public float crouchingHeight = 1.1f;
        [Tooltip("Distância dos olhos até o topo da cabeça.")]
        [Min(0f)] public float eyeOffsetFromTop = 0.15f;
    }
}
