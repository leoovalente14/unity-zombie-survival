using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;

namespace ZombieSurvival.Building
{
    /// <summary>
    /// Objeto que o jogador coloca no mundo a partir de um item (baú, bancada, cama, fogueira...).
    /// As bancadas do mapa usam os mesmos prefabs, mas sem dono: não se salvam nem se tiram.
    /// </summary>
    public sealed class Placeable : NetworkBehaviour
    {
        public static readonly List<Placeable> All = new List<Placeable>();

        [Tooltip("Item que vira este objeto (e volta ao ser tirado).")]
        [SerializeField] private ItemDefinition item;

        public ItemDefinition Item => item;
        /// <summary>(Servidor) quem colocou. Vazio = faz parte do mapa.</summary>
        public string ServerOwner { get; set; }

        private float _nextCheck;

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        /// <summary>(Servidor) baú com coisas dentro?</summary>
        public bool ServerHasContents => TryGetComponent(out LootContainer c) && c.ServerModel != null && !c.ServerModel.IsEmpty;

        private void Update()
        {
            if (!IsServerInitialized || string.IsNullOrEmpty(ServerOwner) || Time.time < _nextCheck)
                return;
            _nextCheck = Time.time + 1f;
            if (!HasGround())
                ServerBreak();
        }

        /// <summary>O chão embaixo ainda existe? (A peça da base pode ter sido demolida.)</summary>
        private bool HasGround()
        {
            foreach (RaycastHit hit in Physics.RaycastAll(transform.position + Vector3.up * 0.4f, Vector3.down, 0.5f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(transform) && !(hit.collider is CharacterController))
                    return true;
            }
            return false;
        }

        /// <summary>Ficou sem chão: vira itens caídos, com tudo o que tinha dentro.</summary>
        private void ServerBreak()
        {
            List<ItemStackData> stacks = new List<ItemStackData> { new ItemStackData { ItemId = item.id, Count = 1 } };
            if (TryGetComponent(out LootContainer container))
            {
                foreach (GridEntry e in container.ServerModel.Grid.Entries)
                    stacks.Add(new ItemStackData { ItemId = e.Item.Definition.id, Count = e.Item.Count, Wear = e.Item.Wear });
            }
            if (BaseWorld.Instance != null)
                WorldItem.ServerSpawn(BaseWorld.Instance.WorldItemPrefab, NetworkManager, stacks, stacks.Count > 1, transform.position, item.displayName);
            Despawn();
        }
    }
}
