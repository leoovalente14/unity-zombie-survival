using UnityEngine;

namespace ZombieSurvival.Progression
{
    /// <summary>Onde se gastam pontos. A ordem é usada no save: só acrescente no fim (cabem 8).</summary>
    public enum Perk : byte
    {
        Vitalidade,
        Folego,
        Forca,
        Mira,
        Artesanato,
        Cozinha,
    }

    /// <summary>
    /// Regras de XP, níveis e pontos em C# puro, fácil de testar.
    /// Guarda-se só o XP total e os pontos gastos (4 bits por Perk, num int); o nível sai da conta.
    /// </summary>
    public static class ProgressionLogic
    {
        public const int PerkCount = 6;
        private const int BitsPerPerk = 4;
        private const int PerkMask = (1 << BitsPerPerk) - 1;

        /// <summary>XP para passar deste nível ao seguinte.</summary>
        public static float XpToNext(int level, ProgressionSettings s) => s.firstLevelXp + s.extraXpPerLevel * (level - 1);

        /// <summary>XP total necessário para chegar ao nível.</summary>
        public static float TotalXpFor(int level, ProgressionSettings s)
        {
            float total = 0f;
            for (int i = 1; i < level; i++)
                total += XpToNext(i, s);
            return total;
        }

        public static int LevelAt(float totalXp, ProgressionSettings s)
        {
            int level = 1;
            while (level < s.maxLevel && totalXp >= TotalXpFor(level + 1, s))
                level++;
            return level;
        }

        /// <summary>Soma XP sem passar do nível máximo.</summary>
        public static float AddXp(float totalXp, float amount, ProgressionSettings s) =>
            Mathf.Min(totalXp + Mathf.Max(0f, amount), TotalXpFor(s.maxLevel, s));

        /// <summary>
        /// XP total depois de morrer. A perda é no NÍVEL (contando a fração já andada), não no XP:
        /// como níveis altos custam mais, perder 60% do XP tiraria bem menos que 60% do nível.
        /// Ex.: nível 11 = 10 níveis ganhos; fica com 4 = nível 5.
        /// </summary>
        public static float AfterDeath(float totalXp, ProgressionSettings s)
        {
            int level = LevelAt(totalXp, s);
            float gained = level - 1 + Mathf.Clamp01((totalXp - TotalXpFor(level, s)) / XpToNext(level, s));
            float kept = gained * (1f - s.deathLevelLoss) + 0.0001f; // folga: 10 x 0,4 não pode virar 3,9999
            int whole = Mathf.FloorToInt(kept);
            return Mathf.Min(totalXp, TotalXpFor(whole + 1, s) + (kept - whole) * XpToNext(whole + 1, s));
        }

        // ------------------------------------------------------------------ Pontos

        public static int RankOf(int spent, Perk perk) => (spent >> ((int)perk * BitsPerPerk)) & PerkMask;

        public static int PointsSpent(int spent)
        {
            int total = 0;
            for (int i = 0; i < PerkCount; i++)
                total += RankOf(spent, (Perk)i);
            return total;
        }

        /// <summary>Pontos livres: 1 por nível acima do primeiro, menos os gastos.</summary>
        public static int PointsFree(int level, int spent) => level - 1 - PointsSpent(spent);

        public static bool CanSpend(int level, int spent, Perk perk, ProgressionSettings s) =>
            (int)perk < PerkCount && PointsFree(level, spent) > 0 && RankOf(spent, perk) < s.maxRank;

        /// <summary>Põe um ponto. Se não puder, devolve igual.</summary>
        public static int Spend(int level, int spent, Perk perk, ProgressionSettings s) =>
            CanSpend(level, spent, perk, s) ? spent + (1 << ((int)perk * BitsPerPerk)) : spent;

        /// <summary>Gastou mais do que o nível permite (morreu e caiu de nível): os pontos voltam todos, para redistribuir.</summary>
        public static int Validate(int level, int spent) => PointsFree(level, spent) < 0 ? 0 : spent;
    }
}
