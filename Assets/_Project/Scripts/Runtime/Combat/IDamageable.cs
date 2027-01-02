using UnityEngine;

namespace ZombieSurvival.Combat
{
    /// <summary>Qualquer coisa que leva dano de golpes e tiros (zumbis; no futuro animais, portas...). Só no servidor.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        /// <summary>Esta linha de tiro passa pela cabeça? Tiros ali causam mais dano.</summary>
        bool IsHeadshot(Ray shot);
        void ServerTakeDamage(float amount, Vector3 fromPosition, Component attacker = null);
    }
}
