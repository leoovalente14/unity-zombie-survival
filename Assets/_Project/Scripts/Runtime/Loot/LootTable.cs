using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Loot
{
    /// <summary>
    /// Tabela de loot de um tipo de lugar (cidade, hospital, militar...). Dados, não lógica: Data/Loot/*.asset.
    /// Cada linha tem um "peso de sorteio": peso 4 sai 4x mais que peso 1.
    /// </summary>
    [CreateAssetMenu(fileName = "LootTable", menuName = "Zombie Survival/Loot Table")]
    public sealed class LootTable : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public ItemDefinition item;
            [Min(0f)] public float chance;
            [Min(1)] public int minCount;
            [Min(1)] public int maxCount;
        }

        public List<Entry> entries = new List<Entry>();

        /// <summary>Sorteia um item e a quantidade. Devolve false se a tabela estiver vazia.</summary>
        public bool Roll(out ItemDefinition item, out int count)
        {
            item = null;
            count = 0;
            float[] weights = new float[entries.Count];
            for (int i = 0; i < entries.Count; i++)
                weights[i] = entries[i].item != null ? entries[i].chance : 0f;

            int index = LootLogic.PickIndex(weights, UnityEngine.Random.value);
            if (index < 0)
                return false;

            Entry e = entries[index];
            item = e.item;
            count = LootLogic.PickCount(e.minCount, e.maxCount, UnityEngine.Random.value);
            return true;
        }
    }

    /// <summary>Regras do sorteio em C# puro (testável).</summary>
    public static class LootLogic
    {
        /// <summary>Escolhe um índice proporcional aos pesos. random01 entre 0 e 1. -1 se não houver peso.</summary>
        public static int PickIndex(IReadOnlyList<float> weights, float random01)
        {
            float total = 0f;
            foreach (float w in weights)
                total += Mathf.Max(0f, w);
            if (total <= 0f)
                return -1;

            float roll = Mathf.Clamp01(random01) * total;
            int last = -1;
            for (int i = 0; i < weights.Count; i++)
            {
                float w = Mathf.Max(0f, weights[i]);
                if (w <= 0f)
                    continue;
                last = i;
                if (roll < w)
                    return i;
                roll -= w;
            }
            return last;
        }

        public static int PickCount(int min, int max, float random01)
        {
            min = Mathf.Max(1, min);
            max = Mathf.Max(min, max);
            return Mathf.Min(max, min + Mathf.FloorToInt(Mathf.Clamp01(random01) * (max - min + 1)));
        }
    }
}
