using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela do inventário (apresentação pura): desenha a cópia local do inventário e transforma
    /// cliques/arrastos em PEDIDOS ao servidor (PlayerInventory.Request...). Não muda nada sozinha.
    ///
    /// Tab ou I abre/fecha | arrastar move | R gira enquanto arrasta | clique direito usa/segura/veste
    /// soltar em item igual junta a pilha | soltar fora da janela larga no chão.
    /// A tela é criada por código para ficar fácil de ajustar no protótipo.
    /// </summary>
    public sealed class InventoryView : MonoBehaviour
    {
        [SerializeField] private float cellSize = 50f;

        private const float Pad = 20f;
        private static readonly Color CellColor = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color WindowColor = new Color(0.08f, 0.09f, 0.1f, 0.94f);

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
        }

        private RectTransform _window;
        private GameObject _root;
        private Text _weightText;
        private Text _messageText;
        private Text _tooltip;
        private Text _backpackTitle;
        private Text _backpackGridTitle;
        private RectTransform _slotBox;
        private RectTransform _itemsLayer;
        private Image _ghost;
        private Text _ghostLabel;

        private GridArea _pockets;
        private GridArea _backpack;
        private readonly List<ItemView> _views = new List<ItemView>();
        private readonly List<GameObject> _spawned = new List<GameObject>();

        private PlayerInventory _inventory;
        private bool _open;
        private float _messageTimer;
        private bool _dirty;

        // Arrasto
        private bool _dragging;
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

        private void OnDestroy() => Bind(null);

        private void Update()
        {
            if (_inventory != PlayerInventory.Local)
                Bind(PlayerInventory.Local);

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

        private void SetOpen(bool open)
        {
            _open = open;
            _root.SetActive(open);
            CancelDrag();
            if (PlayerCameraRig.Instance != null)
                PlayerCameraRig.Instance.SetMenuOpen(open);
            if (open)
                Redraw();
        }

        private void OnChanged() => _dirty = true;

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

            float pocketsW = 6 * cellSize, gridW = 7 * cellSize;
            Vector2 size = new Vector2(Pad * 3 + Mathf.Max(pocketsW, 4 * cellSize) + gridW, 600f);
            Image window = UiFactory.Image("Janela", _root.transform, Vector2.zero, size, WindowColor);
            _window = window.rectTransform;
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.pivot = new Vector2(0f, 1f);
            _window.anchoredPosition = new Vector2(-size.x * 0.5f, size.y * 0.5f);

            UiFactory.Text("Titulo", _window, new Vector2(Pad, 12f), new Vector2(size.x - Pad * 2, 30f), 24, TextAnchor.UpperLeft).text =
                "INVENTÁRIO  <size=15><color=#aaaaaa>(Tab ou I fecha)</color></size>";
            _weightText = UiFactory.Text("Peso", _window, new Vector2(Pad, 46f), new Vector2(size.x - Pad * 2, 24f), 17, TextAnchor.UpperLeft);

            float leftX = Pad;
            float rightX = Pad * 2 + Mathf.Max(pocketsW, 4 * cellSize);

            UiFactory.Text("Titulo_Bolsos", _window, new Vector2(leftX, 84f), new Vector2(300f, 22f), 16, TextAnchor.UpperLeft).text = "Bolsos";
            _backpackTitle = UiFactory.Text("Titulo_Mochila", _window, new Vector2(leftX, 250f), new Vector2(320f, 22f), 16, TextAnchor.UpperLeft);
            _slotBox = UiFactory.Image("Espaco_Mochila", _window, new Vector2(leftX, 275f), new Vector2(4 * cellSize, 4 * cellSize), new Color(1f, 1f, 1f, 0.05f)).rectTransform;
            _backpackGridTitle = UiFactory.Text("Titulo_ConteudoMochila", _window, new Vector2(rightX, 84f), new Vector2(gridW, 22f), 16, TextAnchor.UpperLeft);

            _pockets = new GridArea { Container = ContainerId.Pockets, Origin = new Vector2(leftX, 110f) };
            _backpack = new GridArea { Container = ContainerId.Backpack, Origin = new Vector2(rightX, 110f) };

            _itemsLayer = UiFactory.Rect("Itens", _window, Vector2.zero, size);

            UiFactory.Text("Ajuda", _window, new Vector2(Pad, size.y - 70f), new Vector2(size.x - Pad * 2, 60f), 14, TextAnchor.UpperLeft,
                new Color(0.75f, 0.75f, 0.75f)).text =
                "Arrastar: mover   |   R (arrastando): girar   |   Clique direito: comer/beber/curar, segurar arma, vestir mochila\n" +
                "Soltar em cima de item igual: juntar pilha   |   Soltar fora da janela: largar no chão";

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
                Vector2 slot = _slotBox.sizeDelta;
                Vector2Int fp = InventoryGrid.Footprint(backpack.Definition, false);
                float scale = Mathf.Min(1f, slot.x / (fp.x * cellSize), slot.y / (fp.y * cellSize));
                Vector2 itemSize = new Vector2(fp.x, fp.y) * cellSize * scale;
                Vector2 slotPos = new Vector2(_slotBox.anchoredPosition.x, -_slotBox.anchoredPosition.y);
                Rect area = new Rect(slotPos + (slot - itemSize) * 0.5f, itemSize);
                DrawItem(backpack, ContainerId.BackpackSlot, area, model.HeldUid);
            }
            else
            {
                _backpackGridTitle.text = "Sem mochila: só os bolsos.\n<size=14><color=#999999>Arraste uma mochila para o quadro da esquerda ou clique direito nela.</color></size>";
                _backpack.Width = 0;
                if (_backpack.Root != null)
                    _backpack.Root.gameObject.SetActive(false);
            }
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
            ItemDefinition def = item.Definition;
            Image img = UiFactory.Image("Item_" + def.id, _itemsLayer, area.position + new Vector2(2f, 2f), area.size - new Vector2(4f, 4f), def.color);
            _spawned.Add(img.gameObject);

            string label = def.Label;
            if (item.Uid == heldUid)
                label += "\n<color=#ffee66>NA MÃO</color>";
            UiFactory.Text("Nome", img.transform, new Vector2(4f, 3f), area.size - new Vector2(10f, 8f), 12, TextAnchor.UpperLeft).text = label;
            if (item.Count > 1)
                UiFactory.Text("Qtd", img.transform, new Vector2(4f, area.size.y - 24f), new Vector2(area.size.x - 12f, 18f), 14, TextAnchor.LowerRight).text = "x" + item.Count;

            _views.Add(new ItemView { Uid = item.Uid, Container = container, Area = area });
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

            if (hover.HasValue && mouse.leftButton.wasPressedThisFrame)
                StartDrag(hover.Value);
            else if (hover.HasValue && mouse.rightButton.wasPressedThisFrame)
                _inventory.RequestUse(hover.Value.Uid);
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
            ItemInstance item = _inventory.Model.Find(view.Uid);
            if (item == null)
                return;

            _dragging = true;
            _dragUid = view.Uid;
            _dragFrom = view.Container;
            _dragDef = item.Definition;
            _dragRotated = false;
            InventoryGrid grid = _inventory.Model.GetGrid(view.Container);
            if (grid != null && grid.TryGetEntry(item, out GridEntry entry))
                _dragRotated = entry.Rotated;

            _ghost.gameObject.SetActive(true);
            _ghost.transform.SetAsLastSibling();
            _ghostLabel.text = _dragDef.Label + (item.Count > 1 ? " x" + item.Count : string.Empty);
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
                case DropKind.Place: c = Color.Lerp(c, new Color(0.3f, 1f, 0.3f, 0.7f), 0.5f); break;
                case DropKind.Merge: c = Color.Lerp(c, new Color(1f, 0.9f, 0.2f, 0.7f), 0.5f); break;
                case DropKind.Equip: c = Color.Lerp(c, new Color(0.3f, 0.7f, 1f, 0.7f), 0.5f); break;
                case DropKind.Drop: c = new Color(0.6f, 0.6f, 0.6f, 0.5f); break;
                case DropKind.Invalid: c = Color.Lerp(c, new Color(1f, 0.2f, 0.2f, 0.7f), 0.6f); break;
            }
            _ghost.color = c;
        }

        private enum DropKind { None, Place, Merge, Equip, Drop, Invalid }

        private DropKind Preview(Vector2 p) => Resolve(p, out _, out _, out _, out _);

        /// <summary>Decide o que acontece se soltar o item no ponto p (e onde).</summary>
        private DropKind Resolve(Vector2 p, out ContainerId target, out int x, out int y, out int mergeUid)
        {
            target = ContainerId.Pockets;
            x = y = 0;
            mergeUid = 0;
            InventoryModel model = _inventory.Model;
            ItemInstance dragged = model.Find(_dragUid);
            if (dragged == null)
                return DropKind.None;

            Rect windowRect = new Rect(Vector2.zero, _window.sizeDelta);
            if (!windowRect.Contains(p))
                return DropKind.Drop;

            Rect slotRect = new Rect(new Vector2(_slotBox.anchoredPosition.x, -_slotBox.anchoredPosition.y), _slotBox.sizeDelta);
            if (slotRect.Contains(p))
            {
                target = ContainerId.BackpackSlot;
                return _dragDef.IsBackpack ? DropKind.Equip : DropKind.Invalid;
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
                Vector2Int fp = InventoryGrid.Footprint(_dragDef, _dragRotated);
                Vector2 topLeft = p - new Vector2(fp.x, fp.y) * cellSize * 0.5f;
                x = Mathf.RoundToInt((topLeft.x - area.Origin.x) / cellSize);
                y = Mathf.RoundToInt((topLeft.y - area.Origin.y) / cellSize);
                bool ok = grid.CanPlace(_dragDef, x, y, _dragRotated, dragged) && !(dragged == model.Backpack && area.Container == ContainerId.Backpack);
                return ok ? DropKind.Place : DropKind.Invalid;
            }
            return DropKind.None;
        }

        private void Drop(Vector2 p)
        {
            DropKind kind = Resolve(p, out ContainerId target, out int x, out int y, out int mergeUid);
            switch (kind)
            {
                case DropKind.Place: _inventory.RequestMove(_dragUid, target, x, y, _dragRotated); break;
                case DropKind.Merge: _inventory.RequestMerge(_dragUid, mergeUid); break;
                case DropKind.Equip: _inventory.RequestMove(_dragUid, ContainerId.BackpackSlot, 0, 0, false); break;
                case DropKind.Drop: _inventory.RequestDrop(_dragUid); break;
                case DropKind.Invalid: ShowMessage("Não cabe aí"); break;
            }
            CancelDrag();
        }

        private void UpdateTooltip(ItemView? hover, Vector2 screen)
        {
            if (!hover.HasValue)
            {
                _tooltip.text = string.Empty;
                return;
            }

            ItemInstance item = _inventory.Model.Find(hover.Value.Uid);
            if (item == null)
                return;

            ItemDefinition d = item.Definition;
            string use = d.IsConsumable ? "Clique direito: usar"
                : d.IsMeleeWeapon ? (item.Uid == _inventory.Model.HeldUid ? "Clique direito: guardar arma" : "Clique direito: segurar")
                : d.IsBackpack && hover.Value.Container != ContainerId.BackpackSlot ? "Clique direito: vestir"
                : string.Empty;
            string effects = string.Empty;
            if (d.food > 0f) effects += $" +{d.food:0} fome";
            if (d.water > 0f) effects += $" +{d.water:0} sede";
            if (d.heal > 0f) effects += $" +{d.heal:0} vida";
            if (d.IsMeleeWeapon) effects += $" dano {d.meleeDamage:0}";
            if (d.IsBackpack) effects += $" espaço {d.backpackWidth}x{d.backpackHeight}";

            _tooltip.text = $"<b>{d.displayName}</b>{(item.Count > 1 ? " x" + item.Count : "")}\n" +
                            $"{d.width}x{d.height}  |  {item.TotalWeight:0.00} kg{effects}\n" +
                            (string.IsNullOrEmpty(d.description) ? "" : $"<color=#bbbbbb>{d.description}</color>\n") +
                            $"<color=#ffee88>{use}</color>";

            RectTransform rootRt = (RectTransform)_root.transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rootRt, screen, null, out Vector2 rootLocal);
            RectTransform t = _tooltip.rectTransform;
            t.anchorMin = t.anchorMax = new Vector2(0.5f, 0.5f);
            t.pivot = new Vector2(0f, 1f);
            t.anchoredPosition = rootLocal + new Vector2(18f, -18f);
            t.SetAsLastSibling();
        }
    }
}
