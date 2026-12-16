using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// Lista de todos os itens do jogo. A rede e o salvamento mandam só o id (texto curto);
    /// cada máquina usa esta lista para achar a ficha completa (tamanho, peso, cor...).
    /// Arquivo: Data/ItemDatabase.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "ItemDatabase", menuName = "Zombie Survival/Item Database")]
    public sealed class ItemDatabase : ScriptableObject
    {
        [SerializeField] private List<ItemDefinition> items = new List<ItemDefinition>();

        private Dictionary<string, ItemDefinition> _byId;

        public IReadOnlyList<ItemDefinition> Items => items;

        public ItemDefinition Get(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            if (_byId == null)
            {
                _byId = new Dictionary<string, ItemDefinition>();
                foreach (ItemDefinition def in items)
                {
                    if (def == null || string.IsNullOrEmpty(def.id))
                        continue;
                    if (_byId.ContainsKey(def.id))
                        Debug.LogWarning($"[ItemDatabase] Id repetido: '{def.id}'.");
                    else
                        _byId.Add(def.id, def);
                }
            }

            return _byId.TryGetValue(id, out ItemDefinition found) ? found : null;
        }

        /// <summary>Substitui a lista (usado pelo menu de editor e pelos testes).</summary>
        public void SetItems(IEnumerable<ItemDefinition> definitions)
        {
            items = new List<ItemDefinition>(definitions);
            _byId = null;
        }

        private void OnValidate() => _byId = null;
    }
}
