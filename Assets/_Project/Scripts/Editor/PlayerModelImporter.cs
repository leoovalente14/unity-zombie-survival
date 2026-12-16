using System;
using UnityEditor;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Configura sozinho a importação dos FBX do jogador (Art/Models/Jogador), vindos do Mixamo.
    /// - Masculino.fbx / Feminino.fbx: os corpos riggados ("With Skin").
    /// - Animacoes/Jogador@Nome.fbx: uma animação "Nome" cada ("Without Skin").
    ///
    /// Rig Humanoid: os dois corpos têm proporções diferentes; o Humanoid adapta a mesma animação aos dois.
    /// Tudo "no lugar": quem anda é o CharacterController; a animação só mexe o corpo.
    /// </summary>
    internal sealed class PlayerModelImporter : AssetPostprocessor
    {
        internal const string Folder = "Assets/_Project/Art/Models/Jogador";

        /// <summary>Animações que repetem.</summary>
        private static readonly string[] LoopClips =
        {
            "Parado", "Andar", "Andar_Tras", "Andar_Esquerda", "Andar_Direita", "Correr",
            "Agachado", "Agachado_Frente", "Agachado_Tras", "Agachado_Esquerda", "Agachado_Direita", "Caindo",
        };

        /// <summary>
        /// Recortes (quadro inicial e final, a 30 fps) para tirar o "enrolando" do começo/fim:
        /// - Morrer: o Dying do Mixamo leva ~6 s (fica 0,7 s parado antes de cair e 1,5 s deitado depois).
        /// - Pular: só a parte no ar (o jogo pula na hora; a preparação de 0,5 s ficaria atrasada).
        /// - Golpe_Arma: corta a volta lenta à posição inicial.
        /// </summary>
        private static readonly (string clip, int first, int last)[] Trims =
        {
            ("Morrer", 15, 130),
            ("Pular", 13, 38),
            ("Golpe_Arma", 0, 60),
        };

        private bool IsPlayerAsset => assetPath.Replace('\\', '/').StartsWith(Folder + "/");

        private void OnPreprocessModel()
        {
            if (!IsPlayerAsset)
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            bool isClip = ClipName(assetPath) != null;
            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.importAnimation = isClip;
            importer.resampleCurves = true;
            importer.animationCompression = ModelImporterAnimationCompression.Optimal;
            // Materiais: o PlayerModelAssets cria um com a textura da Meshy.
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsPlayerAsset)
                return;

            string clipName = ClipName(assetPath);
            if (clipName == null)
                return;

            ModelImporter importer = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0)
                return;

            bool loop = Array.IndexOf(LoopClips, clipName) >= 0;
            bool death = clipName == "Morrer";
            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation c = clips[i];
                c.name = i == 0 ? clipName : clipName + "_" + i;
                c.loopTime = loop;
                c.loopPose = loop;

                // "Bake into pose": giro e altura ficam no corpo (não viram movimento do objeto).
                c.lockRootRotation = true;
                c.keepOriginalOrientation = true;
                c.lockRootHeightY = true;
                c.keepOriginalPositionY = true;
                // Andar/correr: o deslocamento para frente vira "root motion", que é descartado (fica no lugar).
                // Morrer: o corpo pode cair para trás.
                c.lockRootPositionXZ = death;
                c.keepOriginalPositionXZ = true;

                foreach ((string clip, int first, int last) in Trims)
                {
                    if (clip != clipName || i != 0)
                        continue;
                    float end = Mathf.Min(last, c.lastFrame);
                    if (first < end)
                    {
                        c.firstFrame = first;
                        c.lastFrame = end;
                    }
                }
                clips[i] = c;
            }
            importer.clipAnimations = clips;
        }

        /// <summary>"Jogador@Andar.fbx" -> "Andar"; "Masculino.fbx" -> null.</summary>
        internal static string ClipName(string path)
        {
            string file = System.IO.Path.GetFileNameWithoutExtension(path);
            int at = file.IndexOf('@');
            return at >= 0 ? file.Substring(at + 1) : null;
        }
    }
}
