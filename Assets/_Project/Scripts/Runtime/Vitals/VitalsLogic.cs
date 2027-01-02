using UnityEngine;

namespace ZombieSurvival.Vitals
{
    /// <summary>Estado de vida, fome e sede. Quem guarda o valor oficial é o servidor.</summary>
    public struct VitalsState
    {
        public float Health;
        public float Hunger;
        public float Thirst;
        /// <summary>Segundos que faltam para a vida voltar a regenerar (depois de levar dano).</summary>
        public float RegenDelay;
        /// <summary>Vida máxima a mais, vinda da Vitalidade (Sistema 15).</summary>
        public float MaxHealthBonus;
    }

    /// <summary>
    /// Regras de vida, fome e sede em C# puro (sem Unity Components, sem rede), fácil de testar.
    /// </summary>
    public static class VitalsLogic
    {
        /// <summary>Estado inicial: tudo cheio.</summary>
        public static VitalsState Full(VitalsSettings settings, float maxHealthBonus = 0f)
        {
            return new VitalsState
            {
                Health = settings.maxHealth + maxHealthBonus,
                MaxHealthBonus = maxHealthBonus,
                Hunger = settings.maxHunger,
                Thirst = settings.maxThirst,
            };
        }

        public static float MaxHealth(in VitalsState state, VitalsSettings settings) => settings.maxHealth + state.MaxHealthBonus;

        /// <summary>Muda a vida máxima. O que ela ganhar já vem cheio; se diminuir, a vida é cortada no novo limite.</summary>
        public static void SetMaxHealthBonus(ref VitalsState state, VitalsSettings settings, float bonus)
        {
            float gained = Mathf.Max(0f, bonus - state.MaxHealthBonus);
            state.MaxHealthBonus = bonus;
            if (!IsDead(state))
                state.Health = Mathf.Min(MaxHealth(state, settings), state.Health + gained);
        }

        public static bool IsDead(in VitalsState state) => state.Health <= 0f;

        /// <summary>
        /// Um passo da simulação: fome e sede caem com o tempo (mais rápido correndo);
        /// zeradas, tiram vida; bem alimentado e sem levar dano, a vida regenera.
        /// </summary>
        /// <param name="thirstMultiplier">Multiplica a queda da sede (ex.: calor do Sistema 10, intoxicação do Sistema 11).</param>
        /// <param name="hungerMultiplier">Multiplica a queda da fome (ex.: intoxicação do Sistema 11).</param>
        /// <param name="allowRegen">false = a vida não regenera (ex.: infecção moderada, intoxicação).</param>
        public static void Tick(ref VitalsState state, VitalsSettings settings, bool running, float deltaTime, float thirstMultiplier = 1f,
            float hungerMultiplier = 1f, bool allowRegen = true)
        {
            if (IsDead(state) || deltaTime <= 0f)
                return;

            float drain = running ? settings.runningDrainMultiplier : 1f;
            state.Hunger = Mathf.Max(0f, state.Hunger - settings.hungerPerMinute / 60f * drain * Mathf.Max(0f, hungerMultiplier) * deltaTime);
            state.Thirst = Mathf.Max(0f, state.Thirst - settings.thirstPerMinute / 60f * drain * Mathf.Max(0f, thirstMultiplier) * deltaTime);

            float damage = 0f;
            if (state.Hunger <= 0f)
                damage += settings.starvingDamagePerSecond * deltaTime;
            if (state.Thirst <= 0f)
                damage += settings.dehydrationDamagePerSecond * deltaTime;

            if (damage > 0f)
            {
                state.Health = Mathf.Max(0f, state.Health - damage);
                return;
            }

            if (state.RegenDelay > 0f)
            {
                state.RegenDelay = Mathf.Max(0f, state.RegenDelay - deltaTime);
                return;
            }

            bool wellFed = state.Hunger >= settings.maxHunger * settings.regenMinHunger
                           && state.Thirst >= settings.maxThirst * settings.regenMinThirst;
            if (wellFed && allowRegen)
                state.Health = Mathf.Min(MaxHealth(state, settings), state.Health + settings.healthRegenPerSecond * deltaTime);
        }

        /// <summary>Tira vida (ataque, queda, fogo...). Pausa a regeneração.</summary>
        public static void Damage(ref VitalsState state, VitalsSettings settings, float amount)
        {
            if (amount <= 0f || IsDead(state))
                return;

            state.Health = Mathf.Max(0f, state.Health - amount);
            state.RegenDelay = settings.regenDelayAfterDamage;
        }

        /// <summary>Recupera vida (curativo, kit médico...). Não ressuscita.</summary>
        public static void Heal(ref VitalsState state, VitalsSettings settings, float amount)
        {
            if (amount <= 0f || IsDead(state))
                return;

            state.Health = Mathf.Min(MaxHealth(state, settings), state.Health + amount);
        }

        public static void Eat(ref VitalsState state, VitalsSettings settings, float amount)
        {
            if (amount <= 0f || IsDead(state))
                return;

            state.Hunger = Mathf.Min(settings.maxHunger, state.Hunger + amount);
        }

        public static void Drink(ref VitalsState state, VitalsSettings settings, float amount)
        {
            if (amount <= 0f || IsDead(state))
                return;

            state.Thirst = Mathf.Min(settings.maxThirst, state.Thirst + amount);
        }
    }
}
