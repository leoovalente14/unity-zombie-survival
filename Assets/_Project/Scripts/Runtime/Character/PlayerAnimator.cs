using UnityEngine;
using ZombieSurvival.Combat;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// Liga o que o jogador faz às animações do modelo 3D (apresentação; roda em todas as máquinas).
    /// Tudo é deduzido do que já chega pela rede: posição (velocidade), estado do movimento (agachado/no chão),
    /// vida (dano e morte) e o aviso de golpe do PlayerCombat. Não decide nada do jogo.
    ///
    /// Parâmetros do Animator (montado pelo PlayerModelAssets):
    /// MoveX/MoveZ (m/s no espaço do personagem), Crouch, Airborne, Dead, Jump, Punch, Swing, Hit.
    /// </summary>
    public sealed class PlayerAnimator : MonoBehaviour
    {
        public static readonly int MoveX = Animator.StringToHash("MoveX");
        public static readonly int MoveZ = Animator.StringToHash("MoveZ");
        public static readonly int Crouch = Animator.StringToHash("Crouch");
        public static readonly int Airborne = Animator.StringToHash("Airborne");
        public static readonly int Dead = Animator.StringToHash("Dead");
        public static readonly int Jump = Animator.StringToHash("Jump");
        public static readonly int Punch = Animator.StringToHash("Punch");
        public static readonly int Swing = Animator.StringToHash("Swing");
        public static readonly int Hit = Animator.StringToHash("Hit");

        [SerializeField] private CharacterVisual visual;
        [SerializeField] private PlayerMotor motor;
        [Tooltip("Suavização da velocidade enviada ao Animator (s).")]
        [SerializeField] private float moveDamp = 0.1f;
        [Tooltip("Tempo no ar antes de trocar para a animação de queda (evita piscar em degraus).")]
        [SerializeField] private float airborneDelay = 0.25f;
        [Tooltip("Perda de vida de uma vez que já conta como 'levou um golpe' (fome/frio tiram aos poucos).")]
        [SerializeField] private float hitThreshold = 2f;

        private PlayerVitals _vitals;
        private PlayerCombat _combat;
        private Vector3 _lastPosition;
        private Vector3 _velocity;
        private bool _hasLast;
        private bool _wasGrounded = true;
        private float _airTime;
        private float _lastHealth = -1f;

        private Transform Body => motor != null ? motor.VisualRoot : transform;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            _combat = GetComponent<PlayerCombat>();
            if (motor == null)
                motor = GetComponent<PlayerMotor>();
        }

        private void OnEnable()
        {
            if (_combat != null)
                _combat.Swung += OnSwung;
        }

        private void OnDisable()
        {
            if (_combat != null)
                _combat.Swung -= OnSwung;
        }

        private void OnSwung(bool armed)
        {
            Animator a = visual != null ? visual.Animator : null;
            if (a != null && a.runtimeAnimatorController != null && (_vitals == null || !_vitals.IsDead))
                a.SetTrigger(armed ? Swing : Punch);
        }

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            // Velocidade pela posição suavizada: funciona igual para o dono e para os outros jogadores.
            Vector3 pos = Body.position;
            if (_hasLast)
                _velocity = Vector3.Lerp(_velocity, (pos - _lastPosition) / dt, 1f - Mathf.Exp(-20f * dt));
            _lastPosition = pos;
            _hasLast = true;

            Animator a = visual != null ? visual.Animator : null;
            if (a == null || a.runtimeAnimatorController == null)
                return;

            MotorState s = motor != null ? motor.State : default;
            bool dead = _vitals != null && _vitals.IsDead;

            Vector3 local = Quaternion.Inverse(Body.rotation) * new Vector3(_velocity.x, 0f, _velocity.z);
            if (dead)
                local = Vector3.zero;
            a.SetFloat(MoveX, local.x, moveDamp, dt);
            a.SetFloat(MoveZ, local.z, moveDamp, dt);
            a.SetBool(Crouch, s.Crouching);
            a.SetBool(Dead, dead);

            // Pulo: saiu do chão subindo. Queda: muito tempo no ar.
            bool grounded = s.Grounded;
            if (_wasGrounded && !grounded && _velocity.y > 1f && !dead)
                a.SetTrigger(Jump);
            _airTime = grounded ? 0f : _airTime + dt;
            a.SetBool(Airborne, _airTime > airborneDelay);
            _wasGrounded = grounded;

            // Dano: a vida caiu de uma vez (golpe de zumbi, queda...).
            if (_vitals != null)
            {
                float health = _vitals.Health;
                if (_lastHealth >= 0f && !dead && _lastHealth - health >= hitThreshold)
                    a.SetTrigger(Hit);
                _lastHealth = health;
            }
        }
    }
}
