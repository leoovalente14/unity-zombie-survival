using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace ZombieSurvival.Player
{
    /// <summary>
    /// Câmera do jogador local (apresentação): segue o personagem e alterna 1ª/3ª pessoa com V.
    /// Não decide nada do jogo; só mostra. Fica na Main Camera da cena (uma por máquina).
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class PlayerCameraRig : MonoBehaviour
    {
        public enum ViewMode { FirstPerson, ThirdPerson }

        public static PlayerCameraRig Instance { get; private set; }

        [SerializeField] private ViewMode startMode = ViewMode.FirstPerson;

        [Header("Terceira pessoa")]
        [Tooltip("Distância atrás do personagem.")]
        [SerializeField] private float thirdPersonDistance = 3.5f;
        [Tooltip("Deslocamento para o lado (câmera 'sobre o ombro'). Positivo = ombro direito.")]
        [SerializeField] private float shoulderOffset = 0.5f;
        [Tooltip("Raio usado para a câmera não atravessar paredes.")]
        [SerializeField] private float collisionRadius = 0.2f;
        [SerializeField] private LayerMask collisionMask = ~0;

        [Header("Suavização")]
        [Tooltip("Velocidade com que a altura dos olhos acompanha o agachar.")]
        [SerializeField] private float eyeHeightSmoothing = 12f;
        [Tooltip("Velocidade da transição entre 1ª e 3ª pessoa.")]
        [SerializeField] private float viewSwitchSmoothing = 10f;

        public ViewMode Mode { get; private set; }
        /// <summary>Campo de visão vertical sem mirar.</summary>
        public float NormalFov { get; private set; }
        /// <summary>Alguma tela (ex.: inventário) está aberta: mouse solto e clique não prende de novo.</summary>
        public bool MenuOpen { get; private set; }

        private PlayerMotor _target;
        private PlayerInputReader _input;
        private Renderer[] _bodyRenderers;
        private float _eyeHeight;
        private float _currentDistance;
        private Camera _camera;
        private float _aimBlend;
        private float _aimFov;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[PlayerCameraRig] Já existe outra câmera de jogador na cena; esta será ignorada.");
                enabled = false;
                return;
            }
            Instance = this;
            Mode = startMode;

            _camera = GetComponent<Camera>();
            _camera.nearClipPlane = 0.05f;
            NormalFov = _camera.fieldOfView;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            SetCursorLocked(false);
        }

        /// <summary>Chamado pelo PlayerMotor quando o personagem local aparece.</summary>
        public void SetTarget(PlayerMotor target, PlayerInputReader input)
        {
            if (_input != null)
                _input.ToggleViewPressed -= ToggleView;

            _target = target;
            _input = input;
            _input.ToggleViewPressed += ToggleView;
            _bodyRenderers = target.VisualRoot.GetComponentsInChildren<Renderer>();
            _eyeHeight = target.EyeHeight;
            _currentDistance = Mode == ViewMode.ThirdPerson ? thirdPersonDistance : 0f;

            ApplyBodyVisibility();
            SetCursorLocked(true);
        }

        /// <summary>O boneco do jogador local trocou de peças (aparência): pega os renderers de novo.</summary>
        public void RefreshBody(Transform player)
        {
            if (_target == null || _target.transform != player)
                return;
            _bodyRenderers = _target.VisualRoot.GetComponentsInChildren<Renderer>();
            ApplyBodyVisibility();
        }

        public void ClearTarget(PlayerMotor target)
        {
            if (_target != target)
                return;
            if (_input != null)
                _input.ToggleViewPressed -= ToggleView;
            _target = null;
            _input = null;
            _bodyRenderers = null;
            SetCursorLocked(false);
        }

        /// <summary>Telas como o inventário chamam isto ao abrir/fechar.</summary>
        public void SetMenuOpen(bool open)
        {
            MenuOpen = open;
            SetCursorLocked(!open && _target != null);
        }

        /// <summary>Mira da arma: 0 = normal, 1 = com todo o zoom.</summary>
        public void SetAim(float blend, float fov)
        {
            _aimBlend = blend;
            _aimFov = fov;
        }

        public void ToggleView()
        {
            Mode = Mode == ViewMode.FirstPerson ? ViewMode.ThirdPerson : ViewMode.FirstPerson;
            ApplyBodyVisibility();
        }

        private void Update()
        {
            // Esc solta o mouse; clique esquerdo prende de novo.
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);
            else if (!MenuOpen && _target != null && mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                SetCursorLocked(true);
        }

        private void LateUpdate()
        {
            if (_target == null || _input == null)
                return;

            float dt = Time.deltaTime;

            // Altura dos olhos acompanha o agachar de forma suave.
            _eyeHeight = Mathf.Lerp(_eyeHeight, _target.EyeHeight, 1f - Mathf.Exp(-eyeHeightSmoothing * dt));
            Vector3 eye = _target.VisualRoot.position + Vector3.up * _eyeHeight;

            // A rotação vem direto do mouse (sem esperar o tick da rede) para a mira ficar instantânea.
            Quaternion rotation = _input.AimRotation;
            _camera.fieldOfView = Mathf.Lerp(NormalFov, _aimFov, _aimBlend);

            float targetDistance = Mode == ViewMode.ThirdPerson ? thirdPersonDistance * (1f - 0.45f * _aimBlend) : 0f;
            _currentDistance = Mathf.Lerp(_currentDistance, targetDistance, 1f - Mathf.Exp(-viewSwitchSmoothing * dt));

            Vector3 position = eye;
            if (_currentDistance > 0.01f)
            {
                float shoulder = shoulderOffset * Mathf.Min(1f, 2f * _currentDistance / Mathf.Max(thirdPersonDistance, 0.01f));
                Vector3 pivot = eye + rotation * Vector3.right * shoulder;
                Vector3 back = rotation * Vector3.back;

                float distance = _currentDistance;
                if (Physics.SphereCast(eye, collisionRadius, (pivot + back * distance - eye).normalized, out RaycastHit hit,
                        Vector3.Distance(eye, pivot + back * distance), collisionMask, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(_target.transform))
                {
                    position = eye + (pivot + back * distance - eye).normalized * Mathf.Max(hit.distance - 0.05f, 0f);
                }
                else
                {
                    position = pivot + back * distance;
                }
            }

            transform.SetPositionAndRotation(position, rotation);
        }

        private void ApplyBodyVisibility()
        {
            if (_bodyRenderers == null)
                return;

            // Em 1ª pessoa o corpo some da câmera, mas continua fazendo sombra.
            ShadowCastingMode mode = Mode == ViewMode.FirstPerson ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
            foreach (Renderer r in _bodyRenderers)
            {
                if (r != null)
                    r.shadowCastingMode = mode;
            }
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
