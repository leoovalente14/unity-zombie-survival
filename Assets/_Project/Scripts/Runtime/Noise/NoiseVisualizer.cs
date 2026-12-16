using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Noise
{
    /// <summary>
    /// Ferramenta de teste: desenha um círculo no chão para cada barulho (do tamanho do raio).
    /// Escuta o evento do servidor, então só aparece em quem é host (single player).
    /// </summary>
    public sealed class NoiseVisualizer : MonoBehaviour
    {
        [SerializeField] private bool show = true;
        [SerializeField] private float duration = 0.6f;
        [SerializeField] private Color color = new Color(1f, 0.9f, 0.2f, 0.9f);
        [Tooltip("Barulhos menores que isto não são desenhados (evita poluir com passos agachado).")]
        [SerializeField] private float minRadius = 2f;

        private struct Ring
        {
            public LineRenderer Line;
            public float Time;
        }

        private readonly List<Ring> _rings = new List<Ring>();
        private readonly Stack<LineRenderer> _pool = new Stack<LineRenderer>();
        private Material _material;

        public bool Show { get => show; set => show = value; }

        private void OnEnable() => NoiseSystem.NoiseMade += OnNoise;
        private void OnDisable() => NoiseSystem.NoiseMade -= OnNoise;

        private void OnNoise(Vector3 position, float radius)
        {
            if (!show || radius < minRadius)
                return;

            LineRenderer line = _pool.Count > 0 ? _pool.Pop() : CreateLine();
            line.gameObject.SetActive(true);
            const int segments = 48;
            line.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                line.SetPosition(i, position + new Vector3(Mathf.Cos(a) * radius, 0.1f, Mathf.Sin(a) * radius));
            }
            _rings.Add(new Ring { Line = line, Time = duration });
        }

        private void Update()
        {
            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                Ring r = _rings[i];
                r.Time -= Time.deltaTime;
                if (r.Time <= 0f)
                {
                    r.Line.gameObject.SetActive(false);
                    _pool.Push(r.Line);
                    _rings.RemoveAt(i);
                    continue;
                }
                Color c = color;
                c.a *= r.Time / duration;
                r.Line.startColor = c;
                r.Line.endColor = c;
                _rings[i] = r;
            }
        }

        private LineRenderer CreateLine()
        {
            if (_material == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                _material = new Material(shader);
            }

            GameObject go = new GameObject("Anel_Barulho");
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.loop = true;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.08f;
            line.sharedMaterial = _material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return line;
        }
    }
}
