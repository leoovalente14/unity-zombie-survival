using UnityEngine;

namespace ZombieSurvival.Bleeding
{
    /// <summary>Ferimento de um jogador. Quem guarda o valor oficial é o servidor.</summary>
    public struct BleedingState
    {
        /// <summary>Sangramento, 0 a 100%. 0 com bandagem = estancado.</summary>
        public float Bleeding;
        /// <summary>Há uma bandagem no ferimento.</summary>
        public bool Bandaged;
        /// <summary>Segundos que faltam para a bandagem ficar suja (0 = suja).</summary>
        public float CleanLeft;
        /// <summary>Segundos que faltam para o ferimento fechar (só conta com bandagem).</summary>
        public float HealLeft;
        /// <summary>Segundos com a bandagem suja desde o último sorteio de infecção.</summary>
        public float DirtyTimer;

        public bool HasWound => Bandaged || Bleeding > 0f;
        public bool IsDirty => Bandaged && CleanLeft <= 0f;
    }

    public enum BleedingStage : byte
    {
        Nenhum,
        Leve,
        Grave,
    }

    public enum BandageStatus : byte
    {
        Nenhuma,
        Limpa,
        Suja,
    }

    /// <summary>O que aconteceu num passo da simulação.</summary>
    public struct BleedingTickResult
    {
        /// <summary>Vida perdida neste passo.</summary>
        public float Damage;
        /// <summary>Quantos sorteios de infecção fazer (bandagem suja no ferimento).</summary>
        public int InfectionRolls;
        /// <summary>O ferimento fechou e a bandagem (suja) saiu.</summary>
        public bool Healed;
    }

    /// <summary>
    /// Regras do sangramento em C# puro (sem Unity Components, sem rede), fácil de testar.
    /// Os sorteios recebem o número sorteado (0 a 1) de fora, para os testes controlarem.
    /// </summary>
    public static class BleedingLogic
    {
        public static BleedingStage Stage(float bleeding, BleedingSettings s)
        {
            if (bleeding <= 0f) return BleedingStage.Nenhum;
            return bleeding >= s.severeAt ? BleedingStage.Grave : BleedingStage.Leve;
        }

        public static BandageStatus Bandage(in BleedingState state)
        {
            if (!state.Bandaged) return BandageStatus.Nenhuma;
            return state.IsDirty ? BandageStatus.Suja : BandageStatus.Limpa;
        }

        /// <summary>Um passo da simulação: sangrar, estancar sozinho (leve), sujar a bandagem e fechar o ferimento.</summary>
        public static BleedingTickResult Tick(ref BleedingState state, BleedingSettings s, float deltaTime)
        {
            BleedingTickResult result = default;
            if (deltaTime <= 0f || !state.HasWound)
                return result;

            if (!state.Bandaged)
            {
                BleedingStage stage = Stage(state.Bleeding, s);
                result.Damage = (stage == BleedingStage.Grave ? s.severeDamagePerSecond : s.lightDamagePerSecond) * deltaTime;
                if (stage == BleedingStage.Leve)
                    state.Bleeding = Mathf.Max(0f, state.Bleeding - s.clotPerMinute / 60f * deltaTime);
                return result;
            }

            // Só conta o tempo até o ferimento fechar.
            float step = Mathf.Min(deltaTime, state.HealLeft);
            float dirty = Mathf.Max(0f, step - state.CleanLeft);
            state.CleanLeft = Mathf.Max(0f, state.CleanLeft - step);
            state.HealLeft -= step;

            state.DirtyTimer += dirty;
            while (state.DirtyTimer >= s.dirtyCheckSeconds)
            {
                state.DirtyTimer -= s.dirtyCheckSeconds;
                result.InfectionRolls++;
            }

            if (state.HealLeft <= 0f)
            {
                state = default;
                result.Healed = true;
            }
            return result;
        }

        /// <summary>
        /// Golpe: com a chance dada, abre (ou piora) o ferimento. Se havia bandagem, ela sai. Devolve true se feriu.
        /// </summary>
        /// <param name="roll">Número sorteado entre 0 e 1.</param>
        public static bool Hit(ref BleedingState state, float chance, float amount, float roll, out bool bandageLost)
        {
            bandageLost = false;
            if (amount <= 0f || chance <= 0f || roll >= chance)
                return false;
            bandageLost = state.Bandaged;
            state = new BleedingState { Bleeding = Mathf.Min(BleedingSettings.Max, state.Bleeding + amount) };
            return true;
        }

        /// <summary>Dá para colocar? Precisa de ferimento, e só vale trocar uma suja por uma limpa.</summary>
        public static bool CanBandage(in BleedingState state, bool clean) =>
            state.HasWound && (!state.Bandaged || (clean && state.IsDirty));

        /// <summary>
        /// Coloca a bandagem: estanca na hora. Trocar a bandagem não recomeça a cicatrização.
        /// </summary>
        /// <param name="returnedOld">Havia uma bandagem suja no lugar (ela volta para o jogador).</param>
        public static bool ApplyBandage(ref BleedingState state, BleedingSettings s, bool clean, out bool returnedOld)
        {
            returnedOld = false;
            if (!CanBandage(state, clean))
                return false;
            returnedOld = state.Bandaged;
            if (!state.Bandaged)
                state.HealLeft = s.healSeconds;
            state.Bleeding = 0f;
            state.Bandaged = true;
            state.CleanLeft = clean ? s.cleanSeconds : 0f;
            state.DirtyTimer = 0f;
            return true;
        }

        /// <summary>Kit médico: fecha o ferimento de vez. Devolve true se havia bandagem (ela volta suja).</summary>
        public static bool CloseWound(ref BleedingState state)
        {
            bool had = state.Bandaged;
            state = default;
            return had;
        }
    }
}
