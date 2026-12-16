using System;
using UnityEngine;

namespace ZombieSurvival.Character
{
    public enum BodyType : byte { Masculino = 0, Feminino = 1 }

    /// <summary>
    /// A aparência escolhida na tela de criação. São só números (índices), para caber num único int na rede
    /// e num JSON pequeno no save. O que cada número significa (qual modelo, qual cor) fica no AppearanceCatalog
    /// e nas paletas abaixo.
    ///
    /// Cabelo e barba: 0 = nenhum, 1..5 = os 5 estilos.
    /// </summary>
    [Serializable]
    public struct CharacterAppearance : IEquatable<CharacterAppearance>
    {
        public const int StyleCount = 5;
        public const int Version = 1;

        public BodyType body;
        public int hair;
        public int beard;
        public int skinColor;
        public int hairColor;

        public static CharacterAppearance Default => new CharacterAppearance
        {
            body = BodyType.Masculino,
            hair = 1,
            beard = 0,
            skinColor = 2,
            hairColor = 1,
        };

        /// <summary>Barba só no corpo masculino.</summary>
        public bool AllowsBeard => body == BodyType.Masculino;

        /// <summary>Corrige valores fora da faixa (ex.: save editado à mão ou cliente trapaceando).</summary>
        public CharacterAppearance Sanitized()
        {
            CharacterAppearance a = this;
            if (a.body != BodyType.Masculino && a.body != BodyType.Feminino)
                a.body = BodyType.Masculino;
            a.hair = Mathf.Clamp(a.hair, 0, StyleCount);
            a.beard = a.AllowsBeard ? Mathf.Clamp(a.beard, 0, StyleCount) : 0;
            a.skinColor = Mathf.Clamp(a.skinColor, 0, AppearancePalette.SkinColors.Length - 1);
            a.hairColor = Mathf.Clamp(a.hairColor, 0, AppearancePalette.HairColors.Length - 1);
            return a;
        }

        // ------------------------------------------------------------------ Rede (um int só)

        // Bits: corpo 0-1 | cabelo 2-5 | barba 6-9 | pele 10-14 | cor do cabelo 15-19 | bit 20 = "tem valor"
        private const int HasValueBit = 1 << 20;

        public int Pack()
        {
            CharacterAppearance a = Sanitized();
            return HasValueBit
                   | ((int)a.body & 0x3)
                   | ((a.hair & 0xF) << 2)
                   | ((a.beard & 0xF) << 6)
                   | ((a.skinColor & 0x1F) << 10)
                   | ((a.hairColor & 0x1F) << 15);
        }

        /// <summary>false se o número não tem aparência (ex.: o valor inicial -1 antes do jogador escolher).</summary>
        public static bool TryUnpack(int packed, out CharacterAppearance appearance)
        {
            appearance = Default;
            if (packed < 0 || (packed & HasValueBit) == 0)
                return false;

            appearance = new CharacterAppearance
            {
                body = (BodyType)(packed & 0x3),
                hair = (packed >> 2) & 0xF,
                beard = (packed >> 6) & 0xF,
                skinColor = (packed >> 10) & 0x1F,
                hairColor = (packed >> 15) & 0x1F,
            }.Sanitized();
            return true;
        }

        // ------------------------------------------------------------------ Tela de criação

        /// <summary>Anda para o próximo/anterior valor (dá a volta no fim da lista).</summary>
        public static int Cycle(int value, int count, int step)
        {
            if (count <= 0)
                return 0;
            return ((value + step) % count + count) % count;
        }

        public static CharacterAppearance Random(System.Random rng)
        {
            CharacterAppearance a = new CharacterAppearance
            {
                body = rng.Next(2) == 0 ? BodyType.Masculino : BodyType.Feminino,
                hair = rng.Next(StyleCount + 1),
                skinColor = rng.Next(AppearancePalette.SkinColors.Length),
                hairColor = rng.Next(AppearancePalette.HairColors.Length),
            };
            a.beard = a.AllowsBeard ? rng.Next(StyleCount + 1) : 0;
            return a.Sanitized();
        }

        public bool Equals(CharacterAppearance other) => Pack() == other.Pack();
        public override bool Equals(object obj) => obj is CharacterAppearance other && Equals(other);
        public override int GetHashCode() => Pack();

        public override string ToString() =>
            $"{body}, cabelo {hair}, barba {beard}, pele {skinColor}, cor do cabelo {hairColor}";
    }

    /// <summary>Cores definidas por código (pedido do Leo): mudar aqui muda no jogo todo.</summary>
    public static class AppearancePalette
    {
        public static readonly Color[] SkinColors =
        {
            new Color(1.00f, 0.87f, 0.77f),
            new Color(0.96f, 0.78f, 0.64f),
            new Color(0.87f, 0.67f, 0.51f),
            new Color(0.73f, 0.53f, 0.38f),
            new Color(0.55f, 0.38f, 0.26f),
            new Color(0.38f, 0.26f, 0.18f),
        };

        public static readonly string[] SkinNames = { "Muito clara", "Clara", "Média", "Morena", "Escura", "Muito escura" };

        public static readonly Color[] HairColors =
        {
            new Color(0.08f, 0.07f, 0.07f),
            new Color(0.25f, 0.16f, 0.10f),
            new Color(0.45f, 0.30f, 0.18f),
            new Color(0.66f, 0.50f, 0.32f),
            new Color(0.90f, 0.76f, 0.47f),
            new Color(0.70f, 0.30f, 0.13f),
            new Color(0.55f, 0.55f, 0.55f),
            new Color(0.92f, 0.92f, 0.90f),
        };

        public static readonly string[] HairColorNames = { "Preto", "Castanho escuro", "Castanho", "Castanho claro", "Loiro", "Ruivo", "Grisalho", "Branco" };

        public static Color Skin(int index) => SkinColors[Mathf.Clamp(index, 0, SkinColors.Length - 1)];
        public static Color Hair(int index) => HairColors[Mathf.Clamp(index, 0, HairColors.Length - 1)];
    }
}
