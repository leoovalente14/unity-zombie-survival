using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Crafting
{
    /// <summary>
    /// Uma receita (dados, não lógica): o que gasta, que ferramenta pede, quanto demora e o que sai.
    /// Cada receita é um arquivo em Data/Recipes, ajustável no Inspector. Receita nova precisa entrar no RecipeBook.
    /// </summary>
    [CreateAssetMenu(fileName = "Receita", menuName = "Zombie Survival/Receita")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        [Serializable]
        public struct Ingredient
        {
            public ItemDefinition item;
            [Min(1)] public int count;
        }

        [Tooltip("Identificador único e fixo (ex.: 'mochila_pequena'). É o que vai pela rede.")]
        public string id;
        [Tooltip("Nome na lista (ex.: 'Rasgar jaqueta'). Vazio = nome do resultado.")]
        public string displayName;
        [Tooltip("Item cujo desenho aparece na lista. Vazio = o resultado.")]
        public ItemDefinition iconItem;

        [Header("Resultado")]
        public ItemDefinition output;
        [Min(1)] public int outputCount = 1;

        [Header("Custo")]
        public List<Ingredient> ingredients = new List<Ingredient>();
        [Tooltip("Precisa ter, mas não gasta (ex.: faca). Vale na mão ou guardada.")]
        public List<ItemDefinition> tools = new List<ItemDefinition>();
        [Min(0.1f)] public float seconds = 3f;

        [Header("Limpeza")]
        [Tooltip("Receita de limpar: lava uma pilha inteira deste item com 1 unidade de qualquer item de limpeza. Os ingredientes acima são ignorados.")]
        public ItemDefinition washes;

        public string Title => !string.IsNullOrEmpty(displayName) ? displayName : output != null ? output.displayName : id;
        public ItemDefinition IconItem => iconItem != null ? iconItem : output;
    }
}
