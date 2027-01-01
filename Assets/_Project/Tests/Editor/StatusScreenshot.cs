using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Diseases;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Temperature;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Tira fotos da HUD (Logs/hud-normal.png, hud-perigo.png e hud-morte.png), para conferir o visual.
    /// Só roda quando é pedido pelo nome; não faz parte da bateria normal de testes.
    /// </summary>
    public sealed class StatusScreenshot
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Status_Temp.unity";

        [UnityTest, Explicit]
        public IEnumerator FotoDosStatus()
        {
            LogAssert.ignoreFailingMessages = true;
            // Usa uma cópia da cena: o save leva o nome da cena, então o jogo salvo de verdade não é tocado.
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Prototipo.unity", TempScene);
            EditorSceneManager.OpenScene(TempScene);
            yield return new EnterPlayMode();

            float limit = Time.realtimeSinceStartup + 60f;
            while (PlayerVitals.Local == null && Time.realtimeSinceStartup < limit)
                yield return null;
            PlayerVitals vitals = PlayerVitals.Local;
            Assert.IsNotNull(vitals, "o jogador não nasceu");

            // Sem janela de jogo não dá para fotografar um Canvas "Overlay": desenha pela câmera numa imagem.
            RenderTexture rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = rt;
            Canvas canvas = Object.FindAnyObjectByType<StatusHud>().GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            vitals.ServerLoadState(new VitalsState { Health = 86f, Hunger = 72f, Thirst = 64f, RegenDelay = 60f });
            PlayerInventory inv = vitals.GetComponent<PlayerInventory>();
            inv.ServerModel.Clear();
            inv.ServerAdd(inv.Database.Get("mochila_militar"), 1);
            inv.ServerAdd(inv.Database.Get("municao_556"), 90);
            Hold(inv, "rifle");
            inv.ServerAdd(inv.Database.Get("bandagem"), 3);
            SetHotbar(inv, 0, "rifle");
            SetHotbar(inv, 1, "bandagem");
            yield return Photo(rt, "hud-normal");
            Hold(inv, "taco");
            foreach (string id in new[] { "cinto", "garrafa_agua", "machado", "kit_medico" })
                inv.ServerAdd(inv.Database.Get(id), 1);
            SetHotbar(inv, 2, "taco");
            SetHotbar(inv, 3, "garrafa_agua");
            SetHotbar(inv, 4, "machado");
            SetHotbar(inv, 5, "kit_medico");

            vitals.ServerLoadState(new VitalsState { Health = 34f, Hunger = 17f, Thirst = 48f, RegenDelay = 60f });
            vitals.GetComponent<PlayerDisease>().ServerLoadState(new DiseaseState { Infection = 42f });
            vitals.GetComponent<PlayerTemperature>().ServerLoadState(new TemperatureState { Body = 35.5f, Wetness = 0.8f, Felt = 8f });
            vitals.GetComponent<PlayerBleeding>().ServerLoadState(70f);
            yield return Photo(rt, "hud-perigo");

            vitals.ApplyDamage(999f);
            yield return Photo(rt, "hud-morte");

            cam.targetTexture = null;
            yield return new ExitPlayMode();

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            AssetDatabase.DeleteAsset(TempScene);
            string prefix = Path.GetFileNameWithoutExtension(TempScene);
            if (Directory.Exists(SaveSystem.Folder))
            {
                foreach (string file in Directory.GetFiles(SaveSystem.Folder, prefix + "*"))
                    File.Delete(file);
            }
        }

        private static void SetHotbar(PlayerInventory inv, int slot, string id) =>
            inv.RequestSetHotbar(slot, inv.ServerModel.AllItems().Find(i => i.Definition.id == id).Uid);

        private static void Hold(PlayerInventory inv, string id)
        {
            inv.ServerAdd(inv.Database.Get(id), 1);
            inv.RequestUse(inv.ServerModel.AllItems().Find(i => i.Definition.id == id).Uid);
        }

        private static IEnumerator Photo(RenderTexture rt, string name)
        {
            float end = Time.time + 3.5f; // tempo para os valores chegarem pela rede e as setinhas aparecerem
            while (Time.time < end)
                yield return null;

            RenderTexture.active = rt;
            Texture2D shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes($"Logs/{name}.png", shot.EncodeToPNG());
        }
    }
}
