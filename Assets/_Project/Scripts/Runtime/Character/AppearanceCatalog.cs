using System;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// Onde os modelos 3D da criação de personagem são encaixados (Data/AppearanceCatalog.asset).
    ///
    /// Enquanto um espaço estiver vazio, o jogo usa uma peça provisória feita de blocos.
    /// Quando o modelo da Meshy/Mixamo chegar: arraste o FBX (ou prefab) no espaço certo e ajuste
    /// posição/rotação/escala até encaixar na cabeça (dá para ajustar com o jogo rodando na tela de criação).
    /// </summary>
    [CreateAssetMenu(menuName = "Zombie Survival/Catálogo de aparência", fileName = "AppearanceCatalog")]
    public sealed class AppearanceCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Part
        {
            public string name;
            [Tooltip("Modelo (FBX ou prefab). Vazio = peça provisória de blocos.")]
            public GameObject model;
            [Tooltip("Ajuste fino em relação ao osso da cabeça (metros).")]
            public Vector3 offset;
            public Vector3 rotation;
            [Min(0.01f)] public float scale = 1f;
            [Tooltip("Ajuste extra quando a peça vai no corpo feminino (a cabeça pode ter outro tamanho).")]
            public Vector3 femaleOffset;
            [Min(0.01f)] public float femaleScale = 1f;
        }

        [Serializable]
        public sealed class Body
        {
            public string name;
            [Tooltip("Corpo riggado do Mixamo (FBX). Vazio = boneco provisório de blocos.")]
            public GameObject model;
            [Tooltip("Escala do modelo para ficar com a altura certa (~1,8 m).")]
            [Min(0.01f)] public float scale = 1f;
            public Vector3 rotation;
            [Tooltip("Só materiais com estes nomes recebem a cor da pele (separe a pele das roupas no Blender).")]
            public string[] skinMaterialNames = { "Pele", "Skin" };
            [Tooltip("Animações deste corpo (rig Generic: cada corpo tem as suas). Vazio = usa a do catálogo.")]
            public RuntimeAnimatorController animatorController;
            [Tooltip("Material do corpo (com a textura da Meshy). Vazio = usa o que veio no modelo.")]
            public Material material;
            [Tooltip("Uma textura por tom de pele (mesma ordem de AppearancePalette.SkinColors). " +
                     "Quando a pele e a roupa estão na mesma textura, trocar a textura inteira é o jeito de mudar só a pele.")]
            public Texture2D[] skinTextures;
        }

        public Body masculino = new Body { name = "Masculino" };
        public Body feminino = new Body { name = "Feminino" };

        [Tooltip("Os 5 cabelos (o \"sem cabelo\" não precisa de espaço).")]
        public Part[] hairs = NewParts("Curto", "Topete", "Moicano", "Longo", "Coque");

        [Tooltip("As 5 barbas (o \"sem barba\" não precisa de espaço).")]
        public Part[] beards = NewParts("Bigode", "Cavanhaque", "Por fazer", "Cheia", "Lenhador");

        [Tooltip("Material branco usado nas peças provisórias e como base para pintar por código.")]
        public Material placeholderMaterial;

        [Tooltip("Animações usadas quando o corpo não tem as suas. Vazio = boneco parado.")]
        public RuntimeAnimatorController animatorController;

        [Tooltip("Nos modelos do Mixamo o osso da cabeça fica na base do crânio: deslocamento (m) até o centro da cabeça, " +
                 "usado pelas peças provisórias de cabelo e barba.")]
        public Vector3 modelHeadCenter = new Vector3(0f, 0.11f, 0.02f);

        [Tooltip("Nomes procurados para achar o osso da cabeça no modelo (o do Mixamo é mixamorig:Head).")]
        public string[] headBoneNames = { "mixamorig:Head", "Head", "head" };

        public Body GetBody(BodyType type) => type == BodyType.Feminino ? feminino : masculino;

        /// <summary>style 1..5 → peça; 0 ou fora da faixa → null.</summary>
        public Part GetHair(int style) => Get(hairs, style);
        public Part GetBeard(int style) => Get(beards, style);

        public string HairName(int style) => style <= 0 ? "Sem cabelo" : Get(hairs, style)?.name ?? $"Cabelo {style}";
        public string BeardName(int style) => style <= 0 ? "Sem barba" : Get(beards, style)?.name ?? $"Barba {style}";

        private static Part Get(Part[] parts, int style)
        {
            if (parts == null || style < 1 || style > parts.Length)
                return null;
            return parts[style - 1];
        }

        private static Part[] NewParts(params string[] names)
        {
            Part[] parts = new Part[names.Length];
            for (int i = 0; i < names.Length; i++)
                parts[i] = new Part { name = names[i] };
            return parts;
        }
    }
}
