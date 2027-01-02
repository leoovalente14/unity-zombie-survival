using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Building;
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
    /// Joga na cena Teste_Construcao: levanta uma casa com porta e escada, usa baú e cama, melhora e demole.
    /// Tira fotos (Logs/construcao-*.png). Só roda quando é pedido pelo nome.
    /// </summary>
    public sealed class BuildingPlayTest
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Construcao_Temp.unity";
        private RenderTexture _rt;

        [UnityTest, Explicit]
        public IEnumerator ConstruirMelhorarEDemolir()
        {
            LogAssert.ignoreFailingMessages = true;
            DeleteTempSaves(); // sobra de uma rodada que falhou faria o jogador nascer em outro lugar
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Construcao.unity", TempScene); // cópia: não toca no save de verdade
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

        private PlayerInventory _inv;
        private PlayerBuilding _builder;

        private IEnumerator Play()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return Until(() => PlayerVitals.Local != null && PlayerInventory.Local != null && PlayerBuilding.Local != null && BaseWorld.Instance != null, 60f);
            _inv = PlayerInventory.Local;
            _builder = PlayerBuilding.Local;
            InventoryView screen = Object.FindAnyObjectByType<InventoryView>();

            _rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = _rt;
            Canvas canvas = screen.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            yield return Wait(1f);

            _inv.ServerModel.Clear();
            Give(_inv, "mochila_militar", 1);
            Assert.AreEqual(1, _inv.ServerAddAndHold(_inv.Database.Get("martelo")));
            yield return Wait(0.3f);

            // Sem madeira: a sombra fica vermelha e o clique não faz nada.
            yield return StandAt(new Vector3(0f, 0f, -12f), new Vector3(0f, 0f, -7f));
            _builder.SelectTool((int)PieceKind.Fundacao);
            yield return Wait(0.2f);
            Assert.AreEqual("Falta material", _builder.Problem);
            yield return Photo("sem-material");

            // Fundação solta e a segunda encaixada.
            Give(_inv, "madeira", 30);
            yield return Wait(0.3f);
            yield return Photo("sombra");
            yield return Do(() => Building.Building.All.Count == 1);
            Building.Building home = Building.Building.All[0];
            Assert.AreEqual(26, Count("madeira"));
            Vector3 P(float x, float y, float z) => home.transform.TransformPoint(new Vector3(x * 3f, y, z * 3f));

            // O jogador fica em cima da fundação e constrói em volta dele.
            yield return StandAt(P(0f, 0f, 0f), P(1f, 0f, 0f));
            yield return Do(() => home.Model.Has(new PieceKey(1, 0, 0, PieceSlot.Chao)));
            Refill();
            foreach ((PieceKind kind, Vector3 look, PieceKey key) in new[]
            {
                (PieceKind.Parede, P(-0.5f, 1.3f, 0f), new PieceKey(0, 0, 0, PieceSlot.LadoX)),
                (PieceKind.ParedeJanela, P(0f, 1.3f, 0.5f), new PieceKey(0, 0, 1, PieceSlot.LadoZ)),
                (PieceKind.ParedePorta, P(0f, 1.3f, -0.5f), new PieceKey(0, 0, 0, PieceSlot.LadoZ)),
            })
            {
                _builder.SelectTool((int)kind);
                yield return StandAt(P(0f, 0f, 0f), look);
                yield return Do(() => home.Model.Has(key));
            }
            _builder.SelectTool((int)PieceKind.Porta);
            PieceKey door = new PieceKey(0, 0, 0, PieceSlot.PortaZ);
            yield return StandAt(P(0f, 0f, 0f), P(0f, 1.3f, -0.5f));
            yield return Do(() => home.Model.Has(door));
            Refill();
            _builder.SelectTool((int)PieceKind.Parede);
            yield return StandAt(P(1f, 0f, 0f), P(1.5f, 1.3f, 0f));
            yield return Do(() => home.Model.Has(new PieceKey(2, 0, 0, PieceSlot.LadoX)));
            yield return StandAt(P(1f, 0f, 0f), P(1f, 1.3f, 0.5f));
            yield return Do(() => home.Model.Has(new PieceKey(1, 0, 1, PieceSlot.LadoZ)));
            _builder.SelectTool((int)PieceKind.Piso);
            PieceKey roof = new PieceKey(0, 1, 0, PieceSlot.Chao);
            yield return StandAt(P(0.2f, 0f, 0f), P(-0.1f, 2.6f, 0f));
            yield return Do(() => home.Model.Has(roof));
            Assert.IsTrue(Building.Building.IsSheltered(_inv.transform.position), "teto serve de abrigo");

            // Escada na segunda célula e subir andando por ela.
            _builder.SelectTool((int)PieceKind.Escada);
            PieceKey stairs = new PieceKey(1, 0, 0, PieceSlot.Interior);
            yield return StandAt(P(0f, 0f, 0f), P(1f, 1.3f, 0f));
            yield return Photo("escada");
            yield return Do(() => home.Model.Has(stairs));
            yield return Outside(home, "casa");
            yield return Walk(home, P(1f, -0.2f, -1f), Vector3.forward, 2.2f, stopAt: BuildingModel.Height - 0.3f); // para no alto: seguindo, passa da parede e cai
            Assert.GreaterOrEqual(_local.y, BuildingModel.Height - 0.3f, "sobe a escada andando: " + _local);
            yield return Photo("alto-da-escada");

            // Porta: fechada segura o jogador; E abre e fecha.
            yield return Walk(home, P(0f, 0f, 0f), Vector3.back, 1.5f);
            Assert.Greater(_local.z, -1.5f, "porta fechada segura: " + _local);
            yield return StandAt(P(0f, 0f, 0f), P(0f, 1.2f, -0.5f));
            Assert.AreEqual(home.NetworkObject, _inv.GetComponent<PlayerInteractor>().AimTarget(cam, out string prompt));
            Assert.AreEqual("Abrir porta", prompt);
            home.ServerToggleDoor(door, _inv.transform.position);
            yield return Wait(0.6f);
            BoxCollider leaf = Object.FindObjectsByType<PiecePart>(FindObjectsSortMode.None).Single(p => p.Key.Equals(door)).GetComponent<BoxCollider>();
            Assert.Less(home.transform.InverseTransformPoint(leaf.transform.TransformPoint(leaf.center)).z, -1.8f, "abre para longe de quem está dentro");
            yield return Photo("porta-aberta");
            yield return Walk(home, P(0f, 0f, 0f), Vector3.back, 1.5f);
            Assert.Less(_local.z, -2f, "passa pela porta aberta: " + _local);

            // Melhorar a parede para pedra e metal.
            _builder.SelectTool(PlayerBuilding.Improve);
            PieceKey wall = new PieceKey(0, 0, 0, PieceSlot.LadoX);
            yield return StandAt(P(0f, 0f, 0f), P(-0.5f, 1.3f, 0f));
            Assert.AreEqual("Falta material", _builder.Problem);
            Give(_inv, "pedra", 3);
            Give(_inv, "sucata_metal", 2);
            yield return Wait(0.3f);
            yield return Photo("melhorar");
            yield return Do(() => home.Model.Pieces[wall].Tier == PieceTier.Pedra);
            yield return Do(() => home.Model.Pieces[wall].Tier == PieceTier.Metal);
            Assert.AreEqual(0, Count("pedra") + Count("sucata_metal"));
            foreach (PieceKey key in home.Model.Pieces.Keys.Where(k => k.X == 0 && k.Slot != PieceSlot.LadoX).ToList())
            {
                Piece p = home.Model.Pieces[key];
                p.Tier = PieceTier.Pedra;
                home.ServerSet(key, p);
            }
            yield return Outside(home, "niveis");

            // Baú e cama pelo item; o baú guarda coisas e não sai cheio.
            _inv.ServerModel.Clear();
            Give(_inv, "mochila_militar", 1);
            Assert.AreEqual(1, _inv.ServerAddAndHold(_inv.Database.Get("martelo")));
            yield return Place("bau", P(0f, 0f, -0.25f), P(-0.25f, 0f, 0.2f));
            yield return Place("cama", P(0.2f, 0f, -0.4f), P(0.2f, 0f, 0.1f));
            LootContainer chest = Placed("bau").GetComponent<LootContainer>();
            chest.ServerModel.AddAuto(_inv.Database.Get("pedra"), 5, hidden: false);
            Bed bed = Placed("cama").GetComponent<Bed>();
            bed.ServerInteract(_inv.gameObject);
            Assert.AreEqual(bed, Bed.Of(_builder.ServerKey));
            yield return StandAt(P(0.35f, 0f, -0.35f), P(-0.2f, 0.3f, 0.2f));
            home.ServerToggleDoor(door); // fechada, para não tapar a foto
            yield return Wait(0.6f);
            yield return Photo("dentro");
            home.ServerToggleDoor(door, _inv.transform.position);
            _builder.SelectTool(PlayerBuilding.Demolish);
            yield return StandAt(P(0f, 0f, -0.25f), chest.transform.position + Vector3.up * 0.3f);
            _builder.Confirm();
            yield return Wait(0.5f);
            Assert.IsNotNull(Placed("bau"), "cheio não sai");

            // Salvar, apagar tudo e carregar de volta.
            BaseWorld.SaveData data = JsonUtility.FromJson<BaseWorld.SaveData>(JsonUtility.ToJson(BaseWorld.Capture()));
            int pieces = home.Model.Pieces.Count;
            foreach (Placeable p in Placeable.All.Where(p => !string.IsNullOrEmpty(p.ServerOwner)).ToList())
                p.Despawn();
            home.Despawn();
            yield return Wait(0.3f);
            Assert.IsEmpty(Building.Building.All);
            BaseWorld.Instance.Load(data);
            yield return Wait(0.5f);
            home = Building.Building.All.Single();
            Assert.AreEqual(pieces, home.Model.Pieces.Count);
            Assert.AreEqual(PieceTier.Metal, home.Model.Pieces[wall].Tier);
            Assert.IsTrue(home.Model.Pieces[door].Open);
            Assert.AreEqual(5, Placed("bau").GetComponent<LootContainer>().ServerModel.Grid.Entries.Sum(e => e.Item.Count));
            Assert.AreEqual(Placed("cama").GetComponent<Bed>(), Bed.Of(_builder.ServerKey));

            // Demolir a fundação da casa: cai o que ela segurava, e o baú sem chão vira itens no chão.
            _builder.SelectTool(PlayerBuilding.Demolish);
            yield return StandAt(P(1f, 0f, -1.1f), P(0.3f, -0.05f, -0.45f));
            yield return Photo("demolir");
            home.ServerRemove(new PieceKey(0, 0, 0, PieceSlot.Chao));
            Assert.IsFalse(home.Model.Has(wall) || home.Model.Has(door));
            yield return Until(() => Placed("bau") == null, 5f);
            Assert.IsTrue(Object.FindObjectsByType<WorldItem>(FindObjectsSortMode.None).Any(w => w.ServerStacks.Any(s => s.ItemId == "bau")));
            yield return Outside(home, "caiu");
            cam.targetTexture = null;
        }

        private int Count(string id) => _inv.ServerModel.CountStored(_inv.Database.Get(id));

        private void Refill() => _inv.ServerAdd(_inv.Database.Get("madeira"), 25 - Count("madeira"));

        private static Placeable Placed(string id) => Placeable.All.Find(p => p.Item.id == id && !string.IsNullOrEmpty(p.ServerOwner));

        /// <summary>Tenta até o servidor aceitar: a mira leva alguns quadros para achar o lugar.</summary>
        private IEnumerator Do(System.Func<bool> done)
        {
            float limit = Time.realtimeSinceStartup + 6f;
            while (!done() && Time.realtimeSinceStartup < limit)
            {
                if (_builder.Problem.Length == 0)
                    _builder.Confirm();
                yield return Wait(0.25f);
            }
            Assert.IsTrue(done(), "não construiu: " + _builder.Problem);
        }

        private IEnumerator Place(string id, Vector3 from, Vector3 at)
        {
            Give(_inv, id, 1);
            yield return StandAt(from, at);
            _inv.RequestUse(_inv.ServerModel.FindStored(_inv.Database.Get(id)).Uid);
            yield return Until(() => _builder.Placing != null, 5f);
            yield return Wait(0.3f);
            yield return Photo("colocar-" + id);
            yield return Do(() => Placed(id) != null);
        }

        private IEnumerator StandAt(Vector3 feet, Vector3 look)
        {
            _inv.GetComponent<PlayerMotor>().ServerTeleport(feet + Vector3.up * 0.05f, 0f);
            yield return Wait(0.4f);
            Vector3 angles = Quaternion.LookRotation(look - (_inv.transform.position + Vector3.up * 1.6f)).eulerAngles;
            _inv.GetComponent<PlayerInputReader>().SetLook(angles.y, Mathf.DeltaAngle(0f, angles.x));
            yield return Wait(0.4f);
        }

        private Vector3 _local;

        /// <summary>
        /// Anda de verdade (física e rede do jogador), na direção dada em relação à casa. Guarda em _local onde chegou.
        /// Sem janela o mouse não fica preso e as teclas são ignoradas, então o teste segura o "andar" no lugar do teclado.
        /// </summary>
        private IEnumerator Walk(Building.Building home, Vector3 from, Vector3 direction, float seconds, float stopAt = float.MaxValue)
        {
            yield return StandAt(from, from + home.transform.TransformDirection(direction) * 5f + Vector3.up * 1.6f);
            PlayerInputReader input = _inv.GetComponent<PlayerInputReader>();
            System.Reflection.PropertyInfo move = typeof(PlayerInputReader).GetProperty(nameof(PlayerInputReader.Move));
            input.enabled = false; // ligado, ele zeraria o "andar" a cada quadro
            move.SetValue(input, Vector2.up);
            float end = Time.time + seconds;
            do
            {
                yield return null;
                _local = home.transform.InverseTransformPoint(_inv.transform.position);
            } while (Time.time < end && _local.y < stopAt);
            move.SetValue(input, Vector2.zero);
            input.enabled = true;
            yield return Wait(0.2f);
        }

        /// <summary>Foto da casa vista de fora.</summary>
        private IEnumerator Outside(Building.Building home, string name)
        {
            yield return StandAt(home.transform.TransformPoint(new Vector3(-3.5f, -0.2f, -9f)), home.transform.TransformPoint(new Vector3(1.5f, 1.2f, 0f)));
            yield return Photo(name);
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
            File.WriteAllBytes($"Logs/construcao-{name}.png", shot.EncodeToPNG());
        }
    }
}
