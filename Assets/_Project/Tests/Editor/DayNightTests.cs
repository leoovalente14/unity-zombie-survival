using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Persistence;
using ZombieSurvival.World;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos do ciclo de dia e noite (Sistema 9).</summary>
    public sealed class DayNightTests
    {
        private DayNightSettings _s;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<DayNightSettings>();
            _s.sunriseHour = 6f;
            _s.sunsetHour = 19f;     // 13 h de dia, 11 h de noite
            _s.dayRealMinutes = 20f;
            _s.nightRealMinutes = 8f;
            _s.twilightHours = 1.5f;
            _s.sunMaxElevation = 60f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_s);

        [Test]
        public void DiaDuraOsMinutosReaisDaFicha()
        {
            double t = DayNightLogic.Advance(6.0, 20 * 60, _s);
            Assert.AreEqual(19.0, t, 1e-6, "20 min reais levam do nascer ao pôr do sol");
        }

        [Test]
        public void NoiteDuraOsMinutosReaisDaFicha()
        {
            double t = DayNightLogic.Advance(19.0, 8 * 60, _s);
            Assert.AreEqual(30.0, t, 1e-6, "8 min reais levam do pôr do sol às 06:00 do dia seguinte");
            Assert.AreEqual(2, DayNightLogic.DayNumber(t));
        }

        [Test]
        public void PassoGrandeAtravessaAViradaNaVelocidadeCerta()
        {
            // 18:00 -> 19:00 leva 1/13 do dia (20 min) e o resto do passo corre na velocidade da noite.
            double dayPart = 20.0 * 60.0 / 13.0;
            double t = DayNightLogic.Advance(18.0, dayPart + 4 * 60, _s);
            Assert.AreEqual(19.0 + 5.5, t, 1e-6, "4 min de noite = metade das 11 h de noite");
        }

        [Test]
        public void CicloCompletoDuraDiaMaisNoite()
        {
            double t = DayNightLogic.Advance(7.0, 28 * 60, _s);
            Assert.AreEqual(31.0, t, 1e-6);
        }

        [Test]
        public void ClaridadeNoMeioDiaMeiaNoiteEPorDoSol()
        {
            Assert.AreEqual(1f, DayNightLogic.Daylight(12f, _s), 1e-4f);
            Assert.AreEqual(0f, DayNightLogic.Daylight(0f, _s), 1e-4f);
            Assert.AreEqual(0f, DayNightLogic.Daylight(23f, _s), 1e-4f);
            Assert.AreEqual(0.5f, DayNightLogic.Daylight(19f, _s), 1e-3f, "bem no pôr do sol é meio a meio");
            Assert.AreEqual(0.5f, DayNightLogic.Daylight(6f, _s), 1e-3f);
            Assert.AreEqual(1f, DayNightLogic.NightFactor(2f, _s), 1e-4f);
        }

        [Test]
        public void SolNasceSobeEDesce()
        {
            Assert.AreEqual(0f, DayNightLogic.SunElevation(6f, _s), 1e-3f);
            Assert.AreEqual(60f, DayNightLogic.SunElevation(12.5f, _s), 1e-3f, "ponto mais alto no meio do dia");
            Assert.Less(DayNightLogic.SunElevation(0f, _s), 0f, "abaixo do horizonte de madrugada");
            Assert.Greater(DayNightLogic.MoonElevation(0f, _s), 0f, "lua no céu de madrugada");
            Assert.Less(DayNightLogic.MoonElevation(12f, _s), 0f);
        }

        [Test]
        public void FasesDoDia()
        {
            Assert.AreEqual(DayPhase.Madrugada, DayNightLogic.Phase(3f, _s));
            Assert.AreEqual(DayPhase.Manha, DayNightLogic.Phase(8f, _s));
            Assert.AreEqual(DayPhase.Tarde, DayNightLogic.Phase(15f, _s));
            Assert.AreEqual(DayPhase.Noite, DayNightLogic.Phase(21f, _s));
        }

        [Test]
        public void RelogioFormatado()
        {
            Assert.AreEqual("Dia 1 · 07:00", DayNightLogic.FormatClock(7.0));
            Assert.AreEqual("Dia 2 · 06:05", DayNightLogic.FormatClock(24.0 + 6.0 + 5.0 / 60.0));
            Assert.AreEqual("Dia 3 · 00:00", DayNightLogic.FormatClock(48.0));
        }

        [Test]
        public void PularVaiParaAntesDaProximaVirada()
        {
            Assert.AreEqual(18.25, DayNightLogic.SkipToNextTransition(10.0, _s, 0.75f), 1e-6, "de dia: antes do pôr do sol");
            Assert.AreEqual(29.25, DayNightLogic.SkipToNextTransition(20.0, _s, 0.75f), 1e-6, "de noite: antes do amanhecer");
            Assert.AreEqual(29.25, DayNightLogic.SkipToNextTransition(18.5, _s, 0.75f), 1e-6, "já perto do pôr do sol: vai para o amanhecer");
        }

        [Test]
        public void ZumbiEnxergaMenosANoite()
        {
            Assert.AreEqual(1f, DayNightLogic.NightBlend(0.6f, 0f), 1e-5f);
            Assert.AreEqual(0.6f, DayNightLogic.NightBlend(0.6f, 1f), 1e-5f);
            Assert.AreEqual(0.8f, DayNightLogic.NightBlend(0.6f, 0.5f), 1e-5f);
        }

        [Test]
        public void SaveDoMundoGuardaAHora()
        {
            WorldSaveData data = new WorldSaveData { totalHours = 53.25 };
            WorldSaveData back = JsonUtility.FromJson<WorldSaveData>(JsonUtility.ToJson(data));
            Assert.AreEqual(53.25, back.totalHours, 1e-9);
            Assert.AreEqual(1, back.version);
        }
    }
}
