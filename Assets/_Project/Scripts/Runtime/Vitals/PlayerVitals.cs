using System;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using UnityEngine;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;

namespace ZombieSurvival.Vitals
{
    /// <summary>
    /// Liga as regras de vida/fome/sede (VitalsLogic) à rede.
    ///
    /// "Jogador pede, servidor decide": só o servidor muda esses valores. A cada tick ele roda
    /// VitalsLogic.Tick e copia o resultado para SyncVars, que o FishNet envia aos clientes.
    /// O cliente só lê (para a HUD). Comer, beber, levar dano etc. são chamados no servidor.
    ///
    /// A stamina NÃO fica aqui: ela mora no PlayerMotor, porque o cliente precisa prever a corrida.
    /// </summary>
    public sealed class PlayerVitals : TickNetworkBehaviour
    {
        /// <summary>Vitals do jogador desta máquina (null até ele nascer). A HUD usa isto.</summary>
        public static PlayerVitals Local { get; private set; }
        /// <summary>(Servidor) todos os jogadores vivos ou mortos na partida. Zumbis usam para procurar alvos.</summary>
        public static readonly System.Collections.Generic.List<PlayerVitals> ServerPlayers = new System.Collections.Generic.List<PlayerVitals>();

        [SerializeField] private VitalsSettings settings;

        /// <summary>Disparado (servidor e clientes) quando a vida chega a zero.</summary>
        public event Action<PlayerVitals> Died;
        /// <summary>Disparado (servidor e clientes) quando o jogador volta à vida.</summary>
        public event Action<PlayerVitals> Revived;

        // Vida: todos veem (no futuro, barra de vida de outros jogadores / efeitos).
        private readonly SyncVar<float> _health = new SyncVar<float>(new SyncTypeSettings(0.1f));
        // Fome, sede e velocidade do tempo: só o dono precisa saber.
        private readonly SyncVar<float> _hunger = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _thirst = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _timeScale = new SyncVar<float>(1f, new SyncTypeSettings(ReadPermission.OwnerOnly));

        /// <summary>Estado oficial (só é usado no servidor).</summary>
        private VitalsState _state;
        private PlayerMotor _motor;
        private PlayerProgression _progression;

        public VitalsSettings Settings => settings;
        public float Health => _health.Value;
        /// <summary>Vida máxima agora, contando a Vitalidade.</summary>
        public float MaxHealth => settings.maxHealth + (_progression != null ? _progression.HealthBonus : 0f);
        public float Hunger => _hunger.Value;
        public float Thirst => _thirst.Value;
        public bool IsDead => _health.Value <= 0f;
        /// <summary>Multiplicador do tempo de fome/sede (1 = normal). Só para testes.</summary>
        public float TimeScale => _timeScale.Value;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _progression = GetComponent<PlayerProgression>();
            _health.OnChange += OnHealthChanged;
            SetTickCallbacks(TickCallback.Tick);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _state = VitalsLogic.Full(settings);
            PushState();
            if (!ServerPlayers.Contains(this))
                ServerPlayers.Add(this);
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            ServerPlayers.Remove(this);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner)
                Local = this;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (Local == this)
                Local = null;
        }

        protected override void TimeManager_OnTick()
        {
            if (!IsServerInitialized || settings == null)
                return;

            bool running = _motor != null && _motor.State.Running;
            float delta = (float)TimeManager.TickDelta * _timeScale.Value;
            VitalsLogic.Tick(ref _state, settings, running, delta, ThirstMultiplier * DiseaseThirstMultiplier,
                DiseaseHungerMultiplier, !DiseaseBlocksRegen);
            PushState();
        }

        // ------------------------------------------------------------------ Comandos (só servidor)

        [Server]
        public void ApplyDamage(float amount)
        {
            VitalsLogic.Damage(ref _state, settings, amount);
            PushState();
        }

        [Server]
        public void Heal(float amount)
        {
            VitalsLogic.Heal(ref _state, settings, amount);
            PushState();
        }

        [Server]
        public void Eat(float amount)
        {
            VitalsLogic.Eat(ref _state, settings, amount);
            PushState();
        }

        [Server]
        public void Drink(float amount)
        {
            VitalsLogic.Drink(ref _state, settings, amount);
            PushState();
        }

        /// <summary>Enche tudo e revive. Provisório: o renascimento de verdade vem no Sistema 8.</summary>
        [Server]
        public void RestoreAll()
        {
            _state = VitalsLogic.Full(settings, _state.MaxHealthBonus);
            PushState();
        }

        [Server]
        public void ServerSetMaxHealthBonus(float bonus)
        {
            VitalsLogic.SetMaxHealthBonus(ref _state, settings, bonus);
            PushState();
        }

        /// <summary>(Servidor) multiplicador da sede, ajustado pela temperatura (calor = mais sede).</summary>
        public float ThirstMultiplier { get; set; } = 1f;

        /// <summary>(Servidor) multiplicadores e bloqueio de regeneração vindos das doenças (Sistema 11).</summary>
        public float DiseaseThirstMultiplier { get; set; } = 1f;
        public float DiseaseHungerMultiplier { get; set; } = 1f;
        public bool DiseaseBlocksRegen { get; set; }

        /// <summary>Estado completo (servidor). Usado pelo salvamento.</summary>
        public VitalsState ServerState => _state;

        /// <summary>Carrega um estado salvo (servidor).</summary>
        [Server]
        public void ServerLoadState(VitalsState state)
        {
            _state = state;
            PushState();
        }

        [Server]
        public void SetTimeScale(float scale)
        {
            _timeScale.Value = Mathf.Max(0f, scale);
        }

        // ------------------------------------------------------------------ Interno

        /// <summary>Copia o estado oficial para as SyncVars (o FishNet só envia o que mudou).</summary>
        private void PushState()
        {
            _health.Value = _state.Health;
            _hunger.Value = _state.Hunger;
            _thirst.Value = _state.Thirst;
        }

        private void OnHealthChanged(float prev, float next, bool asServer)
        {
            // No host esta função roda duas vezes; vale a do servidor: na do cliente o FishNet já entrega
            // prev igual ao valor novo, e a morte nunca seria percebida.
            if (!asServer && IsServerInitialized)
                return;

            if (prev > 0f && next <= 0f)
                Died?.Invoke(this);
            else if (prev <= 0f && next > 0f)
                Revived?.Invoke(this);
        }
    }
}
