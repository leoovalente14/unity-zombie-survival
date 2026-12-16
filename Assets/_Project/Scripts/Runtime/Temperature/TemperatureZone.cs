using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Temperature
{
    /// <summary>
    /// Área que muda a temperatura de quem está dentro (só o servidor usa):
    /// - Abrigo: dentro de casa (protege do frio e do sol).
    /// - Agua: lago/rio (molha a roupa; a água também pode ser mais fria, com offset).
    /// - Clima: muda a temperatura do ar ali (ex.: câmara fria -20, deserto +15).
    /// Usa o BoxCollider como área (marcado como Trigger, para o jogador atravessar).
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public sealed class TemperatureZone : MonoBehaviour
    {
        public enum Kind { Abrigo, Agua, Clima }

        /// <summary>Todas as áreas ativas da cena.</summary>
        public static readonly List<TemperatureZone> Active = new List<TemperatureZone>();

        [SerializeField] private Kind kind = Kind.Abrigo;
        [Tooltip("°C somados ao ar dentro da área (negativo = mais frio).")]
        [SerializeField] private float offset;

        private BoxCollider _box;

        public Kind ZoneKind => kind;
        public float Offset => offset;

        private void Awake()
        {
            _box = GetComponent<BoxCollider>();
            _box.isTrigger = true;
        }

        private void OnEnable()
        {
            if (!Active.Contains(this))
                Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        /// <summary>O ponto (no mundo) está dentro da área?</summary>
        public bool Contains(Vector3 worldPoint)
        {
            if (_box == null)
                _box = GetComponent<BoxCollider>();
            Vector3 local = transform.InverseTransformPoint(worldPoint) - _box.center;
            Vector3 half = _box.size * 0.5f;
            return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
        }

        /// <summary>Junta o efeito de todas as áreas que contêm o ponto.</summary>
        public static void Sample(Vector3 point, ref TemperatureInputs inputs)
        {
            foreach (TemperatureZone z in Active)
            {
                if (z == null || !z.Contains(point))
                    continue;
                switch (z.kind)
                {
                    case Kind.Abrigo: inputs.Sheltered = true; break;
                    case Kind.Agua: inputs.InWater = true; break;
                }
                inputs.ZoneOffset += z.offset;
            }
        }
    }
}
