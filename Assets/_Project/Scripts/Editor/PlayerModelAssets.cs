using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using ZombieSurvival.Character;
using static ZombieSurvival.EditorTools.MovementTestSceneBuilder;
using Object = UnityEngine.Object;

namespace ZombieSurvival.EditorTools
{
    /// <summary>
    /// Encaixa os personagens de Art/Models/Personagens/&lt;Nome&gt;/ no catálogo:
    /// modelo, material com a textura da Meshy (o .png da pasta), escala pela altura e o Animator Controller.
    /// Personagens novos entram no fim da lista; ajustes feitos à mão no catálogo (altura, liberado) são mantidos.
    /// </summary>
    internal static class PlayerModelAssets
    {
        // Velocidades do jogo (MovementSettings) x das animações do Mixamo, para o pé não "patinar" demais.
        private const float WalkSpeed = 4f, RunSpeed = 7f, CrouchSpeed = 2f;
        private const float WalkClipScale = 1.6f, RunClipScale = 1.3f, CrouchClipScale = 1.3f;
        /// <summary>A morte (já recortada no importador) toca mais rápido: ~2 s até ficar no chão.</summary>
        private const float DeathSpeed = 1.8f;

        /// <summary>Preenche o catálogo com as pastas de Art/Models/Personagens. Devolve true se mudou algo.</summary>
        internal static bool Fill(AppearanceCatalog catalog)
        {
            catalog.characters ??= new System.Collections.Generic.List<AppearanceCatalog.Character>();
            bool changed = catalog.characters.RemoveAll(c => c == null) > 0;

            if (AssetDatabase.IsValidFolder(PlayerModelImporter.Folder))
            {
                foreach (string folder in AssetDatabase.GetSubFolders(PlayerModelImporter.Folder))
                {
                    string name = System.IO.Path.GetFileName(folder);
                    GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{name}.fbx");
                    if (model == null)
                    {
                        Debug.LogWarning($"[Zombie Survival] Pasta de personagem sem modelo: {folder}/{name}.fbx");
                        continue;
                    }

                    AppearanceCatalog.Character c = catalog.Find(name);
                    if (c == null)
                    {
                        c = new AppearanceCatalog.Character { name = name, height = DefaultHeight(name) };
                        catalog.characters.Add(c);
                    }
                    c.model = model;
                    c.rotation = Vector3.zero;
                    c.scale = MeasureScale(model, c.height);
                    c.material = GetOrCreateBodyMaterial(name, FindTexture(folder, name));
                    c.animatorController = CreateController(folder, name, model, clip => Clip(folder, name, clip));
                    changed = true;
                    Debug.Log($"[Zombie Survival] Personagem {name} encaixado (altura {c.height} m, escala {c.scale:0.###}).");
                }
            }

            // Personagens cuja pasta sumiu saem da lista.
            changed |= catalog.characters.RemoveAll(c => !AssetDatabase.IsValidFolder(FolderOf(c.name))) > 0;

            if (changed)
            {
                EditorUtility.SetDirty(catalog);
                AssetDatabase.SaveAssets();
            }
            return changed;
        }

        private static string FolderOf(string name) => $"{PlayerModelImporter.Folder}/{name}";

        /// <summary>Altura inicial de um personagem novo (dá para mudar no catálogo depois).</summary>
        private static float DefaultHeight(string name) =>
            name.IndexOf("Femin", StringComparison.OrdinalIgnoreCase) >= 0 ? 1.7f : 1.8f;

        /// <summary>A textura da Meshy: &lt;Nome&gt;.png, ou a primeira imagem que houver na pasta.</summary>
        private static Texture2D FindTexture(string folder, string name)
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{folder}/{name}.png");
            if (tex != null)
                return tex;
            string guid = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).FirstOrDefault();
            tex = guid != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid)) : null;
            if (tex == null)
                Debug.LogWarning($"[Zombie Survival] Personagem {name} sem textura (.png) na pasta {folder}.");
            return tex;
        }

        private static Material GetOrCreateBodyMaterial(string name, Texture2D tex)
        {
            Material mat = GetOrCreateMaterial("M_Personagem_" + name, Color.white);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap"))
                    mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex"))
                    mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", 0.05f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Escala para o corpo ter a altura pedida (o FBX do Mixamo pode vir em centímetros).</summary>
        private static float MeasureScale(GameObject model, float height)
        {
            GameObject root = new GameObject("Medida");
            try
            {
                GameObject instance = (GameObject)Object.Instantiate(model, root.transform, false);
                float measured = ZombieModelAssets.MeshHeight(instance.GetComponentsInChildren<SkinnedMeshRenderer>(true), root.transform);
                if (measured <= 0.0001f)
                {
                    Debug.LogWarning($"[Zombie Survival] Não consegui medir a altura de '{model.name}'; usando escala 1.");
                    return 1f;
                }
                return height / measured;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        // ------------------------------------------------------------------ Animator

        private static AnimationClip Clip(string folder, string prefix, string name)
        {
            string path = $"{folder}/{prefix}@{name}.fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null)
                Debug.LogWarning($"[Zombie Survival] Animação '{name}' não encontrada em {path}.");
            return clip;
        }

        /// <summary>Recria o Animator Controller do jogador (sempre, para acompanhar o código).</summary>
        private static AnimatorController CreateController(string folder, string bodyName, GameObject model, Func<string, AnimationClip> clipFor)
        {
            string controllerPath = $"{folder}/{bodyName}.controller";
            AnimationClip idle = clipFor("Parado"), walk = clipFor("Andar"), back = clipFor("Andar_Tras");
            AnimationClip left = clipFor("Andar_Esquerda"), right = clipFor("Andar_Direita"), run = clipFor("Correr");
            AnimationClip crouch = clipFor("Agachado"), cF = clipFor("Agachado_Frente"), cB = clipFor("Agachado_Tras");
            AnimationClip cL = clipFor("Agachado_Esquerda"), cR = clipFor("Agachado_Direita");
            AnimationClip jump = clipFor("Pular"), fall = clipFor("Caindo"), punch = clipFor("Soco"), swing = clipFor("Golpe_Arma");
            AnimationClip hit = clipFor("Dano"), die = clipFor("Morrer");

            idle ??= crouch ?? walk; // sem o "Parado" ainda, o boneco fica pelo menos com alguma pose
            if (idle == null)
                return null;

            AssetDatabase.DeleteAsset(controllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            ac.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            ac.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
            ac.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Punch", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Swing", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = ac.layers[0].stateMachine;

            // De pé: parado, 4 direções andando e correndo para frente.
            BlendTree standTree = NewTree(ac, "Em_Pe");
            Add(standTree, idle, 0f, 0f, 1f);
            Add(standTree, walk, 0f, WalkSpeed, WalkClipScale);
            Add(standTree, back, 0f, -WalkSpeed, WalkClipScale);
            Add(standTree, left, -WalkSpeed, 0f, WalkClipScale);
            Add(standTree, right, WalkSpeed, 0f, WalkClipScale);
            Add(standTree, run, 0f, RunSpeed, RunClipScale);
            AnimatorState stand = sm.AddState("Em_Pe", new Vector3(300f, 100f));
            stand.motion = standTree;

            sm.defaultState = stand;

            // Agachado: parado e 4 direções.
            AnimatorState crouchState = null;
            if (crouch != null)
            {
                BlendTree crouchTree = NewTree(ac, "Agachado");
                Add(crouchTree, crouch, 0f, 0f, 1f);
                Add(crouchTree, cF, 0f, CrouchSpeed, CrouchClipScale);
                Add(crouchTree, cB, 0f, -CrouchSpeed, CrouchClipScale);
                Add(crouchTree, cL, -CrouchSpeed, 0f, CrouchClipScale);
                Add(crouchTree, cR, CrouchSpeed, 0f, CrouchClipScale);
                crouchState = sm.AddState("Agachado", new Vector3(300f, 240f));
                crouchState.motion = crouchTree;
                Link(stand, crouchState, 0.2f, ("Crouch", true));
                Link(crouchState, stand, 0.2f, ("Crouch", false));
            }

            // No ar.
            AnimatorState fallState = null;
            if (fall != null)
            {
                fallState = sm.AddState("Caindo", new Vector3(560f, 100f));
                fallState.motion = fall;
                Link(stand, fallState, 0.2f, ("Airborne", true));
                if (crouchState != null)
                    Link(crouchState, fallState, 0.2f, ("Airborne", true));
                Link(fallState, stand, 0.15f, ("Airborne", false));
            }
            if (jump != null)
            {
                AnimatorState jumpState = sm.AddState("Pular", new Vector3(560f, -20f));
                jumpState.motion = jump;
                AnimatorStateTransition enter = sm.AddAnyStateTransition(jumpState);
                enter.AddCondition(AnimatorConditionMode.If, 0f, "Jump");
                enter.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
                enter.hasExitTime = false;
                enter.duration = 0.08f;
                enter.canTransitionToSelf = false;
                if (fallState != null)
                {
                    AnimatorStateTransition toFall = jumpState.AddTransition(fallState);
                    toFall.AddCondition(AnimatorConditionMode.If, 0f, "Airborne");
                    toFall.hasExitTime = true;
                    toFall.exitTime = 0.85f;
                    toFall.duration = 0.15f;
                }
                AnimatorStateTransition land = jumpState.AddTransition(stand);
                land.hasExitTime = true;
                land.exitTime = 0.85f;
                land.duration = 0.15f;
            }

            // Morte: fica deitado até renascer.
            if (die != null)
            {
                AnimatorState death = sm.AddState("Morrer", new Vector3(80f, 240f));
                death.motion = die;
                death.speed = DeathSpeed;
                AnimatorStateTransition enter = sm.AddAnyStateTransition(death);
                enter.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
                enter.hasExitTime = false;
                enter.duration = 0.1f;
                enter.canTransitionToSelf = false;
                Link(death, stand, 0f, ("Dead", false));
            }

            // Camada de cima (só tronco, braços e cabeça): golpes e dano, sem parar as pernas.
            AvatarMask mask = CreateUpperBodyMask(folder, bodyName, model);
            ac.AddLayer("Acoes");
            AnimatorControllerLayer[] layers = ac.layers;
            layers[1].avatarMask = mask;
            layers[1].defaultWeight = 1f;
            layers[1].blendingMode = AnimatorLayerBlendingMode.Override;
            ac.layers = layers;
            AnimatorStateMachine upper = ac.layers[1].stateMachine;
            AnimatorState empty = upper.AddState("Vazio", new Vector3(300f, 100f));
            upper.defaultState = empty;
            AddAction(upper, empty, "Soco", punch, "Punch", 1.3f, new Vector3(560f, 0f));
            AddAction(upper, empty, "Golpe_Arma", swing, "Swing", 1.5f, new Vector3(560f, 100f));
            AddAction(upper, empty, "Dano", hit, "Hit", 1.2f, new Vector3(560f, 200f));

            EditorUtility.SetDirty(ac);
            AssetDatabase.SaveAssets();
            return ac;
        }

        private static BlendTree NewTree(AnimatorController ac, string name)
        {
            BlendTree tree = new BlendTree
            {
                name = name,
                blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX",
                blendParameterY = "MoveZ",
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy,
            };
            AssetDatabase.AddObjectToAsset(tree, ac);
            return tree;
        }

        private static void Add(BlendTree tree, AnimationClip clip, float x, float z, float timeScale)
        {
            if (clip == null)
                return;
            tree.AddChild(clip, new Vector2(x, z));
            ChildMotion[] children = tree.children;
            children[children.Length - 1].timeScale = timeScale;
            tree.children = children;
        }

        private static void Link(AnimatorState from, AnimatorState to, float duration, (string param, bool value) condition)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.AddCondition(condition.value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, condition.param);
            t.hasExitTime = false;
            t.duration = duration;
        }

        private static void AddAction(AnimatorStateMachine sm, AnimatorState back, string name, AnimationClip clip, string trigger, float speed, Vector3 pos)
        {
            if (clip == null)
                return;
            AnimatorState s = sm.AddState(name, pos);
            s.motion = clip;
            s.speed = speed;

            AnimatorStateTransition enter = sm.AddAnyStateTransition(s);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.hasExitTime = false;
            enter.duration = 0.08f;
            enter.canTransitionToSelf = true;

            AnimatorStateTransition exit = s.AddTransition(back);
            exit.hasExitTime = true;
            exit.exitTime = 0.9f;
            exit.duration = 0.15f;
        }

        /// <summary>
        /// Máscara da camada de golpes (rig Generic = por ossos): da coluna (Spine) para cima.
        /// Quadril e pernas ficam com a camada de baixo (andar/correr).
        /// </summary>
        private static AvatarMask CreateUpperBodyMask(string folder, string bodyName, GameObject model)
        {
            string maskPath = $"{folder}/{bodyName}_MeiaParte.mask";
            AssetDatabase.DeleteAsset(maskPath);
            AvatarMask mask = new AvatarMask { name = $"{bodyName}_MeiaParte" };
            GameObject instance = Object.Instantiate(model);
            try
            {
                mask.AddTransformPath(instance.transform, true);
                for (int i = 0; i < mask.transformCount; i++)
                    mask.SetTransformActive(i, IsUpperBody(mask.GetTransformPath(i)));
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
            AssetDatabase.CreateAsset(mask, maskPath);
            return mask;
        }

        private static bool IsUpperBody(string path)
        {
            foreach (string part in path.Split('/'))
            {
                if (part == "Spine" || part.EndsWith(":Spine"))
                    return true;
            }
            return false;
        }
    }
}
