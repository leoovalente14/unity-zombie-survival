using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos de loot (4), zumbi (5), barulho (7) e salvamento (8).</summary>
    public sealed class PrototypeLogicTests
    {
        private ZombieDefinition _z;

        [SetUp]
        public void SetUp()
        {
            _z = ScriptableObject.CreateInstance<ZombieDefinition>();
            _z.attackRange = 1.5f;
            _z.attackCooldown = 1f;
            _z.loseTargetSeconds = 2f;
            _z.searchSeconds = 3f;
            _z.wanderRadius = 5f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_z);

        // ------------------------------------------------------------------ Loot

        [Test]
        public void SorteioRespeitaOsPesos()
        {
            float[] w = { 1f, 3f };
            Assert.AreEqual(0, LootLogic.PickIndex(w, 0.1f));  // 0,4 < 1
            Assert.AreEqual(1, LootLogic.PickIndex(w, 0.5f));  // 2,0 >= 1
            Assert.AreEqual(1, LootLogic.PickIndex(w, 1f));
            Assert.AreEqual(-1, LootLogic.PickIndex(new[] { 0f, 0f }, 0.5f));
            Assert.AreEqual(1, LootLogic.PickIndex(new[] { 0f, 2f }, 0f), "peso zero nunca sai");
        }

        [Test]
        public void QuantidadeFicaEntreMinEMax()
        {
            Assert.AreEqual(2, LootLogic.PickCount(2, 5, 0f));
            Assert.AreEqual(5, LootLogic.PickCount(2, 5, 1f));
            Assert.AreEqual(3, LootLogic.PickCount(3, 1, 0.5f), "max menor que min vira min");
        }

        // ------------------------------------------------------------------ Zumbi

        [Test]
        public void ZumbiVagaSemPerceberNada()
        {
            ZombieBrain b = new ZombieBrain(Vector3.zero, 1);
            ZombieDecision d = b.Tick(default, Vector3.zero, _z, 0.1f);
            Assert.AreEqual(ZombieState.Vagando, d.State);
            if (d.HasDestination)
                Assert.LessOrEqual(Vector3.Distance(Vector3.zero, d.Destination), _z.wanderRadius + 0.01f);
        }

        [Test]
        public void ZumbiOuveEVaiInvestigar()
        {
            ZombieBrain b = new ZombieBrain(Vector3.zero, 1);
            Vector3 noise = new Vector3(10f, 0f, 0f);
            ZombieDecision d = b.Tick(new ZombiePerception { HeardNoise = true, NoisePosition = noise }, Vector3.zero, _z, 0.1f);
            Assert.AreEqual(ZombieState.Investigando, d.State);
            Assert.AreEqual(noise, d.Destination);
            Assert.IsFalse(d.Running);

            // Chegou e não achou nada: procura um pouco e volta a vagar.
            b.Tick(default, noise, _z, 2f);
            Assert.AreEqual(ZombieState.Investigando, b.State);
            b.Tick(default, noise, _z, 2f);
            Assert.AreEqual(ZombieState.Vagando, b.State);
        }

        [Test]
        public void ZumbiVePersegueEAtacaComIntervalo()
        {
            ZombieBrain b = new ZombieBrain(Vector3.zero, 1);
            Vector3 player = new Vector3(8f, 0f, 0f);
            ZombieDecision d = b.Tick(new ZombiePerception { SeesTarget = true, TargetPosition = player }, Vector3.zero, _z, 0.1f);
            Assert.AreEqual(ZombieState.Perseguindo, d.State);
            Assert.IsTrue(d.Running);

            Vector3 near = new Vector3(7f, 0f, 0f);
            d = b.Tick(new ZombiePerception { SeesTarget = true, TargetPosition = player }, near, _z, 0.1f);
            Assert.AreEqual(ZombieState.Atacando, d.State);
            Assert.IsTrue(d.Attack);
            d = b.Tick(new ZombiePerception { SeesTarget = true, TargetPosition = player }, near, _z, 0.5f);
            Assert.IsFalse(d.Attack, "ainda no intervalo entre ataques");
            d = b.Tick(new ZombiePerception { SeesTarget = true, TargetPosition = player }, near, _z, 0.6f);
            Assert.IsTrue(d.Attack);
        }

        [Test]
        public void ZumbiPerdeDeVistaEVaiAoUltimoLugar()
        {
            ZombieBrain b = new ZombieBrain(Vector3.zero, 1);
            Vector3 player = new Vector3(10f, 0f, 0f);
            b.Tick(new ZombiePerception { SeesTarget = true, TargetPosition = player }, Vector3.zero, _z, 0.1f);

            ZombieDecision d = b.Tick(default, Vector3.zero, _z, 0.5f);
            Assert.AreEqual(ZombieState.Perseguindo, d.State);
            Assert.AreEqual(player, d.Destination);

            d = b.Tick(default, Vector3.zero, _z, 3f); // memória acabou
            Assert.AreEqual(ZombieState.Investigando, d.State);
            Assert.AreEqual(player, d.Destination);
        }

        [Test]
        public void ZumbiMortoNaoFazNada()
        {
            ZombieBrain b = new ZombieBrain(Vector3.zero, 1);
            b.Kill();
            ZombieDecision d = b.Tick(new ZombiePerception { SeesTarget = true, TargetPosition = Vector3.one }, Vector3.zero, _z, 1f);
            Assert.AreEqual(ZombieState.Morto, d.State);
            Assert.IsFalse(d.HasDestination);
            Assert.IsFalse(d.Attack);
        }

        // ------------------------------------------------------------------ Barulho

        [Test]
        public void BarulhoTemAlcance()
        {
            Assert.IsTrue(NoiseSystem.CanHear(Vector3.zero, new Vector3(5f, 0f, 0f), 6f));
            Assert.IsFalse(NoiseSystem.CanHear(Vector3.zero, new Vector3(7f, 0f, 0f), 6f));
            Assert.IsTrue(NoiseSystem.CanHear(Vector3.zero, new Vector3(7f, 0f, 0f), 6f, 1.3f), "ouvido bom");
        }

        [Test]
        public void EventoDeBarulhoChegaAosOuvintes()
        {
            Vector3 heard = Vector3.zero;
            float radius = 0f;
            void Listener(Vector3 p, float r) { heard = p; radius = r; }
            NoiseSystem.NoiseMade += Listener;
            try
            {
                NoiseSystem.Emit(new Vector3(1f, 2f, 3f), 10f);
            }
            finally
            {
                NoiseSystem.NoiseMade -= Listener;
            }
            Assert.AreEqual(new Vector3(1f, 2f, 3f), heard);
            Assert.AreEqual(10f, radius);
        }

        // ------------------------------------------------------------------ Salvamento

        [Test]
        public void SaveVaiEVoltaEmJson()
        {
            PlayerSaveData data = new PlayerSaveData
            {
                position = new Vector3(1f, 2f, 3f),
                yaw = 90f,
                health = 55f,
                hunger = 40f,
                thirst = 30f,
                timeAlive = 123f,
                inventory = new InventorySnapshot
                {
                    HeldUid = 2,
                    Items = new[]
                    {
                        new InventoryItemData { Uid = 1, ItemId = "mochila_media", Count = 1, Container = ContainerId.BackpackSlot },
                        new InventoryItemData { Uid = 2, ItemId = "machado", Count = 1, Container = ContainerId.Backpack, X = 2, Y = 1, Rotated = true },
                    },
                },
            };

            PlayerSaveData back = SaveSystem.FromJson(SaveSystem.ToJson(data));
            Assert.AreEqual(data.position, back.position);
            Assert.AreEqual(55f, back.health);
            Assert.AreEqual(123f, back.timeAlive);
            Assert.AreEqual(2, back.inventory.Items.Length);
            Assert.AreEqual(2, back.inventory.HeldUid);
            Assert.AreEqual(ContainerId.Backpack, back.inventory.Items[1].Container);
            Assert.IsTrue(back.inventory.Items[1].Rotated);
            Assert.AreEqual("machado", back.inventory.Items[1].ItemId);
        }

        [Test]
        public void SaveGravaELeArquivo()
        {
            const string slot = "teste_automatico";
            try
            {
                SaveSystem.Save(slot, new PlayerSaveData { health = 77f });
                Assert.IsTrue(SaveSystem.TryLoad(slot, out PlayerSaveData loaded));
                Assert.AreEqual(77f, loaded.health);
            }
            finally
            {
                SaveSystem.Delete(slot);
            }
            Assert.IsFalse(SaveSystem.TryLoad(slot, out _));
        }
    }
}
