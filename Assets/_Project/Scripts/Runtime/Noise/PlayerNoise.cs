using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Noise
{
    public enum NoiseLevel : byte { Silencioso, Baixo, Medio, Alto }

    /// <summary>
    /// Barulho dos passos do jogador. O servidor emite (os zumbis escutam);
    /// o dono só calcula o nível para mostrar na HUD.
    /// Agachado quase não faz barulho, andando faz pouco, correndo faz muito, cair de um pulo faz um "tum".
    /// </summary>
    public sealed class PlayerNoise : NetworkBehaviour
    {
        [Header("Raio do barulho (metros)")]
        [SerializeField] private float crouchRadius = 1.5f;
        [SerializeField] private float walkRadius = 6f;
        [SerializeField] private float runRadius = 16f;
        [SerializeField] private float landRadius = 9f;
        [Tooltip("Segundos entre um 'passo' e outro.")]
        [SerializeField] private float stepInterval = 0.5f;

        private PlayerMotor _motor;
        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private float _stepTimer;
        private bool _wasGrounded = true;

        /// <summary>Raio atual dos passos (0 = silencioso).</summary>
        public float CurrentRadius { get; private set; }
        public NoiseLevel Level => CurrentRadius <= 0f ? NoiseLevel.Silencioso
            : CurrentRadius <= crouchRadius ? NoiseLevel.Baixo
            : CurrentRadius <= walkRadius ? NoiseLevel.Medio
            : NoiseLevel.Alto;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _vitals = GetComponent<PlayerVitals>();
            _inventory = GetComponent<PlayerInventory>();
        }

        private void Update()
        {
            if (_motor == null || (!IsServerInitialized && !IsOwner))
                return;

            MotorState s = _motor.State;
            float speed = new Vector2(s.Velocity.x, s.Velocity.z).magnitude;
            bool dead = _vitals != null && _vitals.IsDead;

            if (dead || !s.Grounded || speed < 0.5f)
                CurrentRadius = 0f;
            else if (s.Crouching)
                CurrentRadius = crouchRadius;
            else if (s.Running)
                CurrentRadius = runRadius;
            else
                CurrentRadius = walkRadius;

            // Calçado macio abafa os passos (o dono só usa para a HUD).
            InventoryModel clothes = _inventory == null ? null : IsServerInitialized ? _inventory.ServerModel : _inventory.Model;
            if (clothes != null)
                CurrentRadius *= clothes.StepNoise;

            if (!IsServerInitialized)
                return;

            // Caiu no chão depois de um pulo/queda.
            if (!_wasGrounded && s.Grounded && !dead)
                NoiseSystem.Emit(transform.position, s.Crouching ? landRadius * 0.5f : landRadius);
            _wasGrounded = s.Grounded;

            _stepTimer -= Time.deltaTime;
            if (CurrentRadius > 0f && _stepTimer <= 0f)
            {
                _stepTimer = stepInterval;
                NoiseSystem.Emit(transform.position, CurrentRadius);
            }
        }
    }
}
