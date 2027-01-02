using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Modelos 3D dos itens (Art/Models/Itens/&lt;id do item&gt;.fbx) e dos móveis (Art/Models/Moveis/&lt;prefab&gt;.fbx).
    /// Todos usam o mesmo material, com uma paleta de cores (Art/Textures/Paleta_Itens.png).
    /// </summary>
    internal static class ItemModelAssets
    {
        internal const string ItemsFolder = "Assets/_Project/Art/Models/Itens";
        internal const string FurnitureFolder = "Assets/_Project/Art/Models/Moveis";
        internal const string PalettePath = "Assets/_Project/Art/Textures/Paleta_Itens.png";
        internal const string CatalogPath = DataFolder + "/ItemModelCatalog.asset";
        private const string BagModel = "_sacola";

        // Modelados em pé; no chão ficam deitados, com a frente para cima.
        private static readonly HashSet<string> LyingItems = new HashSet<string>
        {
            "taco", "machado", "faca", "rifle", "jaqueta", "casaco_inverno", "calca_jeans", "calca_termica",
            "martelo", "lanca", "taco_pregos", "picareta", "machado_pedra", "picareta_pedra", "luvas_la", "luvas_trabalho",
        };

        internal static Material PrepareMaterial()
        {
            Material mat = GetOrCreateMaterial("M_Paleta_Itens", Color.white);
            Texture2D palette = AssetDatabase.LoadAssetAtPath<Texture2D>(PalettePath);
            if (palette == null)
            {
                Debug.LogWarning("[Zombie Survival] Paleta dos itens não encontrada em " + PalettePath);
                return mat;
            }
            if (mat.GetTexture("_BaseMap") != palette)
            {
                mat.SetTexture("_BaseMap", palette);
                mat.SetFloat("_Smoothness", 0f);
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        /// <summary>Depois de pôr um modelo ou ícone novo na pasta, sem remontar as cenas.</summary>
        [MenuItem("Zombie Survival/Atualizar modelos e ícones dos itens")]
        public static void Refresh()
        {
            PrepareCatalog();
            ItemIcons.LinkAll(); // também salva
        }

        /// <summary>Lê a pasta de modelos e preenche o catálogo (id do item -> modelo e pose no chão).</summary>
        internal static ItemModelCatalog PrepareCatalog()
        {
            ItemModelCatalog catalog = GetOrCreateAsset<ItemModelCatalog>(CatalogPath);
            List<ItemModelCatalog.Entry> entries = new List<ItemModelCatalog.Entry>();
            ItemModelCatalog.Entry bag = default;

            if (AssetDatabase.IsValidFolder(ItemsFolder))
            {
                List<string> paths = new List<string>();
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { ItemsFolder }))
                    paths.Add(AssetDatabase.GUIDToAssetPath(guid));
                paths.Sort(System.StringComparer.Ordinal);

                foreach (string path in paths)
                {
                    string id = Path.GetFileNameWithoutExtension(path);
                    if (!TryMakeEntry(id, AssetDatabase.LoadAssetAtPath<GameObject>(path), out ItemModelCatalog.Entry entry))
                        Debug.LogWarning("[Zombie Survival] Modelo de item sem malha: " + path);
                    else if (id == BagModel)
                        bag = entry;
                    else
                        entries.Add(entry);
                }
            }

            catalog.Set(PrepareMaterial(), bag, entries);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        private static bool TryMakeEntry(string id, GameObject model, out ItemModelCatalog.Entry entry)
        {
            entry = default;
            MeshFilter filter = model != null ? model.GetComponentInChildren<MeshFilter>() : null;
            if (filter == null || filter.sharedMesh == null)
                return false;

            Quaternion pose = LyingItems.Contains(id) ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
            Quaternion rotation = pose * filter.transform.rotation;
            Vector3 scale = filter.transform.lossyScale;

            // Centraliza no ponto do item e encosta a parte de baixo no chão.
            Bounds b = filter.sharedMesh.bounds;
            Matrix4x4 m = Matrix4x4.TRS(Vector3.zero, rotation, scale);
            Bounds posed = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
                posed.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, corner)));
            }

            entry = new ItemModelCatalog.Entry
            {
                itemId = id,
                mesh = filter.sharedMesh,
                rotation = rotation,
                scale = scale,
                uprightRotation = filter.transform.rotation,
                position = new Vector3(-posed.center.x, -posed.min.y, -posed.center.z),
                size = posed.size,
            };
            return true;
        }

        /// <summary>
        /// Coloca o modelo do móvel dentro do prefab e liga as portas. Peças chamadas "Porta..." giram para os lados
        /// e "Tampa..." gira para cima. Devolve falso se o modelo não estiver no projeto.
        /// </summary>
        internal static bool TryAddFurniture(string prefabName, GameObject root)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(FurnitureFolder + "/" + prefabName + ".fbx");
            if (asset == null)
                return false;

            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
            visual.name = "Visual";
            Material mat = PrepareMaterial();
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>())
                r.sharedMaterial = mat;

            List<ContainerDoors.Door> doors = new List<ContainerDoors.Door>();
            foreach (MeshFilter part in visual.GetComponentsInChildren<MeshFilter>())
            {
                // O sinal do ângulo sai da posição da peça em relação à dobradiça: sempre abre para a frente (+Z) ou para cima.
                Vector3 center = part.sharedMesh.bounds.center;
                if (part.name.StartsWith("Porta"))
                    doors.Add(new ContainerDoors.Door { pivot = part.transform, openAngles = new Vector3(0f, center.x < 0f ? 105f : -105f, 0f) });
                else if (part.name.StartsWith("Tampa"))
                    doors.Add(new ContainerDoors.Door { pivot = part.transform, openAngles = new Vector3(center.z > 0f ? -75f : 75f, 0f, 0f) });
            }
            if (doors.Count > 0)
                root.AddComponent<ContainerDoors>().SetDoors(doors);
            return true;
        }
    }

    /// <summary>Importação dos modelos de itens e móveis: sombreado facetado, sem material próprio e sem animação.</summary>
    internal sealed class ItemModelImporter : AssetPostprocessor
    {
        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ItemModelAssets.ItemsFolder + "/") && !assetPath.StartsWith(ItemModelAssets.FurnitureFolder + "/")
                && !assetPath.StartsWith(ResourceAssets.NatureFolder + "/") && !assetPath.StartsWith(BuildingAssets.ModelsFolder + "/"))
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importNormals = ModelImporterNormals.Calculate;
            importer.normalSmoothingAngle = 0f; // cada face com a sua luz: visual facetado
            importer.importTangents = ModelImporterTangents.None;
        }

        private void OnPreprocessTexture()
        {
            if (assetPath != ItemModelAssets.PalettePath)
                return;

            // Quadradinhos de cor pura: sem mistura entre vizinhos.
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
