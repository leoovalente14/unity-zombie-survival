using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZombieSurvival.Interaction;
using ZombieSurvival.Loot;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.Zombies;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Monta as cenas de teste dos sistemas 3 a 8 com um clique:
    /// - Teste_Inventario (Sistema 3): só o jogador, a HUD e o inventário; itens pelos atalhos F6-F9.
    /// - Teste_Loot (Sistema 4): cidade, hospital e área militar com loot que reaparece.
    /// - Teste_Zumbis (Sistemas 5, 6 e 7): casas, zumbis, golpes e barulho (com círculos de barulho no chão).
    /// - Teste_Prototipo (Sistemas 3 a 8): tudo junto, com morte/renascimento e salvamento.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        [MenuItem("Zombie Survival/Montar cena de teste de inventário", priority = 2)]
        public static void BuildInventory() => Build("Teste_Inventario", loot: false, zombies: false, HelpInventory);

        [MenuItem("Zombie Survival/Montar cena de teste de loot", priority = 3)]
        public static void BuildLoot() => Build("Teste_Loot", loot: true, zombies: false, HelpInventory + HelpLoot);

        [MenuItem("Zombie Survival/Montar cena de teste de zumbis", priority = 4)]
        public static void BuildZombies() => Build("Teste_Zumbis", loot: false, zombies: true, HelpZombies + HelpInventory);

        [MenuItem("Zombie Survival/Montar cena do protótipo completo", priority = 5)]
        public static void BuildPrototype() => Build("Teste_Prototipo", loot: true, zombies: true, HelpInventory + HelpLoot + HelpZombies + HelpSave);

        /// <summary>Monta todas as cenas (usado na compilação automática).</summary>
        public static void BuildAll()
        {
            MovementTestSceneBuilder.Build();
            VitalsTestSceneBuilder.Build();
            BuildInventory();
            BuildLoot();
            BuildZombies();
            BuildPrototype();
        }

        [MenuItem("Zombie Survival/Apagar todos os saves", priority = 20)]
        public static void DeleteSaves()
        {
            SaveSystem.DeleteAll();
            Debug.Log("[Zombie Survival] Saves apagados: " + SaveSystem.Folder);
        }

        private const string HelpInventory =
            "<b>INVENTÁRIO</b>\nTab/I abrir  |  F6 kit de itens  |  F7 mochila\nF8 sucata pesada (6 kg)  |  F9 esvaziar\n";
        private const string HelpLoot =
            "<b>LOOT</b>\nE pegar item na mira\nCinza = cidade, branco = hospital, verde = militar\n";
        private const string HelpZombies =
            "<b>ZUMBIS</b>\nClique = golpe (segure uma arma: clique direito nela)\nZ zumbi na frente  |  X chefe na frente\nF10 barulho alto  |  C agachar = silencioso\n";
        private const string HelpSave =
            "<b>MORTE / SAVE</b>\nR renascer (morto)  |  F11 salvar  |  F12 apagar save\nF1 dano  |  F5 reviver no lugar\n";

        private static void Build(string sceneName, bool loot, bool zombies, string help)
        {
            if (!EnsureNewInputSystemEnabled())
                return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string scenePath = ScenesFolder + "/" + sceneName + ".unity";
            try
            {
                PlayerAssets player = PreparePlayerAssets();
                EditorUtility.DisplayProgressBar("Zombie Survival", "Montando a cena...", 0.8f);
                CreateScene(scenePath, player, loot, zombies, help);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("[Zombie Survival] Cena montada em " + scenePath + ".");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Zombie Survival",
                    $"Pronto! A cena '{sceneName}' foi criada e aberta.\n\nAperte o botão Play (▶) no topo do Unity para testar.", "OK");
            }
        }

        private static void CreateScene(string scenePath, PlayerAssets player, bool loot, bool zombies, string help)
        {
            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            cam.gameObject.AddComponent<PlayerCameraRig>();
            cam.transform.SetPositionAndRotation(new Vector3(0f, 8f, -40f), Quaternion.Euler(20f, 0f, 0f));

            Material ground = GetOrCreateMaterial("M_Chao", new Color(0.42f, 0.47f, 0.40f));
            Material wall = GetOrCreateMaterial("M_Parede", new Color(0.72f, 0.68f, 0.6f));
            Material city = GetOrCreateMaterial("M_Area_Cidade", new Color(0.5f, 0.5f, 0.52f));
            Material hospital = GetOrCreateMaterial("M_Area_Hospital", new Color(0.92f, 0.92f, 0.95f));
            Material military = GetOrCreateMaterial("M_Area_Militar", new Color(0.25f, 0.33f, 0.2f));
            Material crate = GetOrCreateMaterial("M_Obstaculo", new Color(0.85f, 0.55f, 0.25f));

            GameObject level = new GameObject("Nivel_Teste");
            Block("Chao (160x160)", level, new Vector3(0f, -0.5f, 0f), new Vector3(160f, 1f, 160f), Vector3.zero, ground);

            PrototypeAssets.Result proto = player.Proto;
            // Recarrega as tabelas pelo caminho: o "Refresh Default Prefabs" do FishNet descarrega da memória
            // assets que nada está usando, e a referência antiga viraria vazia na cena.
            LootTable lootCidade = LoadLoot("Loot_Cidade");
            LootTable lootHospital = LoadLoot("Loot_Hospital");
            LootTable lootMilitar = LoadLoot("Loot_Militar");
            GameObject lootRoot = loot ? new GameObject("Loot") : null;

            if (loot || zombies)
            {
                // Cidade: 4 casas com porta (ao norte do nascimento).
                Floor("Area_Cidade", level, new Vector3(0f, 0f, 10f), new Vector2(50f, 30f), city);
                Vector3[] houses = { new Vector3(-15f, 0f, 4f), new Vector3(0f, 0f, 4f), new Vector3(15f, 0f, 4f), new Vector3(-8f, 0f, 18f), new Vector3(8f, 0f, 18f) };
                for (int i = 0; i < houses.Length; i++)
                {
                    House($"Casa_{i + 1}", level, houses[i], new Vector2(8f, 7f), wall);
                    if (loot)
                    {
                        LootPoint(lootRoot, houses[i] + new Vector3(-2f, 0f, 1.5f), lootCidade, proto.WorldItemPrefab, 45f);
                        LootPoint(lootRoot, houses[i] + new Vector3(2f, 0f, 1.5f), lootCidade, proto.WorldItemPrefab, 45f);
                    }
                }

                // Hospital: prédio grande a leste.
                Floor("Area_Hospital", level, new Vector3(40f, 0f, 10f), new Vector2(22f, 26f), hospital);
                House("Hospital", level, new Vector3(40f, 0f, 10f), new Vector2(16f, 18f), wall);
                if (loot)
                {
                    for (int i = 0; i < 6; i++)
                        LootPoint(lootRoot, new Vector3(36f + (i % 2) * 8f, 0f, 4f + (i / 2) * 5f), lootHospital, proto.WorldItemPrefab, 60f);
                }

                // Área militar: muro com caixas a oeste (loot melhor, mais perigoso).
                Floor("Area_Militar", level, new Vector3(-42f, 0f, 12f), new Vector2(26f, 26f), military);
                Block("Muro_N", level, new Vector3(-42f, 1.25f, 25f), new Vector3(26f, 2.5f, 0.5f), Vector3.zero, wall);
                Block("Muro_O", level, new Vector3(-55f, 1.25f, 12f), new Vector3(0.5f, 2.5f, 26f), Vector3.zero, wall);
                Block("Muro_S", level, new Vector3(-46f, 1.25f, -1f), new Vector3(18f, 2.5f, 0.5f), Vector3.zero, wall);
                for (int i = 0; i < 5; i++)
                    Block($"Caixa_{i + 1}", level, new Vector3(-50f + i * 4f, 0.6f, 14f + (i % 2) * 5f), new Vector3(1.2f, 1.2f, 1.2f), Vector3.zero, crate);
                if (loot)
                {
                    for (int i = 0; i < 6; i++)
                        LootPoint(lootRoot, new Vector3(-50f + (i % 3) * 7f, 0f, 6f + (i / 3) * 12f), lootMilitar, proto.WorldItemPrefab, 90f);
                }
            }

            if (zombies)
            {
                GameObject zRoot = new GameObject("Zumbis");
                RuntimeNavMeshBaker baker = level.AddComponent<RuntimeNavMeshBaker>();
                SetSerialized(baker, "levelRoot", level.transform);

                List<Transform> points = new List<Transform>();
                Vector3[] spots =
                {
                    new Vector3(-20f, 0f, 30f), new Vector3(0f, 0f, 32f), new Vector3(20f, 0f, 30f), new Vector3(30f, 0f, 30f),
                    new Vector3(50f, 0f, 28f), new Vector3(-30f, 0f, 30f), new Vector3(-42f, 0f, 18f), new Vector3(-38f, 0f, 8f),
                    new Vector3(25f, 0f, -5f), new Vector3(-25f, 0f, -5f), new Vector3(42f, 0f, 2f), new Vector3(0f, 0f, 12f),
                };
                for (int i = 0; i < spots.Length; i++)
                {
                    GameObject p = new GameObject($"Ponto_Zumbi_{i + 1}");
                    p.transform.SetParent(zRoot.transform, false);
                    p.transform.position = spots[i];
                    points.Add(p.transform);
                }

                ZombieSpawner spawner = zRoot.AddComponent<ZombieSpawner>();
                SerializedObject so = new SerializedObject(spawner);
                SerializedProperty opts = so.FindProperty("options");
                opts.arraySize = 3;
                SetOption(opts.GetArrayElementAtIndex(0), proto.ZumbiComum, 6f);
                SetOption(opts.GetArrayElementAtIndex(1), proto.ZumbiCorredor, 2f);
                SetOption(opts.GetArrayElementAtIndex(2), proto.ZumbiChefe, 0f); // chefe só pelo atalho X (por enquanto)
                SerializedProperty pts = so.FindProperty("points");
                pts.arraySize = points.Count;
                for (int i = 0; i < points.Count; i++)
                    pts.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
                so.FindProperty("maxAlive").intValue = 8;
                so.ApplyModifiedPropertiesWithoutUndo();

                new GameObject("Visualizador_Barulho").AddComponent<NoiseVisualizer>();
            }

            GameObject spawn = new GameObject("PontoDeNascimento");
            spawn.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -25f), Quaternion.identity);

            GameObject hud = VitalsTestSceneBuilder.CreateHud();
            // A HUD do Sistema 2 tem textos de teste próprios; ajustamos para o protótipo.
            Transform deathText = hud.transform.Find("Aviso_Morte/Texto");
            if (deathText != null)
                deathText.GetComponent<Text>().text = "VOCÊ MORREU";

            RectTransform invRt = new GameObject("Tela_Inventario", typeof(RectTransform)).GetComponent<RectTransform>();
            invRt.SetParent(hud.transform, false);
            UiFactory.Stretch(invRt);
            invRt.gameObject.AddComponent<InventoryView>();

            RectTransform gameHudRt = new GameObject("HUD_Jogo", typeof(RectTransform)).GetComponent<RectTransform>();
            gameHudRt.SetParent(hud.transform, false);
            UiFactory.Stretch(gameHudRt);
            gameHudRt.SetSiblingIndex(invRt.GetSiblingIndex()); // inventário fica por cima
            GameplayHud gameHud = gameHudRt.gameObject.AddComponent<GameplayHud>();
            SerializedObject hudSo = new SerializedObject(gameHud);
            hudSo.FindProperty("helpText").stringValue = help.TrimEnd('\n');
            hudSo.ApplyModifiedPropertiesWithoutUndo();

            AddNetwork(player.Prefab, player.SpawnablePrefabs, spawn.transform);

            EditorSceneManager.SaveScene(scene, scenePath);
            AddSceneToBuild(scenePath);
        }

        private static LootTable LoadLoot(string name)
        {
            LootTable table = AssetDatabase.LoadAssetAtPath<LootTable>(DataFolder + "/Loot/" + name + ".asset");
            if (table == null)
                Debug.LogWarning($"[Zombie Survival] Tabela de loot '{name}' não encontrada em Data/Loot.");
            return table;
        }

        private static void SetOption(SerializedProperty option, ZombieController prefab, float chance)
        {
            option.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            option.FindPropertyRelative("chance").floatValue = chance;
        }

        private static void Floor(string name, GameObject parent, Vector3 center, Vector2 size, Material mat)
        {
            GameObject go = Block(name, parent, center + new Vector3(0f, 0.01f, 0f), new Vector3(size.x, 0.02f, size.y), Vector3.zero, mat);
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        /// <summary>Casa de 4 paredes com uma porta na frente (lado sul) e teto.</summary>
        private static void House(string name, GameObject parent, Vector3 center, Vector2 size, Material mat)
        {
            GameObject house = new GameObject(name);
            house.transform.SetParent(parent.transform, false);
            house.transform.position = center;
            const float h = 3f, t = 0.3f, door = 2f;
            float hx = size.x * 0.5f, hz = size.y * 0.5f;

            Block("Parede_N", house, center + new Vector3(0f, h * 0.5f, hz), new Vector3(size.x, h, t), Vector3.zero, mat);
            Block("Parede_L", house, center + new Vector3(hx, h * 0.5f, 0f), new Vector3(t, h, size.y), Vector3.zero, mat);
            Block("Parede_O", house, center + new Vector3(-hx, h * 0.5f, 0f), new Vector3(t, h, size.y), Vector3.zero, mat);
            float side = (size.x - door) * 0.5f;
            Block("Parede_S1", house, center + new Vector3(-hx + side * 0.5f, h * 0.5f, -hz), new Vector3(side, h, t), Vector3.zero, mat);
            Block("Parede_S2", house, center + new Vector3(hx - side * 0.5f, h * 0.5f, -hz), new Vector3(side, h, t), Vector3.zero, mat);
            Block("Teto", house, center + new Vector3(0f, h + 0.1f, 0f), new Vector3(size.x + 0.4f, 0.2f, size.y + 0.4f), Vector3.zero, mat);
        }

        private static void LootPoint(GameObject parent, Vector3 position, LootTable table, WorldItem prefab, float respawn)
        {
            GameObject go = new GameObject("Ponto_Loot");
            go.transform.SetParent(parent.transform, false);
            go.transform.position = position;
            LootSpawnPoint p = go.AddComponent<LootSpawnPoint>();
            SerializedObject so = new SerializedObject(p);
            so.FindProperty("table").objectReferenceValue = table;
            so.FindProperty("prefab").objectReferenceValue = prefab;
            so.FindProperty("respawnSeconds").floatValue = respawn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
