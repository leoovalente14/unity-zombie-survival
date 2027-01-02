using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Firearms;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Joga na cena Teste_Durabilidade: gasta o rifle atirando, trava, destrava, quebra, conserta, larga e pega de novo.
    /// Tira fotos (Logs/durabilidade-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class DurabilityPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Durabilidade_Temp.unity";

        private PlayerFirearm.Controls _controls;
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator GastarTravarQuebrarEConsertar()
        {
            LogAssert.ignoreFailingMessages = true;
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Durabilidade.unity", TempScene); // cópia: não toca no save de verdade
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
            if (!Directory.Exists(SaveSystem.Folder))
                return;
            foreach (string file in Directory.GetFiles(SaveSystem.Folder, Path.GetFileNameWithoutExtension(TempScene) + "*"))
                File.Delete(file);
        }

        private IEnumerator Play()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return Until(() => PlayerVitals.Local != null && PlayerInventory.Local != null && Object.FindAnyObjectByType<InventoryView>() != null, 60f);
            PlayerInventory inv = PlayerInventory.Local;
            PlayerFirearm gun = inv.GetComponent<PlayerFirearm>();
            InventoryView screen = Object.FindAnyObjectByType<InventoryView>();

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;

            gun.ControlsOverride = () =>
            {
                PlayerFirearm.Controls c = _controls;
                _controls.FirePressed = _controls.Reload = _controls.SwitchMode = false;
                return c;
            };
            int blocked = 0;
            gun.Blocked += () => blocked++;

            inv.ServerModel.Clear();
            Give(inv, "mochila_militar", 1, 0f);
            Give(inv, "municao_556", 90, 0f);
            Give(inv, "taco", 1, 0.55f);
            Give(inv, "machado", 1, 1f);
            Give(inv, "kit_arma", 1, 0f);
            Give(inv, "kit_arma", 1, 0f);
            Assert.AreEqual(1, inv.ServerAddAndHold(inv.Database.Get("rifle"), 0.3f));
            inv.RequestSetHotbar(0, inv.ServerModel.HeldUid);
            inv.RequestSetHotbar(1, Find(inv, "taco").Uid);
            inv.RequestSetHotbar(2, Find(inv, "machado").Uid);
            yield return Wait(1f);

            // Atirar gasta, igual no servidor e na tela.
            _controls.Reload = true;
            yield return Until(() => inv.Model.HeldItem.Loaded == 30, 10f);
            ItemInstance rifle = inv.ServerModel.HeldItem;
            _controls.FirePressed = true;
            yield return Wait(0.5f);
            Assert.AreEqual(29, rifle.Loaded);
            Assert.AreEqual(0.3f + 1f / rifle.Definition.durability, rifle.Wear, 0.0001f);
            Assert.AreEqual(rifle.Wear, inv.Model.HeldItem.Wear, 0.0001f);
            yield return Photo("mao");

            // Travada não atira; R destrava sem trocar o pente.
            rifle.Jammed = true;
            inv.ServerResync();
            yield return Wait(0.3f);
            yield return Photo("travou");
            _controls.FirePressed = true;
            yield return Wait(0.3f);
            Assert.AreEqual(1, blocked);
            Assert.AreEqual(29, rifle.Loaded);
            _controls.Reload = true;
            yield return Until(() => !rifle.Jammed && !inv.Model.HeldItem.Jammed, 5f);
            yield return Wait(0.3f);
            Assert.AreEqual(29, rifle.Loaded);
            _controls.FirePressed = true;
            yield return Wait(0.3f);
            Assert.AreEqual(28, rifle.Loaded, "destravada, atira");

            // Quebrada não atira.
            rifle.Jammed = false;
            inv.ServerWearHeld(9999f);
            yield return Wait(0.3f);
            _controls.FirePressed = true;
            yield return Wait(0.3f);
            Assert.AreEqual(2, blocked);
            Assert.AreEqual(28, rifle.Loaded);
            yield return Photo("quebrou");

            screen.Open();
            yield return Photo("inventario");

            // Kit de arma: conserta metade a da mão.
            inv.RequestUse(Find(inv, "kit_arma").Uid);
            yield return Until(() => rifle.Wear < 1f, 5f);
            Assert.AreEqual(0.5f, rifle.Wear, 0.0001f);
            Assert.AreEqual(1, inv.ServerModel.CountOf(inv.Database.Get("kit_arma")));
            yield return Until(() => inv.Model.HeldItem.Wear < 1f, 5f); // a tela recebe depois do servidor
            yield return Wait(0.3f);
            yield return Photo("consertado");

            // Largar e pegar de novo não renova.
            inv.RequestDrop(rifle.Uid);
            yield return Until(() => inv.ServerModel.HeldItem == null, 5f);
            WorldItem dropped = null;
            foreach (WorldItem w in Object.FindObjectsByType<WorldItem>(FindObjectsSortMode.None))
            {
                if (w.ServerStacks.Count > 0 && w.ServerStacks[0].ItemId == "rifle")
                    dropped = w;
            }
            Assert.AreEqual(0.5f, dropped.ServerStacks[0].Wear, 0.0001f);
            yield return Wait(1f);
            yield return Photo("chao");
            dropped.ServerInteract(inv.gameObject);
            Assert.AreEqual(0.5f, Find(inv, "rifle").Wear, 0.0001f);
            screen.Close();
            cam.targetTexture = null;
        }

        private static void Give(PlayerInventory inv, string id, int count, float wear) =>
            Assert.AreEqual(count, inv.ServerAdd(inv.Database.Get(id), count, wear), id);

        private static ItemInstance Find(PlayerInventory inv, string id) => inv.ServerModel.AllItems().Find(i => i.Definition.id == id);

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
            File.WriteAllBytes($"Logs/durabilidade-{name}.png", shot.EncodeToPNG());
        }
    }
}
