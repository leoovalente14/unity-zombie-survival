using System;
using UnityEngine;

namespace ZombieSurvival.Noise
{
    /// <summary>
    /// "Rádio" de barulhos do servidor: quem faz barulho chama Emit; os zumbis escutam NoiseMade
    /// e investigam se estiverem dentro do raio. Sistemas conversam por eventos, sem se conhecer.
    /// Só use no servidor (é ele que decide o que os zumbis fazem).
    /// </summary>
    public static class NoiseSystem
    {
        /// <summary>(posição, raio em metros)</summary>
        public static event Action<Vector3, float> NoiseMade;

        public static void Emit(Vector3 position, float radius)
        {
            if (radius <= 0f)
                return;
            NoiseMade?.Invoke(position, radius);
        }

        /// <summary>O ouvinte escuta um barulho? (multiplier: zumbis de ouvido bom têm mais que 1)</summary>
        public static bool CanHear(Vector3 listener, Vector3 source, float radius, float multiplier = 1f)
        {
            return (listener - source).sqrMagnitude <= (radius * multiplier) * (radius * multiplier);
        }
    }
}
