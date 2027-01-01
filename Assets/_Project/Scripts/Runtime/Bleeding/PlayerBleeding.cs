using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using UnityEngine;
using ZombieSurvival.Diseases;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Bleeding
{
    /// <summary>
    /// Liga as regras do sangramento (BleedingLogic) ao jogador e à rede.
    ///
    /// "Jogador pede, servidor decide": só o servidor sorteia, tira vida e estanca.
    /// Quem chama de fora: o zumbi (ServerHit, quando o soco acerta) e o inventário (ServerBandage / ServerCloseWound).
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

        /// <summary>Estado oficial (só é usado no servidor).</summary>
        private float _state;
        private PlayerVitals _vitals;
        private PlayerDisease _disease;
        private float _pushTimer;

        public BleedingSettings Settings => settings;
        public float Bleeding => _bleeding.Value;
        public BleedingStage Stage => settings != null ? BleedingLogic.Stage(Bleeding, settings) : BleedingStage.Nenhum;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            _disease = GetComponent<PlayerDisease>();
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
            float damage = BleedingLogic.Tick(ref _state, settings, (float)TimeManager.TickDelta * scale);

            _pushTimer -= (float)TimeManager.TickDelta;
            if (_pushTimer <= 0f)
                Push();

            // Por último: o dano pode matar, e a morte zera o ferimento.
            if (damage > 0f && _vitals != null)
                _vitals.ApplyDamage(damage);
        }

        /// <summary>Ícone de sangramento na HUD: leve ou grave.</summary>
        public void GetStatuses(List<StatusEntry> list)
        {
            if (Stage != BleedingStage.Nenhum)
                list.Add(new StatusEntry(StatusKind.Sangramento, Stage == BleedingStage.Grave ? StatusSeverity.Grave : StatusSeverity.Leve,
                    $"{Mathf.CeilToInt(Bleeding)}%"));
        }

        // ------------------------------------------------------------------ Servidor

        /// <summary>Estado completo (servidor). Usado pelo salvamento.</summary>
        public float ServerState => _state;

        /// <summary>(Servidor) há sangue saindo agora.</summary>
        public bool ServerIsBleeding => _state > 0f;

        /// <summary>Carrega um estado salvo (servidor).</summary>
        [Server]
        public void ServerLoadState(float bleeding)
        {
            _state = bleeding;
            Push();
        }

        /// <summary>Golpe acertou: sorteia o ferimento (chance e quantidade vêm do tipo de zumbi).</summary>
        [Server]
        public void ServerHit(float chance, float amount)
        {
            if (settings == null || IsDead)
                return;
            BleedingStage before = BleedingLogic.Stage(_state, settings);
            if (!BleedingLogic.Hit(ref _state, chance, amount, UnityEngine.Random.value))
                return;
            Push();

            BleedingStage now = BleedingLogic.Stage(_state, settings);
            if (now == BleedingStage.Grave && before != BleedingStage.Grave)
                TargetNotice(Owner, "Sangramento GRAVE! Não vai parar sozinho: use uma bandagem.", false);
            else if (before == BleedingStage.Nenhum)
                TargetNotice(Owner, "Você está SANGRANDO! Use uma bandagem.", false);
        }

        /// <summary>Usou uma bandagem (o inventário já gastou o item): estanca na hora; a suja pode infeccionar.</summary>
        [Server]
        public void ServerBandage(bool clean)
        {
            if (settings == null || !ServerIsBleeding)
                return;
            _state = 0f;
            Push();

            if (clean)
                TargetNotice(Owner, "Sangramento estancado.", true);
            else if (_disease != null && _disease.ServerInfectWound(settings.dirtyInfectionChance, settings.dirtyInfectionAmount))
                TargetNotice(Owner, "Sangramento estancado, mas a bandagem suja INFECCIONOU o ferimento!", false);
            else
                TargetNotice(Owner, "Sangramento estancado. Desta vez a bandagem suja não infeccionou.", true);
        }

        /// <summary>Kit médico: estanca sem risco.</summary>
        [Server]
        public void ServerCloseWound()
        {
            if (!ServerIsBleeding)
                return;
            _state = 0f;
            Push();
            TargetNotice(Owner, "Ferimento tratado.", true);
        }

        /// <summary>Sem ferimento (ao morrer e ao renascer).</summary>
        [Server]
        public void ServerReset()
        {
            _state = 0f;
            Push();
        }

        // ------------------------------------------------------------------ Interno

        private bool IsDead => _vitals != null && _vitals.IsDead;

        private void Push()
        {
            _pushTimer = 0.2f;
            _bleeding.Value = _state;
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
