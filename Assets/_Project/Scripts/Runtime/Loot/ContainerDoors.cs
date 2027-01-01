using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Loot
{
    /// <summary>
    /// Portas ou tampa de um armário/caixa. Só visual: cada peça gira em volta da própria dobradiça (o pivô do modelo).
    /// Quem manda abrir e fechar é o LootContainer.
    /// </summary>
    public sealed class ContainerDoors : MonoBehaviour
    {
        [Serializable]
        public struct Door
        {
            public Transform pivot;
            [Tooltip("Ângulo aberto (fechado = 0,0,0).")]
            public Vector3 openAngles;
        }

        [SerializeField] private List<Door> doors = new List<Door>();
        [Tooltip("Segundos para abrir ou fechar por completo.")]
        [Min(0.01f)] [SerializeField] private float seconds = 0.45f;

        private float _amount; // 0 = fechado, 1 = aberto
        private bool _open;

        public IReadOnlyList<Door> Doors => doors;

        private void Awake() => enabled = false; // só gasta Update enquanto a porta se mexe

        public void SetDoors(IEnumerable<Door> newDoors) => doors = new List<Door>(newDoors);

        public void SetOpen(bool open, bool instant)
        {
            _open = open;
            if (instant)
                Apply(open ? 1f : 0f);
            enabled = !instant;
        }

        private void Update()
        {
            float target = _open ? 1f : 0f;
            Apply(Mathf.MoveTowards(_amount, target, Time.deltaTime / seconds));
            if (Mathf.Approximately(_amount, target))
                enabled = false;
        }

        /// <summary>Coloca as portas entre fechado (0) e aberto (1).</summary>
        public void Apply(float amount)
        {
            _amount = Mathf.Clamp01(amount);
            float eased = Mathf.SmoothStep(0f, 1f, _amount);
            foreach (Door d in doors)
            {
                if (d.pivot != null)
                    d.pivot.localRotation = Quaternion.Euler(d.openAngles * eased);
            }
        }
    }
}
