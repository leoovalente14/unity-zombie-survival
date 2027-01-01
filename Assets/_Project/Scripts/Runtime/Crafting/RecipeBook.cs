using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Crafting
{
    /// <summary>Lista das receitas do jogo, na ordem em que aparecem na tela. Arquivo: Data/RecipeBook.asset.</summary>
    [CreateAssetMenu(fileName = "RecipeBook", menuName = "Zombie Survival/Recipe Book")]
    public sealed class RecipeBook : ScriptableObject
    {
        [SerializeField] private List<RecipeDefinition> recipes = new List<RecipeDefinition>();

        public IReadOnlyList<RecipeDefinition> Recipes => recipes;

        public RecipeDefinition Get(string id) => recipes.Find(r => r != null && r.id == id);

        /// <summary>Substitui a lista (usado pelo menu de editor e pelos testes).</summary>
        public void SetRecipes(IEnumerable<RecipeDefinition> definitions) => recipes = new List<RecipeDefinition>(definitions);
    }
}
