using System;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// Monta o boneco do personagem escolhido (apresentação; não decide nada do jogo).
    /// Usado no jogador (via PlayerAppearance, com o personagem que chega pela rede) e na tela de seleção.
    ///
    /// - Personagem do catálogo: o modelo completo do Mixamo com o seu Animator Controller.
    /// - Sem modelo no catálogo: um boneco provisório de blocos.
    ///
    /// O pivô fica nos pés, então dá para encolher em Y ao agachar.
    /// </summary>
    public sealed class CharacterVisual : MonoBehaviour
    {
        [SerializeField] private AppearanceCatalog catalog;

        /// <summary>Avisado depois de trocar o boneco (a câmera usa para esconder o corpo em 1ª pessoa).</summary>
        public event Action Rebuilt;

        public AppearanceCatalog Catalog => catalog;
        public CharacterAppearance Current { get; private set; }
        public bool HasModel => _bodyRoot != null;
        public Transform Head => _head;
        /// <summary>Animator do modelo 3D (null no boneco provisório de blocos).</summary>
        public Animator Animator { get; private set; }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        // Cores do boneco provisório.
        private static readonly Color SkinColor = new Color(0.87f, 0.67f, 0.51f);
        private static readonly Color HairColor = new Color(0.25f, 0.16f, 0.10f);
        private static readonly Color ShirtColor = new Color(0.35f, 0.45f, 0.35f);
        private static readonly Color PantsColor = new Color(0.25f, 0.28f, 0.38f);
        private static readonly Color ShoesColor = new Color(0.2f, 0.16f, 0.13f);
        private static readonly Color EyeColor = new Color(0.1f, 0.1f, 0.12f);

        private GameObject _bodyRoot;
        private int _builtCharacter = -1;
        private Transform _head;
        private Material _fallbackMaterial;
        private MaterialPropertyBlock _block;

        public void SetCatalog(AppearanceCatalog value) => catalog = value;

        /// <summary>Troca o boneco se o personagem mudou.</summary>
        public void Apply(CharacterAppearance appearance)
        {
            appearance = appearance.Sanitized(catalog != null ? catalog.Count : 0);
            Current = appearance;
            if (_bodyRoot != null && _builtCharacter == appearance.character)
                return;

            Build(appearance.character);
            Rebuilt?.Invoke();
        }

        /// <summary>Joga fora o boneco atual (ex.: para recarregar o catálogo depois de ajustar um modelo).</summary>
        public void Clear()
        {
            if (_bodyRoot != null)
                DestroySafe(_bodyRoot);
            _bodyRoot = null;
            _head = null;
            _builtCharacter = -1;
            Animator = null;
        }

        private void OnDestroy()
        {
            if (_fallbackMaterial != null)
                DestroySafe(_fallbackMaterial);
        }

        // ------------------------------------------------------------------ Boneco

        private void Build(int index)
        {
            Clear();
            _builtCharacter = index;

            AppearanceCatalog.Character def = catalog != null ? catalog.Get(index) : null;
            if (def == null || def.model == null)
            {
                BuildPlaceholderBody();
                return;
            }

            _bodyRoot = Instantiate(def.model, transform, false);
            _bodyRoot.name = "Modelo_" + def.name;
            _bodyRoot.transform.localPosition = Vector3.zero;
            _bodyRoot.transform.localRotation = Quaternion.Euler(def.rotation);
            _bodyRoot.transform.localScale = Vector3.one * def.scale;
            StripPhysics(_bodyRoot);

            _head = FindBone(_bodyRoot.transform, catalog.headBoneNames);

            foreach (Renderer r in _bodyRoot.GetComponentsInChildren<Renderer>())
            {
                if (def.material != null)
                {
                    Material[] list = r.sharedMaterials;
                    for (int i = 0; i < list.Length; i++)
                        list[i] = def.material;
                    r.sharedMaterials = list;
                }
                if (r is SkinnedMeshRenderer smr)
                    smr.updateWhenOffscreen = false;
            }

            // Animações: o Animator vem no FBX (rig Generic); cada personagem tem seu controller.
            Animator = _bodyRoot.GetComponent<Animator>();
            if (Animator == null)
                Animator = _bodyRoot.GetComponentInChildren<Animator>();
            if (Animator != null)
            {
                Animator.runtimeAnimatorController = def.animatorController;
                Animator.applyRootMotion = false;
                Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        /// <summary>Boneco low poly de blocos: aparece enquanto o catálogo não tem personagens.</summary>
        private void BuildPlaceholderBody()
        {
            const float shoulder = 0.46f, hips = 0.34f;

            _bodyRoot = new GameObject("Modelo_Provisorio");
            _bodyRoot.transform.SetParent(transform, false);
            Transform root = _bodyRoot.transform;

            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * hips * 0.27f;
                Block(root, "Perna", new Vector3(x, 0.47f, 0f), new Vector3(0.15f, 0.82f, 0.17f), PantsColor);
                Block(root, "Sapato", new Vector3(x, 0.04f, 0.03f), new Vector3(0.16f, 0.08f, 0.24f), ShoesColor);
            }
            Block(root, "Quadril", new Vector3(0f, 0.93f, 0f), new Vector3(hips, 0.16f, 0.2f), PantsColor);
            Block(root, "Tronco", new Vector3(0f, 1.23f, 0f), new Vector3(0.36f, 0.46f, 0.21f), ShirtColor);
            Block(root, "Ombros", new Vector3(0f, 1.42f, 0f), new Vector3(shoulder, 0.1f, 0.21f), ShirtColor);
            Block(root, "Pescoco", new Vector3(0f, 1.5f, 0f), new Vector3(0.1f, 0.08f, 0.1f), SkinColor);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (shoulder * 0.5f + 0.06f);
                Block(root, "Manga", new Vector3(x, 1.3f, 0f), new Vector3(0.12f, 0.26f, 0.13f), ShirtColor);
                Block(root, "Antebraco", new Vector3(x, 1.0f, 0f), new Vector3(0.1f, 0.36f, 0.11f), SkinColor);
            }

            _head = new GameObject("Head").transform;
            _head.SetParent(root, false);
            _head.localPosition = new Vector3(0f, 1.67f, 0f);
            Block(_head, "Cabeca", Vector3.zero, new Vector3(0.24f, 0.27f, 0.26f), SkinColor);
            Block(_head, "Cabelo", new Vector3(0f, 0.115f, -0.01f), new Vector3(0.26f, 0.07f, 0.285f), HairColor);
            for (int side = -1; side <= 1; side += 2)
                Block(_head, "Olho", new Vector3(side * 0.05f, 0.02f, 0.131f), new Vector3(0.04f, 0.025f, 0.01f), EyeColor);
            Block(_head, "Nariz", new Vector3(0f, -0.02f, 0.14f), new Vector3(0.03f, 0.05f, 0.03f), SkinColor);
        }

        // ------------------------------------------------------------------ Utilidades

        private static Mesh _cube;

        private void Block(Transform parent, string name, Vector3 pos, Vector3 size, Color color)
        {
            if (_cube == null)
                _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshFilter>().sharedMesh = _cube;
            Renderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = PlaceholderMaterial();

            _block ??= new MaterialPropertyBlock();
            renderer.GetPropertyBlock(_block);
            _block.SetColor(BaseColorId, color);
            _block.SetColor(ColorId, color);
            renderer.SetPropertyBlock(_block);
        }

        private Material PlaceholderMaterial()
        {
            if (catalog != null && catalog.placeholderMaterial != null)
                return catalog.placeholderMaterial;
            if (_fallbackMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Standard");
                _fallbackMaterial = new Material(shader) { name = "M_Personagem_Provisorio" };
            }
            return _fallbackMaterial;
        }

        public static Transform FindBone(Transform root, string[] names)
        {
            if (names == null)
                return null;
            foreach (string n in names)
            {
                Transform found = FindDeep(root, n);
                if (found != null)
                    return found;
            }
            return null;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            // "mixamorig:Head", "mixamorig1:Head"... (o prefixo muda conforme o upload no Mixamo).
            if (string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase) ||
                (name.IndexOf(':') < 0 && t.name.EndsWith(":" + name, StringComparison.OrdinalIgnoreCase)))
                return t;
            for (int i = 0; i < t.childCount; i++)
            {
                Transform found = FindDeep(t.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        /// <summary>Modelos importados às vezes vêm com colisores; o corpo do jogador já tem o CharacterController.</summary>
        private static void StripPhysics(GameObject go)
        {
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
                DestroySafe(c);
        }

        private static void DestroySafe(UnityEngine.Object o)
        {
            if (Application.isPlaying)
                Destroy(o);
            else
                DestroyImmediate(o);
        }
    }
}
