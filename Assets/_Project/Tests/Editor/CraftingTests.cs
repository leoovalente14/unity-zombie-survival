using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes da fabricação (Sistema 14): gasta certo, não perde nada quando falha e as receitas do projeto fazem sentido.</summary>
    public sealed class CraftingTests
    {
        private readonly List<Object> _created = new List<Object>();
        private ItemDefinition _pano, _faca, _mochila, _gorro, _suja, _limpa, _alcool, _pedra;
        private ItemDatabase _db;
        private InventoryModel _inv;
        private int _overflow;

        [SetUp]
        public void SetUp()
        {
            _pano = Def("pano", 1, 1, 0.1f, 10);
            _faca = Def("faca", 1, 2, 0.3f);
            _faca.meleeDamage = 10f;
            _mochila = Def("mochila", 2, 2, 0.5f);
            _mochila.backpackWidth = 4;
            _mochila.backpackHeight = 3;
            _gorro = Def("gorro", 1, 1, 0.2f);
            _gorro.clothingSlot = ClothingSlot.Cabeca;
            _limpa = Def("limpa", 1, 1, 0.1f, 5);
            _suja = Def("suja", 1, 1, 0.1f, 5);
            _suja.washedItem = _limpa;
            _alcool = Def("alcool", 1, 1, 0.3f, 3);
            _alcool.washesItems = true;
            _pedra = Def("pedra", 1, 1, 5f, 10);
            _db = New<ItemDatabase>();
            _db.SetItems(new[] { _pano, _faca, _mochila, _gorro, _suja, _limpa, _alcool, _pedra });
            _inv = new InventoryModel(3, 2);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in _created)
                Object.DestroyImmediate(o);
            _created.Clear();
        }

        private T New<T>() where T : ScriptableObject
        {
            T o = ScriptableObject.CreateInstance<T>();
            _created.Add(o);
            return o;
        }

        private ItemDefinition Def(string id, int w, int h, float kg, int stack = 1)
        {
            ItemDefinition d = New<ItemDefinition>();
            d.id = d.displayName = id;
            d.width = w;
            d.height = h;
            d.weight = kg;
            d.maxStack = stack;
            return d;
        }

        private RecipeDefinition Recipe(ItemDefinition output, int count, ItemDefinition tool, params (ItemDefinition item, int count)[] cost)
        {
            RecipeDefinition r = New<RecipeDefinition>();
            r.id = output.id;
            r.output = output;
            r.outputCount = count;
            if (tool != null)
                r.tools.Add(tool);
            foreach ((ItemDefinition item, int n) in cost)
                r.ingredients.Add(new RecipeDefinition.Ingredient { item = item, count = n });
            return r;
        }

        private CraftResult Craft(RecipeDefinition r, float maxWeight = 0f) => CraftingLogic.TryCraft(_inv, r, maxWeight, _db, out _overflow);

        [Test]
        public void GastaMateriaisEGuardaResultado()
        {
            _inv.TryAdd(_pano, 5);
            Assert.AreEqual(CraftResult.Ok, Craft(Recipe(_suja, 1, null, (_pano, 2))));
            Assert.AreEqual(3, _inv.CountOf(_pano));
            Assert.AreEqual(1, _inv.CountOf(_suja));
        }

        [Test]
        public void FerramentaENecessariaMasNaoEGasta()
        {
            RecipeDefinition r = Recipe(_mochila, 1, _faca, (_pano, 6));
            _inv.TryAdd(_pano, 6);
            Assert.AreEqual(CraftResult.FaltaFerramenta, Craft(r));
            Assert.AreEqual(6, _inv.CountOf(_pano));
            _inv.TryAdd(_faca, 1);
            _inv.ToggleHold(_inv.FindStored(_faca).Uid); // na mão também vale
            Assert.AreEqual(CraftResult.Ok, Craft(r));
            Assert.AreEqual(1, _inv.CountOf(_faca));
            Assert.AreEqual(0, _inv.CountOf(_pano));
        }

        [Test]
        public void SemMaterialNaoMudaNada()
        {
            _inv.TryAdd(_pano, 1);
            Assert.AreEqual(CraftResult.FaltaMaterial, Craft(Recipe(_suja, 1, null, (_pano, 2))));
            Assert.AreEqual(1, _inv.CountOf(_pano));
        }

        [Test]
        public void SemEspacoFabricaEASobraVaiParaOChao()
        {
            _inv.TryAdd(_pano, 10);
            for (int i = 0; i < 5; i++)
                _inv.TryAdd(_alcool, 3);
            Assert.AreEqual(CraftResult.Ok, Craft(Recipe(_suja, 2, null, (_pano, 2))));
            Assert.AreEqual(2, _overflow);
            Assert.AreEqual(8, _inv.CountOf(_pano));
            Assert.AreEqual(0, _inv.CountOf(_suja));
        }

        [Test]
        public void UsaOEspacoQueOsMateriaisLiberam()
        {
            _inv.TryAdd(_pano, 2);
            for (int i = 0; i < 5; i++)
                _inv.TryAdd(_alcool, 3);
            Assert.AreEqual(CraftResult.Ok, Craft(Recipe(_suja, 1, null, (_pano, 2))));
            Assert.AreEqual(0, _overflow);
            Assert.AreEqual(1, _inv.CountOf(_suja));
        }

        [Test]
        public void AcimaDoPesoMaximoVaiParaOChao()
        {
            _inv.TryAdd(_pano, 4);
            Assert.AreEqual(CraftResult.Ok, Craft(Recipe(_pedra, 1, null, (_pano, 2)), 3f));
            Assert.AreEqual(1, _overflow);
            Assert.AreEqual(2, _inv.CountOf(_pano));
            Assert.AreEqual(0, _inv.CountOf(_pedra));
        }

        [Test]
        public void RoupaVestidaNaoEGasta()
        {
            RecipeDefinition rasgar = Recipe(_pano, 2, null, (_gorro, 1));
            _inv.TryAdd(_gorro, 1); // vai direto para a cabeça
            Assert.IsNotNull(_inv.GetClothing(ClothingSlot.Cabeca));
            Assert.AreEqual(CraftResult.FaltaMaterial, Craft(rasgar));
            _inv.TryAdd(_gorro, 1);
            Assert.AreEqual(CraftResult.Ok, Craft(rasgar));
            Assert.IsNotNull(_inv.GetClothing(ClothingSlot.Cabeca), "a vestida fica");
        }

        [Test]
        public void GastaDasPilhasMenoresPrimeiro()
        {
            _inv.TryAdd(_pano, 12); // 10 + 2
            Assert.IsTrue(_inv.TryTakeStored(_pano, 3));
            Assert.AreEqual(9, _inv.CountOf(_pano));
            Assert.AreEqual(1, _inv.Pockets.Entries.Count);
        }

        [Test]
        public void LimparGastaUmEValeParaAPilha()
        {
            RecipeDefinition limpar = Recipe(_limpa, 1, null);
            limpar.washes = _suja;
            _inv.TryAdd(_suja, 4);
            Assert.AreEqual(CraftResult.FaltaMaterial, Craft(limpar));
            _inv.TryAdd(_alcool, 2);
            Assert.AreEqual(1, CraftingLogic.MaxCrafts(_inv, limpar, _db));
            Assert.AreEqual(CraftResult.Ok, Craft(limpar));
            Assert.AreEqual(4, _inv.CountOf(_limpa));
            Assert.AreEqual(0, _inv.CountOf(_suja));
            Assert.AreEqual(1, _inv.CountOf(_alcool));
        }

        [Test]
        public void MaximoSeguidoVemDoMaterialMaisEscasso()
        {
            RecipeDefinition r = Recipe(_suja, 1, _faca, (_pano, 2), (_alcool, 1));
            _inv.TryAdd(_pano, 9);
            _inv.TryAdd(_alcool, 3);
            Assert.AreEqual(0, CraftingLogic.MaxCrafts(_inv, r, _db), "sem a ferramenta");
            _inv.TryAdd(_faca, 1);
            Assert.AreEqual(3, CraftingLogic.MaxCrafts(_inv, r, _db));
        }

        [Test]
        public void FiltroVemDoQueAReceitaProduz()
        {
            _suja.bandage = BandageKind.Suja;
            Assert.AreEqual(RecipeGroup.Saude, CraftingLogic.GroupOf(Recipe(_suja, 1, null, (_pano, 2))));
            Assert.AreEqual(RecipeGroup.Armas, CraftingLogic.GroupOf(Recipe(_faca, 1, null, (_pano, 1))));
            Assert.AreEqual(RecipeGroup.Roupas, CraftingLogic.GroupOf(Recipe(_mochila, 1, null, (_pano, 6))));
            Assert.AreEqual(RecipeGroup.Roupas, CraftingLogic.GroupOf(Recipe(_gorro, 1, null, (_pano, 3))));
            Assert.AreEqual(RecipeGroup.Materiais, CraftingLogic.GroupOf(Recipe(_pano, 1, null, (_gorro, 1))));
        }

        [Test]
        public void DestacaMaterialFerramentaEItemDeLimpeza()
        {
            RecipeDefinition hat = Recipe(_gorro, 1, _faca, (_pano, 3));
            Assert.IsTrue(CraftingLogic.Uses(hat, _pano) && CraftingLogic.Uses(hat, _faca));
            Assert.IsFalse(CraftingLogic.Uses(hat, _gorro) || CraftingLogic.Uses(hat, _alcool) || CraftingLogic.Uses(null, _pano));

            RecipeDefinition wash = Recipe(_limpa, 1, null);
            wash.washes = _suja;
            Assert.IsTrue(CraftingLogic.Uses(wash, _suja) && CraftingLogic.Uses(wash, _alcool));
            Assert.IsFalse(CraftingLogic.Uses(wash, _limpa));
        }

        [Test]
        public void ReceitasDoProjetoFazemSentido()
        {
            RecipeBook book = AssetDatabase.LoadAssetAtPath<RecipeBook>("Assets/_Project/Data/RecipeBook.asset");
            Assert.IsNotNull(book);
            Assert.GreaterOrEqual(book.Recipes.Count, 11);
            Assert.AreEqual(book.Recipes.Count, book.Recipes.Select(r => r.id).Distinct().Count(), "id repetido");

            // Tudo que sai no loot, mais o que dá para fabricar a partir disso.
            HashSet<ItemDefinition> reachable = new HashSet<ItemDefinition>();
            foreach (string guid in AssetDatabase.FindAssets("t:LootTable"))
            {
                foreach (LootTable.Entry e in AssetDatabase.LoadAssetAtPath<LootTable>(AssetDatabase.GUIDToAssetPath(guid)).entries)
                    reachable.Add(e.item);
            }
            bool Possible(RecipeDefinition r) => (r.washes != null ? reachable.Contains(r.washes) && reachable.Any(i => i.washesItems)
                : r.ingredients.Count > 0 && r.ingredients.All(i => reachable.Contains(i.item))) && r.tools.All(reachable.Contains);
            for (int pass = 0; pass < book.Recipes.Count; pass++)
            {
                foreach (RecipeDefinition r in book.Recipes.Where(Possible))
                    reachable.Add(r.output);
            }
            foreach (RecipeDefinition r in book.Recipes)
            {
                Assert.IsTrue(Possible(r), "impossível de fazer: " + r.id);
                Assert.IsFalse(r.ingredients.Any(i => i.item == r.output || r.tools.Contains(i.item)), "gasta o próprio resultado ou a ferramenta: " + r.id);
            }

            // Desfazer o que se fabrica não pode dar lucro (gorro -> tecido -> gorro...).
            foreach (RecipeDefinition make in book.Recipes)
            {
                foreach (RecipeDefinition undo in book.Recipes.Where(u => u.ingredients.Count == 1 && u.ingredients[0].item == make.output && make.ingredients.Any(i => i.item == u.output)))
                {
                    int cost = make.ingredients.Where(i => i.item == undo.output).Sum(i => i.count) * undo.ingredients[0].count;
                    Assert.Less(undo.outputCount * make.outputCount, cost, $"{make.id} e {undo.id} criam material do nada");
                }
            }
        }
    }
}
