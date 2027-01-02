using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Crafting;
using ZombieSurvival.Noise;
using ZombieSurvival.Temperature;
using ZombieSurvival.Combat;
using ZombieSurvival.Loot;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Joga na cena Teste_Cozinha: cozinha na fogueira, come quente no frio e veste luvas e tênis.
    /// Tira fotos (Logs/cozinha-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class CookingPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Cozinha_Temp.unity";
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator CozinharComerEVestir()
        {
            LogAssert.ignoreFailingMessages = true;
            DeleteTempSaves(); // sobra de uma rodada que falhou faria o jogador nascer em outro lugar
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Cozinha.unity", TempScene); // cópia: não toca no save de verdade
            EditorSceneManager.OpenScene(TempScene);
            yield return new EnterPlayMode();
            yield return Play(); // separado: entrar no Play recarrega o código e perde as variáveis deste método
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [TearDown]
        public void TearDown()
        {
            if (!EditorApplication.isPlaying)
                AssetDatabase.DeleteAsset(TempScene);
            DeleteTempSaves();
        }

        private static void DeleteTempSaves()
        {
            if (!Directory.Exists(SaveSystem.Folder))
                return;
            foreach (string file in Directory.GetFiles(SaveSystem.Folder, Path.GetFileNameWithoutExtension(TempScene) + "*"))
                File.Delete(file);
        }

        private IEnumerator Play()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return Until(() => PlayerVitals.Local != null && PlayerInventory.Local != null && PlayerCrafting.Local != null && PlayerTemperature.Local != null, 60f);
            PlayerInventory inv = PlayerInventory.Local;
            PlayerCrafting crafting = PlayerCrafting.Local;
            PlayerTemperature temperature = PlayerTemperature.Local;
            InventoryView screen = Object.FindAnyObjectByType<InventoryView>();

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            yield return Wait(1f);

            inv.ServerModel.Clear();
            Give(inv, "mochila_media", 1);
            foreach ((string id, int n) in new[] { ("panela", 1), ("batata", 3), ("lata_feijao", 1), ("garrafa_agua", 1), ("agua_suja", 1), ("botas", 1), ("luvas_la", 1), ("tenis", 1), ("luvas_trabalho", 1) }) // as duas primeiras roupas já entram vestidas
                Give(inv, id, n);
            yield return Wait(0.3f);

            // Longe da fogueira não cozinha; perto, E abre as receitas dela.
            RecipeDefinition soup = crafting.Book.Get("sopa"), boil = crafting.Book.Get("ferver_agua");
            Assert.AreEqual(CraftResult.FaltaBancada, CraftingLogic.Check(inv.Model, soup, inv.Database, crafting.Context));
            Workbench fire = Object.FindObjectsByType<Workbench>(FindObjectsSortMode.None).First(b => b.Kind == BenchKind.Cozinha);
            Vector3 feet = fire.transform.position + new Vector3(0f, 0.05f, -1.8f);
            inv.GetComponent<PlayerMotor>().ServerTeleport(feet, 0f);
            yield return Wait(0.5f);
            inv.GetComponent<PlayerInputReader>().SetLook(0f, 38f);
            yield return Wait(0.5f);
            Assert.AreSame(fire.gameObject, inv.GetComponent<PlayerInteractor>().AimTarget(cam, out string prompt)?.gameObject);
            Assert.AreEqual("Usar fogueira", prompt);
            yield return Photo("fogueira");
            fire.ServerInteract(inv.gameObject);
            yield return Wait(0.8f);
            yield return Photo("receitas");
            crafting.RequestCraft(soup, 1);
            yield return Until(() => inv.ServerModel.CountStored(inv.Database.Get("sopa")) == 1, 20f);
            crafting.RequestCraft(boil, 1);
            yield return Until(() => inv.ServerModel.CountStored(inv.Database.Get("garrafa_agua")) == 1, 20f);
            Assert.AreEqual(1, inv.ServerModel.CountStored(inv.Database.Get("panela")), "panela não se gasta");

            // Comer quente: mata fome e sede e vale como roupa.
            PlayerVitals vitals = PlayerVitals.Local;
            float warmth = temperature.Insulation;
            inv.RequestUse(inv.ServerModel.FindStored(inv.Database.Get("sopa")).Uid);
            yield return Until(() => temperature.ServerMealActive, 5f);
            yield return Wait(0.5f);
            Assert.AreEqual(warmth + temperature.Settings.mealWarmth, temperature.Insulation, 0.1f);

            // Luvas e tênis nos espaços novos, no lugar das que já estavam.
            foreach (string id in new[] { "tenis", "luvas_trabalho" })
            {
                inv.RequestUse(inv.ServerModel.FindStored(inv.Database.Get(id)).Uid);
                yield return Wait(0.4f);
            }
            Assert.AreEqual("tenis", inv.ServerModel.GetClothing(ClothingSlot.Pes).Definition.id);
            Assert.AreEqual("luvas_trabalho", inv.ServerModel.GetClothing(ClothingSlot.Maos).Definition.id);
            Assert.AreEqual(0.7f, inv.ServerModel.StepNoise, 0.001f);
            screen.Close();
            yield return Wait(0.2f);
            screen.Open();
            yield return Wait(0.8f);
            yield return Photo("roupas");

            // Largadas, as luvas ficam deitadas no chão.
            screen.Close();
            inv.GetComponent<PlayerInputReader>().SetLook(180f, 30f); // de costas para o fogo
            yield return Wait(0.5f);
            inv.RequestDrop(inv.ServerModel.FindStored(inv.Database.Get("luvas_la")).Uid);
            yield return Wait(1.5f);
            WorldItem gloves = Object.FindObjectsByType<WorldItem>(FindObjectsSortMode.None).First(w => w.ServerStacks.Any(s => s.ItemId == "luvas_la"));
            Vector3 angles = Quaternion.LookRotation(gloves.transform.position - cam.transform.position).eulerAngles;
            inv.GetComponent<PlayerInputReader>().SetLook(angles.y, Mathf.DeltaAngle(0f, angles.x));
            yield return Wait(0.3f);
            yield return Photo("no-chao");
            cam.targetTexture = null;
        }

        private static void Give(PlayerInventory inv, string id, int count) => Assert.AreEqual(count, inv.ServerAdd(inv.Database.Get(id), count), id);

        private static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.IsTrue(done(), "demorou demais");
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
                yield return null;
        }

        private IEnumerator Photo(string name)
        {
            for (int i = 0; i < 10; i++)
                yield return null;
            RenderTexture.active = _rt;
            Texture2D shot = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes($"Logs/cozinha-{name}.png", shot.EncodeToPNG());
        }
    }
}
