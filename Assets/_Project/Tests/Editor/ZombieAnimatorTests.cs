using NUnit.Framework;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Tests
{
    public class ZombieAnimatorTests
    {
        [Test]
        public void Parado_DaZero()
        {
            Assert.AreEqual(0f, ZombieAnimator.SpeedParameter(0f, 1.2f, 4.2f));
            Assert.AreEqual(0f, ZombieAnimator.SpeedParameter(0.03f, 1.2f, 4.2f));
        }

        [Test]
        public void Andando_VaiDeZeroAUm()
        {
            Assert.AreEqual(0.5f, ZombieAnimator.SpeedParameter(0.6f, 1.2f, 4.2f), 0.001f);
            Assert.AreEqual(1f, ZombieAnimator.SpeedParameter(1.2f, 1.2f, 4.2f), 0.001f);
        }

        [Test]
        public void Correndo_VaiDeUmADois_ELimita()
        {
            Assert.AreEqual(1.5f, ZombieAnimator.SpeedParameter(2.7f, 1.2f, 4.2f), 0.001f);
            Assert.AreEqual(2f, ZombieAnimator.SpeedParameter(4.2f, 1.2f, 4.2f), 0.001f);
            Assert.AreEqual(2f, ZombieAnimator.SpeedParameter(10f, 1.2f, 4.2f), 0.001f);
        }

        [Test]
        public void Grito_QuandoAcabaDeVerOJogador()
        {
            Assert.IsTrue(ZombieController.ShouldScream(ZombieState.Vagando, ZombieState.Perseguindo, 100f, 1.6f, 12f));
            Assert.IsTrue(ZombieController.ShouldScream(ZombieState.Investigando, ZombieState.Perseguindo, 100f, 1.6f, 12f));
        }

        [Test]
        public void Grito_NaoRepeteNemQuandoDesligado()
        {
            Assert.IsFalse(ZombieController.ShouldScream(ZombieState.Vagando, ZombieState.Perseguindo, 5f, 1.6f, 12f), "cooldown");
            Assert.IsFalse(ZombieController.ShouldScream(ZombieState.Atacando, ZombieState.Perseguindo, 100f, 1.6f, 12f), "já estava atacando");
            Assert.IsFalse(ZombieController.ShouldScream(ZombieState.Perseguindo, ZombieState.Perseguindo, 100f, 1.6f, 12f), "já perseguia");
            Assert.IsFalse(ZombieController.ShouldScream(ZombieState.Vagando, ZombieState.Investigando, 100f, 1.6f, 12f), "só ouviu barulho");
            Assert.IsFalse(ZombieController.ShouldScream(ZombieState.Vagando, ZombieState.Perseguindo, 100f, 0f, 12f), "grito desligado");
        }

        [Test]
        public void Ataque_DuraUmaAnimacaoInteira_ComMinimo()
        {
            Assert.AreEqual(ZombieController.MinAttackSeconds, ZombieController.AttackSeconds(0.9f), 0.001f);
            Assert.AreEqual(ZombieController.MinAttackSeconds, ZombieController.AttackSeconds(1.2f), 0.001f);
            Assert.AreEqual(2f, ZombieController.AttackSeconds(2f), 0.001f);
            Assert.That(ZombieController.AttackHitFraction, Is.InRange(0.1f, 0.9f));
        }
    }
}
