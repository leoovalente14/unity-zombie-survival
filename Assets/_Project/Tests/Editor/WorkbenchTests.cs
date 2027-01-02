using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes das bancadas e plantas (Sistema 18), com as receitas de verdade do projeto.</summary>
    public sealed class WorkbenchTests
    {
        private ItemDatabase _db;
        private RecipeBook _book;
        private InventoryModel _inv;

        [SetUp]
        public void SetUp()
        {
            _db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/ItemDatabase.asset");
            _book = AssetDatabase.LoadAssetAtPath<RecipeBook>("Assets/_Project/Data/RecipeBook.asset");
            _inv = new InventoryModel(8, 8);
        }

        private static CraftContext Near(BenchKind bench, params string[] learned)
        {
            CraftContext c = new CraftContext { Learned = learned };
            c.Benches.Add(bench);
            return c;
        }

        private void Give(string id, int count) => Assert.AreEqual(count, _inv.TryAdd(_db.Get(id), count, 0f), id);
        private CraftResult Craft(string id, CraftContext c) => CraftingLogic.TryCraft(_inv, _book.Get(id), 0f, _db, out _, c);

        [Test]
        public void ReceitaDeBancadaSoFuncionaPertoDela()
        {
            Give("sucata_metal", 2);
            Give("madeira", 1);
            Give("tecido", 1);
            Assert.AreEqual(CraftResult.FaltaBancada, Craft("machado", default));
            Assert.AreEqual(CraftResult.FaltaBancada, Craft("machado", Near(BenchKind.Armas)));
            Assert.AreEqual(2, _inv.CountStored(_db.Get("sucata_metal")), "recusada não gasta nada");
            Assert.AreEqual(CraftResult.Ok, Craft("machado", Near(BenchKind.Metalurgia)));
            Assert.AreEqual(1, _inv.CountOf(_db.Get("machado")));
            Assert.AreEqual(0, _inv.CountStored(_db.Get("sucata_metal")));
        }

        [Test]
        public void ReceitaComPlantaPrecisaSerAprendida()
        {
            Give("sucata_metal", 1);
            Give("carvao_ativado", 1);
            Assert.AreEqual(CraftResult.FaltaPlanta, Craft("municao_556", Near(BenchKind.Armas)));
            Assert.AreEqual(CraftResult.FaltaPlanta, Craft("municao_556", Near(BenchKind.Armas, "rifle")));
            Assert.AreEqual(CraftResult.Ok, Craft("municao_556", Near(BenchKind.Armas, "municao_556")));
            Assert.AreEqual(15, _inv.CountOf(_db.Get("municao_556")));
        }

        [Test]
        public void BancadaDeArmasDeixaComoNova()
        {
            Give("sucata_metal", 1);
            Give("tecido", 1);
            Assert.AreEqual(CraftResult.NadaParaConsertar, Craft("consertar_arma", Near(BenchKind.Armas)));
            Assert.AreEqual(InventoryResult.Ok, _inv.TryAddToHand(_db.Get("taco"), 0f));
            Assert.AreEqual(CraftResult.NadaParaConsertar, Craft("consertar_arma", Near(BenchKind.Armas)), "nova não se conserta");
            _inv.HeldItem.Wear = 1f;
            Assert.AreEqual(CraftResult.Ok, Craft("consertar_arma", Near(BenchKind.Armas)));
            Assert.AreEqual(0f, _inv.HeldItem.Wear);
            Assert.AreEqual(0, _inv.CountOf(_db.Get("sucata_metal")));
            Assert.AreEqual(0, _inv.CountOf(_db.Get("kit_arma")), "conserto não entrega o item do desenho");
        }

        [Test]
        public void TodaPlantaEnsinaUmaReceitaQuePedePlanta()
        {
            List<ItemDefinition> plans = _db.Items.Where(i => i != null && i.teaches != null).ToList();
            Assert.GreaterOrEqual(plans.Count, 4);
            foreach (ItemDefinition plan in plans)
                Assert.IsTrue(plan.teaches.needsBlueprint && _book.Recipes.Contains(plan.teaches), plan.id);
            foreach (RecipeDefinition recipe in _book.Recipes.Where(r => r.needsBlueprint))
                Assert.IsTrue(plans.Exists(p => p.teaches == recipe), recipe.id + " não tem como ser aprendida");
        }

        [Test]
        public void TodaBancadaUsadaTemPrefab()
        {
            List<BenchKind> made = new[] { "Bancada_Carpintaria", "Bancada_Metal", "Bancada_Armas" }
                .Select(n => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{n}.prefab").GetComponent<Workbench>().Kind).ToList();
            foreach (RecipeDefinition recipe in _book.Recipes.Where(r => r.bench != BenchKind.Nenhuma && r.bench != BenchKind.Cozinha))
                Assert.Contains(recipe.bench, made, recipe.id);
        }

        [Test]
        public void ReceitasAprendidasVaoParaOSave()
        {
            PlayerSaveData data = SaveSystem.FromJson(SaveSystem.ToJson(new PlayerSaveData { recipes = new List<string> { "rifle" } }));
            Assert.AreEqual(new List<string> { "rifle" }, data.recipes);
            Assert.IsEmpty(SaveSystem.FromJson("{\"version\":1}").recipes, "save antigo começa sem nenhuma");
        }
    }
}
