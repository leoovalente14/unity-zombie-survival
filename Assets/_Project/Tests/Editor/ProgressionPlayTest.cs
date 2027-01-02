using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Progression;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Joga na cena Teste_Niveis (matar, subir de nível, gastar pontos, morrer) e tira fotos
    /// (Logs/niveis-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class ProgressionPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Niveis_Temp.unity";
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator GanharGastarEMorrer()
        {
            LogAssert.ignoreFailingMessages = true;
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Niveis.unity", TempScene); // cópia: não toca no save de verdade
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
            yield return Until(() => PlayerProgression.Local != null && PlayerVitals.Local != null && Object.FindAnyObjectByType<InventoryView>() != null
                                     && Object.FindAnyObjectByType<ZombieController>() != null, 60f);
            PlayerProgression p = PlayerProgression.Local;
            PlayerVitals vitals = PlayerVitals.Local;
            PlayerInventory inv = PlayerInventory.Local;
            InventoryView screen = Object.FindAnyObjectByType<InventoryView>();
            yield return null;

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;

            // Tempo vivo dá XP sozinho.
            yield return Until(() => p.Xp > 0f, 10f);
            Assert.AreEqual(1, p.Level);

            // Matar dá o XP da ficha do zumbi, só para quem deu o golpe.
            float gained = 0f;
            int levelUp = 0;
            PlayerProgression.XpGained += a => gained += a;
            PlayerProgression.LeveledUp += l => levelUp = l;
            ZombieController zombie = Object.FindAnyObjectByType<ZombieController>();
            zombie.ServerTakeDamage(99999f, p.transform.position, p);
            yield return Until(() => gained > 0f, 10f);
            Assert.AreEqual(zombie.Definition.xpReward, gained);

            // Chega ao nível 6 e usa 4 dos 5 pontos.
            p.ServerReward(ProgressionLogic.TotalXpFor(6, p.Settings) - p.Xp + 60f);
            yield return Until(() => levelUp == 6, 10f);
            yield return Photo("aviso");
            screen.OpenProgression();
            float carry = inv.MaxWeight;
            p.RequestSpend(Perk.Vitalidade);
            p.RequestSpend(Perk.Vitalidade);
            p.RequestSpend(Perk.Folego);
            p.RequestSpend(Perk.Forca);
            yield return Until(() => p.PointsFree == 1, 10f);
            Assert.AreEqual(vitals.Settings.maxHealth + 2f * p.Settings.healthPerRank, vitals.MaxHealth);
            Assert.AreEqual(vitals.MaxHealth, vitals.ServerState.MaxHealthBonus + vitals.Settings.maxHealth);
            Assert.AreEqual(carry + p.Settings.carryPerRank, inv.MaxWeight);
            yield return Until(() => p.GetComponent<ZombieSurvival.Player.PlayerMotor>().State.Stamina.MaxBonus > 0f, 10f);
            yield return Photo("tela");
            screen.Open();
            yield return Photo("inventario");
            screen.Close();

            // Morrer: nível 6 e um pouco cai para 3, e os 4 pontos gastos voltam como os 2 que cabem.
            vitals.ApplyDamage(99999f);
            yield return Until(() => vitals.IsDead && p.Level < 6, 10f);
            Assert.AreEqual(6, p.LevelBeforeDeath);
            Assert.AreEqual(3, p.Level);
            Assert.AreEqual(2, p.PointsFree);
            Assert.AreEqual(vitals.Settings.maxHealth, vitals.MaxHealth);
            yield return Photo("morte");
            float xp = p.Xp;
            p.ServerReward(50f);
            Assert.AreEqual(xp, p.Xp, "morto não ganha XP");
            p.GetComponent<PlayerLife>().ServerRespawn();
            yield return Until(() => !vitals.IsDead, 10f);
            Assert.AreEqual(vitals.Settings.maxHealth, vitals.ServerState.Health, 1f);
            Assert.AreEqual(3, p.Level);
            cam.targetTexture = null;
        }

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
            File.WriteAllBytes($"Logs/niveis-{name}.png", shot.EncodeToPNG());
        }
    }
}
