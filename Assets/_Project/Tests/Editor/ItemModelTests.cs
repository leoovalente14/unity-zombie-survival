using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;

namespace ZombieSurvival.Tests
{
    /// <summary>Confere os modelos 3D já importados: todo item tem modelo no tamanho certo e os móveis abrem para o lado certo.</summary>
    public sealed class ItemModelTests
    {
        private const string Root = "Assets/_Project/";

        private static ItemModelCatalog Catalog => AssetDatabase.LoadAssetAtPath<ItemModelCatalog>(Root + "Data/ItemModelCatalog.asset");

        [Test]
        public void TodoItemTemModeloNoTamanhoCerto()
        {
            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>(Root + "Data/ItemDatabase.asset");
            Assert.IsNotNull(Catalog);
            Assert.IsNotNull(Catalog.Material.GetTexture("_BaseMap"), "material sem a paleta");
            Assert.Greater(db.Items.Count, 0);
            foreach (ItemDefinition item in db.Items)
            {
                Assert.IsTrue(Catalog.TryGet(item.id, out ItemModelCatalog.Entry e), "sem modelo: " + item.id);
                float largest = Mathf.Max(e.size.x, e.size.y, e.size.z);
                float limit = item.id == "lanca" ? 1.5f : 1.1f; // a lança é comprida de propósito
                Assert.That(largest, Is.InRange(0.08f, limit), "tamanho em metros de " + item.id);
            }
            Assert.IsTrue(Catalog.TryGetBag(out _), "sem modelo da sacola");
        }

        [TestCase("taco")]
        [TestCase("rifle")]
        [TestCase("jaqueta")]
        [TestCase("calca_jeans")]
        public void ItensCompridosFicamDeitados(string id)
        {
            Assert.IsTrue(Catalog.TryGet(id, out ItemModelCatalog.Entry e));
            Assert.Less(e.size.y, 0.25f);
            Assert.Greater(Mathf.Max(e.size.x, e.size.z), 0.6f);
        }

        [TestCase("Armario", 2, 2.0f)]
        [TestCase("Armario_Remedios", 4, 2.16f)]
        [TestCase("Caixa_Militar", 1, 0.68f)]
        public void MovelTemPortasQueAbremParaForaOuParaCima(string prefabName, int doorCount, float height)
        {
            GameObject go = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/" + prefabName + ".prefab"));
            try
            {
                ContainerDoors doors = go.GetComponent<ContainerDoors>();
                Assert.IsNotNull(doors);
                Assert.AreEqual(doorCount, doors.Doors.Count);

                Bounds all = new Bounds(go.transform.position, Vector3.zero);
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                    all.Encapsulate(r.bounds);
                Assert.AreEqual(height, all.max.y, 0.05f, "altura em metros");

                foreach (ContainerDoors.Door d in doors.Doors)
                {
                    Vector3 local = d.pivot.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                    doors.Apply(0f);
                    Vector3 closed = d.pivot.TransformPoint(local);
                    doors.Apply(1f);
                    Vector3 open = d.pivot.TransformPoint(local);
                    if (d.pivot.name.StartsWith("Tampa"))
                        Assert.Greater(open.y, closed.y + 0.2f, "a tampa sobe");
                    else
                        Assert.Greater(open.z, closed.z + 0.15f, "a porta abre para a frente");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
