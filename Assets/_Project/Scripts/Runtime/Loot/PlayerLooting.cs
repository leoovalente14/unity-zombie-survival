using System;
using System.Collections.Generic;
using System.Text;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Loot
{
    /// <summary>
    /// Painel de loot ao lado do inventário. "Jogador pede, servidor decide":
    /// - Tab abre o inventário com a aba "Chão": itens no chão e nas mesas por perto (sem busca, aparecem na hora).
    /// - E num armário abre o inventário com o armário ao lado; os itens dele vão sendo identificados.
    /// O servidor guarda o que está aberto e manda ao dono uma "foto" (LootSnapshot) sempre que algo muda.
    /// </summary>
    public sealed class PlayerLooting : NetworkBehaviour
    {
        /// <summary>Componente do jogador desta máquina (a tela usa isto).</summary>
        public static PlayerLooting Local { get; private set; }

        [Tooltip("Raio (metros) em volta do jogador para a aba Chão.")]
        [SerializeField] private float groundRadius = 2.5f;
        [Tooltip("Distância máxima até o armário aberto (fecha se passar disso).")]
        [SerializeField] private float containerReach = 3.5f;
        [SerializeField] private int groundWidth = 8;
        [SerializeField] private int groundHeight = 8;
        [Tooltip("Segundos entre olhadas no chão em volta (servidor).")]
        [SerializeField] private float groundRefresh = 0.4f;

        /// <summary>(Dono) a foto do painel mudou.</summary>
        public event Action Changed;
        /// <summary>(Dono) o servidor abriu um armário: a tela do inventário deve abrir.</summary>
        public event Action ContainerOpened;
        /// <summary>(Dono) o servidor recusou um pedido.</summary>
        public event Action<InventoryResult> ActionFailed;

        /// <summary>(Dono) última foto recebida.</summary>
        public LootSnapshot Current { get; private set; }
        /// <summary>(Dono) Time.time em que a foto chegou (para animar a barra de busca).</summary>
        public float ReceivedAt { get; private set; }

        private PlayerInventory _inventory;
        private PlayerVitals _vitals;
        private PlayerMotor _motor;

        // ---- Servidor
        private LootSourceKind _kind;
        private LootContainer _container;
        /// <summary>Armário que estava aberto antes de olhar a aba Chão (para poder voltar a ele).</summary>
        private LootContainer _previousContainer;
        private LootContainerModel _ground;
        private readonly Dictionary<int, GroundRef> _groundRefs = new Dictionary<int, GroundRef>();
        private string _groundSignature;
        private float _groundTimer;
        private float _checkTimer;

        private struct GroundRef
        {
            public WorldItem Item;
            public int StackIndex;
            public string ItemId;
        }

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _vitals = GetComponent<PlayerVitals>();
            _motor = GetComponent<PlayerMotor>();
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

        public override void OnStopServer()
        {
            base.OnStopServer();
            CloseServer(notify: false);
        }

        private ItemDatabase Database => _inventory != null ? _inventory.Database : null;
        private bool IsDead => _vitals != null && _vitals.IsDead;
        private Vector3 Eye => transform.position + Vector3.up * (_motor != null ? _motor.EyeHeight : 1.6f);

        // ================================================================== Pedidos do dono

        public void RequestOpenGround() => ServerOpenGround();
        public void RequestClose() => ServerClose();
        /// <summary>Volta da aba Chão para o armário que estava aberto.</summary>
        public void RequestReopenContainer() => ServerReopenContainer();
        /// <summary>Botão Pegar tudo: guarda tudo o que já foi identificado e couber.</summary>
        public void RequestTakeAll() => ServerTakeAll();
        /// <summary>Arrastou do painel para uma grade do inventário (ou para o espaço da mochila).</summary>
        public void RequestTake(int lootUid, ContainerId target, int x, int y, bool rotated) =>
            ServerTake(lootUid, target, (byte)Mathf.Clamp(x, 0, 255), (byte)Mathf.Clamp(y, 0, 255), rotated);
        /// <summary>Arrastou do painel em cima de uma pilha igual do inventário.</summary>
        public void RequestTakeToStack(int lootUid, int inventoryUid) => ServerTakeToStack(lootUid, inventoryUid);
        /// <summary>Clique direito / Ctrl+clique num item do painel: guarda onde couber.</summary>
        public void RequestQuickTake(int lootUid) => ServerQuickTake(lootUid);
        /// <summary>Arrastou uma arma do painel para o espaço "Na mão": guarda onde couber e segura.</summary>
        public void RequestTakeAndHold(int lootUid) => ServerTakeAndHold(lootUid);
        /// <summary>Arrastou do inventário para a grade do armário.</summary>
        public void RequestPut(int inventoryUid, int x, int y, bool rotated) =>
            ServerPut(inventoryUid, (byte)Mathf.Clamp(x, 0, 255), (byte)Mathf.Clamp(y, 0, 255), rotated);
        /// <summary>Arrastou do inventário em cima de uma pilha igual do armário.</summary>
        public void RequestPutToStack(int inventoryUid, int lootUid) => ServerPutToStack(inventoryUid, lootUid);
        /// <summary>Ctrl+clique num item do inventário: manda para o armário (ou larga no chão).</summary>
        public void RequestQuickPut(int inventoryUid)
        {
            if (Current.Kind == LootSourceKind.Ground)
                _inventory.RequestDrop(inventoryUid);
            else
                ServerQuickPut(inventoryUid);
        }
        /// <summary>Arruma um item dentro do armário.</summary>
        public void RequestMoveInLoot(int lootUid, int x, int y, bool rotated) =>
            ServerMoveInLoot(lootUid, (byte)Mathf.Clamp(x, 0, 255), (byte)Mathf.Clamp(y, 0, 255), rotated);

        [ServerRpc]
        private void ServerOpenGround()
        {
            if (IsDead)
                return;
            LootContainer previous = _container;
            CloseServer(notify: false);
            _previousContainer = previous;
            _kind = LootSourceKind.Ground;
            _ground = new LootContainerModel(groundWidth, groundHeight);
            _groundSignature = null;
            RefreshGround(force: true);
        }

        [ServerRpc]
        private void ServerClose() => CloseServer(notify: true);

        [ServerRpc]
        private void ServerReopenContainer()
        {
            if (IsDead || _kind != LootSourceKind.Ground)
                return;
            if (!InReach(_previousContainer))
            {
                Fail(InventoryResult.LongeDemais);
                // Fecha e avisa: a tela tira a aba do armário e volta para o chão.
                CloseServer(notify: true);
                return;
            }
            ServerOpenContainer(_previousContainer);
        }

        [ServerRpc]
        private void ServerTakeAll()
        {
            if (IsDead || _kind == LootSourceKind.None || (_kind == LootSourceKind.Container && !CheckContainerOpen()))
                return;

            // Pega um por vez e olha a lista de novo: no chão ela é refeita (com números novos) a cada item que sai.
            HashSet<ItemDefinition> full = new HashSet<ItemDefinition>();
            InventoryResult failure = InventoryResult.Ok;
            for (int guard = 0; guard < 256; guard++)
            {
                LootContainerModel model = _kind == LootSourceKind.Container ? _container.ServerModel : _ground;
                ItemInstance next = null;
                foreach (GridEntry e in model.Grid.Entries)
                {
                    if (!model.IsHidden(e.Item.Uid) && !full.Contains(e.Item.Definition))
                    {
                        next = e.Item;
                        break;
                    }
                }
                if (next == null || !TryGetLootItem(next.Uid, out ItemInstance item, out int available))
                    break;

                ItemDefinition def = item.Definition;
                int added = _inventory.ServerAdd(def, available, item.Wear);
                if (added < available)
                {
                    full.Add(def); // não cabe mais deste; tenta os outros
                    failure = _inventory.WouldExceedMaxWeight(def) ? InventoryResult.PesadoDemais : InventoryResult.SemEspaco;
                }
                RemoveFromSource(item.Uid, def, added);
            }
            if (failure != InventoryResult.Ok)
                Fail(failure);
        }

        [ServerRpc]
        private void ServerTake(int lootUid, ContainerId target, byte x, byte y, bool rotated)
        {
            if (!TryGetLootItem(lootUid, out ItemInstance item, out int available))
                return;
            int added = _inventory.ServerAddAt(item.Definition, available, target, x, y, rotated, item.Wear);
            RemoveFromSource(lootUid, item.Definition, added);
        }

        [ServerRpc]
        private void ServerTakeToStack(int lootUid, int inventoryUid)
        {
            if (!TryGetLootItem(lootUid, out ItemInstance item, out int available))
                return;
            int added = _inventory.ServerAddToStack(inventoryUid, item.Definition, available);
            RemoveFromSource(lootUid, item.Definition, added);
        }

        [ServerRpc]
        private void ServerQuickTake(int lootUid)
        {
            if (!TryGetLootItem(lootUid, out ItemInstance item, out int available))
                return;
            FinishTake(lootUid, item.Definition, available, _inventory.ServerAdd(item.Definition, available, item.Wear));
        }

        [ServerRpc]
        private void ServerTakeAndHold(int lootUid)
        {
            if (!TryGetLootItem(lootUid, out ItemInstance item, out int available))
                return;
            RemoveFromSource(lootUid, item.Definition, _inventory.ServerAddAndHold(item.Definition, item.Wear));
        }

        private void FinishTake(int lootUid, ItemDefinition def, int available, int added)
        {
            if (added < available)
                _inventory.ServerReportFailure(_inventory.WouldExceedMaxWeight(def) ? InventoryResult.PesadoDemais : InventoryResult.SemEspaco);
            RemoveFromSource(lootUid, def, added);
        }

        [ServerRpc]
        private void ServerPut(int inventoryUid, byte x, byte y, bool rotated)
        {
            if (!CheckContainerOpen())
                return;
            LootContainerModel model = _container.ServerModel;
            ItemInstance item = _inventory.ServerModel.Find(inventoryUid);
            if (item == null)
            {
                Fail(InventoryResult.ItemNaoEncontrado);
                return;
            }
            if (!model.Grid.CanPlace(item.Definition, x, y, rotated))
            {
                Fail(InventoryResult.SemEspaco);
                return;
            }
            if (_inventory.ServerTakeOut(inventoryUid, out ItemDefinition def, out int count) != InventoryResult.Ok)
                return;
            if (model.AddAt(def, count, x, y, rotated, item.Wear) == null)
                _inventory.ServerGiveBack(def, count, item.Wear);
            _container.NotifyChanged();
        }

        [ServerRpc]
        private void ServerPutToStack(int inventoryUid, int lootUid)
        {
            if (!CheckContainerOpen())
                return;
            LootContainerModel model = _container.ServerModel;
            ItemInstance item = _inventory.ServerModel.Find(inventoryUid);
            ItemInstance target = model.Find(lootUid);
            if (item == null || target == null || model.IsHidden(lootUid))
            {
                Fail(target != null && model.IsHidden(lootUid) ? InventoryResult.NaoIdentificado : InventoryResult.ItemNaoEncontrado);
                return;
            }
            if (target.Definition != item.Definition || !item.Definition.IsStackable)
            {
                Fail(InventoryResult.NaoEmpilha);
                return;
            }
            int amount = Mathf.Min(item.Count, item.Definition.maxStack - target.Count);
            if (amount <= 0)
            {
                Fail(InventoryResult.SemEspaco);
                return;
            }
            ItemDefinition def = item.Definition;
            if (_inventory.ServerTakeCount(inventoryUid, amount) != InventoryResult.Ok)
                return;
            model.AddToStack(lootUid, def, amount);
            _container.NotifyChanged();
        }

        [ServerRpc]
        private void ServerQuickPut(int inventoryUid)
        {
            if (!CheckContainerOpen())
                return;
            // Sem espaço: nem tira do jogador (tirar descarregaria a arma à toa).
            ItemInstance item = _inventory.ServerModel.Find(inventoryUid);
            if (item != null && !item.Definition.IsStackable && !_container.ServerModel.Grid.TryFindSpace(item.Definition, out _, out _, out _))
            {
                Fail(InventoryResult.SemEspaco);
                return;
            }
            if (_inventory.ServerTakeOut(inventoryUid, out ItemDefinition def, out int count) != InventoryResult.Ok)
                return;
            float wear = item != null ? item.Wear : 0f;
            int added = _container.ServerModel.AddAuto(def, count, hidden: false, wear);
            if (added < count)
            {
                _inventory.ServerGiveBack(def, count - added, wear);
                Fail(InventoryResult.SemEspaco);
            }
            _container.NotifyChanged();
        }

        [ServerRpc]
        private void ServerMoveInLoot(int lootUid, byte x, byte y, bool rotated)
        {
            if (_kind == LootSourceKind.Ground)
            {
                Fail(InventoryResult.LootNaoAceita);
                return;
            }
            if (!CheckContainerOpen())
                return;
            InventoryResult r = _container.ServerModel.Move(lootUid, x, y, rotated);
            if (r != InventoryResult.Ok)
                Fail(r);
            _container.NotifyChanged();
        }

        // ================================================================== Servidor

        /// <summary>(Servidor) abre um armário para este jogador (chamado pelo E no armário).</summary>
        [Server]
        public void ServerOpenContainer(LootContainer container)
        {
            if (container == null || container.ServerModel == null || IsDead)
                return;
            CloseServer(notify: false);
            _kind = LootSourceKind.Container;
            _container = container;
            _container.AddViewer(this);
            _container.ServerChanged += OnContainerChanged;
            SendSnapshot(openInventory: true);
        }

        /// <summary>(Servidor) o armário vai sumir: fecha se este jogador estava olhando.</summary>
        public void ServerCloseIfViewing(LootContainer container)
        {
            if (_container == container)
                CloseServer(notify: true);
        }

        private void Update()
        {
            if (!IsServerInitialized || _kind == LootSourceKind.None)
                return;

            _checkTimer -= Time.deltaTime;
            if (_checkTimer <= 0f)
            {
                _checkTimer = 0.25f;
                if (IsDead || (_kind == LootSourceKind.Container && !ContainerInReach()))
                {
                    CloseServer(notify: true);
                    return;
                }
            }

            if (_kind == LootSourceKind.Ground)
            {
                _groundTimer -= Time.deltaTime;
                if (_groundTimer <= 0f)
                    RefreshGround(force: false);
            }
        }

        private bool ContainerInReach() => InReach(_container);

        private bool InReach(LootContainer container)
        {
            if (container == null || !container.IsSpawned)
                return false;
            Collider col = container.GetComponentInChildren<Collider>();
            Vector3 closest = col != null ? col.ClosestPoint(Eye) : container.transform.position;
            return Vector3.Distance(Eye, closest) <= containerReach;
        }

        private void CloseServer(bool notify)
        {
            if (_container != null)
            {
                _container.ServerChanged -= OnContainerChanged;
                _container.RemoveViewer(this);
            }
            bool wasOpen = _kind != LootSourceKind.None;
            _container = null;
            _previousContainer = null;
            _ground = null;
            _groundRefs.Clear();
            _kind = LootSourceKind.None;
            if (notify && wasOpen && IsServerInitialized && Owner.IsValid)
                TargetSnapshot(Owner, new LootSnapshot { Kind = LootSourceKind.None, Items = Array.Empty<LootItemData>(), Title = string.Empty }, false);
        }

        private void OnContainerChanged() => SendSnapshot(openInventory: false);

        private bool CheckContainerOpen()
        {
            if (_kind != LootSourceKind.Container || _container == null)
            {
                Fail(_kind == LootSourceKind.Ground ? InventoryResult.LootNaoAceita : InventoryResult.LongeDemais);
                return false;
            }
            if (!ContainerInReach())
            {
                Fail(InventoryResult.LongeDemais);
                CloseServer(notify: true);
                return false;
            }
            return true;
        }

        /// <summary>Acha um item do painel aberto que pode ser pego agora (existe, identificado, ainda no chão).</summary>
        private bool TryGetLootItem(int uid, out ItemInstance item, out int available)
        {
            item = null;
            available = 0;
            if (IsDead)
            {
                Fail(InventoryResult.Morto);
                return false;
            }

            LootContainerModel model;
            if (_kind == LootSourceKind.Container)
            {
                if (!CheckContainerOpen())
                    return false;
                model = _container.ServerModel;
            }
            else if (_kind == LootSourceKind.Ground)
            {
                model = _ground;
            }
            else
            {
                Fail(InventoryResult.ItemNaoEncontrado);
                return false;
            }

            InventoryResult r = model.CanTake(uid);
            if (r != InventoryResult.Ok)
            {
                Fail(r);
                return false;
            }
            item = model.Find(uid);
            available = item.Count;

            if (_kind == LootSourceKind.Ground)
            {
                // Confere o item de verdade no mundo (outro jogador pode ter pego, ou ele está longe agora).
                if (!_groundRefs.TryGetValue(uid, out GroundRef g) || g.Item == null || !g.Item.IsSpawned ||
                    g.StackIndex >= g.Item.ServerStacks.Count || g.Item.ServerStacks[g.StackIndex].ItemId != g.ItemId ||
                    !IsGroundItemReachable(g.Item))
                {
                    Fail(InventoryResult.ItemNaoEncontrado);
                    RefreshGround(force: true);
                    return false;
                }
                available = Mathf.Min(available, g.Item.ServerStacks[g.StackIndex].Count);
            }
            return available > 0;
        }

        private void RemoveFromSource(int uid, ItemDefinition def, int count)
        {
            if (count <= 0)
                return;
            if (_kind == LootSourceKind.Container && _container != null)
            {
                _container.ServerModel.Remove(uid, count);
                _container.NotifyChanged();
            }
            else if (_kind == LootSourceKind.Ground && _groundRefs.TryGetValue(uid, out GroundRef g) && g.Item != null)
            {
                g.Item.ServerTakeFromStack(g.StackIndex, def.id, count);
                RefreshGround(force: true);
            }
        }

        // ---- Aba Chão

        private void RefreshGround(bool force)
        {
            _groundTimer = groundRefresh;
            if (_ground == null || Database == null)
                return;

            List<WorldItem> nearby = FindGroundItems();
            string signature = Signature(nearby);
            if (!force && signature == _groundSignature)
                return;
            bool changed = signature != _groundSignature;
            _groundSignature = signature;

            if (changed)
            {
                _ground.Clear();
                _groundRefs.Clear();
                foreach (WorldItem wi in nearby)
                {
                    IReadOnlyList<ItemStackData> stacks = wi.ServerStacks;
                    for (int i = 0; i < stacks.Count; i++)
                    {
                        ItemDefinition def = Database.Get(stacks[i].ItemId);
                        if (def == null || stacks[i].Count <= 0 || !_ground.Grid.TryFindSpace(def, out int x, out int y, out bool rot))
                            continue;
                        ItemInstance inst = _ground.AddAt(def, Mathf.Min(stacks[i].Count, def.maxStack), x, y, rot, stacks[i].Wear);
                        if (inst != null)
                            _groundRefs[inst.Uid] = new GroundRef { Item = wi, StackIndex = i, ItemId = def.id };
                    }
                }
            }
            SendSnapshot(openInventory: false);
        }

        private List<WorldItem> FindGroundItems()
        {
            Vector3 center = transform.position + Vector3.up;
            Collider[] hits = Physics.OverlapSphere(center, groundRadius, ~0, QueryTriggerInteraction.Collide);
            List<WorldItem> list = new List<WorldItem>();
            foreach (Collider c in hits)
            {
                WorldItem wi = c.GetComponentInParent<WorldItem>();
                if (wi != null && wi.IsSpawned && !list.Contains(wi) && IsGroundItemReachable(wi))
                    list.Add(wi);
            }
            list.Sort((a, b) => (a.transform.position - center).sqrMagnitude.CompareTo((b.transform.position - center).sqrMagnitude));
            return list;
        }

        /// <summary>Perto e sem parede no meio (para não pegar coisa do outro lado da parede).</summary>
        private bool IsGroundItemReachable(WorldItem wi)
        {
            Vector3 target = wi.transform.position + Vector3.up * 0.15f;
            if (Vector3.Distance(transform.position + Vector3.up, target) > groundRadius + 0.75f)
                return false;
            if (Physics.Linecast(Eye, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            {
                bool own = hit.transform.IsChildOf(transform) || hit.transform.IsChildOf(wi.transform);
                if (!own)
                    return false;
            }
            return true;
        }

        private static string Signature(List<WorldItem> items)
        {
            StringBuilder sb = new StringBuilder();
            foreach (WorldItem wi in items)
            {
                sb.Append(wi.ObjectId).Append(':');
                foreach (ItemStackData s in wi.ServerStacks)
                    sb.Append(s.ItemId).Append('x').Append(s.Count).Append(',');
                sb.Append('|');
            }
            return sb.ToString();
        }

        // ---- Envio

        private void SendSnapshot(bool openInventory)
        {
            if (!IsServerInitialized || !Owner.IsValid)
                return;
            LootSnapshot snap;
            if (_kind == LootSourceKind.Container && _container != null)
                snap = _container.ServerModel.ToSnapshot(LootSourceKind.Container, _container.Title);
            else if (_kind == LootSourceKind.Ground && _ground != null)
                snap = _ground.ToSnapshot(LootSourceKind.Ground, "Chão (por perto)");
            else
                return;
            TargetSnapshot(Owner, snap, openInventory);
        }

        private void Fail(InventoryResult result)
        {
            if (Owner.IsValid)
                TargetFailed(Owner, result);
        }

        // ================================================================== Dono

        [TargetRpc]
        private void TargetSnapshot(NetworkConnection conn, LootSnapshot snapshot, bool openInventory)
        {
            if (snapshot.Items == null)
                snapshot.Items = Array.Empty<LootItemData>();
            Current = snapshot;
            ReceivedAt = Time.time;
            Changed?.Invoke();
            if (openInventory)
                ContainerOpened?.Invoke();
        }

        [TargetRpc]
        private void TargetFailed(NetworkConnection conn, InventoryResult result) => ActionFailed?.Invoke(result);
    }
}
