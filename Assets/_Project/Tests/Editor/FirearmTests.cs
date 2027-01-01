using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Firearms;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes do sistema de tiro (Sistema 13): cadência, dano, recuo, pente e recarga.</summary>
    public sealed class FirearmTests
    {
        private FirearmStats _stats;
        private ItemDefinition _rifle;
        private ItemDefinition _ammo;
        private ItemDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _stats = new FirearmStats { magazineSize = 30 };
            _ammo = ScriptableObject.CreateInstance<ItemDefinition>();
            _ammo.id = "bala";
            _ammo.weight = 0.01f;
            _ammo.maxStack = 30;
            _rifle = ScriptableObject.CreateInstance<ItemDefinition>();
            _rifle.id = "rifle";
            _rifle.category = ItemCategory.Arma;
            _rifle.weight = 4f;
            _rifle.width = 4;
            _rifle.height = 2;
            _rifle.ammo = _ammo;
            _rifle.firearm = _stats;
            _db = ScriptableObject.CreateInstance<ItemDatabase>();
            _db.SetItems(new[] { _rifle, _ammo });
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in new Object[] { _rifle, _ammo, _db })
                Object.DestroyImmediate(o);
        }

        private InventoryModel WithRifle(int ammo)
        {
            InventoryModel inv = new InventoryModel(6, 4);
            Assert.AreEqual(InventoryResult.Ok, inv.TryAddToHand(_rifle, 0f));
            inv.TryAdd(_ammo, ammo);
            return inv;
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void Automatico_MesmaCadenciaEmQualquerFps(int fps)
        {
            FireClock clock = new FireClock();
            int shots = 0;
            for (int frame = 0; frame < fps * 10; frame++)
                shots += clock.Tick(5f + frame / (float)fps, _stats.ShotInterval, FireMode.Auto, frame == 0, true, 999);
            Assert.AreEqual(_stats.roundsPerMinute / 60f * 10f, shots, 1f);
        }

        [Test]
        public void Semi_UmTiroPorClique()
        {
            FireClock clock = new FireClock();
            Assert.AreEqual(1, clock.Tick(1f, 0.1f, FireMode.Semi, true, true, 30));
            Assert.AreEqual(0, clock.Tick(2f, 0.1f, FireMode.Semi, false, true, 30), "segurar não repete");
            Assert.AreEqual(1, clock.Tick(3f, 0.1f, FireMode.Semi, true, true, 30));
            Assert.AreEqual(0, clock.Tick(3.05f, 0.1f, FireMode.Semi, true, true, 30), "clique mais rápido que a arma");
        }

        [Test]
        public void Travada_NaoDescarregaOPente()
        {
            FireClock clock = new FireClock();
            clock.Tick(1f, 0.1f, FireMode.Auto, true, true, 30);
            Assert.LessOrEqual(clock.Tick(3f, 0.1f, FireMode.Auto, false, true, 30), FireClock.MaxShotsPerFrame);
            Assert.AreEqual(0, clock.Tick(5f, 0.1f, FireMode.Auto, true, true, 0), "pente vazio");
        }

        [Test]
        public void Servidor_AceitaORitmoNormalERecusaTirosDemais()
        {
            FireRateGuard ok = new FireRateGuard(), cheat = new FireRateGuard();
            FireClock clock = new FireClock();
            for (int frame = 0; frame < 300; frame++) // 10 s a 30 fps
            {
                float now = 1f + frame / 30f;
                int shots = clock.Tick(now, _stats.ShotInterval, FireMode.Auto, frame == 0, true, 999);
                for (int i = 0; i < shots; i++)
                    Assert.IsTrue(ok.TryShoot(now, _stats.ShotInterval), "recusou um tiro normal");
            }
            int accepted = 0;
            for (int i = 0; i < 1000; i++)
                accepted += cheat.TryShoot(1f + i * 0.001f, _stats.ShotInterval) ? 1 : 0; // 1000 tiros em 1 s
            Assert.Less(accepted, 17);
        }

        // Zumbis: comum 100, corredor 60, chefe 400 de vida.
        [TestCase(100f, false, 3)]
        [TestCase(60f, false, 2)]
        [TestCase(400f, false, 12)]
        [TestCase(100f, true, 1)]
        [TestCase(60f, true, 1)]
        [TestCase(400f, true, 4)]
        public void TirosParaMatarDePerto(float health, bool head, int expected) =>
            Assert.AreEqual(expected, Mathf.CeilToInt(health / FirearmLogic.Damage(_stats, 10f, head)));

        [Test]
        public void Dano_CaiComADistancia()
        {
            Assert.AreEqual(_stats.damage, FirearmLogic.Damage(_stats, _stats.fullDamageRange, false), 0.01f);
            Assert.AreEqual(_stats.damage * _stats.minDamageFraction, FirearmLogic.Damage(_stats, 500f, false), 0.01f);
            Assert.Less(FirearmLogic.Damage(_stats, 80f, false), _stats.damage);
        }

        [Test]
        public void Espalhamento_FicaNoConeEMirarMelhora()
        {
            for (int i = 0; i < 200; i++)
            {
                Vector3 d = FirearmLogic.ApplySpread(new Vector3(0.3f, 0.2f, 1f).normalized, 2f, i / 199f, i * 0.37f % 1f);
                Assert.LessOrEqual(Vector3.Angle(new Vector3(0.3f, 0.2f, 1f), d), 2.05f);
            }
            Assert.Less(FirearmLogic.Spread(_stats, 0f, true, false, false), 0.1f, "primeiro tiro mirando é exato");
            Assert.Less(FirearmLogic.Spread(_stats, 1f, true, true, false), FirearmLogic.Spread(_stats, 1f, false, true, false));
        }

        [Test]
        public void Rajada_EsquentaERecupera()
        {
            BurstTracker b = new BurstTracker();
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(i, b.Shoot(10f + i * _stats.ShotInterval, _stats));
            float end = 10f + 4 * _stats.ShotInterval;
            Assert.AreEqual(5 * _stats.spreadPerShot, b.Heat(end, _stats), 0.01f);
            Assert.AreEqual(0f, b.Heat(end + 1f, _stats));
            Assert.AreEqual(0, b.Shoot(end + 1f, _stats), "depois da pausa o recuo recomeça");
        }

        [Test]
        public void Recuo_PuxarOMouseDescontaDoRecuoPrimeiro()
        {
            float recoil = 3f, down = 5f;
            FirearmLogic.AbsorbRecoil(ref recoil, ref down);
            Assert.AreEqual(0f, recoil);
            Assert.AreEqual(2f, down);
            recoil = 3f;
            down = -1f; // para cima não mexe
            FirearmLogic.AbsorbRecoil(ref recoil, ref down);
            Assert.AreEqual(3f, recoil);
            Assert.AreEqual(-1f, down);
        }

        [Test]
        public void Recarga_CompletaOPenteEGastaAMunicao()
        {
            InventoryModel inv = WithRifle(50);
            inv.HeldItem.Loaded = 12;
            Assert.AreEqual(18, inv.ReloadHeld());
            Assert.AreEqual(30, inv.HeldItem.Loaded);
            Assert.AreEqual(32, inv.CountOf(_ammo));
            Assert.AreEqual(0, inv.ReloadHeld(), "pente cheio");

            InventoryModel few = WithRifle(7);
            Assert.AreEqual(7, few.ReloadHeld());
            Assert.AreEqual(7, few.HeldItem.Loaded);
            Assert.AreEqual(0, few.CountOf(_ammo));
        }

        [Test]
        public void Recarga_NaoMudaOPeso()
        {
            InventoryModel inv = WithRifle(40);
            float before = inv.TotalWeight;
            inv.ReloadHeld();
            Assert.AreEqual(before, inv.TotalWeight, 0.001f);
        }

        [Test]
        public void Pente_ViajaNaFotoENoSave()
        {
            InventoryModel inv = WithRifle(30);
            inv.ReloadHeld();
            string json = SaveSystem.ToJson(new PlayerSaveData { inventory = inv.ToSnapshot() });
            InventoryModel copy = new InventoryModel(6, 4);
            copy.Load(SaveSystem.FromJson(json).inventory, _db);
            Assert.AreEqual(30, copy.HeldItem.Loaded);

            Assert.AreEqual(InventoryResult.Ok, copy.ToggleHold(copy.HeldUid), "guardar na mochila não descarrega");
            Assert.AreEqual(30, copy.AllItems().Find(i => i.Definition == _rifle).Loaded);
        }

        [Test]
        public void MirarReduzASensibilidade()
        {
            Assert.AreEqual(1f, FirearmLogic.AimSensitivity(60f, 60f), 0.001f);
            Assert.That(FirearmLogic.AimSensitivity(32f, 60f), Is.InRange(0.45f, 0.55f));
        }
    }
}
