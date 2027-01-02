using System;
using System.Collections.Generic;
using System.Text;
using FishNet.Managing;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Interaction
{
    /// <summary>Uma pilha de itens no chão: id do item + quantidade.</summary>
    [Serializable]
    public struct ItemStackData
    {
        public string ItemId;
        public int Count;
        /// <summary>Desgaste da arma, de 0 a 1.</summary>
        public float Wear;
    }

    /// <summary>
    /// Item (ou sacola com vários itens) no chão do mundo. E = pegar.
    /// O servidor guarda o conteúdo; os clientes só recebem o visual (cor/tamanho) e o texto.
    /// </summary>
    public sealed class WorldItem : NetworkBehaviour, IInteractable
    {
        [SerializeField] private ItemDatabase database;
        [Tooltip("Modelos 3D por item. Item sem modelo aparece como cubo colorido.")]
        [SerializeField] private ItemModelCatalog models;
        [Tooltip("Cubo que representa o item (ganha a cor e o tamanho do item).")]
        [SerializeField] private Transform visual;
        [SerializeField] private Color bagColor = new Color(0.35f, 0.25f, 0.15f);

        /// <summary>(Servidor) disparado quando alguém pega tudo e o item some.</summary>
        public event Action<WorldItem> ServerEmptied;

        private readonly SyncVar<string> _label = new SyncVar<string>();
        private readonly SyncVar<string> _visualItemId = new SyncVar<string>();
        private readonly SyncVar<bool> _isBag = new SyncVar<bool>();

        private readonly List<ItemStackData> _stacks = new List<ItemStackData>();
        private string _bagName;
        private Mesh _cubeMesh;
        private Material _cubeMaterial;

        public string Prompt => _isBag.Value ? $"Pegar itens: {_label.Value}" : $"Pegar {_label.Value}";
        public IReadOnlyList<ItemStackData> ServerStacks => _stacks;

        private void Awake()
        {
            if (visual != null)
            {
                _cubeMesh = visual.GetComponent<MeshFilter>().sharedMesh;
                _cubeMaterial = visual.GetComponent<Renderer>().sharedMaterial;
            }
            _visualItemId.OnChange += (_, _, _) => RefreshVisual();
            _isBag.OnChange += (_, _, _) => RefreshVisual();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            RefreshVisual();
        }

        /// <summary>Cria e spawna um item no chão (só no servidor). Ele "cai" até o chão abaixo da posição.</summary>
        public static WorldItem ServerSpawn(WorldItem prefab, NetworkManager networkManager, IEnumerable<ItemStackData> stacks,
            bool isBag, Vector3 position, string bagName = null)
        {
            if (Physics.Raycast(position + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                position = hit.point;

            WorldItem item = Instantiate(prefab, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            item._stacks.AddRange(stacks);
            item._isBag.Value = isBag;
            item._bagName = bagName;
            item.UpdateSyncedInfo();
            networkManager.ServerManager.Spawn(item.gameObject);
            return item;
        }

        public void ServerInteract(GameObject player)
        {
            if (!IsServerInitialized)
                return;

            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            if (inventory == null || database == null)
                return;

            bool tookAny = false;
            InventoryResult failure = InventoryResult.Ok;
            for (int i = 0; i < _stacks.Count; i++)
            {
                ItemStackData stack = _stacks[i];
                ItemDefinition def = database.Get(stack.ItemId);
                if (def == null)
                    continue;

                int added = inventory.ServerAdd(def, stack.Count, stack.Wear);
                if (added > 0)
                    tookAny = true;
                if (added < stack.Count)
                    failure = inventory.WouldExceedMaxWeight(def) ? InventoryResult.PesadoDemais : InventoryResult.SemEspaco;

                stack.Count -= added;
                _stacks[i] = stack;
            }
            _stacks.RemoveAll(s => s.Count <= 0 || database.Get(s.ItemId) == null);

            if (failure != InventoryResult.Ok)
                inventory.ServerReportFailure(failure);

            if (_stacks.Count == 0)
            {
                ServerEmptied?.Invoke(this);
                Despawn();
            }
            else if (tookAny)
            {
                UpdateSyncedInfo();
            }
        }

        /// <summary>
        /// (Servidor) Tira unidades de UMA pilha deste item no chão (usado pela aba "Chão" do inventário).
        /// Confere se a pilha ainda é o item esperado (outro jogador pode ter pego antes). Devolve quantas saíram.
        /// </summary>
        public int ServerTakeFromStack(int index, string itemId, int count)
        {
            if (!IsServerInitialized || index < 0 || index >= _stacks.Count || _stacks[index].ItemId != itemId || count <= 0)
                return 0;

            ItemStackData stack = _stacks[index];
            int taken = Mathf.Min(count, stack.Count);
            stack.Count -= taken;
            if (stack.Count <= 0)
                _stacks.RemoveAt(index);
            else
                _stacks[index] = stack;

            if (_stacks.Count == 0)
            {
                ServerEmptied?.Invoke(this);
                Despawn();
            }
            else
            {
                UpdateSyncedInfo();
            }
            return taken;
        }

        private void UpdateSyncedInfo()
        {
            if (_isBag.Value)
            {
                _label.Value = (string.IsNullOrEmpty(_bagName) ? "sacola" : _bagName) + $" ({_stacks.Count} pilhas)";
                _visualItemId.Value = string.Empty;
                return;
            }

            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < _stacks.Count; i++)
            {
                ItemDefinition def = database != null ? database.Get(_stacks[i].ItemId) : null;
                if (i > 0) sb.Append(" + ");
                sb.Append(def != null ? def.displayName : _stacks[i].ItemId);
                if (_stacks[i].Count > 1) sb.Append(" x").Append(_stacks[i].Count);
            }
            _label.Value = sb.ToString();
            _visualItemId.Value = _stacks.Count > 0 ? _stacks[0].ItemId : string.Empty;
        }

        private void RefreshVisual()
        {
            if (visual == null)
                return;

            ItemModelCatalog.Entry model = default;
            bool hasModel = models != null && (_isBag.Value ? models.TryGetBag(out model) : models.TryGet(_visualItemId.Value, out model));
            if (hasModel)
                ShowModel(model);
            else
                ShowCube();
        }

        private void ShowModel(ItemModelCatalog.Entry model)
        {
            visual.localPosition = model.position;
            visual.localRotation = model.rotation;
            visual.localScale = model.scale;
            visual.GetComponent<MeshFilter>().sharedMesh = model.mesh;
            Renderer r = visual.GetComponent<Renderer>();
            r.sharedMaterial = models.Material;
            r.SetPropertyBlock(null);
            FitCollider(model.size);
        }

        private void ShowCube()
        {
            visual.GetComponent<MeshFilter>().sharedMesh = _cubeMesh;
            visual.GetComponent<Renderer>().sharedMaterial = _cubeMaterial;
            visual.localRotation = Quaternion.identity;

            Color color = bagColor;
            Vector3 size = new Vector3(0.6f, 0.35f, 0.5f);
            if (!_isBag.Value)
            {
                ItemDefinition def = database != null ? database.Get(_visualItemId.Value) : null;
                if (def != null)
                {
                    color = def.color;
                    size = new Vector3(0.15f + def.width * 0.15f, 0.15f, 0.15f + def.height * 0.15f);
                }
            }

            visual.localScale = size;
            visual.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
            Renderer r = visual.GetComponent<Renderer>();
            if (r != null)
            {
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                r.SetPropertyBlock(block);
            }

            FitCollider(size);
        }

        private void FitCollider(Vector3 size)
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
            {
                // Um pouco maior que o visual, para ficar fácil de mirar.
                box.size = size + new Vector3(0.3f, 0.4f, 0.3f);
                box.center = new Vector3(0f, box.size.y * 0.5f, 0f);
            }
        }
    }
}
