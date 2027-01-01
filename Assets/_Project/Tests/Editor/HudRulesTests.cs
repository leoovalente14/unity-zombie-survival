using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Temperature;
using ZombieSurvival.UI;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes dos ícones fixos da HUD: cores e setinhas.</summary>
    public sealed class HudRulesTests
    {
        [Test]
        public void Cor_PioraConformeEsvazia()
        {
            Assert.AreEqual(HudRules.White, HudRules.FillColor(1f));
            Assert.AreEqual(HudRules.White, HudRules.FillColor(0.46f));
            Assert.AreEqual(HudRules.Yellow, HudRules.FillColor(0.45f));
            Assert.AreEqual(HudRules.Red, HudRules.FillColor(0.2f));
            Assert.AreEqual(HudRules.Red, HudRules.FillColor(0f));
        }

        [TestCase(0.01f, 0)]    // recuperando
        [TestCase(-0.001f, 0)]  // sede normal correndo (6 por minuto)
        [TestCase(-0.005f, 1)]  // perdendo vida de fome
        [TestCase(-0.05f, 2)]
        public void Setas_SoQuandoCaiRapido(float changePerSecond, int expected) =>
            Assert.AreEqual(expected, HudRules.LossArrows(changePerSecond));

        [TestCase(35.5f, -0.2f, -1)]
        [TestCase(35.5f, -0.8f, -2)]
        [TestCase(35.5f, 0.6f, 0)]  // com frio, mas se aquecendo
        [TestCase(38.5f, 0.2f, 1)]
        [TestCase(37f, -0.2f, 0)]   // ainda normal
        public void Setas_DaTemperatura(float body, float rate, int expected)
        {
            TemperatureSettings s = ScriptableObject.CreateInstance<TemperatureSettings>();
            Assert.AreEqual(expected, HudRules.TemperatureArrows(body, rate, s));
            Object.DestroyImmediate(s);
        }

        [Test]
        public void Municao_ComESemPente()
        {
            Assert.AreEqual("sem munição", HudRules.AmmoText(false, 0, 0, null));
            Assert.AreEqual("90 balas", HudRules.AmmoText(false, 0, 90, null));
            Assert.AreEqual("30 / 90  ·  Auto", HudRules.AmmoText(true, 30, 90, "Auto"));
            Assert.AreEqual("0 / 90", HudRules.AmmoText(true, 0, 90, null));
        }

        [Test]
        public void Tendencia_MedeAQuedaEEsquece()
        {
            TrendTracker trend = new TrendTracker();
            for (int i = 0; i <= 20; i++)
                trend.Add(i * 0.25f, 1f - i * 0.25f * 0.1f);
            Assert.AreEqual(-0.1f, trend.ChangePerSecond, 0.01f);
            for (int i = 21; i <= 40; i++)
                trend.Add(i * 0.25f, 0.5f);
            Assert.AreEqual(0f, trend.ChangePerSecond, 0.001f);
        }
    }
}
