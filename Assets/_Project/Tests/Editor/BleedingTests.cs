using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos do sangramento (Sistema 12): ferimento, bandagem limpa/suja, lavagem e kit médico.</summary>
    public sealed class BleedingTests
    {
        private BleedingSettings _s;
        private ItemDefinition _clean;
        private ItemDefinition _dirty;
        private ItemDefinition _water;
        private ItemDefinition _dirtyWater;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<BleedingSettings>();
            _s.severeAt = 50f;
            _s.lightDamagePerSecond = 0.25f;
            _s.severeDamagePerSecond = 0.8f;
            _s.clotPerMinute = 15f;
            _s.healSeconds = 300f;
            _s.cleanSeconds = 180f;
            _s.dirtyCheckSeconds = 30f;

            _clean = Def("bandagem", 1, 1, 5);
            _clean.bandage = BandageKind.Limpa;
            _dirty = Def("bandagem_suja", 1, 1, 5);
            _dirty.bandage = BandageKind.Suja;
            _dirty.washedItem = _clean;
            _water = Def("garrafa_agua", 1, 2, 1);
            _water.water = 40f;
            _water.washesItems = true;
            _dirtyWater = Def("agua_suja", 1, 2, 1);
            _dirtyWater.water = 35f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in new Object[] { _s, _clean, _dirty, _water, _dirtyWater })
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

        // ------------------------------------------------------------------ Ferimento

        [Test]
        public void GolpeFereSoQuandoOSorteioCai()
        {
            BleedingState st = default;
            Assert.IsFalse(BleedingLogic.Hit(ref st, 0.35f, 30f, 0.5f, out _));
            Assert.IsFalse(st.HasWound);
            Assert.IsTrue(BleedingLogic.Hit(ref st, 0.35f, 30f, 0.1f, out _));
            Assert.AreEqual(BleedingStage.Leve, BleedingLogic.Stage(st.Bleeding, _s));
            BleedingLogic.Hit(ref st, 1f, 30f, 0.1f, out _);
            Assert.AreEqual(BleedingStage.Grave, BleedingLogic.Stage(st.Bleeding, _s), "golpes somam");
            BleedingLogic.Hit(ref st, 1f, 90f, 0.1f, out _);
            Assert.AreEqual(100f, st.Bleeding, 0.001f);
        }

        [Test]
        public void LeveEstancaSozinhoGraveNao()
        {
            BleedingState leve = new BleedingState { Bleeding = 30f };
            Assert.AreEqual(2.5f, BleedingLogic.Tick(ref leve, _s, 10f).Damage, 0.001f);
            BleedingLogic.Tick(ref leve, _s, 120f);
            Assert.IsFalse(leve.HasWound, "leve passa sozinho");

            BleedingState grave = new BleedingState { Bleeding = 60f };
            Assert.AreEqual(8f, BleedingLogic.Tick(ref grave, _s, 10f).Damage, 0.001f);
            BleedingLogic.Tick(ref grave, _s, 600f);
            Assert.AreEqual(60f, grave.Bleeding, 0.001f, "grave não passa sozinho");
        }

        // ------------------------------------------------------------------ Bandagem

        [Test]
        public void BandagemEstancaNaHora()
        {
            BleedingState st = new BleedingState { Bleeding = 80f };
            Assert.IsTrue(BleedingLogic.ApplyBandage(ref st, _s, true, out bool old));
            Assert.IsFalse(old);
            Assert.AreEqual(BandageStatus.Limpa, BleedingLogic.Bandage(st));
            BleedingTickResult r = BleedingLogic.Tick(ref st, _s, 100f);
            Assert.AreEqual(0f, r.Damage);
            Assert.AreEqual(0, r.InfectionRolls, "limpa não infecciona");
        }

        [Test]
        public void BandagemSoServeComFerimentoOuParaTrocarASuja()
        {
            BleedingState st = default;
            Assert.IsFalse(BleedingLogic.CanBandage(st, true), "sem ferimento");
            st.Bleeding = 30f;
            BleedingLogic.ApplyBandage(ref st, _s, true, out _);
            Assert.IsFalse(BleedingLogic.CanBandage(st, true), "já tem uma limpa");
            BleedingLogic.Tick(ref st, _s, 180f);
            Assert.AreEqual(BandageStatus.Suja, BleedingLogic.Bandage(st));
            Assert.IsFalse(BleedingLogic.CanBandage(st, false), "suja por suja não adianta");
            Assert.IsTrue(BleedingLogic.CanBandage(st, true));
        }

        [Test]
        public void BandagemSujaNoFerimentoSorteiaInfeccao()
        {
            BleedingState st = new BleedingState { Bleeding = 30f };
            BleedingLogic.ApplyBandage(ref st, _s, true, out _);
            Assert.AreEqual(0, BleedingLogic.Tick(ref st, _s, 200f).InfectionRolls, "suja há 20 s");
            Assert.AreEqual(1, BleedingLogic.Tick(ref st, _s, 10f).InfectionRolls, "suja há 30 s");
            BleedingTickResult end = BleedingLogic.Tick(ref st, _s, 1000f);
            Assert.AreEqual(3, end.InfectionRolls, "só conta até o ferimento fechar");
            Assert.IsTrue(end.Healed);
            Assert.IsFalse(st.HasWound);
        }

        [Test]
        public void TrocarASujaPorLimpaEvitaInfeccaoENaoRecomecaACura()
        {
            BleedingState st = new BleedingState { Bleeding = 30f };
            BleedingLogic.ApplyBandage(ref st, _s, true, out _);
            BleedingLogic.Tick(ref st, _s, 180f);
            Assert.IsTrue(BleedingLogic.ApplyBandage(ref st, _s, true, out bool old));
            Assert.IsTrue(old, "a suja volta para o jogador");
            Assert.AreEqual(120f, st.HealLeft, 0.001f);
            BleedingTickResult r = BleedingLogic.Tick(ref st, _s, 120f);
            Assert.AreEqual(0, r.InfectionRolls);
            Assert.IsTrue(r.Healed);
        }

        [Test]
        public void ColocarSujaEstancaMasJaComecaSuja()
        {
            BleedingState st = new BleedingState { Bleeding = 30f };
            Assert.IsTrue(BleedingLogic.ApplyBandage(ref st, _s, false, out _));
            Assert.AreEqual(0f, st.Bleeding);
            Assert.AreEqual(BandageStatus.Suja, BleedingLogic.Bandage(st));
            Assert.AreEqual(1, BleedingLogic.Tick(ref st, _s, 30f).InfectionRolls);
        }

        [Test]
        public void GolpeNovoArrancaABandagem()
        {
            BleedingState st = new BleedingState { Bleeding = 30f };
            BleedingLogic.ApplyBandage(ref st, _s, true, out _);
            Assert.IsTrue(BleedingLogic.Hit(ref st, 1f, 30f, 0f, out bool lost));
            Assert.IsTrue(lost);
            Assert.IsFalse(st.Bandaged);
            Assert.AreEqual(30f, st.Bleeding, 0.001f);
        }

        [Test]
        public void KitMedicoFechaOFerimento()
        {
            BleedingState st = new BleedingState { Bleeding = 90f };
            Assert.IsFalse(BleedingLogic.CloseWound(ref st));
            Assert.IsFalse(st.HasWound);
        }

        // ------------------------------------------------------------------ Lavar

        [Test]
        public void LavarLimpaAPilhaInteiraEGastaUmaAgua()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_dirty, 3);
            inv.TryAdd(_water, 2);
            Assert.AreEqual(InventoryResult.Ok, inv.TryWash(UidOf(inv, _dirty)));
            Assert.AreEqual(0, inv.CountOf(_dirty));
            Assert.AreEqual(3, inv.CountOf(_clean));
            Assert.AreEqual(1, inv.CountOf(_water));
        }

        [Test]
        public void SemAguaLimpaNaoLava()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_dirty, 1);
            inv.TryAdd(_dirtyWater, 1);
            Assert.AreEqual(InventoryResult.SemAguaLimpa, inv.TryWash(UidOf(inv, _dirty)));
            Assert.AreEqual(1, inv.CountOf(_dirty));
            Assert.AreEqual(1, inv.CountOf(_dirtyWater), "água suja não serve nem é gasta");
        }

        [Test]
        public void ArrastarASujaAteAAguaLava()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_dirty, 2);
            inv.TryAdd(_water, 1);
            Assert.AreEqual(InventoryResult.Ok, inv.TryMerge(UidOf(inv, _dirty), UidOf(inv, _water)));
            Assert.AreEqual(2, inv.CountOf(_clean));
            Assert.AreEqual(0, inv.CountOf(_water));
        }

        // ------------------------------------------------------------------ Save

        [Test]
        public void SaveGuardaOFerimentoESaveAntigoVemSem()
        {
            PlayerSaveData back = SaveSystem.FromJson(SaveSystem.ToJson(new PlayerSaveData
                { bleeding = 12f, bandaged = true, bandageCleanLeft = 50f, woundHealLeft = 200f }));
            Assert.AreEqual(12f, back.bleeding, 0.001f);
            Assert.IsTrue(back.bandaged);
            Assert.AreEqual(50f, back.bandageCleanLeft, 0.001f);
            Assert.AreEqual(200f, back.woundHealLeft, 0.001f);
            Assert.IsFalse(SaveSystem.FromJson("{\"version\":1,\"health\":80}").bandaged);
        }
    }
}
