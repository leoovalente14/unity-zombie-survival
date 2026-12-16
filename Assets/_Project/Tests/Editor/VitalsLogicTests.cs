using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos de vida, fome e sede (Window > General > Test Runner).</summary>
    public sealed class VitalsLogicTests
    {
        private VitalsSettings _s;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<VitalsSettings>();
            _s.maxHealth = 100f;
            _s.maxHunger = 100f;
            _s.maxThirst = 100f;
            _s.hungerPerMinute = 6f;  // 0,1 por segundo
            _s.thirstPerMinute = 12f; // 0,2 por segundo
            _s.runningDrainMultiplier = 2f;
            _s.starvingDamagePerSecond = 1f;
            _s.dehydrationDamagePerSecond = 2f;
            _s.healthRegenPerSecond = 1f;
            _s.regenMinHunger = 0.6f;
            _s.regenMinThirst = 0.6f;
            _s.regenDelayAfterDamage = 5f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_s);

        [Test]
        public void ComecaCheio()
        {
            VitalsState v = VitalsLogic.Full(_s);
            Assert.AreEqual(100f, v.Health);
            Assert.AreEqual(100f, v.Hunger);
            Assert.AreEqual(100f, v.Thirst);
        }

        [Test]
        public void FomeESedeCaemComOTempo()
        {
            VitalsState v = VitalsLogic.Full(_s);
            VitalsLogic.Tick(ref v, _s, running: false, 10f);
            Assert.AreEqual(99f, v.Hunger, 0.001f);
            Assert.AreEqual(98f, v.Thirst, 0.001f);
        }

        [Test]
        public void CorrendoCaiMaisRapido()
        {
            VitalsState v = VitalsLogic.Full(_s);
            VitalsLogic.Tick(ref v, _s, running: true, 10f);
            Assert.AreEqual(98f, v.Hunger, 0.001f);
            Assert.AreEqual(96f, v.Thirst, 0.001f);
        }

        [Test]
        public void FomeZeradaTiraVida()
        {
            VitalsState v = new VitalsState { Health = 50f, Hunger = 0f, Thirst = 100f };
            VitalsLogic.Tick(ref v, _s, running: false, 5f);
            Assert.AreEqual(45f, v.Health, 0.001f);
        }

        [Test]
        public void FomeESedeZeradasSomamDano()
        {
            VitalsState v = new VitalsState { Health = 50f, Hunger = 0f, Thirst = 0f };
            VitalsLogic.Tick(ref v, _s, running: false, 5f);
            Assert.AreEqual(35f, v.Health, 0.001f);
        }

        [Test]
        public void RegeneraSoBemAlimentadoEDepoisDaEspera()
        {
            VitalsState v = VitalsLogic.Full(_s);
            VitalsLogic.Damage(ref v, _s, 30f);
            Assert.AreEqual(70f, v.Health, 0.001f);

            VitalsLogic.Tick(ref v, _s, running: false, 4f); // ainda esperando (5 s)
            Assert.AreEqual(70f, v.Health, 0.001f);

            VitalsLogic.Tick(ref v, _s, running: false, 1f);  // fim da espera
            VitalsLogic.Tick(ref v, _s, running: false, 10f); // +10
            Assert.AreEqual(80f, v.Health, 0.01f);

            // Com fome abaixo de 60%, não regenera.
            v.Hunger = 50f;
            VitalsLogic.Tick(ref v, _s, running: false, 10f);
            Assert.AreEqual(80f, v.Health, 0.01f);
        }

        [Test]
        public void ComerEBeberNaoPassamDoMaximo()
        {
            VitalsState v = new VitalsState { Health = 100f, Hunger = 90f, Thirst = 10f };
            VitalsLogic.Eat(ref v, _s, 25f);
            VitalsLogic.Drink(ref v, _s, 25f);
            Assert.AreEqual(100f, v.Hunger, 0.001f);
            Assert.AreEqual(35f, v.Thirst, 0.001f);
        }

        [Test]
        public void MortoNaoMudaMais()
        {
            VitalsState v = VitalsLogic.Full(_s);
            VitalsLogic.Damage(ref v, _s, 500f);
            Assert.IsTrue(VitalsLogic.IsDead(v));
            Assert.AreEqual(0f, v.Health);

            VitalsLogic.Heal(ref v, _s, 50f);
            VitalsLogic.Tick(ref v, _s, running: false, 100f);
            Assert.AreEqual(0f, v.Health, "Curar não ressuscita; só o renascimento.");
        }
    }
}
