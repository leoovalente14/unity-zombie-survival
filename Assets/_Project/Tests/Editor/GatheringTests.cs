using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Crafting;
using ZombieSurvival.Gathering;
using ZombieSurvival.Items;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes da coleta (Sistema 17): ferramenta certa, quanto sai por golpe e os dados do projeto.</summary>
    public sealed class GatheringTests
    {
        private static ItemDatabase Db => AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/ItemDatabase.asset");

        [Test]
        public void SoAFerramentaCertaTiraMaterial()
        {
            ItemDefinition axe = ScriptableObject.CreateInstance<ItemDefinition>();
            axe.harvestWood = 2;
            axe.durability = 10;
            ItemInstance held = new ItemInstance(1, axe, 1);
            Assert.AreEqual(2, HarvestLogic.Power(held, ResourceKind.Madeira));
            Assert.AreEqual(0, HarvestLogic.Power(held, ResourceKind.Pedra));
            Assert.AreEqual(0, HarvestLogic.Power(held, ResourceKind.Metal));
            Assert.AreEqual(0, HarvestLogic.Power(null, ResourceKind.Madeira), "na mão limpa não sai nada");
            held.Wear = 1f;
            Assert.AreEqual(0, HarvestLogic.Power(held, ResourceKind.Madeira), "quebrada não serve");
            Object.DestroyImmediate(axe);
        }

        [Test]
        public void NaoSaiMaisDoQueResta()
        {
            Assert.AreEqual(2, HarvestLogic.Yield(2, 10));
            Assert.AreEqual(1, HarvestLogic.Yield(2, 1));
            Assert.AreEqual(0, HarvestLogic.Yield(2, 0));
            Assert.AreEqual(0, HarvestLogic.Yield(0, 10));
        }

        [Test]
        public void FerramentaDePedraSoUsaOQueSePegaDoChao()
        {
            RecipeBook book = AssetDatabase.LoadAssetAtPath<RecipeBook>("Assets/_Project/Data/RecipeBook.asset");
            string[] loose = { "madeira", "pedra", "tecido" };
            foreach (string id in new[] { "machado_pedra", "picareta_pedra" })
            {
                RecipeDefinition recipe = book.Get(id);
                Assert.IsNotNull(recipe, id);
                Assert.IsEmpty(recipe.tools, "não pode pedir ferramenta: é a primeira que se faz");
                Assert.IsTrue(recipe.ingredients.All(i => loose.Contains(i.item.id)), id);
            }
        }

        [Test]
        public void CadaMaterialTemFerramentaBoaEImprovisada()
        {
            Assert.Greater(Db.Get("machado").harvestWood, Db.Get("machado_pedra").harvestWood);
            Assert.Greater(Db.Get("machado_pedra").harvestWood, 0);
            Assert.Greater(Db.Get("picareta").harvestStone, Db.Get("picareta_pedra").harvestStone);
            Assert.Greater(Db.Get("picareta_pedra").harvestStone, 0);
            Assert.Greater(Db.Get("picareta_pedra").harvestMetal, 0);
        }

        [Test]
        public void PrefabsCompletos()
        {
            foreach (string name in new[] { "Arvore_Pinheiro", "Arvore_Carvalho", "Rocha", "Carcaca_Carro" })
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{name}.prefab");
                Assert.IsNotNull(prefab, name);
                ResourceNode node = prefab.GetComponent<ResourceNode>();
                Assert.IsNotNull(node.Item, name);
                Assert.IsNotNull(prefab.transform.Find("Cheio").GetComponentInChildren<MeshFilter>(), name + " sem modelo");
                Assert.IsNotNull(prefab.transform.Find("Cheio").GetComponentInChildren<Collider>(), name + " sem colisor");
                Assert.IsNotNull(prefab.transform.Find("Vazio").GetComponentInChildren<MeshFilter>(true), name + " sem o que sobra");
                Assert.IsFalse(prefab.transform.Find("Vazio").gameObject.activeSelf, name);
            }
        }
    }
}
