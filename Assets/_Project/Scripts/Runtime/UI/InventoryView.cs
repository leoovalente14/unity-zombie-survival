using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Building;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Player;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;
using ZombieSurvival.World;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela do inventário (apresentação pura): desenha a cópia local do inventário e transforma
    /// cliques/arrastos em PEDIDOS ao servidor (PlayerInventory / PlayerLooting). Não muda nada sozinha.
    ///
    /// Tab ou I abre/fecha | arrastar move | R gira enquanto arrasta | clique direito usa/segura/veste
    /// soltar em item igual junta a pilha | soltar fora da janela larga no chão.
    /// Embaixo fica a hotbar: arrastar um item até ela, ou apertar 1 a 6 com o mouse em cima dele, cria o atalho.
    /// À esquerda ficam o personagem em 3D (arrastar em cima gira), as roupas, a mochila e a arma na mão.
    /// À direita fica o painel de loot: aba "Chão" (itens no chão/mesas por perto) ou o armário aberto com E,
    /// cujos itens aparecem como "?" até serem identificados.
    /// Os ícones no alto trocam de tela: mochila = inventário, martelo = fabricar (CraftingView, tecla O), estrela = nível (ProgressionView).
    /// Nas outras telas, o painel do meio e a hotbar continuam iguais; só os dos lados mudam.
    /// A tela é criada por código para ficar fácil de ajustar no protótipo.
    /// </summary>
    public sealed class InventoryView : MonoBehaviour
    {
        // Medidas em unidades de tela (referência 1920x1080), iguais às do esboço aprovado.
        private const float cellSize = 60f;
        internal const float Top = 44f;      // onde os painéis começam (acima ficam as abas)
        internal const float PanelH = 820f;
        internal const float PanelW = 470f;
        internal const float LootW = 620f;
        private const float InvX = 500f;
        internal const float LootX = 1000f;
        internal const float Pad = 24f;
        private const float NavH = 58f;
        private const float SlotLabel = 26f; // faixa do nome embaixo dos espaços de roupa/mochila/mão
        private const float HotbarSize = 72f;
        private const float HotbarGap = 8f;
        private static readonly Vector2 WindowSize = new Vector2(LootX + LootW, Top + PanelH);

        internal static readonly Color GlassColor = new Color(0.045f, 0.055f, 0.06f, 0.78f);
        internal static readonly Color BorderColor = new Color(0.84f, 0.88f, 0.86f, 0.28f);
        private static readonly Color CellColor = new Color(0.03f, 0.04f, 0.045f, 0.42f);
        internal static readonly Color SlotColor = new Color(0.03f, 0.04f, 0.045f, 0.5f);
        internal static readonly Color LineColor = new Color(0.86f, 0.9f, 0.88f, 0.16f);
        internal static readonly Color Accent = new Color(0.95f, 0.71f, 0.2f);
        private static readonly Color EquipColor = new Color(0.36f, 0.95f, 0.38f);
        internal static readonly Color DarkText = new Color(0.11f, 0.11f, 0.11f);
        internal static readonly Color SoftText = new Color(0.8f, 0.84f, 0.82f);
        private static readonly Color HiddenColor = new Color(0.27f, 0.3f, 0.31f, 0.85f);
        private static readonly Color SearchingColor = new Color(0.36f, 0.34f, 0.25f, 0.9f);

        /// <summary>Na ordem dos ícones do alto.</summary>
        private enum Screen
        {
            Inventario,
            Fabricar,
            Nivel,
        }

        private struct GridArea
        {
            public ContainerId Container;
            public Vector2 Origin; // canto superior esquerdo, em pixels (x direita, y baixo)
            public int Width;
            public int Height;
            public RectTransform Root;
        }

        private struct ItemView
        {
            public int Uid;
            public ContainerId Container;
            public Rect Area; // em pixels da janela (x direita, y baixo)
            // Itens do painel de loot (armário/chão)
            public bool Loot;
            public bool Hidden;
            public string ItemId;
            public int Count;
            public float Wear;
            public bool Rotated;
            /// <summary>Espaço da hotbar, de 1 a 6 (0 = não é da hotbar). Nele, Uid 0 = o item acabou.</summary>
            public int Hotbar;
        }

        /// <summary>Botão ou aba clicável.</summary>
        private sealed class ClickArea
        {
            public Rect Area; // em pixels da janela
            public Image Image;
            public Text Label;
            public Color Color;
            public System.Action Action;
            /// <summary>Falso também quando a tela inteira do botão está escondida.</summary>
            public bool Visible => Image.gameObject.activeInHierarchy;
        }

        /// <summary>Ícone do alto que troca de tela. O nome só aparece na tela aberta.</summary>
        private sealed class NavTab
        {
            public ClickArea Button;
            public Image Icon;
            public string Title;
            public float OpenWidth; // com o nome aparecendo
        }

        /// <summary>Barra de peso (uma em cada tela).</summary>
        private sealed class WeightBar
        {
            public Text Amount;
            public Text Level;
            public Image Fill;
        }

        /// <summary>Contorno verde de um espaço do personagem, ligado enquanto se arrasta um item que pode ir nele.</summary>
        private sealed class SlotMark
        {
            public RectTransform Box;
            public GameObject Outline;
        }

        private RectTransform _window;
        private GameObject _root;
        private RectTransform _page;          // personagem + loot: some na tela de fabricar
        private Transform _buildParent;       // onde as peças estão sendo criadas
        private CraftingView _crafting;
        private ProgressionView _progression;
        private Screen _screen;
        private Text _help;
        private readonly NavTab[] _nav = new NavTab[3];
        private readonly WeightBar[] _weights = new WeightBar[3];
        private Text _messageText;
        private RectTransform _tooltipBox;
        private Text _tooltip;
        private Text _backpackGridTitle;
        private Text _backpackGridSize;
        private RectTransform _handBox;
        private Rect _characterArea;
        private bool _rotatingCharacter;
        private CharacterPreview _preview;
        private BackgroundBlur _blur;
        private Text _clockText;
        private Text _healthText;
        private Text _hungerText;
        private Text _thirstText;
        private Text _bodyText;
        private Text _feltText;
        private Text _problemsText;
        private readonly System.Text.StringBuilder _problems = new System.Text.StringBuilder();
        private Image _hoverFrame;
        private Image _dropMark;
        private readonly List<SlotMark> _slotMarks = new List<SlotMark>();
        private Image _ghostIcon;
        private readonly List<ClickArea> _buttons = new List<ClickArea>();
        private ClickArea _tabContainer;
        private ClickArea _tabGround;
        private ClickArea _takeAll;
        /// <summary>Nome do armário aberto (null = nenhum por perto). Mantém a aba dele enquanto olha o chão.</summary>
        private string _containerTitle;
        private RectTransform _slotBox;
        private Text _clothingTitle;
        private readonly RectTransform[] _clothingBoxes = new RectTransform[InventoryModel.ClothingSlots.Length];
        private readonly RectTransform[] _hotbarBoxes = new RectTransform[InventoryModel.MaxHotbarSlots];
        private RectTransform _itemsLayer;
        private Image _ghost;
        private Text _ghostLabel;

        private GridArea _pockets;
        private GridArea _backpack;
        private readonly List<ItemView> _views = new List<ItemView>();
        private readonly List<GameObject> _spawned = new List<GameObject>();

        // Painel de loot
        private Text _lootTitle;
        private Text _lootHint;
        private Text _lootCount;
        private RectTransform _lootGridRoot;
        private Vector2 _lootOrigin;
        private int _lootW;
        private int _lootH;
        private Image _searchFill;
        private float _searchFillWidth;

        private PlayerInventory _inventory;
        private PlayerLooting _looting;
        private bool _open;
        private float _messageTimer;
        private bool _dirty;

        // Arrasto
        private bool _dragging;
        private bool _dragFromLoot;
        private int _dragHotbar; // espaço de 1 a 6 de onde o atalho saiu (0 = é o item mesmo)
        private int _dragUid;
        private ContainerId _dragFrom;
        private ItemDefinition _dragDef;
        private bool _dragRotated;

        public bool IsOpen => _open;

        /// <summary>A tela de fabricar (existe sempre, mesmo escondida).</summary>
        public CraftingView Crafting => _crafting;

        /// <summary>Abre direto na tela de fabricar, igual à tecla O.</summary>
        public void OpenCrafting() => OpenScreen(Screen.Fabricar);

        /// <summary>Usou uma bancada (E): abre o Fabricar com as receitas dela.</summary>
        private void OnBenchOpened(BenchKind kind)
        {
            OpenCrafting();
            _crafting.ShowBench(kind);
        }

        private void OnLearned(RecipeDefinition recipe) => ShowMessage($"<color=#b3ffb3>Aprendeu a fazer: {recipe.Title}</color>");

        /// <summary>Abre direto na tela de nível.</summary>
        public void OpenProgression() => OpenScreen(Screen.Nivel);

        private void OpenScreen(Screen screen)
        {
            if (_open)
                ShowPage(screen);
            else
                SetOpen(true, screen: screen);
        }

        /// <summary>Abre pela aba Chão, igual ao Tab.</summary>
        public void Open() => SetOpen(true);

        public void Close() => SetOpen(false);

        private void Awake()
        {
            BuildStaticUi();
            _root.SetActive(false);
            PlayerBleeding.Notice += OnBleedingNotice;
            PlayerCrafting.BenchOpened += OnBenchOpened;
            PlayerCrafting.Learned += OnLearned;
            PlayerBuilding.PlacingStarted += Close;
        }

        private void OnDestroy()
        {
            PlayerBleeding.Notice -= OnBleedingNotice;
            PlayerCrafting.BenchOpened -= OnBenchOpened;
            PlayerCrafting.Learned -= OnLearned;
            PlayerBuilding.PlacingStarted -= Close;
            Bind(null);
            BindLooting(null);
        }

        private void Update()
        {
            if (_inventory != PlayerInventory.Local)
                Bind(PlayerInventory.Local);
            if (_looting != PlayerLooting.Local)
                BindLooting(PlayerLooting.Local);

            Keyboard kb = Keyboard.current;
            bool dead = _inventory != null && _inventory.TryGetComponent(out PlayerVitals v) && v.IsDead;

            if (kb != null && _inventory != null && !dead && (kb.tabKey.wasPressedThisFrame || kb.iKey.wasPressedThisFrame))
                SetOpen(!_open);
            else if (kb != null && _inventory != null && !dead && kb.oKey.wasPressedThisFrame)
            {
                if (_open && _screen == Screen.Fabricar)
                    SetOpen(false);
                else
                    OpenCrafting();
            }
            else if (_open && (dead || _inventory == null || (kb != null && kb.escapeKey.wasPressedThisFrame)))
                SetOpen(false);

            if (_messageTimer > 0f)
            {
                _messageTimer -= Time.deltaTime;
                if (_messageTimer <= 0f)
                    _messageText.text = string.Empty;
            }

            if (!_open)
                return;

            if (_dirty)
                Redraw();

            UpdateWeight();
            UpdateStats();
            UpdateSearchBar();
            HandleMouse(kb);
            UpdateButtons();
        }

        // ------------------------------------------------------------------ Abrir / fechar

        private void Bind(PlayerInventory inventory)
        {
            if (_inventory != null)
            {
                _inventory.Changed -= OnChanged;
                _inventory.ActionFailed -= OnFailed;
            }
            _inventory = inventory;
            if (_inventory != null)
            {
                _inventory.Changed += OnChanged;
                _inventory.ActionFailed += OnFailed;
                _dirty = true;
            }
        }

        private void BindLooting(PlayerLooting looting)
        {
            if (_looting != null)
            {
                _looting.Changed -= OnLootChanged;
                _looting.ContainerOpened -= OnContainerOpened;
                _looting.ActionFailed -= OnFailed;
            }
            _looting = looting;
            if (_looting != null)
            {
                _looting.Changed += OnLootChanged;
                _looting.ContainerOpened += OnContainerOpened;
                _looting.ActionFailed += OnFailed;
                _dirty = true;
            }
        }

        /// <param name="requestGround">Ao abrir pelo Tab, pede ao servidor a aba "Chão".</param>
        /// <param name="screen">Qual das telas abrir.</param>
        private void SetOpen(bool open, bool requestGround = true, Screen screen = Screen.Inventario)
        {
            bool changed = _open != open;
            _open = open;
            _root.SetActive(open);
            _blur.enabled = open;
            SetHudTextsVisible(!open);
            ShowPage(open ? screen : Screen.Inventario);
            if (PlayerCameraRig.Instance != null)
                PlayerCameraRig.Instance.SetMenuOpen(open);

            if (changed && _looting != null)
            {
                if (open && requestGround)
                    _looting.RequestOpenGround();
                else if (!open)
                    _looting.RequestClose();
            }

            if (open)
                Redraw();
        }

        /// <summary>Troca de tela. Sair da tela de fabricar cancela o que estiver sendo feito.</summary>
        private void ShowPage(Screen screen)
        {
            CancelDrag();
            _rotatingCharacter = false;
            _screen = screen;
            _page.gameObject.SetActive(screen == Screen.Inventario);
            _crafting.SetVisible(screen == Screen.Fabricar);
            _progression.SetVisible(screen == Screen.Nivel);
            if (_open && screen == Screen.Inventario)
                _preview.Show(_inventory);
            else
                _preview.Hide();

            float x = 0f;
            for (int i = 0; i < _nav.Length; i++)
            {
                NavTab tab = _nav[i];
                bool active = i == (int)screen;
                SetTab(tab.Button, active);
                tab.Icon.color = tab.Button.Label.color;
                tab.Button.Label.text = active ? tab.Title : string.Empty;
                float width = active ? tab.OpenWidth : 68f;
                tab.Button.Area = new Rect(x, Top - NavH, width, NavH);
                tab.Button.Image.rectTransform.anchoredPosition = new Vector2(x, NavH - Top);
                tab.Button.Image.rectTransform.sizeDelta = new Vector2(width, NavH + 4f); // a ponta fica atrás do painel
                x += width + 8f;
            }
            _help.text = screen == Screen.Nivel
                ? "Clique no +: usar um ponto     |     Mochila no alto: voltar ao inventário     |     Tab: fechar"
                : screen == Screen.Fabricar
                ? "Clique: escolher a receita     |     Mochila no alto: voltar ao inventário     |     O ou Tab: fechar (cancela)"
                : "Arrastar: mover     |     R: girar     |     Ctrl + clique: passar para o outro lado     |     1 a 6: pôr na hotbar     |     O: fabricar     |     Tab: fechar";
            _dirty = true;
        }

        /// <summary>Textos do jogo que ficariam cortados atrás dos painéis (temperatura, doenças, avisos, ajuda de teste).</summary>
        private void SetHudTextsVisible(bool visible)
        {
            Transform canvas = transform.parent;
            if (canvas == null)
                return;
            foreach (Transform t in canvas)
            {
                if (t.name != "Ajuda_Atalhos" && t.GetComponent<TemperatureHud>() == null && t.GetComponent<DiseaseHud>() == null && t.GetComponent<BleedingHud>() == null && t.GetComponent<NoticeHud>() == null)
                    continue;
                if (!t.TryGetComponent(out CanvasGroup group))
                    group = t.gameObject.AddComponent<CanvasGroup>();
                group.alpha = visible ? 1f : 0f;
            }
        }

        private void OnChanged() => _dirty = true;

        private void OnLootChanged()
        {
            _dirty = true;
            LootSourceKind kind = _looting.Current.Kind;
            if (kind == LootSourceKind.Container)
                _containerTitle = string.IsNullOrEmpty(_looting.Current.Title) ? "Armário" : _looting.Current.Title;
            else if (kind == LootSourceKind.None)
            {
                _containerTitle = null;
                // Saiu de perto do armário com o inventário aberto: volta para a aba Chão.
                if (_open)
                    _looting.RequestOpenGround();
            }
            if (_dragging && _dragFromLoot && !LootItemExists(_dragUid))
                CancelDrag();
        }

        private void OnContainerOpened()
        {
            if (!_open)
                SetOpen(true, requestGround: false);
        }

        private void OnFailed(InventoryResult result) => ShowMessage(InventoryText.Describe(result));

        /// <summary>A bandagem é usada com o inventário aberto, e a HUD fica escondida: mostra o aviso aqui.</summary>
        private static bool Knows(RecipeDefinition recipe) => PlayerCrafting.Local != null && PlayerCrafting.Local.Context.Knows(recipe);

        private void OnBleedingNotice(string message, bool good)
        {
            if (_open)
                ShowMessage(good ? $"<color=#b3ffb3>{message}</color>" : message);
        }

        private void ShowMessage(string text)
        {
            _messageText.text = text;
            _messageTimer = 2.5f;
        }

        // ------------------------------------------------------------------ Montagem da tela

        private void BuildStaticUi()
        {
            RectTransform self = (RectTransform)transform;
            _root = new GameObject("Inventario", typeof(RectTransform));
            _root.transform.SetParent(self, false);
            UiFactory.Stretch((RectTransform)_root.transform);
            _blur = gameObject.AddComponent<BackgroundBlur>();
            _blur.enabled = false;
            _blur.AddFullScreen(transform.parent != null ? transform.parent : transform);

            // Escurece um pouco o jogo em volta.
            Image dim = UiFactory.Image("Fundo", _root.transform, Vector2.zero, Vector2.zero, new Color(0.04f, 0.055f, 0.055f, 0.2f));
            UiFactory.Stretch(dim.rectTransform);

            _window = UiFactory.Rect("Janela", _root.transform, Vector2.zero, WindowSize);
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.anchoredPosition = new Vector2(-WindowSize.x * 0.5f, WindowSize.y * 0.5f + 42f);

            _buildParent = _window;
            _nav[0] = BuildNavTab("INVENTÁRIO", "mochila", 210f, Screen.Inventario);
            _nav[1] = BuildNavTab("FABRICAR", "martelo", 190f, Screen.Fabricar);
            _nav[2] = BuildNavTab("NÍVEL", "estrela", 150f, Screen.Nivel);

            _page = UiFactory.Rect("Tela_Inventario", _window, Vector2.zero, WindowSize);
            _buildParent = _page;
            BuildCharacterPanel();
            BuildLootPanel();

            _buildParent = _window;
            BuildInventoryPanel();

            _crafting = CraftingView.Create(_window, WindowSize, _blur);
            _crafting.SelectionChanged += OnChanged;
            _buildParent = _crafting.transform;
            _weights[1] = BuildWeight(InvX + Pad, Top + 710f);
            Label("<color=#f2b533>Em amarelo:</color> o que a receita escolhida usa", InvX + Pad, Top + 642f, PanelW - Pad * 2f, 16, TextAnchor.UpperLeft, SoftText);

            _progression = ProgressionView.Create(_window, WindowSize, _blur);
            _buildParent = _progression.transform;
            _weights[2] = BuildWeight(InvX + Pad, Top + 710f);

            _buildParent = _window;
            BuildHotbar();

            _itemsLayer = UiFactory.Rect("Itens", _window, Vector2.zero, WindowSize);
            _hoverFrame = UiShapes.Outline("Destaque", _window, Vector2.zero, Vector2.one, Accent);
            _hoverFrame.enabled = false;
            BuildSlotMark(_handBox);
            BuildSlotMark(_slotBox);
            foreach (RectTransform box in _clothingBoxes)
                BuildSlotMark(box);
            foreach (RectTransform box in _hotbarBoxes)
                BuildSlotMark(box);
            _dropMark = UiShapes.Fill("Destino", _window, Vector2.zero, Vector2.one, Color.white);
            _dropMark.enabled = false;

            _help = UiFactory.Text("Ajuda", _root.transform, Vector2.zero, Vector2.zero, 17, TextAnchor.MiddleCenter);
            UiFactory.Anchor(_help.rectTransform, new Vector2(0.5f, 0f), new Vector2(1400f, 28f), new Vector2(0f, 30f));

            // Acima dos painéis, entre os ícones de tela e as abas do loot.
            _messageText = UiFactory.Text("Mensagem", _window, new Vector2(375f, 5f), new Vector2(InvX + PanelW - 375f, 34f), 22, TextAnchor.MiddleCenter, new Color(1f, 0.55f, 0.45f));

            Image tip = UiShapes.Fill("Dica", _root.transform, Vector2.zero, new Vector2(330f, 100f), new Color(0.06f, 0.07f, 0.08f, 0.94f), 6);
            _tooltipBox = tip.rectTransform;
            _tooltipBox.anchorMin = _tooltipBox.anchorMax = new Vector2(0.5f, 0.5f);
            UiFactory.Stretch(UiShapes.Outline("Contorno", tip.transform, Vector2.zero, Vector2.one, Accent, 6).rectTransform);
            _tooltip = UiFactory.Text("Texto", tip.transform, new Vector2(14f, 11f), new Vector2(302f, 80f), 16, TextAnchor.UpperLeft);
            _tooltip.lineSpacing = 1.12f;
            _tooltipBox.gameObject.SetActive(false);

            _ghost = UiShapes.Fill("Arrastando", _root.transform, Vector2.zero, Vector2.one, Color.white);
            _ghostIcon = UiFactory.Image("Icone", _ghost.transform, Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.9f));
            _ghostIcon.preserveAspect = true;
            _ghostLabel = UiFactory.Text("Texto", _ghost.transform, new Vector2(5f, 4f), Vector2.one, 12, TextAnchor.UpperLeft);
            _ghost.gameObject.SetActive(false);
        }

        /// <summary>Painel de vidro fosco com título.</summary>
        private void BuildPanel(string panelName, float x, float width, string title, out Text titleText)
        {
            Vector2 pos = new Vector2(x, Top), size = new Vector2(width, PanelH);
            BuildGlass(_blur, _buildParent, panelName, pos, size);
            titleText = Label(title, x + Pad, Top + 22f, width - Pad * 2f, 25, TextAnchor.UpperLeft, Color.white);
            titleText.fontStyle = FontStyle.Bold;
        }

        internal static void BuildGlass(BackgroundBlur blur, Transform parent, string panelName, Vector2 pos, Vector2 size)
        {
            RectTransform glass = blur.AddPanel(panelName, parent, pos, size, 9);
            UiFactory.Stretch(UiFactory.Image("Cor", glass, Vector2.zero, Vector2.one, GlassColor).rectTransform);
            UiShapes.Outline(panelName + "_Contorno", parent, pos, size, BorderColor, 9);
        }

        private NavTab BuildNavTab(string title, string icon, float openWidth, Screen screen)
        {
            NavTab tab = new NavTab
            {
                Title = title,
                OpenWidth = openWidth,
                Button = AddButton(string.Empty, new Rect(0f, Top - NavH, 68f, NavH), Accent, DarkText, () => ShowPage(screen)),
            };
            tab.Button.Image.name = "Tela_" + title;
            RectTransform label = tab.Button.Label.rectTransform;
            label.anchoredPosition = new Vector2(64f, 0f);
            label.sizeDelta = new Vector2(200f, NavH);
            tab.Button.Label.alignment = TextAnchor.MiddleLeft;
            tab.Button.Label.fontSize = 19;
            tab.Icon = UiFactory.Image("Icone", tab.Button.Image.transform, new Vector2(16f, 11f), Vector2.one * 36f, Color.white);
            tab.Icon.sprite = Resources.Load<Sprite>("IconesTela/" + icon);
            return tab;
        }

        private WeightBar BuildWeight(float x, float y)
        {
            float w = PanelW - Pad * 2f;
            WeightBar bar = new WeightBar();
            Label("Peso", x, y - 28f, w, 18, TextAnchor.UpperLeft, Color.white);
            bar.Amount = Label(string.Empty, x, y - 28f, w, 17, TextAnchor.UpperRight, SoftText);
            UiShapes.Fill("Barra_Peso_Fundo", _buildParent, new Vector2(x, y), new Vector2(w, 16f), new Color(0f, 0f, 0f, 0.6f), 4);
            bar.Fill = UiShapes.Fill("Barra_Peso", _buildParent, new Vector2(x, y), new Vector2(w, 16f), Color.white, 4);
            bar.Level = Label(string.Empty, x, y + 19f, w, 14, TextAnchor.UpperLeft, Color.white);
            return bar;
        }

        private Text Label(string text, float x, float y, float width, int size, TextAnchor anchor, Color color)
        {
            Text t = UiFactory.Text("Texto", _buildParent, new Vector2(x, y), new Vector2(width, size + 8f), size, anchor, color);
            t.text = text;
            return t;
        }

        /// <summary>"Vida      86" numa coluna estreita. Devolve o texto do valor.</summary>
        private Text BuildStat(string name, float x, float y)
        {
            Label(name, x, y, 110f, 15, TextAnchor.UpperLeft, SoftText);
            return Label(string.Empty, x, y, 110f, 15, TextAnchor.UpperRight, Color.white);
        }

        private RectTransform BuildSlot(string label, float x, float y, float w, float h)
        {
            Image box = UiShapes.Fill("Espaco_" + label, _buildParent, new Vector2(x, y), new Vector2(w, h), SlotColor, 6);
            UiFactory.Stretch(UiShapes.Outline("Contorno", box.transform, Vector2.zero, Vector2.one, LineColor, 6).rectTransform);
            UiFactory.Text("Nome", box.transform, new Vector2(0f, h - SlotLabel + 2f), new Vector2(w, 20f), 15, TextAnchor.MiddleCenter, SoftText).text = label;
            return box.rectTransform;
        }

        /// <summary>Fica por cima dos itens, para aparecer também quando o espaço já está ocupado.</summary>
        private void BuildSlotMark(RectTransform box)
        {
            Rect r = BoxRect(box);
            GameObject root = UiFactory.Rect("Pode_Equipar", _window, r.position, r.size).gameObject;
            UiShapes.Fill("Brilho", root.transform, Vector2.zero, r.size, new Color(EquipColor.r, EquipColor.g, EquipColor.b, 0.1f), 6);
            UiShapes.Outline("Contorno", root.transform, Vector2.zero, r.size, EquipColor, 6);
            UiShapes.Outline("Contorno_Dentro", root.transform, Vector2.one * 1.5f, r.size - Vector2.one * 3f, EquipColor, 5);
            root.SetActive(false);
            _slotMarks.Add(new SlotMark { Box = box, Outline = root });
        }

        private void BuildCharacterPanel()
        {
            BuildPanel("Painel_Personagem", 0f, PanelW, "PERSONAGEM", out _);

            // O personagem vai antes dos espaços, para ficar atrás deles se for largo.
            _characterArea = new Rect(110f, Top + 70f, 250f, 600f);
            RawImage raw = UiFactory.Rect("Personagem_3D", _buildParent, _characterArea.position, _characterArea.size).gameObject.AddComponent<RawImage>();
            raw.raycastTarget = false;
            _preview = gameObject.AddComponent<CharacterPreview>();
            _preview.Setup(raw);

            float left = Pad, right = PanelW - Pad - 110f, y = Top + 82f;
            // Roupas (Sistema 10), na mesma ordem de InventoryModel.ClothingSlots: cabeça, tronco, cintura, pernas e pés
            // à esquerda; mãos à direita, entre a mochila e a arma.
            float[] tops = { y, y + 90f, y + 198f, y + 274f, y + 384f, y + 150f };
            float[] heights = { 80f, 98f, 66f, 100f, 76f, 80f };
            for (int i = 0; i < _clothingBoxes.Length; i++)
                _clothingBoxes[i] = BuildSlot(InventoryText.SlotName(InventoryModel.ClothingSlots[i]), InventoryModel.ClothingSlots[i] == ClothingSlot.Maos ? right : left, tops[i], 110f, heights[i]);
            _slotBox = BuildSlot("Mochila", right, y, 110f, 140f);
            _handBox = BuildSlot("Na mão", right, y + 240f, 110f, 220f);

            // Os números exatos do que a HUD mostra só com ícones.
            _clockText = Label(string.Empty, left, Top + 26f, PanelW - Pad * 2f, 17, TextAnchor.UpperRight, SoftText);
            float statsY = y + 476f;
            _healthText = BuildStat("Vida", left, statsY);
            _hungerText = BuildStat("Fome", left, statsY + 24f);
            _thirstText = BuildStat("Sede", left, statsY + 48f);
            _bodyText = BuildStat("Corpo", right, statsY);
            _feltText = BuildStat("Sensação", right, statsY + 24f);

            float w = PanelW - Pad * 2f, barY = Top + PanelH - 86f;
            _problemsText = Label(string.Empty, left, barY - 66f, w, 14, TextAnchor.UpperCenter, Color.white);
            _weights[0] = BuildWeight(left, barY);
            Label("Agasalho", left, barY + 43f, w, 18, TextAnchor.UpperLeft, Color.white);
            _clothingTitle = Label(string.Empty, left, barY + 43f, w, 17, TextAnchor.UpperRight, SoftText);
        }

        private void BuildInventoryPanel()
        {
            BuildPanel("Painel_Inventario", InvX, PanelW, "INVENTÁRIO", out _);
            float x = InvX + Pad, w = PanelW - Pad * 2f;
            Label("Bolsos", x, Top + 64f, w, 17, TextAnchor.UpperLeft, SoftText);
            _pockets = new GridArea { Container = ContainerId.Pockets, Origin = new Vector2(x, Top + 92f) };
            _backpackGridTitle = Label(string.Empty, x, Top + 236f, w, 17, TextAnchor.UpperLeft, SoftText);
            _backpackGridSize = Label(string.Empty, x, Top + 236f, w, 15, TextAnchor.UpperRight, SoftText);
            _backpack = new GridArea { Container = ContainerId.Backpack, Origin = new Vector2(x, Top + 266f) };
            AddButton("Organizar", new Rect(x, Top + PanelH - 24f - 42f, 128f, 42f), Accent, DarkText, () => _inventory.RequestSort());
        }

        /// <summary>Sempre os 6 espaços; os que o cinto ainda não liberou ficam apagados.</summary>
        private void BuildHotbar()
        {
            float total = _hotbarBoxes.Length * HotbarSize + (_hotbarBoxes.Length - 1) * HotbarGap;
            float x = (WindowSize.x - total) * 0.5f, y = WindowSize.y + 16f;
            for (int i = 0; i < _hotbarBoxes.Length; i++)
            {
                Vector2 pos = new Vector2(x + i * (HotbarSize + HotbarGap), y);
                Image box = UiShapes.Fill($"Hotbar_{i + 1}", _window, pos, Vector2.one * HotbarSize, GlassColor, 6);
                UiFactory.Stretch(UiShapes.Outline("Contorno", box.transform, Vector2.zero, Vector2.one, BorderColor, 6).rectTransform);
                DrawHotbarNumber(box.transform, i);
                box.gameObject.AddComponent<CanvasGroup>();
                _hotbarBoxes[i] = box.rectTransform;
            }
        }

        private static void DrawHotbarNumber(Transform parent, int slot, float inset = 0f) =>
            UiFactory.Text("Tecla", parent, new Vector2(6f - inset, 3f - inset), new Vector2(20f, 18f), 13, TextAnchor.UpperLeft).text = (slot + 1).ToString();

        private void BuildLootPanel()
        {
            float x = LootX + Pad, w = LootW - Pad * 2f;
            _tabContainer = AddButton("ARMÁRIO", new Rect(LootX, 0f, 200f, Top + 4f), Accent, DarkText, () =>
            {
                if (_looting.Current.Kind != LootSourceKind.Container)
                    _looting.RequestReopenContainer();
            });
            _tabGround = AddButton("CHÃO", new Rect(LootX + 208f, 0f, 110f, Top + 4f), Accent, DarkText, () =>
            {
                if (_looting.Current.Kind != LootSourceKind.Ground)
                    _looting.RequestOpenGround();
            });

            // Depois das abas, para elas ficarem encaixadas atrás do painel.
            BuildPanel("Painel_Loot", LootX, LootW, string.Empty, out _lootTitle);
            _lootHint = Label(string.Empty, x, Top + 64f, w, 17, TextAnchor.UpperLeft, SoftText);
            _lootCount = Label(string.Empty, x, Top + 64f, w, 16, TextAnchor.UpperRight, SoftText);
            _lootOrigin = new Vector2(x, Top + 92f);
            _lootGridRoot = UiFactory.Rect("Grade_Loot", _buildParent, _lootOrigin, Vector2.zero);
            _takeAll = AddButton("Pegar tudo", new Rect(x, Top + PanelH - 24f - 42f, 134f, 42f), Accent, DarkText, () => _looting.RequestTakeAll());
        }

        private ClickArea AddButton(string label, Rect area, Color color, Color textColor, System.Action action)
        {
            Image img = UiShapes.Fill("Botao_" + label, _buildParent, area.position, area.size, color, 6);
            Text text = UiFactory.Text("Texto", img.transform, Vector2.zero, area.size, 17, TextAnchor.MiddleCenter, textColor);
            text.fontStyle = FontStyle.Bold;
            text.text = label;
            text.GetComponent<Shadow>().enabled = false;
            ClickArea button = new ClickArea { Area = area, Image = img, Label = text, Color = color, Action = action };
            _buttons.Add(button);
            return button;
        }

        /// <summary>Clareia o botão embaixo do mouse.</summary>
        private void UpdateButtons()
        {
            Vector2? p = MouseInWindow();
            foreach (ClickArea b in _buttons)
            {
                bool hover = !_dragging && p.HasValue && b.Visible && b.Area.Contains(p.Value);
                b.Image.color = hover ? Color.Lerp(b.Color, Color.white, 0.25f) : b.Color;
            }
        }

        private Vector2? MouseInWindow()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return null;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_window, mouse.position.ReadValue(), null, out Vector2 local);
            return new Vector2(local.x, -local.y);
        }

        private static void SetVisible(ClickArea b, bool visible) => b.Image.gameObject.SetActive(visible);

        private static void SetTab(ClickArea tab, bool active)
        {
            tab.Color = active ? Accent : new Color(0.09f, 0.11f, 0.12f, 0.8f);
            tab.Label.color = active ? DarkText : SoftText;
        }

        // ------------------------------------------------------------------ Desenho

        private void Redraw()
        {
            _dirty = false;
            foreach (GameObject go in _spawned)
                Destroy(go);
            _spawned.Clear();
            _views.Clear();
            _searchFill = null;

            InventoryModel model = _inventory != null ? _inventory.Model : null;
            if (model == null)
                return;

            DrawGrid(ref _pockets, model.Pockets);

            ItemInstance backpack = model.Backpack;
            if (backpack != null)
            {
                _backpackGridTitle.text = backpack.Definition.displayName;
                _backpackGridSize.text = $"{backpack.Definition.backpackWidth} x {backpack.Definition.backpackHeight}";
                DrawGrid(ref _backpack, model.BackpackGrid);
            }
            else
            {
                _backpackGridTitle.text = _screen != Screen.Inventario ? "Sem mochila" : "Sem mochila: arraste uma para o espaço Mochila.";
                _backpackGridSize.text = string.Empty;
                _backpack.Width = 0;
                if (_backpack.Root != null)
                    _backpack.Root.gameObject.SetActive(false);
            }

            DrawHotbar(model);
            if (_screen != Screen.Inventario)
                return;

            if (backpack != null)
                DrawInBox(backpack, ContainerId.BackpackSlot, _slotBox);
            float warmth = model.ClothingWarmth;
            _clothingTitle.text = warmth > 0f ? $"+{warmth:0} °C" : "nenhum";
            for (int i = 0; i < _clothingBoxes.Length; i++)
            {
                ItemInstance c = model.GetClothing(InventoryModel.ClothingSlots[i]);
                if (c != null)
                    DrawInBox(c, ContainerId.Clothing, _clothingBoxes[i]);
            }

            if (model.HeldItem != null)
                DrawInBox(model.HeldItem, ContainerId.Hand, _handBox);

            DrawLoot();
        }

        private void DrawHotbar(InventoryModel model)
        {
            int unlocked = model.HotbarSlots;
            for (int i = 0; i < _hotbarBoxes.Length; i++)
            {
                _hotbarBoxes[i].GetComponent<CanvasGroup>().alpha = i < unlocked ? 1f : 0.35f;
                ItemDefinition def = model.GetHotbarDefinition(i);
                if (def == null)
                    continue;
                ItemInstance item = model.GetHotbarItem(i);
                Rect area = BoxRect(_hotbarBoxes[i]);
                Image img = DrawBox(def, model.CountOf(def), area, false, item != null ? item.Wear : 0f);
                DrawHotbarNumber(img.transform, i, 3f); // o item fica 3 px para dentro da caixa: assim os dois números coincidem
                if (item == null)
                    img.gameObject.AddComponent<CanvasGroup>().alpha = HotbarHud.EmptyAlpha;
                _views.Add(new ItemView { Uid = item != null ? item.Uid : 0, Area = area, Hotbar = i + 1 });
            }
        }

        /// <summary>Desenha um item preenchendo um espaço do personagem (roupa, mochila, mão).</summary>
        private void DrawInBox(ItemInstance item, ContainerId container, RectTransform box)
        {
            Vector2 slot = box.sizeDelta - new Vector2(12f, SlotLabel + 6f);
            Vector2 itemSize = slot;
            Vector2 slotPos = new Vector2(box.anchoredPosition.x + 6f, -box.anchoredPosition.y + 6f);
            Rect area = new Rect(slotPos + (slot - itemSize) * 0.5f, itemSize);
            // Item deitado (rifle) em espaço em pé: gira o ícone, senão ele fica minúsculo.
            bool turned = item.Definition.width > item.Definition.height && itemSize.y > itemSize.x;
            DrawItem(item, container, area, turned);
        }

        private void DrawGrid(ref GridArea area, InventoryGrid grid)
        {
            area.Width = grid.Width;
            area.Height = grid.Height;

            if (area.Root == null)
                area.Root = UiFactory.Rect("Grade_" + area.Container, _window, area.Origin, Vector2.zero);
            area.Root.gameObject.SetActive(true);
            PlaceBehindItems(area.Root);

            // Células (recria tudo; é barato no protótipo).
            for (int i = area.Root.childCount - 1; i >= 0; i--)
                Destroy(area.Root.GetChild(i).gameObject);
            DrawCells(area.Root, grid.Width, grid.Height);

            foreach (GridEntry e in grid.Entries)
            {
                Vector2Int s = e.Size;
                Rect r = new Rect(area.Origin.x + e.X * cellSize, area.Origin.y + e.Y * cellSize, s.x * cellSize, s.y * cellSize);
                Image img = DrawItem(e.Item, area.Container, r, e.Rotated);
                if (_screen == Screen.Fabricar && CraftingLogic.Uses(_crafting.Selected, e.Item.Definition))
                {
                    Vector2 box = r.size - new Vector2(6f, 6f);
                    UiShapes.Outline("Usado", img.transform, Vector2.zero, box, Accent);
                    UiShapes.Outline("Usado_Fora", img.transform, Vector2.one * -2f, box + Vector2.one * 4f, Accent, 7);
                }
            }
        }

        /// <summary>Deixa a grade atrás dos itens. Se já está atrás, não mexe: mover de novo a jogaria para a frente.</summary>
        private void PlaceBehindItems(RectTransform grid)
        {
            if (grid.GetSiblingIndex() > _itemsLayer.GetSiblingIndex())
                grid.SetSiblingIndex(_itemsLayer.GetSiblingIndex());
        }

        /// <summary>Fundo da grade: um retângulo só, com linhas por cima (bem menos peças do que uma por célula).</summary>
        private static void DrawCells(RectTransform root, int width, int height)
        {
            Vector2 size = new Vector2(width, height) * cellSize;
            UiFactory.Image("Fundo", root, Vector2.zero, size, CellColor);
            for (int x = 0; x <= width; x++)
                UiFactory.Image("Linha", root, new Vector2(x * cellSize - 1f, 0f), new Vector2(2f, size.y), LineColor);
            for (int y = 0; y <= height; y++)
                UiFactory.Image("Linha", root, new Vector2(0f, y * cellSize - 1f), new Vector2(size.x, 2f), LineColor);
        }

        private Image DrawItem(ItemInstance item, ContainerId container, Rect area, bool rotated)
        {
            _views.Add(new ItemView { Uid = item.Uid, Container = container, Area = area });
            return DrawBox(item.Definition, item.Count, area, rotated, item.Wear);
        }

        private Image DrawBox(ItemDefinition def, int count, Rect area, bool rotated, float wear = 0f)
        {
            Color fill = Color.Lerp(def.color, new Color(0.08f, 0.09f, 0.1f), 0.5f);
            fill.a = 0.82f;
            Vector2 size = area.size - new Vector2(6f, 6f);
            Image img = UiShapes.Fill("Item_" + def.id, _itemsLayer, area.position + new Vector2(3f, 3f), size, fill);
            _spawned.Add(img.gameObject);
            UiFactory.Stretch(UiShapes.Outline("Contorno", img.transform, Vector2.zero, Vector2.one, def.color).rectTransform);

            if (def.icon != null)
            {
                Image icon = UiFactory.Image("Icone", img.transform, Vector2.zero, Vector2.one, Color.white);
                icon.sprite = def.icon;
                icon.preserveAspect = true;
                PlaceIcon(icon.rectTransform, size - new Vector2(6f, 6f), rotated);
            }
            else
            {
                UiFactory.Text("Nome", img.transform, new Vector2(4f, 4f), size - new Vector2(6f, 8f), 11, TextAnchor.UpperLeft).text = def.Label;
            }

            if (count > 1)
            {
                Text qty = UiFactory.Text("Qtd", img.transform, new Vector2(0f, size.y - 22f), new Vector2(size.x - 5f, 20f), 15, TextAnchor.LowerRight);
                qty.fontStyle = FontStyle.Bold;
                qty.text = "x" + count;
            }
            if (def.HasDurability)
                new WearBar(img.transform, new Vector2(6f, size.y - 9f), new Vector2(size.x - 12f, 4f)).Set(def, wear);
            return img;
        }

        /// <summary>Centraliza o ícone. Girado, ele deita: largura e altura trocam antes de rodar 90 graus.</summary>
        private static void PlaceIcon(RectTransform icon, Vector2 box, bool rotated)
        {
            UiFactory.Center(icon, rotated ? new Vector2(box.y, box.x) : box);
            icon.localRotation = Quaternion.Euler(0f, 0f, rotated ? -90f : 0f);
        }

        private void DrawLoot()
        {
            for (int i = _lootGridRoot.childCount - 1; i >= 0; i--)
                Destroy(_lootGridRoot.GetChild(i).gameObject);

            LootSnapshot snap = _looting != null ? _looting.Current : default;
            bool container = snap.Kind == LootSourceKind.Container;
            SetVisible(_tabContainer, _containerTitle != null);
            SetTab(_tabContainer, container);
            SetTab(_tabGround, !container);
            if (_containerTitle != null)
                _tabContainer.Label.text = _containerTitle.ToUpperInvariant();
            // Sem armário aberto, a aba Chão ocupa o primeiro lugar.
            _tabGround.Area.x = LootX + (_containerTitle != null ? _tabContainer.Area.width + 8f : 0f);
            _tabGround.Image.rectTransform.anchoredPosition = new Vector2(_tabGround.Area.x, 0f);
            _lootCount.text = string.Empty;

            if (snap.Kind == LootSourceKind.None)
            {
                _lootW = _lootH = 0;
                _lootTitle.text = "CHÃO";
                _lootHint.text = "Olhando em volta...";
                SetVisible(_takeAll, false);
                return;
            }

            _lootW = snap.Width;
            _lootH = snap.Height;
            DrawCells(_lootGridRoot, _lootW, _lootH);

            int hidden = 0;
            ItemDatabase db = _inventory != null ? _inventory.Database : null;
            foreach (LootItemData d in snap.Items)
            {
                Rect area = new Rect(_lootOrigin.x + d.X * cellSize, _lootOrigin.y + d.Y * cellSize, d.W * cellSize, d.H * cellSize);
                if (d.Hidden)
                {
                    hidden++;
                    DrawHidden(area, d.Uid == snap.SearchingUid);
                }
                else
                {
                    ItemDefinition def = db != null ? db.Get(d.ItemId) : null;
                    if (def == null)
                        continue;
                    DrawBox(def, d.Count, area, d.Rotated, d.Wear);
                }
                _views.Add(new ItemView
                {
                    Uid = d.Uid, Area = area, Loot = true, Hidden = d.Hidden, ItemId = d.ItemId, Count = d.Count, Wear = d.Wear, Rotated = d.Rotated,
                });
            }

            SetVisible(_takeAll, snap.Items.Length > hidden);
            _lootTitle.text = container ? _containerTitle.ToUpperInvariant() : "CHÃO";
            if (container)
            {
                _lootHint.text = hidden > 0 ? "Procurando..." : snap.Items.Length == 0 ? "Vazio. Arraste itens para guardar aqui." : "Tudo identificado";
                _lootCount.text = hidden > 0 ? (hidden == 1 ? "falta 1 item" : $"faltam {hidden} itens") : string.Empty;
            }
            else
            {
                _lootHint.text = snap.Items.Length == 0 ? "Nada por perto. Arraste itens para largar aqui." : "Itens ao seu redor";
            }
        }

        private void DrawHidden(Rect area, bool searching)
        {
            Vector2 size = area.size - new Vector2(6f, 6f);
            Image img = UiShapes.Fill("Item_Escondido", _itemsLayer, area.position + new Vector2(3f, 3f), size, searching ? SearchingColor : HiddenColor);
            _spawned.Add(img.gameObject);
            Color lineColor = searching ? Accent : new Color(0.55f, 0.58f, 0.6f);
            UiFactory.Stretch(UiShapes.Outline("Contorno", img.transform, Vector2.zero, Vector2.one, lineColor).rectTransform);
            UiFactory.Text("Interrogacao", img.transform, Vector2.zero, size, 28, TextAnchor.MiddleCenter,
                searching ? Accent : new Color(0.88f, 0.9f, 0.89f)).text = "?";

            if (!searching)
                return;

            // Barra de busca no pé do item (animada em UpdateSearchBar).
            float w = size.x - 12f;
            UiFactory.Image("Barra_Fundo", img.transform, new Vector2(6f, size.y - 13f), new Vector2(w, 6f), new Color(0f, 0f, 0f, 0.6f));
            _searchFill = UiFactory.Image("Barra", img.transform, new Vector2(6f, size.y - 13f), new Vector2(0f, 6f), Accent);
            _searchFillWidth = w;
        }

        private void UpdateSearchBar()
        {
            if (_searchFill == null || _looting == null)
                return;
            LootSnapshot s = _looting.Current;
            float remaining = s.SearchRemaining - (Time.time - _looting.ReceivedAt);
            float t = s.SearchDuration > 0f ? Mathf.Clamp01(1f - remaining / s.SearchDuration) : 0f;
            _searchFill.rectTransform.sizeDelta = new Vector2(_searchFillWidth * t, 6f);
        }

        private void UpdateWeight()
        {
            if (_inventory == null || _inventory.Settings == null)
                return;
            InventorySettings s = _inventory.Settings;
            float w = _inventory.Model.TotalWeight;
            float bonus = _inventory.CarryBonus, capacity = s.carryCapacity + bonus;
            LoadLevel level = CarryLogic.GetLevel(w - bonus, s);
            Color color = level == LoadLevel.Leve ? new Color(0.56f, 0.77f, 0.42f) : level == LoadLevel.Pesado ? new Color(1f, 0.8f, 0.33f) : new Color(1f, 0.4f, 0.33f);
            WeightBar bar = _weights[(int)_screen];
            bar.Amount.text = $"{w:0.0} / {capacity:0} kg";
            float t = capacity > 0f ? Mathf.Clamp01(w / capacity) : 0f;
            bar.Fill.rectTransform.sizeDelta = new Vector2((PanelW - Pad * 2f) * t, 16f);
            bar.Fill.enabled = t > 0.02f; // fino demais, os cantos arredondados ficam estranhos
            bar.Fill.color = color;
            bar.Level.color = color;
            bar.Level.text = level == LoadLevel.Leve ? string.Empty : InventoryText.Describe(level);
        }

        private void UpdateStats()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            _clockText.text = cycle != null && cycle.Settings != null ? DayNightLogic.FormatClock(cycle.TotalHours) : string.Empty;

            PlayerVitals vitals = PlayerVitals.Local;
            if (vitals != null)
            {
                _healthText.text = $"{Mathf.CeilToInt(vitals.Health)} / {vitals.MaxHealth:0}";
                _hungerText.text = $"{Mathf.CeilToInt(vitals.Hunger)}";
                _thirstText.text = $"{Mathf.CeilToInt(vitals.Thirst)}";
            }

            PlayerTemperature t = PlayerTemperature.Local;
            bool hasTemperature = t != null && t.Settings != null;
            _bodyText.text = hasTemperature ? $"{t.Body:0.0} °C" : "-";
            _feltText.text = hasTemperature ? $"{t.Felt:0} °C" : "-";

            _problems.Clear();
            if (StatusHud.Instance != null)
            {
                foreach (StatusEntry e in StatusHud.Instance.Problems)
                {
                    if (e.Kind == StatusKind.Peso)
                        continue; // já tem a barra de peso
                    if (_problems.Length > 0) _problems.Append("  ·  ");
                    _problems.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(StatusRules.ColorOf(e.Kind, e.Severity))).Append('>')
                        .Append(StatusRules.NameOf(e.Kind)).Append(' ').Append(e.Detail).Append("</color>");
                }
            }
            _problemsText.text = _problems.ToString();
        }

        // ------------------------------------------------------------------ Mouse

        private bool LootOpen => _screen == Screen.Inventario && _looting != null && _looting.Current.Kind != LootSourceKind.None;

        private void HandleMouse(Keyboard kb)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;

            Vector2 screen = mouse.position.ReadValue();
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_window, screen, null, out Vector2 local);
            Vector2 p = new Vector2(local.x, -local.y); // pixels da janela, y para baixo

            if (_dragging)
            {
                if (kb != null && kb.rKey.wasPressedThisFrame && _dragDef.width != _dragDef.height)
                    _dragRotated = !_dragRotated;

                _hoverFrame.enabled = false;
                UpdateGhost(screen, p);

                if (mouse.leftButton.wasReleasedThisFrame)
                    Drop(p);
                else if (mouse.rightButton.wasPressedThisFrame)
                    CancelDrag();
                return;
            }

            // Girar o personagem arrastando em cima dele.
            if (_rotatingCharacter)
            {
                if (mouse.leftButton.isPressed)
                    _preview.Rotate(-mouse.delta.ReadValue().x * 0.5f);
                else
                    _rotatingCharacter = false;
            }

            ItemView? hover = _rotatingCharacter ? null : ViewAt(p);
            UpdateTooltip(hover, screen);
            _hoverFrame.enabled = hover.HasValue;
            if (!hover.HasValue)
            {
                if (!mouse.leftButton.wasPressedThisFrame)
                    return;
                foreach (ClickArea b in _buttons)
                {
                    if (b.Visible && b.Area.Contains(p) && _inventory != null && _looting != null)
                    {
                        b.Action();
                        return;
                    }
                }
                _rotatingCharacter = _screen == Screen.Inventario && _characterArea.Contains(p);
                return;
            }
            SetRect(_hoverFrame.rectTransform, hover.Value.Area, 1f);

            ItemView h = hover.Value;
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);

            int slot = HotbarHud.PressedSlot(kb);
            if (slot >= 0 && h.Loot)
                ShowMessage(PickUpFirst);
            else if (slot >= _inventory.Model.HotbarSlots)
                ShowMessage(SlotLocked);
            else if (slot >= 0 && h.Uid != 0)
                _inventory.RequestSetHotbar(slot, h.Uid);

            if (h.Hotbar > 0)
            {
                if (mouse.leftButton.wasPressedThisFrame)
                    StartDrag(h);
                else if (mouse.rightButton.wasPressedThisFrame)
                    _inventory.RequestSetHotbar(h.Hotbar - 1, 0);
                return;
            }

            if (mouse.leftButton.wasPressedThisFrame)
            {
                if (h.Loot && h.Hidden)
                    ShowMessage(InventoryText.Describe(InventoryResult.NaoIdentificado));
                else if (ctrl && h.Loot)
                    _looting.RequestQuickTake(h.Uid);
                else if (ctrl && LootOpen)
                    _looting.RequestQuickPut(h.Uid);
                else
                    StartDrag(h);
            }
            else if (mouse.rightButton.wasPressedThisFrame)
            {
                if (h.Loot)
                {
                    if (h.Hidden)
                        ShowMessage(InventoryText.Describe(InventoryResult.NaoIdentificado));
                    else
                        _looting.RequestQuickTake(h.Uid);
                }
                else
                {
                    _inventory.RequestUse(h.Uid);
                }
            }
        }

        private const string PickUpFirst = "Pegue o item antes de pôr na hotbar";
        private const string SlotLocked = "Vista um cinto para liberar esse espaço";

        private static void SetRect(RectTransform rt, Rect area, float inset)
        {
            rt.anchoredPosition = new Vector2(area.x + inset, -(area.y + inset));
            rt.sizeDelta = area.size - Vector2.one * (inset * 2f);
        }

        private ItemView? ViewAt(Vector2 p)
        {
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                if (_views[i].Area.Contains(p))
                    return _views[i];
            }
            return null;
        }

        private void StartDrag(ItemView view)
        {
            int count;
            if (view.Loot)
            {
                ItemDefinition def = _inventory.Database != null ? _inventory.Database.Get(view.ItemId) : null;
                if (def == null)
                    return;
                _dragFromLoot = true;
                _dragDef = def;
                _dragRotated = view.Rotated;
                count = view.Count;
            }
            else
            {
                ItemInstance item = _inventory.Model.Find(view.Uid);
                if (item == null)
                    return;
                _dragFromLoot = false;
                _dragDef = item.Definition;
                _dragRotated = false;
                InventoryGrid grid = _inventory.Model.GetGrid(view.Container);
                if (grid != null && grid.TryGetEntry(item, out GridEntry entry))
                    _dragRotated = entry.Rotated;
                count = item.Count;
            }

            _dragging = true;
            _dragHotbar = view.Hotbar;
            _dragUid = view.Uid;
            _dragFrom = view.Container;
            _ghost.gameObject.SetActive(true);
            _ghost.transform.SetAsLastSibling();
            _ghostIcon.enabled = _dragDef.icon != null;
            _ghostIcon.sprite = _dragDef.icon;
            string qty = count > 1 ? "x" + count : string.Empty;
            _ghostLabel.text = _dragDef.icon != null ? qty : (_dragDef.Label + " " + qty);
            _tooltipBox.gameObject.SetActive(false);
        }

        private void CancelDrag()
        {
            _dragging = false;
            if (_ghost != null)
                _ghost.gameObject.SetActive(false);
            if (_dropMark != null)
                _dropMark.enabled = false;
            foreach (SlotMark m in _slotMarks)
                m.Outline.SetActive(false);
        }

        private void UpdateGhost(Vector2 screen, Vector2 p)
        {
            Vector2Int fp = InventoryGrid.Footprint(_dragDef, _dragRotated);
            Vector2 size = new Vector2(fp.x, fp.y) * cellSize;

            RectTransform rootRt = (RectTransform)_root.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, screen, null, out Vector2 rootLocal);
            RectTransform g = _ghost.rectTransform;
            g.anchorMin = g.anchorMax = new Vector2(0.5f, 0.5f);
            g.pivot = new Vector2(0.5f, 0.5f);
            g.sizeDelta = size - new Vector2(6f, 6f);
            PlaceIcon(_ghostIcon.rectTransform, size - new Vector2(12f, 12f), _dragRotated);
            g.anchoredPosition = rootLocal;
            _ghostLabel.rectTransform.sizeDelta = size - new Vector2(12f, 8f);

            DropKind kind = Resolve(p, out ContainerId target, out int x, out int y, out int mergeUid);
            Color c = Color.Lerp(_dragDef.color, new Color(0.08f, 0.09f, 0.1f), 0.4f);
            c.a = kind == DropKind.Drop ? 0.35f : 0.6f;
            _ghost.color = c;
            foreach (SlotMark m in _slotMarks)
                m.Outline.SetActive(CanEquipIn(m.Box));
            UpdateDropMark(kind, target, x, y, mergeUid, new Vector2(fp.x, fp.y) * cellSize);
        }

        /// <summary>
        /// Pinta onde o item vai cair: verde = cabe, veste ou segura, amarelo = junta na pilha, vermelho = não cabe.
        /// </summary>
        private void UpdateDropMark(DropKind kind, ContainerId target, int x, int y, int mergeUid, Vector2 size)
        {
            Color color;
            Rect area = default;
            bool found = true;
            switch (kind)
            {
                case DropKind.Place:
                case DropKind.LootPlace:
                case DropKind.Equip:
                case DropKind.Hold:
                case DropKind.Hotbar:
                    color = new Color(0.4f, 0.95f, 0.4f, 0.35f);
                    break;
                case DropKind.Merge:
                case DropKind.LootMerge:
                    color = new Color(1f, 0.85f, 0.25f, 0.4f);
                    break;
                case DropKind.Invalid:
                    color = new Color(1f, 0.25f, 0.2f, 0.4f);
                    break;
                default:
                    _dropMark.enabled = false;
                    return;
            }

            if (kind == DropKind.Merge || kind == DropKind.LootMerge)
            {
                found = false;
                foreach (ItemView v in _views)
                {
                    if (v.Uid != mergeUid || v.Loot != (kind == DropKind.LootMerge))
                        continue;
                    area = v.Area;
                    found = true;
                    break;
                }
            }
            else if (_dropBox != null)
            {
                area = BoxRect(_dropBox);
            }
            else
            {
                // Só pinta a parte que fica dentro da grade.
                Vector2 origin = _dropOnLoot ? _lootOrigin : target == ContainerId.Backpack ? _backpack.Origin : _pockets.Origin;
                Vector2 grid = (_dropOnLoot ? new Vector2(_lootW, _lootH)
                    : target == ContainerId.Backpack ? new Vector2(_backpack.Width, _backpack.Height) : new Vector2(_pockets.Width, _pockets.Height)) * cellSize;
                Vector2 min = Vector2.Max(Vector2.zero, new Vector2(x, y) * cellSize);
                Vector2 max = Vector2.Min(grid, new Vector2(x, y) * cellSize + size);
                found = max.x > min.x && max.y > min.y;
                area = new Rect(origin + min, max - min);
            }

            _dropMark.enabled = found;
            if (!found)
                return;
            _dropMark.color = color;
            SetRect(_dropMark.rectTransform, area, 2f);
        }

        private static Rect BoxRect(RectTransform box) =>
            new Rect(new Vector2(box.anchoredPosition.x, -box.anchoredPosition.y), box.sizeDelta);

        // Preenchidos pelo Resolve, para pintar o destino: espaço do personagem (ou null) e se é a grade do loot.
        private RectTransform _dropBox;
        private bool _dropOnLoot;

        /// <summary>
        /// Place/Merge/Equip = no inventário; Hold = segurar a arma; LootPlace/LootMerge = no armário; Drop = largar no chão;
        /// Hotbar = criar o atalho (x = espaço); ClearHotbar = atalho arrastado para fora.
        /// O que cada um faz depende de onde o item veio (inventário ou painel de loot).
        /// </summary>
        private enum DropKind { None, Place, Merge, Equip, Hold, Drop, Invalid, LootPlace, LootMerge, Hotbar, ClearHotbar }

        /// <summary>O item arrastado pode ir neste espaço do personagem? (Vale para o contorno verde e para soltar.)</summary>
        private bool CanEquipIn(RectTransform box)
        {
            InventoryModel model = _inventory.Model;
            int hotbar = System.Array.IndexOf(_hotbarBoxes, box);
            if (hotbar >= 0)
                return !_dragFromLoot && hotbar < model.HotbarSlots && _dragDef.FitsHotbar;
            if (_dragHotbar > 0 || _screen != Screen.Inventario)
                return false; // é só o atalho (o item não sai do lugar), ou os espaços estão escondidos
            if (box == _handBox)
                return _dragDef.IsWeapon && (_dragFromLoot || _dragUid != model.HeldUid);
            // Vindo do armário/chão, o espaço precisa estar vazio; do próprio inventário, os dois trocam de lugar.
            if (box == _slotBox)
                return _dragDef.IsBackpack && (_dragFromLoot ? model.Backpack == null : model.Backpack?.Uid != _dragUid);
            int i = System.Array.IndexOf(_clothingBoxes, box);
            if (i < 0 || !_dragDef.IsClothing || _dragDef.clothingSlot != InventoryModel.ClothingSlots[i])
                return false;
            ItemInstance worn = model.GetClothing(_dragDef.clothingSlot);
            return _dragFromLoot ? worn == null : worn?.Uid != _dragUid;
        }

        /// <summary>Decide o que acontece se soltar o item no ponto p (e onde).</summary>
        private DropKind Resolve(Vector2 p, out ContainerId target, out int x, out int y, out int mergeUid)
        {
            target = ContainerId.Pockets;
            x = y = 0;
            mergeUid = 0;
            _dropBox = null;
            _dropOnLoot = false;
            InventoryModel model = _inventory.Model;
            ItemInstance dragged = null;
            if (_dragFromLoot)
            {
                if (!LootItemExists(_dragUid))
                    return DropKind.None;
            }
            else
            {
                dragged = model.Find(_dragUid);
                if (dragged == null)
                    return DropKind.None;
            }

            for (int i = 0; i < _hotbarBoxes.Length; i++)
            {
                if (!BoxRect(_hotbarBoxes[i]).Contains(p))
                    continue;
                _dropBox = _hotbarBoxes[i];
                x = i;
                if (_dragHotbar == i + 1)
                    return DropKind.None;
                return CanEquipIn(_hotbarBoxes[i]) ? DropKind.Hotbar : DropKind.Invalid;
            }
            if (_dragHotbar > 0)
                return DropKind.ClearHotbar;
            // Errou o espaço por pouco: não larga o item no chão.
            Vector2 margin = Vector2.one * 14f;
            if (new Rect(BoxRect(_hotbarBoxes[0]).min - margin, BoxRect(_hotbarBoxes[_hotbarBoxes.Length - 1]).max - BoxRect(_hotbarBoxes[0]).min + margin * 2f).Contains(p))
                return DropKind.None;

            Rect windowRect = new Rect(Vector2.zero, _window.sizeDelta);
            if (!windowRect.Contains(p))
                return _dragFromLoot ? DropKind.None : DropKind.Drop;

            Vector2Int fp = InventoryGrid.Footprint(_dragDef, _dragRotated);

            // Painel de loot
            Rect lootRect = new Rect(_lootOrigin, new Vector2(_lootW, _lootH) * cellSize);
            if (_screen == Screen.Inventario && _lootW > 0 && lootRect.Contains(p))
            {
                if (_looting.Current.Kind == LootSourceKind.Ground)
                    return _dragFromLoot ? DropKind.None : DropKind.Drop;

                _dropOnLoot = true;
                int lx = Mathf.FloorToInt((p.x - _lootOrigin.x) / cellSize);
                int ly = Mathf.FloorToInt((p.y - _lootOrigin.y) / cellSize);
                LootItemData? under = LootItemAt(lx, ly);
                if (!_dragFromLoot && under.HasValue && !under.Value.Hidden && under.Value.ItemId == _dragDef.id && _dragDef.IsStackable)
                {
                    mergeUid = under.Value.Uid;
                    return DropKind.LootMerge;
                }

                Vector2 lootTopLeft = p - new Vector2(fp.x, fp.y) * cellSize * 0.5f;
                x = Mathf.RoundToInt((lootTopLeft.x - _lootOrigin.x) / cellSize);
                y = Mathf.RoundToInt((lootTopLeft.y - _lootOrigin.y) / cellSize);
                return LootFree(x, y, fp.x, fp.y, _dragFromLoot ? _dragUid : 0) ? DropKind.LootPlace : DropKind.Invalid;
            }

            if (_screen == Screen.Inventario && BoxRect(_handBox).Contains(p))
            {
                // Kit de arma solto na arma da mão: conserta (o servidor trata como "juntar").
                if (dragged != null && InventoryModel.CanRepair(_dragDef, model.HeldItem?.Definition))
                {
                    mergeUid = model.HeldUid;
                    return DropKind.Merge;
                }
                _dropBox = _handBox;
                if (!_dragFromLoot && _dragUid == model.HeldUid)
                    return DropKind.None;
                return CanEquipIn(_handBox) ? DropKind.Hold : DropKind.Invalid;
            }

            if (_screen == Screen.Inventario && BoxRect(_slotBox).Contains(p))
            {
                _dropBox = _slotBox;
                target = ContainerId.BackpackSlot;
                if (!_dragFromLoot && model.Backpack?.Uid == _dragUid)
                    return DropKind.None;
                return CanEquipIn(_slotBox) ? DropKind.Equip : DropKind.Invalid;
            }

            for (int i = 0; _screen == Screen.Inventario && i < _clothingBoxes.Length; i++)
            {
                if (!BoxRect(_clothingBoxes[i]).Contains(p))
                    continue;
                _dropBox = _clothingBoxes[i];
                ClothingSlot slot = InventoryModel.ClothingSlots[i];
                target = ContainerId.Clothing;
                x = (int)slot;
                if (!_dragFromLoot && model.GetClothing(slot)?.Uid == _dragUid)
                    return DropKind.None;
                return CanEquipIn(_clothingBoxes[i]) ? DropKind.Equip : DropKind.Invalid;
            }

            foreach (GridArea area in new[] { _pockets, _backpack })
            {
                if (area.Width <= 0)
                    continue;
                Rect r = new Rect(area.Origin, new Vector2(area.Width, area.Height) * cellSize);
                if (!r.Contains(p))
                    continue;

                InventoryGrid grid = model.GetGrid(area.Container);
                if (grid == null)
                    return DropKind.Invalid;
                target = area.Container;

                // Em cima de um item igual que empilha? Junta.
                int cx = Mathf.FloorToInt((p.x - area.Origin.x) / cellSize);
                int cy = Mathf.FloorToInt((p.y - area.Origin.y) / cellSize);
                ItemInstance under = grid.ItemAt(cx, cy);
                // Em cima de um item de limpeza, a bandagem suja é limpa; o kit de arma conserta a arma (o servidor trata como "juntar").
                bool special = dragged != null && (InventoryModel.CanWash(_dragDef, under?.Definition) || InventoryModel.CanRepair(_dragDef, under?.Definition));
                if (special || (under != null && under != dragged && under.Definition == _dragDef && _dragDef.IsStackable))
                {
                    mergeUid = under.Uid;
                    return DropKind.Merge;
                }

                // Senão, posiciona pelo canto superior esquerdo do "fantasma" (centralizado no mouse).
                Vector2 topLeft = p - new Vector2(fp.x, fp.y) * cellSize * 0.5f;
                x = Mathf.RoundToInt((topLeft.x - area.Origin.x) / cellSize);
                y = Mathf.RoundToInt((topLeft.y - area.Origin.y) / cellSize);
                bool ok = grid.CanPlace(_dragDef, x, y, _dragRotated, dragged) &&
                          !(dragged != null && dragged == model.Backpack && area.Container == ContainerId.Backpack);
                return ok ? DropKind.Place : DropKind.Invalid;
            }
            return DropKind.None;
        }

        private void Drop(Vector2 p)
        {
            DropKind kind = Resolve(p, out ContainerId target, out int x, out int y, out int mergeUid);
            if (kind == DropKind.Hotbar)
            {
                _inventory.RequestSetHotbar(x, _dragUid);
            }
            else if (kind == DropKind.ClearHotbar)
            {
                _inventory.RequestSetHotbar(_dragHotbar - 1, 0);
            }
            else if (kind == DropKind.Invalid && _dropBox != null && System.Array.IndexOf(_hotbarBoxes, _dropBox) >= 0)
            {
                ShowMessage(_dragFromLoot ? PickUpFirst
                    : !_dragDef.FitsHotbar ? InventoryText.Describe(InventoryResult.NaoVaiNaHotbar) : SlotLocked);
            }
            else if (_dragFromLoot)
            {
                switch (kind)
                {
                    case DropKind.Place: _looting.RequestTake(_dragUid, target, x, y, _dragRotated); break;
                    case DropKind.Merge: _looting.RequestTakeToStack(_dragUid, mergeUid); break;
                    case DropKind.Equip: _looting.RequestTake(_dragUid, target, x, 0, false); break;
                    case DropKind.Hold: _looting.RequestTakeAndHold(_dragUid); break;
                    case DropKind.LootPlace: _looting.RequestMoveInLoot(_dragUid, x, y, _dragRotated); break;
                    case DropKind.Invalid: ShowMessage("Não cabe aí"); break;
                }
            }
            else
            {
                switch (kind)
                {
                    case DropKind.Place: _inventory.RequestMove(_dragUid, target, x, y, _dragRotated); break;
                    case DropKind.Merge: _inventory.RequestMerge(_dragUid, mergeUid); break;
                    case DropKind.Equip: _inventory.RequestMove(_dragUid, target, x, 0, false); break;
                    case DropKind.Hold: _inventory.RequestUse(_dragUid); break;
                    case DropKind.Drop: _inventory.RequestDrop(_dragUid); break;
                    case DropKind.LootPlace: _looting.RequestPut(_dragUid, x, y, _dragRotated); break;
                    case DropKind.LootMerge: _looting.RequestPutToStack(_dragUid, mergeUid); break;
                    case DropKind.Invalid: ShowMessage("Não cabe aí"); break;
                }
            }
            CancelDrag();
        }

        // ------------------------------------------------------------------ Painel de loot (consultas na foto)

        private bool LootItemExists(int uid)
        {
            if (_looting == null || _looting.Current.Items == null)
                return false;
            foreach (LootItemData d in _looting.Current.Items)
            {
                if (d.Uid == uid && !d.Hidden)
                    return true;
            }
            return false;
        }

        private LootItemData? LootItemAt(int x, int y)
        {
            if (_looting == null || _looting.Current.Items == null)
                return null;
            foreach (LootItemData d in _looting.Current.Items)
            {
                if (x >= d.X && x < d.X + d.W && y >= d.Y && y < d.Y + d.H)
                    return d;
            }
            return null;
        }

        /// <summary>A área cabe na grade do painel sem bater em nenhum item (menos o ignorado)?</summary>
        private bool LootFree(int x, int y, int w, int h, int ignoreUid)
        {
            if (x < 0 || y < 0 || x + w > _lootW || y + h > _lootH)
                return false;
            foreach (LootItemData d in _looting.Current.Items)
            {
                if (d.Uid == ignoreUid)
                    continue;
                bool overlap = x < d.X + d.W && d.X < x + w && y < d.Y + d.H && d.Y < y + h;
                if (overlap)
                    return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ Dica do item

        private static string ConditionText(float condition) =>
            $"Estado: <color=#{ColorUtility.ToHtmlStringRGB(HudRules.FillColor(condition))}>{Mathf.CeilToInt(Mathf.Clamp01(condition) * 100f)}% ({DurabilityLogic.Describe(condition)})</color>\n";

        private void UpdateTooltip(ItemView? hover, Vector2 screen)
        {
            _tooltipBox.gameObject.SetActive(hover.HasValue);
            if (!hover.HasValue)
                return;

            ItemView h = hover.Value;
            if (h.Hotbar > 0)
            {
                ItemDefinition d = _inventory.Model.GetHotbarDefinition(h.Hotbar - 1);
                if (d == null)
                    return;
                _tooltip.text = $"<size=18><b>{d.displayName}</b></size>\n" +
                                $"Tecla {h.Hotbar}: {(d.IsWeapon ? "segurar ou guardar" : "usar")}\n" +
                                (h.Uid == 0 ? "<color=#bbbbbb>Você não tem mais. Volta a funcionar\nquando achar outro.</color>\n" : "") +
                                "<color=#f2b632>Arrastar: trocar de espaço\nClique direito: tirar da hotbar</color>";
            }
            else if (h.Loot && h.Hidden)
            {
                _tooltip.text = "<b>Item não identificado</b>\n<color=#bbbbbb>Fique com o armário aberto: os itens são\nidentificados um por um.</color>";
            }
            else
            {
                ItemDefinition d;
                int count;
                float weight, wear;
                string use;
                if (h.Loot)
                {
                    d = _inventory.Database != null ? _inventory.Database.Get(h.ItemId) : null;
                    if (d == null)
                        return;
                    count = h.Count;
                    wear = h.Wear;
                    weight = d.weight * count;
                    use = "Clique direito ou Ctrl+clique: pegar";
                }
                else
                {
                    ItemInstance item = _inventory.Model.Find(h.Uid);
                    if (item == null)
                        return;
                    d = item.Definition;
                    count = item.Count;
                    weight = item.TotalWeight;
                    wear = item.Wear;
                    bool bleeding = PlayerBleeding.Local != null && PlayerBleeding.Local.Bleeding > 0f;
                    use = d.washedItem != null ? (bleeding ? "Clique direito: usar suja mesmo" : "Clique direito: limpar")
                        : d.IsConsumable ? "Clique direito: usar"
                        : d.teaches != null ? (Knows(d.teaches) ? "Você já sabe fazer isso" : "Clique direito: aprender")
                        : d.places != null ? "Clique direito: colocar no chão"
                        : d.IsRepairKit ? "Clique direito: consertar a arma da mão\nArrastar numa arma: consertar essa"
                        : d.IsWeapon ? (item.Uid == _inventory.Model.HeldUid ? "Clique direito: guardar arma" : "Clique direito: segurar")
                        : d.IsBackpack && h.Container != ContainerId.BackpackSlot ? "Clique direito: vestir"
                        : d.IsClothing ? (h.Container == ContainerId.Clothing ? "Clique direito: tirar" : "Clique direito: vestir")
                        : string.Empty;
                    if (LootOpen)
                    {
                        string ctrl = _looting.Current.Kind == LootSourceKind.Container ? "Ctrl+clique: guardar no armário" : "Ctrl+clique: largar no chão";
                        use = string.IsNullOrEmpty(use) ? ctrl : use + "\n" + ctrl;
                    }
                }

                string effects = string.Empty;
                if (d.food > 0f) effects += $" +{d.food:0} fome";
                if (d.water > 0f) effects += $" +{d.water:0} sede";
                if (d.warmMinutes > 0f) effects += $", ajuda contra o frio por {d.warmMinutes:0} min";
                if (d.heal > 0f) effects += $" +{d.heal:0} vida";
                if (d.cureInfection > 0f) effects += $" <color=#9fe0a0>-{d.cureInfection:0}% infecção</color>";
                if (d.curePoison > 0f) effects += $" <color=#9fe0a0>-{d.curePoison:0}% intoxicação</color>";
                if (d.poison > 0f && d.poisonChance > 0f) effects += $" <color=#d0c060>{d.poisonChance * 100f:0}% de chance de intoxicar</color>";
                if (d.IsBandage) effects += " estanca sangramento";
                if (d.bandage == BandageKind.Suja) effects += ", <color=#d0c060>pode causar infecção</color>";
                if (d.closesWound) effects += " estanca sangramento";
                if (d.IsMeleeWeapon) effects += $" dano {d.meleeDamage:0}";
                if (d.harvestWood > 0) effects += $", corta madeira ({d.harvestWood} por golpe)";
                if (d.harvestStone > 0) effects += $", quebra pedra ({d.harvestStone})";
                if (d.harvestMetal > 0) effects += $", tira metal ({d.harvestMetal})";
                if (d.buildsBase) effects += " constrói, melhora e demole a base";
                if (d.teaches != null) effects += $" ensina a fazer: {d.teaches.Title}";
                if (d.IsRepairKit) effects += $" +{d.repairsWeapon * 100f:0}% no estado da arma";
                if (d.IsBackpack) effects += $" espaço {d.backpackWidth}x{d.backpackHeight}";
                if (d.warmth > 0f) effects += $" {InventoryText.SlotName(d.clothingSlot).ToLowerInvariant()}, +{d.warmth:0} °C no frio";
                if (d.toolWear < 1f) effects += $", ferramenta gasta {(1f - d.toolWear) * 100f:0}% menos";
                if (d.stepNoise < 1f) effects += $", passos {(1f - d.stepNoise) * 100f:0}% mais silenciosos";
                if (d.extraHotbarSlots > 0) effects += $" +{d.extraHotbarSlots} espaços na hotbar";

                _tooltip.text = $"<size=18><b>{d.displayName}</b>{(count > 1 ? " x" + count : "")}</size>\n" +
                                $"{d.width}x{d.height}  |  {weight:0.00} kg\n" +
                                (d.HasDurability ? ConditionText(1f - wear) : "") +
                                (effects.Length > 0 ? $"<color=#9be29b>{effects.Trim()}</color>\n" : "") +
                                (string.IsNullOrEmpty(d.description) ? "" : $"<color=#bbbbbb>{d.description}</color>\n") +
                                $"<color=#f2b632>{use}</color>";
            }

            Vector2 size = new Vector2(330f, _tooltip.preferredHeight + 24f);
            _tooltip.rectTransform.sizeDelta = new Vector2(302f, size.y - 22f);
            _tooltipBox.sizeDelta = size;

            // Ao lado do mouse, sem sair da tela.
            RectTransform rootRt = (RectTransform)_root.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, screen, null, out Vector2 rootLocal);
            Vector2 half = rootRt.rect.size * 0.5f;
            Vector2 pos = rootLocal + new Vector2(20f, -20f);
            if (pos.x + size.x > half.x - 8f)
                pos.x = rootLocal.x - size.x - 20f;
            if (pos.y - size.y < -half.y + 8f)
                pos.y = -half.y + 8f + size.y;
            _tooltipBox.anchoredPosition = pos;
        }
    }
}
