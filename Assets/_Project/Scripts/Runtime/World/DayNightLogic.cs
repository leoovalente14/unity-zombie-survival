using UnityEngine;

namespace ZombieSurvival.World
{
    public enum DayPhase : byte
    {
        Madrugada,
        Manha,
        Tarde,
        Noite,
    }

    /// <summary>
    /// Contas do relógio do mundo em C# puro (testável, sem luz e sem rede).
    /// O tempo é guardado como "horas totais" desde o Dia 1 às 00:00 (double, para não perder precisão em saves longos).
    /// </summary>
    public static class DayNightLogic
    {
        public static float HourOfDay(double totalHours) => (float)Mod(totalHours, 24.0);

        public static int DayNumber(double totalHours) => (int)System.Math.Floor(totalHours / 24.0) + 1;

        public static bool IsDaytime(float hour, DayNightSettings s) => hour >= s.sunriseHour && hour < s.sunriseHour + s.DayHours;

        /// <summary>Horas de jogo que passam por segundo real nesta hora (o dia e a noite têm velocidades próprias).</summary>
        public static double HoursPerSecond(float hour, DayNightSettings s) =>
            IsDaytime(hour, s) ? s.DayHours / (s.dayRealMinutes * 60.0) : s.NightHours / (s.nightRealMinutes * 60.0);

        /// <summary>Avança o relógio. Divide o passo na virada dia/noite, então funciona até com passos enormes.</summary>
        public static double Advance(double totalHours, double realSeconds, DayNightSettings s)
        {
            int guard = 0;
            while (realSeconds > 1e-9 && guard++ < 10000)
            {
                float hour = HourOfDay(totalHours);
                bool day = IsDaytime(hour, s);
                double rate = HoursPerSecond(hour, s);
                double boundary = day ? s.sunriseHour + s.DayHours : s.sunriseHour;
                double toBoundary = Mod(boundary - hour, 24.0);
                if (toBoundary < 1e-7)
                {
                    totalHours += 1e-7;
                    continue;
                }

                double possible = realSeconds * rate;
                if (possible <= toBoundary)
                    return totalHours + possible;

                totalHours += toBoundary;
                realSeconds -= toBoundary / rate;
            }
            return totalHours;
        }

        /// <summary>
        /// Quanto de dia está fazendo: 1 = dia claro, 0 = noite, 0,5 = bem no nascer/pôr do sol.
        /// A transição dura twilightHours, centrada no horário do nascer/pôr.
        /// </summary>
        public static float Daylight(float hour, DayNightSettings s)
        {
            float tw = Mathf.Max(0.01f, s.twilightHours);
            float rise = Mathf.SmoothStep(0f, 1f, (hour - (s.sunriseHour - tw * 0.5f)) / tw);
            float set = 1f - Mathf.SmoothStep(0f, 1f, (hour - (s.sunsetHour - tw * 0.5f)) / tw);
            return Mathf.Clamp01(Mathf.Min(rise, set));
        }

        public static float NightFactor(float hour, DayNightSettings s) => 1f - Daylight(hour, s);

        /// <summary>Altura do sol em graus (negativa = abaixo do horizonte).</summary>
        public static float SunElevation(float hour, DayNightSettings s)
        {
            if (IsDaytime(hour, s))
                return Mathf.Sin(DayFraction(hour, s) * Mathf.PI) * s.sunMaxElevation;
            return -Mathf.Sin(NightFraction(hour, s) * Mathf.PI) * s.sunMaxElevation;
        }

        /// <summary>Altura da lua em graus: ela nasce quando o sol se põe e se põe quando ele nasce.</summary>
        public static float MoonElevation(float hour, DayNightSettings s)
        {
            if (!IsDaytime(hour, s))
                return Mathf.Sin(NightFraction(hour, s) * Mathf.PI) * s.moonMaxElevation;
            return -Mathf.Sin(DayFraction(hour, s) * Mathf.PI) * s.moonMaxElevation;
        }

        /// <summary>Direção horizontal da luz do sol: de leste (-90) a oeste (+90), passando pelo sul ao meio-dia.</summary>
        public static float SunYaw(float hour, DayNightSettings s) =>
            (IsDaytime(hour, s) ? Mathf.Lerp(-90f, 90f, DayFraction(hour, s)) : Mathf.Lerp(90f, 270f, NightFraction(hour, s))) + s.sunPathYaw;

        public static float MoonYaw(float hour, DayNightSettings s) =>
            (IsDaytime(hour, s) ? Mathf.Lerp(90f, 270f, DayFraction(hour, s)) : Mathf.Lerp(-90f, 90f, NightFraction(hour, s))) + s.sunPathYaw;

        public static DayPhase Phase(float hour, DayNightSettings s)
        {
            if (hour < s.sunriseHour)
                return DayPhase.Madrugada;
            if (hour < 12f)
                return DayPhase.Manha;
            if (hour < s.sunsetHour)
                return DayPhase.Tarde;
            return DayPhase.Noite;
        }

        public static string PhaseName(DayPhase phase)
        {
            switch (phase)
            {
                case DayPhase.Madrugada: return "Madrugada";
                case DayPhase.Manha: return "Manhã";
                case DayPhase.Tarde: return "Tarde";
                default: return "Noite";
            }
        }

        /// <summary>"Dia 2 · 06:05".</summary>
        public static string FormatClock(double totalHours)
        {
            int totalMinutes = (int)System.Math.Floor(Mod(totalHours, 24.0) * 60.0 + 1e-6);
            int h = (totalMinutes / 60) % 24;
            int m = totalMinutes % 60;
            return $"Dia {DayNumber(totalHours)} · {h:00}:{m:00}";
        }

        /// <summary>
        /// Novo horário um pouco antes (leadHours) do próximo nascer ou pôr do sol, para ver a transição.
        /// Se já está dentro dessa margem, vai para a virada seguinte.
        /// </summary>
        public static double SkipToNextTransition(double totalHours, DayNightSettings s, float leadHours)
        {
            float hour = HourOfDay(totalHours);
            double toRise = Mod(s.sunriseHour - hour, 24.0);
            double toSet = Mod(s.sunsetHour - hour, 24.0);
            double min = leadHours + 0.01;
            if (toRise < min) toRise += 24.0;
            if (toSet < min) toSet += 24.0;
            return totalHours + System.Math.Min(toRise, toSet) - leadHours;
        }

        /// <summary>Mistura um multiplicador de noite: noite 0 = 1 (sem efeito), noite 1 = nightMultiplier.</summary>
        public static float NightBlend(float nightMultiplier, float nightFactor) => Mathf.Lerp(1f, nightMultiplier, Mathf.Clamp01(nightFactor));

        private static float DayFraction(float hour, DayNightSettings s) => Mathf.Clamp01((hour - s.sunriseHour) / s.DayHours);

        private static float NightFraction(float hour, DayNightSettings s) =>
            Mathf.Clamp01((float)Mod(hour - (s.sunriseHour + s.DayHours), 24.0) / s.NightHours);

        private static double Mod(double a, double b)
        {
            double r = a % b;
            return r < 0 ? r + b : r;
        }
    }
}
