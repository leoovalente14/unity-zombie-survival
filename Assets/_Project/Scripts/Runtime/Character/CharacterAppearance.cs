using System;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// O personagem escolhido na tela de seleção: só o número dele na lista do AppearanceCatalog.
    /// Personagens são fixos (modelo completo, com cabelo e roupa); não há mais cabelo/barba/pele separados.
    /// Cabe num único int na rede e num JSON pequeno no save.
    /// </summary>
    [Serializable]
    public struct CharacterAppearance : IEquatable<CharacterAppearance>
    {
        public const int Version = 2;
        /// <summary>Limite do número na rede (16 bits).</summary>
        public const int MaxCharacters = 1 << 16;

        /// <summary>Posição do personagem na lista do catálogo (0 = o primeiro).</summary>
        public int character;

        public static CharacterAppearance Default => new CharacterAppearance { character = 0 };

        public CharacterAppearance(int character) => this.character = character;

        /// <summary>Corrige valores fora da faixa (ex.: save editado à mão ou cliente trapaceando).</summary>
        public CharacterAppearance Sanitized() =>
            new CharacterAppearance(Mathf.Clamp(character, 0, MaxCharacters - 1));

        /// <summary>Corrige para um personagem que existe no catálogo (count = quantos existem).</summary>
        public CharacterAppearance Sanitized(int count) =>
            new CharacterAppearance(count <= 0 ? 0 : Mathf.Clamp(character, 0, count - 1));

        // ------------------------------------------------------------------ Rede (um int só)

        // Bits: personagem 0-15 | bit 20 = "tem valor"
        private const int HasValueBit = 1 << 20;

        public int Pack() => HasValueBit | (Sanitized().character & 0xFFFF);

        /// <summary>false se o número não tem personagem (ex.: o valor inicial -1 antes do jogador escolher).</summary>
        public static bool TryUnpack(int packed, out CharacterAppearance appearance)
        {
            appearance = Default;
            if (packed < 0 || (packed & HasValueBit) == 0)
                return false;
            appearance = new CharacterAppearance(packed & 0xFFFF);
            return true;
        }

        /// <summary>Anda para o próximo/anterior valor (dá a volta no fim da lista).</summary>
        public static int Cycle(int value, int count, int step)
        {
            if (count <= 0)
                return 0;
            return ((value + step) % count + count) % count;
        }

        public bool Equals(CharacterAppearance other) => Pack() == other.Pack();
        public override bool Equals(object obj) => obj is CharacterAppearance other && Equals(other);
        public override int GetHashCode() => Pack();
        public override string ToString() => $"personagem {character}";
    }
}
