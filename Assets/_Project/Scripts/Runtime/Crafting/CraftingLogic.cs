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
        Morto,
        /// <summary>Longe da bancada que a receita pede.</summary>
        FaltaBancada,
        /// <summary>Receita que ainda não foi aprendida com uma planta.</summary>
        FaltaPlanta,
        /// <summary>Conserto sem arma gasta na mão.</summary>
        NadaParaConsertar,
    }

    /// <summary>Filtros da lista de receitas. A ordem é a dos botões.</summary>
    public enum RecipeGroup : byte
    {
        Todas,
        Saude,
        Armas,
        Roupas,
        Materiais,
        Base,
        Comida,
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
    /// Regras de fabricação em C# puro (testável). Se faltar algo, nada muda no inventário.
    /// Sem espaço (ou peso) para o resultado, a receita é feita do mesmo jeito e quem chama põe a sobra no chão.
    /// Só gasta o que está guardado nos bolsos ou na mochila: nunca a roupa vestida nem a arma na mão.
    /// </summary>
    public static class CraftingLogic
    {
        /// <summary>Limite de um pedido só.</summary>
        public const int MaxBatch = 20;

        /// <summary>Em que filtro a receita aparece, pelo que ela produz.</summary>
        public static RecipeGroup GroupOf(RecipeDefinition recipe)
        {
            ItemDefinition o = recipe.output;
            if (o == null) return RecipeGroup.Materiais;
            if (recipe.repairsHeld) return RecipeGroup.Armas;
            if (o.places != null || o.buildsBase) return RecipeGroup.Base;
            if (o.food > 0f || o.water > 0f) return RecipeGroup.Comida;
            if (o.IsConsumable) return RecipeGroup.Saude;
            if (o.IsWeapon) return RecipeGroup.Armas;
            return o.IsClothing || o.IsBackpack ? RecipeGroup.Roupas : RecipeGroup.Materiais;
        }

        /// <summary>A receita gasta este item ou precisa dele como ferramenta?</summary>
        public static bool Uses(RecipeDefinition recipe, ItemDefinition item)
        {
            if (recipe == null || item == null)
                return false;
            bool spends = recipe.washes != null ? item == recipe.washes || item.washesItems : recipe.ingredients.Any(i => i.item == item);
            return spends || recipe.tools.Contains(item);
        }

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
            int max = recipe.washes != null || recipe.repairsHeld ? 1 : MaxBatch;
            foreach (CraftRequirement r in GetRequirements(model, recipe, database))
                max = Mathf.Min(max, r.IsTool ? (r.Met ? max : 0) : r.Have / r.Need);
            return max;
        }

        /// <summary>Dá para fabricar agora? Não muda nada.</summary>
        /// <param name="context">Bancadas por perto e plantas aprendidas (vazio = só receitas de mão).</param>
        public static CraftResult Check(InventoryModel model, RecipeDefinition recipe, ItemDatabase database, CraftContext context = default)
        {
            if (model == null || database == null || recipe == null || recipe.output == null || (recipe.washes == null && recipe.ingredients.Count == 0))
                return CraftResult.ReceitaInvalida;

            if (!context.Knows(recipe))
                return CraftResult.FaltaPlanta;
            if (!context.Benches.Has(recipe.bench))
                return CraftResult.FaltaBancada;
            if (recipe.repairsHeld && !CanRepairHeld(model))
                return CraftResult.NadaParaConsertar;

            CraftResult missing = CraftResult.Ok;
            foreach (CraftRequirement r in GetRequirements(model, recipe, database))
            {
                if (r.Met)
                    continue;
                if (!r.IsTool)
                    return CraftResult.FaltaMaterial;
                missing = CraftResult.FaltaFerramenta;
            }
            return missing;
        }

        /// <summary>Gasta os materiais e guarda o resultado. Se faltar algo, o inventário fica como estava.</summary>
        /// <param name="overflow">Unidades do resultado que não couberam (espaço ou peso): vão para o chão.</param>
        public static CraftResult TryCraft(InventoryModel model, RecipeDefinition recipe, float maxWeight, ItemDatabase database, out int overflow, CraftContext context = default)
        {
            overflow = 0;
            CraftResult result = Check(model, recipe, database, context);
            if (result != CraftResult.Ok)
                return result;

            if (recipe.washes != null) // a pilha limpa fica no lugar da suja
                return model.TryWash(model.FindStored(recipe.washes).Uid) == InventoryResult.Ok ? CraftResult.Ok : CraftResult.ReceitaInvalida;

            foreach (RecipeDefinition.Ingredient i in recipe.ingredients)
                model.TryTakeStored(i.item, i.count);
            if (recipe.repairsHeld)
            {
                model.HeldItem.Wear = 0f;
                model.HeldItem.Jammed = false;
                return CraftResult.Ok;
            }
            overflow = recipe.outputCount - model.TryAdd(recipe.output, recipe.outputCount, maxWeight);
            return CraftResult.Ok;
        }

        private static bool CanRepairHeld(InventoryModel model) =>
            model.HeldItem != null && model.HeldItem.Definition.HasDurability && (model.HeldItem.Wear > 0f || model.HeldItem.Jammed);

        public static string Describe(CraftResult result)
        {
            switch (result)
            {
                case CraftResult.Ok: return "Pronto para fabricar";
                case CraftResult.FaltaMaterial: return "Falta material";
                case CraftResult.FaltaFerramenta: return "Falta a ferramenta";
                case CraftResult.FaltaBancada: return "Chegue perto da bancada";
                case CraftResult.FaltaPlanta: return "Ache e leia a planta para aprender";
                case CraftResult.NadaParaConsertar: return "Segure uma arma gasta";
                case CraftResult.Morto: return "Você está morto";
                default: return "Receita inválida";
            }
        }
    }
}
