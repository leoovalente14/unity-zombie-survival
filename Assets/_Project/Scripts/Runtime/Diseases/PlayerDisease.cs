using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Diseases
{
    /// <summary>
    /// Liga as regras das doenças (DiseaseLogic) ao jogador e à rede.
    ///
    /// "Jogador pede, servidor decide": só o servidor sorteia e calcula. A cada tick ele faz a infecção crescer,
    /// a intoxicação diminuir e aplica os efeitos no PlayerVitals (fome/sede mais rápidas, sem regenerar, dano).
    /// Quem chama de fora: o zumbi (ServerBite, quando o soco acerta) e o inventário (ServerConsume, ao comer/beber/tomar remédio).
    /// O dono recebe os números por SyncVars só para a HUD, e um aviso curto quando algo acontece.
    /// </summary>
    public sealed class PlayerDisease : TickNetworkBehaviour
    {
        /// <summary>Doenças do jogador desta máquina (null até ele nascer). A HUD usa isto.</summary>
        public static PlayerDisease Local { get; private set; }

        /// <summary>(Dono) aconteceu algo ("Você foi infectado!", "Antibiótico tomado"...). A HUD mostra no meio da tela.</summary>
        public static event Action<string> Notice;

        [SerializeField] private DiseaseSettings settings;

        private readonly SyncVar<float> _infection = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _poison = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _hold = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));

        /// <summary>Estado oficial (só é usado no servidor).</summary>
        private DiseaseState _state;
        private PlayerVitals _vitals;
        private float _pushTimer;

        public DiseaseSettings Settings => settings;
        public float Infection => _infection.Value;
        public float Poison => _poison.Value;
        /// <summary>Segundos que o antibiótico ainda segura a infecção.</summary>
        public float InfectionHoldSeconds => _hold.Value;
        public InfectionStage InfectionStage => settings != null ? DiseaseLogic.Stage(Infection, settings) : InfectionStage.Nenhuma;
        public PoisonStage PoisonStage => settings != null ? DiseaseLogic.PoisonStageOf(Poison, settings) : PoisonStage.Nenhuma;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            SetTickCallbacks(TickCallback.Tick);
            if (_vitals != null)
                _vitals.Revived += OnRevived;
        }

        private void OnDestroy()
        {
            if (_vitals != null)
                _vitals.Revived -= OnRevived;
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
            if (_vitals != null && _vitals.IsDead)
                return;

            float scale = _vitals != null ? _vitals.TimeScale : 1f; // F4 acelera fome/sede, a temperatura e as doenças
            float delta = (float)TimeManager.TickDelta * scale;
            DiseaseLogic.Tick(ref _state, settings, delta);
            ApplyEffects(delta);

            _pushTimer -= (float)TimeManager.TickDelta;
            if (_pushTimer <= 0f)
            {
                _pushTimer = 0.2f;
                Push();
            }
        }

        // ------------------------------------------------------------------ Servidor

        /// <summary>Estado completo (servidor). Usado pelo salvamento.</summary>
        public DiseaseState ServerState => _state;

        /// <summary>Carrega um estado salvo (servidor).</summary>
        [Server]
        public void ServerLoadState(DiseaseState state)
        {
            _state = state;
            ApplyEffects(0f);
            Push();
        }

        /// <summary>Golpe de zumbi acertou: sorteia a infecção (chance e quantidade vêm do tipo de zumbi).</summary>
        [Server]
        public void ServerBite(float chance, float amount)
        {
            if (settings == null || (_vitals != null && _vitals.IsDead))
                return;
            bool wasInfected = _state.Infection > 0f;
            if (!DiseaseLogic.Bite(ref _state, chance, amount, UnityEngine.Random.value))
                return;
            Push();
            TargetNotice(Owner, wasInfected ? "A mordida piorou a infecção!" : "Você foi INFECTADO pela mordida! Procure antibióticos.");
        }

        /// <summary>Bandagem suja no ferimento: sorteia a infecção. Quem chama mostra o aviso. Devolve true se infectou.</summary>
        [Server]
        public bool ServerInfectWound(float chance, float amount)
        {
            if (settings == null || (_vitals != null && _vitals.IsDead))
                return false;
            if (!DiseaseLogic.Bite(ref _state, chance, amount, UnityEngine.Random.value))
                return false;
            Push();
            return true;
        }

        /// <summary>Atalho de teste: infecta sem sorteio.</summary>
        [Server]
        public void ServerAddInfection(float amount)
        {
            if (settings == null)
                return;
            DiseaseLogic.Bite(ref _state, 1f, amount, 0f);
            Push();
            TargetNotice(Owner, $"Mordida de teste: infecção +{amount:0}%");
        }

        /// <summary>
        /// O jogador consumiu um item (o inventário já tirou o item): remédios curam; comida estragada e água suja podem intoxicar.
        /// </summary>
        [Server]
        public void ServerConsume(ItemDefinition item)
        {
            if (settings == null || item == null)
                return;
            if (item.cureInfection <= 0f && item.curePoison <= 0f && item.poison <= 0f)
                return;

            float infectionBefore = _state.Infection;
            float poisonBefore = _state.Poison;
            bool poisoned = DiseaseLogic.Consume(ref _state, settings, item.cureInfection, item.curePoison,
                item.poisonChance, item.poison, UnityEngine.Random.value);
            ApplyEffects(0f);
            Push();

            if (poisoned)
                TargetNotice(Owner, poisonBefore > 0f ? "Isso fez mal de novo: a intoxicação piorou!" : $"Você passou mal: INTOXICADO pela {item.displayName.ToLowerInvariant()}.");
            else if (item.cureInfection > 0f)
                TargetNotice(Owner, infectionBefore <= 0f ? "Antibiótico tomado (você não estava infectado)."
                    : _state.Infection <= 0f ? "Infecção CURADA!" : $"Antibiótico: infecção caiu para {_state.Infection:0}% e parou por {settings.antibioticHoldMinutes:0} min.");
            else if (item.curePoison > 0f)
                TargetNotice(Owner, poisonBefore <= 0f ? "Remédio tomado (você não estava intoxicado)."
                    : _state.Poison <= 0f ? "Intoxicação CURADA!" : $"Intoxicação caiu para {_state.Poison:0}%.");
        }

        /// <summary>Sem doenças (ao renascer).</summary>
        [Server]
        public void ServerReset()
        {
            _state = default;
            ApplyEffects(0f);
            Push();
        }

        // ------------------------------------------------------------------ Interno

        private void ApplyEffects(float delta)
        {
            if (_vitals == null)
                return;
            DiseaseEffects e = settings != null ? DiseaseLogic.Effects(_state, settings) : DiseaseEffects.None;
            _vitals.DiseaseHungerMultiplier = e.HungerMultiplier;
            _vitals.DiseaseThirstMultiplier = e.ThirstMultiplier;
            _vitals.DiseaseBlocksRegen = e.BlocksRegen;
            float damage = e.DamagePerSecond * delta;
            if (damage > 0f)
                _vitals.ApplyDamage(damage);
        }

        private void Push()
        {
            _infection.Value = _state.Infection;
            _poison.Value = _state.Poison;
            _hold.Value = _state.InfectionHold;
        }

        private void OnRevived(PlayerVitals vitals)
        {
            if (IsServerInitialized)
                ServerReset();
        }

        [TargetRpc]
        private void TargetNotice(NetworkConnection conn, string message) => Notice?.Invoke(message);
    }
}
