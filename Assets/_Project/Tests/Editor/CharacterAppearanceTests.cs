using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Character;

namespace ZombieSurvival.Tests
{
    public sealed class CharacterAppearanceTests
    {
        [Test]
        public void PackAndUnpack_AllCombinations_RoundTrip()
        {
            for (int body = 0; body < 2; body++)
            for (int hair = 0; hair <= CharacterAppearance.StyleCount; hair++)
            for (int beard = 0; beard <= CharacterAppearance.StyleCount; beard++)
            for (int skin = 0; skin < AppearancePalette.SkinColors.Length; skin++)
            for (int hc = 0; hc < AppearancePalette.HairColors.Length; hc++)
            {
                CharacterAppearance a = new CharacterAppearance
                {
                    body = (BodyType)body, hair = hair, beard = beard, skinColor = skin, hairColor = hc,
                }.Sanitized();
                Assert.IsTrue(CharacterAppearance.TryUnpack(a.Pack(), out CharacterAppearance b));
                Assert.AreEqual(a, b, a.ToString());
            }
        }

        [Test]
        public void Unpack_InitialValue_IsNotAnAppearance()
        {
            Assert.IsFalse(CharacterAppearance.TryUnpack(-1, out _));
            Assert.IsFalse(CharacterAppearance.TryUnpack(0, out _));
        }

        [Test]
        public void Female_NeverHasBeard()
        {
            CharacterAppearance a = new CharacterAppearance { body = BodyType.Feminino, beard = 3 }.Sanitized();
            Assert.AreEqual(0, a.beard);
            Assert.IsFalse(a.AllowsBeard);
        }

        [Test]
        public void Sanitized_ClampsOutOfRangeValues()
        {
            CharacterAppearance a = new CharacterAppearance
            {
                body = (BodyType)7, hair = 99, beard = -4, skinColor = 50, hairColor = -1,
            }.Sanitized();
            Assert.AreEqual(BodyType.Masculino, a.body);
            Assert.AreEqual(CharacterAppearance.StyleCount, a.hair);
            Assert.AreEqual(0, a.beard);
            Assert.AreEqual(AppearancePalette.SkinColors.Length - 1, a.skinColor);
            Assert.AreEqual(0, a.hairColor);
        }

        [Test]
        public void Cycle_WrapsAroundBothWays()
        {
            Assert.AreEqual(0, CharacterAppearance.Cycle(5, 6, 1));
            Assert.AreEqual(5, CharacterAppearance.Cycle(0, 6, -1));
            Assert.AreEqual(3, CharacterAppearance.Cycle(2, 6, 1));
        }

        [Test]
        public void Random_AlwaysValid()
        {
            System.Random rng = new System.Random(42);
            for (int i = 0; i < 500; i++)
            {
                CharacterAppearance a = CharacterAppearance.Random(rng);
                Assert.AreEqual(a, a.Sanitized());
            }
        }

        [Test]
        public void Json_RoundTrip()
        {
            CharacterAppearance a = new CharacterAppearance { body = BodyType.Feminino, hair = 4, skinColor = 3, hairColor = 5 };
            Assert.IsTrue(AppearanceStore.TryFromJson(AppearanceStore.ToJson(a), out CharacterAppearance b));
            Assert.AreEqual(a.Sanitized(), b);
            Assert.IsFalse(AppearanceStore.TryFromJson("", out _));
        }

        [Test]
        public void SkinMaterial_MatchesByName()
        {
            string[] names = { "Pele", "Skin" };
            Assert.IsTrue(CharacterVisual.IsSkinMaterial("M_Pele", names));
            Assert.IsTrue(CharacterVisual.IsSkinMaterial("Body_skin_mat", names));
            Assert.IsFalse(CharacterVisual.IsSkinMaterial("Camiseta", names));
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
        public void Visual_BuildsPlaceholderWithHairAndBeard()
        {
            GameObject go = new GameObject("Preview");
            try
            {
                CharacterVisual v = go.AddComponent<CharacterVisual>();
                v.Apply(new CharacterAppearance { body = BodyType.Masculino, hair = 2, beard = 5, skinColor = 1, hairColor = 4 });
                Assert.IsTrue(v.HasModel);
                Assert.IsNotNull(v.Head);
                Assert.IsNotNull(v.Head.Find("Cabelo_Provisorio_2"));
                Assert.IsNotNull(v.Head.Find("Barba_Provisoria_5"));

                v.Apply(new CharacterAppearance { body = BodyType.Feminino, hair = 0, beard = 5 });
                Assert.IsNull(v.Head.Find("Cabelo_Provisorio_2"));
                Assert.AreEqual(0, v.Current.beard);
                Assert.AreEqual(0, v.Head.GetComponentsInChildren<Transform>()
                    .Count(t => t.name.StartsWith("Barba")));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
