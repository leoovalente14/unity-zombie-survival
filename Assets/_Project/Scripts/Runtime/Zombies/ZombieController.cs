using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Combat;
using ZombieSurvival.Noise;
using ZombieSurvival.Player;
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
        private Renderer[] _tinted;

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

        public override void OnStartClient()
        {
            base.OnStartClient();
            ApplyColor(definition.color);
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

            ZombieDecision d = _brain.Tick(p, transform.position, definition, Time.deltaTime);
            _state.Value = d.State;
            Apply(d);
        }

        private void Apply(in ZombieDecision d)
        {
            if (!_agent.enabled || !_agent.isOnNavMesh)
                return;

            float chase = definition.chaseSpeed * DayNightLogic.NightBlend(definition.nightChaseSpeedMultiplier, DayNightCycle.CurrentNightFactor);
            _agent.speed = d.Running ? chase : definition.walkSpeed;

            if (d.HasDestination)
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

            if (d.State == ZombieState.Atacando && _target != null)
            {
                Vector3 look = _target.transform.position - transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 720f * Time.deltaTime);
            }

            if (d.Attack && _target != null && !_target.IsDead)
            {
                _target.ApplyDamage(definition.attackDamage);
                ObserversAttack();
            }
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

        public void ServerTakeDamage(float amount, Vector3 fromPosition)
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
        private void ObserversHit() => _flashTimer = 0.12f;

        [ObserversRpc]
        private void ObserversAttack()
        {
            // "Bote" rápido para frente, só visual.
            if (visualRoot != null)
                visualRoot.localPosition = new Vector3(0f, 0f, 0.35f);
        }

        private void UpdateFlash()
        {
            if (visualRoot != null && _state.Value != ZombieState.Morto)
                visualRoot.localPosition = Vector3.Lerp(visualRoot.localPosition, Vector3.zero, 10f * Time.deltaTime);

            if (_flashTimer <= 0f)
                return;
            _flashTimer -= Time.deltaTime;
            ApplyColor(_flashTimer > 0f ? Color.white : definition.color);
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
            if (visualRoot != null)
            {
                visualRoot.localRotation = Quaternion.Euler(-90f, 0f, 0f);
                visualRoot.localPosition = new Vector3(0f, 0.3f, 0f);
            }
            ApplyColor(definition.color * 0.5f);
            foreach (Collider c in GetComponentsInChildren<Collider>())
                c.enabled = false;
        }
    }
}
