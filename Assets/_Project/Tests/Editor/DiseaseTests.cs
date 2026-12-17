using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Diseases;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos das doenças (Sistema 11): infecção de zumbi, intoxicação e remédios.</summary>
    public sealed class DiseaseTests
    {
        private DiseaseSettings _s;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<DiseaseSettings>();
            _s.infectionGrowthPerMinute = 1.5f;
            _s.infectionModerateAt = 35f;
            _s.infectionSevereAt = 70f;
            _s.infectionDamagePerSecond = 0.15f;
            _s.infectionMaxDamagePerSecond = 0.6f;
            _s.antibioticHoldMinutes = 4f;
            _s.poisonRecoveryPerMinute = 5f;
            _s.poisonSevereAt = 60f;
            _s.poisonHungerMultiplier = 1.5f;
            _s.poisonThirstMultiplier = 2f;
            _s.poisonDamagePerSecond = 0.3f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_s);

        // ------------------------------------------------------------------ Mordida

        [Test]
        public void MordidaInfectaSoQuandoOSorteioCai()
        {
            DiseaseState st = default;
            Assert.IsFalse(DiseaseLogic.Bite(ref st, 0.3f, 20f, 0.5f), "sorteio 0,5 com chance 30%: não infecta");
            Assert.AreEqual(0f, st.Infection);
            Assert.IsTrue(DiseaseLogic.Bite(ref st, 0.3f, 20f, 0.1f));
            Assert.AreEqual(20f, st.Infection, 0.001f);
            Assert.IsTrue(DiseaseLogic.Bite(ref st, 1f, 90f, 0.99f));
            Assert.AreEqual(100f, st.Infection, 0.001f, "não passa de 100%");
        }

        [Test]
        public void ChanceZeroNuncaInfecta()
        {
            DiseaseState st = default;
            Assert.IsFalse(DiseaseLogic.Bite(ref st, 0f, 20f, 0f));
            Assert.AreEqual(0f, st.Infection);
        }

        // ------------------------------------------------------------------ Infecção com o tempo

        [Test]
        public void InfeccaoCresceSozinhaENaoPassaDe100()
        {
            DiseaseState st = new DiseaseState { Infection = 20f };
            DiseaseLogic.Tick(ref st, _s, 60f);
            Assert.AreEqual(21.5f, st.Infection, 0.001f, "1,5% por minuto");
            DiseaseLogic.Tick(ref st, _s, 3600f);
            Assert.AreEqual(100f, st.Infection, 0.001f);
        }

        [Test]
        public void SemInfeccaoNadaCresce()
        {
            DiseaseState st = default;
            DiseaseLogic.Tick(ref st, _s, 600f);
            Assert.AreEqual(0f, st.Infection);
        }

        [Test]
        public void EstagiosDaInfeccao()
        {
            Assert.AreEqual(InfectionStage.Nenhuma, DiseaseLogic.Stage(0f, _s));
            Assert.AreEqual(InfectionStage.Leve, DiseaseLogic.Stage(10f, _s));
            Assert.AreEqual(InfectionStage.Moderada, DiseaseLogic.Stage(35f, _s));
            Assert.AreEqual(InfectionStage.Grave, DiseaseLogic.Stage(70f, _s));
        }

        [Test]
        public void EfeitosDaInfeccaoPorEstagio()
        {
            DiseaseEffects leve = DiseaseLogic.Effects(new DiseaseState { Infection = 20f }, _s);
            Assert.IsFalse(leve.BlocksRegen);
            Assert.AreEqual(0f, leve.DamagePerSecond);

            DiseaseEffects moderada = DiseaseLogic.Effects(new DiseaseState { Infection = 50f }, _s);
            Assert.IsTrue(moderada.BlocksRegen, "moderada: a vida não regenera");
            Assert.AreEqual(0f, moderada.DamagePerSecond);

            DiseaseEffects grave = DiseaseLogic.Effects(new DiseaseState { Infection = 70f }, _s);
            Assert.AreEqual(0.15f, grave.DamagePerSecond, 0.001f);
            DiseaseEffects maxima = DiseaseLogic.Effects(new DiseaseState { Infection = 100f }, _s);
            Assert.AreEqual(0.6f, maxima.DamagePerSecond, 0.001f, "quanto pior, mais dano");
            Assert.AreEqual(1f, maxima.HungerMultiplier, "infecção não mexe na fome");
        }

        // ------------------------------------------------------------------ Antibiótico

        [Test]
        public void AntibioticoReduzESeguraAInfeccao()
        {
            DiseaseState st = new DiseaseState { Infection = 60f };
            DiseaseLogic.Consume(ref st, _s, 50f, 0f, 0f, 0f, 0.5f);
            Assert.AreEqual(10f, st.Infection, 0.001f);
            Assert.AreEqual(240f, st.InfectionHold, 0.001f, "4 minutos parada");

            DiseaseLogic.Tick(ref st, _s, 120f);
            Assert.AreEqual(10f, st.Infection, 0.001f, "durante o efeito não cresce");
            DiseaseLogic.Tick(ref st, _s, 180f); // 120 s ainda segurando, 60 s crescendo
            Assert.AreEqual(11.5f, st.Infection, 0.001f);
            Assert.AreEqual(0f, st.InfectionHold, 0.001f);
        }

        [Test]
        public void AntibioticoSuficienteCura()
        {
            DiseaseState st = new DiseaseState { Infection = 30f };
            DiseaseLogic.Consume(ref st, _s, 50f, 0f, 0f, 0f, 0.5f);
            Assert.AreEqual(0f, st.Infection);
            Assert.AreEqual(InfectionStage.Nenhuma, DiseaseLogic.Stage(st.Infection, _s));
        }

        // ------------------------------------------------------------------ Intoxicação

        [Test]
        public void ComidaEstragadaIntoxicaPeloSorteio()
        {
            DiseaseState st = default;
            Assert.IsFalse(DiseaseLogic.Consume(ref st, _s, 0f, 0f, 0.7f, 45f, 0.8f), "sorteio 0,8 com chance 70%: escapou");
            Assert.AreEqual(0f, st.Poison);
            Assert.IsTrue(DiseaseLogic.Consume(ref st, _s, 0f, 0f, 0.7f, 45f, 0.2f));
            Assert.AreEqual(45f, st.Poison, 0.001f);
            Assert.IsTrue(DiseaseLogic.Consume(ref st, _s, 0f, 0f, 0.7f, 45f, 0.2f));
            Assert.AreEqual(90f, st.Poison, 0.001f, "comer de novo piora");
            Assert.AreEqual(PoisonStage.Grave, DiseaseLogic.PoisonStageOf(st.Poison, _s));
        }

        [Test]
        public void IntoxicacaoPassaSozinha()
        {
            DiseaseState st = new DiseaseState { Poison = 20f };
            DiseaseLogic.Tick(ref st, _s, 120f);
            Assert.AreEqual(10f, st.Poison, 0.001f, "5% por minuto");
            DiseaseLogic.Tick(ref st, _s, 600f);
            Assert.AreEqual(0f, st.Poison);
        }

        [Test]
        public void CarvaoAtivadoTrataIntoxicacao()
        {
            DiseaseState st = new DiseaseState { Poison = 80f, Infection = 40f };
            DiseaseLogic.Consume(ref st, _s, 0f, 60f, 0f, 0f, 0.5f);
            Assert.AreEqual(20f, st.Poison, 0.001f);
            Assert.AreEqual(40f, st.Infection, 0.001f, "carvão não mexe na infecção");
            Assert.AreEqual(0f, st.InfectionHold);
        }

        [Test]
        public void EfeitosDaIntoxicacao()
        {
            DiseaseEffects leve = DiseaseLogic.Effects(new DiseaseState { Poison = 30f }, _s);
            Assert.AreEqual(1.5f, leve.HungerMultiplier, 0.001f);
            Assert.AreEqual(2f, leve.ThirstMultiplier, 0.001f);
            Assert.IsTrue(leve.BlocksRegen);
            Assert.AreEqual(0f, leve.DamagePerSecond);

            DiseaseEffects grave = DiseaseLogic.Effects(new DiseaseState { Poison = 60f, Infection = 100f }, _s);
            Assert.AreEqual(0.9f, grave.DamagePerSecond, 0.001f, "doenças juntas somam o dano");
        }

        [Test]
        public void SaudavelNaoTemEfeito()
        {
            DiseaseEffects e = DiseaseLogic.Effects(default, _s);
            Assert.AreEqual(1f, e.HungerMultiplier);
            Assert.AreEqual(1f, e.ThirstMultiplier);
            Assert.IsFalse(e.BlocksRegen);
            Assert.AreEqual(0f, e.DamagePerSecond);
        }

        // ------------------------------------------------------------------ Ligação com vida/fome/sede

        [Test]
        public void VidaNaoRegeneraQuandoBloqueadaEFomeCaiMaisRapido()
        {
            VitalsSettings v = ScriptableObject.CreateInstance<VitalsSettings>();
            try
            {
                VitalsState normal = VitalsLogic.Full(v);
                normal.Health = 50f;
                VitalsState sick = normal;

                VitalsLogic.Tick(ref normal, v, false, 10f);
                VitalsLogic.Tick(ref sick, v, false, 10f, 2f, 1.5f, allowRegen: false);

                Assert.Greater(normal.Health, 50f, "saudável regenera");
                Assert.AreEqual(50f, sick.Health, 0.001f, "doente não regenera");
                float normalHungerLoss = v.maxHunger - normal.Hunger;
                float sickHungerLoss = v.maxHunger - sick.Hunger;
                Assert.AreEqual(normalHungerLoss * 1.5f, sickHungerLoss, 0.001f);
                Assert.AreEqual((v.maxThirst - normal.Thirst) * 2f, v.maxThirst - sick.Thirst, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(v);
            }
        }
    }
}
