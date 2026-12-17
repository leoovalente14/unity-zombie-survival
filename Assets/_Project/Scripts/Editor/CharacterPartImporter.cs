using UnityEditor;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Importação dos cabelos e barbas (Art/Models/Cabelos e Art/Models/Barbas).
    /// Os FBX já vêm ajustados no Blender: em metros, com a origem no osso da cabeça do corpo masculino
    /// e virados para frente. Sem esqueleto e sem material (a cor é pintada por código).
    /// </summary>
    internal sealed class CharacterPartImporter : AssetPostprocessor
    {
        internal const string HairFolder = "Assets/_Project/Art/Models/Cabelos";
        internal const string BeardFolder = "Assets/_Project/Art/Models/Barbas";

        private void OnPreprocessModel()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.StartsWith(HairFolder + "/") && !path.StartsWith(BeardFolder + "/"))
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.useFileScale = true;
            importer.globalScale = 1f;
        }
    }
}
