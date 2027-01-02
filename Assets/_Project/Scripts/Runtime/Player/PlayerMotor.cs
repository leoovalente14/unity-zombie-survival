using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Prediction;
using FishNet.Transporting;
using FishNet.Utility.Template;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Progression;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Liga as regras do movimento (MovementLogic) à rede (FishNet) e ao corpo físico (CharacterController).
    ///
    /// Como funciona ("jogador pede, servidor decide"):
    /// 1. A cada tick, o dono do personagem monta um MoveCommand com o que está apertando.
    /// 2. [Replicate] envia esse pedido ao servidor e já simula localmente (previsão), para não ter atraso.
    /// 3. O servidor simula o mesmo pedido e é a palavra final.
    /// 4. [Reconcile] o servidor devolve a posição/estado oficial; se o cliente errou a previsão, ele se corrige.
    ///
    /// No single player o jogo roda como "host" (servidor + cliente na mesma máquina), então é tudo instantâneo,
    /// mas o código já está pronto para multiplayer.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerMotor : TickNetworkBehaviour
    {
        #region Dados de rede
        /// <summary>Pedido do jogador para um tick (vai do cliente para o servidor).</summary>
        public struct ReplicateData : IReplicateData
        {
            public Vector2 Move;
            public bool Run;
            public bool Jump;
            public bool Crouch;
            public float Yaw;

            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }

        /// <summary>Estado oficial calculado pelo servidor (vai do servidor para o cliente).</summary>
        public struct ReconcileData : IReconcileData
        {
            public Vector3 Position;
            public float Yaw;
            public Vector3 Velocity;
            public bool Grounded;
            public bool Crouching;
            public StaminaState Stamina;

            private uint _tick;
            public void Dispose() { }
            public uint GetTick() => _tick;
            public void SetTick(uint value) => _tick = value;
        }
        #endregion

        [SerializeField] private MovementSettings settings;
        [Tooltip("Números da stamina. Vazio = stamina infinita.")]
        [SerializeField] private StaminaSettings staminaSettings;
        [Tooltip("Parte visual do personagem (filho). A rede suaviza só ela, então a câmera deve segui-la.")]
        [SerializeField] private Transform visualRoot;

        /// <summary>Estado atual do movimento (somente leitura para outros scripts, ex.: câmera e animação).</summary>
        public MotorState State => _state;
        public MovementSettings Settings => settings;
        public StaminaSettings StaminaSettings => staminaSettings;
        /// <summary>Objeto visual suavizado; use para câmera e efeitos.</summary>
        public Transform VisualRoot => visualRoot != null ? visualRoot : transform;
        /// <summary>Altura atual dos olhos, relativa aos pés.</summary>
        public float EyeHeight => MovementLogic.GetHeight(_state, settings) - settings.eyeOffsetFromTop;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerTemperature _temperature;
        private PlayerProgression _progression;
        private MotorState _state;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
            _vitals = GetComponent<PlayerVitals>();
            _inventory = GetComponent<PlayerInventory>();
            _temperature = GetComponent<PlayerTemperature>();
            _progression = GetComponent<PlayerProgression>();
            _state.Stamina = StaminaLogic.Full(staminaSettings);
            // Só o dono lê os controles; liga em OnStartClient.
            if (_input != null)
                _input.enabled = false;

            ApplyBodyHeight();
            SetTickCallbacks(TickCallback.Tick);
        }

        public override void OnStartClient()
        {
            base.OnStartClient();

            if (IsOwner && _input != null)
            {
                _input.enabled = true;
                _input.SetLook(transform.eulerAngles.y, 0f);

                PlayerCameraRig rig = PlayerCameraRig.Instance;
                if (rig != null)
                    rig.SetTarget(this, _input);
                else
                    Debug.LogWarning("[PlayerMotor] Nenhum PlayerCameraRig na cena. Rode 'Zombie Survival > Montar cena de teste de movimento'.");
            }
        }

        public override void OnStopClient()
        {
            base.OnStopClient();

            if (IsOwner && PlayerCameraRig.Instance != null)
                PlayerCameraRig.Instance.ClearTarget(this);
        }

        protected override void TimeManager_OnTick()
        {
            PerformReplicate(BuildReplicateData());
            CreateReconcile();
        }

        /// <summary>Monta o pedido deste tick. Só o dono tem o que pedir.</summary>
        private ReplicateData BuildReplicateData()
        {
            if (!IsOwner || _input == null)
                return default;

            return new ReplicateData
            {
                Move = _input.Move,
                Run = _input.RunHeld,
                Jump = _input.ConsumeJump(),
                Crouch = _input.CrouchWanted,
                Yaw = _input.Yaw,
            };
        }

        public override void CreateReconcile()
        {
            ReconcileData rd = new ReconcileData
            {
                Position = transform.position,
                Yaw = transform.eulerAngles.y,
                Velocity = _state.Velocity,
                Grounded = _state.Grounded,
                Crouching = _state.Crouching,
                Stamina = _state.Stamina,
            };
            PerformReconcile(rd);
        }

        [Replicate]
        private void PerformReplicate(ReplicateData rd, ReplicateState state = ReplicateState.Invalid, Channel channel = Channel.Unreliable)
        {
            // Sem pedido conhecido (ex.: pacote ainda não chegou): não inventa movimento,
            // só aplica a gravidade para o CharacterController continuar atualizando colisões.
            bool hasInput = state.ContainsCreated();
            if (!hasInput)
                rd.Yaw = transform.eulerAngles.y;

            // Morto não anda (o renascimento de verdade vem no Sistema 8).
            if (_vitals != null && _vitals.IsDead)
            {
                rd.Move = Vector2.zero;
                rd.Run = false;
                rd.Jump = false;
            }

            float delta = (float)TimeManager.TickDelta;

            MoveCommand cmd = new MoveCommand
            {
                Move = hasInput ? rd.Move : Vector2.zero,
                Run = hasInput && rd.Run,
                Jump = hasInput && rd.Jump,
                Crouch = hasInput ? rd.Crouch : _state.Crouching,
                Yaw = rd.Yaw,
            };

            transform.rotation = Quaternion.Euler(0f, cmd.Yaw, 0f);

            bool wasCrouching = _state.Crouching;
            // Peso carregado (Sistema 3): mais lento, gasta mais stamina, sobrecarregado não corre/pula.
            CarryModifiers carry = _inventory != null ? _inventory.Carry : CarryModifiers.None;
            // Frio (Sistema 10): correr e pular cansam mais.
            if (_temperature != null)
                carry.StaminaCostMultiplier *= _temperature.StaminaCostMultiplier;
            // Fôlego (Sistema 15): mais stamina.
            if (_progression != null)
                _state.Stamina.MaxBonus = _progression.StaminaBonus;
            Vector3 displacement = MovementLogic.Step(ref _state, cmd, settings, staminaSettings, carry, CanStandUp(), delta);
            if (wasCrouching != _state.Crouching)
                ApplyBodyHeight();

            CollisionFlags flags = _controller.Move(displacement);
            MovementLogic.AfterMove(ref _state, _controller.isGrounded, (flags & CollisionFlags.Above) != 0);
        }

        [Reconcile]
        private void PerformReconcile(ReconcileData rd, Channel channel = Channel.Unreliable)
        {
            _state.Velocity = rd.Velocity;
            _state.Grounded = rd.Grounded;
            _state.Crouching = rd.Crouching;
            _state.Stamina = rd.Stamina;
            ApplyBodyHeight();

            // O CharacterController precisa ser desligado para aceitar uma posição nova na hora.
            _controller.enabled = false;
            transform.SetPositionAndRotation(rd.Position, Quaternion.Euler(0f, rd.Yaw, 0f));
            _controller.enabled = true;
        }

        /// <summary>
        /// Leva o jogador para outro lugar (renascer, carregar save). Só o servidor decide;
        /// o cliente recebe a posição nova pela correção normal (Reconcile) e o ângulo da câmera por TargetRpc.
        /// </summary>
        [Server]
        public void ServerTeleport(Vector3 position, float yaw)
        {
            _state.Velocity = Vector3.zero;
            _state.Stamina = StaminaLogic.Full(staminaSettings, _progression != null ? _progression.StaminaBonus : 0f);
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            _controller.enabled = true;
            if (Owner.IsValid)
                TargetSetLook(Owner, yaw);
        }

        [TargetRpc]
        private void TargetSetLook(NetworkConnection conn, float yaw)
        {
            if (_input != null)
                _input.SetLook(yaw, 0f);
        }

        /// <summary>Ajusta a cápsula de colisão para a altura de pé ou agachado (os pés ficam no lugar).</summary>
        private void ApplyBodyHeight()
        {
            if (settings == null || _controller == null)
                return;

            float height = MovementLogic.GetHeight(_state, settings);
            _controller.height = height;
            _controller.center = new Vector3(0f, height * 0.5f, 0f);
        }

        /// <summary>Verifica se há espaço acima da cabeça para levantar.</summary>
        private bool CanStandUp()
        {
            if (!_state.Crouching)
                return true;

            float radius = _controller.radius * 0.95f;
            Vector3 origin = transform.position + Vector3.up * (settings.crouchingHeight - radius);
            float distance = settings.standingHeight - settings.crouchingHeight;

            // O SphereCast ignora o próprio corpo porque começa dentro dele.
            return !Physics.SphereCast(origin, radius, Vector3.up, out _, distance, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
