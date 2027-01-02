using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Combat;
using ZombieSurvival.Gathering;
using ZombieSurvival.Items;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Joga na cena Teste_Coleta: derruba uma árvore com o machado, tenta a rocha com a ferramenta errada, desmonta um carro.
    /// Tira fotos (Logs/coleta-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class GatheringPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Coleta_Temp.unity";
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator CortarQuebrarEDesmontar()
        {
            LogAssert.ignoreFailingMessages = true;
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Coleta.unity", TempScene); // cópia: não toca no save de verdade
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
            yield return Until(() => PlayerVitals.Local != null && PlayerInventory.Local != null && PlayerProgression.Local != null
                                     && Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None).Length > 30, 60f);
            PlayerInventory inv = PlayerInventory.Local;
            PlayerCombat combat = inv.GetComponent<PlayerCombat>();

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = Object.FindAnyObjectByType<InventoryView>().GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            string lastNotice = null;
            ResourceNode.Feedback += (m, _) => lastNotice = m;
            float loudest = 0f;
            NoiseSystem.NoiseMade += (_, r) => loudest = Mathf.Max(loudest, r);
            inv.GetComponent<PlayerInputReader>().SetLook(-60f, 0f);
            yield return Wait(1f);
            yield return Photo("floresta");
            inv.GetComponent<PlayerInputReader>().SetLook(60f, 0f);
            yield return Photo("rochas");

            inv.ServerModel.Clear();
            Give(inv, "mochila_militar", 1);
            Assert.AreEqual(1, inv.ServerAddAndHold(inv.Database.Get("machado")));
            yield return Wait(0.5f);

            // Árvore: 2 tábuas por golpe até cair.
            ResourceNode tree = Nearest(ResourceKind.Madeira);
            yield return Face(inv, tree, 1.2f);
            yield return Photo("arvore");
            float xp = PlayerProgression.Local.Xp;
            combat.TrySwing();
            yield return Until(() => tree.Left == tree.Units - 2, 5f);
            yield return Until(() => lastNotice != null, 5f); // o aviso chega pela rede, um pouco depois
            Assert.AreEqual("+2 Tábua de madeira", lastNotice);
            Assert.AreEqual(2, inv.ServerModel.CountOf(inv.Database.Get("madeira")));
            Assert.AreEqual(1f / 200f, inv.ServerModel.HeldItem.Wear, 0.0001f, "cortar gasta o machado");
            Assert.Greater(loudest, 15f, "cortar faz barulho");
            yield return Photo("golpe");
            while (tree.Left > 0)
            {
                int before = tree.Left;
                yield return Until(() =>
                {
                    combat.TrySwing(); // continua clicando: dentro do intervalo entre golpes o clique não vale
                    return tree.Left < before;
                }, 5f);
            }
            yield return Wait(0.9f);
            yield return Photo("caindo");
            yield return Wait(2f);
            yield return Photo("toco");
            Assert.AreEqual(tree.Units, inv.ServerModel.CountOf(inv.Database.Get("madeira")));
            Assert.Greater(PlayerProgression.Local.Xp, xp + 3f);
            Assert.IsFalse(tree.GetComponentsInChildren<Collider>(true).Any(c => c.enabled), "toco não bloqueia");
            tree.ServerRestore();
            yield return Wait(0.3f);
            Assert.AreEqual(tree.Units, tree.Left);
            Assert.IsTrue(tree.transform.Find("Cheio").gameObject.activeInHierarchy);
            Assert.IsFalse(tree.transform.Find("Vazio").gameObject.activeInHierarchy);

            // Rocha com machado: nada sai e o machado não gasta.
            ResourceNode rock = Nearest(ResourceKind.Pedra);
            yield return Face(inv, rock, 1.7f);
            float wear = inv.ServerModel.HeldItem.Wear;
            combat.TrySwing();
            yield return Until(() => lastNotice == "Precisa de uma picareta", 5f);
            Assert.AreEqual(rock.Units, rock.Left);
            Assert.AreEqual(wear, inv.ServerModel.HeldItem.Wear);
            yield return Photo("ferramenta-errada");

            // Picareta: pedra na rocha, metal no carro.
            inv.ServerModel.Clear();
            Give(inv, "mochila_militar", 1);
            Assert.AreEqual(1, inv.ServerAddAndHold(inv.Database.Get("picareta")));
            yield return Wait(1.3f);
            for (int i = 0; i < 3; i++)
            {
                int before = rock.Left;
                combat.TrySwing();
                yield return Until(() => rock.Left < before, 5f);
                yield return Wait(1.2f);
            }
            Assert.AreEqual(6, inv.ServerModel.CountOf(inv.Database.Get("pedra")));
            yield return Photo("rocha");
            ResourceNode car = Nearest(ResourceKind.Metal);
            yield return Face(inv, car, 2.3f);
            combat.TrySwing();
            yield return Until(() => car.Left == car.Units - 1, 5f);
            Assert.AreEqual(1, inv.ServerModel.CountOf(inv.Database.Get("sucata_metal")));
            yield return Wait(0.6f);
            yield return Photo("carro");
            cam.targetTexture = null;
        }

        private static ResourceNode Nearest(ResourceKind kind) =>
            Object.FindObjectsByType<ResourceNode>(FindObjectsSortMode.None).Where(n => n.Kind == kind && n.Left > 0)
                .OrderBy(n => Vector3.Distance(n.transform.position, PlayerInventory.Local.transform.position)).First();

        /// <summary>Põe o jogador na frente do alvo, olhando para ele.</summary>
        private static IEnumerator Face(PlayerInventory inv, ResourceNode node, float distance)
        {
            Vector3 dir = inv.transform.position - node.transform.position;
            dir.y = 0f;
            dir.Normalize();
            inv.GetComponent<PlayerMotor>().ServerTeleport(node.transform.position + dir * distance + Vector3.up * 0.05f, 0f);
            yield return Wait(0.5f);
            Vector3 eye = inv.transform.position + Vector3.up * 1.6f;
            Vector3 angles = Quaternion.LookRotation(node.transform.position + Vector3.up * 0.9f - eye).eulerAngles;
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
            File.WriteAllBytes($"Logs/coleta-{name}.png", shot.EncodeToPNG());
        }
    }
}
