using System;
using FishNet;
using FishNet.Broadcast;
using FishNet.Managing.Client;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.Rendering;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.World
{
    /// <summary>Mensagem de rede com a hora do mundo (o servidor manda a cada segundo).</summary>
    public struct DayNightSync : IBroadcast
    {
        public double TotalHours;
        public float Speed;
    }

    /// <summary>
    /// Relógio do mundo + iluminação (sol, lua, luz ambiente, neblina e céu).
    /// O servidor é o dono da hora: avança, salva e manda para os clientes por broadcast.
    /// Os clientes avançam sozinhos entre uma mensagem e outra e corrigem quando ela chega.
    /// Um por cena (objeto "Ciclo_DiaNoite").
    /// </summary>
    public sealed class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        /// <summary>Noite agora (0 = dia, 1 = noite). 0 se a cena não tem ciclo.</summary>
        public static float CurrentNightFactor => Instance != null ? Instance.NightFactor : 0f;

        /// <summary>Virou noite (true) ou dia (false). Dispara no servidor e nos clientes.</summary>
        public static event Action<bool> NightChanged;

        [SerializeField] private DayNightSettings settings;
        [SerializeField] private Light sun;
        [SerializeField] private Light moon;
        [Tooltip("Material de céu (Skybox/Procedural). Uma cópia é usada durante o jogo, o original não muda.")]
        [SerializeField] private Material skybox;
        [Tooltip("Hora em que esta cena começa (-1 = a da ficha DayNightSettings). Um save do mundo tem prioridade.")]
        [SerializeField] private float startHourOverride = -1f;
        [Tooltip("Segundos entre mensagens de hora para os clientes.")]
        [Min(0.1f)] [SerializeField] private float syncInterval = 1f;
        [Min(1f)] [SerializeField] private float autosaveSeconds = 30f;

        private double _totalHours;
        private float _speed = 1f;
        private bool _serverLoaded;
        private float _syncTimer;
        private float _saveTimer;
        private ClientManager _registeredOn;
        private bool _hasNightState;
        private bool _wasNight;
        private Material _sky;

        public DayNightSettings Settings => settings;
        public double TotalHours => _totalHours;
        public float Hour => DayNightLogic.HourOfDay(_totalHours);
        public int Day => DayNightLogic.DayNumber(_totalHours);
        public float NightFactor { get; private set; }
        public bool IsNight => NightFactor >= 0.5f;
        public float Speed => _speed;
        public DayPhase Phase => settings != null ? DayNightLogic.Phase(Hour, settings) : DayPhase.Manha;

        /// <summary>Arquivo do save do mundo (por cena, como o do jogador).</summary>
        public static string WorldSlot => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + "_mundo";

        private float StartHour => startHourOverride >= 0f ? startHourOverride : (settings != null ? settings.startHour : 7f);

        private void Awake()
        {
            Instance = this;
            _totalHours = StartHour;
            if (skybox != null)
            {
                _sky = new Material(skybox) { name = skybox.name + " (jogo)" };
                RenderSettings.skybox = _sky;
            }
            if (sun != null)
                RenderSettings.sun = sun;
            ApplyVisuals();
        }

        private void OnEnable() => PlayerPersistence.Saved += OnPlayerSaved;

        private void OnDisable() => PlayerPersistence.Saved -= OnPlayerSaved;

        private void OnDestroy()
        {
            if (_registeredOn != null)
                _registeredOn.UnregisterBroadcast<DayNightSync>(OnSync);
            _registeredOn = null;
            if (Instance == this)
                Instance = null;
            if (_sky != null)
                Destroy(_sky);
        }

        private void OnApplicationQuit()
        {
            if (InstanceFinder.IsServerStarted)
                ServerSave();
        }

        private void Update()
        {
            if (settings == null)
                return;

            TryRegister();
            float dt = Time.deltaTime;

            if (InstanceFinder.IsServerStarted)
            {
                if (!_serverLoaded)
                {
                    _serverLoaded = true;
                    ServerLoad();
                    _saveTimer = autosaveSeconds;
                    Broadcast();
                }

                _totalHours = DayNightLogic.Advance(_totalHours, dt * _speed, settings);

                _syncTimer -= dt;
                if (_syncTimer <= 0f)
                    Broadcast();

                _saveTimer -= dt;
                if (_saveTimer <= 0f)
                {
                    _saveTimer = autosaveSeconds;
                    ServerSave();
                }
            }
            else
            {
                _serverLoaded = false;
                if (InstanceFinder.IsClientStarted)
                    _totalHours = DayNightLogic.Advance(_totalHours, dt * _speed, settings); // até a próxima mensagem
            }

            ApplyVisuals();
        }

        // ------------------------------------------------------------------ Rede

        private void TryRegister()
        {
            ClientManager cm = InstanceFinder.ClientManager;
            if (cm == null || cm == _registeredOn)
                return;
            if (_registeredOn != null)
                _registeredOn.UnregisterBroadcast<DayNightSync>(OnSync);
            cm.RegisterBroadcast<DayNightSync>(OnSync);
            _registeredOn = cm;
        }

        private void Broadcast()
        {
            _syncTimer = syncInterval;
            if (InstanceFinder.ServerManager != null && InstanceFinder.IsServerStarted)
                InstanceFinder.ServerManager.Broadcast(new DayNightSync { TotalHours = _totalHours, Speed = _speed });
        }

        private void OnSync(DayNightSync msg, Channel channel)
        {
            if (InstanceFinder.IsServerStarted)
                return; // o host já tem a hora certa
            _totalHours = msg.TotalHours;
            _speed = msg.Speed;
        }

        // ------------------------------------------------------------------ Comandos (servidor)

        /// <summary>(Servidor) pula para um pouco antes do próximo amanhecer/anoitecer. Devolve o aviso para a tela.</summary>
        public string ServerSkipToNextTransition()
        {
            _totalHours = DayNightLogic.SkipToNextTransition(_totalHours, settings, settings.debugSkipLeadHours);
            Broadcast();
            bool toNight = DayNightLogic.IsDaytime(Hour, settings);
            return $"Pulou para {DayNightLogic.FormatClock(_totalHours)} ({(toNight ? "vai anoitecer" : "vai amanhecer")})";
        }

        /// <summary>(Servidor) liga/desliga o tempo acelerado. Devolve o aviso para a tela.</summary>
        public string ServerToggleFastTime()
        {
            _speed = _speed > 1f ? 1f : settings.debugFastMultiplier;
            Broadcast();
            return _speed > 1f ? $"Tempo acelerado x{_speed:0}" : "Tempo normal";
        }

        // ------------------------------------------------------------------ Save

        private void OnPlayerSaved()
        {
            if (InstanceFinder.IsServerStarted)
                ServerSave();
        }

        private void ServerSave()
        {
            SaveSystem.SaveWorld(WorldSlot, new WorldSaveData { totalHours = _totalHours });
        }

        private void ServerLoad()
        {
            if (SaveSystem.TryLoadWorld(WorldSlot, out WorldSaveData data))
            {
                _totalHours = data.totalHours;
                Debug.Log($"[Mundo] Hora carregada do save: {DayNightLogic.FormatClock(_totalHours)}");
            }
            else
            {
                _totalHours = StartHour;
            }
        }

        // ------------------------------------------------------------------ Visual

        private void ApplyVisuals()
        {
            if (settings == null)
                return;

            float hour = Hour;
            float daylight = DayNightLogic.Daylight(hour, settings);
            NightFactor = 1f - daylight;
            float twilight = 1f - Mathf.Abs(daylight * 2f - 1f); // 1 bem no nascer/pôr do sol

            bool night = IsNight;
            if (_hasNightState && night != _wasNight)
                NightChanged?.Invoke(night);
            _wasNight = night;
            _hasNightState = true;

            if (sun != null)
            {
                float elevation = DayNightLogic.SunElevation(hour, settings);
                sun.transform.rotation = Quaternion.Euler(elevation, DayNightLogic.SunYaw(hour, settings), 0f);
                float height = Mathf.Clamp01(elevation / settings.sunMaxElevation);
                sun.color = Color.Lerp(settings.sunHorizonColor, settings.sunNoonColor, Mathf.Sqrt(height));
                sun.intensity = settings.sunIntensity * Mathf.Clamp01(elevation / 8f);
                sun.enabled = sun.intensity > 0.001f;
            }

            if (moon != null)
            {
                float elevation = DayNightLogic.MoonElevation(hour, settings);
                moon.transform.rotation = Quaternion.Euler(elevation, DayNightLogic.MoonYaw(hour, settings), 0f);
                moon.color = settings.moonColor;
                moon.intensity = settings.moonIntensity * Mathf.Clamp01(elevation / 8f);
                moon.enabled = moon.intensity > 0.001f;
            }

            Color ambient = Color.Lerp(settings.ambientNight, settings.ambientDay, daylight);
            ambient = Color.Lerp(ambient, settings.ambientTwilight, twilight * 0.6f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(ambient);
            RenderSettings.ambientProbe = sh;
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.15f, 1f, daylight);

            RenderSettings.fog = settings.fog;
            if (settings.fog)
            {
                Color fog = Color.Lerp(settings.fogNight, settings.fogDay, daylight);
                RenderSettings.fogMode = FogMode.Exponential;
                RenderSettings.fogColor = Color.Lerp(fog, settings.fogTwilight, twilight * 0.6f);
                RenderSettings.fogDensity = Mathf.Lerp(settings.fogDensityNight, settings.fogDensityDay, daylight);
            }

            if (_sky != null && _sky.HasProperty("_Exposure"))
                _sky.SetFloat("_Exposure", Mathf.Lerp(settings.skyExposureNight, settings.skyExposureDay, daylight));
        }
    }
}
