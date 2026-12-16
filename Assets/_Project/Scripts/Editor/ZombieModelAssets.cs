using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using ZombieSurvival.Zombies;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Monta o visual do zumbi com o modelo 3D do Mixamo (Art/Models/Zumbi): material com a textura,
    /// Animator Controller (parado/andar/correr, ataque, dano e morte) e o modelo dentro do prefab.
    /// Se os arquivos do modelo não existirem, o PrototypeAssets continua usando o boneco simples.
    /// </summary>
    internal static class ZombieModelAssets
    {
        private const string ModelPath = ZombieModelImporter.Folder + "/Zumbi.fbx";
        private const string TexturePath = Root + "/Art/Textures/Zumbi_Textura.png";
        private const string ControllerPath = ZombieModelImporter.Folder + "/Zumbi.controller";
        private const string MaterialName = "M_Zumbi_Textura";

        /// <summary>Altura do zumbi de escala 1 (m), igual à cápsula de colisão.</summary>
        private const float Height = 1.8f;

        /// <summary>Velocidade da animação de andar dentro do blend tree.</summary>
        private const float WalkTimeScale = 2f;

        internal struct Parts
        {
            public GameObject Model;
            public Material Material;
            public AnimatorController Controller;
        }

        /// <summary>Carrega/cria tudo que o modelo precisa. Retorna false se o modelo não estiver no projeto.</summary>
        internal static bool TryPrepare(out Parts parts)
        {
            parts = default;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null)
                return false;

            parts.Model = model;
            parts.Material = GetOrCreateTexturedMaterial();
            parts.Controller = CreateController();
            return parts.Controller != null;
        }

        /// <summary>Põe o modelo dentro de "visual", do tamanho certo, e devolve o ZombieAnimator (no root).</summary>
        internal static ZombieAnimator AddModel(Parts parts, GameObject root, Transform visual, float scale, out Renderer bodyRenderer)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(parts.Model);
            PrefabUtility.UnpackPrefabInstance(instance, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            instance.name = "Modelo";
            instance.transform.SetParent(visual, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;

            SkinnedMeshRenderer[] skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (SkinnedMeshRenderer smr in skins)
            {
                smr.sharedMaterial = parts.Material;
                smr.updateWhenOffscreen = false;
            }
            bodyRenderer = skins.FirstOrDefault();

            // Ajusta o tamanho pela malha (o FBX do Mixamo pode vir em centímetro ou em metro).
            float meshHeight = MeshHeight(skins, root.transform);
            if (meshHeight > 0.0001f)
            {
                float k = Height * scale / meshHeight;
                instance.transform.localScale = Vector3.one * k;
            }
            else
            {
                Debug.LogWarning("[Zombie Survival] Não consegui medir a altura do modelo do zumbi; usando escala 1.");
            }

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null)
                animator = instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = parts.Controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            ZombieAnimator za = root.AddComponent<ZombieAnimator>();
            SetSerialized(za, "animator", animator);
            return za;
        }

        private static float MeshHeight(SkinnedMeshRenderer[] skins, Transform space)
        {
            // Altura do corpo visível (vértices reais da pose atual), medida no espaço de "space" (o root do
            // prefab). Não usa smr.bounds nem sharedMesh.bounds: os bounds do Mixamo têm folga e a malha pode
            // estar em Z-up no espaço dela.
            float min = float.MaxValue, max = float.MinValue;
            Mesh baked = new Mesh();
            try
            {
                foreach (SkinnedMeshRenderer smr in skins)
                {
                    if (smr.sharedMesh == null)
                        continue;

                    // Conferido no Unity 6000.7 (com a altura dos ossos): BakeMesh(useScale: false) devolve os
                    // vértices já deformados pelos ossos, que carregam a escala de mundo. Então só falta a rotação
                    // e a posição do renderer; a localToWorldMatrix completa aplicaria a escala duas vezes.
                    smr.BakeMesh(baked, false);
                    Matrix4x4 toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    Matrix4x4 toSpace = space.worldToLocalMatrix * toWorld;

                    foreach (Vector3 v in baked.vertices)
                    {
                        float y = toSpace.MultiplyPoint3x4(v).y;
                        if (y < min) min = y;
                        if (y > max) max = y;
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
            return max > min ? max - min : 0f;
        }

        private static Material GetOrCreateTexturedMaterial()
        {
            Material mat = GetOrCreateMaterial(MaterialName, Color.white);
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                    mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex"))
                    mat.SetTexture("_MainTex", tex);
            }
            else
            {
                Debug.LogWarning($"[Zombie Survival] Textura do zumbi não encontrada em {TexturePath}.");
            }
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static AnimationClip Clip(string name)
        {
            string path = ZombieModelImporter.Folder + "/Zumbi@" + name + ".fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null)
                Debug.LogWarning($"[Zombie Survival] Animação '{name}' não encontrada em {path}.");
            return clip;
        }

        /// <summary>Recria o Animator Controller do zumbi (sempre, para acompanhar o código).</summary>
        private static AnimatorController CreateController()
        {
            AnimationClip idle = Clip("Parado"), walk = Clip("Andar"), run = Clip("Correr");
            AnimationClip attack = Clip("Atacar"), hit = Clip("Dano"), die = Clip("Morrer"), scream = Clip(ZombieAnimator.ScreamClip);
            if (idle == null || walk == null || run == null)
                return null;

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Scream", AnimatorControllerParameterType.Trigger);
            ac.AddParameter(new AnimatorControllerParameter { name = "AttackSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter(new AnimatorControllerParameter { name = "ScreamSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

            AnimatorStateMachine sm = ac.layers[0].stateMachine;

            // Andar: 0 = parado, 1 = andando, 2 = correndo (ZombieAnimator.SpeedParameter).
            BlendTree tree = new BlendTree
            {
                name = "Locomocao",
                blendType = BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(tree, ac);
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1f);
            tree.AddChild(run, 2f);
            // O "Zombie Walk" do Mixamo anda só ~0,3 m/s; acelerado ele acompanha melhor o andar à toa do zumbi
            // (1,2 m/s) sem parecer apressado. Ajuste aqui se o pé "patinar" demais.
            ChildMotion[] children = tree.children;
            children[1].timeScale = WalkTimeScale;
            tree.children = children;

            AnimatorState loco = sm.AddState("Locomocao", new Vector3(300f, 100f));
            loco.motion = tree;
            sm.defaultState = loco;

            if (attack != null)
            {
                AnimatorState a = AddOneShot(sm, loco, "Atacar", attack, "Attack", new Vector3(300f, -20f));
                a.speedParameter = "AttackSpeed"; // o ZombieAnimator ajusta para durar um ataque (um soco só)
                a.speedParameterActive = true;
            }
            if (hit != null)
                AddOneShot(sm, loco, "Dano", hit, "Hit", new Vector3(560f, 100f));
            if (scream != null)
            {
                AnimatorState s = AddOneShot(sm, loco, "Grito", scream, "Scream", new Vector3(560f, -20f));
                s.speedParameter = "ScreamSpeed"; // o ZombieAnimator ajusta para durar o tempo do grito
                s.speedParameterActive = true;
            }

            // Morte: tocada direto pelo ZombieAnimator.PlayDeath; o clipe não repete, então ele fica caído.
            AnimatorState death = sm.AddState(ZombieAnimator.DeathState, new Vector3(300f, 240f));
            death.motion = die != null ? die : idle;
            death.speed = die != null ? 1f : 0f;

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return ac;
        }

        private static AnimatorState AddOneShot(AnimatorStateMachine sm, AnimatorState back, string name, AnimationClip clip, string trigger, Vector3 pos)
        {
            AnimatorState s = sm.AddState(name, pos);
            s.motion = clip;

            AnimatorStateTransition enter = sm.AddAnyStateTransition(s);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.hasExitTime = false;
            enter.duration = 0.1f;
            enter.canTransitionToSelf = false;

            AnimatorStateTransition exit = s.AddTransition(back);
            exit.hasExitTime = true;
            exit.exitTime = 0.85f;
            exit.duration = 0.15f;
            return s;
        }
    }
}
