using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Utility.Template;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;
using ZombieSurvival.World;

namespace ZombieSurvival.Temperature
{
    /// <summary>
    /// Liga as regras de temperatura (TemperatureLogic) ao jogador e à rede.
    ///
    /// "Jogador pede, servidor decide": só o servidor calcula. A cada tick ele junta o que está em volta
    /// (hora do dia, abrigo, água, fogueiras, roupas vestidas, correndo), atualiza o corpo e aplica os efeitos:
    /// - frio: stamina gasta mais (o PlayerMotor lê StaminaCostMultiplier dos dois lados, por isso o Status é sincronizado);
    /// - calor: sede cai mais rápido (PlayerVitals.ThirstMultiplier);
    /// - hipotermia/insolação: perde vida.
    /// O dono recebe os números por SyncVars só para a HUD.
    /// </summary>
    public sealed class PlayerTemperature : TickNetworkBehaviour
    {
        /// <summary>Temperatura do jogador desta máquina (null até ele nascer). A HUD usa isto.</summary>
        public static PlayerTemperature Local { get; private set; }

        [SerializeField] private TemperatureSettings settings;
        [Tooltip("Altura (m) do ponto do corpo usado para medir áreas e fogueiras (peito).")]
        [SerializeField] private float sampleHeight = 1f;

        private readonly SyncVar<float> _body = new SyncVar<float>(37f, new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _felt = new SyncVar<float>(20f, new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _air = new SyncVar<float>(20f, new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _wetness = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _insulation = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<float> _rate = new SyncVar<float>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private readonly SyncVar<byte> _flags = new SyncVar<byte>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        // O status muda o gasto de stamina, que o cliente prevê: precisa estar no dono e no servidor.
        private readonly SyncVar<byte> _status = new SyncVar<byte>(new SyncTypeSettings(ReadPermission.OwnerOnly));

        private const byte FlagSheltered = 1;
        private const byte FlagInWater = 2;
        private const byte FlagNearFire = 4;

        /// <summary>Estado oficial (só é usado no servidor).</summary>
        private TemperatureState _state;
        private PlayerVitals _vitals;
        private PlayerMotor _motor;
        private PlayerInventory _inventory;
        private float _pushTimer;
        /// <summary>Segundos que a refeição quente ainda ajuda (servidor). Não vai para o save.</summary>
        private float _mealSeconds;

        public TemperatureSettings Settings => settings;
        public float Body => _body.Value;
        public float Felt => _felt.Value;
        public float Air => _air.Value;
        public float Wetness => _wetness.Value;
        public float Insulation => _insulation.Value;
        /// <summary>°C por minuto que o corpo está mudando (negativo = esfriando).</summary>
        public float RatePerMinute => _rate.Value;
        public bool Sheltered => (_flags.Value & FlagSheltered) != 0;
        public bool InWater => (_flags.Value & FlagInWater) != 0;
        public bool NearFire => (_flags.Value & FlagNearFire) != 0;
        public TemperatureStatus Status => (TemperatureStatus)_status.Value;

        public float StaminaCostMultiplier => settings != null ? TemperatureLogic.StaminaCostMultiplier(Status, settings) : 1f;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            _motor = GetComponent<PlayerMotor>();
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

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (settings == null)
                return;
            _state = TemperatureLogic.Normal(settings);
            Push(default);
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

            float scale = _vitals != null ? _vitals.TimeScale : 1f; // F4 acelera fome/sede e também a temperatura
            float delta = (float)TimeManager.TickDelta * scale;

            _mealSeconds = Mathf.Max(0f, _mealSeconds - delta);
            TemperatureInputs inputs = GatherInputs();
            TemperatureLogic.Tick(ref _state, inputs, settings, delta);

            TemperatureStatus status = TemperatureLogic.Status(_state.Body, settings);
            if (_vitals != null)
            {
                _vitals.ThirstMultiplier = TemperatureLogic.ThirstMultiplier(status, settings);
                float damage = TemperatureLogic.DamagePerSecond(_state.Body, settings) * delta;
                if (damage > 0f)
                    _vitals.ApplyDamage(damage);
            }

            // Os números da HUD não precisam ir a cada tick; o status vai sempre que muda.
            _status.Value = (byte)status;
            _pushTimer -= (float)TimeManager.TickDelta;
            if (_pushTimer <= 0f)
            {
                _pushTimer = 0.2f;
                Push(inputs);
            }
        }

        // ------------------------------------------------------------------ Servidor

        /// <summary>Estado completo (servidor). Usado pelo salvamento.</summary>
        public TemperatureState ServerState => _state;

        /// <summary>Carrega um estado salvo (servidor).</summary>
        [Server]
        public void ServerLoadState(TemperatureState state)
        {
            _state = state;
            Push(GatherInputs());
        }

        public bool ServerMealActive => _mealSeconds > 0f;

        /// <summary>Comeu algo quente: ajuda contra o frio por um tempo. Não soma com a anterior, vale a mais longa.</summary>
        [Server]
        public void ServerWarmMeal(float minutes) => _mealSeconds = Mathf.Max(_mealSeconds, minutes * 60f);

        /// <summary>Corpo normal e seco (ao renascer).</summary>
        [Server]
        public void ServerReset()
        {
            if (settings == null)
                return;
            _state = TemperatureLogic.Normal(settings);
            _mealSeconds = 0f;
            if (_vitals != null)
                _vitals.ThirstMultiplier = 1f;
            _status.Value = (byte)TemperatureStatus.Normal;
            Push(GatherInputs());
        }

        /// <summary>Temperatura do ar agora (pela hora do dia, se a cena tiver ciclo).</summary>
        public float CurrentAir()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            if (settings == null)
                return 20f;
            if (cycle == null || cycle.Settings == null)
                return settings.airWithoutDayNight;
            return TemperatureLogic.AirAt(cycle.Hour, settings);
        }

        private TemperatureInputs GatherInputs()
        {
            Vector3 point = transform.position + Vector3.up * sampleHeight;
            TemperatureInputs inputs = new TemperatureInputs
            {
                Air = CurrentAir(),
                Heat = HeatSource.TotalHeatAt(point),
                Insulation = (_inventory != null ? _inventory.ServerClothingWarmth : 0f) + (_mealSeconds > 0f ? settings.mealWarmth : 0f),
                Running = _motor != null && _motor.State.Running,
            };
            TemperatureZone.Sample(point, ref inputs);
            if (Building.Building.IsSheltered(transform.position + Vector3.up * 0.5f))
                inputs.Sheltered = true; // teto da base
            // Pé dentro da água também molha (lago raso).
            if (!inputs.InWater)
            {
                TemperatureInputs feet = default;
                TemperatureZone.Sample(transform.position + Vector3.up * 0.2f, ref feet);
                inputs.InWater = feet.InWater;
            }
            return inputs;
        }

        private void Push(in TemperatureInputs inputs)
        {
            _body.Value = _state.Body;
            _felt.Value = _state.Felt;
            _air.Value = inputs.Air;
            _wetness.Value = _state.Wetness;
            _insulation.Value = inputs.Insulation;
            _rate.Value = settings != null ? TemperatureLogic.BodyRatePerMinute(_state.Body, _state.Felt, settings) : 0f;
            byte flags = 0;
            if (inputs.Sheltered) flags |= FlagSheltered;
            if (inputs.InWater) flags |= FlagInWater;
            if (settings != null && inputs.Heat >= settings.nearFireHeat) flags |= FlagNearFire;
            _flags.Value = flags;
        }

        private void OnRevived(PlayerVitals vitals)
        {
            if (IsServerInitialized)
                ServerReset();
        }
    }
}
