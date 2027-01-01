using System;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Firearms;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Lê teclado, mouse e controle usando o Input System novo.
    /// Só fica ligado no jogador LOCAL (o dono do personagem). Não move nada:
    /// só guarda o que o jogador está pedindo, para o PlayerMotor e a câmera usarem.
    /// </summary>
    public sealed class PlayerInputReader : MonoBehaviour
    {
        [Header("Sensibilidade")]
        [Tooltip("Graus por pixel de movimento do mouse.")]
        [SerializeField] private float mouseSensitivity = 0.1f;
        [Tooltip("Graus por segundo com o analógico direito no máximo.")]
        [SerializeField] private float stickSensitivity = 180f;
        [SerializeField] private bool invertY;

        [Header("Limites da câmera")]
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        /// <summary>Disparado quando o jogador aperta a tecla de trocar 1ª/3ª pessoa.</summary>
        public event Action ToggleViewPressed;

        public Vector2 Move { get; private set; }
        public bool RunHeld { get; private set; }
        public bool CrouchWanted => _crouchToggled || _crouchHoldAction.IsPressed();
        /// <summary>Ângulo horizontal do olhar, em graus.</summary>
        public float Yaw { get; private set; }
        /// <summary>Ângulo vertical do olhar, em graus (negativo = olhando para cima).</summary>
        public float Pitch { get; private set; }

        /// <summary>Recuo da arma, em graus: soma por cima do olhar e volta sozinho (x = para cima, y = para a direita).</summary>
        public Vector2 Recoil { get; set; }
        /// <summary>Para onde a câmera e os tiros apontam: o olhar mais o recuo.</summary>
        public Quaternion AimRotation => Quaternion.Euler(Mathf.Clamp(Pitch - Recoil.x, -89f, 89f), Yaw + Recoil.y, 0f);
        /// <summary>Multiplica a sensibilidade (menor que 1 com zoom).</summary>
        public float LookScale { get; set; } = 1f;
        /// <summary>Mirando ou atirando não dá para correr.</summary>
        public bool BlockRun { get; set; }

        private InputAction _moveAction;
        private InputAction _lookMouseAction;
        private InputAction _lookStickAction;
        private InputAction _jumpAction;
        private InputAction _runAction;
        private InputAction _crouchToggleAction;
        private InputAction _crouchHoldAction;
        private InputAction _toggleViewAction;

        private bool _crouchToggled;
        private bool _jumpQueued;

        private void Awake()
        {
            // Os controles ficam definidos aqui no código para ficar fácil de ler.
            // No futuro dá para trocar por um arquivo .inputactions com tela de remapear teclas.
            _moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            _moveAction.AddBinding("<Gamepad>/leftStick");

            _lookMouseAction = new InputAction("LookMouse", InputActionType.PassThrough, "<Mouse>/delta", expectedControlType: "Vector2");
            _lookStickAction = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");

            _jumpAction = new InputAction("Jump", InputActionType.Button);
            _jumpAction.AddBinding("<Keyboard>/space");
            _jumpAction.AddBinding("<Gamepad>/buttonSouth");

            _runAction = new InputAction("Run", InputActionType.Button);
            _runAction.AddBinding("<Keyboard>/leftShift");
            _runAction.AddBinding("<Gamepad>/leftStickPress");

            _crouchToggleAction = new InputAction("CrouchToggle", InputActionType.Button);
            _crouchToggleAction.AddBinding("<Keyboard>/c");
            _crouchToggleAction.AddBinding("<Gamepad>/buttonEast");

            _crouchHoldAction = new InputAction("CrouchHold", InputActionType.Button, "<Keyboard>/leftCtrl");

            _toggleViewAction = new InputAction("ToggleView", InputActionType.Button);
            _toggleViewAction.AddBinding("<Keyboard>/v");
            _toggleViewAction.AddBinding("<Gamepad>/select");
        }

        private void OnEnable() => SetActionsEnabled(true);
        private void OnDisable() => SetActionsEnabled(false);

        private void OnDestroy()
        {
            _moveAction?.Dispose();
            _lookMouseAction?.Dispose();
            _lookStickAction?.Dispose();
            _jumpAction?.Dispose();
            _runAction?.Dispose();
            _crouchToggleAction?.Dispose();
            _crouchHoldAction?.Dispose();
            _toggleViewAction?.Dispose();
        }

        /// <summary>Define o ângulo inicial do olhar (ex.: ao nascer).</summary>
        public void SetLook(float yaw, float pitch)
        {
            Yaw = yaw;
            Pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        }

        /// <summary>
        /// Devolve true uma única vez por aperto de pulo.
        /// O aperto fica "guardado" até o próximo tick da rede usar.
        /// </summary>
        public bool ConsumeJump()
        {
            bool value = _jumpQueued;
            _jumpQueued = false;
            return value;
        }

        private void Update()
        {
            bool cursorLocked = Cursor.lockState == CursorLockMode.Locked;

            Move = cursorLocked ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            RunHeld = cursorLocked && !BlockRun && _runAction.IsPressed();

            if (!cursorLocked)
                return;

            if (_jumpAction.WasPressedThisFrame())
                _jumpQueued = true;

            if (_crouchToggleAction.WasPressedThisFrame())
                _crouchToggled = !_crouchToggled;

            if (_toggleViewAction.WasPressedThisFrame())
                ToggleViewPressed?.Invoke();

            Vector2 look = _lookMouseAction.ReadValue<Vector2>() * mouseSensitivity
                         + _lookStickAction.ReadValue<Vector2>() * (stickSensitivity * Time.deltaTime);
            look *= LookScale;

            Yaw = Mathf.Repeat(Yaw + look.x, 360f);
            float pitchDelta = invertY ? look.y : -look.y;
            Vector2 recoil = Recoil;
            FirearmLogic.AbsorbRecoil(ref recoil.x, ref pitchDelta);
            Recoil = recoil;
            Pitch = Mathf.Clamp(Pitch + pitchDelta, minPitch, maxPitch);
        }

        private void SetActionsEnabled(bool enabled)
        {
            InputAction[] actions =
            {
                _moveAction, _lookMouseAction, _lookStickAction, _jumpAction,
                _runAction, _crouchToggleAction, _crouchHoldAction, _toggleViewAction
            };

            foreach (InputAction action in actions)
            {
                if (action == null)
                    continue;
                if (enabled)
                    action.Enable();
                else
                    action.Disable();
            }
        }
    }
}
