using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// Monta o boneco de um personagem a partir da aparência (apresentação; não decide nada do jogo).
    /// Usado no jogador (via PlayerAppearance, com a aparência que chega pela rede) e na tela de criação.
    ///
    /// - Corpo: o modelo do catálogo (Mixamo) ou um boneco provisório de blocos.
    /// - Cabelo e barba: presos ao osso da cabeça ("mixamorig:Head" no Mixamo).
    /// - Cores de pele e cabelo: pintadas por código (MaterialPropertyBlock), sem duplicar materiais.
    ///
    /// O pivô fica nos pés, então dá para encolher em Y ao agachar.
    /// </summary>
    public sealed class CharacterVisual : MonoBehaviour
    {
        [SerializeField] private AppearanceCatalog catalog;

        /// <summary>Avisado depois de trocar as peças (a câmera usa para esconder o corpo em 1ª pessoa).</summary>
        public event Action Rebuilt;

        public AppearanceCatalog Catalog => catalog;
        public CharacterAppearance Current { get; private set; }
        public bool HasModel => _bodyRoot != null;
        public Transform Head => _head;
        /// <summary>Animator do modelo 3D (null no boneco provisório de blocos).</summary>
        public Animator Animator { get; private set; }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

        // Cores fixas das roupas provisórias (o sistema de roupas visuais vem depois).
        private static readonly Color ShirtColor = new Color(0.35f, 0.45f, 0.35f);
        private static readonly Color PantsColor = new Color(0.25f, 0.28f, 0.38f);
        private static readonly Color ShoesColor = new Color(0.2f, 0.16f, 0.13f);
        private static readonly Color EyeColor = new Color(0.1f, 0.1f, 0.12f);

        private GameObject _bodyRoot;
        private BodyType _builtBody;
        private Transform _head;
        private GameObject _hair;
        private GameObject _beard;
        private int _builtHair = -1;
        private int _builtBeard = -1;
        private Material _fallbackMaterial;
        private MaterialPropertyBlock _block;

        /// <summary>Renderers que recebem a cor da pele (com o índice do material; -1 = todos).</summary>
        private readonly List<(Renderer renderer, int material)> _skin = new List<(Renderer, int)>();
        private readonly List<Renderer> _hairRenderers = new List<Renderer>();
        private readonly List<Renderer> _beardRenderers = new List<Renderer>();
        /// <summary>Renderers do modelo 3D que trocam de textura conforme o tom de pele.</summary>
        private readonly List<Renderer> _bodyRenderers = new List<Renderer>();
        private Texture2D[] _skinTextures;
        /// <summary>true quando a cabeça é um osso do Mixamo (as peças provisórias sobem até o centro da cabeça).</summary>
        private bool _headIsBone;

        public void SetCatalog(AppearanceCatalog value) => catalog = value;

        /// <summary>Troca só o que mudou (corpo, cabelo, barba) e repinta as cores.</summary>
        public void Apply(CharacterAppearance appearance)
        {
            appearance = appearance.Sanitized();
            bool changed = false;

            if (_bodyRoot == null || _builtBody != appearance.body)
            {
                BuildBody(appearance.body);
                _builtHair = _builtBeard = -1; // cabeça nova: refaz cabelo e barba
                changed = true;
            }
            if (_builtHair != appearance.hair)
            {
                _hair = ReplacePart(_hair, catalog != null ? catalog.GetHair(appearance.hair) : null, appearance.hair, true, appearance.body, _hairRenderers);
                _builtHair = appearance.hair;
                changed = true;
            }
            if (_builtBeard != appearance.beard)
            {
                _beard = ReplacePart(_beard, catalog != null ? catalog.GetBeard(appearance.beard) : null, appearance.beard, false, appearance.body, _beardRenderers);
                _builtBeard = appearance.beard;
                changed = true;
            }

            Current = appearance;
            Paint(appearance);
            if (changed)
                Rebuilt?.Invoke();
        }

        /// <summary>Joga fora o boneco atual (ex.: para recarregar o catálogo depois de ajustar um modelo).</summary>
        public void Clear()
        {
            if (_bodyRoot != null)
                DestroySafe(_bodyRoot);
            _bodyRoot = null;
            _head = null;
            _hair = _beard = null;
            _builtHair = _builtBeard = -1;
            Animator = null;
            _skinTextures = null;
            _headIsBone = false;
            _bodyRenderers.Clear();
            _skin.Clear();
            _hairRenderers.Clear();
            _beardRenderers.Clear();
        }

        private void OnDestroy()
        {
            if (_fallbackMaterial != null)
                DestroySafe(_fallbackMaterial);
        }

        // ------------------------------------------------------------------ Corpo

        private void BuildBody(BodyType type)
        {
            Clear();
            _builtBody = type;

            AppearanceCatalog.Body def = catalog != null ? catalog.GetBody(type) : null;
            if (def != null && def.model != null)
            {
                _bodyRoot = Instantiate(def.model, transform, false);
                _bodyRoot.name = "Modelo_" + type;
                _bodyRoot.transform.localPosition = Vector3.zero;
                _bodyRoot.transform.localRotation = Quaternion.Euler(def.rotation);
                _bodyRoot.transform.localScale = Vector3.one * def.scale;
                StripPhysics(_bodyRoot);

                _head = FindBone(_bodyRoot.transform, catalog.headBoneNames);
                _headIsBone = _head != null;
                if (_head == null)
                {
                    Debug.LogWarning($"[CharacterVisual] Não achei o osso da cabeça em '{def.model.name}'. " +
                                     "Cabelo e barba vão ficar no topo do modelo. Confira 'headBoneNames' no catálogo.");
                    _head = new GameObject("Cabeca_Aproximada").transform;
                    _head.SetParent(_bodyRoot.transform, false);
                    _head.localPosition = new Vector3(0f, 1.62f / Mathf.Max(def.scale, 0.01f), 0f);
                }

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
                    _bodyRenderers.Add(r);

                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        if (mats[i] != null && IsSkinMaterial(mats[i].name, def.skinMaterialNames))
                            _skin.Add((r, i));
                    }
                }
                _skinTextures = def.skinTextures != null && def.skinTextures.Length > 0 ? def.skinTextures : null;

                // Animações: o Animator vem no FBX (rig Generic); cada corpo tem seu controller (feito para o seu esqueleto).
                Animator = _bodyRoot.GetComponent<Animator>();
                if (Animator == null)
                    Animator = _bodyRoot.GetComponentInChildren<Animator>();
                if (Animator != null)
                {
                    Animator.runtimeAnimatorController = def.animatorController != null ? def.animatorController : catalog.animatorController;
                    Animator.applyRootMotion = false;
                    Animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                }
                return;
            }

            BuildPlaceholderBody(type);
        }

        /// <summary>Boneco low poly de blocos: serve até o modelo da Meshy/Mixamo ser encaixado no catálogo.</summary>
        private void BuildPlaceholderBody(BodyType type)
        {
            bool female = type == BodyType.Feminino;
            float s = female ? 0.95f : 1f;
            float shoulder = female ? 0.40f : 0.46f;
            float hips = female ? 0.36f : 0.34f;

            _bodyRoot = new GameObject("Modelo_Provisorio_" + type);
            _bodyRoot.transform.SetParent(transform, false);
            _bodyRoot.transform.localScale = Vector3.one * s;
            Transform root = _bodyRoot.transform;

            // Pernas, quadril e sapatos.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * hips * 0.27f;
                Block(root, "Perna", new Vector3(x, 0.47f, 0f), new Vector3(0.15f, 0.82f, 0.17f), PantsColor);
                Block(root, "Sapato", new Vector3(x, 0.04f, 0.03f), new Vector3(0.16f, 0.08f, 0.24f), ShoesColor);
            }
            Block(root, "Quadril", new Vector3(0f, 0.93f, 0f), new Vector3(hips, 0.16f, 0.2f), PantsColor);

            // Tronco (camiseta) e pescoço.
            Block(root, "Tronco", new Vector3(0f, 1.23f, 0f), new Vector3(female ? 0.32f : 0.36f, 0.46f, 0.21f), ShirtColor);
            Block(root, "Ombros", new Vector3(0f, 1.42f, 0f), new Vector3(shoulder, 0.1f, 0.21f), ShirtColor);
            _skin.Add((Block(root, "Pescoco", new Vector3(0f, 1.5f, 0f), new Vector3(0.1f, 0.08f, 0.1f), Color.white), -1));

            // Braços: manga + antebraço/mão com pele.
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (shoulder * 0.5f + 0.06f);
                Block(root, "Manga", new Vector3(x, 1.3f, 0f), new Vector3(0.12f, 0.26f, 0.13f), ShirtColor);
                _skin.Add((Block(root, "Antebraco", new Vector3(x, 1.0f, 0f), new Vector3(0.1f, 0.36f, 0.11f), Color.white), -1));
            }

            // Cabeça: um ponto vazio no centro (é o "osso" onde cabelo e barba se prendem) + o bloco com pele.
            _head = new GameObject("Head").transform;
            _head.SetParent(root, false);
            _head.localPosition = new Vector3(0f, 1.67f, 0f);
            _skin.Add((Block(_head, "Cabeca", Vector3.zero, new Vector3(0.24f, 0.27f, 0.26f), Color.white), -1));
            for (int side = -1; side <= 1; side += 2)
                Block(_head, "Olho", new Vector3(side * 0.05f, 0.02f, 0.131f), new Vector3(0.04f, 0.025f, 0.01f), EyeColor);
            Block(_head, "Nariz", new Vector3(0f, -0.02f, 0.14f), new Vector3(0.03f, 0.05f, 0.03f), Color.white, out Renderer nose);
            _skin.Add((nose, -1));
        }

        // ------------------------------------------------------------------ Cabelo e barba

        private GameObject ReplacePart(GameObject old, AppearanceCatalog.Part part, int style, bool hair, BodyType body, List<Renderer> renderers)
        {
            if (old != null)
                DestroySafe(old);
            renderers.Clear();
            if (style <= 0 || _head == null)
                return null;

            GameObject go;
            if (part != null && part.model != null)
            {
                go = Instantiate(part.model, _head, false);
                go.name = (hair ? "Cabelo_" : "Barba_") + part.name;
                StripPhysics(go);

                // Ajustes em metros/escala do mundo, mesmo que o osso tenha escala diferente de 1.
                float boneScale = Mathf.Max(_head.lossyScale.x, 0.0001f);
                bool female = body == BodyType.Feminino;
                Vector3 offset = part.offset + (female ? part.femaleOffset : Vector3.zero);
                float scale = part.scale * (female ? part.femaleScale : 1f);
                go.transform.localPosition = offset / boneScale;
                go.transform.localRotation = Quaternion.Euler(part.rotation);
                go.transform.localScale = Vector3.one * (scale / boneScale);

                // Material branco: a cor do cabelo/barba é pintada por código.
                Material white = PlaceholderMaterial();
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++)
                        mats[i] = white;
                    r.sharedMaterials = mats;
                }
            }
            else
            {
                go = new GameObject((hair ? "Cabelo_Provisorio_" : "Barba_Provisoria_") + style);
                go.transform.SetParent(_head, false);
                if (_headIsBone)
                {
                    // O osso pode ter escala (FBX em centímetros); as peças são medidas em metros.
                    float boneScale = Mathf.Max(_head.lossyScale.x, 0.0001f);
                    go.transform.localScale = Vector3.one / boneScale;
                    go.transform.localPosition = (catalog != null ? catalog.modelHeadCenter : Vector3.zero) / boneScale;
                }
                if (hair)
                    BuildPlaceholderHair(go.transform, style);
                else
                    BuildPlaceholderBeard(go.transform, style);
            }

            renderers.AddRange(go.GetComponentsInChildren<Renderer>());
            return go;
        }

        private void BuildPlaceholderHair(Transform t, int style)
        {
            Color c = Color.white; // a cor vem do Paint
            // Base comum: "boné" de cabelo + nuca.
            if (style != 3)
            {
                Block(t, "Topo", new Vector3(0f, 0.115f, -0.01f), new Vector3(0.26f, 0.07f, 0.285f), c);
                Block(t, "Nuca", new Vector3(0f, 0.03f, -0.125f), new Vector3(0.26f, 0.17f, 0.05f), c);
                Block(t, "Lado_E", new Vector3(-0.125f, 0.06f, -0.03f), new Vector3(0.025f, 0.1f, 0.2f), c);
                Block(t, "Lado_D", new Vector3(0.125f, 0.06f, -0.03f), new Vector3(0.025f, 0.1f, 0.2f), c);
            }

            switch (style)
            {
                case 2: // Topete
                    Block(t, "Topete", new Vector3(0f, 0.175f, 0.07f), new Vector3(0.2f, 0.07f, 0.13f), c);
                    break;
                case 3: // Moicano
                    Block(t, "Crista", new Vector3(0f, 0.17f, -0.01f), new Vector3(0.06f, 0.1f, 0.3f), c);
                    Block(t, "Crista_Nuca", new Vector3(0f, 0.06f, -0.14f), new Vector3(0.06f, 0.16f, 0.04f), c);
                    break;
                case 4: // Longo
                    Block(t, "Cabelo_Costas", new Vector3(0f, -0.1f, -0.135f), new Vector3(0.27f, 0.36f, 0.05f), c);
                    Block(t, "Mecha_E", new Vector3(-0.13f, -0.04f, -0.02f), new Vector3(0.03f, 0.25f, 0.2f), c);
                    Block(t, "Mecha_D", new Vector3(0.13f, -0.04f, -0.02f), new Vector3(0.03f, 0.25f, 0.2f), c);
                    break;
                case 5: // Coque
                    Block(t, "Coque", new Vector3(0f, 0.15f, -0.13f), new Vector3(0.11f, 0.11f, 0.11f), c);
                    break;
            }
        }

        private void BuildPlaceholderBeard(Transform t, int style)
        {
            Color c = Color.white;
            bool mustache = style == 1 || style == 2 || style == 4 || style == 5;
            if (mustache)
                Block(t, "Bigode", new Vector3(0f, -0.055f, 0.137f), new Vector3(0.12f, 0.025f, 0.02f), c);

            switch (style)
            {
                case 2: // Cavanhaque
                    Block(t, "Queixo", new Vector3(0f, -0.115f, 0.125f), new Vector3(0.08f, 0.06f, 0.04f), c);
                    break;
                case 3: // Por fazer (camada fina no rosto)
                    Block(t, "Rosto", new Vector3(0f, -0.09f, 0.06f), new Vector3(0.245f, 0.09f, 0.15f), c);
                    break;
                case 4: // Cheia
                    Block(t, "Rosto", new Vector3(0f, -0.1f, 0.06f), new Vector3(0.25f, 0.12f, 0.16f), c);
                    break;
                case 5: // Lenhador (cheia e comprida)
                    Block(t, "Rosto", new Vector3(0f, -0.1f, 0.06f), new Vector3(0.25f, 0.12f, 0.16f), c);
                    Block(t, "Ponta", new Vector3(0f, -0.2f, 0.1f), new Vector3(0.2f, 0.14f, 0.08f), c);
                    break;
            }
        }

        // ------------------------------------------------------------------ Cores

        private void Paint(CharacterAppearance a)
        {
            _block ??= new MaterialPropertyBlock();
            Color skin = AppearancePalette.Skin(a.skinColor);
            Color hair = AppearancePalette.Hair(a.hairColor);

            if (_skinTextures != null)
            {
                // Pele e roupa na mesma textura (Meshy): troca a textura inteira pela versão com o tom escolhido.
                Texture2D tex = _skinTextures[Mathf.Clamp(a.skinColor, 0, _skinTextures.Length - 1)];
                if (tex != null)
                {
                    foreach (Renderer r in _bodyRenderers)
                    {
                        if (r == null)
                            continue;
                        r.GetPropertyBlock(_block);
                        _block.SetTexture(BaseMapId, tex);
                        _block.SetTexture(MainTexId, tex);
                        r.SetPropertyBlock(_block);
                    }
                }
            }
            foreach ((Renderer r, int index) in _skin)
                SetColor(r, index, skin);
            foreach (Renderer r in _hairRenderers)
                SetColor(r, -1, hair);
            foreach (Renderer r in _beardRenderers)
                SetColor(r, -1, hair);
        }

        private void SetColor(Renderer r, int materialIndex, Color color)
        {
            if (r == null)
                return;
            if (materialIndex < 0)
            {
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColorId, color);
                _block.SetColor(ColorId, color);
                r.SetPropertyBlock(_block);
            }
            else
            {
                r.GetPropertyBlock(_block, materialIndex);
                _block.SetColor(BaseColorId, color);
                _block.SetColor(ColorId, color);
                r.SetPropertyBlock(_block, materialIndex);
            }
        }

        // ------------------------------------------------------------------ Utilidades

        private static Mesh _cube;

        private Renderer Block(Transform parent, string name, Vector3 pos, Vector3 size, Color color)
        {
            Block(parent, name, pos, size, color, out Renderer r);
            return r;
        }

        private void Block(Transform parent, string name, Vector3 pos, Vector3 size, Color color, out Renderer renderer)
        {
            if (_cube == null)
                _cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");

            GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<MeshFilter>().sharedMesh = _cube;
            renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = PlaceholderMaterial();

            _block ??= new MaterialPropertyBlock();
            if (color != Color.white)
                SetColor(renderer, -1, color);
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

        public static bool IsSkinMaterial(string materialName, string[] skinNames)
        {
            if (string.IsNullOrEmpty(materialName) || skinNames == null)
                return false;
            foreach (string n in skinNames)
            {
                if (!string.IsNullOrEmpty(n) && materialName.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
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
