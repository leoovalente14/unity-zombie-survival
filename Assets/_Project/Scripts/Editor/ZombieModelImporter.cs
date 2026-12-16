using UnityEditor;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Configura sozinho a importação dos FBX do zumbi (Art/Models/Zumbi), vindos do Mixamo.
    /// Nome dos arquivos: Zumbi.fbx = modelo; Zumbi@Nome.fbx = animação "Nome".
    ///
    /// Rig Generic (não Humanoid): todos os arquivos vêm do mesmo esqueleto do Mixamo, então a animação toca
    /// exatamente como no Mixamo. No Humanoid a Unity "reinterpreta" o movimento e os pés ficavam tortos.
    /// As animações ficam "no lugar": o NavMeshAgent é quem anda; a animação só mexe o corpo.
    /// </summary>
    internal sealed class ZombieModelImporter : AssetPostprocessor
    {
        internal const string Folder = "Assets/_Project/Art/Models/Zumbi";

        // Animações que repetem sem parar.
        private static readonly string[] LoopClips = { "Parado", "Andar", "Correr" };

        // Animações em que o corpo PODE sair do lugar (a queda da morte).
        private static readonly string[] KeepTravelClips = { "Morrer" };

        private bool IsZombieAsset => assetPath.Replace('\\', '/').StartsWith(Folder + "/");

        private void OnPreprocessModel()
        {
            if (!IsZombieAsset)
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.motionNodeName = ""; // sem root motion
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = ClipName(assetPath) != null;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            // Estes FBX vêm do Mixamo em centímetros; o tamanho final é ajustado pelo ZombieModelAssets.
            importer.globalScale = 100f;
            importer.useFileScale = true;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsZombieAsset)
                return;

            string clipName = ClipName(assetPath);
            if (clipName == null)
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
                return;

            bool loop = System.Array.IndexOf(LoopClips, clipName) >= 0;
            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation c = clips[i];
                c.name = i == 0 ? clipName : clipName + "_" + i;
                c.loopTime = loop;
                c.loopPose = false; // no Generic, loopPose mexeria nos ossos; o Mixamo já fecha o ciclo
                clips[i] = c;
            }
            importer.clipAnimations = clips;
        }

        /// <summary>
        /// Deixa a animação "no lugar": tira o deslocamento do quadril (Hips) que vai somando ao longo do clipe
        /// (ex.: a corrida do Mixamo sem "In Place" anda ~2 m por ciclo). Mantém o balanço do corpo.
        /// </summary>
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!IsZombieAsset)
                return;

            string clipName = ClipName(assetPath);
            if (clipName == null || System.Array.IndexOf(KeepTravelClips, clipName) >= 0)
                return;

            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.type != typeof(Transform) || !b.path.EndsWith("Hips") || !b.propertyName.StartsWith("m_LocalPosition."))
                    continue;

                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2)
                    continue;

                AnimationUtility.SetEditorCurve(clip, b, RemoveDrift(curve));
            }
        }

        /// <summary>Tira a tendência linear (início → fim) da curva, para o fim voltar ao valor do começo.</summary>
        internal static AnimationCurve RemoveDrift(AnimationCurve curve)
        {
            Keyframe[] keys = curve.keys;
            float t0 = keys[0].time, t1 = keys[keys.Length - 1].time;
            float duration = t1 - t0;
            if (duration <= 0f)
                return curve;

            float drift = keys[keys.Length - 1].value - keys[0].value;
            float slope = drift / duration;
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].value -= slope * (keys[i].time - t0);
                keys[i].inTangent -= slope;
                keys[i].outTangent -= slope;
            }
            return new AnimationCurve(keys) { preWrapMode = curve.preWrapMode, postWrapMode = curve.postWrapMode };
        }

        /// <summary>"Zumbi@Andar.fbx" -> "Andar"; "Zumbi.fbx" -> null.</summary>
        internal static string ClipName(string path)
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(path);
            int at = file.IndexOf('@');
            return at >= 0 ? file.Substring(at + 1) : null;
        }
    }
}
