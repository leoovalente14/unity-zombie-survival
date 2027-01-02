using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Persistence;
using ZombieSurvival.Progression;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos dos níveis (Sistema 15): XP, pontos, morte e os bônus de vida e stamina.</summary>
    public sealed class ProgressionTests
    {
        private ProgressionSettings _s;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<ProgressionSettings>();
            _s.maxLevel = 20;
            _s.firstLevelXp = 50f;
            _s.extraXpPerLevel = 25f;
            _s.deathLevelLoss = 0.6f;
            _s.maxRank = 5;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_s);

        [TestCase(0f, 1)]
        [TestCase(49.9f, 1)]
        [TestCase(50f, 2)]
        [TestCase(124.9f, 2)]
        [TestCase(125f, 3)]
        [TestCase(999999f, 20)]
        public void NivelSaiDoXpTotal(float xp, int level) => Assert.AreEqual(level, ProgressionLogic.LevelAt(xp, _s));

        [Test]
        public void XpParaNoNivelMaximo()
        {
            float xp = ProgressionLogic.AddXp(0f, 999999f, _s);
            Assert.AreEqual(ProgressionLogic.TotalXpFor(20, _s), xp);
            Assert.AreEqual(xp, ProgressionLogic.AddXp(xp, 10f, _s));
            Assert.AreEqual(xp, ProgressionLogic.AddXp(xp, -10f, _s), "XP negativo não conta");
        }

        [TestCase(1, 1)]
        [TestCase(2, 1)]
        [TestCase(6, 3)]
        [TestCase(11, 5)]
        [TestCase(20, 8)]
        public void MorrerTira60PorCentoDoNivel(int before, int after) =>
            Assert.AreEqual(after, ProgressionLogic.LevelAt(ProgressionLogic.AfterDeath(ProgressionLogic.TotalXpFor(before, _s), _s), _s));

        [Test]
        public void MorrerContaAFracaoDoNivelENuncaDaXp()
        {
            // Nível 3 e meio = 2,5 ganhos; fica com 1,0 = nível 2 em ponto.
            float xp = ProgressionLogic.TotalXpFor(3, _s) + ProgressionLogic.XpToNext(3, _s) * 0.5f;
            Assert.AreEqual(50f, ProgressionLogic.AfterDeath(xp, _s), 0.1f);
            Assert.AreEqual(0f, ProgressionLogic.AfterDeath(0f, _s));
            _s.deathLevelLoss = 0f;
            Assert.AreEqual(xp, ProgressionLogic.AfterDeath(xp, _s), 0.1f);
        }

        [Test]
        public void PontosUmPorNivelComLimitePorAtributo()
        {
            Assert.AreEqual(0, ProgressionLogic.Spend(1, 0, Perk.Forca, _s), "nível 1 não tem ponto");

            int spent = ProgressionLogic.Spend(3, 0, Perk.Forca, _s);
            spent = ProgressionLogic.Spend(3, spent, Perk.Artesanato, _s);
            Assert.AreEqual(1, ProgressionLogic.RankOf(spent, Perk.Forca));
            Assert.AreEqual(1, ProgressionLogic.RankOf(spent, Perk.Artesanato));
            Assert.AreEqual(0, ProgressionLogic.RankOf(spent, Perk.Mira));
            Assert.AreEqual(0, ProgressionLogic.PointsFree(3, spent));
            Assert.AreEqual(spent, ProgressionLogic.Spend(3, spent, Perk.Mira, _s), "acabaram os pontos");

            spent = 0;
            for (int i = 0; i < 8; i++)
                spent = ProgressionLogic.Spend(20, spent, Perk.Vitalidade, _s);
            Assert.AreEqual(5, ProgressionLogic.PointsSpent(spent));
            Assert.AreEqual(spent, ProgressionLogic.Spend(20, spent, (Perk)7, _s), "pedido inválido vindo da rede");
        }

        [Test]
        public void CairDeNivelDevolveOsPontosQueNaoCabem()
        {
            int spent = ProgressionLogic.Spend(4, 0, Perk.Mira, _s);
            spent = ProgressionLogic.Spend(4, spent, Perk.Mira, _s);
            Assert.AreEqual(spent, ProgressionLogic.Validate(3, spent), "ainda cabem");
            Assert.AreEqual(0, ProgressionLogic.Validate(2, spent));
        }

        [Test]
        public void VitalidadeAumentaAVidaMaxima()
        {
            VitalsSettings v = ScriptableObject.CreateInstance<VitalsSettings>();
            try
            {
                v.maxHealth = 100f;
                VitalsState state = VitalsLogic.Full(v);
                state.Health = 60f;
                VitalsLogic.SetMaxHealthBonus(ref state, v, 20f);
                Assert.AreEqual(80f, state.Health);
                VitalsLogic.Heal(ref state, v, 999f);
                Assert.AreEqual(120f, state.Health);
                VitalsLogic.SetMaxHealthBonus(ref state, v, 0f);
                Assert.AreEqual(100f, state.Health);

                state.Health = 0f;
                VitalsLogic.SetMaxHealthBonus(ref state, v, 50f);
                Assert.AreEqual(0f, state.Health, "não ressuscita");
            }
            finally
            {
                Object.DestroyImmediate(v);
            }
        }

        [Test]
        public void FolegoAumentaAStamina()
        {
            StaminaSettings st = ScriptableObject.CreateInstance<StaminaSettings>();
            try
            {
                StaminaState state = StaminaLogic.Full(st);
                state.MaxBonus = 30f;
                StaminaLogic.Tick(ref state, false, st, 60f);
                Assert.AreEqual(st.maxStamina + 30f, state.Current, 0.001f);
                Assert.AreEqual(1f, StaminaLogic.Normalized(state, st), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(st);
            }
        }

        [Test]
        public void SaveGuardaNivelESaveAntigoComecaDoZero()
        {
            PlayerSaveData back = SaveSystem.FromJson(SaveSystem.ToJson(new PlayerSaveData { xp = 321.5f, perks = 0x21 }));
            Assert.AreEqual(321.5f, back.xp);
            Assert.AreEqual(0x21, back.perks);
            PlayerSaveData old = SaveSystem.FromJson("{\"version\":1,\"health\":50.0}");
            Assert.AreEqual(0f, old.xp);
            Assert.AreEqual(0, old.perks);
        }
    }
}
