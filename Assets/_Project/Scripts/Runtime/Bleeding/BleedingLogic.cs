using UnityEngine;

namespace ZombieSurvival.Bleeding
{
    public enum BleedingStage : byte
    {
        Nenhum,
        Leve,
        Grave,
    }

    /// <summary>
    /// Regras do sangramento (0 a 100%) em C# puro (sem Unity Components, sem rede), fácil de testar.
    /// Os sorteios recebem o número sorteado (0 a 1) de fora, para os testes controlarem.
    /// </summary>
    public static class BleedingLogic
    {
        public static BleedingStage Stage(float bleeding, BleedingSettings s)
        {
            if (bleeding <= 0f) return BleedingStage.Nenhum;
            return bleeding >= s.severeAt ? BleedingStage.Grave : BleedingStage.Leve;
        }

        /// <summary>Um passo da simulação: o leve diminui sozinho. Devolve a vida perdida neste passo.</summary>
        public static float Tick(ref float bleeding, BleedingSettings s, float deltaTime)
        {
            BleedingStage stage = Stage(bleeding, s);
            if (deltaTime <= 0f || stage == BleedingStage.Nenhum)
                return 0f;
            if (stage == BleedingStage.Grave)
                return s.severeDamagePerSecond * deltaTime;
            bleeding = Mathf.Max(0f, bleeding - s.clotPerMinute / 60f * deltaTime);
            return s.lightDamagePerSecond * deltaTime;
        }

        /// <summary>Golpe: com a chance dada, abre ou piora o sangramento. Devolve true se feriu.</summary>
        /// <param name="roll">Número sorteado entre 0 e 1.</param>
        public static bool Hit(ref float bleeding, float chance, float amount, float roll)
        {
            if (amount <= 0f || chance <= 0f || roll >= chance)
                return false;
            bleeding = Mathf.Min(BleedingSettings.Max, bleeding + amount);
            return true;
        }
    }
}
