using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.TestTools;
using ZombieSurvival.Combat;
using ZombieSurvival.Firearms;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Joga de verdade na cena Teste_Tiro: recarrega, atira num zumbi e confere dano, pente, barulho e limites.
    /// Também tira fotos (Logs/tiro-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class FirearmPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Tiro_Temp.unity";

        private PlayerFirearm.Controls _controls;
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator AtirarRecarregarEMatar()
        {
            LogAssert.ignoreFailingMessages = true;
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Tiro.unity", TempScene); // cópia: não toca no save de verdade
            EditorSceneManager.OpenScene(TempScene);
            yield return new EnterPlayMode();
            yield return Play(); // separado: entrar no Play recarrega o código e perde as variáveis deste método
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private IEnumerator Play()
        {
            LogAssert.ignoreFailingMessages = true;
            float limit = Time.realtimeSinceStartup + 60f;
            while (PlayerVitals.Local == null && Time.realtimeSinceStartup < limit)
                yield return null;
            PlayerVitals vitals = PlayerVitals.Local;
            Assert.IsNotNull(vitals, "o jogador não nasceu");

            _rt = new RenderTexture(1280, 720, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = Object.FindAnyObjectByType<StatusHud>().GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;

            PlayerInventory inv = vitals.GetComponent<PlayerInventory>();
            PlayerInputReader input = vitals.GetComponent<PlayerInputReader>();
            PlayerFirearm gun = vitals.GetComponent<PlayerFirearm>();
            gun.ControlsOverride = () =>
            {
                PlayerFirearm.Controls c = _controls;
                _controls.FirePressed = _controls.Reload = _controls.SwitchMode = false;
                return c;
            };
            int headHits = 0, bodyHits = 0, dry = 0;
            float loudest = 0f;
            gun.HitConfirmed += head => { if (head) headHits++; else bodyHits++; };
            gun.DryFired += _ => dry++;
            void Hear(Vector3 _, float r) => loudest = Mathf.Max(loudest, r);
            NoiseSystem.NoiseMade += Hear;

            inv.ServerModel.Clear();
            inv.ServerAdd(inv.Database.Get("mochila_militar"), 1);
            inv.ServerAdd(inv.Database.Get("municao_556"), 90);
            inv.ServerAdd(inv.Database.Get("rifle"), 1);
            inv.RequestUse(inv.ServerModel.AllItems().Find(i => i.Definition.id == "rifle").Uid);
            yield return Wait(1f);
            Assert.AreEqual(0, Loaded(gun), "arma nova vem descarregada");

            _controls.FirePressed = true;
            yield return Wait(0.3f);
            Assert.AreEqual(1, dry, "pente vazio avisa");

            _controls.Reload = true;
            yield return Wait(1f);
            Photo("tiro-recarga");
            Assert.AreEqual(0, Loaded(gun), "recarga leva tempo");
            yield return Wait(2f);
            Assert.AreEqual(30, Loaded(gun));
            Assert.AreEqual(60, inv.Model.CountOf(inv.Database.Get("municao_556")));

            // Alvo de 10 m: mirando, o primeiro tiro é exato.
            input.SetLook(90f, 0f);
            yield return Wait(0.5f);
            Photo("tiro-cintura");
            _controls.AimHeld = true;
            yield return Wait(0.6f);
            Photo("tiro-mirando");
            _controls.FirePressed = true;
            yield return Wait(0.5f);
            Assert.AreEqual(29, Loaded(gun));
            Assert.AreEqual(29, inv.ServerModel.HeldItem.Loaded, "servidor e dono iguais");
            Assert.AreEqual(60f, loudest, 0.01f, "barulho do tiro");

            _controls.AimHeld = false;
            yield return Wait(0.5f);
            Assert.AreEqual(0f, gun.ScopeBlend, "soltou a mira, a luneta some");
            // 1 s de automático.
            _controls.FirePressed = _controls.FireHeld = true;
            yield return Wait(1f);
            _controls.FireHeld = false;
            yield return null;
            int fired = 29 - Loaded(gun);
            Assert.That(fired, Is.InRange(11, 14), "700 tiros por minuto");
            Assert.AreEqual(Loaded(gun), inv.ServerModel.HeldItem.Loaded);
            Photo("tiro-marcas");
            yield return Wait(1f);
            Assert.Less(input.Recoil.magnitude, 0.1f, "o recuo volta");

            // O clarão dura poucos quadros: acende na hora da foto.
            FirearmStats stats = inv.Model.HeldItem.Definition.firearm;
            Assert.IsTrue(vitals.GetComponent<PlayerCombat>().TryGetViewPoint(stats.muzzle, out Vector3 muzzle));
            ShotEffects.Instance.PlayShot(muzzle, input.AimRotation * Vector3.forward);
            Photo("tiro-clarao");

            // Semi: segurar só dá um tiro.
            _controls.SwitchMode = true;
            yield return null;
            int before = Loaded(gun);
            _controls.FirePressed = _controls.FireHeld = true;
            yield return Wait(0.6f);
            _controls.FireHeld = false;
            Assert.AreEqual(before - 1, Loaded(gun));

            // Zumbi parado a 8 m: um tiro no corpo e um na cabeça.
            _controls.AimHeld = true;
            ZombieController zombie = PlaceZombie(vitals.transform.position + Vector3.back * 8f);
            yield return Wait(0.5f);
            Vector3 eye = vitals.transform.position + Vector3.up * vitals.GetComponent<PlayerMotor>().EyeHeight;
            yield return LookAt(input, eye, Vector3.Lerp(zombie.transform.position, zombie.HeadCenter, 0.5f));
            Photo("tiro-zumbi");
            _controls.FirePressed = true;
            yield return Wait(0.6f);
            Assert.AreEqual(1, bodyHits, $"acerto no corpo (cabeça: {headHits})");
            Assert.AreEqual(zombie.Definition.maxHealth - 34f, zombie.Health, 0.5f);
            yield return LookAt(input, eye, zombie.HeadCenter);
            Photo("tiro-cabeca");
            _controls.FirePressed = true;
            yield return Wait(0.5f);
            Assert.AreEqual(1, headHits, "acerto na cabeça");
            Assert.IsFalse(zombie.IsAlive, "cabeça mata o comum");

            _controls.AimHeld = false;
            // 3ª pessoa: a bala vai para onde a mira do meio da tela aponta.
            PlayerCameraRig.Instance.ToggleView();
            input.SetLook(90f, 0f);
            yield return Wait(1f);
            Photo("tiro-3pessoa");
            _controls.FirePressed = true;
            yield return Wait(0.4f);
            Photo("tiro-3pessoa-marca");
            PlayerCameraRig.Instance.ToggleView();

            // Largar a arma: as balas do pente caem junto, nada some.
            int loaded = Loaded(gun);
            Assert.Greater(loaded, 0);
            inv.RequestDrop(inv.Model.HeldUid);
            yield return Wait(0.5f);
            Assert.IsFalse(gun.TryGetFirearm(out _, out _));
            WorldItem dropped = Object.FindAnyObjectByType<WorldItem>();
            Assert.AreEqual(2, dropped.ServerStacks.Count);
            Assert.AreEqual(loaded, dropped.ServerStacks[1].Count);

            NoiseSystem.NoiseMade -= Hear;
            cam.targetTexture = null;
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

        private static int Loaded(PlayerFirearm gun) => gun.TryGetFirearm(out int loaded, out _) ? loaded : -1;

        /// <summary>Traz um zumbi comum para a frente do jogador e desliga os outros (e a IA dele) para o teste ser sempre igual.</summary>
        private static ZombieController PlaceZombie(Vector3 position)
        {
            ZombieController chosen = null;
            foreach (ZombieController z in Object.FindObjectsByType<ZombieController>(FindObjectsSortMode.None))
            {
                if (chosen == null && z.IsAlive && z.Definition.maxHealth == 100f)
                    chosen = z;
                else
                    z.gameObject.SetActive(false);
            }
            Assert.IsNotNull(chosen, "nenhum zumbi comum na cena");
            chosen.GetComponent<NavMeshAgent>().enabled = false;
            chosen.transform.SetPositionAndRotation(position, Quaternion.identity);
            return chosen;
        }

        private static IEnumerator LookAt(PlayerInputReader input, Vector3 eye, Vector3 point)
        {
            Vector3 angles = Quaternion.LookRotation(point - eye).eulerAngles;
            input.SetLook(angles.y, Mathf.DeltaAngle(0f, angles.x));
            yield return null; // só um quadro: o zumbi se mexe na animação
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
                yield return null;
        }

        private void Photo(string name)
        {
            Camera.main.Render();
            RenderTexture.active = _rt;
            Texture2D shot = new Texture2D(_rt.width, _rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes($"Logs/{name}.png", shot.EncodeToPNG());
        }
    }
}
