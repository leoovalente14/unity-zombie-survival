using UnityEngine;

namespace ZombieSurvival.Zombies
{
    /// <summary>
    /// Parte só visual do zumbi com modelo 3D: escolhe a animação (parado / andando / correndo / atacando / dano / morte).
    /// Roda em todos (servidor e clientes) e não sincroniza nada: a velocidade vem do quanto o zumbi andou
    /// (a posição já chega pela rede), e ataque/dano/morte chegam pelos RPCs/SyncVar do ZombieController.
    /// </summary>
    public sealed class ZombieAnimator : MonoBehaviour
    {
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int AttackId = Animator.StringToHash("Attack");
        private static readonly int HitId = Animator.StringToHash("Hit");
        private static readonly int ScreamId = Animator.StringToHash("Scream");
        private static readonly int ScreamSpeedId = Animator.StringToHash("ScreamSpeed");
        private static readonly int AttackSpeedId = Animator.StringToHash("AttackSpeed");

        /// <summary>Estado da morte no Animator.</summary>
        public const string DeathState = "Morte";

        /// <summary>Nome do clipe do grito (para calcular a velocidade e caber no tempo do grito).</summary>
        public const string ScreamClip = "Gritar";

        /// <summary>Nome do clipe do ataque (para a animação durar exatamente um ataque).</summary>
        public const string AttackClip = "Atacar";

        [SerializeField] private Animator animator;
        [Tooltip("Velocidade (m/s) em que a animação de andar fica natural. Acima disso acelera a animação.")]
        [SerializeField] private float walkAnimSpeed = 1.2f;
        [Tooltip("Velocidade (m/s) em que a animação de correr fica natural.")]
        [SerializeField] private float runAnimSpeed = 4.2f;

        private Vector3 _lastPosition;
        private float _speed;
        private bool _dead;

        public Animator Animator => animator;

        private void Awake()
        {
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (animator != null)
                animator.applyRootMotion = false;
            _lastPosition = transform.position;
        }

        /// <summary>Ajusta as velocidades de referência ao tipo de zumbi (o corredor anda/corre mais rápido).</summary>
        public void Configure(float walkSpeed, float runSpeed)
        {
            walkAnimSpeed = Mathf.Max(0.1f, walkSpeed);
            runAnimSpeed = Mathf.Max(walkAnimSpeed + 0.1f, runSpeed);
        }

        private void Update()
        {
            if (animator == null || _dead)
                return;

            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            Vector3 delta = transform.position - _lastPosition;
            delta.y = 0f;
            _lastPosition = transform.position;

            // Suaviza: a posição chega pela rede em degraus.
            float instant = delta.magnitude / dt;
            _speed = Mathf.Lerp(_speed, instant, 1f - Mathf.Exp(-10f * dt));
            animator.SetFloat(SpeedId, SpeedParameter(_speed, walkAnimSpeed, runAnimSpeed));
        }

        /// <summary>
        /// Converte m/s no parâmetro do blend tree: 0 = parado, 1 = andando, 2 = correndo.
        /// Público e puro para ser testado.
        /// </summary>
        public static float SpeedParameter(float speed, float walkSpeed, float runSpeed)
        {
            if (speed <= 0.05f)
                return 0f;
            if (speed <= walkSpeed)
                return speed / walkSpeed;
            return Mathf.Min(2f, 1f + (speed - walkSpeed) / Mathf.Max(0.01f, runSpeed - walkSpeed));
        }

        /// <summary>Um soco que dura "seconds" (a animação é acelerada/freada para caber).</summary>
        public void PlayAttack(float seconds)
        {
            if (animator == null || _dead)
                return;
            float length = ClipLength(AttackClip);
            animator.SetFloat(AttackSpeedId, length > 0f && seconds > 0f ? length / seconds : 1f);
            animator.SetTrigger(AttackId);
        }

        public void PlayHit()
        {
            if (animator != null && !_dead)
                animator.SetTrigger(HitId);
        }

        /// <summary>Grito ao ver o jogador. A animação é acelerada/freada para durar "seconds".</summary>
        public void PlayScream(float seconds)
        {
            if (animator == null || _dead || seconds <= 0f)
                return;
            float length = ClipLength(ScreamClip);
            animator.SetFloat(ScreamSpeedId, length > 0f ? length / seconds : 1f);
            animator.ResetTrigger(AttackId);
            animator.SetTrigger(ScreamId);
        }

        private float ClipLength(string clipName)
        {
            RuntimeAnimatorController rac = animator.runtimeAnimatorController;
            if (rac == null)
                return 0f;
            foreach (AnimationClip c in rac.animationClips)
            {
                if (c != null && c.name == clipName)
                    return c.length;
            }
            return 0f;
        }

        public void PlayDeath()
        {
            if (animator == null || _dead)
                return;
            _dead = true;
            animator.ResetTrigger(AttackId);
            animator.ResetTrigger(HitId);
            animator.ResetTrigger(ScreamId);
            animator.SetFloat(SpeedId, 0f);
            // Cai e fica no chão (o clipe não repete).
            animator.CrossFadeInFixedTime(DeathState, 0.15f, 0);
        }
    }
}
