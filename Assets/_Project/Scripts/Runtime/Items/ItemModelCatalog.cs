using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// Qual modelo 3D aparece no chão para cada item (pelo id). Arquivo: Data/ItemModelCatalog.asset.
    /// Preenchido pelo editor a partir de Art/Models/Itens/&lt;id&gt;.fbx. Item sem modelo continua como bloco colorido.
    /// </summary>
    public sealed class ItemModelCatalog : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string itemId;
            public Mesh mesh;
            [Tooltip("Pose no chão: posição, rotação e escala do visual.")]
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            [Tooltip("Rotação do modelo em pé, sem deitar no chão (usada na mão).")]
            public Quaternion uprightRotation;
            [Tooltip("Tamanho ocupado no chão, em metros (usado na área de mira).")]
            public Vector3 size;
        }

        [Tooltip("Material único com a paleta de cores de todos os itens.")]
        [SerializeField] private Material material;
        [Tooltip("Sacola: vários itens largados juntos.")]
        [SerializeField] private Entry bag;
        [SerializeField] private List<Entry> entries = new List<Entry>();

        public Material Material => material;
        public IReadOnlyList<Entry> Entries => entries;

        public bool TryGetBag(out Entry entry)
        {
            entry = bag;
            return entry.mesh != null;
        }

        public bool TryGet(string itemId, out Entry entry)
        {
            foreach (Entry e in entries)
            {
                if (e.itemId == itemId && e.mesh != null)
                {
                    entry = e;
                    return true;
                }
            }
            entry = default;
            return false;
        }

        /// <summary>Substitui o conteúdo (usado pelo menu de editor e pelos testes).</summary>
        public void Set(Material mat, Entry bagEntry, IEnumerable<Entry> newEntries)
        {
            material = mat;
            bag = bagEntry;
            entries = new List<Entry>(newEntries);
        }
    }
}
