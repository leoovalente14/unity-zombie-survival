using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela do inventário (apresentação pura): desenha a cópia local do inventário e transforma
    /// cliques/arrastos em PEDIDOS ao servidor (PlayerInventory / PlayerLooting). Não muda nada sozinha.
    ///
    /// Tab ou I abre/fecha | arrastar move | R gira enquanto arrasta | clique direito usa/segura/veste
    /// soltar em item igual junta a pilha | soltar fora da janela larga no chão.
    /// À direita fica o painel de loot: aba "Chão" (itens no chão/mesas por perto) ou o armário aberto com E,
    /// cujos itens aparecem como "?" até serem identificados.
    /// A tela é criada por código para ficar fácil de ajustar no protótipo.
    /// </summary>
    public sealed class InventoryView : MonoBehaviour
    {
        [SerializeField] private float cellSize = 50f;

        private const float Pad = 20f;
        private const int LootColumns = 8;
        private static readonly Color CellColor = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color LootCellColor = new Color(1f, 0.9f, 0.7f, 0.07f);
        private static readonly Color WindowColor = new Color(0.08f, 0.09f, 0.1f, 0.94f);
        private static readonly Color HiddenColor = new Color(0.2f, 0.2f, 0.22f, 1f);
        private static readonly Color SearchingColor = new Color(0.28f, 0.27f, 0.2f, 1f);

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
            public bool Rotated;
        }

        private RectTransform _window;
        private GameObject _root;
        private Text _weightText;
        private Text _messageText;
        private Text _tooltip;
        private Text _backpackTitle;
        private Text _backpackGridTitle;
        private RectTransform _slotBox;
        private Text _clothingTitle;
        private readonly RectTransform[] _clothingBoxes = new RectTransform[3];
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
        private RectTransform _lootGridRoot;
        private Vector2 _lootOrigin;
        private int _lootW;
        private int _lootH;
        private Image _searchFill;
        private float _searchFillWidth;
        private LootSourceKind _lastLootKind;

        private PlayerInventory _inventory;
        private PlayerLooting _looting;
        private bool _open;
        private float _messageTimer;
        private bool _dirty;

        // Arrasto
        private bool _dragging;
        private bool _dragFromLoot;
        private int _dragUid;
        private ContainerId _dragFrom;
        private ItemDefinition _dragDef;
        private bool _dragRotated;

        public bool IsOpen => _open;

        private void Awake()
        {
            BuildStaticUi();
            _root.SetActive(false);
        }

        private void OnDestroy()
        {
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
            UpdateSearchBar();
            HandleMouse(kb);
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
        private void SetOpen(bool open, bool requestGround = true)
        {
            bool changed = _open != open;
            _open = open;
            _root.SetActive(open);
            CancelDrag();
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

        private void OnChanged() => _dirty = true;

        private void OnLootChanged()
        {
            _dirty = true;
            LootSourceKind kind = _looting.Current.Kind;
            // Saiu de perto do armário com o inventário aberto: volta para a aba Chão.
            if (_open && kind == LootSourceKind.None && _lastLootKind == LootSourceKind.Container)
                _looting.RequestOpenGround();
            _lastLootKind = kind;
            if (_dragging && _dragFromLoot && !LootItemExists(_dragUid))
                CancelDrag();
        }

        private void OnContainerOpened()
        {
            if (!_open)
                SetOpen(true, requestGround: false);
        }

        private void OnFailed(InventoryResult result) => ShowMessage(InventoryText.Describe(result));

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

            // Escurece o fundo.
            Image dim = UiFactory.Image("Fundo", _root.transform, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.35f));
            UiFactory.Stretch(dim.rectTransform);

            float pocketsW = 6 * cellSize, gridW = 7 * cellSize, lootW = LootColumns * cellSize;
            float leftX = Pad;
            float rightX = Pad * 2 + Mathf.Max(pocketsW, 4 * cellSize);
            float lootX = rightX + gridW + Pad * 2;
            Vector2 size = new Vector2(lootX + lootW + Pad, 650f);

            Image window = UiFactory.Image("Janela", _root.transform, Vector2.zero, size, WindowColor);
            _window = window.rectTransform;
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.pivot = new Vector2(0f, 1f);
            _window.anchoredPosition = new Vector2(-size.x * 0.5f, size.y * 0.5f);

            UiFactory.Text("Titulo", _window, new Vector2(Pad, 12f), new Vector2(lootX - Pad * 2, 30f), 24, TextAnchor.UpperLeft).text =
                "INVENTÁRIO  <size=15><color=#aaaaaa>(Tab ou I fecha)</color></size>";
            _weightText = UiFactory.Text("Peso", _window, new Vector2(Pad, 46f), new Vector2(lootX - Pad * 2, 24f), 17, TextAnchor.UpperLeft);

            UiFactory.Text("Titulo_Bolsos", _window, new Vector2(leftX, 84f), new Vector2(300f, 22f), 16, TextAnchor.UpperLeft).text = "Bolsos";
            _backpackTitle = UiFactory.Text("Titulo_Mochila", _window, new Vector2(leftX, 250f), new Vector2(320f, 22f), 16, TextAnchor.UpperLeft);
            _slotBox = UiFactory.Image("Espaco_Mochila", _window, new Vector2(leftX, 275f), new Vector2(3 * cellSize, 3 * cellSize), new Color(1f, 1f, 1f, 0.05f)).rectTransform;

            // Roupas vestidas (Sistema 10): cabeça, tronco e pernas.
            _clothingTitle = UiFactory.Text("Titulo_Roupas", _window, new Vector2(leftX, 436f), new Vector2(pocketsW, 22f), 16, TextAnchor.UpperLeft);
            float boxSize = 1.8f * cellSize;
            float gap = (pocketsW - 3 * boxSize) / 2f;
            for (int i = 0; i < 3; i++)
            {
                Vector2 pos = new Vector2(leftX + i * (boxSize + gap), 462f);
                _clothingBoxes[i] = UiFactory.Image("Espaco_Roupa_" + i, _window, pos, new Vector2(boxSize, boxSize), new Color(1f, 1f, 1f, 0.05f)).rectTransform;
                UiFactory.Text("Nome", _clothingBoxes[i], new Vector2(4f, boxSize - 20f), new Vector2(boxSize - 8f, 18f), 12, TextAnchor.LowerCenter,
                    new Color(1f, 1f, 1f, 0.35f)).text = InventoryText.SlotName(InventoryModel.ClothingSlots[i]);
            }
            _backpackGridTitle = UiFactory.Text("Titulo_ConteudoMochila", _window, new Vector2(rightX, 84f), new Vector2(gridW, 22f), 16, TextAnchor.UpperLeft);

            _pockets = new GridArea { Container = ContainerId.Pockets, Origin = new Vector2(leftX, 110f) };
            _backpack = new GridArea { Container = ContainerId.Backpack, Origin = new Vector2(rightX, 110f) };

            // Painel de loot (direita), separado por uma faixa mais escura.
            UiFactory.Image("Fundo_Loot", _window, new Vector2(lootX - Pad, 0f), new Vector2(lootW + Pad * 2, size.y), new Color(0f, 0f, 0f, 0.25f));
            _lootTitle = UiFactory.Text("Titulo_Loot", _window, new Vector2(lootX, 12f), new Vector2(lootW, 30f), 24, TextAnchor.UpperLeft);
            _lootHint = UiFactory.Text("Dica_Loot", _window, new Vector2(lootX, 50f), new Vector2(lootW, 54f), 15, TextAnchor.UpperLeft, new Color(0.85f, 0.85f, 0.85f));
            _lootOrigin = new Vector2(lootX, 110f);
            _lootGridRoot = UiFactory.Rect("Grade_Loot", _window, _lootOrigin, Vector2.zero);

            _itemsLayer = UiFactory.Rect("Itens", _window, Vector2.zero, size);

            UiFactory.Text("Ajuda", _window, new Vector2(Pad, size.y - 76f), new Vector2(lootX - Pad * 2, 70f), 14, TextAnchor.UpperLeft,
                new Color(0.75f, 0.75f, 0.75f)).text =
                "Arrastar: mover   |   R (arrastando): girar   |   Clique direito: comer/beber/curar, segurar arma, vestir mochila/roupa\n" +
                "Soltar em cima de item igual: juntar pilha   |   Soltar fora da janela: largar no chão\n" +
                "Ctrl+clique: passar o item entre o inventário e o armário/chão";

            _messageText = UiFactory.Text("Mensagem", _window, new Vector2(rightX, 440f), new Vector2(gridW, 30f), 18, TextAnchor.UpperLeft, new Color(1f, 0.5f, 0.4f));

            _tooltip = UiFactory.Text("Dica", _root.transform, Vector2.zero, new Vector2(320f, 120f), 15, TextAnchor.UpperLeft);
            _tooltip.gameObject.AddComponent<Outline>().effectColor = Color.black;

            _ghost = UiFactory.Image("Arrastando", _root.transform, Vector2.zero, Vector2.one, Color.white);
            _ghostLabel = UiFactory.Text("Texto", _ghost.transform, new Vector2(4f, 4f), Vector2.one, 13, TextAnchor.UpperLeft);
            _ghost.gameObject.SetActive(false);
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
            _backpackTitle.text = backpack != null ? $"Mochila vestida: {backpack.Definition.displayName}" : "Mochila vestida: <color=#888888>nenhuma</color>";
            if (backpack != null)
            {
                _backpackGridTitle.text = $"Dentro da mochila ({backpack.Definition.backpackWidth}x{backpack.Definition.backpackHeight})";
                DrawGrid(ref _backpack, model.BackpackGrid);

                // Mochila no espaço dela, encolhida para caber no quadro.
                DrawInBox(backpack, ContainerId.BackpackSlot, _slotBox, model.HeldUid);
            }
            else
            {
                _backpackGridTitle.text = "Sem mochila: só os bolsos.\n<size=14><color=#999999>Arraste uma mochila para o quadro da esquerda ou clique direito nela.</color></size>";
                _backpack.Width = 0;
                if (_backpack.Root != null)
                    _backpack.Root.gameObject.SetActive(false);
            }

            float warmth = model.ClothingWarmth;
            _clothingTitle.text = warmth > 0f ? $"Roupas  <color=#ffb070>(+{warmth:0} °C no frio)</color>" : "Roupas  <color=#888888>(nenhuma)</color>";
            for (int i = 0; i < _clothingBoxes.Length; i++)
            {
                ItemInstance c = model.GetClothing(InventoryModel.ClothingSlots[i]);
                if (c != null)
                    DrawInBox(c, ContainerId.Clothing, _clothingBoxes[i], model.HeldUid);
            }

            DrawLoot();
        }

        /// <summary>Desenha um item dentro de um quadro (mochila/roupa), encolhido para caber.</summary>
        private void DrawInBox(ItemInstance item, ContainerId container, RectTransform box, int heldUid)
        {
            Vector2 slot = box.sizeDelta;
            Vector2Int fp = InventoryGrid.Footprint(item.Definition, false);
            float scale = Mathf.Min(1f, slot.x / (fp.x * cellSize), slot.y / (fp.y * cellSize));
            Vector2 itemSize = new Vector2(fp.x, fp.y) * cellSize * scale;
            Vector2 slotPos = new Vector2(box.anchoredPosition.x, -box.anchoredPosition.y);
            Rect area = new Rect(slotPos + (slot - itemSize) * 0.5f, itemSize);
            DrawItem(item, container, area, heldUid);
        }

        private void DrawGrid(ref GridArea area, InventoryGrid grid)
        {
            area.Width = grid.Width;
            area.Height = grid.Height;

            if (area.Root == null)
                area.Root = UiFactory.Rect("Grade_" + area.Container, _window, area.Origin, Vector2.zero);
            area.Root.gameObject.SetActive(true);
            area.Root.SetSiblingIndex(_itemsLayer.GetSiblingIndex());

            // Células (recria tudo; é barato no protótipo).
            for (int i = area.Root.childCount - 1; i >= 0; i--)
                Destroy(area.Root.GetChild(i).gameObject);
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                    UiFactory.Image("Celula", area.Root, new Vector2(x * cellSize + 1f, y * cellSize + 1f), new Vector2(cellSize - 2f, cellSize - 2f), CellColor);
            }

            InventoryModel model = _inventory.Model;
            foreach (GridEntry e in grid.Entries)
            {
                Vector2Int s = e.Size;
                Rect r = new Rect(area.Origin.x + e.X * cellSize, area.Origin.y + e.Y * cellSize, s.x * cellSize, s.y * cellSize);
                DrawItem(e.Item, area.Container, r, model.HeldUid);
            }
        }

        private void DrawItem(ItemInstance item, ContainerId container, Rect area, int heldUid)
        {
            string extra = item.Uid == heldUid ? "\n<color=#ffee66>NA MÃO</color>" : null;
            DrawBox(item.Definition, item.Count, area, extra);
            _views.Add(new ItemView { Uid = item.Uid, Container = container, Area = area });
        }

        private Image DrawBox(ItemDefinition def, int count, Rect area, string extraLabel = null)
        {
            Image img = UiFactory.Image("Item_" + def.id, _itemsLayer, area.position + new Vector2(2f, 2f), area.size - new Vector2(4f, 4f), def.color);
            _spawned.Add(img.gameObject);
            UiFactory.Text("Nome", img.transform, new Vector2(4f, 3f), area.size - new Vector2(10f, 8f), 12, TextAnchor.UpperLeft).text = def.Label + extraLabel;
            if (count > 1)
                UiFactory.Text("Qtd", img.transform, new Vector2(4f, area.size.y - 24f), new Vector2(area.size.x - 12f, 18f), 14, TextAnchor.LowerRight).text = "x" + count;
            return img;
        }

        private void DrawLoot()
        {
            for (int i = _lootGridRoot.childCount - 1; i >= 0; i--)
                Destroy(_lootGridRoot.GetChild(i).gameObject);
            _lootGridRoot.SetSiblingIndex(_itemsLayer.GetSiblingIndex());

            LootSnapshot snap = _looting != null ? _looting.Current : default;
            if (snap.Kind == LootSourceKind.None)
            {
                _lootW = _lootH = 0;
                _lootTitle.text = "CHÃO";
                _lootHint.text = "<color=#999999>olhando em volta...</color>";
                return;
            }

            _lootW = snap.Width;
            _lootH = snap.Height;
            Color cellColor = snap.Kind == LootSourceKind.Container ? LootCellColor : CellColor;
            for (int y = 0; y < _lootH; y++)
            {
                for (int x = 0; x < _lootW; x++)
                    UiFactory.Image("Celula", _lootGridRoot, new Vector2(x * cellSize + 1f, y * cellSize + 1f), new Vector2(cellSize - 2f, cellSize - 2f), cellColor);
            }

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
                    DrawBox(def, d.Count, area);
                }
                _views.Add(new ItemView
                {
                    Uid = d.Uid, Area = area, Loot = true, Hidden = d.Hidden, ItemId = d.ItemId, Count = d.Count, Rotated = d.Rotated,
                });
            }

            if (snap.Kind == LootSourceKind.Container)
            {
                _lootTitle.text = string.IsNullOrEmpty(snap.Title) ? "ARMÁRIO" : snap.Title.ToUpperInvariant();
                _lootHint.text = hidden > 0
                    ? $"<color=#ffd36b>Procurando... {hidden} {(hidden == 1 ? "item" : "itens")} para identificar</color>\n<size=13>Fique com o armário aberto. Clique direito ou arraste para pegar.</size>"
                    : snap.Items.Length == 0
                        ? "Vazio.\n<size=13>Você pode guardar coisas aqui arrastando.</size>"
                        : "Tudo identificado.\n<size=13>Clique direito ou arraste para pegar.</size>";
            }
            else
            {
                _lootTitle.text = "CHÃO  <size=15><color=#aaaaaa>(por perto)</color></size>";
                _lootHint.text = snap.Items.Length == 0
                    ? "Nada no chão ou nas mesas por perto.\n<size=13>Chegue perto dos itens e abra de novo, ou eles aparecem aqui sozinhos.</size>"
                    : "Itens no chão e nas mesas ao seu redor.\n<size=13>Clique direito ou arraste para pegar. Arraste para cá para largar.</size>";
            }
        }

        private void DrawHidden(Rect area, bool searching)
        {
            Image img = UiFactory.Image("Item_Escondido", _itemsLayer, area.position + new Vector2(2f, 2f), area.size - new Vector2(4f, 4f),
                searching ? SearchingColor : HiddenColor);
            _spawned.Add(img.gameObject);
            Text q = UiFactory.Text("Interrogacao", img.transform, Vector2.zero, area.size - new Vector2(4f, 4f), 26, TextAnchor.MiddleCenter,
                searching ? new Color(1f, 0.85f, 0.4f) : new Color(0.6f, 0.6f, 0.6f));
            q.text = "?";

            if (!searching)
                return;

            // Barra de busca no pé do item (animada em UpdateSearchBar).
            float w = area.size.x - 12f;
            UiFactory.Image("Barra_Fundo", img.transform, new Vector2(4f, area.size.y - 14f), new Vector2(w, 6f), new Color(0f, 0f, 0f, 0.6f));
            _searchFill = UiFactory.Image("Barra", img.transform, new Vector2(4f, area.size.y - 14f), new Vector2(0f, 6f), new Color(1f, 0.8f, 0.3f));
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
            LoadLevel level = CarryLogic.GetLevel(w, s);
            string color = level == LoadLevel.Leve ? "#9be29b" : level == LoadLevel.Pesado ? "#ffcc55" : "#ff6655";
            _weightText.text = $"Peso: <color={color}>{w:0.0} kg</color> / {s.carryCapacity:0} kg   ({InventoryText.Describe(level)})   " +
                               $"<color=#888888>sobrecarga acima de {s.overloadedAt:0} kg, limite {s.maxWeight:0} kg</color>";
        }

        // ------------------------------------------------------------------ Mouse

        private bool LootOpen => _looting != null && _looting.Current.Kind != LootSourceKind.None;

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

                UpdateGhost(screen, p);

                if (mouse.leftButton.wasReleasedThisFrame)
                    Drop(p);
                else if (mouse.rightButton.wasPressedThisFrame)
                    CancelDrag();
                return;
            }

            ItemView? hover = ViewAt(p);
            UpdateTooltip(hover, screen);
            if (!hover.HasValue)
                return;

            ItemView h = hover.Value;
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);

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
            _dragUid = view.Uid;
            _dragFrom = view.Container;
            _ghost.gameObject.SetActive(true);
            _ghost.transform.SetAsLastSibling();
            _ghostLabel.text = _dragDef.Label + (count > 1 ? " x" + count : string.Empty);
            _tooltip.text = string.Empty;
        }

        private void CancelDrag()
        {
            _dragging = false;
            if (_ghost != null)
                _ghost.gameObject.SetActive(false);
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
            g.sizeDelta = size - new Vector2(4f, 4f);
            g.anchoredPosition = rootLocal;
            _ghostLabel.rectTransform.sizeDelta = size - new Vector2(12f, 8f);

            Color c = _dragDef.color;
            c.a = 0.55f;
            switch (Preview(p))
            {
                case DropKind.Place:
                case DropKind.LootPlace: c = Color.Lerp(c, new Color(0.3f, 1f, 0.3f, 0.7f), 0.5f); break;
                case DropKind.Merge:
                case DropKind.LootMerge: c = Color.Lerp(c, new Color(1f, 0.9f, 0.2f, 0.7f), 0.5f); break;
                case DropKind.Equip: c = Color.Lerp(c, new Color(0.3f, 0.7f, 1f, 0.7f), 0.5f); break;
                case DropKind.Drop: c = new Color(0.6f, 0.6f, 0.6f, 0.5f); break;
                case DropKind.Invalid: c = Color.Lerp(c, new Color(1f, 0.2f, 0.2f, 0.7f), 0.6f); break;
            }
            _ghost.color = c;
        }

        /// <summary>
        /// Place/Merge/Equip = numa grade do inventário; LootPlace/LootMerge = no armário; Drop = largar no chão.
        /// O que cada um faz depende de onde o item veio (inventário ou painel de loot).
        /// </summary>
        private enum DropKind { None, Place, Merge, Equip, Drop, Invalid, LootPlace, LootMerge }

        private DropKind Preview(Vector2 p) => Resolve(p, out _, out _, out _, out _);

        /// <summary>Decide o que acontece se soltar o item no ponto p (e onde).</summary>
        private DropKind Resolve(Vector2 p, out ContainerId target, out int x, out int y, out int mergeUid)
        {
            target = ContainerId.Pockets;
            x = y = 0;
            mergeUid = 0;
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

            Rect windowRect = new Rect(Vector2.zero, _window.sizeDelta);
            if (!windowRect.Contains(p))
                return _dragFromLoot ? DropKind.None : DropKind.Drop;

            Vector2Int fp = InventoryGrid.Footprint(_dragDef, _dragRotated);

            // Painel de loot
            Rect lootRect = new Rect(_lootOrigin, new Vector2(_lootW, _lootH) * cellSize);
            if (_lootW > 0 && lootRect.Contains(p))
            {
                if (_looting.Current.Kind == LootSourceKind.Ground)
                    return _dragFromLoot ? DropKind.None : DropKind.Drop;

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

            Rect slotRect = new Rect(new Vector2(_slotBox.anchoredPosition.x, -_slotBox.anchoredPosition.y), _slotBox.sizeDelta);
            if (slotRect.Contains(p))
            {
                target = ContainerId.BackpackSlot;
                if (!_dragDef.IsBackpack)
                    return DropKind.Invalid;
                return !_dragFromLoot || model.Backpack == null ? DropKind.Equip : DropKind.Invalid;
            }

            for (int i = 0; i < _clothingBoxes.Length; i++)
            {
                RectTransform box = _clothingBoxes[i];
                Rect boxRect = new Rect(new Vector2(box.anchoredPosition.x, -box.anchoredPosition.y), box.sizeDelta);
                if (!boxRect.Contains(p))
                    continue;
                ClothingSlot slot = InventoryModel.ClothingSlots[i];
                target = ContainerId.Clothing;
                x = (int)slot;
                if (!_dragDef.IsClothing || _dragDef.clothingSlot != slot)
                    return DropKind.Invalid;
                return !_dragFromLoot || model.GetClothing(slot) == null ? DropKind.Equip : DropKind.Invalid;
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
                if (under != null && under != dragged && under.Definition == _dragDef && _dragDef.IsStackable)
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
            if (_dragFromLoot)
            {
                switch (kind)
                {
                    case DropKind.Place: _looting.RequestTake(_dragUid, target, x, y, _dragRotated); break;
                    case DropKind.Merge: _looting.RequestTakeToStack(_dragUid, mergeUid); break;
                    case DropKind.Equip: _looting.RequestTake(_dragUid, target, x, 0, false); break;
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

        private void UpdateTooltip(ItemView? hover, Vector2 screen)
        {
            if (!hover.HasValue)
            {
                _tooltip.text = string.Empty;
                return;
            }

            ItemView h = hover.Value;
            if (h.Loot && h.Hidden)
            {
                _tooltip.text = "<b>Item não identificado</b>\n<color=#bbbbbb>Fique com o armário aberto: os itens são\nidentificados um por um.</color>";
            }
            else
            {
                ItemDefinition d;
                int count;
                float weight;
                string use;
                if (h.Loot)
                {
                    d = _inventory.Database != null ? _inventory.Database.Get(h.ItemId) : null;
                    if (d == null)
                        return;
                    count = h.Count;
                    weight = d.weight * count;
                    use = "Clique direito ou Ctrl+clique: pegar   |   Arrastar: pegar e posicionar";
                }
                else
                {
                    ItemInstance item = _inventory.Model.Find(h.Uid);
                    if (item == null)
                        return;
                    d = item.Definition;
                    count = item.Count;
                    weight = item.TotalWeight;
                    use = d.IsConsumable ? "Clique direito: usar"
                        : d.IsMeleeWeapon ? (item.Uid == _inventory.Model.HeldUid ? "Clique direito: guardar arma" : "Clique direito: segurar")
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
                if (d.heal > 0f) effects += $" +{d.heal:0} vida";
                if (d.cureInfection > 0f) effects += $" <color=#9fe0a0>-{d.cureInfection:0}% infecção</color>";
                if (d.curePoison > 0f) effects += $" <color=#9fe0a0>-{d.curePoison:0}% intoxicação</color>";
                if (d.poison > 0f && d.poisonChance > 0f) effects += $" <color=#d0c060>{d.poisonChance * 100f:0}% de chance de intoxicar</color>";
                if (d.IsMeleeWeapon) effects += $" dano {d.meleeDamage:0}";
                if (d.IsBackpack) effects += $" espaço {d.backpackWidth}x{d.backpackHeight}";
                if (d.IsClothing) effects += $" {InventoryText.SlotName(d.clothingSlot).ToLowerInvariant()}, +{d.warmth:0} °C no frio";

                _tooltip.text = $"<b>{d.displayName}</b>{(count > 1 ? " x" + count : "")}\n" +
                                $"{d.width}x{d.height}  |  {weight:0.00} kg{effects}\n" +
                                (string.IsNullOrEmpty(d.description) ? "" : $"<color=#bbbbbb>{d.description}</color>\n") +
                                $"<color=#ffee88>{use}</color>";
            }

            RectTransform rootRt = (RectTransform)_root.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, screen, null, out Vector2 rootLocal);
            RectTransform t = _tooltip.rectTransform;
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.pivot = new Vector2(0f, 1f);
            t.anchoredPosition = rootLocal + new Vector2(18f, -18f);
            // Perto da borda direita, mostra a dica do lado esquerdo do mouse.
            if (rootLocal.x > rootRt.rect.width * 0.5f - 360f)
                t.anchoredPosition = rootLocal + new Vector2(-338f, -18f);
            t.SetAsLastSibling();
        }
    }
}
