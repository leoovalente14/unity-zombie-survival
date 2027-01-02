using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Combat;
using ZombieSurvival.Firearms;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Building
{
    /// <summary>
    /// Construir (Sistema 19). Com o martelo na mão: roda do mouse escolhe a peça (ou Melhorar e Demolir), R gira, clique faz.
    /// Item de base (baú, bancada...): usar o item mostra a sombra dele; clique coloca, botão direito desiste.
    /// O dono só escolhe o lugar e PEDE; o servidor confere tudo de novo com as mesmas regras.
    /// </summary>
    public sealed class PlayerBuilding : NetworkBehaviour
    {
        public static PlayerBuilding Local { get; private set; }

        /// <summary>As ferramentas da barra: uma por peça (mesma ordem de PieceKind) e mais duas.</summary>
        public const int Improve = 7;
        public const int Demolish = 8;
        public const int ToolCount = 9;

        private const float FoundationTop = 0.2f;
        private const float FoundationDepth = 0.9f;
        private const float SnapDistance = 1.7f;
        private const float ServerTolerance = 1.5f;

        [SerializeField] private BuildingSettings settings;

        /// <summary>(Dono) aviso curto para a HUD (texto, deu certo).</summary>
        public static event Action<string, bool> Notice;
        /// <summary>(Dono) começou a colocar um item: a tela do inventário fecha.</summary>
        public static event Action PlacingStarted;

        /// <summary>Onde a peça ou o objeto vai ficar.</summary>
        private struct Target
        {
            public BuildResult Result;
            /// <summary>null = construção nova (fundação solta).</summary>
            public Building Building;
            public PieceKey Key;
            public Placeable Placeable;
            public Vector3 Position;
            public Quaternion Rotation;
            public bool HasPose;
        }

        private PlayerInventory _inventory;
        private PlayerMotor _motor;
        private PlayerVitals _vitals;
        private Target _target;
        private int _turn;
        private int _placingUid;
        private ItemDefinition _placing;
        private bool _wasLocked;
        private GameObject _ghost;
        private UnityEngine.Object _ghostSource;
        private Material _ghostMaterial;

        public BuildingSettings Settings => settings;
        public int Tool { get; private set; }
        /// <summary>(Dono) item sendo colocado (null = nenhum).</summary>
        public ItemDefinition Placing => _placing;
        public bool HoldsHammer => _inventory != null && _inventory.Model?.HeldItem != null && _inventory.Model.HeldItem.Definition.buildsBase;
        /// <summary>(Dono) o clique agora é de construir: arma nenhuma bate nem atira.</summary>
        public static bool IsBusy => Local != null && (Local._placing != null || Local.HoldsHammer);
        /// <summary>(Dono) por que não dá agora (vazio = dá).</summary>
        public string Problem => BuildingText.Describe(_target.Result);
        /// <summary>(Dono) peça na mira, para Melhorar e Demolir.</summary>
        public bool TryGetAimedPiece(out Piece piece)
        {
            piece = default;
            return _target.Building != null && _target.Building.Model.TryGet(_target.Key, out piece);
        }

        /// <summary>(Servidor) quem é este jogador nos saves da base. No multiplayer de verdade vai usar a conta.</summary>
        public string ServerKey => Owner.IsValid && Owner.IsLocalClient ? "local" : "cliente" + OwnerId;

        private Vector3 Eye => transform.position + Vector3.up * (_motor != null ? _motor.EyeHeight : 1.6f);
        private bool IsDead => _vitals != null && _vitals.IsDead;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _motor = GetComponent<PlayerMotor>();
            _vitals = GetComponent<PlayerVitals>();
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
            ClearGhost();
        }

        private void OnDestroy()
        {
            ClearGhost();
            if (_ghostMaterial != null)
                Destroy(_ghostMaterial);
        }

        // ------------------------------------------------------------------ Dono

        private void Update()
        {
            if (!IsOwner || _inventory == null || _inventory.Model == null)
                return;

            if (_placing != null && (IsDead || _inventory.Model.Find(_placingUid) == null))
                _placing = null; // usou, largou ou morreu
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool usable = locked && _wasLocked && !IsDead;
            _wasLocked = locked;
            if (IsDead || (_placing == null && !HoldsHammer))
            {
                _target = default;
                ClearGhost();
                return;
            }

            if (usable)
                ReadKeys();
            _target = FindTarget();
            UpdateGhost();
            if (usable && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                Confirm();
        }

        private void ReadKeys()
        {
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.rKey.wasPressedThisFrame)
                Turn();
            if (mouse == null)
                return;
            if (_placing != null && mouse.rightButton.wasPressedThisFrame)
                _placing = null;
            float wheel = mouse.scroll.ReadValue().y;
            if (_placing == null && wheel != 0f)
                SelectTool(Tool - (int)Mathf.Sign(wheel));
        }

        public void SelectTool(int tool) => Tool = (tool + ToolCount) % ToolCount;
        public void Turn() => _turn++;

        /// <summary>Clique: pede ao servidor o que a sombra mostra.</summary>
        public void Confirm()
        {
            if (_target.Result != BuildResult.Ok)
            {
                Notice?.Invoke(Problem, false);
                return;
            }
            if (_placing == null && TryGetComponent(out PlayerCombat combat))
                combat.AnimateSwing();
            if (_placing != null)
                ServerPlace(_placingUid, _target.Position, _target.Rotation.eulerAngles.y);
            else if (Tool == Improve)
                ServerImprove(_target.Building.NetworkObject, _target.Key.Pack());
            else if (Tool == Demolish && _target.Placeable != null)
                ServerTakeBack(_target.Placeable.NetworkObject);
            else if (Tool == Demolish)
                ServerDemolish(_target.Building.NetworkObject, _target.Key.Pack());
            else if (_target.Building != null)
                ServerBuild(_target.Building.NetworkObject, _target.Key.Pack(), (PieceKind)Tool, (byte)(_turn & 3));
            else
                ServerFound(_target.Position, _target.Rotation.eulerAngles.y);
        }

        private Target FindTarget()
        {
            Camera cam = Camera.main;
            Target target = new Target { Result = BuildResult.NadaNaMira };
            if (cam == null)
                return target;
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            bool hasHit = TryAim(ray, out RaycastHit hit);

            if (_placing != null)
                return hasHit ? CheckPlace(_placing, hit.point, hit.normal, FacingYaw(45f), _inventory.Model) : target;
            if (Tool >= Improve)
                return hasHit ? CheckAimed(hit) : target;

            PieceKind kind = (PieceKind)Tool;
            // Encaixa na vaga mais perto da linha da mira, em qualquer construção por perto.
            Building best = null;
            PieceKey bestKey = default;
            float bestScore = float.MaxValue;
            foreach (Building b in Building.All)
            {
                if ((b.transform.position - Eye).sqrMagnitude > 200f * 200f)
                    continue;
                foreach (PieceKey key in b.Model.Candidates(kind))
                {
                    Vector3 middle = MiddleOf(b, key);
                    float along = Mathf.Clamp(Vector3.Dot(middle - ray.origin, ray.direction), 0f, settings.reach + 5f);
                    float off = Vector3.Distance(ray.origin + ray.direction * along, middle);
                    float away = Vector3.Distance(middle, Eye);
                    float score = off + away * 0.12f;
                    if (off > SnapDistance || away > settings.reach || score >= bestScore || b.Model.Check(kind, key) != BuildResult.Ok)
                        continue;
                    best = b;
                    bestKey = key;
                    bestScore = score;
                }
            }
            if (best != null)
            {
                target = new Target { Building = best, Key = bestKey, HasPose = true };
                PoseOf(best, bestKey, _turn, out target.Position, out target.Rotation);
                target.Result = CheckBuild(best, bestKey, kind, _turn, _inventory.Model);
                return target;
            }
            if (kind != PieceKind.Fundacao || !hasHit)
            {
                target.Result = kind == PieceKind.Fundacao ? BuildResult.LongeDemais : BuildResult.SemLugar;
                return target;
            }
            target = new Target { Position = hit.point, Rotation = Quaternion.Euler(0f, FacingYaw(15f), 0f), HasPose = true };
            target.Result = CheckFound(ref target.Position, target.Rotation, _inventory.Model);
            return target;
        }

        /// <summary>De frente para o jogador, mais os giros do R.</summary>
        private float FacingYaw(float step) => Mathf.Round((transform.eulerAngles.y + 180f) / step) * step + _turn * 45f;

        private bool TryAim(Ray ray, out RaycastHit best)
        {
            best = default;
            float reach = settings.reach + Vector3.Distance(ray.origin, Eye);
            float nearest = float.MaxValue;
            foreach (RaycastHit hit in Physics.RaycastAll(ray, reach, ~0, QueryTriggerInteraction.Collide))
            {
                // Triggers só contam quando são peças (porta aberta).
                if (hit.transform.IsChildOf(transform) || hit.distance >= nearest || (hit.collider.isTrigger && hit.collider.GetComponentInParent<PiecePart>() == null))
                    continue;
                best = hit;
                nearest = hit.distance;
            }
            return nearest < float.MaxValue && Vector3.Distance(best.point, Eye) <= settings.reach;
        }

        private Target CheckAimed(RaycastHit hit)
        {
            PiecePart part = hit.collider.GetComponentInParent<PiecePart>();
            if (part != null)
            {
                Target t = new Target { Building = part.Building, Key = part.Key };
                t.Result = Tool == Improve ? CheckImprove(part.Building, part.Key, _inventory.Model) : BuildResult.Ok;
                return t;
            }
            Placeable placeable = Tool == Demolish ? hit.collider.GetComponentInParent<Placeable>() : null;
            return placeable != null ? new Target { Placeable = placeable } : new Target { Result = BuildResult.NadaNaMira };
        }

        // ------------------------------------------------------------------ Sombra

        private void UpdateGhost()
        {
            UnityEngine.Object source = _placing != null ? _placing.places.gameObject : Tool < Improve ? settings.ModelOf((PieceKind)Tool, PieceTier.Madeira) : null;
            if (source != _ghostSource)
                ClearGhost();
            if (source == null || !_target.HasPose)
            {
                if (_ghost != null)
                    _ghost.SetActive(false);
                return;
            }
            if (_ghost == null)
                CreateGhost(source);
            _ghost.SetActive(true);
            Vector3 offset = _placing == null && Tool == (int)PieceKind.Porta ? _target.Rotation * new Vector3(-PieceShapes.DoorWidth * 0.5f, 0f, 0f) : Vector3.zero;
            _ghost.transform.SetPositionAndRotation(_target.Position + offset, _target.Rotation);
            _ghostMaterial.color = _target.Result == BuildResult.Ok ? new Color(0.35f, 1f, 0.45f, 0.4f) : new Color(1f, 0.3f, 0.25f, 0.4f);
        }

        private void CreateGhost(UnityEngine.Object source)
        {
            if (_ghostMaterial == null)
                _ghostMaterial = new Material(Shader.Find("Sprites/Default"));
            _ghostSource = source;
            _ghost = new GameObject("Sombra_Construcao");
            GameObject prefab = (GameObject)source;
            Transform root = prefab.transform;
            foreach (MeshFilter mesh in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                GameObject part = new GameObject("Parte");
                part.transform.SetParent(_ghost.transform, false);
                // A raiz de um modelo solto guarda o giro de importação; a de um prefab nosso é neutra.
                Matrix4x4 m = (_placing != null ? root.worldToLocalMatrix : Matrix4x4.identity) * mesh.transform.localToWorldMatrix;
                part.transform.SetLocalPositionAndRotation(m.GetPosition(), m.rotation);
                part.transform.localScale = m.lossyScale;
                part.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                MeshRenderer r = part.AddComponent<MeshRenderer>();
                r.sharedMaterial = _ghostMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        private void ClearGhost()
        {
            if (_ghost != null)
                Destroy(_ghost);
            _ghost = null;
            _ghostSource = null;
        }

        // ------------------------------------------------------------------ Regras (dono e servidor)

        private static void PoseOf(Building b, PieceKey key, int turn, out Vector3 position, out Quaternion rotation)
        {
            BuildingModel.LocalPose(key, turn, out Vector3 local, out Quaternion localRotation);
            position = b.transform.TransformPoint(local);
            rotation = b.transform.rotation * localRotation;
        }

        /// <summary>O meio da peça, para saber de qual vaga a mira está mais perto.</summary>
        private static Vector3 MiddleOf(Building b, PieceKey key)
        {
            PoseOf(b, key, 0, out Vector3 position, out _);
            return key.Slot == PieceSlot.Chao ? position : position + Vector3.up * (BuildingModel.Height * 0.5f);
        }

        private float Reach => settings.reach + (IsServerInitialized ? ServerTolerance : 0f);

        private BuildResult CheckCost(InventoryModel model, PieceKind kind, PieceTier tier) =>
            model.CountStored(settings.MaterialOf(tier)) >= settings.CostOf(kind, tier) ? BuildResult.Ok : BuildResult.FaltaMaterial;

        private BuildResult CheckBuild(Building b, PieceKey key, PieceKind kind, int turn, InventoryModel model)
        {
            BuildResult r = b.Model.Check(kind, key);
            if (r != BuildResult.Ok)
                return r;
            PoseOf(b, key, turn, out Vector3 position, out Quaternion rotation);
            if (Vector3.Distance(MiddleOf(b, key), Eye) > Reach)
                return BuildResult.LongeDemais;
            if (kind == PieceKind.Fundacao && !GroundFits(position, rotation))
                return BuildResult.TerrenoIrregular;
            if (!IsFree(kind, position, rotation, b))
                return BuildResult.AlgoNoCaminho;
            return CheckCost(model, kind, PieceTier.Madeira);
        }

        /// <summary>Fundação solta: começa uma construção nova. Acerta a altura pelo ponto mais alto do chão.</summary>
        private BuildResult CheckFound(ref Vector3 position, Quaternion rotation, InventoryModel model)
        {
            if (!TryGroundHeights(position, rotation, 1.5f, out _, out float highest))
                return BuildResult.TerrenoIrregular;
            position.y = highest + FoundationTop;
            if (Vector3.Distance(position, Eye) > Reach)
                return BuildResult.LongeDemais;
            if (!GroundFits(position, rotation))
                return BuildResult.TerrenoIrregular;
            if (!IsFree(PieceKind.Fundacao, position, rotation, null))
                return BuildResult.AlgoNoCaminho;
            return CheckCost(model, PieceKind.Fundacao, PieceTier.Madeira);
        }

        /// <summary>O chão toca a fundação nos 4 cantos e não passa por cima dela.</summary>
        private bool GroundFits(Vector3 top, Quaternion rotation) =>
            TryGroundHeights(top, rotation, 1.5f, out float lowest, out float highest) && highest <= top.y && lowest >= top.y - FoundationDepth;

        private bool TryGroundHeights(Vector3 center, Quaternion rotation, float above, out float lowest, out float highest)
        {
            lowest = float.MaxValue;
            highest = float.MinValue;
            const float half = BuildingModel.Cell * 0.5f - 0.05f;
            for (int i = 0; i < 5; i++)
            {
                Vector3 corner = i == 4 ? Vector3.zero : new Vector3(i % 2 == 0 ? -half : half, 0f, i < 2 ? -half : half);
                float y = float.MinValue;
                foreach (RaycastHit hit in Physics.RaycastAll(center + rotation * corner + Vector3.up * above, Vector3.down, above + 3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider is CharacterController || hit.collider.GetComponentInParent<Building>() != null || hit.point.y <= y)
                        continue;
                    if (hit.collider.GetComponentInParent<NetworkObject>() != null)
                        continue; // árvore, baú...: quem recusa é o IsFree
                    y = hit.point.y;
                }
                if (y == float.MinValue)
                    return false;
                lowest = Mathf.Min(lowest, y);
                highest = Mathf.Max(highest, y);
            }
            return true;
        }

        private static bool IsFree(PieceKind kind, Vector3 position, Quaternion rotation, Building own)
        {
            if (!PieceShapes.TryGetFreeSpace(kind, out Vector3 center, out Vector3 size))
                return true;
            foreach (Collider c in Physics.OverlapBox(position + rotation * center, size * 0.5f, rotation, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.GetComponentInParent<WorldItem>() != null)
                    continue;
                Building b = c.GetComponentInParent<Building>();
                if (b == null || b != own)
                    return false;
            }
            return true;
        }

        private BuildResult CheckImprove(Building b, PieceKey key, InventoryModel model)
        {
            if (b == null || !b.Model.TryGet(key, out Piece piece))
                return BuildResult.NadaNaMira;
            if (piece.Tier == PieceTier.Metal)
                return BuildResult.NivelMaximo;
            if (Vector3.Distance(MiddleOf(b, key), Eye) > Reach + 1.5f)
                return BuildResult.LongeDemais;
            return CheckCost(model, piece.Kind, piece.Tier + 1);
        }

        private Target CheckPlace(ItemDefinition item, Vector3 point, Vector3 normal, float yaw, InventoryModel model)
        {
            Target t = new Target { Position = point, Rotation = Quaternion.Euler(0f, yaw, 0f), HasPose = true };
            BoxCollider box = item.places.GetComponent<BoxCollider>();
            if (Vector3.Distance(point, Eye) > Reach)
                t.Result = BuildResult.LongeDemais;
            else if (normal.y < 0.9f)
                t.Result = BuildResult.TerrenoIrregular;
            else if (Physics.CheckBox(point + t.Rotation * box.center + Vector3.up * 0.08f, box.size * 0.5f - Vector3.one * 0.03f, t.Rotation, ~0, QueryTriggerInteraction.Ignore))
                t.Result = BuildResult.AlgoNoCaminho;
            return t;
        }

        // ------------------------------------------------------------------ Servidor

        /// <summary>(Servidor) o jogador usou um item de base: ele escolhe o lugar.</summary>
        [Server]
        public void ServerStartPlacing(ItemInstance item) => TargetStartPlacing(Owner, item.Uid, item.Definition.id);

        [Server]
        public void ServerNotify(string message, bool good) => TargetNotice(Owner, message, good);

        private bool Refuse(BuildResult result)
        {
            if (result == BuildResult.Ok)
                return false;
            TargetNotice(Owner, BuildingText.Describe(result), false);
            return true;
        }

        private bool MayEdit(Building b) => b != null && b.ServerOwner == ServerKey && Territory.Allows(ServerKey, b.transform.position);

        private void Spend(PieceKind kind, PieceTier tier)
        {
            _inventory.ServerSpend(settings.MaterialOf(tier), settings.CostOf(kind, tier));
        }

        private void Built(Building b, PieceKey key, PieceKind kind, int turn)
        {
            Spend(kind, PieceTier.Madeira);
            b.ServerSet(key, new Piece { Kind = kind, Turn = turn });
            ObserversHammer(MiddleOf(b, key), PieceTier.Madeira);
            if (TryGetComponent(out PlayerProgression progression))
                progression.ServerReward(settings.xpPerPiece);
        }

        private bool CanAct => !IsDead && _inventory.ServerModel.HeldItem != null && _inventory.ServerModel.HeldItem.Definition.buildsBase;

        [ServerRpc]
        private void ServerFound(Vector3 position, float yaw)
        {
            if (!CanAct || BaseWorld.Instance == null)
                return;
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            if (Refuse(CheckFound(ref position, rotation, _inventory.ServerModel)) || Refuse(Territory.Allows(ServerKey, position) ? BuildResult.Ok : BuildResult.BaseDeOutro))
                return;
            Building b = BaseWorld.Instance.ServerCreateBuilding(position, yaw, ServerKey);
            Built(b, new PieceKey(0, 0, 0, PieceSlot.Chao), PieceKind.Fundacao, 0);
        }

        [ServerRpc]
        private void ServerBuild(NetworkObject target, int packedKey, PieceKind kind, byte turn)
        {
            if (!CanAct || target == null || !target.TryGetComponent(out Building b) || !Enum.IsDefined(typeof(PieceKind), kind))
                return;
            PieceKey key = PieceKey.Unpack(packedKey);
            if (Refuse(MayEdit(b) ? CheckBuild(b, key, kind, turn & 3, _inventory.ServerModel) : BuildResult.BaseDeOutro))
                return;
            Built(b, key, kind, kind == PieceKind.Escada ? turn & 3 : 0);
        }

        [ServerRpc]
        private void ServerImprove(NetworkObject target, int packedKey)
        {
            Building b = target != null ? target.GetComponent<Building>() : null;
            PieceKey key = PieceKey.Unpack(packedKey);
            if (!CanAct || Refuse(MayEdit(b) ? CheckImprove(b, key, _inventory.ServerModel) : BuildResult.BaseDeOutro))
                return;
            b.Model.TryGet(key, out Piece piece);
            piece.Tier++;
            Spend(piece.Kind, piece.Tier);
            b.ServerSet(key, piece);
            ObserversHammer(MiddleOf(b, key), piece.Tier);
        }

        [ServerRpc]
        private void ServerDemolish(NetworkObject target, int packedKey)
        {
            Building b = target != null ? target.GetComponent<Building>() : null;
            PieceKey key = PieceKey.Unpack(packedKey);
            if (!CanAct || Refuse(!MayEdit(b) ? BuildResult.BaseDeOutro : !b.Model.Has(key) ? BuildResult.NadaNaMira
                    : Vector3.Distance(MiddleOf(b, key), Eye) > Reach + 1.5f ? BuildResult.LongeDemais : BuildResult.Ok))
                return;
            b.Model.TryGet(key, out Piece aimed);
            ObserversHammer(MiddleOf(b, key), aimed.Tier);
            Dictionary<ItemDefinition, int> back = new Dictionary<ItemDefinition, int>();
            foreach (Piece piece in b.ServerRemove(key))
            {
                ItemDefinition material = settings.MaterialOf(piece.Tier);
                back.TryGetValue(material, out int n);
                back[material] = n + settings.RefundOf(piece);
            }
            foreach (KeyValuePair<ItemDefinition, int> r in back)
            {
                if (r.Value > 0)
                    _inventory.ServerGiveBack(r.Key, r.Value);
            }
        }

        [ServerRpc]
        private void ServerPlace(int uid, Vector3 position, float yaw)
        {
            ItemInstance item = _inventory.ServerModel.Find(uid);
            if (IsDead || item == null || item.Definition.places == null || BaseWorld.Instance == null)
                return;
            ItemDefinition def = item.Definition;
            if (Refuse(CheckPlace(def, position, Vector3.up, yaw, _inventory.ServerModel).Result)
                || Refuse(Territory.Allows(ServerKey, position) ? BuildResult.Ok : BuildResult.BaseDeOutro)
                || _inventory.ServerTakeCount(uid, 1) != InventoryResult.Ok)
                return;
            BaseWorld.Instance.ServerPlace(def, position, yaw, ServerKey);
            ObserversHammer(position + Vector3.up * 0.3f, PieceTier.Madeira);
        }

        /// <summary>Demolir num objeto colocado: ele volta inteiro para o inventário.</summary>
        [ServerRpc]
        private void ServerTakeBack(NetworkObject target)
        {
            Placeable placeable = target != null ? target.GetComponent<Placeable>() : null;
            if (!CanAct || placeable == null || Refuse(placeable.ServerOwner != ServerKey ? BuildResult.NadaNaMira
                    : Vector3.Distance(placeable.transform.position, Eye) > Reach + 1.5f ? BuildResult.LongeDemais
                    : placeable.ServerHasContents ? BuildResult.TemCoisaDentro : BuildResult.Ok))
                return;
            ItemDefinition item = placeable.Item;
            placeable.Despawn();
            _inventory.ServerGiveBack(item, 1);
        }

        // ------------------------------------------------------------------ Avisos

        [TargetRpc]
        private void TargetStartPlacing(NetworkConnection conn, int uid, string itemId)
        {
            _placingUid = uid;
            _placing = _inventory.Database.Get(itemId);
            _turn = 0;
            PlacingStarted?.Invoke();
        }

        [TargetRpc]
        private void TargetNotice(NetworkConnection conn, string message, bool good) => Notice?.Invoke(message, good);

        [ObserversRpc]
        private void ObserversHammer(Vector3 point, PieceTier tier) =>
            ShotEffects.Instance.PlayImpact(point, Vector3.up, tier == PieceTier.Madeira ? new Color(0.64f, 0.45f, 0.27f) : new Color(0.6f, 0.59f, 0.57f), (ShotEffects.Impact)tier);
    }
}
