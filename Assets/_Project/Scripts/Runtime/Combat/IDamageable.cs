using UnityEngine;

namespace ZombieSurvival.Combat
{
    /// <summary>Qualquer coisa que leva dano de golpes e tiros (zumbis; no futuro animais, portas...). Só no servidor.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        /// <summary>Este ponto (no mundo) fica na cabeça? Tiros ali causam mais dano.</summary>
        bool IsHead(Vector3 point);
        void ServerTakeDamage(float amount, Vector3 fromPosition);
    }
}
