using UnityEngine;

namespace ZombieSurvival.Diseases
{
    /// <summary>Estado das doenças de um jogador. Quem guarda o valor oficial é o servidor.</summary>
    public struct DiseaseState
    {
        /// <summary>Infecção de zumbi, 0 a 100%.</summary>
        public float Infection;
        /// <summary>Intoxicação (comida estragada, água suja), 0 a 100%.</summary>
        public float Poison;
        /// <summary>Segundos em que a infecção fica parada por causa de um antibiótico.</summary>
        public float InfectionHold;
    }

    public enum InfectionStage : byte
    {
        Nenhuma,
        Leve,
        Moderada,
        Grave,
    }

    public enum PoisonStage : byte
    {
        Nenhuma,
        Leve,
        Grave,
    }

    /// <summary>O que as doenças fazem com vida/fome/sede neste momento.</summary>
    public struct DiseaseEffects
    {
        public float HungerMultiplier;
        public float ThirstMultiplier;
        public bool BlocksRegen;
        public float DamagePerSecond;

        public static DiseaseEffects None => new DiseaseEffects { HungerMultiplier = 1f, ThirstMultiplier = 1f };
    }

    /// <summary>
    /// Regras das doenças em C# puro (sem Unity Components, sem rede), fácil de testar.
    /// Os sorteios (chance de infectar/intoxicar) recebem o número sorteado (0 a 1) de fora, para os testes controlarem.
    /// </summary>
    public static class DiseaseLogic
    {
        // ------------------------------------------------------------------ Estágios

        public static InfectionStage Stage(float infection, DiseaseSettings s)
        {
            if (infection <= 0f) return InfectionStage.Nenhuma;
            if (infection >= s.infectionSevereAt) return InfectionStage.Grave;
            if (infection >= s.infectionModerateAt) return InfectionStage.Moderada;
            return InfectionStage.Leve;
        }

        public static PoisonStage PoisonStageOf(float poison, DiseaseSettings s)
        {
            if (poison <= 0f) return PoisonStage.Nenhuma;
            return poison >= s.poisonSevereAt ? PoisonStage.Grave : PoisonStage.Leve;
        }

        public static string StageName(InfectionStage stage)
        {
            switch (stage)
            {
                case InfectionStage.Leve: return "leve";
                case InfectionStage.Moderada: return "moderada";
                case InfectionStage.Grave: return "GRAVE";
                default: return "nenhuma";
            }
        }

        public static string StageName(PoisonStage stage)
        {
            switch (stage)
            {
                case PoisonStage.Leve: return "leve";
                case PoisonStage.Grave: return "GRAVE";
                default: return "nenhuma";
            }
        }

        // ------------------------------------------------------------------ Tempo

        /// <summary>
        /// Um passo da simulação: a infecção cresce (se não estiver segurada por antibiótico)
        /// e a intoxicação diminui sozinha.
        /// </summary>
        public static void Tick(ref DiseaseState state, DiseaseSettings s, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            if (state.Infection > 0f)
            {
                float growing = deltaTime;
                if (state.InfectionHold > 0f)
                {
                    float held = Mathf.Min(state.InfectionHold, deltaTime);
                    state.InfectionHold -= held;
                    growing -= held;
                }
                state.Infection = Mathf.Min(DiseaseSettings.Max, state.Infection + s.infectionGrowthPerMinute / 60f * growing);
            }
            else
            {
                state.InfectionHold = Mathf.Max(0f, state.InfectionHold - deltaTime);
            }

            if (state.Poison > 0f)
                state.Poison = Mathf.Max(0f, state.Poison - s.poisonRecoveryPerMinute / 60f * deltaTime);
        }

        /// <summary>O que as doenças fazem agora (fome/sede mais rápidas, sem regenerar, dano).</summary>
        public static DiseaseEffects Effects(in DiseaseState state, DiseaseSettings s)
        {
            DiseaseEffects e = DiseaseEffects.None;

            InfectionStage inf = Stage(state.Infection, s);
            if (inf >= InfectionStage.Moderada)
                e.BlocksRegen = true;
            if (inf == InfectionStage.Grave)
            {
                float span = Mathf.Max(0.001f, DiseaseSettings.Max - s.infectionSevereAt);
                float t = Mathf.Clamp01((state.Infection - s.infectionSevereAt) / span);
                e.DamagePerSecond += Mathf.Lerp(s.infectionDamagePerSecond, s.infectionMaxDamagePerSecond, t);
            }

            PoisonStage poison = PoisonStageOf(state.Poison, s);
            if (poison != PoisonStage.Nenhuma)
            {
                e.BlocksRegen = true;
                e.HungerMultiplier *= s.poisonHungerMultiplier;
                e.ThirstMultiplier *= s.poisonThirstMultiplier;
            }
            if (poison == PoisonStage.Grave)
                e.DamagePerSecond += s.poisonDamagePerSecond;

            return e;
        }

        // ------------------------------------------------------------------ Eventos

        /// <summary>Golpe de zumbi: com a chance dada, aumenta a infecção. Devolve true se infectou.</summary>
        /// <param name="roll">Número sorteado entre 0 e 1.</param>
        public static bool Bite(ref DiseaseState state, float chance, float amount, float roll)
        {
            if (amount <= 0f || chance <= 0f || roll >= chance)
                return false;
            state.Infection = Mathf.Min(DiseaseSettings.Max, state.Infection + amount);
            return true;
        }

        /// <summary>
        /// Consumiu um item: primeiro os remédios agem (antibiótico, carvão ativado);
        /// depois, se o item for estragado/sujo, sorteia a intoxicação. Devolve true se intoxicou.
        /// </summary>
        public static bool Consume(ref DiseaseState state, DiseaseSettings s, float cureInfection, float curePoison,
            float poisonChance, float poisonAmount, float roll)
        {
            if (cureInfection > 0f)
            {
                state.Infection = Mathf.Max(0f, state.Infection - cureInfection);
                state.InfectionHold = Mathf.Max(state.InfectionHold, s.antibioticHoldMinutes * 60f);
            }
            if (curePoison > 0f)
                state.Poison = Mathf.Max(0f, state.Poison - curePoison);

            if (poisonAmount <= 0f || poisonChance <= 0f || roll >= poisonChance)
                return false;
            state.Poison = Mathf.Min(DiseaseSettings.Max, state.Poison + poisonAmount);
            return true;
        }
    }
}
