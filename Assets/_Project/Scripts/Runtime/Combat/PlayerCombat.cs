using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Items;
using ZombieSurvival.Noise;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Combat
{
    /// <summary>
    /// Corpo a corpo: clique esquerdo golpeia com a arma na mão (ou soco).
    /// O dono PEDE o golpe com a direção da mira; o servidor confere o tempo entre golpes,
    /// faz o teste de acerto, aplica o dano e faz barulho. O dono vê a animação na hora.
    /// </summary>
    public sealed class PlayerCombat : NetworkBehaviour
    {
        [Header("Soco (sem arma)")]
        [SerializeField] private float fistDamage = 10f;
        [SerializeField] private float fistRange = 1.6f;
        [SerializeField] private float fistCooldown = 0.5f;

        [Header("Golpe")]
        [Tooltip("Raio do 'tubo' de acerto (mais grosso = mais fácil acertar).")]
        [SerializeField] private float hitRadius = 0.35f;
        [Tooltip("Barulho de um golpe que acerta (metros).")]
        [SerializeField] private float hitNoiseRadius = 8f;
        [SerializeField] private float swingNoiseRadius = 3f;

        /// <summary>(Dono) acertou algo: a HUD mostra um marcador.</summary>
        public event System.Action<bool> HitConfirmed;
        /// <summary>Deu um golpe (true = com arma na mão). Avisado em todas as máquinas, para a animação.</summary>
        public event System.Action<bool> Swung;

        private PlayerMotor _motor;
        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerInputReader _input;
        private float _nextLocalSwing;
        private float _nextServerSwing;

        // Visual em 1ª pessoa (só no dono): um bloco na frente da câmera que "estoca".
        private Transform _viewModel;
        private Renderer _viewRenderer;
        private float _swingAnim;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _vitals = GetComponent<PlayerVitals>();
            _inventory = GetComponent<PlayerInventory>();
            _input = GetComponent<PlayerInputReader>();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner)
                CreateViewModel();
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (_viewModel != null)
                Destroy(_viewModel.gameObject);
        }

        /// <summary>Arma que o dono está segurando (pela cópia local do inventário). Null = soco.</summary>
        public ItemDefinition LocalHeldWeapon => _inventory != null && _inventory.Model != null ? _inventory.Model.HeldItem?.Definition : null;

        private void Update()
        {
            if (!IsOwner)
                return;

            UpdateViewModel();

            Mouse mouse = Mouse.current;
            bool canAttack = mouse != null && Cursor.lockState == CursorLockMode.Locked && (_vitals == null || !_vitals.IsDead);
            if (!canAttack || !mouse.leftButton.wasPressedThisFrame || Time.time < _nextLocalSwing)
                return;

            ItemDefinition weapon = LocalHeldWeapon;
            _nextLocalSwing = Time.time + (weapon != null ? weapon.meleeCooldown : fistCooldown);
            _swingAnim = 1f;
            Swung?.Invoke(weapon != null);

            float yaw = _input != null ? _input.Yaw : transform.eulerAngles.y;
            float pitch = _input != null ? _input.Pitch : 0f;
            ServerSwing(pitch, yaw);
        }

        [ServerRpc]
        private void ServerSwing(float pitch, float yaw)
        {
            if (_vitals != null && _vitals.IsDead)
                return;

            ItemDefinition weapon = _inventory != null ? _inventory.ServerHeldWeapon : null;
            float cooldown = weapon != null ? weapon.meleeCooldown : fistCooldown;
            // Pequena folga para atraso de rede.
            if (Time.time < _nextServerSwing - 0.1f)
                return;
            _nextServerSwing = Time.time + cooldown;

            float damage = weapon != null ? weapon.meleeDamage : fistDamage;
            float range = weapon != null ? weapon.meleeRange : fistRange;

            Vector3 eye = transform.position + Vector3.up * (_motor != null ? _motor.EyeHeight : 1.6f);
            Vector3 dir = Quaternion.Euler(Mathf.Clamp(pitch, -89f, 89f), yaw, 0f) * Vector3.forward;

            bool hitSomething = false;
            RaycastHit[] hits = Physics.SphereCastAll(eye, hitRadius, dir, range, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform))
                    continue;

                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive)
                {
                    target.ServerTakeDamage(damage, transform.position);
                    hitSomething = true;
                }
                break; // só o primeiro objeto (parede também bloqueia)
            }

            ObserversSwung(weapon != null);
            NoiseSystem.Emit(transform.position, hitSomething ? hitNoiseRadius : swingNoiseRadius);
            if (hitSomething && Owner.IsValid)
                TargetHit(Owner);
        }

        /// <summary>Os outros jogadores veem o golpe (o dono já animou na hora do clique).</summary>
        [ObserversRpc(ExcludeOwner = true)]
        private void ObserversSwung(bool armed) => Swung?.Invoke(armed);

        [TargetRpc]
        private void TargetHit(NetworkConnection conn) => HitConfirmed?.Invoke(true);

        // ------------------------------------------------------------------ Visual do dono

        private void CreateViewModel()
        {
            Camera cam = Camera.main;
            if (cam == null)
                return;

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Arma_1aPessoa";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(cam.transform, false);
            _viewModel = go.transform;
            _viewRenderer = go.GetComponent<Renderer>();
            _viewRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void UpdateViewModel()
        {
            if (_viewModel == null)
                return;

            bool firstPerson = PlayerCameraRig.Instance == null || PlayerCameraRig.Instance.Mode == PlayerCameraRig.ViewMode.FirstPerson;
            bool visible = firstPerson && (_vitals == null || !_vitals.IsDead);
            if (_viewModel.gameObject.activeSelf != visible)
                _viewModel.gameObject.SetActive(visible);
            if (!visible)
                return;

            ItemDefinition weapon = LocalHeldWeapon;
            Vector3 size = weapon != null ? new Vector3(0.06f, 0.06f, 0.15f + weapon.height * 0.18f) : new Vector3(0.1f, 0.1f, 0.14f);
            Color color = weapon != null ? weapon.color : new Color(0.95f, 0.8f, 0.6f);

            _swingAnim = Mathf.MoveTowards(_swingAnim, 0f, Time.deltaTime * 5f);
            float stab = Mathf.Sin(_swingAnim * Mathf.PI) * 0.35f;
            _viewModel.localScale = size;
            _viewModel.localPosition = new Vector3(0.28f, -0.25f, 0.45f + size.z * 0.5f + stab);
            _viewModel.localRotation = Quaternion.Euler(-_swingAnim * 25f, -_swingAnim * 15f, 0f);

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            _viewRenderer.SetPropertyBlock(block);
        }
    }
}
