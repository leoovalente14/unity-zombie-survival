using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Diseases;
using ZombieSurvival.Persistence;
using ZombieSurvival.Temperature;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Tira uma foto da HUD com vários status ativos (Logs/status.png), para conferir o visual.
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

            vitals.ServerLoadState(new VitalsState { Health = 45f, Hunger = 40f, Thirst = 8f, RegenDelay = 60f });
            vitals.GetComponent<PlayerDisease>().ServerLoadState(new DiseaseState { Infection = 42f, Poison = 20f, InfectionHold = 200f });
            vitals.GetComponent<PlayerTemperature>().ServerLoadState(new TemperatureState { Body = 35.5f, Wetness = 0.8f, Felt = 8f });

            // Sem janela de jogo não dá para fotografar um Canvas "Overlay": desenha pela câmera numa imagem.
            RenderTexture rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = rt;
            Canvas canvas = Object.FindAnyObjectByType<StatusHud>().GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            for (int i = 0; i < 90; i++)
                yield return null;

            RenderTexture.active = rt;
            Texture2D shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/status.png", shot.EncodeToPNG());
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
    }
}
