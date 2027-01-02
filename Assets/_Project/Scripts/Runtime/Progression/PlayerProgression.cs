using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Progression
{
    /// <summary>
    /// Liga os níveis à rede: o servidor soma XP (tempo vivo, zumbis mortos, itens fabricados) e decide os pontos;
    /// o dono só pede para gastar. Os outros sistemas perguntam os bônus aqui.
    /// </summary>
    public sealed class PlayerProgression : NetworkBehaviour
    {
        /// <summary>O jogador desta máquina (null até ele nascer). As telas usam isto.</summary>
        public static PlayerProgression Local { get; private set; }

        /// <summary>(Dono) ganhou XP por uma ação.</summary>
        public static event Action<float> XpGained;
        /// <summary>(Dono) subiu para este nível.</summary>
        public static event Action<int> LeveledUp;

        [SerializeField] private ProgressionSettings settings;

        private readonly SyncVar<float> _xp = new SyncVar<float>();
        private readonly SyncVar<int> _spent = new SyncVar<int>();
        private readonly SyncVar<int> _levelBeforeDeath = new SyncVar<int>();

        private PlayerVitals _vitals;
        private float _aliveSeconds;

        public ProgressionSettings Settings => settings;
        /// <summary>XP total acumulado.</summary>
        public float Xp => _xp.Value;
        /// <summary>Pontos gastos, no formato de ProgressionLogic.</summary>
        public int Spent => _spent.Value;
        public int Level => settings != null ? ProgressionLogic.LevelAt(_xp.Value, settings) : 1;
        public int PointsFree => ProgressionLogic.PointsFree(Level, _spent.Value);
        /// <summary>Nível antes da última morte (para a tela de morte). 0 = ainda não morreu.</summary>
        public int LevelBeforeDeath => _levelBeforeDeath.Value;

        // ------------------------------------------------------------------ Bônus

        public float HealthBonus => settings != null ? RankOf(Perk.Vitalidade) * settings.healthPerRank : 0f;
        public float StaminaBonus => settings != null ? RankOf(Perk.Folego) * settings.staminaPerRank : 0f;
        public float CarryBonus => settings != null ? RankOf(Perk.Forca) * settings.carryPerRank : 0f;
        /// <summary>Multiplica recuo e espalhamento das armas (1 = normal, menor = melhor).</summary>
        public float AimMultiplier => settings != null ? Mathf.Max(0f, 1f - RankOf(Perk.Mira) * settings.aimPerRank) : 1f;
        /// <summary>Multiplica o tempo de fabricar.</summary>
        public float CraftTimeMultiplier => settings != null ? Mathf.Max(0.1f, 1f - RankOf(Perk.Artesanato) * settings.craftPerRank) : 1f;

        /// <summary>Multiplica a fome e a sede que uma refeição quente mata.</summary>
        public float MealMultiplier => settings != null ? 1f + RankOf(Perk.Cozinha) * settings.cookPerRank : 1f;

        public int RankOf(Perk perk) => ProgressionLogic.RankOf(_spent.Value, perk);

        private void Awake() => _vitals = GetComponent<PlayerVitals>();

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

        private void Update()
        {
            if (!IsServerInitialized || settings == null || (_vitals != null && _vitals.IsDead))
                return;
            // De segundo em segundo: pedacinhos por quadro se perderiam no arredondamento de um XP alto.
            _aliveSeconds += Time.deltaTime;
            if (_aliveSeconds < 1f)
                return;
            AddXp(settings.xpPerMinuteAlive / 60f * _aliveSeconds);
            _aliveSeconds = 0f;
        }

        // ------------------------------------------------------------------ Dono pede

        public void RequestSpend(Perk perk) => ServerSpend(perk);

        [ServerRpc]
        private void ServerSpend(Perk perk)
        {
            if (settings == null || (_vitals != null && _vitals.IsDead))
                return;
            SetSpent(ProgressionLogic.Spend(Level, _spent.Value, perk, settings));
        }

        // ------------------------------------------------------------------ Servidor

        /// <summary>XP por uma ação (matar, fabricar...). Aparece na tela do dono. Morto não ganha.</summary>
        [Server]
        public void ServerReward(float amount)
        {
            if (settings == null || amount <= 0f || (_vitals != null && _vitals.IsDead))
                return;
            float before = _xp.Value;
            AddXp(amount);
            if (_xp.Value > before && Owner.IsValid)
                TargetXpGained(Owner, amount);
        }

        /// <summary>Morreu: perde parte do nível. Se os pontos gastos não couberem mais, voltam para redistribuir.</summary>
        [Server]
        public void ServerDied()
        {
            if (settings == null)
                return;
            _levelBeforeDeath.Value = Level;
            _xp.Value = ProgressionLogic.AfterDeath(_xp.Value, settings);
            SetSpent(ProgressionLogic.Validate(Level, _spent.Value));
        }

        /// <summary>Carrega do save. Os pontos são conferidos, caso os números do jogo tenham mudado.</summary>
        [Server]
        public void ServerLoadState(float xp, int spent)
        {
            if (settings == null)
                return;
            _xp.Value = ProgressionLogic.AddXp(0f, xp, settings);
            SetSpent(ProgressionLogic.Validate(Level, spent));
        }

        private void AddXp(float amount)
        {
            int before = Level;
            _xp.Value = ProgressionLogic.AddXp(_xp.Value, amount, settings);
            if (Level > before && Owner.IsValid)
                TargetLeveledUp(Owner, Level);
        }

        private void SetSpent(int spent)
        {
            _spent.Value = spent;
            if (_vitals != null)
                _vitals.ServerSetMaxHealthBonus(HealthBonus);
        }

        [TargetRpc]
        private void TargetXpGained(NetworkConnection conn, float amount) => XpGained?.Invoke(amount);

        [TargetRpc]
        private void TargetLeveledUp(NetworkConnection conn, int level) => LeveledUp?.Invoke(level);
    }
}
