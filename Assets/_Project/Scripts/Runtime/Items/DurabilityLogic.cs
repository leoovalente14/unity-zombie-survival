using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// Durabilidade das armas em C# puro (Sistema 16). O item guarda o DESGASTE, de 0 (nova) a 1 (quebrada):
    /// assim itens de saves antigos, sem esse número, contam como novos.
    /// Acima da metade a arma funciona como nova; abaixo bate mais fraco, erra mais e trava; em zero para de funcionar.
    /// </summary>
    public static class DurabilityLogic
    {
        /// <summary>Estado a partir do qual a arma começa a piorar.</summary>
        public const float WornAt = 0.5f;
        /// <summary>Estado a partir do qual a arma de fogo pode travar.</summary>
        public const float JamsAt = 0.4f;
        public const float UnjamSeconds = 1.6f;

        private const float WorstDamage = 0.6f;
        private const float WorstSpread = 2.5f;
        private const float WorstJamChance = 0.1f;
        private const float LootMinWear = 0.1f;
        private const float LootMaxWear = 0.6f;

        /// <summary>1 = nova, 0 = quebrada.</summary>
        public static float Condition(ItemInstance item) => item == null || !item.Definition.HasDurability ? 1f : Mathf.Clamp01(1f - item.Wear);

        public static bool IsBroken(ItemInstance item) => Condition(item) <= 0.0001f;

        /// <summary>Gasta a arma em "uses" usos (golpes que acertam ou tiros).</summary>
        public static void Use(ItemInstance item, float uses = 1f)
        {
            if (item != null && item.Definition.HasDurability)
                item.Wear = Mathf.Clamp01(item.Wear + uses / item.Definition.durability);
        }

        public static float DamageMultiplier(float condition) => Mathf.Lerp(WorstDamage, 1f, condition / WornAt);
        public static float SpreadMultiplier(float condition) => Mathf.Lerp(WorstSpread, 1f, condition / WornAt);
        /// <summary>Chance de travar a cada tiro.</summary>
        public static float JamChance(float condition) => Mathf.Lerp(WorstJamChance, 0f, condition / JamsAt);

        /// <summary>Desgaste de um item achado no mundo: armas já vêm usadas.</summary>
        public static float LootWear(ItemDefinition def, float random01) =>
            def != null && def.HasDurability ? Mathf.Lerp(LootMinWear, LootMaxWear, random01) : 0f;

        public static string Describe(float condition) =>
            condition <= 0.0001f ? "quebrada" : condition < 0.2f ? "péssima" : condition < WornAt ? "gasta" : condition < 0.9f ? "boa" : "nova";
    }
}
