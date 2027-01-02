using System.Collections.Generic;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZombieSurvival.Building;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.Temperature;
using ZombieSurvival.UI;
using ZombieSurvival.World;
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
    /// - Teste_Prototipo (Sistemas 3 a 9): tudo junto, com morte/renascimento, salvamento e dia/noite.
    /// - Teste_DiaNoite (Sistema 9): cidade com zumbis começando no fim da tarde, com relógio e atalhos de tempo.
    /// - Teste_Temperatura (Sistema 10): noite fria com fogueira, casa (abrigo), lago, câmara fria, sauna e roupas.
    /// - Teste_Doencas (Sistema 11): zumbis que infectam, mesa com comida estragada, água suja e remédios.
    /// - Teste_Sangramento (Sistema 12): zumbis que ferem; bandagens e kit médico pelo atalho U.
    /// - Teste_Tiro (Sistema 13): alvos a 10, 25, 50 e 75 m à direita do nascimento, zumbis na cidade; rifle pelo atalho G.
    /// - Teste_Crafting (Sistema 14): só o jogador; materiais pelo atalho P e a tela de fabricar na tecla O.
    /// - Teste_Niveis (Sistema 15): zumbis na cidade; XP pelo atalho M e a tela de nível na estrela do Tab.
    /// - Teste_Durabilidade (Sistema 16): zumbis na cidade; armas e kit pelo G e F6, tecla 7 gasta a arma da mão.
    /// - Teste_Coleta (Sistema 17): floresta à esquerda, rochas à direita e carcaças de carro; ferramentas pela tecla 8.
    /// - Teste_Bancadas (Sistema 18): as três bancadas na frente do nascimento; plantas e materiais pela tecla 9.
    /// - Teste_Construcao (Sistema 19): campo aberto com árvores, rochas e bancadas; martelo e madeira pela tecla 0.
    /// - Teste_Cozinha (Sistema 20): de noite, com fogueira e bancadas; comida crua, panela, luvas e calçados pela tecla Q.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        [MenuItem("Zombie Survival/Montar cena de teste de inventário", priority = 2)]
        public static void BuildInventory() => Build("Teste_Inventario", loot: false, zombies: false, HelpInventory);

        [MenuItem("Zombie Survival/Montar cena de teste de dia e noite", priority = 6)]
        public static void BuildDayNight() => Build("Teste_DiaNoite", loot: false, zombies: true, HelpDayNight + HelpZombies, dayNight: true, startHour: 17.5f);

        [MenuItem("Zombie Survival/Montar cena de teste de temperatura", priority = 7)]
        public static void BuildTemperature() => Build("Teste_Temperatura", loot: false, zombies: false, HelpTemperature + HelpDayNight + HelpInventory,
            dayNight: true, startHour: 23f, temperatureArea: true);

        [MenuItem("Zombie Survival/Montar cena de teste de doenças", priority = 8)]
        public static void BuildDiseases() => Build("Teste_Doencas", loot: false, zombies: true, HelpDiseases + HelpZombies + HelpInventory, diseaseArea: true);

        [MenuItem("Zombie Survival/Montar cena de teste de sangramento", priority = 9)]
        public static void BuildBleeding() => Build("Teste_Sangramento", loot: false, zombies: true, HelpBleeding + HelpZombies + HelpInventory);

        [MenuItem("Zombie Survival/Montar cena de teste de tiro", priority = 10)]
        public static void BuildShooting() => Build("Teste_Tiro", loot: false, zombies: true, HelpShooting + HelpZombies + HelpInventory, shootingRange: true);

        [MenuItem("Zombie Survival/Montar cena de teste de crafting", priority = 11)]
        public static void BuildCrafting() => Build("Teste_Crafting", loot: false, zombies: false, HelpCrafting + HelpBleeding + HelpInventory);

        [MenuItem("Zombie Survival/Montar cena de teste de níveis", priority = 12)]
        public static void BuildLevels() => Build("Teste_Niveis", loot: false, zombies: true, HelpLevels + HelpShootingShort + HelpCraftingShort + HelpZombies + HelpInventory);

        [MenuItem("Zombie Survival/Montar cena de teste de durabilidade", priority = 13)]
        public static void BuildDurability() => Build("Teste_Durabilidade", loot: false, zombies: true, HelpDurability + HelpShootingShort + HelpCraftingShort + HelpZombies + HelpInventory);

        [MenuItem("Zombie Survival/Montar cena de teste de coleta", priority = 14)]
        public static void BuildGathering() => Build("Teste_Coleta", loot: false, zombies: false, HelpGathering + HelpDurabilityShort + HelpCraftingShort + HelpInventory, nature: true);

        [MenuItem("Zombie Survival/Montar cena de teste de bancadas", priority = 14)]
        public static void BuildBenches() => Build("Teste_Bancadas", loot: false, zombies: false, HelpBenches + HelpDurabilityShort + HelpInventory, benches: true);

        [MenuItem("Zombie Survival/Montar cena de teste de construção", priority = 14)]
        public static void BuildBase() => Build("Teste_Construcao", loot: false, zombies: false, HelpBuilding + HelpGatheringShort + HelpBenchesShort + HelpInventory, nature: true, benches: true);

        [MenuItem("Zombie Survival/Montar cena de teste de cozinha", priority = 15)]
        public static void BuildCooking() => Build("Teste_Cozinha", loot: false, zombies: false, HelpCooking + HelpTemperatureShort + HelpBenchesShort + HelpInventory, dayNight: true, startHour: 18f, benches: true);

        [MenuItem("Zombie Survival/Montar cena de teste de loot", priority = 3)]
        public static void BuildLoot() => Build("Teste_Loot", loot: true, zombies: false, HelpInventory + HelpLoot);

        [MenuItem("Zombie Survival/Montar cena de teste de zumbis", priority = 4)]
        public static void BuildZombies() => Build("Teste_Zumbis", loot: false, zombies: true, HelpZombies + HelpInventory);

        [MenuItem("Zombie Survival/Montar cena do protótipo completo", priority = 5)]
        public static void BuildPrototype() => Build("Teste_Prototipo", loot: true, zombies: true, HelpInventory + HelpLoot + HelpZombies + HelpSave + HelpDayNight + HelpTemperatureShort + HelpDiseasesShort + HelpBleedingShort + HelpShootingShort + HelpCraftingShort + HelpLevelsShort + HelpDurabilityShort + HelpGatheringShort + HelpBenchesShort + HelpBuildingShort + HelpCookingShort, dayNight: true, nature: true, benches: true);

        /// <summary>Monta todas as cenas (usado na compilação automática).</summary>
        public static void BuildAll()
        {
            CharacterCreationBuilder.Build();
            MovementTestSceneBuilder.Build();
            VitalsTestSceneBuilder.Build();
            BuildInventory();
            BuildLoot();
            BuildZombies();
            BuildPrototype();
            BuildDayNight();
            BuildTemperature();
            BuildDiseases();
            BuildBleeding();
            BuildShooting();
            BuildCrafting();
            BuildLevels();
            BuildDurability();
            BuildGathering();
            BuildBenches();
            BuildBase();
            BuildCooking();
        }

        [MenuItem("Zombie Survival/Apagar todos os saves", priority = 20)]
        public static void DeleteSaves()
        {
            SaveSystem.DeleteAll();
            Debug.Log("[Zombie Survival] Saves apagados: " + SaveSystem.Folder);
        }

        private const string HelpInventory =
            "<b>INVENTÁRIO</b>\nTab/I abrir  |  F6 kit de itens  |  F7 mochila\nF8 3 sucatas (6 kg)  |  F9 esvaziar\n";
        private const string HelpLoot =
            "<b>LOOT</b>\nE pegar item na mira  |  E no armário: abrir\nArmário: itens são identificados aos poucos\nTab: aba Chão (itens no chão e mesas)\nCinza = cidade, branco = hospital, verde = militar\n";
        private const string HelpZombies =
            "<b>ZUMBIS</b>\nClique = golpe (segure uma arma: clique direito nela)\nZ zumbi na frente  |  X chefe na frente\nF10 barulho alto  |  C agachar = silencioso\n";
        private const string HelpSave =
            "<b>MORTE / SAVE</b>\nR renascer (morto)  |  F11 salvar  |  F12 apagar save\nF1 dano  |  F5 reviver no lugar\n";

        private const string HelpDayNight =
            "<b>DIA E NOITE</b>\nN pular para o próximo amanhecer/anoitecer\nT tempo acelerado x30 (liga/desliga)\nNoite: zumbis enxergam menos e correm mais\n";

        private const string HelpTemperature =
            "<b>TEMPERATURA</b>\nK kit de roupas (clique direito veste/tira)\nF4 temperatura e fome/sede x20  |  F5 reviver\n" +
            "Fogueira à frente  |  casa à esquerda = abrigo\nLago à direita = molha  |  azul = câmara fria  |  laranja = sauna\n";
        private const string HelpTemperatureShort =
            "<b>TEMPERATURA</b>\nNoite fria: roupas (K), fogueira e casas esquentam\n";

        private const string HelpDiseases =
            "<b>DOENÇAS</b>\nGolpe de zumbi pode infectar  |  Y mordida de teste\nJ kit: comida estragada, água suja, remédios\n" +
            "Antibiótico trata infecção  |  carvão trata intoxicação\nF4 tempo x20  |  F5 reviver  |  mesa à frente = itens\n";
        private const string HelpDiseasesShort =
            "<b>DOENÇAS</b>\nZumbis infectam, comida estragada intoxica\nJ kit de remédios  |  Y mordida de teste\n";

        private const string HelpBleeding =
            "<b>SANGRAMENTO</b>\nU kit de bandagens limpas, sujas e kit médico\nL ferimento de teste (2x = grave)  |  F4 tempo x20\n" +
            "Bandagem estanca (clique direito no inventário)\nA suja também, mas pode causar infecção\n";
        private const string HelpBleedingShort =
            "<b>SANGRAMENTO</b>\nU kit de bandagens  |  L ferimento de teste\n";

        private const string HelpShooting =
            "<b>TIRO</b>\nG rifle e 90 balas  |  clique direito nele = segurar\nClique atira  |  botão direito mira\n" +
            "R recarrega  |  B automático/semi\nAlvos à direita: 10, 25, 50 e 75 m  |  cabeça = dano x3\n";
        private const string HelpShootingShort =
            "<b>TIRO</b>\nG rifle e balas  |  R recarrega  |  B modo de tiro\n";

        private const string HelpCrafting =
            "<b>CRAFTING</b>\nO abrir a tela de fabricar  |  P mochila e materiais\n" +
            "Fechar a tela cancela (nada é perdido)\nÁlcool ou produto de limpeza limpa bandagens sujas\n";
        private const string HelpCraftingShort =
            "<b>CRAFTING</b>\nO fabricar  |  P mochila e materiais\n";

        private const string HelpLevels =
            "<b>NÍVEIS</b>\nM +100 de XP  |  estrela no alto do Tab: usar pontos\n" +
            "XP: tempo vivo, matar zumbis e fabricar\nF1 dano: morrer tira 60% do nível\n";
        private const string HelpLevelsShort =
            "<b>NÍVEIS</b>\nM +100 de XP  |  estrela no Tab: usar pontos\n";

        private const string HelpDurability =
            "<b>DURABILIDADE</b>\n7 gasta 30% da arma na mão  |  G rifle, balas e kit de arma\n" +
            "Gasta: bate menos, erra mais e trava (R destrava)\nKit de arma: clique direito, ou arraste na arma\n";
        private const string HelpDurabilityShort =
            "<b>DURABILIDADE</b>\n7 gasta 30% da arma na mão  |  G dá kit de arma\n";

        private const string HelpGathering =
            "<b>COLETA</b>\n8 mochila, machado e picareta  |  clique = golpe\n" +
            "Machado: árvores (esquerda)  |  picareta: rochas e carros\nSem nada: pegue galhos e pedras do chão e faça as de pedra (O)\n";
        private const string HelpGatheringShort =
            "<b>COLETA</b>\n8 machado e picareta  |  golpeie árvores, rochas e carros\n";

        private const string HelpBenches =
            "<b>BANCADAS</b>\n9 plantas e materiais  |  E na bancada = receitas dela\n" +
            "Clique direito na planta: aprender\nCarpintaria (esquerda), metal (meio), armas (direita)\n";
        private const string HelpBenchesShort =
            "<b>BANCADAS</b>\n9 plantas e materiais  |  E usa a bancada (casas e base militar)\n";

        private const string HelpCooking =
            "<b>COZINHA</b>\nQ comida crua, panela, fogueira, luvas e calçados\nE na fogueira: cozinhar\nComida quente ajuda contra o frio\n";
        private const string HelpCookingShort =
            "<b>COZINHA</b>\nQ comida crua, panela, fogueira, luvas e calçados\n";

        private const string HelpBuilding =
            "<b>CONSTRUÇÃO</b>\n0 mochila, martelo, 20 madeiras, baú e cama\nMartelo na mão: roda do mouse troca a peça, clique constrói, R gira\n" +
            "Baú, cama, bancada: clique direito no item e clique no chão\n";
        private const string HelpBuildingShort =
            "<b>CONSTRUÇÃO</b>\n0 martelo e madeira  |  roda do mouse: peça  |  R gira\n";

        private const string DayNightSettingsPath = DataFolder + "/DayNightSettings.asset";
        private const string SkyboxPath = MaterialsFolder + "/M_Ceu.mat";

        private static void Build(string sceneName, bool loot, bool zombies, string help, bool dayNight = false, float startHour = -1f, bool temperatureArea = false,
            bool diseaseArea = false, bool shootingRange = false, bool nature = false, bool benches = false)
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
                CreateScene(scenePath, player, loot, zombies, help, dayNight, startHour, temperatureArea, diseaseArea, shootingRange, nature, benches);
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

        private static void CreateScene(string scenePath, PlayerAssets player, bool loot, bool zombies, string help, bool dayNight, float startHour, bool temperatureArea,
            bool diseaseArea, bool shootingRange, bool nature, bool benches)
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
            LootContainer armario = loot ? LoadPrefab<LootContainer>("Armario") : null;
            LootContainer armarioRemedios = loot ? LoadPrefab<LootContainer>("Armario_Remedios") : null;
            LootContainer caixa = loot ? LoadPrefab<LootContainer>("Caixa_Militar") : null;
            WorldItem worldItem = loot ? LoadPrefab<WorldItem>("ItemNoChao") : null;
            Material table = GetOrCreateMaterial("M_Mesa", new Color(0.6f, 0.45f, 0.3f));

            if (loot)
            {
                // Perto do nascimento, para testar rápido: um armário (de frente para o jogador) e uma mesa com itens.
                ContainerPoint(lootRoot, "Armário", new Vector3(3f, 0f, -20f), 180f, armario, lootCidade, 5, 5, 3, 5, 60f);
                Table(level, lootRoot, new Vector3(-3f, 0f, -20f), table, lootCidade, worldItem, 2);
                LootPoint(lootRoot, new Vector3(-1f, 0f, -21.5f), lootCidade, worldItem, 30f);
            }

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
                        LootPoint(lootRoot, houses[i] + new Vector3(-2f, 0f, 1.5f), lootCidade, worldItem, 45f);
                        LootPoint(lootRoot, houses[i] + new Vector3(2f, 0f, 1.5f), lootCidade, worldItem, 45f);
                        ContainerPoint(lootRoot, "Armário", houses[i] + new Vector3(-2.5f, 0f, 3f), 180f, armario, lootCidade, 5, 5, 2, 4, 120f);
                        Table(level, lootRoot, houses[i] + new Vector3(2.5f, 0f, -1.2f), table, lootCidade, worldItem, 1);
                    }
                }

                // Hospital: prédio grande a leste.
                Floor("Area_Hospital", level, new Vector3(40f, 0f, 10f), new Vector2(22f, 26f), hospital);
                House("Hospital", level, new Vector3(40f, 0f, 10f), new Vector2(16f, 18f), wall);
                if (loot)
                {
                    for (int i = 0; i < 6; i++)
                        LootPoint(lootRoot, new Vector3(36f + (i % 2) * 8f, 0f, 4f + (i / 2) * 5f), lootHospital, worldItem, 60f);
                    ContainerPoint(lootRoot, "Armário de remédios", new Vector3(36f, 0f, 18.5f), 180f, armarioRemedios, lootHospital, 5, 4, 2, 4, 150f);
                    ContainerPoint(lootRoot, "Armário de remédios", new Vector3(44f, 0f, 18.5f), 180f, armarioRemedios, lootHospital, 5, 4, 2, 4, 150f);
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
                        LootPoint(lootRoot, new Vector3(-50f + (i % 3) * 7f, 0f, 6f + (i / 3) * 12f), lootMilitar, worldItem, 90f);
                    ContainerPoint(lootRoot, "Caixa militar", new Vector3(-36f, 0f, 20f), 180f, caixa, lootMilitar, 6, 4, 2, 3, 180f);
                    ContainerPoint(lootRoot, "Caixa militar", new Vector3(-44f, 0f, 3f), 0f, caixa, lootMilitar, 6, 4, 2, 3, 180f);
                }
            }

            if (benches)
            {
                GameObject benchRoot = new GameObject("Bancadas");
                if (loot) // mapa: carpintaria e metal em casas, armas na base militar
                {
                    SpawnPoint(benchRoot, "Bancada_Carpintaria", new Vector3(-18.35f, 0f, 2.6f), 90f);
                    SpawnPoint(benchRoot, "Bancada_Metal", new Vector3(11.65f, 0f, 2.6f), 90f);
                    SpawnPoint(benchRoot, "Bancada_Armas", new Vector3(-52f, 0f, 0f), 0f);
                }
                else
                {
                    SpawnPoint(benchRoot, "Bancada_Carpintaria", new Vector3(-4.5f, 0f, -19f), 180f);
                    SpawnPoint(benchRoot, "Bancada_Metal", new Vector3(0f, 0f, -19f), 180f);
                    SpawnPoint(benchRoot, "Bancada_Armas", new Vector3(4.5f, 0f, -19f), 180f);
                    SpawnPoint(benchRoot, "Fogueira", new Vector3(8f, 0f, -21f), 180f);
                }
            }

            if (nature)
                BuildNature(LoadPrefab<WorldItem>("ItemNoChao"));

            if (temperatureArea)
                BuildTemperatureArea(level, LoadLoot("Loot_Roupas"), LoadPrefab<WorldItem>("ItemNoChao"), wall, table);

            if (diseaseArea)
            {
                // Sistema 11: mesa na frente do nascimento com comida estragada, água suja e remédios (reaparecem).
                GameObject diseaseRoot = new GameObject("Doencas");
                Table(level, diseaseRoot, new Vector3(0f, 0f, -21f), table, LoadLoot("Loot_Doencas"), LoadPrefab<WorldItem>("ItemNoChao"), 3);
            }

            if (shootingRange)
            {
                // Sistema 13: alvos em fila, à direita do nascimento (0, 0, -25). Largura crescente para não se taparem.
                Material board = GetOrCreateMaterial("M_Alvo", new Color(0.9f, 0.88f, 0.8f));
                Material center = GetOrCreateMaterial("M_Alvo_Centro", new Color(0.8f, 0.2f, 0.15f));
                float[] distances = { 10f, 25f, 50f, 75f };
                for (int i = 0; i < distances.Length; i++)
                {
                    Vector3 pos = new Vector3(distances[i], 1.5f, -25f - i * 3f);
                    Block($"Alvo_{distances[i]:0}m", level, pos, new Vector3(0.1f, 1.6f, 1.2f), Vector3.zero, board);
                    Block("Centro", level, pos + Vector3.left * 0.06f, new Vector3(0.02f, 0.3f, 0.3f), Vector3.zero, center);
                    Block("Poste", level, pos + Vector3.down * 1.15f, new Vector3(0.1f, 0.7f, 0.1f), Vector3.zero, board);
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

            // Sistema 11: doenças na HUD (vazio enquanto o jogador está saudável).
            RectTransform diseaseRt = new GameObject("HUD_Doencas", typeof(RectTransform)).GetComponent<RectTransform>();
            diseaseRt.SetParent(hud.transform, false);
            UiFactory.Stretch(diseaseRt);
            diseaseRt.SetSiblingIndex(invRt.GetSiblingIndex()); // inventário fica por cima
            diseaseRt.gameObject.AddComponent<DiseaseHud>();

            // Sistema 12: sangramento e bandagem na HUD (vazio sem ferimento).
            RectTransform bleedingRt = new GameObject("HUD_Sangramento", typeof(RectTransform)).GetComponent<RectTransform>();
            bleedingRt.SetParent(hud.transform, false);
            UiFactory.Stretch(bleedingRt);
            bleedingRt.SetSiblingIndex(invRt.GetSiblingIndex()); // inventário fica por cima
            bleedingRt.gameObject.AddComponent<BleedingHud>();

            if (dayNight)
            {
                AddDayNight(startHour);
                RectTransform clockRt = new GameObject("HUD_Relogio", typeof(RectTransform)).GetComponent<RectTransform>();
                clockRt.SetParent(hud.transform, false);
                UiFactory.Stretch(clockRt);
                clockRt.SetSiblingIndex(invRt.GetSiblingIndex()); // inventário fica por cima
                clockRt.gameObject.AddComponent<ClockHud>();

                // Sistema 10: a temperatura só muda de verdade em cenas com dia e noite.
                RectTransform tempRt = new GameObject("HUD_Temperatura", typeof(RectTransform)).GetComponent<RectTransform>();
                tempRt.SetParent(hud.transform, false);
                UiFactory.Stretch(tempRt);
                tempRt.SetSiblingIndex(invRt.GetSiblingIndex()); // inventário fica por cima
                tempRt.gameObject.AddComponent<TemperatureHud>();
            }

            BaseWorld baseWorld = new GameObject("Mundo_Base").AddComponent<BaseWorld>();
            SetSerialized(baseWorld, "settings", AssetDatabase.LoadAssetAtPath<BuildingSettings>(BuildingAssets.SettingsPath));
            SetSerialized(baseWorld, "database", AssetDatabase.LoadAssetAtPath<ItemDatabase>(DataFolder + "/ItemDatabase.asset"));
            SetSerialized(baseWorld, "worldItemPrefab", LoadPrefab<WorldItem>("ItemNoChao"));

            AddNetwork(player.Prefab, player.SpawnablePrefabs, spawn.transform);

            EditorSceneManager.SaveScene(scene, scenePath);
            AddSceneToBuild(scenePath);
        }

        /// <summary>
        /// Sistema 10: tudo o que muda a temperatura, perto do nascimento (0, 0, -25):
        /// fogueira na frente, casa-abrigo à esquerda, lago à direita, câmara fria e sauna mais ao fundo, mesa com roupas.
        /// </summary>
        private static void BuildTemperatureArea(GameObject level, LootTable clothes, WorldItem worldItem, Material wall, Material tableMat)
        {
            GameObject root = new GameObject("Temperatura");
            root.transform.SetParent(level.transform, false);

            // Fogueira: anel de pedras, "chamas" e uma luz que pisca.
            Material stone = GetOrCreateMaterial("M_Pedra_Fogueira", new Color(0.4f, 0.4f, 0.42f));
            Material flame = GetOrCreateFlameMaterial();
            Vector3 fire = new Vector3(0f, 0f, -17f);
            GameObject fogueira = new GameObject("Fogueira");
            fogueira.transform.SetParent(root.transform, false);
            fogueira.transform.position = fire;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI * 2f / 8f;
                Block("Pedra", fogueira, fire + new Vector3(Mathf.Cos(a) * 0.7f, 0.12f, Mathf.Sin(a) * 0.7f), new Vector3(0.3f, 0.24f, 0.3f), new Vector3(0f, i * 25f, 0f), stone);
            }
            GameObject chama1 = Block("Chama", fogueira, fire + new Vector3(0f, 0.35f, 0f), new Vector3(0.45f, 0.7f, 0.45f), new Vector3(0f, 45f, 0f), flame);
            GameObject chama2 = Block("Chama_2", fogueira, fire + new Vector3(0f, 0.25f, 0f), new Vector3(0.6f, 0.45f, 0.6f), Vector3.zero, flame);
            Object.DestroyImmediate(chama1.GetComponent<Collider>());
            Object.DestroyImmediate(chama2.GetComponent<Collider>());
            chama1.isStatic = chama2.isStatic = false;
            Light light = new GameObject("Luz_Fogo").AddComponent<Light>();
            light.transform.SetParent(fogueira.transform, false);
            light.transform.position = fire + new Vector3(0f, 1.2f, 0f);
            light.type = LightType.Point;
            light.color = new Color(1f, 0.6f, 0.25f);
            light.range = 9f;
            light.intensity = 3f;
            light.shadows = LightShadows.None;
            HeatSource heat = fogueira.AddComponent<HeatSource>();
            SetSerialized(heat, "flameLight", light);

            // Casa com abrigo dentro (a área cobre o interior).
            Vector3 house = new Vector3(-13f, 0f, -20f);
            House("Casa_Abrigo", root, house, new Vector2(8f, 7f), wall);
            Zone("Area_Abrigo", root, house + new Vector3(0f, 1.5f, 0f), new Vector3(7.4f, 3f, 6.4f), TemperatureZone.Kind.Abrigo, 0f);

            // Lago raso: água azul (sem colisão, dá para entrar) e a área que molha.
            Material water = GetOrCreateMaterial("M_Agua", new Color(0.2f, 0.45f, 0.8f));
            Vector3 lake = new Vector3(13f, 0f, -20f);
            GameObject agua = Block("Lago", root, lake + new Vector3(0f, 0.05f, 0f), new Vector3(8f, 0.1f, 7f), Vector3.zero, water);
            Object.DestroyImmediate(agua.GetComponent<Collider>());
            Zone("Area_Agua", root, lake + new Vector3(0f, 1f, 0f), new Vector3(8f, 2f, 7f), TemperatureZone.Kind.Agua, -3f);

            // Câmara fria (casa azul): -25 °C a mais. Sauna (chão laranja, sem paredes): +25 °C.
            Material cold = GetOrCreateMaterial("M_Camara_Fria", new Color(0.6f, 0.8f, 0.95f));
            Vector3 coldRoom = new Vector3(-13f, 0f, -6f);
            House("Camara_Fria", root, coldRoom, new Vector2(8f, 7f), cold);
            Zone("Area_Camara_Fria", root, coldRoom + new Vector3(0f, 1.5f, 0f), new Vector3(7.4f, 3f, 6.4f), TemperatureZone.Kind.Clima, -25f);

            Material sauna = GetOrCreateMaterial("M_Sauna", new Color(0.95f, 0.5f, 0.15f));
            Vector3 saunaPos = new Vector3(13f, 0f, -6f);
            Floor("Sauna", root, saunaPos, new Vector2(8f, 7f), sauna);
            Zone("Area_Sauna", root, saunaPos + new Vector3(0f, 1.5f, 0f), new Vector3(8f, 3f, 7f), TemperatureZone.Kind.Clima, 25f);

            // Mesa com roupas perto do nascimento (reaparecem).
            if (clothes != null && worldItem != null)
            {
                GameObject lootRoot = new GameObject("Loot_Roupas");
                Table(level, lootRoot, new Vector3(-4f, 0f, -22f), tableMat, clothes, worldItem, 2);
                Table(level, lootRoot, new Vector3(4f, 0f, -22f), tableMat, clothes, worldItem, 2);
            }
        }

        /// <summary>
        /// Sistema 17: floresta à esquerda do nascimento (0, 0, -25), rochas à direita, três carcaças de carro e galhos e pedras soltos.
        /// O sorteio é sempre o mesmo, para a cena não mudar a cada montagem.
        /// </summary>
        private static void BuildNature(WorldItem worldItem)
        {
            GameObject root = new GameObject("Natureza");
            System.Random rng = new System.Random(17);
            float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);
            List<Vector3> used = new List<Vector3>();
            Vector3 Free(float x0, float x1, float z0, float z1, float gap)
            {
                Vector3 p = Vector3.zero;
                for (int tries = 0; tries < 60; tries++)
                {
                    p = new Vector3(Range(x0, x1), 0f, Range(z0, z1));
                    if (!used.Exists(u => Vector3.Distance(u, p) < gap))
                        break;
                }
                used.Add(p);
                return p;
            }

            for (int i = 0; i < 26; i++)
                ResourceAssets.Point(root, i % 3 == 2 ? "Arvore_Carvalho" : "Arvore_Pinheiro", Free(-38f, -9f, -48f, -12f, 4f), Range(0f, 360f), Range(0.85f, 1.2f));
            for (int i = 0; i < 8; i++)
                ResourceAssets.Point(root, "Rocha", Free(10f, 32f, -46f, -26f, 4.5f), Range(0f, 360f), Range(0.8f, 1.25f));
            ResourceAssets.Point(root, "Carcaca_Carro", new Vector3(11f, 0f, -13f), 25f, 1f);
            ResourceAssets.Point(root, "Carcaca_Carro", new Vector3(28f, 0f, 14f), 80f, 1f);
            ResourceAssets.Point(root, "Carcaca_Carro", new Vector3(-26f, 0f, 16f), 190f, 1f);

            LootTable loose = LoadLoot("Loot_Floresta");
            for (int i = 0; i < 10; i++)
                LootPoint(root, Free(-30f, 20f, -40f, -16f, 3f), loose, worldItem, 90f);
        }

        private static void Zone(string name, GameObject parent, Vector3 center, Vector3 size, TemperatureZone.Kind kind, float offset)
        {
            GameObject go = new GameObject(name, typeof(BoxCollider));
            go.transform.SetParent(parent.transform, false);
            go.transform.position = center;
            BoxCollider box = go.GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = size;
            TemperatureZone zone = go.AddComponent<TemperatureZone>();
            SerializedObject so = new SerializedObject(zone);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.FindProperty("offset").floatValue = offset;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Material das chamas: laranja que brilha (emissão), visível à noite.</summary>
        private static Material GetOrCreateFlameMaterial()
        {
            Material mat = GetOrCreateMaterial("M_Chama", new Color(1f, 0.55f, 0.1f));
            if (mat.HasProperty("_EmissionColor") && !mat.IsKeywordEnabled("_EMISSION"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", new Color(1f, 0.45f, 0.05f) * 2.5f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                EditorUtility.SetDirty(mat);
            }
            return mat;
        }

        /// <summary>Sistema 9: sol (a luz padrão da cena), lua, céu procedural e o relógio do mundo.</summary>
        private static void AddDayNight(float startHour)
        {
            DayNightSettings settings = GetOrCreateAsset<DayNightSettings>(DayNightSettingsPath);
            Material sky = GetOrCreateSkybox();

            Light sun = null;
            foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional)
                {
                    sun = l;
                    break;
                }
            }
            if (sun == null)
                sun = new GameObject("Sol").AddComponent<Light>();
            sun.gameObject.name = "Sol";
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;

            Light moon = new GameObject("Lua").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.shadows = LightShadows.None;
            moon.color = settings.moonColor;
            moon.intensity = settings.moonIntensity;

            GameObject go = new GameObject("Ciclo_DiaNoite");
            DayNightCycle cycle = go.AddComponent<DayNightCycle>();
            SerializedObject so = new SerializedObject(cycle);
            so.FindProperty("settings").objectReferenceValue = settings;
            so.FindProperty("sun").objectReferenceValue = sun;
            so.FindProperty("moon").objectReferenceValue = moon;
            so.FindProperty("skybox").objectReferenceValue = sky;
            so.FindProperty("startHourOverride").floatValue = startHour;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Para a cena já abrir no editor parecida com o jogo.
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = settings.ambientDay;
            RenderSettings.fog = settings.fog;
            RenderSettings.fogMode = FogMode.Exponential;
            RenderSettings.fogColor = settings.fogDay;
            RenderSettings.fogDensity = settings.fogDensityDay;
        }

        private static Material GetOrCreateSkybox()
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
            if (mat != null)
                return mat;

            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null)
            {
                Debug.LogWarning("[Zombie Survival] Shader Skybox/Procedural não encontrado; a cena fica com o céu padrão.");
                return null;
            }

            EnsureFolder(MaterialsFolder);
            mat = new Material(shader) { name = "M_Ceu" };
            mat.SetFloat("_SunSize", 0.04f);
            mat.SetFloat("_AtmosphereThickness", 1f);
            mat.SetColor("_SkyTint", new Color(0.5f, 0.5f, 0.5f));
            mat.SetColor("_GroundColor", new Color(0.37f, 0.35f, 0.34f));
            mat.SetFloat("_Exposure", 1.3f);
            AssetDatabase.CreateAsset(mat, SkyboxPath);
            return mat;
        }

        private static T LoadPrefab<T>(string name) where T : Component
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabsFolder + "/" + name + ".prefab");
            T comp = go != null ? go.GetComponent<T>() : null;
            if (comp == null)
                Debug.LogWarning($"[Zombie Survival] Prefab '{name}' não encontrado em Prefabs.");
            return comp;
        }

        /// <summary>Ponto onde nasce um armário/caixa de rede. yaw = para onde a frente aponta.</summary>
        private static void ContainerPoint(GameObject parent, string title, Vector3 position, float yaw, LootContainer prefab, LootTable table,
            int width, int height, int minRolls, int maxRolls, float respawn)
        {
            GameObject go = new GameObject("Ponto_" + title.Replace(' ', '_'));
            go.transform.SetParent(parent.transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            LootContainerPoint p = go.AddComponent<LootContainerPoint>();
            SerializedObject so = new SerializedObject(p);
            so.FindProperty("prefab").objectReferenceValue = prefab;
            so.FindProperty("title").stringValue = title;
            so.FindProperty("width").intValue = width;
            so.FindProperty("height").intValue = height;
            so.FindProperty("table").objectReferenceValue = table;
            so.FindProperty("minRolls").intValue = minRolls;
            so.FindProperty("maxRolls").intValue = maxRolls;
            so.FindProperty("respawnSeconds").floatValue = respawn;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Ponto onde o servidor cria um prefab de rede fixo (bancada). yaw = para onde a frente aponta.</summary>
        private static void SpawnPoint(GameObject parent, string prefab, Vector3 position, float yaw)
        {
            GameObject go = new GameObject("Ponto_" + prefab);
            go.transform.SetParent(parent.transform, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            SetSerialized(go.AddComponent<NetworkSpawnPoint>(), "prefab", LoadPrefab<NetworkObject>(prefab));
        }

        /// <summary>Mesa simples com pontos de loot em cima (os itens caem no tampo).</summary>
        private static void Table(GameObject level, GameObject lootRoot, Vector3 position, Material mat, LootTable table, WorldItem prefab, int points)
        {
            const float h = 0.8f;
            GameObject mesa = new GameObject("Mesa");
            mesa.transform.SetParent(level.transform, false);
            mesa.transform.position = position;
            Block("Tampo", mesa, position + new Vector3(0f, h - 0.04f, 0f), new Vector3(1.6f, 0.08f, 0.9f), Vector3.zero, mat);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * 0.7f, z = (i < 2 ? -1f : 1f) * 0.35f;
                Block("Perna", mesa, position + new Vector3(x, (h - 0.08f) * 0.5f, z), new Vector3(0.08f, h - 0.08f, 0.08f), Vector3.zero, mat);
            }
            for (int i = 0; i < points; i++)
            {
                float x = points == 1 ? 0f : -0.4f + i * 0.8f / (points - 1);
                LootPoint(lootRoot, position + new Vector3(x, h + 0.3f, 0f), table, prefab, 45f);
            }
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
