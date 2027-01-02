using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Interaction;

namespace ZombieSurvival.Building
{
    /// <summary>
    /// Uma construção inteira (Sistema 19): um objeto de rede só, com a lista de peças sincronizada.
    /// Cada máquina monta os modelos e as colisões a partir da lista. Quem muda a lista é o servidor (PlayerBuilding).
    /// </summary>
    public sealed class Building : NetworkBehaviour
    {
        public static readonly List<Building> All = new List<Building>();

        [SerializeField] private BuildingSettings settings;

        private readonly SyncDictionary<int, int> _pieces = new SyncDictionary<int, int>();
        private readonly Dictionary<PieceKey, PiecePart> _parts = new Dictionary<PieceKey, PiecePart>();

        public BuildingModel Model { get; } = new BuildingModel();
        /// <summary>(Servidor) de quem é (PlayerBuilding.ServerKey).</summary>
        public string ServerOwner { get; set; }

        private void Awake() => _pieces.OnChange += OnPiecesChanged;
        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        // ------------------------------------------------------------------ Servidor

        [Server]
        public void ServerSet(PieceKey key, Piece piece)
        {
            _pieces[key.Pack()] = piece.Pack();
            Apply(key, piece);
        }

        /// <summary>Tira a peça e tudo o que ela segurava. Devolve o que saiu. Sem nenhuma peça, a construção some.</summary>
        [Server]
        public List<Piece> ServerRemove(PieceKey key)
        {
            List<Piece> removed = new List<Piece>();
            List<PieceKey> next = new List<PieceKey> { key };
            while (next.Count > 0)
            {
                foreach (PieceKey k in next)
                {
                    if (!Model.TryGet(k, out Piece piece))
                        continue;
                    removed.Add(piece);
                    _pieces.Remove(k.Pack());
                    Drop(k);
                }
                next = Model.Unsupported();
            }
            if (Model.IsEmpty)
                Despawn();
            return removed;
        }

        /// <summary>Abre ou fecha. Ao abrir, a porta vai para longe de quem está em "user" (posição no mundo).</summary>
        [Server]
        public void ServerToggleDoor(PieceKey key, Vector3? user = null)
        {
            if (!Model.TryGet(key, out Piece piece) || piece.Kind != PieceKind.Porta)
                return;
            piece.Open = !piece.Open;
            if (piece.Open && user.HasValue)
                piece.Turn = BuildingModel.DoorTurnAwayFrom(key, transform.InverseTransformPoint(user.Value));
            ServerSet(key, piece);
        }

        // ------------------------------------------------------------------ Todas as máquinas

        private void OnPiecesChanged(SyncDictionaryOperation op, int key, int value, bool asServer)
        {
            switch (op)
            {
                case SyncDictionaryOperation.Add:
                case SyncDictionaryOperation.Set:
                    Apply(PieceKey.Unpack(key), Piece.Unpack(value));
                    break;
                case SyncDictionaryOperation.Remove:
                    // No host o aviso do cliente chega depois: a peça pode já ter sido posta de novo.
                    if (!_pieces.ContainsKey(key))
                        Drop(PieceKey.Unpack(key));
                    break;
                case SyncDictionaryOperation.Clear:
                    foreach (PieceKey k in new List<PieceKey>(_parts.Keys))
                        Drop(k);
                    break;
            }
        }

        private void Apply(PieceKey key, Piece piece)
        {
            // Só a lista de agora vale (no host, avisos atrasados podem trazer um valor velho).
            if (!_pieces.TryGetValue(key.Pack(), out int now))
                return;
            piece = Piece.Unpack(now);
            Model.Set(key, piece);
            if (_parts.TryGetValue(key, out PiecePart part))
            {
                if (part.Piece.Kind == piece.Kind && part.Piece.Tier == piece.Tier)
                {
                    part.SetState(piece);
                    return;
                }
                Destroy(part.gameObject);
            }
            _parts[key] = PiecePart.Create(this, settings, key, piece);
        }

        private void Drop(PieceKey key)
        {
            Model.Remove(key);
            if (!_parts.TryGetValue(key, out PiecePart part))
                return;
            _parts.Remove(key);
            part.gameObject.SetActive(false); // já não bloqueia neste quadro
            Destroy(part.gameObject);
        }

        /// <summary>Este ponto está embaixo de um teto construído?</summary>
        public static bool IsSheltered(Vector3 point)
        {
            foreach (Building b in All)
            {
                if (b.Model.HasRoofOver(b.transform.InverseTransformPoint(point)))
                    return true;
            }
            return false;
        }

        /// <summary>Há alguma peça a menos de "radius" metros?</summary>
        public static bool IsNear(Vector3 point, float radius)
        {
            foreach (Building b in All)
            {
                foreach (PiecePart part in b._parts.Values)
                {
                    if ((part.transform.position - point).sqrMagnitude < radius * radius)
                        return true;
                }
            }
            return false;
        }
    }

    /// <summary>Uma peça montada no mundo. Porta: E abre e fecha.</summary>
    public sealed class PiecePart : MonoBehaviour, IInteractable
    {
        private const float OpenAngle = 100f;

        public Building Building { get; private set; }
        public PieceKey Key { get; private set; }
        public Piece Piece { get; private set; }

        private Quaternion _closed;

        /// <summary>null = não se usa (parede, piso...).</summary>
        public string Prompt => Piece.Kind != PieceKind.Porta ? null : Piece.Open ? "Fechar porta" : "Abrir porta";

        public void ServerInteract(GameObject player) => Building.ServerToggleDoor(Key, player.transform.position);

        internal static PiecePart Create(Building building, BuildingSettings settings, PieceKey key, Piece piece)
        {
            GameObject go = new GameObject(piece.Kind + "_" + piece.Tier);
            go.transform.SetParent(building.transform, false);
            BuildingModel.LocalPose(key, piece.Turn, out Vector3 position, out Quaternion rotation);
            if (piece.Kind == PieceKind.Porta)
                position += rotation * PieceShapes.Hinge; // gira pela dobradiça
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;

            AddModel(go.transform, settings.ModelOf(piece.Kind, piece.Tier), settings.material);
            PieceShapes.AddColliders(go, piece.Kind);
            if (piece.Kind == PieceKind.Fundacao)
            {
                // Zumbis não entram na base: a fundação sai do mapa de caminhada deles.
                NavMeshObstacle obstacle = go.AddComponent<NavMeshObstacle>();
                obstacle.carving = true;
                obstacle.size = new Vector3(BuildingModel.Cell, 2f, BuildingModel.Cell);
            }

            PiecePart part = go.AddComponent<PiecePart>();
            part.Building = building;
            part.Key = key;
            part._closed = rotation;
            part.Piece = piece;
            part.transform.localRotation = part.TargetRotation;
            part.SetState(piece);
            return part;
        }

        internal static void AddModel(Transform parent, GameObject model, Material material)
        {
            if (model == null)
                return;
            GameObject visual = Instantiate(model, parent, false);
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = material;
        }

        private Quaternion TargetRotation => _closed * Quaternion.Euler(0f, !Piece.Open ? 0f : Piece.Turn == 1 ? -OpenAngle : OpenAngle, 0f);

        internal void SetState(Piece piece)
        {
            Piece = piece;
            enabled = piece.Kind == PieceKind.Porta;
            if (enabled)
                GetComponent<BoxCollider>().isTrigger = piece.Open; // aberta não empurra quem passa, mas o E ainda acha
        }

        private void Update() => transform.localRotation = Quaternion.RotateTowards(transform.localRotation, TargetRotation, 320f * Time.deltaTime);
    }
}
