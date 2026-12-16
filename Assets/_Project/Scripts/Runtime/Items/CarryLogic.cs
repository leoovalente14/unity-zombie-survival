namespace ZombieSurvival.Items
{
    public enum LoadLevel : byte
    {
        /// <summary>Normal.</summary>
        Leve,
        /// <summary>Mais lento e gasta mais stamina.</summary>
        Pesado,
        /// <summary>Bem mais lento, não corre nem pula.</summary>
        Sobrecarregado,
    }

    /// <summary>Como o peso afeta o movimento neste momento. O PlayerMotor usa isto a cada tick.</summary>
    public struct CarryModifiers
    {
        public float SpeedMultiplier;
        public float StaminaCostMultiplier;
        public bool CanRun;
        public bool CanJump;

        /// <summary>Sem efeito nenhum (sem inventário ou leve).</summary>
        public static CarryModifiers None => new CarryModifiers
        {
            SpeedMultiplier = 1f,
            StaminaCostMultiplier = 1f,
            CanRun = true,
            CanJump = true,
        };
    }

    /// <summary>Regras do peso (C# puro): quanto o jogador carrega -> como ele se move.</summary>
    public static class CarryLogic
    {
        public static LoadLevel GetLevel(float weight, InventorySettings settings)
        {
            if (settings == null || weight <= settings.carryCapacity)
                return LoadLevel.Leve;
            return weight <= settings.overloadedAt ? LoadLevel.Pesado : LoadLevel.Sobrecarregado;
        }

        public static CarryModifiers GetModifiers(float weight, InventorySettings settings)
        {
            CarryModifiers m = CarryModifiers.None;
            switch (GetLevel(weight, settings))
            {
                case LoadLevel.Pesado:
                    m.SpeedMultiplier = settings.heavySpeedMultiplier;
                    m.StaminaCostMultiplier = settings.heavyStaminaCostMultiplier;
                    break;
                case LoadLevel.Sobrecarregado:
                    m.SpeedMultiplier = settings.overloadedSpeedMultiplier;
                    m.StaminaCostMultiplier = settings.overloadedStaminaCostMultiplier;
                    m.CanRun = !settings.overloadedBlocksRunAndJump;
                    m.CanJump = !settings.overloadedBlocksRunAndJump;
                    break;
            }
            return m;
        }
    }
}
