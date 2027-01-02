using System.Collections.Generic;
using System.Linq;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Gathering;
using ZombieSurvival.Items;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Prefabs da coleta (Sistema 17), a partir de Art/Models/Natureza/&lt;prefab&gt;.fbx.
    /// Cada modelo tem duas peças: "Cheio" (com material) e "Vazio" (toco, entulho).
    /// </summary>
    internal static class ResourceAssets
    {
        internal const string NatureFolder = "Assets/_Project/Art/Models/Natureza";

        internal static ResourceNode[] CreatePrefabs(Dictionary<string, ItemDefinition> items)
        {
            Color wood = new Color(0.64f, 0.45f, 0.27f), stone = new Color(0.6f, 0.59f, 0.57f), metal = new Color(0.55f, 0.35f, 0.22f);
            return new[]
            {
                Create("Arvore_Pinheiro", ResourceKind.Madeira, items["madeira"], 12, 5f, 600f, wood, falls: true, trunk: new Vector2(0.24f, 4f)),
                Create("Arvore_Carvalho", ResourceKind.Madeira, items["madeira"], 16, 6f, 600f, wood, falls: true, trunk: new Vector2(0.3f, 3f)),
                Create("Rocha", ResourceKind.Pedra, items["pedra"], 12, 5f, 600f, stone, falls: false, trunk: Vector2.zero),
                Create("Carcaca_Carro", ResourceKind.Metal, items["sucata_metal"], 8, 8f, 900f, metal, falls: false, trunk: Vector2.zero),
            };
        }

        private static ResourceNode Create(string name, ResourceKind kind, ItemDefinition item, int units, float xp, float respawn, Color chips, bool falls, Vector2 trunk)
        {
            GameObject root = new GameObject(name);
            try
            {
                root.AddComponent<NetworkObject>();
                ResourceNode node = root.AddComponent<ResourceNode>();

                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(NatureFolder + "/" + name + ".fbx");
                Transform full, empty;
                if (asset != null)
                {
                    GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                    PrefabUtility.UnpackPrefabInstance(visual, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                    Transform[] parts = visual.GetComponentsInChildren<Transform>(true);
                    full = Wrap("Cheio", root.transform, parts.First(t => t.name.StartsWith("Cheio")));
                    empty = Wrap("Vazio", root.transform, parts.First(t => t.name.StartsWith("Vazio")));
                    Object.DestroyImmediate(visual);
                    Material mat = ItemModelAssets.PrepareMaterial();
                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
                        r.sharedMaterial = mat;
                }
                else
                {
                    Debug.LogWarning($"[Zombie Survival] Modelo de '{name}' não encontrado; usando um bloco.");
                    full = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
                    full.SetParent(root.transform, false);
                    full.localPosition = Vector3.up * 0.5f;
                    Object.DestroyImmediate(full.GetComponent<Collider>());
                    empty = new GameObject("Vazio").transform;
                    empty.SetParent(root.transform, false);
                }

                NavMeshObstacle obstacle = root.AddComponent<NavMeshObstacle>();
                obstacle.carving = true;
                if (trunk.x > 0f)
                {
                    // Só o tronco é sólido: dá para andar embaixo das folhas.
                    CapsuleCollider capsule = full.gameObject.AddComponent<CapsuleCollider>();
                    capsule.radius = trunk.x;
                    capsule.height = trunk.y;
                    capsule.center = Vector3.up * (trunk.y * 0.5f - trunk.x);
                    obstacle.shape = NavMeshObstacleShape.Capsule;
                    obstacle.radius = trunk.x;
                    obstacle.height = 2f;
                    obstacle.center = Vector3.up;
                }
                else
                {
                    Bounds bounds = new Bounds(Vector3.up * 0.5f, Vector3.zero);
                    foreach (MeshFilter mesh in full.GetComponentsInChildren<MeshFilter>())
                    {
                        MeshCollider col = mesh.gameObject.AddComponent<MeshCollider>();
                        col.sharedMesh = mesh.sharedMesh;
                        col.convex = true;
                        bounds.Encapsulate(mesh.GetComponent<Renderer>().bounds);
                    }
                    obstacle.shape = NavMeshObstacleShape.Box;
                    obstacle.center = bounds.center;
                    obstacle.size = bounds.size * 0.9f;
                }
                empty.gameObject.SetActive(false);

                SerializedObject so = new SerializedObject(node);
                so.FindProperty("kind").enumValueIndex = (int)kind;
                so.FindProperty("item").objectReferenceValue = item;
                so.FindProperty("units").intValue = units;
                so.FindProperty("xpReward").floatValue = xp;
                so.FindProperty("respawnSeconds").floatValue = respawn;
                so.FindProperty("full").objectReferenceValue = full;
                so.FindProperty("empty").objectReferenceValue = empty.gameObject;
                so.FindProperty("falls").boolValue = falls;
                so.FindProperty("chipColor").colorValue = chips;
                so.ApplyModifiedPropertiesWithoutUndo();

                EnsureFolder(PrefabsFolder);
                return PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/" + name + ".prefab").GetComponent<ResourceNode>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Pai sem rotação própria: o código gira e encolhe o pai, e o giro de importação do FBX fica na peça.</summary>
        private static Transform Wrap(string name, Transform root, Transform part)
        {
            Transform holder = new GameObject(name).transform;
            holder.SetParent(root, false);
            part.SetParent(holder, true);
            return holder;
        }

        internal static void Point(GameObject parent, string prefab, Vector3 position, float yaw, float scale)
        {
            GameObject go = new GameObject("Ponto_" + prefab);
            go.transform.SetParent(parent.transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            ResourcePoint p = go.AddComponent<ResourcePoint>();
            SerializedObject so = new SerializedObject(p);
            so.FindProperty("prefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/" + prefab + ".prefab").GetComponent<ResourceNode>();
            so.FindProperty("scale").floatValue = scale;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
