using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using UnityEngine;
using ZombieSurvival.Diseases;
using ZombieSurvival.Items;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Bleeding
{
    /// <summary>
    /// Liga as regras do sangramento (BleedingLogic) ao jogador e à rede.
    ///
    /// "Jogador pede, servidor decide": só o servidor sorteia, tira vida e suja a bandagem.
    /// Quem chama de fora: o zumbi (ServerHit, quando o soco acerta) e o inventário (ServerUseBandage / ServerCloseWound).
    /// O dono recebe os números por SyncVars só para a HUD, e um aviso curto quando algo acontece.
    /// </summary>
    public sealed class PlayerBleeding : TickNetworkBehaviour, IStatusSource
    {
        /// <summary>Ferimento do jogador desta máquina (null até ele nascer). A HUD usa isto.</summary>
        public static PlayerBleeding Local { get; private set; }

        /// <summary>(Dono) aconteceu algo. O bool diz se é notícia boa.</summary>
        public static event Action<string, bool> Notice;

        [SerializeField] private BleedingSettings settings;

        private readonly SyncVar<float> _bleeding = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<BandageStatus> _bandage = new SyncVar<BandageStatus>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _cleanLeft = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _healLeft = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));

        /// <summary>Estado oficial (só é usado no servidor).</summary>
        private BleedingState _state;
        private PlayerVitals _vitals;
        private PlayerDisease _disease;
        private PlayerInventory _inventory;
        private float _pushTimer;

        public BleedingSettings Settings => settings;
        public float Bleeding => _bleeding.Value;
        public BandageStatus Bandage => _bandage.Value;
        public float CleanSeconds => _cleanLeft.Value;
        public float HealSeconds => _healLeft.Value;
        public BleedingStage Stage => settings != null ? BleedingLogic.Stage(Bleeding, settings) : BleedingStage.Nenhum;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            _disease = GetComponent<PlayerDisease>();
            _inventory = GetComponent<PlayerInventory>();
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
            if (!IsServerInitialized || settings == null || IsDead)
                return;

            float scale = _vitals != null ? _vitals.TimeScale : 1f; // F4 também acelera o ferimento
            bool wasDirty = _state.IsDirty;
            BleedingTickResult r = BleedingLogic.Tick(ref _state, settings, (float)TimeManager.TickDelta * scale);

            if (!wasDirty && _state.IsDirty)
                TargetNotice(Owner, "A bandagem ficou SUJA. Troque por uma limpa para não infeccionar.", false);
            for (int i = 0; i < r.InfectionRolls; i++)
            {
                if (Infect(settings.dirtyWearChance, settings.dirtyWearInfection))
                    TargetNotice(Owner, "A bandagem suja está INFECCIONANDO o ferimento! Troque por uma limpa.", false);
            }
            if (r.Healed)
            {
                ReturnDirtyBandage();
                TargetNotice(Owner, "O ferimento fechou. A bandagem usada voltou suja para o inventário.", true);
            }

            _pushTimer -= (float)TimeManager.TickDelta;
            if (_pushTimer <= 0f || r.Healed)
                Push();

            // Por último: o dano pode matar, e a morte zera o ferimento.
            if (r.Damage > 0f && _vitals != null)
                _vitals.ApplyDamage(r.Damage);
        }

        /// <summary>Ícone de sangramento na HUD: sangrando (leve/grave) ou com a bandagem suja.</summary>
        public void GetStatuses(List<StatusEntry> list)
        {
            if (Bandage == BandageStatus.Suja)
                list.Add(new StatusEntry(StatusKind.Sangramento, StatusSeverity.Leve, "bandagem suja"));
            else if (Stage != BleedingStage.Nenhum)
                list.Add(new StatusEntry(StatusKind.Sangramento, Stage == BleedingStage.Grave ? StatusSeverity.Grave : StatusSeverity.Leve,
                    $"{Mathf.CeilToInt(Bleeding)}%"));
        }

        // ------------------------------------------------------------------ Servidor

        /// <summary>Estado completo (servidor). Usado pelo salvamento.</summary>
        public BleedingState ServerState => _state;

        /// <summary>(Servidor) há sangue saindo agora (sem bandagem).</summary>
        public bool ServerIsBleeding => _state.Bleeding > 0f;

        /// <summary>Carrega um estado salvo (servidor).</summary>
        [Server]
        public void ServerLoadState(BleedingState state)
        {
            _state = state;
            Push();
        }

        /// <summary>Golpe acertou: sorteia o ferimento (chance e quantidade vêm do tipo de zumbi).</summary>
        [Server]
        public void ServerHit(float chance, float amount)
        {
            if (settings == null || IsDead)
                return;
            BleedingStage before = BleedingLogic.Stage(_state.Bleeding, settings);
            if (!BleedingLogic.Hit(ref _state, chance, amount, UnityEngine.Random.value, out bool bandageLost))
                return;
            if (bandageLost)
                ReturnDirtyBandage();
            Push();

            BleedingStage now = BleedingLogic.Stage(_state.Bleeding, settings);
            if (bandageLost)
                TargetNotice(Owner, "O golpe arrancou a bandagem: você voltou a SANGRAR!", false);
            else if (now == BleedingStage.Grave && before != BleedingStage.Grave)
                TargetNotice(Owner, "Sangramento GRAVE! Não vai parar sozinho: use uma bandagem.", false);
            else if (before == BleedingStage.Nenhum)
                TargetNotice(Owner, "Você está SANGRANDO! Use uma bandagem.", false);
        }

        /// <summary>Esta bandagem serve agora? (Chamado antes de gastar o item.)</summary>
        [Server]
        public InventoryResult ServerCheckBandage(bool clean)
        {
            if (BleedingLogic.CanBandage(_state, clean))
                return InventoryResult.Ok;
            return _state.HasWound ? InventoryResult.JaTemBandagem : InventoryResult.SemFerimento;
        }

        /// <summary>Coloca a bandagem (o inventário já gastou o item).</summary>
        [Server]
        public void ServerUseBandage(bool clean)
        {
            if (settings == null || !BleedingLogic.ApplyBandage(ref _state, settings, clean, out bool returnedOld))
                return;
            if (returnedOld)
                ReturnDirtyBandage();
            Push();

            if (!clean && Infect(settings.dirtyApplyChance, settings.dirtyApplyInfection))
                TargetNotice(Owner, "Sangramento estancado, mas a bandagem suja INFECCIONOU o ferimento!", false);
            else if (!clean)
                TargetNotice(Owner, "Sangramento estancado com bandagem SUJA: troque logo por uma limpa.", false);
            else
                TargetNotice(Owner, returnedOld ? "Bandagem trocada. A suja voltou para o inventário." : "Sangramento estancado.", true);
        }

        /// <summary>Kit médico: fecha o ferimento de vez.</summary>
        [Server]
        public void ServerCloseWound()
        {
            if (!_state.HasWound)
                return;
            if (BleedingLogic.CloseWound(ref _state))
                ReturnDirtyBandage();
            Push();
            TargetNotice(Owner, "Ferimento tratado.", true);
        }

        /// <summary>Sem ferimento (ao morrer e ao renascer).</summary>
        [Server]
        public void ServerReset()
        {
            _state = default;
            Push();
        }

        // ------------------------------------------------------------------ Interno

        private bool IsDead => _vitals != null && _vitals.IsDead;

        private bool Infect(float chance, float amount) => _disease != null && _disease.ServerInfectWound(chance, amount);

        private void ReturnDirtyBandage()
        {
            if (_inventory != null && settings.dirtyBandage != null)
                _inventory.ServerGiveBack(settings.dirtyBandage, 1);
        }

        private void Push()
        {
            _pushTimer = 0.2f;
            _bleeding.Value = _state.Bleeding;
            _bandage.Value = BleedingLogic.Bandage(_state);
            _cleanLeft.Value = _state.CleanLeft;
            _healLeft.Value = _state.HealLeft;
        }

        private void OnRevived(PlayerVitals vitals)
        {
            if (IsServerInitialized)
                ServerReset();
        }

        [TargetRpc]
        private void TargetNotice(NetworkConnection conn, string message, bool good) => Notice?.Invoke(message, good);
    }
}
