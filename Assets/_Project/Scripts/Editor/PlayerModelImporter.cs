using System;
using UnityEditor;
using UnityEngine;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Configura sozinho a importação dos FBX do jogador (Art/Models/Jogador), vindos do Mixamo.
    /// - Masculino.fbx / Feminino.fbx: os corpos riggados ("With Skin").
    /// - Animacoes/Jogador@Nome.fbx: animações baixadas no corpo feminino ("Without Skin").
    /// - Animacoes_Masculino/Masculino@Nome.fbx: as mesmas, baixadas no corpo masculino.
    ///
    /// Rig Generic (igual ao zumbi): a animação toca exatamente como no Mixamo, no esqueleto em que foi baixada.
    /// O Humanoid tentava adaptar uma animação a outro esqueleto e entortava pés e mãos.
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
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.motionNodeName = ""; // sem root motion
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
            for (int i = 0; i < clips.Length; i++)
            {
                ModelImporterClipAnimation c = clips[i];
                c.name = i == 0 ? clipName : clipName + "_" + i;
                c.loopTime = loop;
                c.loopPose = false; // no Generic mexeria nos ossos; o Mixamo já fecha o ciclo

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

        /// <summary>
        /// Deixa a animação no lugar: tira o deslocamento do quadril que soma ao longo do clipe.
        /// Na morte o corpo pode cair para trás.
        /// </summary>
        private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
        {
            if (!IsPlayerAsset)
                return;
            string clipName = ClipName(assetPath);
            if (clipName == null)
                return;

            // O "Punching" baixado no corpo feminino vira a cabeça para a esquerda: deixa a cabeça reta (pose de base).
            if (clipName == "Soco" && System.IO.Path.GetFileName(assetPath).StartsWith("Jogador@"))
            {
                foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
                {
                    if (b.type == typeof(Transform) && (b.path.EndsWith("Head") || b.path.EndsWith("Neck"))
                        && !b.propertyName.StartsWith("m_LocalPosition."))
                        AnimationUtility.SetEditorCurve(clip, b, null);
                }
            }

            if (clipName == "Morrer")
                return;

            foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.type != typeof(Transform) || !b.path.EndsWith("Hips") || !b.propertyName.StartsWith("m_LocalPosition."))
                    continue;
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve != null && curve.length >= 2)
                    AnimationUtility.SetEditorCurve(clip, b, ZombieModelImporter.RemoveDrift(curve));
            }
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
