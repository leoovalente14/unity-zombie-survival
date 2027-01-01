using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos do sangramento (Sistema 12): golpes, estancar sozinho e limpar bandagens.</summary>
    public sealed class BleedingTests
    {
        private BleedingSettings _s;
        private ItemDefinition _clean;
        private ItemDefinition _dirty;
        private ItemDefinition _alcohol;
        private ItemDefinition _water;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<BleedingSettings>();
            _s.severeAt = 50f;
            _s.lightDamagePerSecond = 0.25f;
            _s.severeDamagePerSecond = 0.8f;
            _s.clotPerMinute = 15f;

            _clean = Def("bandagem", 1, 1, 5);
            _clean.bandage = BandageKind.Limpa;
            _dirty = Def("bandagem_suja", 1, 1, 5);
            _dirty.bandage = BandageKind.Suja;
            _dirty.washedItem = _clean;
            _alcohol = Def("alcool", 1, 2, 1);
            _alcohol.washesItems = true;
            _water = Def("garrafa_agua", 1, 2, 1);
            _water.water = 40f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in new Object[] { _s, _clean, _dirty, _alcohol, _water })
                Object.DestroyImmediate(o);
        }

        private static ItemDefinition Def(string id, int w, int h, int stack)
        {
            ItemDefinition d = ScriptableObject.CreateInstance<ItemDefinition>();
            d.id = id;
            d.displayName = id;
            d.width = w;
            d.height = h;
            d.maxStack = stack;
            return d;
        }

        private static int UidOf(InventoryModel inv, ItemDefinition def) => inv.AllItems().Find(i => i.Definition == def).Uid;

        // ------------------------------------------------------------------ Sangramento

        [Test]
        public void GolpeFereSoQuandoOSorteioCai()
        {
            float b = 0f;
            Assert.IsFalse(BleedingLogic.Hit(ref b, 0.35f, 30f, 0.5f));
            Assert.AreEqual(0f, b);
            Assert.IsTrue(BleedingLogic.Hit(ref b, 0.35f, 30f, 0.1f));
            Assert.AreEqual(BleedingStage.Leve, BleedingLogic.Stage(b, _s));
            BleedingLogic.Hit(ref b, 1f, 30f, 0.1f);
            Assert.AreEqual(BleedingStage.Grave, BleedingLogic.Stage(b, _s), "golpes somam");
            BleedingLogic.Hit(ref b, 1f, 90f, 0.1f);
            Assert.AreEqual(100f, b, 0.001f);
        }

        [Test]
        public void LeveEstancaSozinhoGraveNao()
        {
            float leve = 30f;
            Assert.AreEqual(2.5f, BleedingLogic.Tick(ref leve, _s, 10f), 0.001f);
            BleedingLogic.Tick(ref leve, _s, 120f);
            Assert.AreEqual(0f, leve, "leve passa sozinho");
            Assert.AreEqual(0f, BleedingLogic.Tick(ref leve, _s, 10f), "sem sangramento, sem dano");

            float grave = 60f;
            Assert.AreEqual(8f, BleedingLogic.Tick(ref grave, _s, 10f), 0.001f);
            BleedingLogic.Tick(ref grave, _s, 600f);
            Assert.AreEqual(60f, grave, 0.001f, "grave não passa sozinho");
        }

        // ------------------------------------------------------------------ Limpar

        [Test]
        public void LimparUsaAPilhaInteiraEGastaUmAlcool()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_dirty, 3);
            inv.TryAdd(_alcohol, 2);
            Assert.AreEqual(InventoryResult.Ok, inv.TryWash(UidOf(inv, _dirty)));
            Assert.AreEqual(0, inv.CountOf(_dirty));
            Assert.AreEqual(3, inv.CountOf(_clean));
            Assert.AreEqual(1, inv.CountOf(_alcohol));
        }

        [Test]
        public void AguaNaoLimpaBandagem()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_dirty, 1);
            inv.TryAdd(_water, 1);
            Assert.AreEqual(InventoryResult.SemLimpeza, inv.TryWash(UidOf(inv, _dirty)));
            Assert.AreEqual(1, inv.CountOf(_dirty));
            Assert.AreEqual(1, inv.CountOf(_water), "água não serve nem é gasta");
        }

        [Test]
        public void ArrastarASujaAteOAlcoolLimpa()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_dirty, 2);
            inv.TryAdd(_alcohol, 1);
            Assert.AreEqual(InventoryResult.Ok, inv.TryMerge(UidOf(inv, _dirty), UidOf(inv, _alcohol)));
            Assert.AreEqual(2, inv.CountOf(_clean));
            Assert.AreEqual(0, inv.CountOf(_alcohol));
        }

        // ------------------------------------------------------------------ Save

        [Test]
        public void SaveGuardaOSangramentoESaveAntigoVemSem()
        {
            Assert.AreEqual(12f, SaveSystem.FromJson(SaveSystem.ToJson(new PlayerSaveData { bleeding = 12f })).bleeding, 0.001f);
            Assert.AreEqual(0f, SaveSystem.FromJson("{\"version\":1,\"health\":80}").bleeding);
        }
    }
}
