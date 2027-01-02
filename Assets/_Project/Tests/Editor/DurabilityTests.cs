using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Crafting;
using ZombieSurvival.Firearms;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes da durabilidade (Sistema 16): gasta no uso, piora, quebra, conserta e não se renova ao trocar de lugar.</summary>
    public sealed class DurabilityTests
    {
        private readonly List<Object> _created = new List<Object>();
        private ItemDefinition _taco, _rifle, _bala, _kit, _pedra;
        private ItemDatabase _db;
        private InventoryModel _inv;

        [SetUp]
        public void SetUp()
        {
            _taco = Def("taco", 1, 3);
            _taco.meleeDamage = 25f;
            _taco.durability = 100;
            _bala = Def("bala", 1, 1, 30);
            _rifle = Def("rifle", 4, 2);
            _rifle.category = ItemCategory.Arma;
            _rifle.ammo = _bala;
            _rifle.firearm = new FirearmStats { magazineSize = 30 };
            _rifle.durability = 600;
            _kit = Def("kit", 2, 1);
            _kit.repairsWeapon = 0.5f;
            _pedra = Def("pedra", 1, 1, 10);
            _db = New<ItemDatabase>();
            _db.SetItems(new[] { _taco, _rifle, _bala, _kit, _pedra });
            _inv = new InventoryModel(8, 6);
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

        private ItemDefinition Def(string id, int w, int h, int stack = 1)
        {
            ItemDefinition d = New<ItemDefinition>();
            d.id = id;
            d.displayName = id;
            d.width = w;
            d.height = h;
            d.maxStack = stack;
            return d;
        }

        private ItemInstance Add(ItemDefinition def, float wear = 0f, int count = 1)
        {
            Assert.AreEqual(count, _inv.TryAdd(def, count, wear: wear));
            return _inv.AllItems().Find(i => i.Definition == def);
        }

        [Test]
        public void UsarGastaAteQuebrar()
        {
            ItemInstance taco = Add(_taco);
            Assert.AreEqual(1f, DurabilityLogic.Condition(taco));
            DurabilityLogic.Use(taco);
            Assert.AreEqual(0.99f, DurabilityLogic.Condition(taco), 0.0001f);
            for (int i = 0; i < 98; i++)
                DurabilityLogic.Use(taco);
            Assert.IsFalse(DurabilityLogic.IsBroken(taco), "99 golpes ainda não quebram");
            DurabilityLogic.Use(taco);
            Assert.IsTrue(DurabilityLogic.IsBroken(taco), "no 100º quebra");
            DurabilityLogic.Use(taco);
            Assert.AreEqual(1f, taco.Wear, "não passa de quebrada");
        }

        [Test]
        public void ItemSemDurabilidadeNuncaGasta()
        {
            ItemInstance pedra = Add(_pedra);
            DurabilityLogic.Use(pedra, 1000f);
            Assert.AreEqual(1f, DurabilityLogic.Condition(pedra));
            Assert.IsFalse(DurabilityLogic.IsBroken(pedra));
            Assert.AreEqual(0f, DurabilityLogic.LootWear(_pedra, 1f));
        }

        [Test]
        public void SoPioraAbaixoDaMetade()
        {
            foreach (float good in new[] { 1f, 0.75f, 0.5f })
            {
                Assert.AreEqual(1f, DurabilityLogic.DamageMultiplier(good));
                Assert.AreEqual(1f, DurabilityLogic.SpreadMultiplier(good));
                Assert.AreEqual(0f, DurabilityLogic.JamChance(good));
            }
            Assert.Less(DurabilityLogic.DamageMultiplier(0.2f), 1f);
            Assert.Less(DurabilityLogic.DamageMultiplier(0.1f), DurabilityLogic.DamageMultiplier(0.3f));
            Assert.Greater(DurabilityLogic.SpreadMultiplier(0.1f), DurabilityLogic.SpreadMultiplier(0.3f));
            Assert.Greater(DurabilityLogic.JamChance(0.1f), DurabilityLogic.JamChance(0.3f));
            Assert.LessOrEqual(DurabilityLogic.JamChance(0f), 0.1f, "mesmo péssima, atira a maioria das vezes");
        }

        [Test]
        public void KitConsertaAArmaDaMaoEGasta()
        {
            ItemInstance taco = Add(_taco, 0.8f);
            ItemInstance rifle = Add(_rifle, 0.9f);
            Assert.AreEqual(InventoryResult.Ok, _inv.ToggleHold(taco.Uid));
            ItemInstance kit = Add(_kit);
            Assert.AreEqual(InventoryResult.Ok, _inv.TryRepair(kit.Uid));
            Assert.AreEqual(0.3f, taco.Wear, 0.0001f, "a da mão primeiro, mesmo com outra mais gasta");
            Assert.AreEqual(0.9f, rifle.Wear);
            Assert.AreEqual(0, _inv.CountOf(_kit));
        }

        [Test]
        public void KitSemArmaNaMaoConsertaAMaisGasta()
        {
            ItemInstance taco = Add(_taco, 0.2f);
            ItemInstance rifle = Add(_rifle, 1f);
            Assert.AreEqual(InventoryResult.Ok, _inv.TryRepair(Add(_kit).Uid));
            Assert.AreEqual(0.5f, rifle.Wear, 0.0001f, "quebrada também conserta");
            Assert.AreEqual(0.2f, taco.Wear);
        }

        [Test]
        public void KitNaoEGastoSemNadaParaConsertar()
        {
            ItemInstance kit = Add(_kit);
            Assert.AreEqual(InventoryResult.NadaParaConsertar, _inv.TryRepair(kit.Uid));
            ItemInstance taco = Add(_taco);
            Assert.AreEqual(InventoryResult.NadaParaConsertar, _inv.TryMerge(kit.Uid, taco.Uid));
            Assert.AreEqual(1, _inv.CountOf(_kit));
        }

        [Test]
        public void ArrastarOKitConsertaAquelaArma()
        {
            Add(_rifle, 0.9f);
            ItemInstance taco = Add(_taco, 0.3f);
            Assert.AreEqual(InventoryResult.Ok, _inv.TryMerge(Add(_kit).Uid, taco.Uid));
            Assert.AreEqual(0f, taco.Wear, "não passa de nova");
        }

        [Test]
        public void DestravarNaoGastaBala()
        {
            ItemInstance rifle = Add(_rifle);
            Add(_bala, count: 30);
            _inv.ToggleHold(rifle.Uid);
            rifle.Jammed = true;
            Assert.AreEqual(0, _inv.ReloadHeld());
            Assert.IsFalse(rifle.Jammed);
            Assert.AreEqual(30, _inv.CountOf(_bala));
            Assert.AreEqual(30, _inv.ReloadHeld(), "agora recarrega");
        }

        [Test]
        public void EstadoVaiNaFotoENoSave()
        {
            ItemInstance rifle = Add(_rifle, 0.7f);
            rifle.Jammed = true;
            InventorySnapshot snap = JsonUtility.FromJson<InventorySnapshot>(JsonUtility.ToJson(_inv.ToSnapshot()));
            InventoryModel copy = new InventoryModel(8, 6);
            copy.Load(snap, _db);
            ItemInstance loaded = copy.Find(rifle.Uid);
            Assert.AreEqual(0.7f, loaded.Wear, 0.0001f);
            Assert.IsTrue(loaded.Jammed);
        }

        [Test]
        public void GuardarNoArmarioNaoRenova()
        {
            LootContainerModel box = new LootContainerModel(5, 5);
            ItemInstance stored = box.AddAt(_taco, 1, 0, 0, false, 0.6f);
            Assert.AreEqual(0.6f, stored.Wear);
            Assert.AreEqual(1, box.AddAuto(_taco, 1, hidden: true, 0.4f));
            LootSnapshot snap = box.ToSnapshot(LootSourceKind.Container, "x");
            Assert.AreEqual(1, System.Array.FindAll(snap.Items, i => i.Wear == 0.6f).Length);
            Assert.AreEqual(0f, System.Array.Find(snap.Items, i => i.Hidden).Wear, "escondido não entrega o estado");

            _inv.TryAddAt(stored.Definition, 1, ContainerId.Pockets, 0, 0, false, 0f, out InventoryResult r, stored.Wear);
            Assert.AreEqual(InventoryResult.Ok, r);
            Assert.AreEqual(0.6f, _inv.AllItems()[0].Wear);
            Assert.AreEqual(InventoryResult.Ok, _inv.TryAddToHand(_taco, 0f, 0.25f));
            Assert.AreEqual(0.25f, _inv.HeldItem.Wear);
        }

        [Test]
        public void ArmaAchadaVemUsadaMasFunciona()
        {
            Assert.Greater(DurabilityLogic.LootWear(_taco, 0f), 0f);
            Assert.Less(DurabilityLogic.LootWear(_taco, 1f), 1f);
        }

        [Test]
        public void ArmasDoProjetoGastamETemConserto()
        {
            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/ItemDatabase.asset");
            foreach (ItemDefinition d in db.Items)
            {
                if (d.IsMeleeWeapon || d.IsFirearm)
                    Assert.Greater(d.durability, 20, d.id);
            }
            ItemDefinition kit = db.Get("kit_arma");
            Assert.IsTrue(kit.IsRepairKit);
            RecipeBook book = AssetDatabase.LoadAssetAtPath<RecipeBook>("Assets/_Project/Data/RecipeBook.asset");
            Assert.AreEqual(kit, book.Get("kit_arma").output);
        }
    }
}
