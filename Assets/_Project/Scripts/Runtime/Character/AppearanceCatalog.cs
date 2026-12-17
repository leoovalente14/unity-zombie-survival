using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// A lista de personagens jogáveis (Data/AppearanceCatalog.asset).
    ///
    /// Cada personagem é um modelo completo (corpo, cabelo e roupa juntos) da Meshy, riggado no Mixamo,
    /// com as animações baixadas no próprio rig. Para adicionar um: crie a pasta
    /// Art/Models/Personagens/&lt;Nome&gt;/ com &lt;Nome&gt;.fbx, &lt;Nome&gt;@Animacao.fbx e a textura (.png),
    /// e rode o menu Zombie Survival &gt; Montar tela de seleção de personagem. Ele entra no fim da lista.
    ///
    /// A ordem da lista é o número salvo no save e mandado pela rede: não reordene depois que o jogo sair
    /// (só adicione no fim). Lista vazia = boneco provisório de blocos.
    /// </summary>
    [CreateAssetMenu(menuName = "Zombie Survival/Catálogo de personagens", fileName = "AppearanceCatalog")]
    public sealed class AppearanceCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Character
        {
            [Tooltip("Nome mostrado na tela (e o nome da pasta em Art/Models/Personagens).")]
            public string name;
            [Tooltip("Modelo riggado do Mixamo (FBX).")]
            public GameObject model;
            [Tooltip("Altura em metros. A escala é calculada a partir dela.")]
            [Min(0.5f)] public float height = 1.8f;
            [Tooltip("Calculada pelo menu a partir da altura.")]
            [Min(0.0001f)] public float scale = 1f;
            public Vector3 rotation;
            [Tooltip("Animações deste personagem (rig Generic: cada um tem as suas).")]
            public RuntimeAnimatorController animatorController;
            [Tooltip("Material com a textura da Meshy. Vazio = o que veio no modelo.")]
            public Material material;
            [Tooltip("Liberado para todos. Desmarque para personagens que serão desbloqueados/vendidos no futuro.")]
            public bool free = true;
        }

        public List<Character> characters = new List<Character>();

        [Tooltip("Material branco usado no boneco provisório de blocos.")]
        public Material placeholderMaterial;

        [Tooltip("Nomes procurados para achar o osso da cabeça no modelo (o do Mixamo é mixamorig:Head).")]
        public string[] headBoneNames = { "mixamorig:Head", "Head", "head" };

        public int Count => characters != null ? characters.Count : 0;

        /// <summary>O personagem na posição index; null se não existe.</summary>
        public Character Get(int index) =>
            characters != null && index >= 0 && index < characters.Count ? characters[index] : null;

        public string NameOf(int index) => Get(index)?.name ?? $"Personagem {index + 1}";

        public Character Find(string characterName) =>
            characters?.Find(c => c != null && string.Equals(c.name, characterName, StringComparison.OrdinalIgnoreCase));
    }
}
