using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Interaction;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// Liga o inventário (InventoryModel) à rede. "Jogador pede, servidor decide":
    /// - O inventário oficial mora no servidor.
    /// - O dono pede (mover, juntar, usar, largar) por ServerRpc; o servidor valida e aplica.
    /// - Depois de cada mudança, o servidor manda ao dono uma "foto" (snapshot) e a tela se redesenha.
    /// - O peso total vai numa SyncVar, porque o movimento (servidor e cliente) precisa dele.
    /// </summary>
    public sealed class PlayerInventory : NetworkBehaviour
    {
        /// <summary>Inventário do jogador desta máquina (null até ele nascer). A tela usa isto.</summary>
        public static PlayerInventory Local { get; private set; }

        [SerializeField] private InventorySettings settings;
        [SerializeField] private ItemDatabase database;
        [Tooltip("Prefab do item no chão (usado ao largar itens e ao morrer).")]
        [SerializeField] private WorldItem worldItemPrefab;

        /// <summary>(Só no dono) a foto mudou: redesenhe a tela.</summary>
        public event Action Changed;
        /// <summary>(Só no dono) o servidor recusou um pedido.</summary>
        public event Action<InventoryResult> ActionFailed;

        private readonly SyncVar<float> _weight = new SyncVar<float>();

        private InventoryModel _server;
        private InventoryModel _client;
        private PlayerVitals _vitals;

        public InventorySettings Settings => settings;
        public ItemDatabase Database => database;
        /// <summary>Cópia do inventário no dono (para a tela). No servidor use ServerModel.</summary>
        public InventoryModel Model => _client;
        public InventoryModel ServerModel => _server;
        public float Weight => _weight.Value;
        public LoadLevel Load => CarryLogic.GetLevel(_weight.Value, settings);
        public CarryModifiers Carry => settings != null ? CarryLogic.GetModifiers(_weight.Value, settings) : CarryModifiers.None;

        private void Awake()
        {
            int w = settings != null ? settings.pocketsWidth : 6;
            int h = settings != null ? settings.pocketsHeight : 2;
            _server = new InventoryModel(w, h);
            _client = new InventoryModel(w, h);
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
        }

        public override void OnSpawnServer(NetworkConnection connection)
        {
            base.OnSpawnServer(connection);
            if (connection == Owner)
                TargetSnapshot(connection, _server.ToSnapshot());
        }

        // ------------------------------------------------------------------ Pedidos do dono

        public void RequestMove(int uid, ContainerId target, int x, int y, bool rotated) => ServerMove(uid, target, (byte)Mathf.Clamp(x, 0, 255), (byte)Mathf.Clamp(y, 0, 255), rotated);
        public void RequestMerge(int sourceUid, int targetUid) => ServerMerge(sourceUid, targetUid);
        /// <summary>Clique direito: come/bebe/cura, segura a arma ou veste a mochila.</summary>
        public void RequestUse(int uid) => ServerUse(uid);
        public void RequestDrop(int uid) => ServerDrop(uid);

        [ServerRpc]
        private void ServerMove(int uid, ContainerId target, byte x, byte y, bool rotated)
        {
            Finish(IsDead ? InventoryResult.Morto : _server.TryMove(uid, target, x, y, rotated));
        }

        [ServerRpc]
        private void ServerMerge(int sourceUid, int targetUid)
        {
            Finish(IsDead ? InventoryResult.Morto : _server.TryMerge(sourceUid, targetUid));
        }

        [ServerRpc]
        private void ServerUse(int uid)
        {
            if (IsDead)
            {
                Finish(InventoryResult.Morto);
                return;
            }

            ItemInstance item = _server.Find(uid, out ContainerId from);
            if (item == null)
            {
                Finish(InventoryResult.ItemNaoEncontrado);
                return;
            }

            ItemDefinition def = item.Definition;
            if (def.IsConsumable)
            {
                InventoryResult r = _server.TryConsume(uid, out _);
                if (r == InventoryResult.Ok && _vitals != null)
                {
                    if (def.food > 0f) _vitals.Eat(def.food);
                    if (def.water > 0f) _vitals.Drink(def.water);
                    if (def.heal > 0f) _vitals.Heal(def.heal);
                }
                Finish(r);
            }
            else if (def.IsMeleeWeapon)
            {
                Finish(_server.ToggleHold(uid));
            }
            else if (def.IsBackpack && from != ContainerId.BackpackSlot)
            {
                Finish(_server.TryMove(uid, ContainerId.BackpackSlot, 0, 0, false));
            }
            else
            {
                Finish(InventoryResult.NaoConsumivel);
            }
        }

        [ServerRpc]
        private void ServerDrop(int uid)
        {
            if (IsDead)
            {
                Finish(InventoryResult.Morto);
                return;
            }

            ItemInstance item = _server.Find(uid);
            if (item == null)
            {
                Finish(InventoryResult.ItemNaoEncontrado);
                return;
            }

            List<ItemStackData> stacks = new List<ItemStackData>();
            AddStacks(item, stacks);
            _server.Discard(uid);
            SpawnWorldItem(stacks, false, DropPosition());
            Finish(InventoryResult.Ok);
        }

        // ------------------------------------------------------------------ API do servidor

        /// <summary>Tenta guardar itens. Devolve quantos entraram (respeitando espaço e peso máximo).</summary>
        [Server]
        public int ServerAdd(ItemDefinition def, int count)
        {
            if (IsDead)
                return 0;
            int added = _server.TryAdd(def, count, settings != null ? settings.maxWeight : 0f);
            if (added > 0)
                Finish(InventoryResult.Ok);
            return added;
        }

        /// <summary>Avisa o dono por que algo não entrou (ex.: ao pegar do chão).</summary>
        [Server]
        public void ServerReportFailure(InventoryResult result) => Finish(result);

        /// <summary>Peso que ainda cabe antes do limite absoluto.</summary>
        public bool WouldExceedMaxWeight(ItemDefinition def) => settings != null && _server.TotalWeight + def.weight > settings.maxWeight + 0.0001f;

        [Server]
        public void ServerClear()
        {
            _server.Clear();
            Finish(InventoryResult.Ok);
        }

        /// <summary>Larga tudo numa sacola no chão (ao morrer). Devolve a sacola, ou null se estava vazio.</summary>
        [Server]
        public WorldItem ServerDropAllAsBag(Vector3 position, string bagLabel)
        {
            List<ItemStackData> stacks = new List<ItemStackData>();
            foreach (ItemInstance item in _server.AllItems())
                AddStacks(item, stacks, includeContents: false);
            _server.Clear();
            Finish(InventoryResult.Ok);
            return stacks.Count > 0 ? SpawnWorldItem(stacks, true, position, bagLabel) : null;
        }

        [Server]
        public InventorySnapshot ServerSnapshot() => _server.ToSnapshot();

        [Server]
        public void ServerLoad(InventorySnapshot snapshot)
        {
            _server.Load(snapshot, database);
            Finish(InventoryResult.Ok);
        }

        /// <summary>Arma na mão (servidor). Null = soco.</summary>
        public ItemDefinition ServerHeldWeapon => _server.HeldItem?.Definition;

        // ------------------------------------------------------------------ Para o dono

        [TargetRpc]
        private void TargetSnapshot(NetworkConnection conn, InventorySnapshot snapshot)
        {
            _client.Load(snapshot, database);
            Changed?.Invoke();
        }

        [TargetRpc]
        private void TargetFailed(NetworkConnection conn, InventoryResult result)
        {
            ActionFailed?.Invoke(result);
        }

        // ------------------------------------------------------------------ Interno

        private bool IsDead => _vitals != null && _vitals.IsDead;

        private void Finish(InventoryResult result)
        {
            if (result == InventoryResult.Ok)
            {
                _weight.Value = _server.TotalWeight;
                if (Owner.IsValid)
                    TargetSnapshot(Owner, _server.ToSnapshot());
            }
            else if (Owner.IsValid)
            {
                TargetFailed(Owner, result);
            }
        }

        private static void AddStacks(ItemInstance item, List<ItemStackData> stacks, bool includeContents = true)
        {
            stacks.Add(new ItemStackData { ItemId = item.Definition.id, Count = item.Count });
            if (includeContents && item.Contents != null)
            {
                foreach (GridEntry e in item.Contents.Entries)
                    stacks.Add(new ItemStackData { ItemId = e.Item.Definition.id, Count = e.Item.Count });
            }
        }

        private Vector3 DropPosition()
        {
            return transform.position + transform.forward * 1.2f + Vector3.up * 0.5f;
        }

        private WorldItem SpawnWorldItem(List<ItemStackData> stacks, bool isBag, Vector3 position, string label = null)
        {
            if (worldItemPrefab == null)
            {
                Debug.LogWarning("[Inventário] Sem prefab de item no chão; o item sumiu.");
                return null;
            }
            return WorldItem.ServerSpawn(worldItemPrefab, NetworkManager, stacks, isBag, position, label);
        }
    }
}
