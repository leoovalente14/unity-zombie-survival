using System.Collections.Generic;
using FishNet;
using UnityEngine;

namespace ZombieSurvival.Zombies
{
    /// <summary>
    /// Mantém uma quantidade de zumbis viva na área (só no servidor). Quando um morre, outro nasce
    /// depois de respawnSeconds num ponto longe dos jogadores.
    /// </summary>
    public sealed class ZombieSpawner : MonoBehaviour
    {
        /// <summary>Spawner da cena (para os atalhos de teste).</summary>
        public static ZombieSpawner Instance { get; private set; }

        [System.Serializable]
        public struct Option
        {
            public ZombieController prefab;
            [Min(0f)] public float chance;
        }

        [SerializeField] private List<Option> options = new List<Option>();
        [SerializeField] private Transform[] points = new Transform[0];
        [Min(0)] [SerializeField] private int maxAlive = 8;
        [Min(0f)] [SerializeField] private float respawnSeconds = 20f;
        [Tooltip("Não nasce zumbi a menos disto de um jogador.")]
        [Min(0f)] [SerializeField] private float minDistanceFromPlayers = 15f;

        private readonly List<ZombieController> _alive = new List<ZombieController>();
        private float _timer;
        private bool _started;

        public IReadOnlyList<Option> Options => options;

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (!InstanceFinder.IsServerStarted)
            {
                _started = false;
                return;
            }

            _alive.RemoveAll(z => z == null || !z.IsAlive);

            if (!_started)
            {
                // Começo da partida: enche tudo de uma vez.
                _started = true;
                for (int i = 0; i < maxAlive; i++)
                    SpawnAtRandomPoint(ignoreDistance: true);
                return;
            }

            if (_alive.Count >= maxAlive)
            {
                _timer = respawnSeconds;
                return;
            }

            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = respawnSeconds;
                SpawnAtRandomPoint(ignoreDistance: false);
            }
        }

        /// <summary>Cria um zumbi numa posição (servidor). optionIndex -1 = sorteia.</summary>
        public ZombieController Spawn(Vector3 position, int optionIndex = -1)
        {
            if (!InstanceFinder.IsServerStarted || options.Count == 0)
                return null;

            if (optionIndex < 0 || optionIndex >= options.Count)
            {
                float[] weights = new float[options.Count];
                for (int i = 0; i < options.Count; i++)
                    weights[i] = options[i].prefab != null ? options[i].chance : 0f;
                optionIndex = Loot.LootLogic.PickIndex(weights, Random.value);
                if (optionIndex < 0)
                    return null;
            }

            ZombieController prefab = options[optionIndex].prefab;
            if (prefab == null)
                return null;

            ZombieController z = Instantiate(prefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            InstanceFinder.ServerManager.Spawn(z.gameObject);
            _alive.Add(z);
            return z;
        }

        private void SpawnAtRandomPoint(bool ignoreDistance)
        {
            if (points.Length == 0)
                return;

            for (int attempt = 0; attempt < 10; attempt++)
            {
                Transform p = points[Random.Range(0, points.Length)];
                if (p == null)
                    continue;
                if (Building.Territory.KeepsZombiesAway(p.position))
                    continue; // base de jogador
                if (!ignoreDistance && IsNearPlayer(p.position))
                    continue;
                Spawn(p.position);
                return;
            }
        }

        private bool IsNearPlayer(Vector3 position)
        {
            foreach (Vitals.PlayerVitals player in Vitals.PlayerVitals.ServerPlayers)
            {
                if (player != null && Vector3.Distance(player.transform.position, position) < minDistanceFromPlayers)
                    return true;
            }
            return false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.8f);
            foreach (Transform p in points)
            {
                if (p != null)
                    Gizmos.DrawWireSphere(p.position + Vector3.up, 0.5f);
            }
        }
    }
}
