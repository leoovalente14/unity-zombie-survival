using System.IO;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Ícones dos itens: basta salvar um PNG em Art/Icons/Itens/&lt;id do item&gt;.png (item em pé, fundo transparente).
    /// A importação como sprite é automática; o menu "Ligar ícones aos itens" preenche o campo de cada ficha.
    /// </summary>
    internal sealed class ItemIcons : AssetPostprocessor
    {
        internal const string Folder = "Assets/_Project/Art/Icons/Itens";
        /// <summary>Ícones de status da HUD (brancos; a cor vem do código). Ver StatusRules.IconPath.</summary>
        internal const string StatusFolder = "Assets/_Project/Resources/IconesStatus";
        /// <summary>Ícones das telas do Tab (brancos; a cor vem do código). Ver InventoryView.</summary>
        internal const string ScreenFolder = "Assets/_Project/Resources/IconesTela";

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(Folder + "/") && !path.StartsWith(StatusFolder + "/") && !path.StartsWith(ScreenFolder + "/"))
                return;
            TextureImporter importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true; // aparece menor que o tamanho real; sem isso serrilha
            importer.maxTextureSize = 1024;
        }

        [MenuItem("Zombie Survival/Ligar ícones aos itens")]
        public static void LinkAll()
        {
            int linked = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:ItemDefinition"))
            {
                ItemDefinition def = AssetDatabase.LoadAssetAtPath<ItemDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                string path = $"{Folder}/{def.id}.png";
                if (!File.Exists(path))
                    continue;
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (sprite == null)
                    continue;
                linked++;
                if (def.icon == sprite)
                    continue;
                def.icon = sprite;
                EditorUtility.SetDirty(def);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Ícones] {linked} itens com ícone.");
        }
    }
}
