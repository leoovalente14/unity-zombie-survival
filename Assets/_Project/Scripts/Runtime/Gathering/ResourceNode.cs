using System;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Firearms;
using ZombieSurvival.Items;
using ZombieSurvival.Progression;

namespace ZombieSurvival.Gathering
{
    /// <summary>
    /// Árvore, rocha ou carcaça de carro (Sistema 17). Cada golpe com a ferramenta certa dá material direto no inventário.
    /// Quando acaba, a árvore cai (fica o toco), a rocha vira entulho; depois de um tempo volta.
    /// O servidor decide tudo; os clientes só veem quanto resta.
    /// </summary>
    public sealed class ResourceNode : NetworkBehaviour, IHarvestable
    {
        [SerializeField] private ResourceKind kind;
        [Tooltip("O que dá a cada golpe.")]
        [SerializeField] private ItemDefinition item;
        [Min(1)] [SerializeField] private int units = 12;
        [Tooltip("XP para quem dá o último golpe.")]
        [Min(0f)] [SerializeField] private float xpReward = 5f;
        [Tooltip("Segundos até voltar.")]
        [Min(1f)] [SerializeField] private float respawnSeconds = 600f;

        [Header("Visual")]
        [Tooltip("Peça que aparece enquanto há material (tem o colisor).")]
        [SerializeField] private Transform full;
        [Tooltip("O que sobra: toco, entulho.")]
        [SerializeField] private GameObject empty;
        [Tooltip("Árvore: cai para o lado. Desligado: encolhe conforme é tirado.")]
        [SerializeField] private bool falls;
        [SerializeField] private Color chipColor = new Color(0.6f, 0.42f, 0.25f);

        private const float FallSeconds = 1.3f;
        private const float GoneSeconds = 2.2f;
        private const float SmallestScale = 0.65f;
        private const float ClearRadius = 2f;

        /// <summary>(Cliente) aviso para quem bateu: "+2 Tábua de madeira" ou o que falta. true = deu certo.</summary>
        public static event Action<string, bool> Feedback;

        private readonly SyncVar<int> _left = new SyncVar<int>();
        private float _respawnTimer;
        private float _emptySince = -1f;
        private float _shake;
        private Vector3 _fallAxis = Vector3.right;
        private Vector3 _fullScale;
        private Collider[] _colliders;
        private NavMeshObstacle _obstacle;

        public ResourceKind Kind => kind;
        public int Units => units;
        public int Left => _left.Value;
        public ItemDefinition Item => item;

        private void Awake()
        {
            _fullScale = full.localScale;
            _colliders = full.GetComponentsInChildren<Collider>();
            _obstacle = GetComponent<NavMeshObstacle>();
            _left.OnChange += (_, next, _) => OnLeftChanged(next);
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _left.Value = units;
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (_left.Value > 0)
                return;
            _emptySince = -1f; // quem entra depois já vê só o toco, sem a queda
            full.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ Servidor

        public bool ServerHarvest(PlayerInventory inventory, Vector3 point, Vector3 normal)
        {
            if (!IsServerInitialized || _left.Value <= 0 || inventory == null)
                return false;

            int power = HarvestLogic.Power(inventory.ServerModel.HeldItem, kind);
            int wanted = HarvestLogic.Yield(power, _left.Value);
            int got = wanted > 0 ? inventory.ServerAdd(item, wanted) : 0;
            ObserversHit(point, normal, got > 0);
            if (wanted == 0)
            {
                TellPlayer(inventory, HarvestLogic.MissingTool(kind), false);
                return false;
            }
            if (got == 0)
            {
                inventory.ServerReportFailure(inventory.WouldExceedMaxWeight(item) ? InventoryResult.PesadoDemais : InventoryResult.SemEspaco);
                return false;
            }

            TellPlayer(inventory, $"+{got} {item.displayName}", true);
            _left.Value -= got;
            if (_left.Value <= 0)
            {
                _respawnTimer = respawnSeconds;
                if (inventory.TryGetComponent(out PlayerProgression progression))
                    progression.ServerReward(xpReward);
            }
            return true;
        }

        private void TellPlayer(PlayerInventory inventory, string message, bool good)
        {
            if (inventory.Owner.IsValid)
                TargetFeedback(inventory.Owner, message, good);
        }

        /// <summary>(Servidor) volta agora, sem esperar o tempo.</summary>
        public void ServerRestore() => _left.Value = units;

        private void Update()
        {
            if (IsServerInitialized && _left.Value <= 0)
            {
                _respawnTimer -= Time.deltaTime;
                if (_respawnTimer <= 0f && IsClear())
                    ServerRestore();
            }
            if (_emptySince >= 0f || _shake > 0f)
                Animate();
        }

        /// <summary>Ninguém em cima: uma árvore não pode nascer dentro do jogador nem da base.</summary>
        private bool IsClear()
        {
            foreach (Collider c in Physics.OverlapSphere(transform.position + Vector3.up, ClearRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.GetComponentInParent<PlayerInventory>() != null || c.GetComponentInParent<Building.Building>() != null)
                    return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ Clientes

        [TargetRpc]
        private void TargetFeedback(NetworkConnection conn, string message, bool good) => Feedback?.Invoke(message, good);

        [ObserversRpc]
        private void ObserversHit(Vector3 point, Vector3 normal, bool harvested)
        {
            _shake = harvested ? 1f : 0.4f;
            Vector3 away = transform.position - point;
            away.y = 0f;
            if (away.sqrMagnitude > 0.001f)
                _fallAxis = Vector3.Cross(Vector3.up, away.normalized); // cai para longe de quem bateu
            ShotEffects.Instance.PlayImpact(point, normal, chipColor, kind == ResourceKind.Madeira ? ShotEffects.Impact.Madeira
                : kind == ResourceKind.Pedra ? ShotEffects.Impact.Pedra : ShotEffects.Impact.Metal);
        }

        private void OnLeftChanged(int left)
        {
            bool gone = left <= 0;
            foreach (Collider c in _colliders)
                c.enabled = !gone;
            if (_obstacle != null)
                _obstacle.enabled = !gone;
            if (empty != null)
                empty.SetActive(gone);
            if (gone)
            {
                _emptySince = Time.time;
                return;
            }
            _emptySince = -1f;
            full.gameObject.SetActive(true);
            full.localRotation = Quaternion.identity;
            full.localScale = falls ? _fullScale : _fullScale * Mathf.Lerp(SmallestScale, 1f, left / (float)units);
        }

        private void Animate()
        {
            _shake = Mathf.MoveTowards(_shake, 0f, Time.deltaTime * 4f);
            Vector3 axis = transform.InverseTransformDirection(_fallAxis);
            if (_emptySince < 0f)
            {
                full.localRotation = Quaternion.AngleAxis(Mathf.Sin(_shake * 18f) * _shake * 1.5f, axis);
                return;
            }

            float t = Time.time - _emptySince;
            bool visible = falls && t < GoneSeconds;
            full.gameObject.SetActive(visible);
            if (visible)
                full.localRotation = Quaternion.AngleAxis(88f * Mathf.Pow(Mathf.Clamp01(t / FallSeconds), 2.2f), axis);
            else
                _emptySince = -1f;
        }
    }
}
