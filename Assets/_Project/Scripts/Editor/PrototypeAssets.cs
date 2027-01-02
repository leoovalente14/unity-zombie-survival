using System;
using System.Collections.Generic;
using FishNet.Component.Transforming;
using FishNet.Object;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Crafting;
using ZombieSurvival.Gathering;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Zombies;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Cria os dados e prefabs dos sistemas 3 a 8: itens (Data/Items), lista de itens, configurações do inventário,
    /// tabelas de loot (Data/Loot), tipos de zumbi (Data/Zombies), prefab do item no chão e prefabs dos zumbis.
    /// Os .asset de dados só são criados se não existirem (seus ajustes no Inspector são mantidos).
    /// Os prefabs são recriados sempre (para acompanhar o código).
    /// </summary>
    internal static class PrototypeAssets
    {
        private const string ItemsFolder = DataFolder + "/Items";
        private const string LootFolder = DataFolder + "/Loot";
        private const string RecipesFolder = DataFolder + "/Recipes";
        private const string ZombiesFolder = DataFolder + "/Zombies";

        internal struct Result
        {
            public ItemDatabase Database;
            public InventorySettings InventorySettings;
            public BleedingSettings BleedingSettings;
            public RecipeBook Recipes;
            public ItemModelCatalog ItemModels;
            public WorldItem WorldItemPrefab;
            public LootContainer ArmarioPrefab;
            public LootContainer ArmarioRemediosPrefab;
            public LootContainer CaixaPrefab;
            public ResourceNode[] Resources;
            public LootTable LootCidade;
            public LootTable LootHospital;
            public LootTable LootMilitar;
            public LootTable LootRoupas;
            public ZombieController ZumbiComum;
            public ZombieController ZumbiCorredor;
            public ZombieController ZumbiChefe;
            public List<NetworkObject> NetworkPrefabs;
        }

        public static Result Prepare()
        {
            Result r = new Result();

            // ---------------------------------------------------------- Itens
            Dictionary<string, ItemDefinition> items = new Dictionary<string, ItemDefinition>();
            void Item(string id, string name, string shortName, ItemCategory cat, int w, int h, float kg, int stack, Color color,
                string description, Action<ItemDefinition> extra = null)
            {
                items[id] = GetOrCreateItem(id, d =>
                {
                    d.displayName = name;
                    d.shortName = shortName;
                    d.category = cat;
                    d.width = w;
                    d.height = h;
                    d.weight = kg;
                    d.maxStack = stack;
                    d.color = color;
                    d.description = description;
                    extra?.Invoke(d);
                });
            }

            Item("lata_feijao", "Lata de feijão", "FEIJÃO", ItemCategory.Comida, 1, 1, 0.4f, 1, new Color(0.75f, 0.45f, 0.2f), "Mata a fome.", d => d.food = 30f);
            Item("garrafa_agua", "Garrafa de água", "ÁGUA", ItemCategory.Bebida, 1, 2, 0.6f, 1, new Color(0.25f, 0.55f, 0.95f), "Mata a sede.", d => d.water = 40f);
            Item("bandagem", "Bandagem", "BAND.", ItemCategory.Medico, 1, 1, 0.1f, 5, new Color(0.9f, 0.85f, 0.8f), "Cura um pouco.", d => d.heal = 15f);
            Item("kit_medico", "Kit médico", "KIT MÉD.", ItemCategory.Medico, 2, 2, 1.0f, 1, new Color(0.85f, 0.2f, 0.25f), "Cura bastante.", d => d.heal = 60f);
            Item("madeira", "Tábua de madeira", "MADEIRA", ItemCategory.Recurso, 2, 1, 1.0f, 10, new Color(0.55f, 0.38f, 0.2f), "Para construir (Fase 3).");
            Item("pedra", "Pedra", "PEDRA", ItemCategory.Recurso, 1, 1, 1.5f, 10, new Color(0.55f, 0.55f, 0.55f), "Para construir (Fase 3).");
            Item("sucata_metal", "Sucata de metal", "SUCATA", ItemCategory.Recurso, 2, 2, 6.0f, 5, new Color(0.45f, 0.5f, 0.55f), "Pesada. Boa para testar o peso.");
            Item("taco", "Taco de beisebol", "TACO", ItemCategory.Arma, 1, 3, 1.2f, 1, new Color(0.8f, 0.65f, 0.4f), "Arma corpo a corpo rápida.",
                d => { d.meleeDamage = 25f; d.meleeRange = 2.0f; d.meleeCooldown = 0.6f; });
            Item("machado", "Machado", "MACHADO", ItemCategory.Arma, 1, 3, 2.5f, 1, new Color(0.7f, 0.25f, 0.2f), "Arma corpo a corpo forte e lenta.",
                d => { d.meleeDamage = 45f; d.meleeRange = 2.2f; d.meleeCooldown = 1.0f; });
            Item("faca", "Faca", "FACA", ItemCategory.Arma, 1, 2, 0.3f, 1, new Color(0.75f, 0.75f, 0.8f), "Fraca, mas muito rápida.",
                d => { d.meleeDamage = 15f; d.meleeRange = 1.6f; d.meleeCooldown = 0.35f; });
            Item("rifle", "Rifle", "RIFLE", ItemCategory.Arma, 4, 2, 4.0f, 1, new Color(0.25f, 0.3f, 0.2f), RifleDescription);
            Item("municao_556", "Munição 5.56", "5.56", ItemCategory.Municao, 1, 1, 0.012f, 30, new Color(0.85f, 0.7f, 0.2f), AmmoDescription);
            // Fora do Item(...): assim o rifle que já existia também ganha a munição.
            if (items["rifle"].ammo == null)
            {
                items["rifle"].ammo = items["municao_556"];
                EditorUtility.SetDirty(items["rifle"]);
            }
            SetUpRifle(items["rifle"], items["municao_556"]);
            Item("mochila_pequena", "Mochila pequena", "MOCHILA P", ItemCategory.Mochila, 2, 2, 0.5f, 1, new Color(0.4f, 0.45f, 0.3f), "Espaço 4x3.",
                d => { d.backpackWidth = 4; d.backpackHeight = 3; });
            Item("mochila_media", "Mochila de trilha", "MOCHILA M", ItemCategory.Mochila, 3, 3, 1.0f, 1, new Color(0.25f, 0.4f, 0.55f), "Espaço 5x5.",
                d => { d.backpackWidth = 5; d.backpackHeight = 5; });
            Item("mochila_militar", "Mochila militar", "MOCHILA G", ItemCategory.Mochila, 3, 4, 1.5f, 1, new Color(0.3f, 0.35f, 0.2f), "Espaço 7x6.",
                d => { d.backpackWidth = 7; d.backpackHeight = 6; });

            // Roupas (Sistema 10): "warmth" = quantos °C esquentam no frio.
            void Clothing(string id, string name, string shortName, ClothingSlot slot, float warmth, int w, int h, float kg, Color color, string description) =>
                Item(id, name, shortName, ItemCategory.Roupa, w, h, kg, 1, color, description, d => { d.clothingSlot = slot; d.warmth = warmth; });
            Clothing("gorro", "Gorro de lã", "GORRO", ClothingSlot.Cabeca, 3f, 1, 1, 0.2f, new Color(0.7f, 0.25f, 0.25f), "Esquenta a cabeça.");
            Clothing("jaqueta", "Jaqueta", "JAQUETA", ClothingSlot.Tronco, 7f, 2, 2, 1.2f, new Color(0.35f, 0.4f, 0.5f), "Agasalho leve.");
            Clothing("casaco_inverno", "Casaco de inverno", "CASACO", ClothingSlot.Tronco, 13f, 2, 3, 2.5f, new Color(0.2f, 0.3f, 0.45f), "Muito quente. No calor incomoda.");
            Clothing("calca_jeans", "Calça jeans", "JEANS", ClothingSlot.Pernas, 3f, 2, 2, 0.8f, new Color(0.25f, 0.35f, 0.6f), "Calça comum.");
            Clothing("calca_termica", "Calça térmica", "TÉRMICA", ClothingSlot.Pernas, 6f, 2, 2, 1.0f, new Color(0.3f, 0.3f, 0.3f), "Calça para o frio.");
            Item("cinto", "Cinto de teste", "CINTO", ItemCategory.Roupa, 2, 1, 0.4f, 1, new Color(0.45f, 0.3f, 0.18f), "Cinto provisório. Libera 3 espaços a mais na hotbar.",
                d => { d.clothingSlot = ClothingSlot.Cintura; d.extraHotbarSlots = 3; });

            // Doenças (Sistema 11): comida estragada e água suja podem intoxicar; remédios curam.
            Item("comida_estragada", "Comida estragada", "ESTRAG.", ItemCategory.Comida, 1, 1, 0.4f, 1, new Color(0.45f, 0.5f, 0.25f),
                "Mata a fome, mas pode fazer mal.", d => { d.food = 25f; d.poisonChance = 0.7f; d.poison = 45f; });
            Item("agua_suja", "Garrafa de água suja", "ÁGUA SUJA", ItemCategory.Bebida, 1, 2, 0.6f, 1, new Color(0.45f, 0.5f, 0.35f),
                "Mata a sede, mas pode fazer mal.", d => { d.water = 35f; d.poisonChance = 0.5f; d.poison = 35f; });
            Item("antibiotico", "Antibióticos", "ANTIBIÓT.", ItemCategory.Medico, 1, 1, 0.05f, 4, new Color(0.95f, 0.95f, 0.95f),
                "Trata a infecção de zumbi e a segura por alguns minutos.", d => d.cureInfection = 50f);
            Item("carvao_ativado", "Carvão ativado", "CARVÃO", ItemCategory.Medico, 1, 1, 0.05f, 4, new Color(0.2f, 0.2f, 0.22f),
                "Trata a intoxicação.", d => d.curePoison = 60f);

            // Sangramento (Sistema 12): bandagens são achadas limpas ou sujas; a suja pode infeccionar.
            Item("bandagem_suja", "Bandagem suja", "B. SUJA", ItemCategory.Medico, 1, 1, 0.1f, 5, new Color(0.5f, 0.42f, 0.32f),
                DirtyBandageDescription);
            SetUpBleedingItems(items);

            // Crafting (Sistema 14): limpeza e material básico.
            Item("alcool", "Álcool", "ÁLCOOL", ItemCategory.Diversos, 1, 1, 0.3f, 3, new Color(0.3f, 0.55f, 0.8f),
                "Limpa uma pilha de bandagens sujas (clique direito).", d => d.washesItems = true);
            Item("produto_limpeza", "Produto de limpeza", "LIMPEZA", ItemCategory.Diversos, 1, 2, 0.6f, 1, new Color(0.5f, 0.6f, 0.3f),
                "Limpa uma pilha de bandagens sujas (clique direito).", d => d.washesItems = true);
            Item("tecido", "Tecido", "TECIDO", ItemCategory.Recurso, 1, 1, 0.05f, 10, new Color(0.65f, 0.35f, 0.3f), "Retalhos de pano. Serve para fabricar.");
            if (items["bandagem_suja"].description != DirtyBandageDescription)
            {
                items["bandagem_suja"].description = DirtyBandageDescription;
                EditorUtility.SetDirty(items["bandagem_suja"]);
            }
            // Durabilidade (Sistema 16): golpes que acertam, ou tiros, até quebrar.
            Item("kit_arma", "Kit de arma", "KIT ARMA", ItemCategory.Ferramenta, 2, 1, 0.8f, 1, new Color(0.45f, 0.42f, 0.3f),
                "Óleo, escova e chaves. Conserta metade do estado de uma arma.", d => d.repairsWeapon = 0.5f);
            SetUpDurability(items["taco"], 150);
            SetUpDurability(items["machado"], 200);
            SetUpDurability(items["faca"], 150);
            SetUpDurability(items["rifle"], 600);
            // Coleta (Sistema 17).
            Item("picareta", "Picareta", "PICARETA", ItemCategory.Arma, 2, 3, 3.0f, 1, new Color(0.55f, 0.45f, 0.35f), "Quebra pedra e desmonta carcaças.",
                d => { d.meleeDamage = 35f; d.meleeRange = 2.2f; d.meleeCooldown = 1.1f; d.durability = 200; d.harvestStone = 2; d.harvestMetal = 1; });
            Item("machado_pedra", "Machado de pedra", "MACH. PEDRA", ItemCategory.Arma, 1, 3, 1.8f, 1, new Color(0.5f, 0.45f, 0.38f), "Improvisado. Corta devagar e gasta logo.",
                d => { d.meleeDamage = 22f; d.meleeRange = 2.0f; d.meleeCooldown = 1.0f; d.durability = 70; d.harvestWood = 1; });
            Item("picareta_pedra", "Picareta de pedra", "PIC. PEDRA", ItemCategory.Arma, 2, 3, 2.0f, 1, new Color(0.5f, 0.45f, 0.38f), "Improvisada. Quebra devagar e gasta logo.",
                d => { d.meleeDamage = 20f; d.meleeRange = 2.0f; d.meleeCooldown = 1.1f; d.durability = 70; d.harvestStone = 1; d.harvestMetal = 1; });
            SetUpGathering(items);

            // Construção (Sistema 19): o martelo e os objetos que se colocam no chão.
            Item("martelo", "Martelo de construção", "MARTELO", ItemCategory.Arma, 1, 2, 0.8f, 1, new Color(0.6f, 0.5f, 0.4f), "Na mão, liga o modo de construir.",
                d => d.buildsBase = true);
            void Furniture(string id, string name, string shortName, float kg, string description) =>
                Item(id, name, shortName, ItemCategory.Diversos, 2, 2, kg, 1, new Color(0.5f, 0.4f, 0.28f), description);
            Furniture("bancada_carpintaria", "Bancada de carpintaria", "CARPINTARIA", 8f, "Para objetos da base e de madeira.");
            Furniture("bancada_metal", "Bancada de metal", "B. METAL", 8f, "Para machado, picareta e outros de metal.");
            Furniture("bancada_armas", "Bancada de armas", "B. ARMAS", 8f, "Conserta e fabrica armas e munição.");
            Furniture("bau", "Baú", "BAÚ", 5f, "Guarda 8x6 de itens na base.");
            Furniture("armario_base", "Armário da base", "A. BASE", 5f, "Protege 20 m em volta: zumbis não nascem e outros não constroem.");
            Furniture("cama", "Cama", "CAMA", 5f, "Marque com E para renascer nela.");
            Furniture("fogueira", "Fogueira", "FOGUEIRA", 4f, "Esquenta quem está perto.");

            // Bancadas e plantas (Sistema 18).
            Item("lanca", "Lança de madeira", "LANÇA", ItemCategory.Arma, 1, 4, 1.5f, 1, new Color(0.6f, 0.45f, 0.28f), "Feita na mão. Alcança longe, mas gasta logo.",
                d => { d.meleeDamage = 28f; d.meleeRange = 3.0f; d.meleeCooldown = 0.9f; d.durability = 60; });
            Item("taco_pregos", "Taco com pregos", "T. PREGOS", ItemCategory.Arma, 1, 3, 1.5f, 1, new Color(0.7f, 0.5f, 0.35f), "Taco reforçado na bancada.",
                d => { d.meleeDamage = 38f; d.meleeRange = 2.0f; d.meleeCooldown = 0.65f; d.durability = 180; });
            // Cozinha, luvas e calçados (Sistema 20).
            Item("batata", "Batata", "BATATA", ItemCategory.Comida, 1, 1, 0.25f, 5, new Color(0.62f, 0.48f, 0.28f), "Crua pode fazer mal. Asse na fogueira.",
                d => { d.food = 8f; d.poisonChance = 0.3f; d.poison = 20f; });
            Item("batata_assada", "Batata assada", "B. ASSADA", ItemCategory.Comida, 1, 1, 0.25f, 5, new Color(0.7f, 0.5f, 0.25f), "Simples e quente.",
                d => { d.food = 25f; d.warmMinutes = 3f; });
            Item("feijao_quente", "Feijão quente", "F. QUENTE", ItemCategory.Comida, 1, 1, 0.4f, 1, new Color(0.7f, 0.35f, 0.18f), "Bem melhor do que frio na lata.",
                d => { d.food = 45f; d.warmMinutes = 5f; });
            Item("sopa", "Sopa de batata", "SOPA", ItemCategory.Comida, 1, 1, 0.6f, 1, new Color(0.75f, 0.55f, 0.3f), "Mata a fome e a sede.",
                d => { d.food = 55f; d.water = 25f; d.warmMinutes = 8f; });
            Item("panela", "Panela", "PANELA", ItemCategory.Ferramenta, 2, 1, 1.0f, 1, new Color(0.4f, 0.43f, 0.46f), "Para ferver água e fazer sopa na fogueira. Não se gasta.");
            Clothing("luvas_la", "Luvas de lã", "LUVAS LÃ", ClothingSlot.Maos, 3f, 1, 1, 0.1f, new Color(0.7f, 0.25f, 0.25f), "Esquentam as mãos.");
            Item("luvas_trabalho", "Luvas de trabalho", "LUVAS", ItemCategory.Roupa, 1, 1, 0.2f, 1, new Color(0.65f, 0.5f, 0.3f), "Couro grosso. Poupam a ferramenta.",
                d => { d.clothingSlot = ClothingSlot.Maos; d.warmth = 1f; d.toolWear = 0.7f; });
            Item("tenis", "Tênis", "TÊNIS", ItemCategory.Roupa, 2, 1, 0.6f, 1, new Color(0.3f, 0.45f, 0.65f), "Leves e silenciosos.",
                d => { d.clothingSlot = ClothingSlot.Pes; d.warmth = 1f; d.stepNoise = 0.7f; });
            Clothing("botas", "Botas", "BOTAS", ClothingSlot.Pes, 4f, 2, 2, 1.5f, new Color(0.4f, 0.28f, 0.18f), "Quentes, de couro.");

            void Blueprint(string id, string what) =>
                Item("planta_" + id, "Planta: " + what, "PLANTA", ItemCategory.Diversos, 1, 1, 0.05f, 1, new Color(0.25f, 0.42f, 0.62f), "Use para aprender a receita.");
            Blueprint("municao", "munição 5.56");
            Blueprint("rifle", "rifle");
            Blueprint("mochila", "mochila de trilha");
            Blueprint("kit_medico", "kit médico");
            r.Recipes = PrepareRecipes(items);
            r.BleedingSettings = GetOrCreateAsset<BleedingSettings>(DataFolder + "/BleedingSettings.asset");
            r.Database = GetOrCreateAsset<ItemDatabase>(DataFolder + "/ItemDatabase.asset");
            List<ItemDefinition> all = new List<ItemDefinition>(r.Database.Items);
            foreach (ItemDefinition d in items.Values)
            {
                if (!all.Contains(d))
                    all.Add(d);
            }
            all.RemoveAll(d => d == null);
            ItemIcons.LinkAll();
            r.Database.SetItems(all);
            EditorUtility.SetDirty(r.Database);

            // Cada planta aponta para a receita que ensina.
            foreach ((string plan, string recipe) in new[] { ("planta_municao", "municao_556"), ("planta_rifle", "rifle"), ("planta_mochila", "mochila_media"), ("planta_kit_medico", "kit_medico") })
            {
                if (items[plan].teaches != null)
                    continue;
                items[plan].teaches = r.Recipes.Get(recipe);
                EditorUtility.SetDirty(items[plan]);
            }

            // ---------------------------------------------------------- Inventário
            bool newSettings = AssetDatabase.LoadAssetAtPath<InventorySettings>(DataFolder + "/InventorySettings.asset") == null;
            r.InventorySettings = GetOrCreateAsset<InventorySettings>(DataFolder + "/InventorySettings.asset");
            if (newSettings)
            {
                InventorySettings s = r.InventorySettings;
                s.debugKit = new List<InventorySettings.DebugKitEntry>
                {
                    Kit(items["lata_feijao"], 2), Kit(items["garrafa_agua"], 2), Kit(items["bandagem"], 3),
                    Kit(items["kit_medico"], 1), Kit(items["taco"], 1), Kit(items["madeira"], 6), Kit(items["pedra"], 4),
                };
                s.debugBackpacks = new List<ItemDefinition> { items["mochila_pequena"], items["mochila_media"], items["mochila_militar"] };
                s.debugHeavyItem = items["sucata_metal"];
                EditorUtility.SetDirty(s);
            }

            if (r.InventorySettings.debugClothes == null || r.InventorySettings.debugClothes.Count == 0)
            {
                r.InventorySettings.debugClothes = new List<ItemDefinition> { items["gorro"], items["jaqueta"], items["calca_jeans"], items["casaco_inverno"], items["cinto"] };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugDiseaseKit == null || r.InventorySettings.debugDiseaseKit.Count == 0)
            {
                r.InventorySettings.debugDiseaseKit = new List<ItemDefinition>
                    { items["comida_estragada"], items["agua_suja"], items["antibiotico"], items["carvao_ativado"] };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugBleedingKit == null || r.InventorySettings.debugBleedingKit.Count == 0)
            {
                r.InventorySettings.debugBleedingKit = new List<InventorySettings.DebugKitEntry>
                    { Kit(items["bandagem"], 2), Kit(items["bandagem_suja"], 3), Kit(items["kit_medico"], 1) };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugGunKit == null || r.InventorySettings.debugGunKit.Count == 0)
            {
                r.InventorySettings.debugGunKit = new List<InventorySettings.DebugKitEntry> { Kit(items["rifle"], 1), Kit(items["municao_556"], 90) };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (!r.InventorySettings.debugGunKit.Exists(k => k.item == items["kit_arma"]))
            {
                r.InventorySettings.debugGunKit.Add(Kit(items["kit_arma"], 1));
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugGatherKit == null || r.InventorySettings.debugGatherKit.Count == 0)
            {
                r.InventorySettings.debugGatherKit = new List<InventorySettings.DebugKitEntry>
                    { Kit(items["mochila_militar"], 1), Kit(items["machado"], 1), Kit(items["picareta"], 1) };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugCookKit == null || r.InventorySettings.debugCookKit.Count == 0)
            {
                r.InventorySettings.debugCookKit = new List<InventorySettings.DebugKitEntry>
                {
                    Kit(items["mochila_media"], 1), Kit(items["fogueira"], 1), Kit(items["panela"], 1), Kit(items["batata"], 5), Kit(items["lata_feijao"], 1),
                    Kit(items["garrafa_agua"], 1), Kit(items["agua_suja"], 1), Kit(items["madeira"], 2), Kit(items["tenis"], 1), Kit(items["botas"], 1),
                    Kit(items["luvas_la"], 1), Kit(items["luvas_trabalho"], 1),
                };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugBuildKit == null || r.InventorySettings.debugBuildKit.Count == 0)
            {
                r.InventorySettings.debugBuildKit = new List<InventorySettings.DebugKitEntry>
                    { Kit(items["mochila_militar"], 1), Kit(items["martelo"], 1), Kit(items["madeira"], 20), Kit(items["bau"], 1), Kit(items["cama"], 1) };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugBenchKit == null || r.InventorySettings.debugBenchKit.Count == 0)
            {
                r.InventorySettings.debugBenchKit = new List<InventorySettings.DebugKitEntry>
                {
                    Kit(items["mochila_militar"], 1), Kit(items["sucata_metal"], 10), Kit(items["madeira"], 6), Kit(items["tecido"], 5), Kit(items["carvao_ativado"], 2),
                    Kit(items["taco"], 1), Kit(items["planta_municao"], 1), Kit(items["planta_rifle"], 1), Kit(items["planta_mochila"], 1), Kit(items["planta_kit_medico"], 1),
                };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            if (r.InventorySettings.debugCraftingKit == null || r.InventorySettings.debugCraftingKit.Count == 0)
            {
                r.InventorySettings.debugCraftingKit = new List<InventorySettings.DebugKitEntry>
                {
                    Kit(items["mochila_media"], 1), Kit(items["tecido"], 6), Kit(items["bandagem_suja"], 3), Kit(items["alcool"], 1),
                    Kit(items["produto_limpeza"], 1), Kit(items["madeira"], 2), Kit(items["pedra"], 1), Kit(items["sucata_metal"], 1),
                    Kit(items["jaqueta"], 2), // a 1ª é vestida sozinha; a 2ª fica guardada para rasgar
                };
                EditorUtility.SetDirty(r.InventorySettings);
            }

            // ---------------------------------------------------------- Loot
            r.LootCidade = GetOrCreateLoot("Loot_Cidade", new[]
            {
                Entry(items["lata_feijao"], 5, 1, 1), Entry(items["garrafa_agua"], 5, 1, 1), Entry(items["bandagem"], 3, 1, 3),
                Entry(items["madeira"], 4, 2, 5), Entry(items["pedra"], 3, 1, 4), Entry(items["taco"], 1.5f, 1, 1),
                Entry(items["faca"], 1.5f, 1, 1), Entry(items["mochila_pequena"], 1.5f, 1, 1), Entry(items["sucata_metal"], 1, 1, 2),
            });
            // Roupas aparecem nas casas da cidade (tabelas antigas ganham as linhas que faltam).
            AddMissing(r.LootCidade, Entry(items["gorro"], 1.5f, 1, 1), Entry(items["jaqueta"], 1.5f, 1, 1), Entry(items["calca_jeans"], 1.5f, 1, 1),
                Entry(items["casaco_inverno"], 0.7f, 1, 1), Entry(items["calca_termica"], 0.7f, 1, 1));
            AddMissing(r.LootCidade, Entry(items["comida_estragada"], 3f, 1, 1), Entry(items["agua_suja"], 2.5f, 1, 1),
                Entry(items["carvao_ativado"], 0.8f, 1, 2), Entry(items["antibiotico"], 0.5f, 1, 1));
            AddMissing(r.LootCidade, Entry(items["bandagem_suja"], 2f, 1, 2));
            AddMissing(r.LootCidade, Entry(items["tecido"], 3f, 1, 3), Entry(items["produto_limpeza"], 1.5f, 1, 1), Entry(items["alcool"], 1f, 1, 1));
            AddMissing(r.LootCidade, Entry(items["batata"], 4f, 1, 3), Entry(items["panela"], 1f, 1, 1), Entry(items["tenis"], 1.2f, 1, 1),
                Entry(items["luvas_la"], 1f, 1, 1), Entry(items["luvas_trabalho"], 0.8f, 1, 1), Entry(items["botas"], 0.6f, 1, 1));
            r.LootRoupas = GetOrCreateLoot("Loot_Roupas", new[]
            {
                Entry(items["gorro"], 2, 1, 1), Entry(items["jaqueta"], 2, 1, 1), Entry(items["casaco_inverno"], 1, 1, 1),
                Entry(items["calca_jeans"], 2, 1, 1), Entry(items["calca_termica"], 1, 1, 1),
            });
            AddMissing(r.LootRoupas, Entry(items["luvas_la"], 1f, 1, 1), Entry(items["tenis"], 1f, 1, 1), Entry(items["botas"], 1f, 1, 1));
            r.LootHospital = GetOrCreateLoot("Loot_Hospital", new[]
            {
                Entry(items["bandagem"], 6, 2, 5), Entry(items["kit_medico"], 4, 1, 1), Entry(items["garrafa_agua"], 3, 1, 1),
                Entry(items["faca"], 1, 1, 1), Entry(items["mochila_media"], 1, 1, 1),
            });
            AddMissing(r.LootHospital, Entry(items["antibiotico"], 4f, 1, 3), Entry(items["carvao_ativado"], 3f, 1, 3));
            AddMissing(r.LootHospital, Entry(items["alcool"], 3f, 1, 2), Entry(items["produto_limpeza"], 1.5f, 1, 1));
            r.LootMilitar = GetOrCreateLoot("Loot_Militar", new[]
            {
                Entry(items["rifle"], 2, 1, 1), Entry(items["municao_556"], 5, 10, 30), Entry(items["machado"], 2, 1, 1),
                Entry(items["mochila_militar"], 1.5f, 1, 1), Entry(items["kit_medico"], 2, 1, 1), Entry(items["lata_feijao"], 2, 1, 1),
            });

            AddMissing(r.LootMilitar, Entry(items["antibiotico"], 1.5f, 1, 2), Entry(items["kit_arma"], 2f, 1, 1), Entry(items["botas"], 1.5f, 1, 1), Entry(items["luvas_trabalho"], 1.5f, 1, 1));
            AddMissing(r.LootCidade, Entry(items["kit_arma"], 0.8f, 1, 1));
            AddMissing(r.LootCidade, Entry(items["machado"], 0.8f, 1, 1), Entry(items["picareta"], 0.8f, 1, 1));
            AddMissing(r.LootMilitar, Entry(items["picareta"], 1.5f, 1, 1));
            AddMissing(r.LootCidade, Entry(items["planta_mochila"], 0.5f, 1, 1));
            AddMissing(r.LootHospital, Entry(items["planta_kit_medico"], 0.8f, 1, 1));
            AddMissing(r.LootMilitar, Entry(items["planta_municao"], 1f, 1, 1), Entry(items["planta_rifle"], 0.6f, 1, 1));
            GetOrCreateLoot("Loot_Floresta", new[] { Entry(items["madeira"], 1, 1, 2), Entry(items["pedra"], 1, 1, 2) });
            GetOrCreateLoot("Loot_Doencas", new[]
            {
                Entry(items["comida_estragada"], 2, 1, 1), Entry(items["agua_suja"], 2, 1, 1),
                Entry(items["antibiotico"], 1.5f, 1, 2), Entry(items["carvao_ativado"], 1.5f, 1, 2),
            });

            // ---------------------------------------------------------- Zumbis
            ZombieDefinition comum = GetOrCreateZombie("Zumbi_Comum", z =>
            {
                z.displayName = "Zumbi comum";
                z.color = new Color(0.35f, 0.6f, 0.3f);
            });
            ZombieDefinition corredor = GetOrCreateZombie("Zumbi_Corredor", z =>
            {
                z.displayName = "Zumbi corredor";
                z.color = new Color(0.75f, 0.7f, 0.25f);
                z.scale = 0.9f;
                z.maxHealth = 60f;
                z.walkSpeed = 0.8f;
                z.chaseSpeed = 6.2f;
                z.attackDamage = 8f;
                z.attackCooldown = 0.9f;
                z.hearingMultiplier = 1.3f;
                z.infectionChance = 0.25f;
                z.infectionAmount = 15f;
                z.bleedingChance = 0.4f;
                z.bleedingAmount = 20f;
                z.xpReward = 15f;
            });
            ZombieDefinition chefe = GetOrCreateZombie("Zumbi_Chefe", z =>
            {
                z.displayName = "Brutamonte (chefe)";
                z.color = new Color(0.55f, 0.15f, 0.15f);
                z.scale = 1.6f;
                z.isBoss = true;
                z.maxHealth = 400f;
                z.walkSpeed = 0.5f;
                z.chaseSpeed = 3.2f;
                z.attackRange = 2.4f;
                z.attackDamage = 30f;
                z.attackCooldown = 2f;
                z.sightRange = 22f;
                z.infectionChance = 0.6f;
                z.infectionAmount = 35f;
                z.bleedingChance = 0.8f;
                z.bleedingAmount = 60f;
                z.xpReward = 100f;
            });

            // ---------------------------------------------------------- Prefabs
            Material itemMat = GetOrCreateMaterial("M_Item", Color.white);
            Material zombieMat = GetOrCreateMaterial("M_Zumbi", Color.white);
            Material eyeMat = GetOrCreateMaterial("M_Zumbi_Olhos", new Color(0.9f, 0.1f, 0.1f));

            r.ItemModels = ItemModelAssets.PrepareCatalog();
            r.WorldItemPrefab = CreateWorldItemPrefab(r.Database, r.ItemModels, itemMat);
            r.ArmarioPrefab = CreateContainerPrefab("Armario", new Vector3(1.1f, 2.0f, 0.6f),
                GetOrCreateMaterial("M_Armario", new Color(0.5f, 0.33f, 0.2f)), GetOrCreateMaterial("M_Armario_Porta", new Color(0.35f, 0.22f, 0.12f)));
            r.ArmarioRemediosPrefab = CreateContainerPrefab("Armario_Remedios", new Vector3(1.0f, 1.95f, 0.5f),
                GetOrCreateMaterial("M_Armario_Remedios", new Color(0.88f, 0.9f, 0.87f)), GetOrCreateMaterial("M_Armario_Remedios_Porta", new Color(0.53f, 0.71f, 0.77f)));
            r.CaixaPrefab = CreateContainerPrefab("Caixa_Militar", new Vector3(1.4f, 0.7f, 0.8f),
                GetOrCreateMaterial("M_Caixa_Militar", new Color(0.3f, 0.38f, 0.22f)), GetOrCreateMaterial("M_Caixa_Militar_Tampa", new Color(0.2f, 0.26f, 0.15f)));
            // Modelo 3D animado (Art/Models/Zumbi). Se não estiver no projeto, usa o boneco de formas simples.
            bool hasModel = ZombieModelAssets.TryPrepare(out ZombieModelAssets.Parts model);
            if (!hasModel)
                Debug.LogWarning("[Zombie Survival] Modelo do zumbi não encontrado; usando o boneco simples.");
            r.ZumbiComum = CreateZombiePrefab("Zumbi_Comum", comum, zombieMat, eyeMat, hasModel, model);
            r.ZumbiCorredor = CreateZombiePrefab("Zumbi_Corredor", corredor, zombieMat, eyeMat, hasModel, model);
            r.ZumbiChefe = CreateZombiePrefab("Zumbi_Chefe", chefe, zombieMat, eyeMat, hasModel, model);

            List<NetworkObject> buildingPrefabs = BuildingAssets.Create(items);
            r.Resources = ResourceAssets.CreatePrefabs(items);

            r.NetworkPrefabs = new List<NetworkObject>
            {
                r.WorldItemPrefab.GetComponent<NetworkObject>(),
                r.ArmarioPrefab.GetComponent<NetworkObject>(),
                r.ArmarioRemediosPrefab.GetComponent<NetworkObject>(),
                r.CaixaPrefab.GetComponent<NetworkObject>(),
                r.ZumbiComum.GetComponent<NetworkObject>(),
                r.ZumbiCorredor.GetComponent<NetworkObject>(),
                r.ZumbiChefe.GetComponent<NetworkObject>(),
            };
            r.NetworkPrefabs.AddRange(buildingPrefabs);
            foreach (ResourceNode node in r.Resources)
                r.NetworkPrefabs.Add(node.GetComponent<NetworkObject>());

            AssetDatabase.SaveAssets();
            return r;
        }

        // ------------------------------------------------------------------ Dados

        private static ItemDefinition GetOrCreateItem(string id, Action<ItemDefinition> init)
        {
            string path = ItemsFolder + "/" + id + ".asset";
            ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (def != null)
                return def;

            def = GetOrCreateAsset<ItemDefinition>(path);
            def.id = id;
            init(def);
            EditorUtility.SetDirty(def);
            return def;
        }

        /// <summary>
        /// Liga as propriedades do Sistema 12 também nos itens que já existiam. Só mexe no que nunca foi configurado,
        /// para não desfazer ajustes feitos no Inspector.
        /// </summary>
        private static void SetUpBleedingItems(Dictionary<string, ItemDefinition> items)
        {
            ItemDefinition clean = items["bandagem"], dirty = items["bandagem_suja"], kit = items["kit_medico"];
            if (dirty.bandage != BandageKind.Nenhuma)
                return;

            clean.bandage = BandageKind.Limpa;
            clean.description = "Estanca sangramentos.";
            dirty.bandage = BandageKind.Suja;
            dirty.washedItem = clean;
            kit.closesWound = true;
            kit.description = "Cura bastante e estanca sangramentos.";
            foreach (ItemDefinition d in new[] { clean, dirty, kit })
                EditorUtility.SetDirty(d);
        }

        private const string DirtyBandageDescription = "Estanca, mas pode infeccionar. Limpe com álcool ou produto de limpeza.";

        /// <summary>
        /// Receitas feitas na mão (Sistema 14), na ordem da tela. As que já existem mantêm os ajustes do Inspector;
        /// as que o Leo criar por fora continuam no livro.
        /// </summary>
        private static RecipeBook PrepareRecipes(Dictionary<string, ItemDefinition> items)
        {
            List<RecipeDefinition> recipes = new List<RecipeDefinition>();
            RecipeDefinition Recipe(string id, string output, int count, float seconds, string tool, params (string item, int count)[] cost)
            {
                string path = RecipesFolder + "/" + id + ".asset";
                RecipeDefinition r = AssetDatabase.LoadAssetAtPath<RecipeDefinition>(path);
                if (r == null)
                {
                    r = GetOrCreateAsset<RecipeDefinition>(path);
                    r.id = id;
                    r.output = items[output];
                    r.outputCount = count;
                    r.seconds = seconds;
                    if (tool != null)
                        r.tools.Add(items[tool]);
                    foreach ((string item, int n) in cost)
                        r.ingredients.Add(new RecipeDefinition.Ingredient { item = items[item], count = n });
                    EditorUtility.SetDirty(r);
                }
                recipes.Add(r);
                return r;
            }
            void Tear(string clothing, string title, int cloth)
            {
                RecipeDefinition r = Recipe("rasgar_" + clothing, "tecido", cloth, 2f, null, (clothing, 1));
                if (!string.IsNullOrEmpty(r.displayName))
                    return;
                r.displayName = title;
                r.iconItem = items[clothing];
                EditorUtility.SetDirty(r);
            }

            RecipeDefinition wash = Recipe("limpar_bandagens", "bandagem", 1, 3f, null);
            if (wash.washes == null)
            {
                wash.displayName = "Limpar bandagens";
                wash.washes = items["bandagem_suja"];
                EditorUtility.SetDirty(wash);
            }
            Recipe("bandagem_suja", "bandagem_suja", 1, 3f, null, ("tecido", 2));
            Recipe("faca", "faca", 1, 8f, "pedra", ("sucata_metal", 1), ("tecido", 1));
            Recipe("taco", "taco", 1, 8f, "faca", ("madeira", 2));
            Recipe("gorro", "gorro", 1, 6f, "faca", ("tecido", 3));
            Recipe("mochila_pequena", "mochila_pequena", 1, 10f, "faca", ("tecido", 6));
            Recipe("kit_arma", "kit_arma", 1, 8f, "faca", ("sucata_metal", 1), ("tecido", 2));
            Recipe("machado_pedra", "machado_pedra", 1, 6f, null, ("madeira", 1), ("pedra", 2), ("tecido", 1));
            Recipe("picareta_pedra", "picareta_pedra", 1, 6f, null, ("madeira", 1), ("pedra", 2), ("tecido", 1));
            Recipe("lanca", "lanca", 1, 6f, "faca", ("madeira", 2));

            // Bancadas (Sistema 18). "plan" = só depois de aprender com a planta.
            RecipeDefinition At(BenchKind bench, RecipeDefinition r, bool plan = false)
            {
                if (r.bench == bench && r.needsBlueprint == plan)
                    return r;
                r.bench = bench;
                r.needsBlueprint = plan;
                EditorUtility.SetDirty(r);
                return r;
            }
            Recipe("martelo", "martelo", 1, 5f, null, ("madeira", 1), ("pedra", 1), ("tecido", 1));
            Recipe("fogueira", "fogueira", 1, 6f, null, ("madeira", 3), ("pedra", 5));
            // Fogueira (Sistema 20).
            At(BenchKind.Cozinha, Recipe("batata_assada", "batata_assada", 1, 4f, null, ("batata", 1)));
            At(BenchKind.Cozinha, Recipe("feijao_quente", "feijao_quente", 1, 4f, null, ("lata_feijao", 1)));
            At(BenchKind.Cozinha, Recipe("sopa", "sopa", 1, 8f, "panela", ("batata", 2), ("garrafa_agua", 1)));
            RecipeDefinition boil = At(BenchKind.Cozinha, Recipe("ferver_agua", "garrafa_agua", 1, 6f, "panela", ("agua_suja", 1)));
            if (string.IsNullOrEmpty(boil.displayName))
            {
                boil.displayName = "Ferver água suja";
                EditorUtility.SetDirty(boil);
            }
            At(BenchKind.Cozinha, Recipe("carvao_ativado", "carvao_ativado", 1, 10f, null, ("madeira", 2)));
            At(BenchKind.Metalurgia, Recipe("panela", "panela", 1, 8f, null, ("sucata_metal", 2)));
            Recipe("luvas_la", "luvas_la", 1, 6f, "faca", ("tecido", 2));
            Recipe("bancada_carpintaria", "bancada_carpintaria", 1, 12f, "martelo", ("madeira", 10), ("pedra", 2));
            At(BenchKind.Carpintaria, Recipe("bau", "bau", 1, 10f, null, ("madeira", 8), ("sucata_metal", 1)));
            At(BenchKind.Carpintaria, Recipe("cama", "cama", 1, 10f, null, ("madeira", 6), ("tecido", 5)));
            At(BenchKind.Carpintaria, Recipe("armario_base", "armario_base", 1, 12f, null, ("madeira", 10), ("sucata_metal", 2)));
            At(BenchKind.Carpintaria, Recipe("bancada_metal", "bancada_metal", 1, 15f, null, ("madeira", 6), ("pedra", 6), ("sucata_metal", 6)));
            At(BenchKind.Metalurgia, Recipe("bancada_armas", "bancada_armas", 1, 15f, null, ("madeira", 6), ("sucata_metal", 8)));
            At(BenchKind.Carpintaria, Recipe("taco_pregos", "taco_pregos", 1, 8f, null, ("taco", 1), ("sucata_metal", 1)));
            At(BenchKind.Carpintaria, Recipe("mochila_media", "mochila_media", 1, 15f, "faca", ("tecido", 10), ("madeira", 2)), plan: true);
            At(BenchKind.Metalurgia, Recipe("machado", "machado", 1, 12f, null, ("sucata_metal", 2), ("madeira", 1), ("tecido", 1)));
            At(BenchKind.Metalurgia, Recipe("picareta", "picareta", 1, 12f, null, ("sucata_metal", 3), ("madeira", 1)));
            RecipeDefinition repair = At(BenchKind.Armas, Recipe("consertar_arma", "kit_arma", 1, 6f, null, ("sucata_metal", 1), ("tecido", 1)));
            if (!repair.repairsHeld)
            {
                repair.repairsHeld = true;
                repair.displayName = "Consertar arma da mão";
                EditorUtility.SetDirty(repair);
            }
            At(BenchKind.Armas, Recipe("municao_556", "municao_556", 15, 8f, null, ("sucata_metal", 1), ("carvao_ativado", 1)), plan: true);
            At(BenchKind.Armas, Recipe("rifle", "rifle", 1, 30f, null, ("sucata_metal", 8), ("madeira", 2)), plan: true);
            At(BenchKind.Nenhuma, Recipe("kit_medico", "kit_medico", 1, 8f, null, ("bandagem", 3), ("alcool", 1), ("antibiotico", 1)), plan: true);
            Tear("gorro", "Rasgar gorro", 1);
            Tear("jaqueta", "Rasgar jaqueta", 4);
            Tear("casaco_inverno", "Rasgar casaco de inverno", 5);
            Tear("calca_jeans", "Rasgar calça jeans", 3);
            Tear("calca_termica", "Rasgar calça térmica", 3);

            RecipeBook book = GetOrCreateAsset<RecipeBook>(DataFolder + "/RecipeBook.asset");
            foreach (RecipeDefinition r in book.Recipes)
            {
                if (r != null && !recipes.Contains(r))
                    recipes.Add(r);
            }
            book.SetRecipes(recipes);
            EditorUtility.SetDirty(book);
            return book;
        }

        private const string RifleDescription = "Automático ou semi. O tiro atrai zumbis de longe.";
        private const string AmmoDescription = "Munição do rifle.";

        /// <summary>Sistema 13: liga o tiro também no rifle que já existia. Só mexe se nunca foi configurado (pente 0).</summary>
        private static void SetUpRifle(ItemDefinition rifle, ItemDefinition ammo)
        {
            if (rifle.firearm.magazineSize > 0)
                return;
            rifle.firearm.magazineSize = 30; // o resto são os valores padrão do FirearmStats
            rifle.description = RifleDescription;
            ammo.description = AmmoDescription;
            EditorUtility.SetDirty(rifle);
            EditorUtility.SetDirty(ammo);
        }

        /// <summary>Liga a durabilidade também nas armas que já existiam. Só mexe se nunca foi configurada.</summary>
        private static void SetUpDurability(ItemDefinition weapon, int uses)
        {
            if (weapon.durability > 0)
                return;
            weapon.durability = uses;
            EditorUtility.SetDirty(weapon);
        }

        /// <summary>Sistema 17: o machado passa a cortar árvore, e a sucata fica leve o bastante para carregar e construir.</summary>
        private static void SetUpGathering(Dictionary<string, ItemDefinition> items)
        {
            ItemDefinition axe = items["machado"], scrap = items["sucata_metal"];
            if (axe.harvestWood == 0)
            {
                axe.harvestWood = 2;
                EditorUtility.SetDirty(axe);
            }
            if (Mathf.Approximately(scrap.weight, 6f))
            {
                scrap.weight = 2f;
                scrap.maxStack = 10;
                scrap.description = "Para fabricar e construir. Vem de carcaças de carro.";
                EditorUtility.SetDirty(scrap);
            }
        }

        private static LootTable GetOrCreateLoot(string name, LootTable.Entry[] entries)
        {
            string path = LootFolder + "/" + name + ".asset";
            LootTable table = AssetDatabase.LoadAssetAtPath<LootTable>(path);
            if (table != null)
                return table;

            table = GetOrCreateAsset<LootTable>(path);
            table.entries = new List<LootTable.Entry>(entries);
            EditorUtility.SetDirty(table);
            return table;
        }

        private static void AddMissing(LootTable table, params LootTable.Entry[] entries)
        {
            bool changed = false;
            foreach (LootTable.Entry e in entries)
            {
                if (e.item == null || table.entries.Exists(x => x.item == e.item))
                    continue;
                table.entries.Add(e);
                changed = true;
            }
            if (changed)
                EditorUtility.SetDirty(table);
        }

        private static ZombieDefinition GetOrCreateZombie(string name, Action<ZombieDefinition> init)
        {
            string path = ZombiesFolder + "/" + name + ".asset";
            ZombieDefinition def = AssetDatabase.LoadAssetAtPath<ZombieDefinition>(path);
            if (def != null)
                return def;

            def = GetOrCreateAsset<ZombieDefinition>(path);
            init(def);
            EditorUtility.SetDirty(def);
            return def;
        }

        private static InventorySettings.DebugKitEntry Kit(ItemDefinition item, int count) =>
            new InventorySettings.DebugKitEntry { item = item, count = count };

        private static LootTable.Entry Entry(ItemDefinition item, float chance, int min, int max) =>
            new LootTable.Entry { item = item, chance = chance, minCount = min, maxCount = max };

        // ------------------------------------------------------------------ Prefabs

        private static WorldItem CreateWorldItemPrefab(ItemDatabase database, ItemModelCatalog models, Material mat)
        {
            GameObject root = new GameObject("ItemNoChao");
            try
            {
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.isTrigger = true; // não atrapalha andar; o raio do "E" enxerga triggers
                box.size = new Vector3(0.7f, 0.6f, 0.7f);
                box.center = new Vector3(0f, 0.3f, 0f);

                root.AddComponent<NetworkObject>();
                WorldItem item = root.AddComponent<WorldItem>();

                GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Cube);
                visual.name = "Visual";
                Object.DestroyImmediate(visual.GetComponent<Collider>());
                visual.transform.SetParent(root.transform, false);
                visual.transform.localScale = new Vector3(0.4f, 0.2f, 0.4f);
                visual.transform.localPosition = new Vector3(0f, 0.1f, 0f);
                visual.GetComponent<Renderer>().sharedMaterial = mat;

                SetSerialized(item, "database", database);
                SetSerialized(item, "models", models);
                SetSerialized(item, "visual", visual.transform);

                EnsureFolder(PrefabsFolder);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/ItemNoChao.prefab");
                return saved.GetComponent<WorldItem>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        /// <summary>Armário/caixa: colisor sólido + modelo 3D com portas (frente = +Z). Sem o modelo, usa um bloco com uma faixa na frente.</summary>
        private static LootContainer CreateContainerPrefab(string name, Vector3 size, Material bodyMat, Material frontMat)
        {
            GameObject root = new GameObject(name);
            try
            {
                BoxCollider box = root.AddComponent<BoxCollider>();
                box.size = size;
                box.center = new Vector3(0f, size.y * 0.5f, 0f);

                root.AddComponent<NetworkObject>();
                root.AddComponent<LootContainer>();

                if (ItemModelAssets.TryAddFurniture(name, root))
                {
                    EnsureFolder(PrefabsFolder);
                    GameObject savedModel = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/" + name + ".prefab");
                    return savedModel.GetComponent<LootContainer>();
                }
                Debug.LogWarning($"[Zombie Survival] Modelo de '{name}' não encontrado; usando o bloco simples.");

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
                body.name = "Visual";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(root.transform, false);
                body.transform.localScale = size;
                body.transform.localPosition = new Vector3(0f, size.y * 0.5f, 0f);
                body.GetComponent<Renderer>().sharedMaterial = bodyMat;

                GameObject front = GameObject.CreatePrimitive(PrimitiveType.Cube);
                front.name = "Frente";
                Object.DestroyImmediate(front.GetComponent<Collider>());
                front.transform.SetParent(root.transform, false);
                front.transform.localScale = new Vector3(size.x * 0.85f, size.y * 0.85f, 0.04f);
                front.transform.localPosition = new Vector3(0f, size.y * 0.5f, size.z * 0.5f + 0.01f);
                front.GetComponent<Renderer>().sharedMaterial = frontMat;

                EnsureFolder(PrefabsFolder);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/" + name + ".prefab");
                return saved.GetComponent<LootContainer>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static ZombieController CreateZombiePrefab(string name, ZombieDefinition def, Material bodyMat, Material eyeMat,
            bool useModel, ZombieModelAssets.Parts model)
        {
            float s = def.scale;
            GameObject root = new GameObject(name);
            try
            {
                CapsuleCollider col = root.AddComponent<CapsuleCollider>();
                col.radius = 0.35f * s;
                col.height = 1.8f * s;
                col.center = new Vector3(0f, 0.9f * s, 0f);

                NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f * s;
                agent.height = 1.8f * s;
                agent.acceleration = 20f;
                agent.autoBraking = true;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;

                root.AddComponent<NetworkObject>();
                root.AddComponent<NetworkTransform>();
                ZombieController zc = root.AddComponent<ZombieController>();

                GameObject visual = new GameObject("Visual");
                visual.transform.SetParent(root.transform, false);

                if (useModel)
                {
                    ZombieAnimator za = ZombieModelAssets.AddModel(model, root, visual.transform, s, out Renderer skin);
                    SetSerialized(zc, "definition", def);
                    SetSerialized(zc, "bodyRenderer", skin);
                    SetSerialized(zc, "visualRoot", visual.transform);
                    SetSerialized(zc, "modelAnimator", za);
                    SerializedObject so = new SerializedObject(zc);
                    so.FindProperty("colorTint").floatValue = 0.3f; // só um tom da cor do tipo por cima da textura
                    so.ApplyModifiedPropertiesWithoutUndo();

                    EnsureFolder(PrefabsFolder);
                    GameObject savedModel = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/" + name + ".prefab");
                    return savedModel.GetComponent<ZombieController>();
                }

                GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                body.name = "Corpo";
                Object.DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(visual.transform, false);
                body.transform.localPosition = new Vector3(0f, 0.9f * s, 0f);
                body.transform.localScale = new Vector3(0.7f * s, 0.9f * s, 0.7f * s);
                body.GetComponent<Renderer>().sharedMaterial = bodyMat;

                // Braços esticados para frente (pose clássica de zumbi) e olhos vermelhos: mostram para onde ele olha.
                for (int side = -1; side <= 1; side += 2)
                {
                    GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    arm.name = side < 0 ? "Braco_E" : "Braco_D";
                    Object.DestroyImmediate(arm.GetComponent<Collider>());
                    arm.transform.SetParent(visual.transform, false);
                    arm.transform.localPosition = new Vector3(0.28f * side * s, 1.3f * s, 0.35f * s);
                    arm.transform.localScale = new Vector3(0.14f * s, 0.14f * s, 0.7f * s);
                    arm.GetComponent<Renderer>().sharedMaterial = bodyMat;

                    GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    eye.name = "Olho";
                    Object.DestroyImmediate(eye.GetComponent<Collider>());
                    eye.transform.SetParent(visual.transform, false);
                    eye.transform.localPosition = new Vector3(0.12f * side * s, 1.6f * s, 0.32f * s);
                    eye.transform.localScale = new Vector3(0.1f * s, 0.06f * s, 0.05f * s);
                    eye.GetComponent<Renderer>().sharedMaterial = eyeMat;
                }

                SetSerialized(zc, "definition", def);
                SetSerialized(zc, "bodyRenderer", body.GetComponent<Renderer>());
                SetSerialized(zc, "visualRoot", visual.transform);

                EnsureFolder(PrefabsFolder);
                GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabsFolder + "/" + name + ".prefab");
                return saved.GetComponent<ZombieController>();
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
