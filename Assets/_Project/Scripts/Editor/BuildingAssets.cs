using System;
using System.Collections.Generic;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Building;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Temperature;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Dados e prefabs da construção (Sistema 19): BuildingSettings, a construção vazia e os objetos que se colocam no chão.
    /// Modelos das peças: Art/Models/Construcao/&lt;PieceKind&gt;_&lt;PieceTier&gt;.fbx. Modelos dos objetos: Art/Models/Moveis.
    /// </summary>
    internal static class BuildingAssets
    {
        internal const string ModelsFolder = "Assets/_Project/Art/Models/Construcao";
        internal const string SettingsPath = DataFolder + "/BuildingSettings.asset";

        /// <returns>Prefabs para a lista de rede.</returns>
        internal static List<NetworkObject> Create(Dictionary<string, ItemDefinition> items)
        {
            BuildingSettings settings = PrepareSettings(items);
            Vector3 bench = new Vector3(1.8f, 0.95f, 0.8f);
            List<NetworkObject> prefabs = new List<NetworkObject>
            {
                settings.buildingPrefab,
                CreatePlaceable("Bancada_Carpintaria", items["bancada_carpintaria"], bench, go => AddBench(go, BenchKind.Carpintaria)),
                CreatePlaceable("Bancada_Metal", items["bancada_metal"], bench, go => AddBench(go, BenchKind.Metalurgia)),
                CreatePlaceable("Bancada_Armas", items["bancada_armas"], bench, go => AddBench(go, BenchKind.Armas)),
                CreatePlaceable("Bau", items["bau"], new Vector3(1.1f, 0.7f, 0.6f), go =>
                {
                    SerializedObject so = new SerializedObject(go.AddComponent<LootContainer>());
                    so.FindProperty("title").stringValue = "Baú";
                    so.FindProperty("width").intValue = 8;
                    so.FindProperty("height").intValue = 6;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }),
                CreatePlaceable("Armario_Base", items["armario_base"], new Vector3(1f, 1.5f, 0.5f), go => SetSerialized(go.AddComponent<Territory>(), "settings", settings)),
                CreatePlaceable("Cama", items["cama"], new Vector3(1f, 0.5f, 2f), go => go.AddComponent<Bed>()),
                CreatePlaceable("Fogueira", items["fogueira"], new Vector3(1.1f, 0.35f, 1.1f), AddCampfire),
            };
            return prefabs;
        }

        private static void AddBench(GameObject go, BenchKind kind)
        {
            SerializedObject so = new SerializedObject(go.AddComponent<Workbench>());
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddCampfire(GameObject go)
        {
            AddBench(go, BenchKind.Cozinha);
            Light light = new GameObject("Luz_Fogo").AddComponent<Light>();
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = Vector3.up * 0.9f;
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.range = 9f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            SetSerialized(go.AddComponent<HeatSource>(), "flameLight", light);
        }

        private static BuildingSettings PrepareSettings(Dictionary<string, ItemDefinition> items)
        {
            BuildingSettings s = GetOrCreateAsset<BuildingSettings>(SettingsPath);
            if (s.costs.Count == 0)
            {
                // Na ordem de PieceKind: madeira para construir, pedra e metal para melhorar.
                foreach ((int wood, int stone, int metal) in new[] { (4, 4, 2), (3, 3, 2), (3, 3, 2), (3, 3, 2), (3, 3, 2), (4, 4, 2), (2, 2, 1) })
                    s.costs.Add(new BuildingSettings.PieceCost { wood = wood, stone = stone, metal = metal });
            }
            s.wood = items["madeira"];
            s.stone = items["pedra"];
            s.metal = items["sucata_metal"];
            s.material = ItemModelAssets.PrepareMaterial();
            s.models.Clear();
            foreach (PieceKind kind in Enum.GetValues(typeof(PieceKind)))
            {
                foreach (PieceTier tier in Enum.GetValues(typeof(PieceTier)))
                {
                    GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsFolder}/{kind}_{tier}.fbx");
                    if (model == null)
                        Debug.LogWarning($"[Zombie Survival] Modelo da peça {kind}_{tier} não encontrado em {ModelsFolder}.");
                    s.models.Add(model);
                }
            }

            GameObject root = new GameObject("Construcao");
            try
            {
                root.AddComponent<NetworkObject>();
                SetSerialized(root.AddComponent<Building.Building>(), "settings", s);
                EnsureFolder(PrefabsFolder);
                s.buildingPrefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/Construcao.prefab").GetComponent<NetworkObject>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            EditorUtility.SetDirty(s);
            return s;
        }

        /// <summary>Objeto que o jogador coloca no chão: modelo de Art/Models/Moveis, colisão em caixa e o item que ele vira.</summary>
        private static NetworkObject CreatePlaceable(string name, ItemDefinition item, Vector3 size, Action<GameObject> setup)
        {
            GameObject root = new GameObject(name);
            try
            {
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.size = size;
                box.center = Vector3.up * (size.y * 0.5f);
                NavMeshObstacle obstacle = root.AddComponent<NavMeshObstacle>();
                obstacle.carving = true;
                obstacle.size = size;
                obstacle.center = box.center;
                root.AddComponent<NetworkObject>();
                SetSerialized(root.AddComponent<Placeable>(), "item", item);
                setup(root);

                if (!ItemModelAssets.TryAddFurniture(name, root))
                {
                    Debug.LogWarning($"[Zombie Survival] Modelo de '{name}' não encontrado; usando o bloco simples.");
                    GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    body.name = "Visual";
                    Object.DestroyImmediate(body.GetComponent<Collider>());
                    body.transform.SetParent(root.transform, false);
                    body.transform.localScale = size;
                    body.transform.localPosition = box.center;
                }
                EnsureFolder(PrefabsFolder);
                NetworkObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/" + name + ".prefab").GetComponent<NetworkObject>();
                if (item.places != prefab)
                {
                    item.places = prefab;
                    EditorUtility.SetDirty(item);
                }
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
