using UnityEngine;

namespace ZombieSurvival.Temperature
{
    /// <summary>Como o corpo está (a HUD mostra e os efeitos dependem disto).</summary>
    public enum TemperatureStatus : byte
    {
        Normal,
        Frio,
        Hipotermia,
        Calor,
        Insolacao,
    }

    /// <summary>O que está em volta do jogador neste momento (o PlayerTemperature junta isso a cada tick).</summary>
    public struct TemperatureInputs
    {
        /// <summary>Temperatura do ar pelo horário (°C).</summary>
        public float Air;
        /// <summary>Soma das áreas de clima (ex.: câmara fria -20, deserto +15).</summary>
        public float ZoneOffset;
        /// <summary>Calor das fogueiras por perto (°C).</summary>
        public float Heat;
        /// <summary>Dentro de um abrigo (casa).</summary>
        public bool Sheltered;
        /// <summary>Dentro da água (molha).</summary>
        public bool InWater;
        /// <summary>Agasalho das roupas vestidas (°C).</summary>
        public float Insulation;
        public bool Running;
    }

    /// <summary>Estado da temperatura de um jogador. Quem guarda o valor oficial é o servidor.</summary>
    public struct TemperatureState
    {
        /// <summary>Temperatura do corpo (°C). 37 = normal.</summary>
        public float Body;
        /// <summary>0 = seco, 1 = encharcado.</summary>
        public float Wetness;
        /// <summary>Sensação térmica do último passo (°C). Só informativo.</summary>
        public float Felt;
    }

    /// <summary>
    /// Regras da temperatura em C# puro (sem Unity Components, sem rede), fácil de testar.
    /// </summary>
    public static class TemperatureLogic
    {
        public static TemperatureState Normal(TemperatureSettings s) => new TemperatureState { Body = s.bodyNormal, Wetness = 0f, Felt = s.ComfortMid };

        /// <summary>Temperatura do ar numa hora do dia: curva suave entre a hora mais fria e a mais quente.</summary>
        public static float AirAt(float hour, TemperatureSettings s)
        {
            float cold = s.coldestHour, hot = s.hottestHour;
            float rise = Mod(hot - cold, 24f);
            if (rise < 0.01f)
                return (s.airMin + s.airMax) * 0.5f;
            float fall = 24f - rise;

            float sinceCold = Mod(hour - cold, 24f);
            float t; // 0 = mais frio, 1 = mais quente
            if (sinceCold <= rise)
                t = (1f - Mathf.Cos(Mathf.PI * sinceCold / rise)) * 0.5f;
            else
                t = (1f + Mathf.Cos(Mathf.PI * (sinceCold - rise) / fall)) * 0.5f;
            return Mathf.Lerp(s.airMin, s.airMax, t);
        }

        /// <summary>Sensação térmica: o ar mais tudo o que está em volta, e por último as roupas.</summary>
        public static float Felt(in TemperatureInputs i, float wetness, TemperatureSettings s)
        {
            float mid = s.ComfortMid;
            float outside = i.Air + i.ZoneOffset;

            // Abrigo: puxa em direção ao conforto (protege do frio e do sol), sem passar do meio.
            if (i.Sheltered)
                outside = outside < mid ? Mathf.Min(mid, outside + s.shelterBonus) : Mathf.Max(mid, outside - s.shelterBonus);

            float w = Mathf.Clamp01(wetness);
            float baseFelt = outside + Mathf.Max(0f, i.Heat) + (i.Running ? s.runningBonus : 0f) - w * s.wetPenalty;

            float insulation = Mathf.Max(0f, i.Insulation) * Mathf.Lerp(1f, s.wetClothingEfficiency, w);
            if (baseFelt < s.comfortMin)
            {
                // No frio a roupa esquenta, mas sozinha não leva além do meio da faixa de conforto.
                return Mathf.Min(baseFelt + insulation, Mathf.Max(baseFelt, mid));
            }
            return baseFelt + insulation * s.clothingHeatFactor;
        }

        /// <summary>Quantos °C por minuto o corpo muda com essa sensação (negativo = esfriando).</summary>
        public static float BodyRatePerMinute(float body, float felt, TemperatureSettings s)
        {
            if (felt < s.comfortMin)
                return -(s.comfortMin - felt) * s.coolingPerMinutePerDegree;
            if (felt > s.comfortMax)
                return (felt - s.comfortMax) * s.heatingPerMinutePerDegree;

            // No conforto: volta ao normal.
            float diff = s.bodyNormal - body;
            if (Mathf.Abs(diff) < 0.0001f)
                return 0f;
            return Mathf.Sign(diff) * s.recoveryPerMinute;
        }

        /// <summary>Um passo da simulação (deltaTime em segundos).</summary>
        public static void Tick(ref TemperatureState state, in TemperatureInputs inputs, TemperatureSettings s, float deltaTime)
        {
            if (deltaTime <= 0f)
                return;

            // Molhado: molha na água; fora dela seca (mais rápido perto do fogo).
            if (inputs.InWater)
            {
                state.Wetness = Mathf.Min(1f, state.Wetness + s.wetPerSecondInWater * deltaTime);
            }
            else if (state.Wetness > 0f)
            {
                float dry = deltaTime / (s.dryMinutes * 60f);
                if (inputs.Heat >= s.nearFireHeat)
                    dry *= s.dryNearFireMultiplier;
                state.Wetness = Mathf.Max(0f, state.Wetness - dry);
            }

            state.Felt = Felt(inputs, state.Wetness, s);

            float rate = BodyRatePerMinute(state.Body, state.Felt, s);
            float change = rate / 60f * deltaTime;
            bool recovering = state.Felt >= s.comfortMin && state.Felt <= s.comfortMax;
            if (recovering && Mathf.Abs(change) > Mathf.Abs(s.bodyNormal - state.Body))
                state.Body = s.bodyNormal; // não passa do normal
            else
                state.Body += change;
            state.Body = Mathf.Clamp(state.Body, s.bodyMin, s.bodyMax);
        }

        public static TemperatureStatus Status(float body, TemperatureSettings s)
        {
            if (body < s.hypothermiaBelow) return TemperatureStatus.Hipotermia;
            if (body < s.coldBelow) return TemperatureStatus.Frio;
            if (body > s.heatstrokeAbove) return TemperatureStatus.Insolacao;
            if (body > s.hotAbove) return TemperatureStatus.Calor;
            return TemperatureStatus.Normal;
        }

        /// <summary>Com frio, correr e pular gastam mais stamina.</summary>
        public static float StaminaCostMultiplier(TemperatureStatus status, TemperatureSettings s)
        {
            switch (status)
            {
                case TemperatureStatus.Frio: return s.coldStaminaCost;
                case TemperatureStatus.Hipotermia: return s.hypothermiaStaminaCost;
                default: return 1f;
            }
        }

        /// <summary>Com calor, a sede cai mais rápido.</summary>
        public static float ThirstMultiplier(TemperatureStatus status, TemperatureSettings s)
        {
            switch (status)
            {
                case TemperatureStatus.Calor: return s.hotThirstMultiplier;
                case TemperatureStatus.Insolacao: return s.heatstrokeThirstMultiplier;
                default: return 1f;
            }
        }

        /// <summary>Dano por segundo na hipotermia/insolação (cresce quanto mais longe do limite). 0 fora delas.</summary>
        public static float DamagePerSecond(float body, TemperatureSettings s)
        {
            if (body < s.hypothermiaBelow)
                return s.damagePerSecond + (s.hypothermiaBelow - body) * s.extraDamagePerDegree;
            if (body > s.heatstrokeAbove)
                return s.damagePerSecond + (body - s.heatstrokeAbove) * s.extraDamagePerDegree;
            return 0f;
        }

        public static string StatusName(TemperatureStatus status)
        {
            switch (status)
            {
                case TemperatureStatus.Frio: return "COM FRIO";
                case TemperatureStatus.Hipotermia: return "HIPOTERMIA";
                case TemperatureStatus.Calor: return "COM CALOR";
                case TemperatureStatus.Insolacao: return "INSOLAÇÃO";
                default: return "Normal";
            }
        }

        private static float Mod(float a, float b)
        {
            float r = a % b;
            return r < 0f ? r + b : r;
        }
    }
}
