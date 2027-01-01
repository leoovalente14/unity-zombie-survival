using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela de fabricar (apresentação pura), provisória: no futuro entra como uma aba do inventário.
    /// O abre/fecha | clique escolhe a receita | roda do mouse rola a lista. Fechar cancela o que estiver sendo feito.
    /// Só mostra e pede: quem decide é o servidor (PlayerCrafting).
    /// </summary>
    public sealed class CraftingView : MonoBehaviour
    {
        private const float Pad = 24f;
        private const float ListW = 440f;
        private const float DetailX = ListW + 20f;
        private const float DetailW = 620f;
        private const float ListTop = 76f;
        private const float RowH = 58f;
        private const int VisibleRows = 11;
        private static readonly Vector2 WindowSize = new Vector2(DetailX + DetailW, 740f);
        private static readonly Rect MinusArea = new Rect(DetailX + Pad, 658f, 48f, 52f);
        private static readonly Rect PlusArea = new Rect(DetailX + Pad + 124f, 658f, 48f, 52f);
        private static readonly Rect MainArea = new Rect(DetailX + Pad + 192f, 658f, DetailW - Pad * 2f - 192f, 52f);

        private static readonly Color Green = new Color(0.55f, 0.9f, 0.5f);
        private static readonly Color Red = new Color(1f, 0.5f, 0.42f);
        private static readonly Color DisabledColor = new Color(0.25f, 0.28f, 0.29f, 0.9f);

        private struct Row
        {
            public RecipeDefinition Recipe;
            public bool Ready;
        }

        private GameObject _root;
        private RectTransform _window;
        private BackgroundBlur _blur;
        private RectTransform _listRoot;
        private RectTransform _detailRoot;
        private RectTransform _progressFill;
        private Text _progressText;
        private Text _message;
        private float _messageUntil;

        private PlayerInventory _inventory;
        private PlayerCrafting _crafting;
        private InventoryView _inventoryView;
        private readonly List<Row> _rows = new List<Row>();
        private RecipeDefinition _selected;
        private int _firstRow;
        private int _count = 1;
        private int _max;
        private bool _open;
        private bool _dirty;

        public bool IsOpen => _open;

        public static CraftingView Create(Transform canvas)
        {
            RectTransform rt = UiFactory.Rect("Tela_Fabricar", canvas, Vector2.zero, Vector2.zero);
            UiFactory.Stretch(rt);
            return rt.gameObject.AddComponent<CraftingView>();
        }

        private void Awake()
        {
            _root = UiFactory.Rect("Fabricar", transform, Vector2.zero, Vector2.zero).gameObject;
            UiFactory.Stretch((RectTransform)_root.transform);
            _blur = gameObject.AddComponent<BackgroundBlur>();
            _blur.enabled = false;
            _blur.AddFullScreen(_root.transform);
            UiFactory.Stretch(UiFactory.Image("Fundo", _root.transform, Vector2.zero, Vector2.zero, new Color(0.04f, 0.055f, 0.055f, 0.2f)).rectTransform);

            _window = UiFactory.Rect("Janela", _root.transform, Vector2.zero, WindowSize);
            _window.anchorMin = _window.anchorMax = new Vector2(0.5f, 0.5f);
            _window.anchoredPosition = new Vector2(-WindowSize.x * 0.5f, WindowSize.y * 0.5f);

            Panel("Painel_Receitas", 0f, ListW);
            Panel("Painel_Detalhe", DetailX, DetailW);
            Label(_window, "FABRICAR", Pad, 22f, ListW, 25, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            _listRoot = UiFactory.Rect("Receitas", _window, Vector2.zero, WindowSize);
            _detailRoot = UiFactory.Rect("Detalhe", _window, Vector2.zero, WindowSize);
            _message = Label(_window, string.Empty, DetailX + Pad, 580f, DetailW - Pad * 2f, 17, TextAnchor.MiddleLeft, Color.white);

            Text help = UiFactory.Text("Ajuda", _root.transform, Vector2.zero, Vector2.zero, 17, TextAnchor.MiddleCenter);
            UiFactory.Anchor(help.rectTransform, new Vector2(0.5f, 0f), new Vector2(1200f, 28f), new Vector2(0f, 30f));
            help.text = "Clique: escolher     |     O: fechar (cancela)     |     Tab: inventário";
            _root.SetActive(false);
        }

        private void OnDestroy() => Bind(null, null);

        private void Bind(PlayerInventory inventory, PlayerCrafting crafting)
        {
            if (_inventory != null)
                _inventory.Changed -= OnChanged;
            if (_crafting != null)
            {
                _crafting.ProgressChanged -= OnChanged;
                _crafting.Crafted -= OnCrafted;
                _crafting.Failed -= OnFailed;
            }
            _inventory = inventory;
            _crafting = crafting;
            if (_inventory != null)
                _inventory.Changed += OnChanged;
            if (_crafting != null)
            {
                _crafting.ProgressChanged += OnChanged;
                _crafting.Crafted += OnCrafted;
                _crafting.Failed += OnFailed;
            }
            _dirty = true;
        }

        private void OnChanged() => _dirty = true;
        private void OnCrafted(RecipeDefinition r, bool dropped)
        {
            string what = r.washes != null ? "bandagens limpas" : r.outputCount > 1 ? $"{r.output.displayName} x{r.outputCount}" : r.output.displayName;
            ShowMessage(dropped ? $"Pronto: {what}. Não coube tudo: caiu no chão" : $"Pronto: {what}", dropped ? InventoryView.Accent : Green);
        }

        private void OnFailed(CraftResult r) => ShowMessage(CraftingLogic.Describe(r), Red);

        private void ShowMessage(string text, Color color)
        {
            _message.text = text;
            _message.color = color;
            _messageUntil = Time.time + 3f;
            _dirty = true;
        }

        // ------------------------------------------------------------------ Abrir / fechar

        public void Open()
        {
            if (_open || _inventory == null || _crafting == null || _crafting.Book == null)
                return;
            if (_inventoryView != null && _inventoryView.IsOpen)
                _inventoryView.Close();
            _open = true;
            _messageUntil = 0f;
            Show(true);
            PlayerCameraRig.Instance?.SetMenuOpen(true);
            Redraw();
        }

        public void Close()
        {
            Hide();
            PlayerCameraRig.Instance?.SetMenuOpen(false);
        }

        /// <summary>Some sem mexer no mouse (o inventário abriu por cima e agora é dele).</summary>
        private void Hide()
        {
            if (!_open)
                return;
            _open = false;
            Show(false);
            if (_crafting != null && _crafting.Current != null)
                _crafting.RequestCancel();
        }

        private void Show(bool visible)
        {
            _root.SetActive(visible);
            _blur.enabled = visible;
        }

        /// <summary>Escolhe uma receita (como o clique na lista).</summary>
        public void Select(RecipeDefinition recipe)
        {
            _selected = recipe;
            _count = 1;
            _messageUntil = 0f;
            _dirty = true;
        }

        private void Update()
        {
            if (_inventory != PlayerInventory.Local || _crafting != PlayerCrafting.Local)
                Bind(PlayerInventory.Local, PlayerCrafting.Local);
            if (_inventoryView == null)
                _inventoryView = FindAnyObjectByType<InventoryView>();

            Keyboard kb = Keyboard.current;
            bool dead = PlayerVitals.Local == null || PlayerVitals.Local.IsDead;
            bool toggle = kb != null && kb.oKey.wasPressedThisFrame;
            if (!_open)
            {
                if (toggle && !dead)
                    Open();
                return;
            }

            if (_inventoryView != null && _inventoryView.IsOpen)
            {
                Hide();
                return;
            }
            if (dead || toggle || _crafting == null || (kb != null && kb.escapeKey.wasPressedThisFrame))
            {
                Close();
                return;
            }

            if (_messageUntil > 0f && Time.time >= _messageUntil)
            {
                _messageUntil = 0f;
                _dirty = true;
            }
            HandleMouse();
            if (_dirty)
                Redraw();
            UpdateProgress();
        }

        // ------------------------------------------------------------------ Mouse

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_window, mouse.position.ReadValue(), null, out Vector2 local);
            Vector2 p = new Vector2(local.x, -local.y);

            float wheel = mouse.scroll.ReadValue().y;
            int lastFirst = Mathf.Max(0, _rows.Count - VisibleRows);
            if (wheel != 0f && lastFirst > 0 && p.x < ListW)
            {
                _firstRow = Mathf.Clamp(_firstRow - (int)Mathf.Sign(wheel), 0, lastFirst);
                _dirty = true;
            }

            if (!mouse.leftButton.wasPressedThisFrame)
                return;
            bool busy = _crafting.Current != null;
            if (MainArea.Contains(p))
            {
                if (busy)
                    _crafting.RequestCancel();
                else if (_selected != null)
                    _crafting.RequestCraft(_selected, _count); // sem material, o servidor responde o motivo
            }
            else if (busy)
            {
                return; // enquanto fabrica, só dá para cancelar
            }
            else if (MinusArea.Contains(p))
            {
                _count--;
                _dirty = true;
            }
            else if (PlusArea.Contains(p))
            {
                _count++;
                _dirty = true;
            }
            else
            {
                int i = Mathf.FloorToInt((p.y - ListTop) / RowH);
                if (p.x >= Pad && p.x <= ListW - Pad && i >= 0 && i < VisibleRows && _firstRow + i < _rows.Count)
                    Select(_rows[_firstRow + i].Recipe);
            }
        }

        // ------------------------------------------------------------------ Desenho

        private void Redraw()
        {
            _dirty = false;
            Clear(_listRoot);
            Clear(_detailRoot);
            _progressFill = null;

            _rows.Clear();
            foreach (RecipeDefinition r in _crafting.Book.Recipes)
            {
                if (r != null)
                    _rows.Add(new Row { Recipe = r, Ready = Check(r) == CraftResult.Ok });
            }
            if (_rows.Count == 0)
                return;
            if (_crafting.Current != null)
                _selected = _crafting.Current;
            if (_selected == null)
                _selected = _rows[0].Recipe;

            _firstRow = Mathf.Clamp(_firstRow, 0, Mathf.Max(0, _rows.Count - VisibleRows));
            for (int i = 0; i < VisibleRows && _firstRow + i < _rows.Count; i++)
                DrawRow(_rows[_firstRow + i], ListTop + i * RowH);
            DrawDetail(_selected);
        }

        private CraftResult Check(RecipeDefinition r) => CraftingLogic.Check(_inventory.Model, r, _inventory.Database);

        private void DrawRow(Row row, float y)
        {
            bool selected = row.Recipe == _selected;
            Vector2 pos = new Vector2(Pad, y), size = new Vector2(ListW - Pad * 2f, RowH - 6f);
            UiShapes.Fill("Receita", _listRoot, pos, size, InventoryView.SlotColor, 6);
            UiShapes.Outline("Contorno", _listRoot, pos, size, selected ? InventoryView.Accent : InventoryView.LineColor, 6);
            Icon(_listRoot, row.Recipe.IconItem, pos + new Vector2(8f, 5f), 42f).color = new Color(1f, 1f, 1f, row.Ready ? 1f : 0.45f);
            Label(_listRoot, row.Recipe.Title, Pad + 62f, y + 13f, size.x - 70f, 18, TextAnchor.MiddleLeft,
                row.Ready ? Color.white : new Color(0.62f, 0.66f, 0.65f));
        }

        private void DrawDetail(RecipeDefinition recipe)
        {
            float x = DetailX + Pad, w = DetailW - Pad * 2f;
            UiShapes.Fill("Resultado", _detailRoot, new Vector2(x, 24f), Vector2.one * 120f, InventoryView.SlotColor, 6);
            UiShapes.Outline("Contorno", _detailRoot, new Vector2(x, 24f), Vector2.one * 120f, InventoryView.LineColor, 6);
            Icon(_detailRoot, recipe.output, new Vector2(x + 8f, 32f), 104f);
            Label(_detailRoot, recipe.Title, x + 140f, 26f, w - 140f, 25, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            string gives = recipe.washes != null ? "Limpa a pilha inteira" : $"Resultado: {recipe.output.displayName} x{recipe.outputCount}";
            Label(_detailRoot, $"{gives}     |     {recipe.seconds:0.#} s", x + 140f, 64f, w - 140f, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
            Label(_detailRoot, recipe.output.description, x + 140f, 92f, w - 140f, 16, TextAnchor.UpperLeft, InventoryView.SoftText);

            Label(_detailRoot, "Precisa de", x, 168f, w, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
            float y = 198f;
            foreach (CraftRequirement r in CraftingLogic.GetRequirements(_inventory.Model, recipe, _inventory.Database))
            {
                UiShapes.Fill("Material", _detailRoot, new Vector2(x, y), new Vector2(w, 52f), InventoryView.SlotColor, 6);
                Icon(_detailRoot, r.Item, new Vector2(x + 8f, y + 5f), 42f);
                Label(_detailRoot, r.Name, x + 62f, y + 13f, w - 250f, 18, TextAnchor.MiddleLeft, Color.white);
                string amount = r.IsTool ? (r.Met ? "tem (não gasta)" : "falta (não gasta)") : $"{r.Have} / {r.Need}";
                Label(_detailRoot, amount, x + w - 190f, y + 13f, 176f, 18, TextAnchor.MiddleRight, r.Met ? Green : Red);
                y += 58f;
            }

            bool busy = _crafting.Current != null;
            _max = CraftingLogic.MaxCrafts(_inventory.Model, recipe, _inventory.Database);
            CraftResult check = Check(recipe);
            if (!busy)
            {
                _count = Mathf.Clamp(_count, 1, Mathf.Max(1, _max));
                DrawButton(MinusArea, "-", _count > 1, InventoryView.SlotColor, Color.white);
                DrawButton(PlusArea, "+", _count < _max, InventoryView.SlotColor, Color.white);
                Label(_detailRoot, _count.ToString(), MinusArea.xMax, MinusArea.y + 12f, PlusArea.x - MinusArea.xMax, 22, TextAnchor.MiddleCenter, Color.white);
            }
            else
            {
                Label(_detailRoot, _crafting.Remaining > 1 ? $"Faltam {_crafting.Remaining}" : "Último", MinusArea.x, MinusArea.y + 13f, PlusArea.xMax - MinusArea.x, 18, TextAnchor.MiddleCenter, Color.white);
            }
            DrawButton(MainArea, busy ? "Cancelar" : "Fabricar", busy || check == CraftResult.Ok, InventoryView.Accent, InventoryView.DarkText);

            if (_messageUntil <= 0f)
            {
                _message.text = busy ? string.Empty : CraftingLogic.Describe(check);
                _message.color = check == CraftResult.Ok ? Green : Red;
            }

            UiShapes.Fill("Barra_Fundo", _detailRoot, new Vector2(x, 622f), new Vector2(w, 18f), new Color(0f, 0f, 0f, 0.6f), 4);
            _progressFill = UiShapes.Fill("Barra", _detailRoot, new Vector2(x, 622f), new Vector2(0f, 18f), InventoryView.Accent, 4).rectTransform;
            _progressText = Label(_detailRoot, string.Empty, x, 618f, w, 14, TextAnchor.MiddleCenter, Color.white);
            UpdateProgress();
        }

        private void UpdateProgress()
        {
            if (_progressFill == null)
                return;
            float progress = _crafting.Progress;
            _progressFill.sizeDelta = new Vector2((DetailW - Pad * 2f) * progress, 18f);
            _progressFill.gameObject.SetActive(progress > 0.02f); // mais estreita que os cantos ficaria deformada
            _progressText.text = _crafting.Current != null ? $"{(1f - progress) * _crafting.Current.seconds:0.0} s" : string.Empty;
        }

        private void DrawButton(Rect area, string text, bool enabled, Color color, Color textColor)
        {
            UiShapes.Fill("Botao_" + text, _detailRoot, area.position, area.size, enabled ? color : DisabledColor, 6);
            Text t = Label(_detailRoot, text, area.x, area.y + 11f, area.width, 21, TextAnchor.MiddleCenter, enabled ? textColor : new Color(0.6f, 0.63f, 0.62f));
            t.fontStyle = FontStyle.Bold;
            t.GetComponent<Shadow>().enabled = !enabled || textColor == Color.white;
        }

        private void Panel(string panelName, float x, float width)
        {
            Vector2 pos = new Vector2(x, 0f), size = new Vector2(width, WindowSize.y);
            RectTransform glass = _blur.AddPanel(panelName, _window, pos, size, 9);
            UiFactory.Stretch(UiFactory.Image("Cor", glass, Vector2.zero, Vector2.one, InventoryView.GlassColor).rectTransform);
            UiShapes.Outline(panelName + "_Contorno", _window, pos, size, InventoryView.BorderColor, 9);
        }

        private static Image Icon(Transform parent, ItemDefinition item, Vector2 pos, float size)
        {
            Image img = UiFactory.Image("Icone", parent, pos, Vector2.one * size, Color.white);
            img.preserveAspect = true;
            img.sprite = item != null ? item.icon : null;
            img.enabled = img.sprite != null;
            return img;
        }

        private static Text Label(Transform parent, string text, float x, float y, float width, int size, TextAnchor anchor, Color color)
        {
            Text t = UiFactory.Text("Texto", parent, new Vector2(x, y), new Vector2(width, size + 8f), size, anchor, color);
            t.text = text;
            return t;
        }

        private static void Clear(RectTransform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
                Destroy(root.GetChild(i).gameObject);
        }
    }
}
