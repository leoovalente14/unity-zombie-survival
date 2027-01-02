using FishNet;
using FishNet.Object;
using UnityEngine;

namespace ZombieSurvival.Interaction
{
    /// <summary>Lugar do mapa onde o servidor cria um objeto de rede fixo (bancada...). A cena guarda só o ponto.</summary>
    public sealed class NetworkSpawnPoint : MonoBehaviour
    {
        [SerializeField] private NetworkObject prefab;

        private void Update()
        {
            if (prefab == null || !InstanceFinder.IsServerStarted)
                return;
            InstanceFinder.ServerManager.Spawn(Instantiate(prefab, transform.position, transform.rotation));
            enabled = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.7f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.5f, Vector3.one);
        }
    }
}
