using System.Collections.Generic;
using System.IO;
using System.Linq;
using FishNet.Component.Spawning;
using FishNet.Managing;
using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using ZombieSurvival.Character;
using ZombieSurvival.Combat;
using ZombieSurvival.Crafting;
using ZombieSurvival.Firearms;
using ZombieSurvival.Debugging;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Networking;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Building;
using ZombieSurvival.Diseases;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Monta tudo o que o teste de movimento precisa, com um clique:
    /// URP, materiais, configurações de movimento, prefab do jogador e a cena de teste.
    ///
    /// Por que um script e não arquivos prontos? Cenas e prefabs do Unity guardam IDs internos
    /// que só o editor gera com segurança. Assim o próprio Unity cria tudo do jeito certo
    /// na sua versão, e depois é só commitar o resultado.
    ///
    /// Menu: Zombie Survival > Montar cena de teste de movimento
    /// </summary>
    public static class MovementTestSceneBuilder
    {
        internal const string Root = "Assets/_Project";
        internal const string SettingsFolder = Root + "/Settings";
        internal const string MaterialsFolder = Root + "/Materials";
        internal const string DataFolder = Root + "/Data";
        internal const string PrefabsFolder = Root + "/Prefabs";
        internal const string ScenesFolder = Root + "/Scenes";

        private const string RendererPath = SettingsFolder + "/URP_Renderer.asset";
        private const string PipelinePath = SettingsFolder + "/URP_PipelineAsset.asset";
        private const string MovementSettingsPath = DataFolder + "/MovementSettings.asset";
        private const string ProgressionSettingsPath = DataFolder + "/ProgressionSettings.asset";
        private const string StaminaSettingsPath = DataFolder + "/StaminaSettings.asset";
        private const string VitalsSettingsPath = DataFolder + "/VitalsSettings.asset";
        private const string TemperatureSettingsPath = DataFolder + "/TemperatureSettings.asset";
        private const string DiseaseSettingsPath = DataFolder + "/DiseaseSettings.asset";
        private const string PlayerPrefabPath = PrefabsFolder + "/Jogador.prefab";
        private const string ScenePath = ScenesFolder + "/Teste_Movimento.unity";

        [MenuItem("Zombie Survival/Montar cena de teste de movimento", priority = 0)]
        public static void Build()
        {
            if (!EnsureNewInputSystemEnabled())
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            try
            {
                PlayerAssets player = PreparePlayerAssets();

                EditorUtility.DisplayProgressBar("Zombie Survival", "Montando a cena...", 0.8f);
                Material ground = GetOrCreateMaterial("M_Chao", new Color(0.42f, 0.47f, 0.40f));
                Material obstacle = GetOrCreateMaterial("M_Obstaculo", new Color(0.85f, 0.55f, 0.25f));
                Material ramp = GetOrCreateMaterial("M_Rampa", new Color(0.30f, 0.50f, 0.80f));
                Material blocked = GetOrCreateMaterial("M_Bloqueado", new Color(0.75f, 0.25f, 0.25f));
                Material tunnel = GetOrCreateMaterial("M_Tunel", new Color(0.55f, 0.35f, 0.70f));
                CreateScene(player.Prefab, player.SpawnablePrefabs, ground, obstacle, ramp, blocked, tunnel);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (Application.isBatchMode)
            {
                Debug.Log("[Zombie Survival] Cena de teste montada em " + ScenePath + ".");
                return;
            }

            Debug.Log("[Zombie Survival] Cena de teste montada em " + ScenePath + ". Aperte Play!");
            EditorUtility.DisplayDialog("Zombie Survival",
                "Pronto! A cena 'Teste_Movimento' foi criada e aberta.\n\nAperte o botão Play (▶) no topo do Unity para testar.",
                "OK");
        }

        /// <summary>O que toda cena de teste com o jogador precisa.</summary>
        internal struct PlayerAssets
        {
            public NetworkObject Prefab;
            public PrefabObjects SpawnablePrefabs;
            public PrototypeAssets.Result Proto;
        }

        /// <summary>
        /// Prepara URP, configurações (movimento, stamina, necessidades) e o prefab do jogador,
        /// e registra o prefab na rede. Usado por todas as cenas de teste.
        /// </summary>
        internal static PlayerAssets PreparePlayerAssets()
        {
            EditorUtility.DisplayProgressBar("Zombie Survival", "Configurando URP...", 0.1f);
            EnsureUrp();

            EditorUtility.DisplayProgressBar("Zombie Survival", "Criando materiais...", 0.3f);
            Material player = GetOrCreateMaterial("M_Jogador", new Color(0.95f, 0.80f, 0.30f));
            Material visor = GetOrCreateMaterial("M_Visor", new Color(0.15f, 0.15f, 0.18f));

            EditorUtility.DisplayProgressBar("Zombie Survival", "Criando configurações...", 0.4f);
            MovementSettings movementSettings = GetOrCreateAsset<MovementSettings>(MovementSettingsPath);
            StaminaSettings staminaSettings = GetOrCreateAsset<StaminaSettings>(StaminaSettingsPath);
            VitalsSettings vitalsSettings = GetOrCreateAsset<VitalsSettings>(VitalsSettingsPath);

            EditorUtility.DisplayProgressBar("Zombie Survival", "Criando itens, loot e zumbis...", 0.45f);
            PrototypeAssets.Result proto = PrototypeAssets.Prepare();

            EditorUtility.DisplayProgressBar("Zombie Survival", "Criando prefab do jogador...", 0.5f);
            NetworkObject playerPrefab = CreatePlayerPrefab(movementSettings, staminaSettings, vitalsSettings, player, visor, proto);

            EditorUtility.DisplayProgressBar("Zombie Survival", "Registrando prefabs na rede (FishNet)...", 0.6f);
            List<NetworkObject> networkPrefabs = new List<NetworkObject> { playerPrefab };
            networkPrefabs.AddRange(proto.NetworkPrefabs);
            PrefabObjects spawnablePrefabs = GetDefaultPrefabObjects(networkPrefabs);

            return new PlayerAssets { Prefab = playerPrefab, SpawnablePrefabs = spawnablePrefabs, Proto = proto };
        }

        // ------------------------------------------------------------------ Input System

        internal static bool EnsureNewInputSystemEnabled()
        {
#if ENABLE_INPUT_SYSTEM
            return true;
#else
            Object playerSettings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (playerSettings != null)
            {
                SerializedObject so = new SerializedObject(playerSettings);
                SerializedProperty handler = so.FindProperty("activeInputHandler");
                if (handler != null)
                {
                    handler.intValue = 1; // 1 = Input System (novo)
                    so.ApplyModifiedPropertiesWithoutUndo();
                    AssetDatabase.SaveAssets();
                }
            }

            if (EditorUtility.DisplayDialog("Zombie Survival",
                    "O projeto precisa usar o Input System novo. Já deixei configurado, mas o Unity precisa reiniciar.\n\n" +
                    "Depois de reabrir, rode de novo: Zombie Survival > Montar cena de teste de movimento.",
                    "Reiniciar agora", "Depois"))
            {
                EditorApplication.OpenProject(Directory.GetCurrentDirectory());
            }
            return false;
#endif
        }

        // ------------------------------------------------------------------ URP

        private static void EnsureUrp()
        {
            EnsureFolder(SettingsFolder);

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                UniversalRendererData renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, RendererPath);
                }

                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
                AssetDatabase.SaveAssets();
            }

            if (GraphicsSettings.defaultRenderPipeline != pipeline)
                GraphicsSettings.defaultRenderPipeline = pipeline;

            // Garante que nenhum nível de qualidade use outro pipeline.
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                if (QualitySettings.renderPipeline != null && QualitySettings.renderPipeline != pipeline)
                    QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);

            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ Assets

        internal static Material GetOrCreateMaterial(string name, Color color)
        {
            EnsureFolder(MaterialsFolder);
            string path = MaterialsFolder + "/" + name + ".mat";

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null)
                return mat;

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");

            mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color"))
                mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.1f);

            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        /// <summary>Carrega um ScriptableObject de dados; se não existir, cria com os valores padrão.</summary>
        internal static T GetOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static NetworkObject CreatePlayerPrefab(MovementSettings settings, StaminaSettings staminaSettings,
            VitalsSettings vitalsSettings, Material bodyMat, Material visorMat, PrototypeAssets.Result proto)
        {
            EnsureFolder(PrefabsFolder);

            GameObject root = new GameObject("Jogador");
            try
            {
                CharacterController cc = root.AddComponent<CharacterController>();
                cc.radius = 0.35f;
                cc.height = settings.standingHeight;
                cc.center = new Vector3(0f, settings.standingHeight * 0.5f, 0f);
                cc.stepOffset = 0.4f;
                cc.slopeLimit = 45f;
                cc.skinWidth = 0.04f;
                cc.minMoveDistance = 0f;

                NetworkObject nob = root.AddComponent<NetworkObject>();
                root.AddComponent<PlayerInputReader>();
                PlayerMotor motor = root.AddComponent<PlayerMotor>();
                PlayerVitals vitals = root.AddComponent<PlayerVitals>();
                root.AddComponent<VitalsDebugCommands>();
                PlayerInventory inventory = root.AddComponent<PlayerInventory>();
                PlayerCrafting crafting = root.AddComponent<PlayerCrafting>();
                SetSerialized(crafting, "book", proto.Recipes);
                SetSerialized(root.AddComponent<PlayerBuilding>(), "settings", AssetDatabase.LoadAssetAtPath<BuildingSettings>(BuildingAssets.SettingsPath));
                root.AddComponent<PlayerInteractor>();
                root.AddComponent<PlayerLooting>();
                PlayerCombat combat = root.AddComponent<PlayerCombat>();
                SetSerialized(combat, "itemModels", proto.ItemModels);
                root.AddComponent<PlayerFirearm>();
                root.AddComponent<PlayerNoise>();
                root.AddComponent<PlayerLife>();
                root.AddComponent<PlayerPersistence>();
                root.AddComponent<PrototypeDebugCommands>();
                PlayerTemperature temperature = root.AddComponent<PlayerTemperature>();
                SetSerialized(temperature, "settings", GetOrCreateAsset<TemperatureSettings>(TemperatureSettingsPath));
                PlayerDisease disease = root.AddComponent<PlayerDisease>();
                SetSerialized(disease, "settings", GetOrCreateAsset<DiseaseSettings>(DiseaseSettingsPath));
                PlayerProgression progression = root.AddComponent<PlayerProgression>();
                SetSerialized(progression, "settings", GetOrCreateAsset<ProgressionSettings>(ProgressionSettingsPath));
                PlayerBleeding bleeding = root.AddComponent<PlayerBleeding>();
                SetSerialized(bleeding, "settings", proto.BleedingSettings);
                SetSerialized(inventory, "settings", proto.InventorySettings);
                SetSerialized(inventory, "database", proto.Database);
                SetSerialized(inventory, "worldItemPrefab", proto.WorldItemPrefab);

                // Visual (é ele que a rede suaviza e a câmera segue).
                GameObject visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);

                // Boneco do personagem escolhido: o modelo do catálogo ou blocos provisórios.
                GameObject character = new GameObject("Personagem");
                character.transform.SetParent(visual.transform, false);
                CharacterVisual characterVisual = character.AddComponent<CharacterVisual>();
                SetSerialized(characterVisual, "catalog", CharacterCreationBuilder.GetOrCreateCatalog());
                PlayerAppearance appearance = root.AddComponent<PlayerAppearance>();
                SetSerialized(appearance, "visual", characterVisual);

                PlayerBodyVisual bodyVisual = root.AddComponent<PlayerBodyVisual>();
                SetSerialized(bodyVisual, "characterVisual", characterVisual);
                PlayerAnimator playerAnimator = root.AddComponent<PlayerAnimator>();
                SetSerialized(playerAnimator, "visual", characterVisual);
                SetSerialized(playerAnimator, "motor", motor);

                SetSerialized(motor, "settings", settings);
                SetSerialized(motor, "staminaSettings", staminaSettings);
                SetSerialized(vitals, "settings", vitalsSettings);
                SetSerialized(motor, "visualRoot", visual.transform);
                SetSerialized(bodyVisual, "motor", motor);
                SetSerialized(bodyVisual, "body", character.transform);

                // Previsão de rede (cliente se move na hora; servidor confirma/corrige).
                SerializedObject nobSo = new SerializedObject(nob);
                SetBool(nobSo, "_enablePrediction", true);
                SetInt(nobSo, "_predictionType", 0); // 0 = Other (CharacterController)
                SetObject(nobSo, "_graphicalObject", visual.transform);
                nobSo.ApplyModifiedPropertiesWithoutUndo();

                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefabPath);
                return saved.GetComponent<NetworkObject>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static PrefabObjects GetDefaultPrefabObjects(List<NetworkObject> prefabs)
        {
            // Pede ao FishNet para atualizar a lista de prefabs de rede (inclui o Jogador).
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorApplication.ExecuteMenuItem("Tools/Fish-Networking/Utility/Refresh Default Prefabs");

            string guid = AssetDatabase.FindAssets("t:DefaultPrefabObjects").FirstOrDefault();
            DefaultPrefabObjects collection = guid != null
                ? AssetDatabase.LoadAssetAtPath<DefaultPrefabObjects>(AssetDatabase.GUIDToAssetPath(guid))
                : null;

            if (collection == null)
            {
                Debug.LogWarning("[Zombie Survival] Não achei o DefaultPrefabObjects do FishNet. " +
                                 "O NetworkManager tentará criar sozinho; se o jogador não aparecer, use " +
                                 "Tools > Fish-Networking > Utility > Refresh Default Prefabs e rode este menu de novo.");
                return null;
            }

            bool changed = false;
            foreach (NetworkObject prefab in prefabs)
            {
                if (prefab == null || collection.Prefabs.Any(p => p == prefab))
                    continue;
                collection.AddObject(prefab, checkForDuplicates: true, initializeAdded: false);
                changed = true;
            }
            if (changed)
            {
                EditorUtility.SetDirty(collection);
                AssetDatabase.SaveAssets();
            }
            return collection;
        }

        // ------------------------------------------------------------------ Cena

        private static void CreateScene(NetworkObject playerPrefab, PrefabObjects spawnablePrefabs,
            Material ground, Material obstacle, Material ramp, Material blocked, Material tunnel)
        {
            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Câmera do jogador.
            Camera cam = Camera.main;
            cam.gameObject.AddComponent<PlayerCameraRig>();
            cam.transform.SetPositionAndRotation(new Vector3(0f, 6f, -10f), Quaternion.Euler(25f, 0f, 0f));

            // Mundo de teste.
            GameObject level = new GameObject("Nivel_Teste");
            Block("Chao (100x100)", level, new Vector3(0f, -0.5f, 0f), new Vector3(100f, 1f, 100f), Vector3.zero, ground);

            // Degraus pequenos: o personagem sobe sozinho, sem pular.
            Block("Degrau 0.3m (sobe andando)", level, new Vector3(-4f, 0.15f, 6f), new Vector3(2f, 0.3f, 2f), Vector3.zero, obstacle);
            // Caixa de 1 m: precisa pular.
            Block("Caixa 1m (precisa pular)", level, new Vector3(0f, 0.5f, 6f), new Vector3(2f, 1f, 2f), Vector3.zero, obstacle);
            // Caixa de 2 m: alta demais para o pulo.
            Block("Caixa 2m (nao da pra pular)", level, new Vector3(4f, 1f, 6f), new Vector3(2f, 2f, 2f), Vector3.zero, blocked);

            // Muro comprido para testar a câmera em 3ª pessoa encostando na parede.
            Block("Muro 3m", level, new Vector3(0f, 1.5f, 14f), new Vector3(16f, 3f, 1f), Vector3.zero, blocked);

            // Escada: 8 degraus de 25 cm.
            GameObject stairs = new GameObject("Escada (8 degraus de 25cm)");
            stairs.transform.SetParent(level.transform, false);
            for (int i = 0; i < 8; i++)
            {
                float h = 0.25f * (i + 1);
                Block("Degrau " + (i + 1), stairs, new Vector3(-12f, h * 0.5f, 2f + 0.5f * i), new Vector3(3f, h, 0.5f), Vector3.zero, obstacle);
            }
            Block("Plataforma da escada", level, new Vector3(-12f, 1f, 7.25f), new Vector3(3f, 2f, 3f), Vector3.zero, obstacle);

            // Rampas: 20° sobe; 50° é íngreme demais (escorrega / não sobe).
            Block("Rampa 20 graus (sobe)", level, new Vector3(12f, 1.2f, 6f), new Vector3(3f, 0.5f, 8f), new Vector3(-20f, 0f, 0f), ramp);
            Block("Rampa 50 graus (nao sobe)", level, new Vector3(17f, 2.9f, 6f), new Vector3(3f, 0.5f, 8f), new Vector3(-50f, 0f, 0f), blocked);

            // Túnel baixo (1,4 m): só passa agachado. Dentro dele não dá para levantar.
            GameObject tunnelRoot = new GameObject("Tunel 1.4m (so agachado)");
            tunnelRoot.transform.SetParent(level.transform, false);
            Block("Parede esquerda", tunnelRoot, new Vector3(-21.75f, 0.7f, 6f), new Vector3(0.5f, 1.4f, 8f), Vector3.zero, tunnel);
            Block("Parede direita", tunnelRoot, new Vector3(-18.25f, 0.7f, 6f), new Vector3(0.5f, 1.4f, 8f), Vector3.zero, tunnel);
            Block("Teto", tunnelRoot, new Vector3(-20f, 1.55f, 6f), new Vector3(4f, 0.3f, 8f), Vector3.zero, tunnel);

            // Pilares para testar a câmera de 3ª pessoa entre objetos.
            for (int i = 0; i < 4; i++)
                Block("Pilar " + (i + 1), level, new Vector3(-6f + i * 4f, 1.5f, -8f), new Vector3(1f, 3f, 1f), Vector3.zero, obstacle);

            // Ponto de nascimento.
            GameObject spawn = new GameObject("PontoDeNascimento");
            spawn.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);

            AddNetwork(playerPrefab, spawnablePrefabs, spawn.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
        }

        /// <summary>Rede: NetworkManager + nascimento do jogador + iniciar como host.</summary>
        internal static void AddNetwork(NetworkObject playerPrefab, PrefabObjects spawnablePrefabs, Transform spawn)
        {
            GameObject netGo = new GameObject("NetworkManager");
            NetworkManager nm = netGo.AddComponent<NetworkManager>();
            if (spawnablePrefabs != null)
                nm.SpawnablePrefabs = spawnablePrefabs;
            PlayerSpawner spawner = netGo.AddComponent<PlayerSpawner>();
            spawner.SetPlayerPrefab(playerPrefab);
            spawner.Spawns = new[] { spawn };
            netGo.AddComponent<AutoStartHost>();
            EditorUtility.SetDirty(nm);
            EditorUtility.SetDirty(spawner);
        }

        /// <summary>Coloca a cena na lista de Build (sem duplicar).</summary>
        internal static void AddSceneToBuild(string scenePath)
        {
            EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
            if (scenes.Any(s => s.path == scenePath && s.enabled))
                return;

            EditorBuildSettings.scenes = scenes
                .Where(s => s.path != scenePath)
                .Append(new EditorBuildSettingsScene(scenePath, true))
                .ToArray();
        }

        internal static GameObject Block(string name, GameObject parent, Vector3 position, Vector3 size, Vector3 euler, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            return go;
        }

        // ------------------------------------------------------------------ Utilidades

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
                return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            string folder = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
                EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, folder);
        }

        internal static void SetSerialized(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SetObject(so, field, value);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObject(SerializedObject so, string field, Object value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
                Debug.LogWarning($"[Zombie Survival] Campo '{field}' não encontrado em {so.targetObject.GetType().Name}.");
            else
                p.objectReferenceValue = value;
        }

        private static void SetBool(SerializedObject so, string field, bool value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
                Debug.LogWarning($"[Zombie Survival] Campo '{field}' não encontrado em {so.targetObject.GetType().Name}.");
            else
                p.boolValue = value;
        }

        private static void SetInt(SerializedObject so, string field, int value)
        {
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
                Debug.LogWarning($"[Zombie Survival] Campo '{field}' não encontrado em {so.targetObject.GetType().Name}.");
            else if (p.propertyType == SerializedPropertyType.Enum)
                p.enumValueIndex = value;
            else
                p.intValue = value;
        }
    }
}
