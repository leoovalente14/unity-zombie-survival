using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Building;
using ZombieSurvival.Crafting;
using ZombieSurvival.Diseases;
using ZombieSurvival.Interaction;
using ZombieSurvival.Progression;
using ZombieSurvival.Temperature;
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
        private PlayerDisease _disease;
        private PlayerBleeding _bleeding;
        private PlayerProgression _progression;

        public InventorySettings Settings => settings;
        public ItemDatabase Database => database;
        /// <summary>Cópia do inventário no dono (para a tela). No servidor use ServerModel.</summary>
        public InventoryModel Model => _client;
        public InventoryModel ServerModel => _server;
        public float Weight => _weight.Value;
        /// <summary>Kg a mais em todos os limites de peso, vindos da Força (Sistema 15).</summary>
        public float CarryBonus => _progression != null ? _progression.CarryBonus : 0f;
        public LoadLevel Load => CarryLogic.GetLevel(_weight.Value - CarryBonus, settings);
        public CarryModifiers Carry => settings != null ? CarryLogic.GetModifiers(_weight.Value - CarryBonus, settings) : CarryModifiers.None;

        private void Awake()
        {
            int w = settings != null ? settings.pocketsWidth : 6;
            int h = settings != null ? settings.pocketsHeight : 2;
            _server = new InventoryModel(w, h);
            _client = new InventoryModel(w, h);
            _vitals = GetComponent<PlayerVitals>();
            _disease = GetComponent<PlayerDisease>();
            _bleeding = GetComponent<PlayerBleeding>();
            _progression = GetComponent<PlayerProgression>();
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
        /// <summary>Botão Organizar: junta pilhas e arruma bolsos e mochila.</summary>
        public void RequestSort() => ServerSort();
        /// <summary>Põe um item num espaço da hotbar (uid 0 = esvaziar o espaço).</summary>
        public void RequestSetHotbar(int slot, int uid) => ServerSetHotbar((byte)slot, uid);
        /// <summary>Teclas 1 a 6: usa o item daquele espaço, igual ao clique direito.</summary>
        public void RequestUseHotbar(int slot) => ServerUseHotbar((byte)slot);

        [ServerRpc]
        private void ServerMove(int uid, ContainerId target, byte x, byte y, bool rotated)
        {
            Finish(IsDead ? InventoryResult.Morto : _server.TryMove(uid, target, x, y, rotated));
        }

        [ServerRpc]
        private void ServerSort()
        {
            if (!IsDead)
                _server.Sort();
            Finish(IsDead ? InventoryResult.Morto : InventoryResult.Ok);
        }

        [ServerRpc]
        private void ServerMerge(int sourceUid, int targetUid)
        {
            Finish(IsDead ? InventoryResult.Morto : _server.TryMerge(sourceUid, targetUid));
        }

        [ServerRpc]
        private void ServerSetHotbar(byte slot, int uid)
        {
            Finish(IsDead ? InventoryResult.Morto : _server.SetHotbar(slot, uid));
        }

        [ServerRpc]
        private void ServerUseHotbar(byte slot)
        {
            ItemInstance item = _server.GetHotbarItem(slot);
            Use(item != null ? item.Uid : 0);
        }

        [ServerRpc]
        private void ServerUse(int uid) => Use(uid);

        private void Use(int uid)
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
            if (def.IsBandage)
            {
                UseBandage(item);
            }
            else if (def.IsConsumable)
            {
                InventoryResult r = _server.TryConsume(uid, out _);
                if (r == InventoryResult.Ok && _vitals != null)
                {
                    bool cooked = def.warmMinutes > 0f;
                    float cooking = cooked && TryGetComponent(out PlayerProgression progression) ? progression.MealMultiplier : 1f;
                    if (def.food > 0f) _vitals.Eat(def.food * cooking);
                    if (def.water > 0f) _vitals.Drink(def.water * cooking);
                    if (cooked && TryGetComponent(out PlayerTemperature temperature))
                        temperature.ServerWarmMeal(def.warmMinutes);
                    if (def.heal > 0f) _vitals.Heal(def.heal);
                }
                if (r == InventoryResult.Ok && _disease != null)
                    _disease.ServerConsume(def);
                if (r == InventoryResult.Ok && def.closesWound && _bleeding != null)
                    _bleeding.ServerCloseWound();
                Finish(r);
            }
            else if (def.teaches != null)
            {
                // Planta: ensina a receita e é gasta. Repetida, fica guardada (dá para entregar a outro jogador).
                bool isNew = TryGetComponent(out PlayerCrafting crafting) && crafting.ServerLearn(def.teaches);
                Finish(isNew ? _server.TryTakeCount(uid, 1) : InventoryResult.JaAprendida);
            }
            else if (def.places != null)
            {
                if (TryGetComponent(out PlayerBuilding building))
                    building.ServerStartPlacing(item);
                Finish(InventoryResult.Ok);
            }
            else if (def.IsRepairKit)
            {
                Finish(_server.TryRepair(uid));
            }
            else if (def.IsWeapon)
            {
                Finish(_server.ToggleHold(uid));
            }
            else if (def.IsBackpack && from != ContainerId.BackpackSlot)
            {
                Finish(_server.TryMove(uid, ContainerId.BackpackSlot, 0, 0, false));
            }
            else if (def.IsClothing)
            {
                // Clique direito: veste; se já está vestida, tira e guarda.
                Finish(from == ContainerId.Clothing ? _server.TryUndress(uid) : _server.TryMove(uid, ContainerId.Clothing, (int)def.clothingSlot, 0, false));
            }
            else if (def.washesItems)
            {
                // Álcool, produto de limpeza: limpa a primeira pilha suja que achar.
                ItemInstance dirty = _server.AllItems().Find(i => InventoryModel.CanWash(i.Definition, def));
                Finish(dirty != null ? _server.TryWash(dirty.Uid, uid) : InventoryResult.NadaParaLimpar);
            }
            else
            {
                Finish(InventoryResult.NaoConsumivel);
            }
        }

        /// <summary>
        /// Sangrando: a bandagem estanca e é gasta (a suja pode infeccionar).
        /// Sem sangrar, a suja é limpa com um item de limpeza, se houver.
        /// </summary>
        private void UseBandage(ItemInstance item)
        {
            ItemDefinition def = item.Definition;
            if (_bleeding == null || !_bleeding.ServerIsBleeding)
            {
                Finish(def.washedItem != null ? _server.TryWash(item.Uid) : InventoryResult.SemFerimento);
                return;
            }

            InventoryResult r = _server.TryConsume(item.Uid, out _);
            if (r == InventoryResult.Ok)
            {
                if (def.heal > 0f && _vitals != null)
                    _vitals.Heal(def.heal);
                _bleeding.ServerBandage(def.bandage == BandageKind.Limpa);
            }
            Finish(r);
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
        public int ServerAdd(ItemDefinition def, int count, float wear = 0f)
        {
            if (IsDead)
                return 0;
            int added = _server.TryAdd(def, count, MaxWeight, wear);
            if (added > 0)
                Finish(InventoryResult.Ok);
            return added;
        }

        /// <summary>Põe na mão uma arma vinda de fora (armário/chão). Devolve quantas entraram (0 ou 1).</summary>
        [Server]
        public int ServerAddAndHold(ItemDefinition def, float wear = 0f)
        {
            InventoryResult r = IsDead ? InventoryResult.Morto : _server.TryAddToHand(def, MaxWeight, wear);
            Finish(r);
            return r == InventoryResult.Ok ? 1 : 0;
        }

        /// <summary>Guarda itens vindos de fora (armário/chão) numa posição exata. Devolve quantos entraram.</summary>
        [Server]
        public int ServerAddAt(ItemDefinition def, int count, ContainerId target, int x, int y, bool rotated, float wear = 0f)
        {
            if (IsDead)
            {
                Finish(InventoryResult.Morto);
                return 0;
            }
            int added = _server.TryAddAt(def, count, target, x, y, rotated, MaxWeight, out InventoryResult result, wear);
            if (added > 0)
                Finish(InventoryResult.Ok);
            if (result != InventoryResult.Ok)
                Finish(result);
            return added;
        }

        /// <summary>Junta itens vindos de fora numa pilha do inventário. Devolve quantos entraram.</summary>
        [Server]
        public int ServerAddToStack(int targetUid, ItemDefinition def, int count)
        {
            if (IsDead)
            {
                Finish(InventoryResult.Morto);
                return 0;
            }
            int added = _server.TryAddToStack(targetUid, def, count, MaxWeight, out InventoryResult result);
            Finish(added > 0 ? InventoryResult.Ok : result);
            return added;
        }

        /// <summary>Tira um item inteiro do inventário (para colocar num armário). Avisa o dono do resultado.</summary>
        [Server]
        public InventoryResult ServerTakeOut(int uid, out ItemDefinition def, out int count)
        {
            def = null;
            count = 0;
            int loaded = _server.Find(uid)?.Loaded ?? 0;
            InventoryResult r = IsDead ? InventoryResult.Morto : _server.TryTakeOut(uid, out def, out count);
            // O armário guarda só tipo e quantidade: a arma vai descarregada e as balas do pente ficam com o jogador.
            if (r == InventoryResult.Ok && loaded > 0)
                StoreOrDrop(def.ammo, loaded);
            Finish(r);
            return r;
        }

        /// <summary>Tira algumas unidades de uma pilha (para juntar numa pilha do armário).</summary>
        [Server]
        public InventoryResult ServerTakeCount(int uid, int count)
        {
            InventoryResult r = IsDead ? InventoryResult.Morto : _server.TryTakeCount(uid, count);
            Finish(r);
            return r;
        }

        /// <summary>Gasta material guardado nos bolsos ou na mochila. false = não tinha.</summary>
        [Server]
        public bool ServerSpend(ItemDefinition def, int count)
        {
            bool ok = !IsDead && _server.TryTakeStored(def, count);
            Finish(InventoryResult.Ok);
            return ok;
        }

        /// <summary>Devolve unidades ao inventário quando a transferência falhou do outro lado (não deveria acontecer).</summary>
        [Server]
        public void ServerGiveBack(ItemDefinition def, int count, float wear = 0f)
        {
            StoreOrDrop(def, count, wear);
            Finish(InventoryResult.Ok);
        }

        /// <summary>Guarda onde couber; o que não couber cai no chão.</summary>
        private void StoreOrDrop(ItemDefinition def, int count, float wear = 0f)
        {
            int added = _server.TryAdd(def, count, wear: wear);
            if (added < count)
                Drop(def, count - added, wear);
        }

        private void Drop(ItemDefinition def, int count, float wear = 0f) =>
            SpawnWorldItem(new List<ItemStackData> { new ItemStackData { ItemId = def.id, Count = count, Wear = wear } }, false, DropPosition());

        /// <summary>(Servidor) quanto as roupas vestidas esquentam, em °C.</summary>
        public float ServerClothingWarmth => _server != null ? _server.ClothingWarmth : 0f;

        public float MaxWeight => settings != null ? settings.maxWeight + CarryBonus : 0f;

        /// <summary>Avisa o dono por que algo não entrou (ex.: ao pegar do chão).</summary>
        [Server]
        public void ServerReportFailure(InventoryResult result) => Finish(result);

        /// <summary>Peso que ainda cabe antes do limite absoluto.</summary>
        public bool WouldExceedMaxWeight(ItemDefinition def) => settings != null && _server.TotalWeight + def.weight > MaxWeight + 0.0001f;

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

        /// <summary>Gasta a arma na mão (golpes que acertaram) e avisa o dono.</summary>
        [Server]
        public void ServerWearHeld(float uses = 1f)
        {
            if (_server.HeldItem == null || !_server.HeldItem.Definition.HasDurability)
                return;
            DurabilityLogic.Use(_server.HeldItem, uses);
            Finish(InventoryResult.Ok);
        }

        /// <summary>Gasta os materiais e guarda o resultado de uma receita. O que não couber cai no chão.</summary>
        [Server]
        public CraftResult ServerCraft(RecipeDefinition recipe, CraftContext context, out bool dropped)
        {
            dropped = false;
            if (IsDead)
                return CraftResult.Morto;
            CraftResult r = CraftingLogic.TryCraft(_server, recipe, MaxWeight, database, out int overflow, context);
            if (r != CraftResult.Ok)
                return r;
            dropped = overflow > 0;
            if (dropped)
                Drop(recipe.output, overflow);
            Finish(InventoryResult.Ok);
            return r;
        }

        /// <summary>Recarrega a arma na mão com a munição guardada.</summary>
        [Server]
        public void ServerReloadHeld()
        {
            _server.ReloadHeld();
            Finish(InventoryResult.Ok);
        }

        /// <summary>Manda a foto de novo: a cópia do dono ficou diferente (ex.: um tiro recusado).</summary>
        [Server]
        public void ServerResync() => Finish(InventoryResult.Ok);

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
            stacks.Add(new ItemStackData { ItemId = item.Definition.id, Count = item.Count, Wear = item.Wear });
            if (item.Loaded > 0)
                stacks.Add(new ItemStackData { ItemId = item.Definition.ammo.id, Count = item.Loaded }); // as balas do pente vão junto
            if (includeContents && item.Contents != null)
            {
                foreach (GridEntry e in item.Contents.Entries)
                    AddStacks(e.Item, stacks);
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
