using FishNet;
using UnityEngine;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;

namespace ZombieSurvival.Loot
{
    /// <summary>
    /// Ponto do mapa onde aparece loot. Só o servidor sorteia e cria o item.
    /// Quando alguém pega tudo, espera respawnSeconds e sorteia de novo.
    /// </summary>
    public sealed class LootSpawnPoint : MonoBehaviour
    {
        [SerializeField] private LootTable table;
        [SerializeField] private WorldItem prefab;
        [Tooltip("Segundos até reaparecer depois de pego.")]
        [Min(1f)] [SerializeField] private float respawnSeconds = 60f;
        [Tooltip("Chance (0-1) de o ponto ter algo a cada sorteio.")]
        [Range(0f, 1f)] [SerializeField] private float spawnChance = 1f;

        private WorldItem _current;
        private float _timer;

        public float RespawnSeconds => respawnSeconds;

        private void Update()
        {
            if (!InstanceFinder.IsServerStarted || table == null || prefab == null)
                return;

            if (_current != null)
                return;

            _timer -= Time.deltaTime;
            if (_timer > 0f)
                return;

            _timer = respawnSeconds;
            if (Random.value > spawnChance || !table.Roll(out var item, out int count))
                return;

            _current = WorldItem.ServerSpawn(prefab, InstanceFinder.NetworkManager,
                new[] { new ItemStackData { ItemId = item.id, Count = count, Wear = DurabilityLogic.LootWear(item, Random.value) } }, false, transform.position);
            _current.ServerEmptied += OnEmptied;
        }

        private void OnEmptied(WorldItem item)
        {
            item.ServerEmptied -= OnEmptied;
            _current = null;
            _timer = respawnSeconds;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.15f, new Vector3(0.5f, 0.3f, 0.5f));
        }
    }
}
