using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos da stamina e da integração com a corrida (Window > General > Test Runner).</summary>
    public sealed class StaminaLogicTests
    {
        private StaminaSettings _stamina;
        private MovementSettings _movement;

        [SetUp]
        public void SetUp()
        {
            _stamina = ScriptableObject.CreateInstance<StaminaSettings>();
            _stamina.maxStamina = 100f;
            _stamina.runCostPerSecond = 10f;
            _stamina.jumpCost = 8f;
            _stamina.regenPerSecond = 20f;
            _stamina.regenDelay = 1f;
            _stamina.recoverFromExhaustionAt = 30f;

            _movement = ScriptableObject.CreateInstance<MovementSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_stamina);
            Object.DestroyImmediate(_movement);
        }

        [Test]
        public void CorrerGastaStamina()
        {
            StaminaState s = StaminaLogic.Full(_stamina);
            StaminaLogic.Tick(ref s, running: true, _stamina, 2f);
            Assert.AreEqual(80f, s.Current, 0.001f);
            Assert.IsFalse(s.Exhausted);
        }

        [Test]
        public void ZerarDeixaExaustoAteRecuperarOLimite()
        {
            StaminaState s = StaminaLogic.Full(_stamina);
            StaminaLogic.Tick(ref s, running: true, _stamina, 20f);
            Assert.AreEqual(0f, s.Current, 0.001f);
            Assert.IsTrue(s.Exhausted);
            Assert.IsFalse(StaminaLogic.CanRun(s, _stamina));

            // Espera o atraso (1 s) e recupera 1 s (20 de stamina): ainda abaixo de 30, continua exausto.
            StaminaLogic.Tick(ref s, running: false, _stamina, 1f);
            StaminaLogic.Tick(ref s, running: false, _stamina, 1f);
            Assert.AreEqual(20f, s.Current, 0.001f);
            Assert.IsTrue(s.Exhausted);

            // Mais 0,5 s = 30: pode correr de novo.
            StaminaLogic.Tick(ref s, running: false, _stamina, 0.5f);
            Assert.IsFalse(s.Exhausted);
            Assert.IsTrue(StaminaLogic.CanRun(s, _stamina));
        }

        [Test]
        public void RecuperacaoEsperaOAtraso()
        {
            StaminaState s = StaminaLogic.Full(_stamina);
            StaminaLogic.Tick(ref s, running: true, _stamina, 1f); // 90
            StaminaLogic.Tick(ref s, running: false, _stamina, 0.5f); // ainda esperando
            Assert.AreEqual(90f, s.Current, 0.001f);
            StaminaLogic.Tick(ref s, running: false, _stamina, 0.5f); // fim da espera
            StaminaLogic.Tick(ref s, running: false, _stamina, 0.25f); // +5
            Assert.AreEqual(95f, s.Current, 0.001f);
        }

        [Test]
        public void NaoPassaDoMaximo()
        {
            StaminaState s = StaminaLogic.Full(_stamina);
            StaminaLogic.Tick(ref s, running: false, _stamina, 10f);
            Assert.AreEqual(100f, s.Current, 0.001f);
        }

        [Test]
        public void SemConfiguracaoAStaminaEInfinita()
        {
            StaminaState s = default;
            Assert.IsTrue(StaminaLogic.CanRun(s, null));
            Assert.IsTrue(StaminaLogic.CanJump(s, null));
        }

        [Test]
        public void MovimentoCorreComStaminaEAndaExausto()
        {
            MotorState state = new MotorState { Grounded = true, Stamina = StaminaLogic.Full(_stamina) };
            MoveCommand cmd = new MoveCommand { Move = Vector2.up, Run = true };

            MovementLogic.Step(ref state, cmd, _movement, _stamina, canStand: true, deltaTime: 0.1f);
            Assert.IsTrue(state.Running);
            Assert.Less(state.Stamina.Current, 100f);

            state.Stamina = new StaminaState { Current = 0f, Exhausted = true };
            MovementLogic.Step(ref state, cmd, _movement, _stamina, canStand: true, deltaTime: 0.1f);
            Assert.IsFalse(state.Running, "Exausto não pode correr.");
        }

        [Test]
        public void PuloGastaStaminaESemStaminaNaoPula()
        {
            MotorState state = new MotorState { Grounded = true, Stamina = StaminaLogic.Full(_stamina) };
            MoveCommand jump = new MoveCommand { Jump = true };

            MovementLogic.Step(ref state, jump, _movement, _stamina, canStand: true, deltaTime: 0.02f);
            Assert.Greater(state.Velocity.y, 0f, "Com stamina, pula.");
            Assert.AreEqual(92f, state.Stamina.Current, 0.001f);

            state = new MotorState { Grounded = true, Stamina = new StaminaState { Current = 5f } };
            MovementLogic.Step(ref state, jump, _movement, _stamina, canStand: true, deltaTime: 0.02f);
            Assert.LessOrEqual(state.Velocity.y, 0f, "Sem stamina suficiente, não pula.");
        }

        [Test]
        public void AgachadoNaoCorre()
        {
            MotorState state = new MotorState { Grounded = true, Stamina = StaminaLogic.Full(_stamina) };
            MoveCommand cmd = new MoveCommand { Move = Vector2.up, Run = true, Crouch = true };
            MovementLogic.Step(ref state, cmd, _movement, _stamina, canStand: true, deltaTime: 0.1f);
            Assert.IsFalse(state.Running);
        }
    }
}
