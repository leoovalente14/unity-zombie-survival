using FishNet;
using UnityEngine;

namespace ZombieSurvival.Gathering
{
    /// <summary>Lugar do mapa onde nasce uma árvore, rocha ou carcaça (a cena guarda só o ponto, como nos armários).</summary>
    public sealed class ResourcePoint : MonoBehaviour
    {
        [SerializeField] private ResourceNode prefab;
        [Min(0.1f)] [SerializeField] private float scale = 1f;

        private void Update()
        {
            if (prefab == null || !InstanceFinder.IsServerStarted)
                return;
            ResourceNode node = Instantiate(prefab, transform.position, transform.rotation);
            node.transform.localScale = Vector3.one * scale;
            InstanceFinder.ServerManager.Spawn(node.gameObject);
            enabled = false;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 0.3f, 0.8f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up, 0.6f);
        }
    }
}
