using UnityEngine;

namespace ZombieSurvival.Zombies
{
    public enum ZombieState : byte
    {
        Vagando,
        Investigando,
        Perseguindo,
        Atacando,
        Morto,
    }

    /// <summary>O que o zumbi percebeu neste instante (o ZombieAI preenche com raios de visão e barulhos).</summary>
    public struct ZombiePerception
    {
        public bool SeesTarget;
        public Vector3 TargetPosition;
        public bool HeardNoise;
        public Vector3 NoisePosition;
    }

    /// <summary>O que o cérebro decidiu (o ZombieAI aplica no NavMeshAgent e no ataque).</summary>
    public struct ZombieDecision
    {
        public ZombieState State;
        public bool HasDestination;
        public Vector3 Destination;
        public bool Running;
        /// <summary>Golpear agora (já respeitou o tempo entre ataques).</summary>
        public bool Attack;
    }

    /// <summary>
    /// Máquina de estados do zumbi em C# puro (testável, sem NavMesh e sem rede):
    /// Vagando -> (ouviu) Investigando -> (viu) Perseguindo -> (perto) Atacando.
    /// Perdeu de vista: continua até o último lugar visto, procura um pouco e volta a vagar.
    /// </summary>
    public sealed class ZombieBrain
    {
        private const float ArriveDistance = 1.5f;

        public ZombieState State { get; private set; } = ZombieState.Vagando;
        public Vector3 Home { get; }
        public Vector3 LastKnownTarget { get; private set; }

        private readonly System.Random _rng;
        private Vector3 _investigatePos;
        private Vector3 _wanderTarget;
        private bool _hasWanderTarget;
        private float _wanderTimer;
        private float _memoryTimer;
        private float _searchTimer;
        private float _attackTimer;

        public ZombieBrain(Vector3 home, int seed)
        {
            Home = home;
            _rng = new System.Random(seed);
        }

        public void Kill() => State = ZombieState.Morto;

        /// <summary>Levou dano ou foi avisado: vai investigar a posição (se não estiver perseguindo).</summary>
        public void Alert(Vector3 position, ZombieDefinition def)
        {
            if (State == ZombieState.Morto || State == ZombieState.Perseguindo || State == ZombieState.Atacando)
                return;
            StartInvestigating(position, def);
        }

        public ZombieDecision Tick(in ZombiePerception p, Vector3 position, ZombieDefinition def, float deltaTime)
        {
            ZombieDecision d = new ZombieDecision { State = State };
            if (State == ZombieState.Morto)
                return d;

            _attackTimer -= deltaTime;

            // 1) Está vendo o jogador: persegue ou ataca.
            if (p.SeesTarget)
            {
                LastKnownTarget = p.TargetPosition;
                _memoryTimer = def.loseTargetSeconds;

                if (FlatDistance(position, p.TargetPosition) <= def.attackRange)
                {
                    State = ZombieState.Atacando;
                    if (_attackTimer <= 0f)
                    {
                        _attackTimer = def.attackCooldown;
                        d.Attack = true;
                    }
                }
                else
                {
                    State = ZombieState.Perseguindo;
                    d.HasDestination = true;
                    d.Destination = p.TargetPosition;
                    d.Running = true;
                }

                d.State = State;
                return d;
            }

            // 2) Perdeu de vista: corre até o último lugar visto por alguns segundos.
            if (State == ZombieState.Perseguindo || State == ZombieState.Atacando)
            {
                _memoryTimer -= deltaTime;
                if (_memoryTimer > 0f && FlatDistance(position, LastKnownTarget) > ArriveDistance)
                {
                    State = ZombieState.Perseguindo;
                    d.State = State;
                    d.HasDestination = true;
                    d.Destination = LastKnownTarget;
                    d.Running = true;
                    return d;
                }
                StartInvestigating(LastKnownTarget, def);
            }

            // 3) Ouviu algo: vai ver o que foi.
            if (p.HeardNoise)
                StartInvestigating(p.NoisePosition, def);

            if (State == ZombieState.Investigando)
            {
                if (FlatDistance(position, _investigatePos) > ArriveDistance)
                {
                    d.HasDestination = true;
                    d.Destination = _investigatePos;
                    d.Running = false;
                }
                else
                {
                    _searchTimer -= deltaTime;
                    if (_searchTimer <= 0f)
                    {
                        State = ZombieState.Vagando;
                        _hasWanderTarget = false;
                        _wanderTimer = 0f;
                    }
                }

                if (State == ZombieState.Investigando)
                {
                    d.State = State;
                    return d;
                }
            }

            // 4) Vagando: escolhe um ponto perto de casa de vez em quando.
            State = ZombieState.Vagando;
            _wanderTimer -= deltaTime;
            if (!_hasWanderTarget || _wanderTimer <= 0f)
            {
                double angle = _rng.NextDouble() * Mathf.PI * 2f;
                float dist = (float)_rng.NextDouble() * def.wanderRadius;
                _wanderTarget = Home + new Vector3(Mathf.Cos((float)angle) * dist, 0f, Mathf.Sin((float)angle) * dist);
                _hasWanderTarget = true;
                _wanderTimer = Mathf.Lerp(def.wanderIntervalMin, Mathf.Max(def.wanderIntervalMin, def.wanderIntervalMax), (float)_rng.NextDouble());
            }

            d.State = State;
            if (FlatDistance(position, _wanderTarget) > 0.5f)
            {
                d.HasDestination = true;
                d.Destination = _wanderTarget;
            }
            return d;
        }

        private void StartInvestigating(Vector3 position, ZombieDefinition def)
        {
            State = ZombieState.Investigando;
            _investigatePos = position;
            _searchTimer = def.searchSeconds;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }
    }
}
