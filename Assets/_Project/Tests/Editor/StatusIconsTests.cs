using System;
using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Diseases;
using ZombieSurvival.UI;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes dos ícones de status: cores e se todo ícone existe.</summary>
    public sealed class StatusIconsTests
    {
        [Test]
        public void TodoStatus_TemIcone()
        {
            foreach (StatusKind kind in Enum.GetValues(typeof(StatusKind)))
                Assert.IsNotNull(Resources.Load<Sprite>(StatusRules.IconPath(kind)), $"falta o ícone de {kind}");
        }

        [Test]
        public void Grave_TemAMesmaCorEmTodos()
        {
            Color red = StatusRules.ColorOf(StatusKind.Fome, StatusSeverity.Grave);
            foreach (StatusKind kind in Enum.GetValues(typeof(StatusKind)))
            {
                Assert.AreEqual(red, StatusRules.ColorOf(kind, StatusSeverity.Grave));
                Assert.AreNotEqual(red, StatusRules.ColorOf(kind, StatusSeverity.Leve));
            }
        }

        [Test]
        public void EstagiosDaInfeccao_BatemComAGravidade()
        {
            // A HUD converte um no outro direto.
            foreach (InfectionStage stage in Enum.GetValues(typeof(InfectionStage)))
                Assert.AreEqual(stage.ToString(), ((StatusSeverity)stage).ToString());
        }
    }
}
