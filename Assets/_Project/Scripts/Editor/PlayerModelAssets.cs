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
        private const string AnimFolder = PlayerModelImporter.Folder + "/Animacoes";
        private const string ControllerPath = PlayerModelImporter.Folder + "/Jogador.controller";
        private const string MaskPath = PlayerModelImporter.Folder + "/Jogador_MeiaParte.mask";

        // Velocidades do jogo (MovementSettings) x das animações do Mixamo, para o pé não "patinar" demais.
        private const float WalkSpeed = 4f, RunSpeed = 7f, CrouchSpeed = 2f;
        private const float WalkClipScale = 1.6f, RunClipScale = 1.3f, CrouchClipScale = 1.3f;
        /// <summary>A morte (já recortada no importador) toca mais rápido: ~2 s até ficar no chão.</summary>
        private const float DeathSpeed = 1.8f;

        /// <summary>Preenche o catálogo com o que existir em Art/Models/Jogador. Devolve true se mudou algo.</summary>
        internal static bool Fill(AppearanceCatalog catalog)
        {
            // Corpos (e a animação Parado, baixada junto com o corpo) foram riggados em pose A;
            // as outras animações, em pose T. Alinha tudo à pose T antes de montar o resto.
            string reference = AnimFolder + "/Jogador@Andar.fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(reference) != null)
            {
                PlayerModelTPose.Match(PlayerModelImporter.Folder + "/Masculino.fbx", reference, isBody: true);
                PlayerModelTPose.Match(PlayerModelImporter.Folder + "/Feminino.fbx", reference, isBody: true);
                PlayerModelTPose.Match(AnimFolder + "/Jogador@Parado.fbx", reference, isBody: false);
                foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { AnimFolder }))
                    PlayerModelTPose.WidenFeet(AssetDatabase.GUIDToAssetPath(guid));
            }

            bool male = FillBody(catalog.masculino, "Masculino", 1.8f);
            bool female = FillBody(catalog.feminino, "Feminino", 1.7f);
            if (!male && !female)
                return false;

            catalog.animatorController = CreateController();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            return true;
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

        private static AnimationClip Clip(string name, bool warn = true)
        {
            string path = AnimFolder + "/Jogador@" + name + ".fbx";
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null && warn)
                Debug.LogWarning($"[Zombie Survival] Animação do jogador '{name}' não encontrada em {path}.");
            return clip;
        }

        /// <summary>Recria o Animator Controller do jogador (sempre, para acompanhar o código).</summary>
        private static AnimatorController CreateController()
        {
            AnimationClip idle = Clip("Parado"), walk = Clip("Andar"), back = Clip("Andar_Tras");
            AnimationClip left = Clip("Andar_Esquerda"), right = Clip("Andar_Direita"), run = Clip("Correr");
            AnimationClip crouch = Clip("Agachado"), cF = Clip("Agachado_Frente"), cB = Clip("Agachado_Tras");
            AnimationClip cL = Clip("Agachado_Esquerda"), cR = Clip("Agachado_Direita");
            AnimationClip jump = Clip("Pular"), fall = Clip("Caindo"), punch = Clip("Soco"), swing = Clip("Golpe_Arma");
            AnimationClip hit = Clip("Dano"), die = Clip("Morrer");

            idle ??= crouch ?? walk; // sem o "Parado" ainda, o boneco fica pelo menos com alguma pose
            if (idle == null)
                return null;

            AssetDatabase.DeleteAsset(ControllerPath);
            AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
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
            AvatarMask mask = CreateUpperBodyMask();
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

        private static AvatarMask CreateUpperBodyMask()
        {
            AssetDatabase.DeleteAsset(MaskPath);
            AvatarMask mask = new AvatarMask { name = "Jogador_MeiaParte" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, false);
            foreach (AvatarMaskBodyPart part in new[]
                     {
                         AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head, AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
                         AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
                         AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK,
                     })
                mask.SetHumanoidBodyPartActive(part, true);
            AssetDatabase.CreateAsset(mask, MaskPath);
            return mask;
        }
    }
}
