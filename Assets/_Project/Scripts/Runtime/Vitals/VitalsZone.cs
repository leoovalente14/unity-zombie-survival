using FishNet;
using UnityEngine;

namespace ZombieSurvival.Vitals
{
    /// <summary>
    /// Área de teste que afeta quem está dentro, por segundo (ex.: fogo = dano, lago = beber).
    /// Só o servidor aplica o efeito. Precisa de um BoxCollider marcado como "Is Trigger"
    /// (assim o jogador atravessa a área em vez de bater nela).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class VitalsZone : MonoBehaviour
    {
        public enum Effect { Damage, Heal, Eat, Drink }

        [SerializeField] private Effect effect = Effect.Damage;
        [Tooltip("Quantidade por segundo.")]
        [SerializeField, Min(0f)] private float amountPerSecond = 10f;

        private BoxCollider _box;
        private readonly Collider[] _hits = new Collider[16];

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        private void Update()
        {
            if (!InstanceFinder.IsServerStarted)
                return;

            Transform t = transform;
            Vector3 center = t.TransformPoint(_box.center);
            Vector3 halfExtents = Vector3.Scale(_box.size, t.lossyScale) * 0.5f;

            // Ignora triggers: pega o corpo (CharacterController) dos jogadores, não outras áreas.
            int count = Physics.OverlapBoxNonAlloc(center, halfExtents, _hits, t.rotation, ~0, QueryTriggerInteraction.Ignore);
            float amount = amountPerSecond * Time.deltaTime;

            for (int i = 0; i < count; i++)
            {
                PlayerVitals vitals = _hits[i].GetComponentInParent<PlayerVitals>();
                if (vitals == null || vitals.IsDead)
                    continue;

                switch (effect)
                {
                    case Effect.Damage: vitals.ApplyDamage(amount); break;
                    case Effect.Heal: vitals.Heal(amount); break;
                    case Effect.Eat: vitals.Eat(amount); break;
                    case Effect.Drink: vitals.Drink(amount); break;
                }
            }
        }
    }
}
