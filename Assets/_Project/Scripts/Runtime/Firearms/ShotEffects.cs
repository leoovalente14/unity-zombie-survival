using System;
using UnityEngine;

namespace ZombieSurvival.Firearms
{
    /// <summary>O que a bala acertou (muda o efeito).</summary>
    public enum ShotSurface : byte
    {
        None,
        Solid,
        Flesh,
    }

    /// <summary>
    /// Efeitos do tiro, só visuais e sonoros: clarão, rastro da bala, poeira, sangue, marca na parede e sons.
    /// Tudo é criado por código e reaproveitado. Os sons são PROVISÓRIOS, gerados por conta; troque por gravações depois.
    /// </summary>
    public sealed class ShotEffects : MonoBehaviour
    {
        public enum Click : byte { Dry, Mode, Reload }
        /// <summary>Golpe de ferramenta no cenário (muda o som).</summary>
        public enum Impact : byte { Madeira, Pedra, Metal }

        private const float FlashSeconds = 0.045f;
        private const float TracerSpeed = 260f;
        private const float TracerLength = 5f;
        private const float MarkSeconds = 25f;
        private const int SampleRate = 44100;

        private struct Tracer
        {
            public LineRenderer Line;
            public Vector3 Start;
            public Vector3 Direction;
            public float Distance;
            public float Travelled;
        }

        private struct Mark
        {
            public Transform Transform;
            public float EndsAt;
        }

        private static ShotEffects _instance;

        private readonly Tracer[] _tracers = new Tracer[16];
        private readonly Mark[] _marks = new Mark[48];
        private readonly AudioSource[] _audio = new AudioSource[10];
        private int _nextTracer, _nextMark, _nextAudio;

        private Material _material;
        private Material _markMaterial;
        private Material _flashMaterial;
        private Texture2D _flashTexture;
        private Mesh _quad;
        private ParticleSystem _particles;
        private Transform _flash;
        private Light _flashLight;
        private float _flashEnd;
        private AudioClip _shot, _dry, _mode, _reload;
        private readonly AudioClip[] _impacts = new AudioClip[3];

        public static ShotEffects Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new GameObject("Efeitos_Tiro").AddComponent<ShotEffects>();
                return _instance;
            }
        }

        private void Awake()
        {
            _material = new Material(Shader.Find("Sprites/Default"));
            _markMaterial = new Material(_material) { color = new Color(0.07f, 0.06f, 0.05f, 0.9f) };
            _flashTexture = CreateFlashTexture();
            _flashMaterial = new Material(_material) { mainTexture = _flashTexture };
            _quad = CreateQuad();
            CreateFlash();
            CreateParticles();
            for (int i = 0; i < _tracers.Length; i++)
                _tracers[i].Line = CreateLine();
            for (int i = 0; i < _marks.Length; i++)
                _marks[i].Transform = CreateQuadObject("Marca", transform, _markMaterial, 0.07f);
            for (int i = 0; i < _audio.Length; i++)
                _audio[i] = CreateAudio();
            CreateClips();
        }

        private void OnDestroy()
        {
            foreach (UnityEngine.Object o in new UnityEngine.Object[] { _material, _markMaterial, _flashMaterial, _flashTexture, _quad, _shot, _dry, _mode, _reload })
                Destroy(o);
            foreach (AudioClip clip in _impacts)
                Destroy(clip);
        }

        // ------------------------------------------------------------------ Uso

        /// <summary>Clarão e estampido na ponta do cano.</summary>
        public void PlayShot(Vector3 muzzle, Vector3 direction)
        {
            _flash.SetPositionAndRotation(muzzle, Quaternion.LookRotation(direction) * Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 90f)));
            _flash.localScale = Vector3.one * UnityEngine.Random.Range(0.8f, 1.2f);
            _flash.gameObject.SetActive(true);
            _flashEnd = Time.time + FlashSeconds;
            PlaySound(_shot, muzzle, 0.55f, UnityEngine.Random.Range(0.95f, 1.05f));
        }

        /// <summary>Rastro da bala e o que ela fez onde bateu.</summary>
        public void PlayBullet(Vector3 muzzle, Vector3 end, Vector3 normal, ShotSurface surface)
        {
            float distance = Vector3.Distance(muzzle, end);
            if (distance > 2f)
            {
                ref Tracer t = ref _tracers[_nextTracer++ % _tracers.Length];
                t.Start = muzzle;
                t.Direction = (end - muzzle) / distance;
                t.Distance = distance;
                t.Travelled = 0f;
                t.Line.enabled = true;
                DrawTracer(t);
            }

            if (surface == ShotSurface.None)
                return;
            bool flesh = surface == ShotSurface.Flesh;
            Burst(end, normal, flesh ? new Color(0.45f, 0.04f, 0.03f) : new Color(0.62f, 0.58f, 0.52f), flesh ? 10 : 7);
            if (flesh)
                return;
            ref Mark m = ref _marks[_nextMark++ % _marks.Length];
            m.Transform.SetPositionAndRotation(end + normal * 0.006f, Quaternion.LookRotation(-normal));
            m.Transform.gameObject.SetActive(true);
            m.EndsAt = Time.time + MarkSeconds;
        }

        /// <summary>Lascas e som de machado, picareta...</summary>
        public void PlayImpact(Vector3 point, Vector3 normal, Color color, Impact impact)
        {
            Burst(point, normal, color, 12);
            PlaySound(_impacts[(int)impact], point, 0.5f, UnityEngine.Random.Range(0.9f, 1.1f));
        }

        public void PlayClick(Vector3 position, Click click) =>
            PlaySound(click == Click.Reload ? _reload : click == Click.Mode ? _mode : _dry, position + Vector3.up * 1.3f, 0.5f, 1f);

        // ------------------------------------------------------------------ Atualização

        private void Update()
        {
            if (_flash.gameObject.activeSelf && Time.time >= _flashEnd)
                _flash.gameObject.SetActive(false);

            for (int i = 0; i < _tracers.Length; i++)
            {
                ref Tracer t = ref _tracers[i];
                if (!t.Line.enabled)
                    continue;
                t.Travelled += TracerSpeed * Time.deltaTime;
                if (t.Travelled - TracerLength >= t.Distance)
                    t.Line.enabled = false;
                else
                    DrawTracer(t);
            }

            foreach (Mark m in _marks)
            {
                if (m.Transform.gameObject.activeSelf && Time.time >= m.EndsAt)
                    m.Transform.gameObject.SetActive(false);
            }
        }

        private static void DrawTracer(in Tracer t)
        {
            t.Line.SetPosition(0, t.Start + t.Direction * Mathf.Clamp(t.Travelled - TracerLength, 0f, t.Distance));
            t.Line.SetPosition(1, t.Start + t.Direction * Mathf.Min(t.Travelled + 1f, t.Distance));
        }

        private void Burst(Vector3 position, Vector3 normal, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                _particles.Emit(new ParticleSystem.EmitParams
                {
                    position = position + normal * 0.03f,
                    velocity = normal * UnityEngine.Random.Range(0.6f, 2.4f) + UnityEngine.Random.insideUnitSphere * 1.3f,
                    startColor = color * UnityEngine.Random.Range(0.8f, 1.15f) + new Color(0f, 0f, 0f, 1f),
                    startSize = UnityEngine.Random.Range(0.03f, 0.08f),
                    startLifetime = UnityEngine.Random.Range(0.25f, 0.55f),
                }, 1);
            }
        }

        private void PlaySound(AudioClip clip, Vector3 position, float volume, float pitch)
        {
            AudioSource a = _audio[_nextAudio++ % _audio.Length];
            a.transform.position = position;
            a.clip = clip;
            a.volume = volume;
            a.pitch = pitch;
            a.Play();
        }

        // ------------------------------------------------------------------ Montagem

        private LineRenderer CreateLine()
        {
            GameObject go = new GameObject("Rastro");
            go.transform.SetParent(transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = _material;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.startWidth = 0.008f;
            line.endWidth = 0.022f;
            line.startColor = new Color(1f, 0.75f, 0.35f, 0f);
            line.endColor = new Color(1f, 0.88f, 0.55f, 0.85f);
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        private void CreateFlash()
        {
            _flash = new GameObject("Clarao").transform;
            _flash.SetParent(transform, false);
            // Uma estrela de frente e duas línguas ao longo do cano: aparece de qualquer ângulo.
            AddFlashPart(new Color(1f, 0.85f, 0.45f, 1f), Vector3.zero, Vector3.zero, new Vector3(0.34f, 0.34f, 1f));
            AddFlashPart(new Color(1f, 0.6f, 0.2f, 0.8f), new Vector3(0f, 0f, 0.1f), new Vector3(0f, 90f, 0f), new Vector3(0.36f, 0.12f, 1f));
            AddFlashPart(new Color(1f, 0.6f, 0.2f, 0.8f), new Vector3(0f, 0f, 0.1f), new Vector3(90f, 0f, 0f), new Vector3(0.12f, 0.36f, 1f));
            _flashLight = _flash.gameObject.AddComponent<Light>();
            _flashLight.type = LightType.Point;
            _flashLight.color = new Color(1f, 0.72f, 0.35f);
            _flashLight.range = 9f;
            _flashLight.intensity = 5f;
            _flashLight.shadows = LightShadows.None;
            _flash.gameObject.SetActive(false);
        }

        private void AddFlashPart(Color color, Vector3 position, Vector3 euler, Vector3 scale)
        {
            Transform part = CreateQuadObject("Parte", _flash, _flashMaterial, 1f);
            part.localPosition = position;
            part.localRotation = Quaternion.Euler(euler);
            part.localScale = scale;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_Color", color);
            part.GetComponent<Renderer>().SetPropertyBlock(block);
            part.gameObject.SetActive(true);
        }

        private Transform CreateQuadObject(string name, Transform parent, Material material, float size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localScale = new Vector3(size, size, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = _quad;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return go.transform;
        }

        /// <summary>Estrela de quatro pontas com a borda sumindo aos poucos.</summary>
        private static Texture2D CreateFlashTexture()
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f) / (size * 0.5f);
                    float point = Mathf.Pow(Mathf.Abs(Mathf.Cos(2f * Mathf.Atan2(p.y, p.x))), 5f);
                    float a = Mathf.Clamp01(1f - p.magnitude / Mathf.Lerp(0.42f, 1f, point));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a * 2f)));
                }
            }
            tex.Apply();
            return tex;
        }

        private static Mesh CreateQuad()
        {
            // O Sprites/Default multiplica pela cor dos vértices: brancos.
            Mesh mesh = new Mesh { name = "Quadrado" };
            mesh.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) };
            mesh.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateParticles()
        {
            GameObject go = new GameObject("Lascas");
            go.transform.SetParent(transform, false);
            _particles = go.AddComponent<ParticleSystem>();
            _particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = _particles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = _particles.shape;
            shape.enabled = false;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _material;
        }

        private AudioSource CreateAudio()
        {
            GameObject go = new GameObject("Som");
            go.transform.SetParent(transform, false);
            AudioSource a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.minDistance = 5f;
            a.maxDistance = 200f;
            a.dopplerLevel = 0f;
            return a;
        }

        private void CreateClips()
        {
            System.Random rng = new System.Random(7);
            float Noise() => (float)rng.NextDouble() * 2f - 1f;

            float rumble = 0f;
            _shot = Clip("Tiro", 0.6f, t =>
            {
                rumble += (Noise() - rumble) * 0.12f; // ruído abafado: o corpo do estampido
                float crack = Noise() * Mathf.Exp(-t * 45f);
                float thump = Mathf.Sin(2f * Mathf.PI * (60f * t - 3f * Mathf.Exp(-t * 30f))) * Mathf.Exp(-t * 16f);
                return (float)Math.Tanh(1.6f * (crack + thump * 0.9f + rumble * 2.2f * Mathf.Exp(-t * 8f)));
            });

            float Tick(float t, float at, float pitch, float decay) =>
                t < at ? 0f : (Noise() * 0.5f + Mathf.Sin(2f * Mathf.PI * pitch * (t - at)) * 0.5f) * Mathf.Exp(-(t - at) * decay);
            _dry = Clip("Clique", 0.08f, t => Tick(t, 0f, 2100f, 90f) * 0.6f);
            _mode = Clip("Modo", 0.1f, t => Tick(t, 0f, 1500f, 110f) * 0.4f + Tick(t, 0.03f, 2300f, 120f) * 0.4f);
            _impacts[0] = Clip("Machadada", 0.25f, t => (float)Math.Tanh(Tick(t, 0f, 190f, 28f) * 1.8f));
            _impacts[1] = Clip("Picaretada", 0.2f, t => Tick(t, 0f, 1150f, 42f) * 0.8f + Tick(t, 0.01f, 420f, 50f) * 0.5f);
            _impacts[2] = Clip("Lataria", 0.5f, t => Tick(t, 0f, 620f, 14f) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1480f * t) * Mathf.Exp(-t * 11f) * 0.25f);
            // Tira o pente, encaixa o novo, puxa e solta o ferrolho.
            _reload = Clip("Recarga", 2.3f, t => Tick(t, 0.25f, 900f, 45f) * 0.6f + Tick(t, 1.25f, 600f, 40f) * 0.9f
                + Tick(t, 1.8f, 1300f, 50f) * 0.6f + Tick(t, 2f, 800f, 45f) * 0.9f);
        }

        private static AudioClip Clip(string name, float seconds, Func<float, float> wave)
        {
            float[] data = new float[Mathf.CeilToInt(seconds * SampleRate)];
            for (int i = 0; i < data.Length; i++)
                data[i] = Mathf.Clamp(wave(i / (float)SampleRate), -1f, 1f);
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
