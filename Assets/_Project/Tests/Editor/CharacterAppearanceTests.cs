using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.Tests
{
    public sealed class CharacterAppearanceTests
    {
        [Test]
        public void PackAndUnpack_RoundTrip()
        {
            foreach (int i in new[] { 0, 1, 2, 7, 300, CharacterAppearance.MaxCharacters - 1 })
            {
                CharacterAppearance a = new CharacterAppearance(i);
                Assert.IsTrue(CharacterAppearance.TryUnpack(a.Pack(), out CharacterAppearance b));
                Assert.AreEqual(a, b, a.ToString());
                Assert.AreEqual(i, b.character);
            }
        }

        [Test]
        public void Unpack_InitialValue_IsNotAnAppearance()
        {
            Assert.IsFalse(CharacterAppearance.TryUnpack(-1, out _));
            Assert.IsFalse(CharacterAppearance.TryUnpack(0, out _));
        }

        [Test]
        public void Sanitized_ClampsToCatalogSize()
        {
            Assert.AreEqual(0, new CharacterAppearance(-5).Sanitized().character);
            Assert.AreEqual(2, new CharacterAppearance(9).Sanitized(3).character);
            Assert.AreEqual(1, new CharacterAppearance(1).Sanitized(3).character);
            Assert.AreEqual(0, new CharacterAppearance(4).Sanitized(0).character);
        }

        [Test]
        public void Cycle_WrapsAroundBothWays()
        {
            Assert.AreEqual(0, CharacterAppearance.Cycle(5, 6, 1));
            Assert.AreEqual(5, CharacterAppearance.Cycle(0, 6, -1));
            Assert.AreEqual(3, CharacterAppearance.Cycle(2, 6, 1));
        }

        [Test]
        public void Json_RoundTrip()
        {
            CharacterAppearance a = new CharacterAppearance(3);
            Assert.IsTrue(AppearanceStore.TryFromJson(AppearanceStore.ToJson(a), out CharacterAppearance b));
            Assert.AreEqual(a, b);
            Assert.IsFalse(AppearanceStore.TryFromJson("", out _));
        }

        [Test]
        public void Json_OldSaveWithHairAndBeard_FallsBackToFirstCharacter()
        {
            const string old = "{\"version\":1,\"appearance\":{\"body\":1,\"hair\":4,\"beard\":0,\"skinColor\":3,\"hairColor\":5}}";
            Assert.IsTrue(AppearanceStore.TryFromJson(old, out CharacterAppearance a));
            Assert.AreEqual(0, a.character);
        }

        [Test]
        public void FindBone_FindsMixamoHead()
        {
            GameObject root = new GameObject("Corpo");
            try
            {
                Transform hips = new GameObject("mixamorig:Hips").transform;
                hips.SetParent(root.transform);
                Transform head = new GameObject("mixamorig:Head").transform;
                head.SetParent(hips);
                Assert.AreEqual(head, CharacterVisual.FindBone(root.transform, new[] { "mixamorig:Head", "Head" }));
                head.name = "mixamorig1:Head"; // outro prefixo do Mixamo
                Assert.AreEqual(head, CharacterVisual.FindBone(root.transform, new[] { "mixamorig:Head", "Head" }));
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Visual_WithoutCatalog_BuildsPlaceholderOnce()
        {
            GameObject go = new GameObject("Preview");
            try
            {
                CharacterVisual v = go.AddComponent<CharacterVisual>();
                int rebuilt = 0;
                v.Rebuilt += () => rebuilt++;
                v.Apply(new CharacterAppearance(5));
                Assert.IsTrue(v.HasModel);
                Assert.IsNotNull(v.Head);
                Assert.AreEqual(0, v.Current.character); // sem catálogo só existe o provisório
                v.Apply(new CharacterAppearance(0));
                Assert.AreEqual(1, rebuilt);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Catalog_GetAndNames()
        {
            AppearanceCatalog c = ScriptableObject.CreateInstance<AppearanceCatalog>();
            try
            {
                c.characters.Add(new AppearanceCatalog.Character { name = "Ana" });
                c.characters.Add(new AppearanceCatalog.Character { name = "Beto", free = false });
                Assert.AreEqual(2, c.Count);
                Assert.AreEqual("Beto", c.NameOf(1));
                Assert.IsNull(c.Get(2));
                Assert.AreEqual(c.characters[0], c.Find("ana"));
                Assert.IsFalse(c.Get(1).free);
            }
            finally
            {
                Object.DestroyImmediate(c);
            }
        }
    }
}
