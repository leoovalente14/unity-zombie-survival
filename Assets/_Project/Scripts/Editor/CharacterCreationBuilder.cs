using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZombieSurvival.Character;
using ZombieSurvival.UI;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Seleção de personagem:
    /// - Data/AppearanceCatalog.asset: a lista de personagens fixos (preenchida a partir de Art/Models/Personagens).
    /// - Cena Criacao_Personagem: a primeira do jogo; "Jogar" abre o protótipo.
    ///
    /// Menu: Zombie Survival > Montar tela de seleção de personagem
    /// </summary>
    public static class CharacterCreationBuilder
    {
        internal const string CatalogPath = DataFolder + "/AppearanceCatalog.asset";
        private const string ScenePath = ScenesFolder + "/Criacao_Personagem.unity";
        private const string GameScene = "Teste_Prototipo";

        [MenuItem("Zombie Survival/Montar tela de seleção de personagem", priority = 1)]
        public static void Build()
        {
            if (!EnsureNewInputSystemEnabled())
                return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            try
            {
                // Garante o prefab do jogador atualizado (com o boneco da aparência) e o protótipo na lista de Build.
                PreparePlayerAssets();
                EditorUtility.DisplayProgressBar("Zombie Survival", "Montando a tela de seleção...", 0.8f);
                CreateScene();
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("[Zombie Survival] Tela de seleção montada em " + ScenePath + ".");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Zombie Survival",
                    "Pronto! A cena 'Criacao_Personagem' foi criada e aberta.\n\nAperte Play, escolha o personagem e clique em Jogar.\n" +
                    "(Se o protótipo ainda não foi montado, rode também 'Montar cena do protótipo completo'.)", "OK");
            }
        }

        /// <summary>Carrega o catálogo; se não existir, cria com o material das peças provisórias.</summary>
        internal static AppearanceCatalog GetOrCreateCatalog()
        {
            AppearanceCatalog catalog = GetOrCreateAsset<AppearanceCatalog>(CatalogPath);
            if (catalog.placeholderMaterial == null)
            {
                // Branco: a cor de cada bloco do boneco provisório vem por código (MaterialPropertyBlock).
                catalog.placeholderMaterial = GetOrCreateMaterial("M_Personagem", Color.white);
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            // Personagens de Art/Models/Personagens (sem nenhum, fica o boneco de blocos).
            PlayerModelAssets.Fill(catalog);
            return catalog;
        }

        private static void CreateScene()
        {
            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Recarrega pelo caminho: o Refresh Default Prefabs do FishNet pode ter descarregado o catálogo.
            AppearanceCatalog catalog = AssetDatabase.LoadAssetAtPath<AppearanceCatalog>(CatalogPath);
            if (catalog == null)
                catalog = GetOrCreateCatalog();

            // Câmera: boneco do lado direito da tela (o painel fica à esquerda).
            Camera cam = Camera.main;
            cam.transform.SetPositionAndRotation(new Vector3(-0.8f, 1.1f, -2.8f), Quaternion.Euler(4f, 0f, 0f));
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.16f, 0.19f, 0.18f);
            cam.nearClipPlane = 0.05f;

            Light sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(35f, 30f, 0f);
                sun.shadows = LightShadows.Soft;
            }
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.6f);

            // Chão redondo.
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Chao";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.position = new Vector3(0f, -0.02f, 0f);
            floor.transform.localScale = new Vector3(2.2f, 0.02f, 2.2f);
            floor.GetComponent<Renderer>().sharedMaterial = GetOrCreateMaterial("M_Chao_Criacao", new Color(0.3f, 0.33f, 0.3f));

            // Boneco de pré-visualização, de frente para a câmera.
            GameObject previewGo = new GameObject("Preview_Personagem");
            previewGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, 180f, 0f));
            CharacterVisual preview = previewGo.AddComponent<CharacterVisual>();
            SetSerialized(preview, "catalog", catalog);

            // Tela.
            GameObject canvasGo = new GameObject("Canvas_Criacao", typeof(RectTransform));
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform screenRt = new GameObject("Tela_Criacao", typeof(RectTransform)).GetComponent<RectTransform>();
            screenRt.SetParent(canvasGo.transform, false);
            UiFactory.Stretch(screenRt);
            CharacterCreationScreen screen = screenRt.gameObject.AddComponent<CharacterCreationScreen>();
            SerializedObject so = new SerializedObject(screen);
            so.FindProperty("preview").objectReferenceValue = preview;
            so.FindProperty("turntable").objectReferenceValue = previewGo.transform;
            so.FindProperty("previewCamera").objectReferenceValue = cam;
            so.FindProperty("gameScene").stringValue = GameScene;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildFirst(ScenePath);
        }

        /// <summary>A tela de criação é a primeira cena do jogo (índice 0 da lista de Build).</summary>
        private static void AddSceneToBuildFirst(string scenePath)
        {
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(scenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(s => s.path != scenePath))
                .ToArray();
        }

        [MenuItem("Zombie Survival/Apagar personagem salvo", priority = 21)]
        public static void DeleteSavedAppearance()
        {
            AppearanceStore.Delete();
            Debug.Log("[Zombie Survival] Personagem escolhido apagado (volta para o primeiro da lista).");
        }
    }
}
