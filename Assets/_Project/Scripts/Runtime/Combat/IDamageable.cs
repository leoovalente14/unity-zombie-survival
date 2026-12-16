using UnityEngine;

namespace ZombieSurvival.Combat
{
    /// <summary>Qualquer coisa que leva dano de golpes (zumbis; no futuro animais, portas...). Só no servidor.</summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void ServerTakeDamage(float amount, Vector3 fromPosition);
    }
}
