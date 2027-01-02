using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Crafting;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.UI;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Fabrica de verdade na cena Teste_Crafting (fila, cancelar, limpar bandagem) e tira fotos da tela
    /// (Logs/crafting-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class CraftingPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Crafting_Temp.unity";
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator FabricarCancelarELimpar()
        {
            LogAssert.ignoreFailingMessages = true;
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Crafting.unity", TempScene); // cópia: não toca no save de verdade
            EditorSceneManager.OpenScene(TempScene);
            yield return new EnterPlayMode();
            yield return Play(); // separado: entrar no Play recarrega o código e perde as variáveis deste método
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(TempScene);
            if (!Directory.Exists(SaveSystem.Folder))
                return;
            foreach (string file in Directory.GetFiles(SaveSystem.Folder, Path.GetFileNameWithoutExtension(TempScene) + "*"))
                File.Delete(file);
        }

        private IEnumerator Play()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return Until(() => PlayerCrafting.Local != null && PlayerInventory.Local != null && Object.FindAnyObjectByType<InventoryView>() != null, 60f);
            PlayerCrafting crafting = PlayerCrafting.Local;
            PlayerInventory inv = PlayerInventory.Local;
            InventoryView screen = Object.FindAnyObjectByType<InventoryView>();
            CraftingView view = screen.Crafting;
            yield return null;

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;

            inv.ServerModel.Clear();
            ItemDefinition cloth = Give(inv, "mochila_media", 1) ? Get(inv, "tecido") : null;
            Give(inv, "tecido", 9);
            Give(inv, "bandagem_suja", 3);
            Give(inv, "alcool", 1);
            Give(inv, "faca", 1);

            int done = 0;
            CraftResult? failed = null;
            bool fell = false;
            crafting.Crafted += (_, dropped) => { done++; fell = dropped; };
            crafting.Failed += r => failed = r;

            // Fila de 2 bandagens sujas: gasta 4 tecidos.
            screen.OpenCrafting();
            RecipeDefinition bandage = crafting.Book.Get("bandagem_suja");
            view.Select(bandage);
            crafting.RequestCraft(bandage, 2);
            yield return Until(() => crafting.Current == bandage && crafting.Progress > 0.5f, 10f);
            Assert.AreEqual(9, inv.ServerModel.CountOf(cloth), "só gasta no fim");
            yield return Photo("fabricando");
            yield return Until(() => done == 2 && crafting.Current == null, 20f);
            Assert.AreEqual(5, inv.ServerModel.CountOf(cloth));
            Assert.AreEqual(5, inv.ServerModel.CountOf(Get(inv, "bandagem_suja")));

            // Fechar a tela cancela sem gastar.
            RecipeDefinition hat = crafting.Book.Get("gorro");
            crafting.RequestCraft(hat, 1);
            yield return Until(() => crafting.Current == hat, 10f);
            screen.Close();
            yield return Until(() => crafting.Current == null, 10f);
            Assert.AreEqual(5, inv.ServerModel.CountOf(cloth));
            Assert.AreEqual(2, done);

            // Limpar: 1 álcool lava a pilha inteira.
            screen.OpenCrafting();
            RecipeDefinition wash = crafting.Book.Get("limpar_bandagens");
            view.Select(wash);
            yield return Photo("limpar");
            crafting.RequestCraft(wash, 1);
            yield return Until(() => done == 3, 20f);
            Assert.AreEqual(5, inv.ServerModel.CountOf(Get(inv, "bandagem")));
            Assert.AreEqual(0, inv.ServerModel.CountOf(Get(inv, "alcool")));

            // Sem material: o servidor recusa e diz o motivo.
            Assert.IsNull(failed);
            crafting.RequestCraft(wash, 1);
            yield return Until(() => failed != null, 10f);
            Assert.AreEqual(CraftResult.FaltaMaterial, failed);
            view.Select(crafting.Book.Get("faca"));
            yield return Photo("falta");

            // Inventário cheio: fabrica do mesmo jeito e o resultado aparece no chão.
            inv.ServerModel.Clear();
            Give(inv, "tecido", 10);
            while (Give(inv, "municao_556", 30)) { } // leve: enche a grade antes do peso
            int before = Object.FindObjectsByType<WorldItem>(FindObjectsSortMode.None).Length;
            view.Select(bandage);
            crafting.RequestCraft(bandage, 1);
            yield return Until(() => done == 4, 20f);
            Assert.IsTrue(fell);
            Assert.AreEqual(8, inv.ServerModel.CountOf(cloth));
            Assert.AreEqual(0, inv.ServerModel.CountOf(Get(inv, "bandagem_suja")));
            Assert.AreEqual(before + 1, Object.FindObjectsByType<WorldItem>(FindObjectsSortMode.None).Length);
            yield return Photo("chao");

            // Filtro e "só o que dá para fazer".
            view.SetFilter(RecipeGroup.Saude, true);
            yield return Photo("filtro");

            // O ícone da mochila volta para o inventário sem fechar; o do martelo abre o fabricar de novo.
            screen.Open();
            Assert.IsFalse(view.IsOpen);
            Assert.IsTrue(screen.IsOpen);
            yield return Photo("inventario");
            screen.OpenCrafting();
            Assert.IsTrue(view.IsOpen && ZombieSurvival.Player.PlayerCameraRig.Instance.MenuOpen);
            screen.Close();
            Assert.IsFalse(view.IsOpen || ZombieSurvival.Player.PlayerCameraRig.Instance.MenuOpen);
            cam.targetTexture = null;
        }

        private static ItemDefinition Get(PlayerInventory inv, string id) => inv.Database.Get(id);
        private static bool Give(PlayerInventory inv, string id, int count) => inv.ServerAdd(Get(inv, id), count) == count;

        private static IEnumerator Until(System.Func<bool> done, float seconds)
        {
            float limit = Time.realtimeSinceStartup + seconds;
            while (!done() && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.IsTrue(done(), "demorou demais");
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
            File.WriteAllBytes($"Logs/crafting-{name}.png", shot.EncodeToPNG());
        }
    }
}
