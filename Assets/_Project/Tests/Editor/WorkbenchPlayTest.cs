using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Crafting;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Joga na cena Teste_Bancadas: usa a bancada, aprende uma planta, fabrica munição e conserta a arma.
    /// Tira fotos (Logs/bancadas-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class WorkbenchPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Bancadas_Temp.unity";
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator AprenderFabricarEConsertar()
        {
            LogAssert.ignoreFailingMessages = true;
            DeleteTempSaves(); // sobra de uma rodada que falhou faria o jogador nascer em outro lugar
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Bancadas.unity", TempScene); // cópia: não toca no save de verdade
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
            yield return Until(() => PlayerVitals.Local != null && PlayerInventory.Local != null && PlayerCrafting.Local != null
                                     && Object.FindObjectsByType<Workbench>(FindObjectsSortMode.None).Length == 3, 60f);
            PlayerInventory inv = PlayerInventory.Local;
            PlayerCrafting crafting = PlayerCrafting.Local;
            InventoryView screen = Object.FindAnyObjectByType<InventoryView>();
            CraftingView view = Object.FindAnyObjectByType<CraftingView>(FindObjectsInactive.Include);

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            yield return Wait(1f);
            yield return Photo("tres");

            inv.ServerModel.Clear();
            Give(inv, "mochila_militar", 1);
            Give(inv, "sucata_metal", 4);
            Give(inv, "tecido", 2);
            Give(inv, "carvao_ativado", 1);
            Give(inv, "planta_municao", 1);
            Assert.AreEqual(1, inv.ServerAddAndHold(inv.Database.Get("rifle"), wear: 0.8f));
            CraftResult? failed = null;
            int done = 0;
            crafting.Failed += r => failed = r;
            crafting.Crafted += (_, _) => done++;
            RecipeDefinition ammo = crafting.Book.Get("municao_556");
            RecipeDefinition repair = crafting.Book.Get("consertar_arma");

            // Longe da bancada o servidor recusa.
            crafting.RequestCraft(repair, 1);
            yield return Until(() => failed != null, 10f);
            Assert.AreEqual(CraftResult.FaltaBancada, failed);

            // Perto de cada uma: foto de frente.
            foreach (Workbench b in Object.FindObjectsByType<Workbench>(FindObjectsSortMode.None))
            {
                yield return GoTo(inv, b);
                yield return Photo("perto-" + b.Kind);
            }
            Workbench bench = Object.FindObjectsByType<Workbench>(FindObjectsSortMode.None).First(b => b.Kind == BenchKind.Armas);
            yield return GoTo(inv, bench);
            // Sem janela (batchmode) o Unity não prende o mouse, então CurrentPrompt fica vazio: pergunta direto à mira.
            Assert.AreSame(bench.gameObject, inv.GetComponent<PlayerInteractor>().AimTarget(cam, out string prompt)?.gameObject);
            Assert.AreEqual("Usar bancada de armas", prompt);

            // E abre o Fabricar nas receitas da bancada.
            bench.ServerInteract(inv.gameObject);
            yield return Until(() => view.IsOpen, 10f);
            Assert.AreEqual(BenchKind.Armas, view.Selected.bench);
            view.Select(ammo);
            yield return Photo("sem-planta");
            failed = null;
            crafting.RequestCraft(ammo, 1);
            yield return Until(() => failed != null, 10f);
            Assert.AreEqual(CraftResult.FaltaPlanta, failed);

            // Ler a planta ensina e gasta; ler outra igual não gasta.
            inv.RequestUse(inv.ServerModel.FindStored(inv.Database.Get("planta_municao")).Uid);
            yield return Until(() => crafting.Context.Knows(ammo), 10f);
            Assert.AreEqual(0, inv.ServerModel.CountOf(inv.Database.Get("planta_municao")));
            Give(inv, "planta_municao", 1);
            inv.RequestUse(inv.ServerModel.FindStored(inv.Database.Get("planta_municao")).Uid);
            yield return Wait(0.5f);
            Assert.AreEqual(1, inv.ServerModel.CountOf(inv.Database.Get("planta_municao")));

            crafting.RequestCraft(ammo, 1);
            yield return Until(() => done == 1, 20f);
            Assert.AreEqual(15, inv.ServerModel.CountOf(inv.Database.Get("municao_556")));
            yield return Photo("aprendida");

            view.Select(repair);
            yield return Photo("conserto");
            crafting.RequestCraft(repair, 1);
            yield return Until(() => done == 2, 20f);
            Assert.AreEqual(0f, inv.ServerModel.HeldItem.Wear);
            yield return Photo("consertada");
            screen.OpenCrafting();
            yield return Photo("todas");
            screen.Open();
            yield return Photo("inventario");
            screen.Close();
            cam.targetTexture = null;
        }

        private static IEnumerator GoTo(PlayerInventory inv, Workbench bench)
        {
            inv.GetComponent<PlayerMotor>().ServerTeleport(bench.transform.position + bench.transform.forward * 1.6f + Vector3.up * 0.05f, 0f);
            yield return Wait(0.5f);
            Vector3 angles = Quaternion.LookRotation(bench.transform.position + Vector3.up * 0.8f - (inv.transform.position + Vector3.up * 1.6f)).eulerAngles;
            inv.GetComponent<PlayerInputReader>().SetLook(angles.y, Mathf.DeltaAngle(0f, angles.x));
            yield return Wait(0.5f);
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
            File.WriteAllBytes($"Logs/bancadas-{name}.png", shot.EncodeToPNG());
        }
    }
}
