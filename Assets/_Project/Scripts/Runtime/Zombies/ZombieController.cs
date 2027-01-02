using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Combat;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Diseases;
using ZombieSurvival.Noise;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.Vitals;
using ZombieSurvival.World;

namespace ZombieSurvival.Zombies
{
    /// <summary>
    /// Liga o cérebro (ZombieBrain) ao mundo: visão (raios), audição (NoiseSystem), NavMeshAgent e ataque.
    /// Tudo roda SÓ no servidor; os clientes recebem a posição pelo NetworkTransform e a vida/estado por SyncVar.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class ZombieController : NetworkBehaviour, IDamageable
    {
        [SerializeField] private ZombieDefinition definition;
        [SerializeField] private Renderer bodyRenderer;
        [Tooltip("Parte visual (tomba ao morrer).")]
        [SerializeField] private Transform visualRoot;
        [Tooltip("Segundos caído antes de sumir.")]
        [SerializeField] private float corpseSeconds = 5f;
        [Tooltip("Altura dos olhos (x escala).")]
        [SerializeField] private float eyeHeight = 1.6f;
        [Tooltip("Raio da cabeça para os tiros (x escala).")]
        [SerializeField] private float headRadius = 0.18f;
        [Tooltip("Opcional: modelo 3D animado. Sem ele, usa o boneco de formas simples.")]
        [SerializeField] private ZombieAnimator modelAnimator;
        [Tooltip("Quanto a cor do tipo de zumbi pinta o corpo. 1 = cor sólida (boneco simples); baixo = só um tom por cima da textura.")]
        [Range(0f, 1f)]
        [SerializeField] private float colorTint = 1f;

        /// <summary>(Servidor) morreu. O spawner usa para repor zumbis.</summary>
        public event Action<ZombieController> ServerDied;

        private readonly SyncVar<float> _health = new SyncVar<float>();
        private readonly SyncVar<ZombieState> _state = new SyncVar<ZombieState>();

        private NavMeshAgent _agent;
        private ZombieBrain _brain;
        private PlayerVitals _target;
        private bool _heardNoise;
        private Vector3 _noisePosition;
        private float _repathTimer;
        private Vector3 _lastDestination;
        private float _flashTimer;
        private MaterialPropertyBlock _block;
        private Transform _headBone;
        private Transform _headTop;
        private Renderer[] _tinted;
        private float _screamTimer;
        private float _lastScreamTime = float.NegativeInfinity;
        // Ataque em andamento: um golpe por animação, e o dano sai quando o soco acerta.
        private float _attackEndTime;
        private float _attackHitTime = float.PositiveInfinity;
        private PlayerVitals _attackTarget;
        private bool _attackQueued;
        private float _moveLockUntil;

        public ZombieDefinition Definition => definition;
        public ZombieState State => _state.Value;
        public float Health => _health.Value;
        public bool IsAlive => _health.Value > 0f && _state.Value != ZombieState.Morto;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.enabled = false; // só o servidor anda com o agente
            _block = new MaterialPropertyBlock();
            // Pinta todas as partes com o mesmo material do corpo (corpo e braços; os olhos ficam vermelhos).
            System.Collections.Generic.List<Renderer> tinted = new System.Collections.Generic.List<Renderer>();
            if (bodyRenderer != null)
            {
                Transform root = visualRoot != null ? visualRoot : transform;
                foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                {
                    if (r.sharedMaterial == bodyRenderer.sharedMaterial)
                        tinted.Add(r);
                }
            }
            _tinted = tinted.ToArray();
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.EndsWith(":Head")) _headBone = t;
                else if (t.name.EndsWith(":HeadTop_End")) _headTop = t;
            }
            _state.OnChange += (_, next, _) => { if (next == ZombieState.Morto) ShowDead(); };
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _health.Value = definition.maxHealth;
            _state.Value = ZombieState.Vagando;
            _brain = new ZombieBrain(transform.position, UnityEngine.Random.Range(int.MinValue, int.MaxValue));

            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                _agent.enabled = true;
                _agent.Warp(hit.position);
                _agent.speed = definition.walkSpeed;
                _agent.stoppingDistance = 0.2f;
                _agent.angularSpeed = 540f;
            }
            else
            {
                Debug.LogWarning($"[Zumbi] {name} nasceu fora do NavMesh e vai ficar parado. A cena tem RuntimeNavMeshBaker?");
            }

            NoiseSystem.NoiseMade += OnNoise;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            NoiseSystem.NoiseMade -= OnNoise;
        }

        /// <summary>Sair do Play nem sempre chama OnStopServer, e o evento estático continua vivo na próxima partida do Editor.</summary>
        private void OnDestroy() => NoiseSystem.NoiseMade -= OnNoise;

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (modelAnimator != null)
                modelAnimator.Configure(definition.walkSpeed, definition.chaseSpeed);
            ApplyColor(BaseColor);
            if (_state.Value == ZombieState.Morto)
                ShowDead();
        }

        private void OnNoise(Vector3 position, float radius)
        {
            if (IsAlive && NoiseSystem.CanHear(transform.position, position, radius, definition.hearingMultiplier))
            {
                _heardNoise = true;
                _noisePosition = position;
            }
        }

        private void Update()
        {
            UpdateFlash();

            if (!IsServerInitialized || _brain == null || !IsAlive)
                return;

            ZombiePerception p = new ZombiePerception
            {
                HeardNoise = _heardNoise,
                NoisePosition = _noisePosition,
            };
            _heardNoise = false;

            _target = FindVisibleTarget();
            if (_target != null)
            {
                p.SeesTarget = true;
                p.TargetPosition = _target.transform.position;
            }

            ZombieState previous = _state.Value;
            ZombieDecision d = _brain.Tick(p, transform.position, definition, Time.deltaTime);
            _state.Value = d.State;

            // Viu o jogador agora: para, grita e só então corre atrás.
            if (ShouldScream(previous, d.State, Time.time - _lastScreamTime, definition.screamSeconds, definition.screamCooldown))
            {
                _screamTimer = definition.screamSeconds;
                _lastScreamTime = Time.time;
                ObserversScream(definition.screamSeconds);
            }
            UpdatePendingHit();

            if (_screamTimer > 0f)
            {
                if (d.State == ZombieState.Perseguindo)
                {
                    _screamTimer -= Time.deltaTime;
                    Scream();
                    return;
                }
                _screamTimer = 0f; // chegou perto (ataque) ou perdeu o jogador: para de gritar
            }

            Apply(d);
        }

        private void Apply(in ZombieDecision d)
        {
            if (!_agent.enabled || !_agent.isOnNavMesh)
                return;

            float chase = definition.chaseSpeed * DayNightLogic.NightBlend(definition.nightChaseSpeedMultiplier, DayNightCycle.CurrentNightFactor);
            _agent.speed = d.Running ? chase : definition.walkSpeed;

            bool swinging = Time.time < _moveLockUntil; // não sai andando no meio do soco
            if (d.HasDestination && !swinging)
            {
                _agent.isStopped = false;
                _repathTimer -= Time.deltaTime;
                if (_repathTimer <= 0f || (d.Destination - _lastDestination).sqrMagnitude > 1f)
                {
                    _repathTimer = 0.25f;
                    _lastDestination = d.Destination;
                    _agent.SetDestination(d.Destination);
                }
            }
            else
            {
                _agent.isStopped = true;
            }

            if ((d.State == ZombieState.Atacando || swinging) && _target != null)
            {
                Vector3 look = _target.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 720f * Time.deltaTime);
            }

            if (d.Attack)
                _attackQueued = true;
            if (d.State != ZombieState.Atacando)
                _attackQueued = false;

            if (_attackQueued && Time.time >= _attackEndTime && _target != null && !_target.IsDead)
            {
                _attackQueued = false;
                float seconds = AttackSeconds(definition.attackCooldown);
                _attackEndTime = Time.time + seconds;
                _attackHitTime = Time.time + seconds * AttackHitFraction;
                _moveLockUntil = _attackHitTime + 0.3f;
                _attackTarget = _target;
                ObserversAttack(seconds);
            }
        }

        /// <summary>Momento do golpe dentro da animação de ataque (0 = início, 1 = fim). Medido no "Zombie Attack" do Mixamo.</summary>
        public const float AttackHitFraction = 0.41f;

        /// <summary>Um ataque nunca dura menos que isto (s), senão a animação fica acelerada demais.</summary>
        public const float MinAttackSeconds = 1.4f;

        /// <summary>Duração de um ataque (a animação inteira, um golpe). Puro, para ser testado.</summary>
        public static float AttackSeconds(float attackCooldown) => Mathf.Max(attackCooldown, MinAttackSeconds);

        /// <summary>Há uma peça de construção entre o zumbi e a vítima? (Zumbi não bate através da parede da base.)</summary>
        private bool WallBetween(Vector3 victim)
        {
            Vector3 from = transform.position + Vector3.up * 1.2f, to = victim + Vector3.up * 1.2f;
            foreach (RaycastHit hit in Physics.RaycastAll(from, to - from, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.GetComponentInParent<Building.PiecePart>() != null)
                    return true;
            }
            return false;
        }

        /// <summary>(Servidor) aplica o dano no momento em que o soco acerta, se o jogador ainda estiver ao alcance.</summary>
        private void UpdatePendingHit()
        {
            if (Time.time < _attackHitTime)
                return;
            _attackHitTime = float.PositiveInfinity;

            PlayerVitals victim = _attackTarget;
            _attackTarget = null;
            if (victim == null || victim.IsDead)
                return;

            Vector3 delta = victim.transform.position - transform.position;
            delta.y = 0f;
            float reach = definition.attackRange * 1.25f; // um pouco de folga: o jogador pode ter dado um passo
            if (delta.sqrMagnitude <= reach * reach && !WallBetween(victim.transform.position))
            {
                victim.ApplyDamage(definition.attackDamage);
                // Sistema 11: cada golpe que acerta pode infectar.
                PlayerDisease disease = victim.GetComponent<PlayerDisease>();
                if (disease != null && !victim.IsDead)
                    disease.ServerBite(definition.infectionChance, definition.infectionAmount);
                // Sistema 12: e pode abrir um ferimento que sangra.
                PlayerBleeding bleeding = victim.GetComponent<PlayerBleeding>();
                if (bleeding != null && !victim.IsDead)
                    bleeding.ServerHit(definition.bleedingChance, definition.bleedingAmount);
            }
        }

        /// <summary>
        /// Grita quando passa de "andando à toa"/"investigando" para "perseguindo" (acabou de ver o jogador),
        /// se o grito estiver ligado e não tiver gritado há pouco. Puro, para ser testado.
        /// </summary>
        public static bool ShouldScream(ZombieState previous, ZombieState next, float secondsSinceLastScream, float screamSeconds, float cooldown)
        {
            if (screamSeconds <= 0f || next != ZombieState.Perseguindo)
                return false;
            if (previous != ZombieState.Vagando && previous != ZombieState.Investigando)
                return false;
            return secondsSinceLastScream >= cooldown;
        }

        /// <summary>(Servidor) parado no lugar, virando para o jogador enquanto grita.</summary>
        private void Scream()
        {
            if (_agent.enabled && _agent.isOnNavMesh)
                _agent.isStopped = true;
            if (_target == null)
                return;
            Vector3 look = _target.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 360f * Time.deltaTime);
        }

        /// <summary>Jogador vivo mais perto que ele consegue ver (distância, ângulo e sem parede no meio).</summary>
        private PlayerVitals FindVisibleTarget()
        {
            Vector3 eye = transform.position + Vector3.up * eyeHeight * definition.scale;
            bool alerted = _state.Value == ZombieState.Perseguindo || _state.Value == ZombieState.Atacando;
            PlayerVitals best = null;
            float bestDist = float.MaxValue;
            // À noite o zumbi enxerga menos longe (o escuro esconde o jogador).
            float sightRange = definition.sightRange * DayNightLogic.NightBlend(definition.nightSightMultiplier, DayNightCycle.CurrentNightFactor);

            foreach (PlayerVitals player in PlayerVitals.ServerPlayers)
            {
                if (player == null || player.IsDead)
                    continue;

                PlayerMotor motor = player.GetComponent<PlayerMotor>();
                bool crouching = motor != null && motor.State.Crouching;
                Vector3 chest = player.transform.position + Vector3.up * (crouching ? 0.8f : 1.2f);
                Vector3 toPlayer = chest - eye;
                float dist = toPlayer.magnitude;

                float range = sightRange * (crouching ? definition.crouchSightMultiplier : 1f);
                if (alerted)
                    range = definition.sightRange * 1.5f; // perseguindo, não perde tão fácil
                if (dist > range || dist >= bestDist)
                    continue;

                bool close = dist <= definition.closeAwarenessRange;
                float angle = Vector3.Angle(transform.forward, new Vector3(toPlayer.x, 0f, toPlayer.z));
                if (!close && !alerted && angle > definition.fieldOfView * 0.5f)
                    continue;

                if (Physics.Raycast(eye, toPlayer / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(player.transform))
                    continue; // parede no meio

                best = player;
                bestDist = dist;
            }
            return best;
        }

        // ------------------------------------------------------------------ Dano

        /// <summary>Meio da cabeça agora. Segue o osso do modelo, porque o zumbi se curva e se agacha nas animações.</summary>
        public Vector3 HeadCenter =>
            _headBone == null ? transform.position + Vector3.up * eyeHeight * definition.scale
            : _headTop != null ? (_headBone.position + _headTop.position) * 0.5f
            : _headBone.position + Vector3.up * 0.1f * definition.scale;

        public bool IsHeadshot(Ray shot)
        {
            Vector3 toHead = HeadCenter - shot.origin;
            return Vector3.Cross(shot.direction, toHead).magnitude <= headRadius * definition.scale;
        }

        public void ServerTakeDamage(float amount, Vector3 fromPosition, Component attacker = null)
        {
            if (!IsServerInitialized || !IsAlive)
                return;

            _health.Value = Mathf.Max(0f, _health.Value - amount);
            ObserversHit();

            if (_health.Value <= 0f)
            {
                _brain.Kill();
                _state.Value = ZombieState.Morto;
                if (_agent.enabled)
                {
                    _agent.isStopped = true;
                    _agent.enabled = false;
                }
                ServerDied?.Invoke(this);
                // Sistema 15: quem deu o último golpe ganha o XP.
                if (attacker != null && attacker.TryGetComponent(out PlayerProgression progression))
                    progression.ServerReward(definition.xpReward);
                Invoke(nameof(DespawnCorpse), corpseSeconds);
            }
            else
            {
                _brain.Alert(fromPosition, definition);
            }
        }

        private void DespawnCorpse()
        {
            if (IsServerInitialized)
                Despawn();
        }

        // ------------------------------------------------------------------ Visual

        [ObserversRpc]
        private void ObserversHit()
        {
            _flashTimer = 0.12f;
            if (modelAnimator != null && _health.Value > 0f)
                modelAnimator.PlayHit();
        }

        [ObserversRpc]
        private void ObserversScream(float seconds)
        {
            if (modelAnimator != null)
                modelAnimator.PlayScream(seconds);
        }

        [ObserversRpc]
        private void ObserversAttack(float seconds)
        {
            if (modelAnimator != null)
            {
                modelAnimator.PlayAttack(seconds);
                return;
            }
            // Boneco simples: "bote" rápido para frente, só visual.
            if (visualRoot != null)
                visualRoot.localPosition = new Vector3(0f, 0f, 0.35f);
        }

        /// <summary>Cor normal: a do tipo de zumbi, misturada com branco conforme colorTint.</summary>
        private Color BaseColor => Color.Lerp(Color.white, definition.color, colorTint);

        /// <summary>Cor do "piscar" ao levar dano: branco no boneco simples, avermelhado no modelo com textura.</summary>
        private Color FlashColor => colorTint >= 0.99f ? Color.white : new Color(1f, 0.35f, 0.35f);

        private void UpdateFlash()
        {
            if (modelAnimator == null && visualRoot != null && _state.Value != ZombieState.Morto)
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, Vector3.zero, 10f * Time.deltaTime);

            if (_flashTimer <= 0f)
                return;
            _flashTimer -= Time.deltaTime;
            ApplyColor(_flashTimer > 0f ? FlashColor : BaseColor);
        }

        private void ApplyColor(Color color)
        {
            if (_tinted == null)
                return;
            _block.Clear();
            _block.SetColor("_BaseColor", color);
            _block.SetColor("_Color", color);
            foreach (Renderer r in _tinted)
                r.SetPropertyBlock(_block);
        }

        private void ShowDead()
        {
            if (modelAnimator != null)
            {
                modelAnimator.PlayDeath();
            }
            else if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                visualRoot.localPosition = new Vector3(0f, 0.3f, 0f);
            }
            Color dead = BaseColor * 0.6f;
            dead.a = 1f;
            ApplyColor(dead);
            foreach (Collider c in GetComponentsInChildren<Collider>())
                c.enabled = false;
        }
    }
}
