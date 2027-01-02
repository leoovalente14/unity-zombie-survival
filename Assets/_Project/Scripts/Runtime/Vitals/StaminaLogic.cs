using UnityEngine;

namespace ZombieSurvival.Vitals
{
    /// <summary>
    /// Estado da stamina. Fica dentro do estado do movimento (MotorState), porque correr e pular
    /// dependem dela e o cliente precisa prever isso igualzinho ao servidor.
    /// </summary>
    public struct StaminaState
    {
        public float Current;
        /// <summary>Zerou a stamina e ainda não recuperou o suficiente para correr de novo.</summary>
        public bool Exhausted;
        /// <summary>Segundos que faltam para começar a recuperar.</summary>
        public float RegenDelay;
        /// <summary>Stamina máxima a mais, vinda do Fôlego (Sistema 15).</summary>
        public float MaxBonus;
    }

    /// <summary>
    /// Regras da stamina em C# puro (sem Unity Components, sem rede), fácil de testar.
    /// Se as configurações forem null, a stamina é infinita (útil em testes e cenas antigas).
    /// </summary>
    public static class StaminaLogic
    {
        public static StaminaState Full(StaminaSettings settings, float maxBonus = 0f)
        {
            return new StaminaState { Current = settings != null ? settings.maxStamina + maxBonus : 0f, MaxBonus = maxBonus };
        }

        public static float Max(in StaminaState state, StaminaSettings settings) => settings.maxStamina + state.MaxBonus;

        public static bool CanRun(in StaminaState state, StaminaSettings settings)
        {
            return settings == null || (!state.Exhausted && state.Current > 0f);
        }

        public static bool CanJump(in StaminaState state, StaminaSettings settings)
        {
            return settings == null || state.Current >= settings.jumpCost;
        }

        /// <summary>Gasta stamina (ex.: pulo). Zerar deixa o jogador exausto.</summary>
        public static void Spend(ref StaminaState state, float amount, StaminaSettings settings)
        {
            if (settings == null || amount <= 0f)
                return;

            state.Current = Mathf.Max(0f, state.Current - amount);
            state.RegenDelay = settings.regenDelay;
            if (state.Current <= 0f)
                state.Exhausted = true;
        }

        /// <summary>Um passo da simulação: correndo gasta, parado/andando recupera (depois da espera).</summary>
        /// <param name="costMultiplier">Multiplica o gasto da corrida (ex.: carregando peso).</param>
        public static void Tick(ref StaminaState state, bool running, StaminaSettings settings, float deltaTime, float costMultiplier = 1f)
        {
            if (settings == null)
                return;

            if (running)
            {
                Spend(ref state, settings.runCostPerSecond * costMultiplier * deltaTime, settings);
            }
            else if (state.RegenDelay > 0f)
            {
                state.RegenDelay = Mathf.Max(0f, state.RegenDelay - deltaTime);
            }
            else
            {
                state.Current = Mathf.Min(Max(state, settings), state.Current + settings.regenPerSecond * deltaTime);
            }

            if (state.Exhausted && state.Current >= Mathf.Min(settings.recoverFromExhaustionAt, settings.maxStamina))
                state.Exhausted = false;
        }

        /// <summary>De 0 a 1, para barras de HUD.</summary>
        public static float Normalized(in StaminaState state, StaminaSettings settings)
        {
            return settings == null || settings.maxStamina <= 0f ? 1f : Mathf.Clamp01(state.Current / Max(state, settings));
        }
    }
}
