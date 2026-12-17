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
    /// Encaixa os modelos do Mixamo (Art/Models/Jogador) no catálogo de aparência:
    /// corpo, material com a textura da Meshy, uma textura por tom de pele, escala e as animações.
    /// Se os arquivos não existirem, o catálogo continua com o boneco provisório de blocos.
    /// </summary>
    internal static class PlayerModelAssets
    {
        private const string TexturesFolder = Root + "/Art/Textures/Jogador";
        /// <summary>Animações baixadas no corpo feminino (Jogador@Nome.fbx).</summary>
        private const string AnimFolder = PlayerModelImporter.Folder + "/Animacoes";
        /// <summary>Animações baixadas no corpo masculino (Masculino@Nome.fbx). Faltando alguma, usa a feminina.</summary>
        private const string MaleAnimFolder = PlayerModelImporter.Folder + "/Animacoes_Masculino";

        // Velocidades do jogo (MovementSettings) x das animações do Mixamo, para o pé não "patinar" demais.
        private const float WalkSpeed = 4f, RunSpeed = 7f, CrouchSpeed = 2f;
        private const float WalkClipScale = 1.6f, RunClipScale = 1.3f, CrouchClipScale = 1.3f;
        /// <summary>A morte (já recortada no importador) toca mais rápido: ~2 s até ficar no chão.</summary>
        private const float DeathSpeed = 1.8f;

        /// <summary>Preenche o catálogo com o que existir em Art/Models/Jogador. Devolve true se mudou algo.</summary>
        internal static bool Fill(AppearanceCatalog catalog)
        {
            // Restos da versão Humanoid (um controller só para os dois corpos).
            AssetDatabase.DeleteAsset(PlayerModelImporter.Folder + "/Jogador.controller");
            AssetDatabase.DeleteAsset(PlayerModelImporter.Folder + "/Jogador_MeiaParte.mask");

            FillParts(catalog.hairs, CharacterPartImporter.HairFolder);
            FillParts(catalog.beards, CharacterPartImporter.BeardFolder);

            bool male = FillBody(catalog.masculino, "Masculino", 1.8f);
            bool female = FillBody(catalog.feminino, "Feminino", 1.7f);
            if (!male && !female)
                return false;

            if (male)
                catalog.masculino.animatorController = CreateController("Masculino", catalog.masculino.model,
                    name => Clip(MaleAnimFolder, "Masculino", name, warn: false) ?? Clip(AnimFolder, "Jogador", name));
            if (female)
                catalog.feminino.animatorController = CreateController("Feminino", catalog.feminino.model,
                    name => Clip(AnimFolder, "Jogador", name));
            catalog.animatorController = female ? catalog.feminino.animatorController : catalog.masculino.animatorController;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return true;
        }

        /// <summary>
        /// Cabelos/barbas: Art/Models/Cabelos/{nome}.fbx (nome = o do espaço no catálogo, ex.: "Curto").
        /// Só preenche espaços vazios, para não apagar ajustes feitos à mão no catálogo.
        /// O feminino tem a cabeça ~11% menor e a base do crânio um pouco mais alta em relação ao osso.
        /// </summary>
        private static void FillParts(AppearanceCatalog.Part[] parts, string folder)
        {
            if (parts == null)
                return;
            foreach (AppearanceCatalog.Part part in parts)
            {
                if (part == null || part.model != null)
                    continue;
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>($"{folder}/{part.name}.fbx");
                if (model == null)
                    continue;
                part.model = model;
                part.offset = Vector3.zero;
                part.rotation = Vector3.zero;
                part.scale = 1f;
                part.femaleOffset = new Vector3(0f, 0.017f, 0f);
                part.femaleScale = 0.89f;
                Debug.Log($"[Zombie Survival] Peça '{part.name}' encaixada ({folder}).");
            }
        }

        private static bool FillBody(AppearanceCatalog.Body body, string name, float height)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelImporter.Folder + "/" + name + ".fbx");
            if (model == null)
                return false;

            Texture2D[] skins = new Texture2D[AppearancePalette.SkinColors.Length];
            for (int i = 0; i < skins.Length; i++)
                skins[i] = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexturesFolder}/{name}_Pele{i}.png");
            if (skins.Any(t => t == null))
                Debug.LogWarning($"[Zombie Survival] Faltam texturas de pele em {TexturesFolder} ({name}_Pele0..5.png).");

            body.model = model;
            body.skinTextures = skins;
            body.material = GetOrCreateBodyMaterial(name, skins.FirstOrDefault(t => t != null));
            body.rotation = Vector3.zero;
            body.scale = MeasureScale(model, height);
            Debug.Log($"[Zombie Survival] Corpo {name} encaixado (escala {body.scale:0.###}).");
            return true;
        }

        private static Material GetOrCreateBodyMaterial(string name, Texture2D tex)
        {
            Material mat = GetOrCreateMaterial("M_Jogador_" + name, Color.white);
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

        private static AnimationClip Clip(string folder, string prefix, string name, bool warn = true)
        {
            string path = $"{folder}/{prefix}@{name}.fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null && warn)
                Debug.LogWarning($"[Zombie Survival] Animação do jogador '{name}' não encontrada em {path}.");
            return clip;
        }

        /// <summary>Recria o Animator Controller do jogador (sempre, para acompanhar o código).</summary>
        private static AnimatorController CreateController(string bodyName, GameObject model, Func<string, AnimationClip> clipFor)
        {
            string controllerPath = $"{PlayerModelImporter.Folder}/Jogador_{bodyName}.controller";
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
            // Foot IK: o pé vai para a posição/ângulo do clipe original (sem pé de bailarina ao adaptar o esqueleto).
            stand.iKOnFeet = true;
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
                crouchState.iKOnFeet = true;
                Link(stand, crouchState, 0.2f, ("Crouch", true));
                Link(crouchState, stand, 0.2f, ("Crouch", false));
            }

            // No ar.
            AnimatorState fallState = null;
            if (fall != null)
            {
                fallState = sm.AddState("Caindo", new Vector3(560f, 100f));
                fallState.motion = fall;
                fallState.iKOnFeet = true;
                Link(stand, fallState, 0.2f, ("Airborne", true));
                if (crouchState != null)
                    Link(crouchState, fallState, 0.2f, ("Airborne", true));
                Link(fallState, stand, 0.15f, ("Airborne", false));
            }
            if (jump != null)
            {
                AnimatorState jumpState = sm.AddState("Pular", new Vector3(560f, -20f));
                jumpState.motion = jump;
                jumpState.iKOnFeet = true;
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
            AvatarMask mask = CreateUpperBodyMask(bodyName, model);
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
        private static AvatarMask CreateUpperBodyMask(string bodyName, GameObject model)
        {
            string maskPath = $"{PlayerModelImporter.Folder}/Jogador_{bodyName}_MeiaParte.mask";
            AssetDatabase.DeleteAsset(maskPath);
            AvatarMask mask = new AvatarMask { name = $"Jogador_{bodyName}_MeiaParte" };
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
