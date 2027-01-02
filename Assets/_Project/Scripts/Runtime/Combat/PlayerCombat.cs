using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Building;
using ZombieSurvival.Firearms;
using ZombieSurvival.Gathering;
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
        [Tooltip("Barulho de cortar árvore, quebrar pedra e desmontar carro (metros).")]
        [SerializeField] private float harvestNoiseRadius = 16f;

        [Header("Arma na mão (1ª pessoa)")]
        [Tooltip("Modelos 3D dos itens. Arma sem modelo aparece como um bloco colorido.")]
        [SerializeField] private ItemModelCatalog itemModels;

        /// <summary>(Dono) acertou algo: a HUD mostra um marcador.</summary>
        public event System.Action<bool> HitConfirmed;
        /// <summary>Deu um golpe (true = com arma na mão). Avisado em todas as máquinas, para a animação.</summary>
        public event System.Action<bool> Swung;

        private PlayerMotor _motor;
        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerInputReader _input;
        private PlayerFirearm _firearm;
        private float _nextLocalSwing;
        private float _nextServerSwing;

        // Visual em 1ª pessoa (só no dono): a arma (ou o punho) na frente da câmera.
        private Transform _viewModel;
        private Renderer _viewRenderer;
        private MeshFilter _viewMesh;
        private Mesh _cubeMesh;
        private Material _cubeMaterial;
        private float _swingAnim;

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _vitals = GetComponent<PlayerVitals>();
            _inventory = GetComponent<PlayerInventory>();
            _input = GetComponent<PlayerInputReader>();
            _firearm = GetComponent<PlayerFirearm>();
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
        public ItemDefinition LocalHeldWeapon => LocalHeldItem?.Definition;
        private ItemInstance LocalHeldItem => _inventory != null ? _inventory.Model?.HeldItem : null;

        private void Update()
        {
            if (!IsOwner)
                return;

            UpdateViewModel();

            Mouse mouse = Mouse.current;
            bool canAttack = mouse != null && Cursor.lockState == CursorLockMode.Locked && (_vitals == null || !_vitals.IsDead);
            if (canAttack && mouse.leftButton.wasPressedThisFrame)
                TrySwing();
        }

        /// <summary>(Dono) golpeia para onde está olhando, se já passou o tempo do golpe anterior.</summary>
        public void TrySwing()
        {
            if (Time.time < _nextLocalSwing)
                return;
            ItemDefinition weapon = LocalHeldWeapon;
            if ((weapon != null && weapon.IsFirearm) || PlayerBuilding.IsBusy)
                return; // quem cuida do clique é o PlayerFirearm ou o PlayerBuilding
            _nextLocalSwing = Time.time + StrikeOf(LocalHeldItem).cooldown;
            _swingAnim = 1f;
            Swung?.Invoke(weapon != null);

            float yaw = _input != null ? _input.Yaw : transform.eulerAngles.y;
            float pitch = _input != null ? _input.Pitch : 0f;
            ServerSwing(pitch, yaw);
        }

        /// <summary>(Dono) só o movimento do golpe, sem bater (martelo construindo).</summary>
        public void AnimateSwing()
        {
            _swingAnim = 1f;
            Swung?.Invoke(true);
        }

        /// <summary>Dano, alcance e tempo do golpe. Arma quebrada, ou qualquer outra coisa na mão, bate com a força do soco.</summary>
        private (float damage, float range, float cooldown) StrikeOf(ItemInstance held)
        {
            if (held == null || !held.Definition.IsMeleeWeapon || DurabilityLogic.IsBroken(held))
                return (fistDamage, fistRange, fistCooldown);
            ItemDefinition weapon = held.Definition;
            float damage = weapon.meleeDamage * DurabilityLogic.DamageMultiplier(DurabilityLogic.Condition(held));
            return (Mathf.Max(fistDamage, damage), weapon.meleeRange, weapon.meleeCooldown);
        }

        [ServerRpc]
        private void ServerSwing(float pitch, float yaw)
        {
            if (_vitals != null && _vitals.IsDead)
                return;

            ItemInstance weapon = _inventory != null ? _inventory.ServerModel.HeldItem : null;
            (float damage, float range, float cooldown) = StrikeOf(weapon);
            // Pequena folga para atraso de rede.
            if (Time.time < _nextServerSwing - 0.1f)
                return;
            _nextServerSwing = Time.time + cooldown;

            Vector3 eye = transform.position + Vector3.up * (_motor != null ? _motor.EyeHeight : 1.6f);
            Vector3 dir = Quaternion.Euler(Mathf.Clamp(pitch, -89f, 89f), yaw, 0f) * Vector3.forward;

            bool hitSomething = false, harvested = false;
            RaycastHit[] hits = Physics.SphereCastAll(eye, hitRadius, dir, range, ~0, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(transform))
                    continue;

                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive)
                {
                    target.ServerTakeDamage(damage, transform.position, this);
                    hitSomething = true;
                }
                else if (hit.collider.GetComponentInParent<IHarvestable>() is IHarvestable resource)
                {
                    // Encostado no objeto, a Unity não diz o ponto do acerto: usa um logo à frente.
                    Vector3 point = hit.distance > 0f ? hit.point : eye + dir * 0.5f;
                    harvested = resource.ServerHarvest(_inventory, point, hit.distance > 0f ? hit.normal : -dir);
                }
                break; // só o primeiro objeto (parede também bloqueia)
            }

            ObserversSwung(weapon != null);
            NoiseSystem.Emit(transform.position, harvested ? harvestNoiseRadius : hitSomething ? hitNoiseRadius : swingNoiseRadius);
            if (!hitSomething && !harvested)
                return;
            if (weapon != null && weapon.Definition.IsMeleeWeapon)
                _inventory.ServerWearHeld(_inventory.ServerModel.ToolWear);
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
            _viewMesh = go.GetComponent<MeshFilter>();
            _cubeMesh = _viewMesh.sharedMesh;
            _cubeMaterial = _viewRenderer.sharedMaterial;
            _viewRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private void UpdateViewModel()
        {
            if (_viewModel == null)
                return;

            bool firstPerson = PlayerCameraRig.Instance == null || PlayerCameraRig.Instance.Mode == PlayerCameraRig.ViewMode.FirstPerson;
            bool scoped = _firearm != null && _firearm.ScopeBlend > 0.3f; // olhando pela luneta, a arma não tapa a visão
            bool visible = firstPerson && !scoped && (_vitals == null || !_vitals.IsDead);
            if (_viewModel.gameObject.activeSelf != visible)
                _viewModel.gameObject.SetActive(visible);
            if (!visible)
                return;

            ItemDefinition weapon = LocalHeldWeapon;
            _swingAnim = Mathf.MoveTowards(_swingAnim, 0f, Time.deltaTime * 5f);
            float stab = Mathf.Sin(_swingAnim * Mathf.PI) * 0.35f;

            if (weapon != null && itemModels != null && itemModels.TryGet(weapon.id, out ItemModelCatalog.Entry model))
            {
                ShowWeaponModel(weapon, model, stab);
                return;
            }

            _viewMesh.sharedMesh = _cubeMesh;
            _viewRenderer.sharedMaterial = _cubeMaterial;
            Vector3 size = weapon != null ? new Vector3(0.06f, 0.06f, 0.15f + weapon.height * 0.18f) : new Vector3(0.1f, 0.1f, 0.14f);
            Color color = weapon != null ? weapon.color : new Color(0.95f, 0.8f, 0.6f);

            _viewModel.localScale = size;
            _viewModel.localPosition = new Vector3(0.28f, -0.25f, 0.45f + size.z * 0.5f + stab);
            _viewModel.localRotation = Quaternion.Euler(-_swingAnim * 25f, -_swingAnim * 15f, 0f);

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            _viewRenderer.SetPropertyBlock(block);
        }

        /// <summary>Um ponto do modelo na mão (X = frente, Y = cima), no mundo. Falso se a arma não está visível em 1ª pessoa.</summary>
        public bool TryGetViewPoint(Vector3 modelPoint, out Vector3 world)
        {
            world = default;
            ItemDefinition weapon = LocalHeldWeapon;
            if (_viewModel == null || !_viewModel.gameObject.activeInHierarchy || weapon == null || itemModels == null
                || !itemModels.TryGet(weapon.id, out ItemModelCatalog.Entry model))
                return false;
            world = _viewModel.position + _viewModel.rotation * (Quaternion.Inverse(model.uprightRotation) * modelPoint);
            return true;
        }

        /// <summary>Os modelos têm a origem na pegada, o fio (ou o cano) para +X e o cabo em pé (+Y).</summary>
        private void ShowWeaponModel(ItemDefinition weapon, ItemModelCatalog.Entry model, float stab)
        {
            _viewMesh.sharedMesh = model.mesh;
            _viewRenderer.sharedMaterial = itemModels.Material;
            _viewRenderer.SetPropertyBlock(null);
            _viewModel.localScale = model.scale;

            Quaternion edgeForward = Quaternion.Euler(0f, -90f, 0f) * model.uprightRotation;
            if (!weapon.IsFirearm)
            {
                // Arma branca ou martelo: em pé, inclinada para a frente; o golpe desce.
                _viewModel.localPosition = new Vector3(0.3f, -0.34f, 0.52f + stab * 0.6f);
                _viewModel.localRotation = Quaternion.Euler(28f + stab * 170f, -12f, 10f) * edgeForward;
            }
            else
            {
                // Arma de fogo: apontada para a frente; sobe ao mirar, dá um tranco no tiro e abaixa na recarga.
                FirearmStats s = weapon.firearm;
                float aim = _firearm != null ? _firearm.AimBlend : 0f;
                float kick = _firearm != null ? _firearm.Kick : 0f;
                float lowered = _firearm != null ? _firearm.Lowered : 0f;
                _viewModel.localPosition = Vector3.Lerp(s.hipPosition, s.aimPosition, aim) + new Vector3(0f, -0.1f * lowered, -0.05f * kick);
                _viewModel.localRotation = Quaternion.Euler(-1.5f * kick * (1f - aim) + 22f * lowered, -2f * (1f - aim), 28f * lowered) * edgeForward;
            }
        }
    }
}
