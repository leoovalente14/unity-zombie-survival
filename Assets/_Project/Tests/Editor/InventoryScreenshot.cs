using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.UI;

namespace ZombieSurvival.Tests
{
    /// <summary>
    /// Tira uma foto da tela do inventário com o jogo rodando (Logs/inventario.png), para conferir o visual.
    /// Só roda quando é pedido pelo nome; não faz parte da bateria normal de testes.
    /// </summary>
    public sealed class InventoryScreenshot
    {
        private const string TempScene = "Assets/_Project/Scenes/Foto_Inventario_Temp.unity";

        [UnityTest, Explicit]
        public IEnumerator FotoDoInventario()
        {
            LogAssert.ignoreFailingMessages = true;
            // Usa uma cópia da cena: o save leva o nome da cena, então o jogo salvo de verdade não é tocado.
            AssetDatabase.CopyAsset("Assets/_Project/Scenes/Teste_Prototipo.unity", TempScene);
            EditorSceneManager.OpenScene(TempScene);
            yield return new EnterPlayMode();

            float limit = Time.realtimeSinceStartup + 60f;
            while (PlayerInventory.Local == null && Time.realtimeSinceStartup < limit)
                yield return null;
            PlayerInventory inv = PlayerInventory.Local;
            Assert.IsNotNull(inv, "o jogador não nasceu");

            inv.ServerModel.Clear();
            string[] ids = { "mochila_militar", "gorro", "jaqueta", "calca_jeans", "cinto", "rifle", "kit_medico", "taco", "machado", "garrafa_agua", "faca" };
            foreach (string id in ids)
                inv.ServerAdd(inv.Database.Get(id), 1);
            inv.ServerAdd(inv.Database.Get("madeira"), 8);
            inv.ServerAdd(inv.Database.Get("bandagem"), 3);
            inv.ServerAdd(inv.Database.Get("lata_feijao"), 2);
            foreach (GridEntry e in inv.ServerModel.BackpackGrid.Entries)
            {
                if (e.Item.Definition.id == "taco")
                {
                    inv.RequestUse(e.Item.Uid);
                    break;
                }
            }
            string[] hotbar = { "taco", "garrafa_agua", "lata_feijao", "bandagem", "rifle", "kit_medico" };
            for (int i = 0; i < hotbar.Length; i++)
                inv.RequestSetHotbar(i, inv.ServerModel.AllItems().Find(item => item.Definition.id == hotbar[i]).Uid);
            // Os pedidos passam pela rede: espera a tela (Model) receber cada resposta.
            limit = Time.realtimeSinceStartup + 10f;
            while (inv.Model.GetHotbarItem(hotbar.Length - 1) == null && Time.realtimeSinceStartup < limit)
                yield return null;
            Assert.IsNotNull(inv.Model.GetHotbarItem(1), "a hotbar não foi preenchida");
            inv.RequestUse(inv.Model.GetHotbarItem(1).Uid); // bebe a água: o espaço fica apagado
            while (inv.Model.GetHotbarItem(1) != null && Time.realtimeSinceStartup < limit)
                yield return null;

            // Sem janela de jogo não dá para fotografar um Canvas "Overlay": desenha pela câmera numa imagem.
            RenderTexture rt = new RenderTexture(1920, 1080, 24);
            Camera cam = Camera.main;
            cam.targetTexture = rt;
            InventoryView view = Object.FindAnyObjectByType<InventoryView>();
            Canvas canvas = view.GetComponentInParent<Canvas>().rootCanvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + 0.05f;
            view.Open();
            for (int i = 0; i < 90; i++)
                yield return null;

            RenderTexture.active = rt;
            Texture2D shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            shot.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/inventario.png", shot.EncodeToPNG());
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
