using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Crafting
{
    /// <summary>Resultado de uma tentativa de fabricar (a tela mostra o motivo quando falha).</summary>
    public enum CraftResult : byte
    {
        Ok,
        ReceitaInvalida,
        FaltaMaterial,
        FaltaFerramenta,
        SemEspaco,
        PesadoDemais,
        Morto,
    }

    /// <summary>Uma linha do "precisa de": quanto a receita pede e quanto o jogador tem.</summary>
    public struct CraftRequirement
    {
        public string Name;
        /// <summary>De quem mostrar o desenho.</summary>
        public ItemDefinition Item;
        public int Have;
        public int Need;
        /// <summary>Precisa ter, mas não gasta.</summary>
        public bool IsTool;
        public bool Met => Have >= Need;
    }

    /// <summary>
    /// Regras de fabricação em C# puro (testável). Ou tudo dá certo, ou nada muda no inventário.
    /// Só gasta o que está guardado nos bolsos ou na mochila: nunca a roupa vestida nem a arma na mão.
    /// </summary>
    public static class CraftingLogic
    {
        /// <summary>Limite de um pedido só.</summary>
        public const int MaxBatch = 20;

        /// <summary>Tudo que a receita pede, com o que o jogador tem. O database só serve para achar os itens de limpeza.</summary>
        public static List<CraftRequirement> GetRequirements(InventoryModel model, RecipeDefinition recipe, ItemDatabase database)
        {
            List<CraftRequirement> list = new List<CraftRequirement>();
            if (recipe.washes != null)
            {
                list.Add(new CraftRequirement { Name = recipe.washes.displayName, Item = recipe.washes, Have = model.CountStored(recipe.washes), Need = 1 });
                List<ItemDefinition> cleaners = database.Items.Where(i => i != null && i.washesItems).ToList();
                if (cleaners.Count > 0)
                {
                    ItemDefinition owned = cleaners.Find(c => model.CountStored(c) > 0);
                    list.Add(new CraftRequirement
                    {
                        Name = string.Join(" ou ", cleaners.Select((c, i) => i == 0 ? c.displayName : c.displayName.ToLowerInvariant())),
                        Item = owned != null ? owned : cleaners[0],
                        Have = cleaners.Sum(model.CountStored),
                        Need = 1,
                    });
                }
            }
            else
            {
                foreach (RecipeDefinition.Ingredient i in recipe.ingredients)
                    list.Add(new CraftRequirement { Name = i.item.displayName, Item = i.item, Have = model.CountStored(i.item), Need = i.count });
            }
            foreach (ItemDefinition tool in recipe.tools)
                list.Add(new CraftRequirement { Name = tool.displayName, Item = tool, Have = model.CountOf(tool), Need = 1, IsTool = true });
            return list;
        }

        /// <summary>Quantas vezes seguidas os materiais dão (0 = falta algo). Não olha espaço nem peso.</summary>
        public static int MaxCrafts(InventoryModel model, RecipeDefinition recipe, ItemDatabase database)
        {
            int max = recipe.washes != null ? 1 : MaxBatch;
            foreach (CraftRequirement r in GetRequirements(model, recipe, database))
                max = Mathf.Min(max, r.IsTool ? (r.Met ? max : 0) : r.Have / r.Need);
            return max;
        }

        /// <summary>Dá para fabricar agora? Não muda nada.</summary>
        public static CraftResult Check(InventoryModel model, RecipeDefinition recipe, float maxWeight, ItemDatabase database)
        {
            if (model == null || database == null || recipe == null || recipe.output == null || (recipe.washes == null && recipe.ingredients.Count == 0))
                return CraftResult.ReceitaInvalida;

            CraftResult missing = CraftResult.Ok;
            foreach (CraftRequirement r in GetRequirements(model, recipe, database))
            {
                if (r.Met)
                    continue;
                if (!r.IsTool)
                    return CraftResult.FaltaMaterial;
                missing = CraftResult.FaltaFerramenta;
            }
            if (missing != CraftResult.Ok)
                return missing;

            // Ensaia numa cópia: gastar os materiais pode abrir o espaço que o resultado precisa.
            InventoryModel copy = new InventoryModel(model.Pockets.Width, model.Pockets.Height);
            copy.Load(model.ToSnapshot(), database);
            return Apply(copy, recipe, maxWeight);
        }

        /// <summary>Gasta os materiais e guarda o resultado. Se não der, o inventário fica como estava.</summary>
        public static CraftResult TryCraft(InventoryModel model, RecipeDefinition recipe, float maxWeight, ItemDatabase database)
        {
            CraftResult result = Check(model, recipe, maxWeight, database);
            return result == CraftResult.Ok ? Apply(model, recipe, maxWeight) : result;
        }

        /// <summary>Pode parar no meio se falhar: só use no inventário de verdade depois do ensaio.</summary>
        private static CraftResult Apply(InventoryModel model, RecipeDefinition recipe, float maxWeight)
        {
            if (recipe.washes != null)
            {
                ItemInstance dirty = model.FindStored(recipe.washes);
                return dirty != null && model.TryWash(dirty.Uid) == InventoryResult.Ok ? CraftResult.Ok : CraftResult.FaltaMaterial;
            }

            float before = model.TotalWeight;
            foreach (RecipeDefinition.Ingredient i in recipe.ingredients)
            {
                if (!model.TryTakeStored(i.item, i.count))
                    return CraftResult.FaltaMaterial;
            }
            float after = model.TotalWeight + recipe.output.weight * recipe.outputCount;
            if (maxWeight > 0f && after > maxWeight + 0.0001f && after > before)
                return CraftResult.PesadoDemais;
            return model.TryAdd(recipe.output, recipe.outputCount) == recipe.outputCount ? CraftResult.Ok : CraftResult.SemEspaco;
        }

        public static string Describe(CraftResult result)
        {
            switch (result)
            {
                case CraftResult.Ok: return "Pronto para fabricar";
                case CraftResult.FaltaMaterial: return "Falta material";
                case CraftResult.FaltaFerramenta: return "Falta a ferramenta";
                case CraftResult.SemEspaco: return "Sem espaço para guardar o resultado";
                case CraftResult.PesadoDemais: return "Peso máximo atingido";
                case CraftResult.Morto: return "Você está morto";
                default: return "Receita inválida";
            }
        }
    }
}
