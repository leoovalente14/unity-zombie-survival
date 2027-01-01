using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Temperature;

namespace ZombieSurvival.UI
{
    /// <summary>Regras dos ícones fixos da HUD (vida, fome, sede, temperatura), em C# puro para testar fácil.</summary>
    public static class HudRules
    {
        public static readonly Color White = new Color(0.93f, 0.95f, 0.94f);
        public static readonly Color Yellow = new Color(0.95f, 0.71f, 0.2f);
        public static readonly Color Red = new Color(1f, 0.33f, 0.27f);

        private const float YellowAt = 0.45f;
        private const float RedAt = 0.2f;
        private const float SlowLoss = 0.0025f; // fração do máximo por segundo; fome e sede normais ficam bem abaixo
        private const float FastLoss = 0.01f;

        public static bool IsCritical(float fraction) => fraction <= RedAt;

        /// <summary>Branco, amarelo ou vermelho, conforme o que resta (0 a 1).</summary>
        public static Color FillColor(float fraction) =>
            fraction <= RedAt ? Red : fraction <= YellowAt ? Yellow : White;

        /// <summary>Quantas setinhas mostrar (0 a 2) para uma variação por segundo, em fração do máximo.</summary>
        public static int LossArrows(float changePerSecond)
        {
            float loss = -changePerSecond;
            return loss >= FastLoss ? 2 : loss >= SlowLoss ? 1 : 0;
        }

        /// <summary>"30 / 90 · Auto" com pente; sem pente, só o que o jogador carrega: "90 balas".</summary>
        public static string AmmoText(bool hasMagazine, int loaded, int carried, string fireMode)
        {
            if (!hasMagazine)
                return carried == 0 ? "sem munição" : carried == 1 ? "1 bala" : $"{carried} balas";
            string text = $"{loaded} / {carried}";
            return string.IsNullOrEmpty(fireMode) ? text : $"{text}  ·  {fireMode}";
        }

        /// <summary>Setas da temperatura: negativo = esfriando, positivo = esquentando. Só quando se afasta do normal.</summary>
        public static int TemperatureArrows(float body, float ratePerMinute, TemperatureSettings s)
        {
            const float minRate = 0.05f, fastRate = 0.5f, margin = 0.2f;
            int steps = Mathf.Abs(ratePerMinute) >= fastRate ? 2 : Mathf.Abs(ratePerMinute) >= minRate ? 1 : 0;
            if (ratePerMinute < 0f && body < s.bodyNormal - margin) return -steps;
            if (ratePerMinute > 0f && body > s.bodyNormal + margin) return steps;
            return 0;
        }
    }

    /// <summary>Mede quanto um valor mudou por segundo nos últimos segundos.</summary>
    public sealed class TrendTracker
    {
        private const float Window = 3f;
        private const float Interval = 0.25f;

        private readonly Queue<(float time, float value)> _samples = new Queue<(float, float)>();
        private float _next = float.NegativeInfinity;

        public float ChangePerSecond { get; private set; }

        public void Add(float time, float value)
        {
            if (time < _next)
                return;
            _next = time + Interval;
            _samples.Enqueue((time, value));
            while (_samples.Count > 1 && time - _samples.Peek().time > Window)
                _samples.Dequeue();
            ChangePerSecond = (value - _samples.Peek().value) / Window;
        }

        public void Clear()
        {
            _samples.Clear();
            _next = float.NegativeInfinity;
            ChangePerSecond = 0f;
        }
    }
}
