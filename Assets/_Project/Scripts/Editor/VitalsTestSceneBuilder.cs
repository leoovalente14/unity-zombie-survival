using FishNet.Managing.Object;
using FishNet.Object;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Monta a cena de teste do Sistema 2 (vida, fome, sede, stamina e HUD), com um clique.
    /// Reaproveita o jogador e a rede da cena de movimento e adiciona:
    /// - 4 áreas coloridas no chão (fogo = dano, lago = beber, despensa = comer, enfermaria = curar);
    /// - a HUD com as barras.
    ///
    /// Menu: Zombie Survival > Montar cena de teste de necessidades
    /// </summary>
    public static class VitalsTestSceneBuilder
    {
        private const string ScenePath = ScenesFolder + "/Teste_Necessidades.unity";

        [MenuItem("Zombie Survival/Montar cena de teste de necessidades", priority = 1)]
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
                CreateScene(player.Prefab, player.SpawnablePrefabs);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            Debug.Log("[Zombie Survival] Cena de teste montada em " + ScenePath + ".");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Zombie Survival",
                    "Pronto! A cena 'Teste_Necessidades' foi criada e aberta.\n\nAperte o botão Play (▶) no topo do Unity para testar.",
                    "OK");
            }
        }

        private static void CreateScene(NetworkObject playerPrefab, PrefabObjects spawnablePrefabs)
        {
            EnsureFolder(ScenesFolder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            Camera cam = Camera.main;
            cam.gameObject.AddComponent<PlayerCameraRig>();
            cam.transform.SetPositionAndRotation(new Vector3(0f, 6f, -10f), Quaternion.Euler(25f, 0f, 0f));

            Material ground = GetOrCreateMaterial("M_Chao", new Color(0.42f, 0.47f, 0.40f));
            Material fire = GetOrCreateMaterial("M_Zona_Fogo", new Color(0.90f, 0.30f, 0.10f));
            Material water = GetOrCreateMaterial("M_Zona_Agua", new Color(0.20f, 0.50f, 0.95f));
            Material food = GetOrCreateMaterial("M_Zona_Comida", new Color(0.60f, 0.40f, 0.20f));
            Material heal = GetOrCreateMaterial("M_Zona_Cura", new Color(0.30f, 0.80f, 0.35f));

            GameObject level = new GameObject("Nivel_Teste");
            Block("Chao (100x100)", level, new Vector3(0f, -0.5f, 0f), new Vector3(100f, 1f, 100f), Vector3.zero, ground);

            GameObject zones = new GameObject("Areas de teste");
            zones.transform.SetParent(level.transform, false);
            Zone("Fogo (dano 10 por segundo)", zones, new Vector3(-8f, 0f, 8f), fire, VitalsZone.Effect.Damage);
            Zone("Lago (bebe 10 por segundo)", zones, new Vector3(8f, 0f, 8f), water, VitalsZone.Effect.Drink);
            Zone("Despensa (come 10 por segundo)", zones, new Vector3(-8f, 0f, -8f), food, VitalsZone.Effect.Eat);
            Zone("Enfermaria (cura 10 por segundo)", zones, new Vector3(8f, 0f, -8f), heal, VitalsZone.Effect.Heal);

            GameObject spawn = new GameObject("PontoDeNascimento");
            spawn.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 0f), Quaternion.identity);

            CreateHud();
            AddNetwork(playerPrefab, spawnablePrefabs, spawn.transform);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuild(ScenePath);
        }

        /// <summary>Área quadrada de 4x4 m: piso colorido (só visual) + caixa invisível que detecta o jogador.</summary>
        private static void Zone(string name, GameObject parent, Vector3 position, Material mat, VitalsZone.Effect effect)
        {
            GameObject zone = new GameObject(name);
            zone.transform.SetParent(parent.transform, false);
            zone.transform.position = position;

            BoxCollider box = zone.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(4f, 2f, 4f);
            box.center = new Vector3(0f, 1f, 0f);

            VitalsZone vz = zone.AddComponent<VitalsZone>();
            SerializedObject so = new SerializedObject(vz);
            so.FindProperty("effect").enumValueIndex = (int)effect;
            so.FindProperty("amountPerSecond").floatValue = 10f;
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Piso";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(zone.transform, false);
            floor.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            floor.transform.localScale = new Vector3(4f, 0.04f, 4f);
            floor.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // ------------------------------------------------------------------ HUD

        internal static GameObject CreateHud()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject canvasGo = new GameObject("HUD", typeof(RectTransform));
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            VitalsHud hud = canvasGo.AddComponent<VitalsHud>();

            // Tempo acelerado (topo, centro).
            Text timeLabel = CreateText(canvasGo.transform, "Aviso_TempoAcelerado", font, 22, TextAnchor.UpperCenter);
            timeLabel.color = new Color(1f, 0.9f, 0.4f);
            RectTransform tr = timeLabel.rectTransform;
            tr.anchorMin = new Vector2(0.5f, 1f);
            tr.anchorMax = new Vector2(0.5f, 1f);
            tr.pivot = new Vector2(0.5f, 1f);
            tr.sizeDelta = new Vector2(800f, 40f);
            tr.anchoredPosition = new Vector2(0f, -20f);
            timeLabel.gameObject.SetActive(false);

            // Ajuda dos atalhos de teste (topo, esquerda). Começa escondida; a tecla H mostra.
            Text help = CreateText(canvasGo.transform, "Ajuda_Atalhos", font, 18, TextAnchor.UpperLeft);
            help.text = "TESTE DE NECESSIDADES\n" +
                        "F1  levar 10 de dano\n" +
                        "F2  comer (+25 fome)\n" +
                        "F3  beber (+25 sede)\n" +
                        "F4  tempo de fome/sede x20 (liga/desliga)\n" +
                        "F5  encher tudo / reviver\n" +
                        "Shift  correr (gasta stamina)\n" +
                        "Áreas no chão: vermelha = fogo, azul = lago,\nmarrom = comida, verde = cura";
            RectTransform hr = help.rectTransform;
            hr.anchorMin = new Vector2(0f, 1f);
            hr.anchorMax = new Vector2(0f, 1f);
            hr.pivot = new Vector2(0f, 1f);
            hr.sizeDelta = new Vector2(520f, 220f);
            hr.anchoredPosition = new Vector2(24f, -20f);

            SerializedObject so = new SerializedObject(hud);
            so.FindProperty("timeScaleLabel").objectReferenceValue = timeLabel;
            so.FindProperty("debugHelp").objectReferenceValue = help.gameObject;
            so.ApplyModifiedPropertiesWithoutUndo();
            return canvasGo;
        }

        private static Text CreateText(Transform parent, string name, Font font, int size, TextAnchor anchor)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = Color.white;
            text.raycastTarget = false;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            Shadow shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }
    }
}
