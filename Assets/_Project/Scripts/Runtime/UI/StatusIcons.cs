using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Ícones de status. O nome do arquivo em Resources/IconesStatus é o nome daqui em minúsculas.
    /// A ordem é a ordem em que aparecem na tela. OssoQuebrado ainda não tem sistema (ícone guardado).
    /// </summary>
    public enum StatusKind : byte
    {
        Vida,
        Sangramento,
        OssoQuebrado,
        Infeccao,
        Intoxicacao,
        Fome,
        Sede,
        Stamina,
        Frio,
        Calor,
        Molhado,
        Peso,
    }

    /// <summary>Gravidade. Leve usa a cor própria do status, Moderada é laranja e Grave é vermelha e pulsa.</summary>
    public enum StatusSeverity : byte
    {
        Nenhuma,
        Leve,
        Moderada,
        Grave,
    }

    /// <summary>Um quadradinho na tela: o que é, quão grave e um texto curto opcional ("42%").</summary>
    public readonly struct StatusEntry
    {
        public readonly StatusKind Kind;
        public readonly StatusSeverity Severity;
        public readonly string Detail;

        public StatusEntry(StatusKind kind, StatusSeverity severity, string detail = null)
        {
            Kind = kind;
            Severity = severity;
            Detail = detail;
        }
    }

    /// <summary>
    /// Para sistemas novos mostrarem um ícone sem mexer na HUD: o componente do jogador implementa isto e
    /// adiciona seus status na lista. A HUD procura sozinha no jogador local.
    /// </summary>
    public interface IStatusSource
    {
        void GetStatuses(List<StatusEntry> list);
    }

    /// <summary>Regras de quando cada ícone aparece e com que cor, em C# puro (fácil de testar).</summary>
    public static class StatusRules
    {
        private static readonly Color Orange = new Color(1f, 0.55f, 0.15f);
        private static readonly Color Red = new Color(1f, 0.27f, 0.22f);

        /// <summary>Fome e sede: aviso na metade, laranja em 25% e vermelho em 10%.</summary>
        public static StatusSeverity Need(float current, float max) => Below(current, max, 0.5f, 0.25f, 0.1f);

        /// <summary>Vida: aviso na metade, laranja em 30% e vermelho em 15%.</summary>
        public static StatusSeverity Health(float current, float max) => Below(current, max, 0.5f, 0.3f, 0.15f);

        private static StatusSeverity Below(float current, float max, float mild, float moderate, float severe)
        {
            float f = max > 0f ? current / max : 1f;
            if (f <= severe) return StatusSeverity.Grave;
            if (f <= moderate) return StatusSeverity.Moderada;
            return f <= mild ? StatusSeverity.Leve : StatusSeverity.Nenhuma;
        }

        public static Color ColorOf(StatusKind kind, StatusSeverity severity)
        {
            if (severity == StatusSeverity.Grave) return Red;
            if (severity == StatusSeverity.Moderada) return Orange;
            switch (kind)
            {
                case StatusKind.Sangramento: return new Color(1f, 0.48f, 0.45f);
                case StatusKind.Infeccao: return new Color(0.55f, 0.9f, 0.35f);
                case StatusKind.Intoxicacao: return new Color(0.78f, 0.85f, 0.35f);
                case StatusKind.Frio: return new Color(0.56f, 0.8f, 1f);
                case StatusKind.Molhado: return new Color(0.4f, 0.68f, 1f);
                default: return new Color(1f, 0.83f, 0.3f);
            }
        }

        public static string NameOf(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.OssoQuebrado: return "Fratura";
                case StatusKind.Infeccao: return "Infecção";
                case StatusKind.Intoxicacao: return "Intoxicação";
                case StatusKind.Stamina: return "Exausto";
                default: return kind.ToString();
            }
        }

        /// <summary>Caminho do ícone para Resources.Load.</summary>
        public static string IconPath(StatusKind kind) => "IconesStatus/" + kind.ToString().ToLowerInvariant();
    }
}
