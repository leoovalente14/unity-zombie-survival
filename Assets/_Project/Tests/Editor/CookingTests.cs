using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;
using ZombieSurvival.Progression;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes da cozinha, das luvas e dos calçados (Sistema 20), com os dados de verdade do projeto.</summary>
    public sealed class CookingTests
    {
        private ItemDatabase _db;
        private RecipeBook _book;
        private InventoryModel _inv;
        private CraftContext _fire;

        [SetUp]
        public void SetUp()
        {
            _db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/ItemDatabase.asset");
            _book = AssetDatabase.LoadAssetAtPath<RecipeBook>("Assets/_Project/Data/RecipeBook.asset");
            _inv = new InventoryModel(8, 8);
            _fire = default;
            _fire.Benches.Add(BenchKind.Cozinha);
        }

        private void Give(string id, int count) => Assert.AreEqual(count, _inv.TryAdd(_db.Get(id), count, 0f), id);
        private CraftResult Craft(string id, CraftContext c) => CraftingLogic.TryCraft(_inv, _book.Get(id), 0f, _db, out _, c);

        private void Wear(string id)
        {
            Give(id, 1);
            Assert.AreEqual(InventoryResult.Ok, _inv.TryMove(_inv.FindStored(_db.Get(id)).Uid, ContainerId.Clothing, (int)_db.Get(id).clothingSlot, 0, false));
        }

        [Test]
        public void SoCozinhaPertoDaFogueira()
        {
            Give("batata", 1);
            Assert.AreEqual(CraftResult.FaltaBancada, Craft("batata_assada", default));
            Assert.AreEqual(CraftResult.Ok, Craft("batata_assada", _fire));
            Assert.AreEqual(0, _inv.CountStored(_db.Get("batata")));
            Assert.AreEqual(1, _inv.CountStored(_db.Get("batata_assada")));
        }

        [Test]
        public void FerverPedePanelaENaoGastaEla()
        {
            Give("agua_suja", 1);
            Assert.AreNotEqual(CraftResult.Ok, Craft("ferver_agua", _fire));
            Give("panela", 1);
            Assert.AreEqual(CraftResult.Ok, Craft("ferver_agua", _fire));
            Assert.AreEqual(1, _inv.CountStored(_db.Get("garrafa_agua")));
            Assert.AreEqual(1, _inv.CountStored(_db.Get("panela")));
        }

        [Test]
        public void CozidoESempreMelhorQueCruSemRisco()
        {
            foreach ((string raw, string cooked) in new[] { ("batata", "batata_assada"), ("lata_feijao", "feijao_quente") })
                Assert.Greater(_db.Get(cooked).food, _db.Get(raw).food, cooked);
            foreach (ItemDefinition meal in _db.Items.Where(i => i != null && i.warmMinutes > 0f))
            {
                Assert.AreEqual(0f, meal.poisonChance, meal.id);
                Assert.AreEqual(RecipeGroup.Comida, CraftingLogic.GroupOf(_book.Get(meal.id)), meal.id);
            }
        }

        [Test]
        public void LuvasECalcadosDaoSeusBonus()
        {
            Assert.AreEqual((1f, 1f), (_inv.ToolWear, _inv.StepNoise));
            Wear("luvas_trabalho");
            Wear("tenis");
            Assert.AreEqual(0.7f, _inv.ToolWear, 0.001f);
            Assert.AreEqual(0.7f, _inv.StepNoise, 0.001f);
            Assert.AreEqual(2f, _inv.ClothingWarmth, 0.001f);
            Wear("botas"); // troca com o tênis
            Assert.AreEqual(1f, _inv.StepNoise, 0.001f);
            Assert.AreEqual(5f, _inv.ClothingWarmth, 0.001f);
        }

        [Test]
        public void RoupasAntigasNaoMudamNada()
        {
            foreach (string id in new[] { "gorro", "jaqueta", "calca_jeans", "cinto" })
                Assert.AreEqual((1f, 1f), (_db.Get(id).toolWear, _db.Get(id).stepNoise), id);
        }

        [Test]
        public void PontoDeCozinhaNaoMexeNosOutros()
        {
            ProgressionSettings s = ScriptableObject.CreateInstance<ProgressionSettings>();
            int spent = ProgressionLogic.Spend(4, ProgressionLogic.Spend(4, 0, Perk.Artesanato, s), Perk.Cozinha, s);
            Assert.AreEqual((1, 1, 2), (ProgressionLogic.RankOf(spent, Perk.Artesanato), ProgressionLogic.RankOf(spent, Perk.Cozinha), ProgressionLogic.PointsSpent(spent)));
            Object.DestroyImmediate(s);
        }
    }
}
