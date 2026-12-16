using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieSurvival.Zombies
{
    /// <summary>
    /// Gera o "mapa de caminhada" dos zumbis (NavMesh) quando a cena abre, a partir da geometria
    /// dentro de levelRoot. Assim não precisamos de pacote extra nem de "bake" manual.
    /// Mais tarde, com o mapa de verdade, dá para trocar por um NavMesh pré-calculado.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public sealed class RuntimeNavMeshBaker : MonoBehaviour
    {
        [Tooltip("Objeto pai do cenário (chão, paredes, prédios).")]
        [SerializeField] private Transform levelRoot;
        [SerializeField] private Vector3 boundsSize = new Vector3(200f, 40f, 200f);

        private NavMeshDataInstance _instance;

        private void Awake()
        {
            Transform root = levelRoot != null ? levelRoot : transform;
            List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(root, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            // Áreas invisíveis (triggers) não são chão nem parede.
            sources.RemoveAll(s => s.component is Collider c && c.isTrigger);

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            Bounds bounds = new Bounds(root.position, boundsSize);
            NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            _instance = NavMesh.AddNavMeshData(data);
        }

        private void OnDestroy()
        {
            if (_instance.valid)
                _instance.Remove();
        }
    }
}
