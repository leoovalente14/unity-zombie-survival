using FishNet;
using UnityEngine;

namespace ZombieSurvival.Loot
{
    /// <summary>
    /// Lugar do mapa onde fica um armário/caixa. Quando o servidor liga, ele cria o armário de rede aqui
    /// (mesmo esquema do LootSpawnPoint: a cena só guarda pontos, os objetos de rede nascem em tempo de jogo).
    /// </summary>
    public sealed class LootContainerPoint : MonoBehaviour
    {
        [SerializeField] private LootContainer prefab;
        [SerializeField] private string title = "Armário";
        [Min(1)] [SerializeField] private int width = 5;
        [Min(1)] [SerializeField] private int height = 4;
        [SerializeField] private LootTable table;
        [Min(0)] [SerializeField] private int minRolls = 2;
        [Min(0)] [SerializeField] private int maxRolls = 4;
        [Min(1f)] [SerializeField] private float respawnSeconds = 120f;

        private LootContainer _spawned;

        private void Update()
        {
            if (_spawned != null || prefab == null || !InstanceFinder.IsServerStarted)
                return;

            _spawned = Instantiate(prefab, transform.position, transform.rotation);
            _spawned.ServerConfigure(title, width, height, table, minRolls, maxRolls, respawnSeconds);
            InstanceFinder.ServerManager.Spawn(_spawned.gameObject);
            enabled = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 0.4f, 0.2f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(new Vector3(0f, 1f, 0f), new Vector3(1f, 2f, 0.6f));
        }
    }
}
