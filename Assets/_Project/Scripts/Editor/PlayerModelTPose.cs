using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Endireita a "pose de base" (a pose que o Avatar Humanoid usa como referência) dos corpos do jogador.
    ///
    /// Problema: os corpos da Meshy foram riggados no Mixamo em pose A (braços abaixados, pernas um pouco
    /// abertas), mas as animações vêm de um esqueleto em pose T. O Humanoid converte uma referência na outra
    /// e a diferença vira erro na animação: braço colado de "dinossauro", joelho para dentro, pé apontando para baixo.
    ///
    /// Correção (o mesmo que o botão "Enforce T-Pose" do Unity faz à mão): gira os ossos de braço e perna de cada
    /// corpo para apontarem na mesma direção que no esqueleto de referência das animações, e grava isso
    /// no Avatar do arquivo. Os arquivos .fbx não mudam.
    /// </summary>
    internal static class PlayerModelTPose
    {
        /// <summary>Osso, filho que define a direção. Em ordem de pai para filho.</summary>
        private static readonly (HumanBodyBones bone, HumanBodyBones child)[] Chains =
        {
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
            (HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot),
            (HumanBodyBones.RightFoot, HumanBodyBones.RightToes),
            (HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
            (HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal),
            (HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand),
            (HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal),
        };

        /// <summary>
        /// Graus que a pose de base dos braços fica acima da horizontal. Na animação o braço sai esse tanto
        /// mais afastado do corpo: a animação foi feita num corpo mais fino, e sem isso a mão raspa na cintura.
        /// </summary>
        private const float ArmLift = 7f;

        private static bool IsArm(HumanBodyBones b) =>
            b == HumanBodyBones.LeftUpperArm || b == HumanBodyBones.LeftLowerArm || b == HumanBodyBones.LeftHand ||
            b == HumanBodyBones.RightUpperArm || b == HumanBodyBones.RightLowerArm || b == HumanBodyBones.RightHand;

        /// <summary>Ossos dos dedos: a mão da Meshy é uma "luva" só, e dobrar os dedos dobra a mão inteira (garra).</summary>
        private static bool IsFinger(string humanName) =>
            humanName.Contains("Proximal") || humanName.Contains("Intermediate") || humanName.Contains("Distal");

        /// <summary>Diferença (graus) abaixo da qual o osso já é considerado alinhado.</summary>
        private const float Tolerance = 1f;

        /// <summary>
        /// Alinha a pose de base de <paramref name="path"/> à de <paramref name="referencePath"/>.
        /// <paramref name="liftArms"/>: só nos corpos (não nos arquivos de animação, que devem ficar em pose T exata).
        /// Devolve true se mudou (e reimportou) o arquivo.
        /// </summary>
        internal static bool Match(string path, string referencePath, bool liftArms)
        {
            if (!TryPose(referencePath, out GameObject refInstance, out Dictionary<HumanBodyBones, Transform> refBones, out _, out _))
                return false;
            try
            {
                if (!TryPose(path, out GameObject instance, out Dictionary<HumanBodyBones, Transform> bones, out ModelImporter importer, out HumanDescription hd))
                    return false;
                try
                {
                    bool changed = false;
                    foreach ((HumanBodyBones bone, HumanBodyBones child) in Chains)
                    {
                        if (!bones.TryGetValue(bone, out Transform a) || !bones.TryGetValue(child, out Transform b)
                            || !refBones.TryGetValue(bone, out Transform ra) || !refBones.TryGetValue(child, out Transform rb))
                            continue;

                        // Direções no espaço da raiz do modelo (as duas raízes ficam na origem, sem giro).
                        Vector3 current = instance.transform.InverseTransformDirection(b.position - a.position);
                        Vector3 target = refInstance.transform.InverseTransformDirection(rb.position - ra.position);
                        if (liftArms && IsArm(bone) && target.sqrMagnitude > 1e-8f)
                            target = Vector3.RotateTowards(target.normalized, Vector3.up, ArmLift * Mathf.Deg2Rad, 0f);
                        if (current.sqrMagnitude < 1e-8f || target.sqrMagnitude < 1e-8f || Vector3.Angle(current, target) < Tolerance)
                            continue;

                        Quaternion turn = Quaternion.FromToRotation(
                            instance.transform.TransformDirection(current),
                            instance.transform.TransformDirection(target));
                        a.rotation = turn * a.rotation;
                        changed = true;
                    }

                    // Sem dedos no Avatar: a animação não fecha a "luva" da mão.
                    int fingers = 0;
                    var human = new List<HumanBone>();
                    foreach (HumanBone hb in hd.human)
                    {
                        if (IsFinger(hb.humanName))
                            fingers++;
                        else
                            human.Add(hb);
                    }
                    if (fingers > 0)
                    {
                        hd.human = human.ToArray();
                        changed = true;
                    }

                    if (!changed)
                        return false;

                    SkeletonBone[] skeleton = hd.skeleton;
                    Dictionary<string, Transform> byName = Index(instance);
                    for (int i = 0; i < skeleton.Length; i++)
                    {
                        if (byName.TryGetValue(skeleton[i].name, out Transform t) && t != instance.transform)
                            skeleton[i].rotation = t.localRotation;
                    }
                    hd.skeleton = skeleton;
                    importer.humanDescription = hd;
                    importer.SaveAndReimport();
                    Debug.Log($"[Zombie Survival] Pose de base de {path} endireitada para pose T.");
                    return true;
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }
            finally
            {
                Object.DestroyImmediate(refInstance);
            }
        }

        /// <summary>Cria uma cópia do modelo na pose de base do Avatar e acha os ossos humanos.</summary>
        private static bool TryPose(string path, out GameObject instance, out Dictionary<HumanBodyBones, Transform> bones,
            out ModelImporter importer, out HumanDescription hd)
        {
            instance = null;
            bones = null;
            hd = default;
            importer = AssetImporter.GetAtPath(path) as ModelImporter;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (importer == null || model == null)
                return false;

            hd = importer.humanDescription;
            if (hd.human == null || hd.human.Length == 0 || hd.skeleton == null || hd.skeleton.Length == 0)
                return false;

            instance = Object.Instantiate(model);
            instance.hideFlags = HideFlags.HideAndDontSave;
            instance.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            instance.transform.localScale = Vector3.one;

            Dictionary<string, Transform> byName = Index(instance);
            foreach (SkeletonBone sb in hd.skeleton)
            {
                if (byName.TryGetValue(sb.name, out Transform t) && t != instance.transform)
                {
                    t.localPosition = sb.position;
                    t.localRotation = sb.rotation;
                    t.localScale = sb.scale;
                }
            }

            bones = new Dictionary<HumanBodyBones, Transform>();
            foreach (HumanBone hb in hd.human)
            {
                if (TryParseHumanName(hb.humanName, out HumanBodyBones id) && byName.TryGetValue(hb.boneName, out Transform t))
                    bones[id] = t;
            }
            return true;
        }

        private static Dictionary<string, Transform> Index(GameObject root)
        {
            var map = new Dictionary<string, Transform>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                map.TryAdd(t.name, t);
            return map;
        }

        /// <summary>"LeftUpperLeg" (nome do HumanTrait) -> HumanBodyBones.LeftUpperLeg.</summary>
        private static bool TryParseHumanName(string humanName, out HumanBodyBones id)
        {
            string[] names = HumanTrait.BoneName;
            for (int i = 0; i < names.Length && i < (int)HumanBodyBones.LastBone; i++)
            {
                if (names[i] == humanName)
                {
                    id = (HumanBodyBones)i;
                    return true;
                }
            }
            id = HumanBodyBones.LastBone;
            return false;
        }
    }
}
