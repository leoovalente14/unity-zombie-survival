using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Temperature
{
    /// <summary>
    /// Fonte de calor (fogueira). Esquenta quem está perto: calor máximo no centro, caindo até zero no raio.
    /// Por enquanto fica sempre acesa; acender com fósforo/madeira vem junto com o crafting.
    /// Se tiver uma Light filha, ela pisca como fogo (só visual).
    /// </summary>
    public sealed class HeatSource : MonoBehaviour
    {
        /// <summary>Todas as fontes de calor ativas da cena.</summary>
        public static readonly List<HeatSource> Active = new List<HeatSource>();

        [Tooltip("°C de sensação somados bem no centro.")]
        [Min(0f)] [SerializeField] private float maxHeat = 22f;
        [Tooltip("Distância (m) em que o calor chega a zero.")]
        [Min(0.1f)] [SerializeField] private float radius = 6f;
        [SerializeField] private bool lit = true;
        [SerializeField] private Light flameLight;

        private float _baseIntensity;
        private float _seed;

        public bool Lit => lit;

        private void Awake()
        {
            if (flameLight != null)
                _baseIntensity = flameLight.intensity;
            _seed = Random.value * 100f;
        }

        private void OnEnable()
        {
            if (!Active.Contains(this))
                Active.Add(this);
        }

        private void OnDisable() => Active.Remove(this);

        private void Update()
        {
            if (flameLight == null)
                return;
            flameLight.enabled = lit;
            float n = Mathf.PerlinNoise(_seed, Time.time * 6f);
            flameLight.intensity = _baseIntensity * Mathf.Lerp(0.75f, 1.15f, n);
        }

        /// <summary>Calor (°C) desta fonte num ponto.</summary>
        public float HeatAt(Vector3 point)
        {
            if (!lit)
                return 0f;
            Vector3 d = point - transform.position;
            d.y *= 0.5f; // altura conta menos
            float t = 1f - d.magnitude / radius;
            return t <= 0f ? 0f : maxHeat * t;
        }

        /// <summary>Soma o calor de todas as fontes num ponto.</summary>
        public static float TotalHeatAt(Vector3 point)
        {
            float total = 0f;
            foreach (HeatSource h in Active)
            {
                if (h != null)
                    total += h.HeatAt(point);
            }
            return total;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.1f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
