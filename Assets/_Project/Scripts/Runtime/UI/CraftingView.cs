using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela de fabricar (apresentação pura), dentro da janela do Tab: receitas à esquerda e detalhe à direita.
    /// Quem abre, fecha e desenha o inventário no meio é a InventoryView. Esconder cancela o que estiver sendo feito.
    /// Clique escolhe a receita | roda do mouse rola a lista | ícones filtram.
    /// Só mostra e pede: quem decide é o servidor (PlayerCrafting).
    /// </summary>
    public sealed class CraftingView : MonoBehaviour
    {
        // Medidas da janela do inventário (x direita, y baixo).
        private const float Pad = InventoryView.Pad;
        private const float Top = InventoryView.Top;
        private const float ListW = InventoryView.PanelW;
        private const float DetailX = InventoryView.LootX + Pad;
        private const float DetailW = InventoryView.LootW - Pad * 2f;
        private const float ListTop = Top + 138f;
        private const float RowH = 57f;
        private const int VisibleRows = 11;
        private const float BarY = Top + 702f;
        private static readonly Rect MinusArea = new Rect(DetailX, Top + 740f, 52f, 56f);
        private static readonly Rect PlusArea = new Rect(DetailX + 128f, Top + 740f, 52f, 56f);
        private static readonly Rect MainArea = new Rect(DetailX + 200f, Top + 740f, DetailW - 200f, 56f);
        private static readonly Rect ReadyArea = new Rect(Pad, Top + 774f, 300f, 30f);

        private static readonly Color Green = new Color(0.55f, 0.9f, 0.5f);
        private static readonly Color Red = new Color(1f, 0.5f, 0.42f);
        private static readonly Color Faded = new Color(0.62f, 0.66f, 0.65f);
        private static readonly Color DisabledColor = new Color(0.25f, 0.28f, 0.29f, 0.9f);

        private struct Row
        {
            public RecipeDefinition Recipe;
            public CraftResult Result;
        }

        private RectTransform _listRoot;
        private RectTransform _detailRoot;
        private RectTransform _progressFill;
        private Text _progressText;
        private string _message;
        private Color _messageColor;
        private float _messageUntil;

        private PlayerInventory _inventory;
        private PlayerCrafting _crafting;
        private readonly List<Row> _rows = new List<Row>();
        private RecipeDefinition _selected;
        private RecipeGroup _group;
        private bool _onlyReady;
        private int _firstRow;
        private int _count = 1;
        private int _max;
        private bool _dirty;
        private Text _title;
        private BenchKind _bench;
        private int _nearBenches;

        /// <summary>A receita mostrada no detalhe (o inventário destaca os itens que ela usa).</summary>
        public RecipeDefinition Selected => _selected;
        public bool IsOpen => gameObject.activeInHierarchy;

        public event Action SelectionChanged;

        internal static CraftingView Create(Transform window, Vector2 size, BackgroundBlur blur)
        {
            RectTransform rt = UiFactory.Rect("Tela_Fabricar", window, Vector2.zero, size);
            CraftingView view = rt.gameObject.AddComponent<CraftingView>();
            InventoryView.BuildGlass(blur, rt, "Painel_Receitas", new Vector2(0f, Top), new Vector2(ListW, InventoryView.PanelH));
            InventoryView.BuildGlass(blur, rt, "Painel_Detalhe", new Vector2(InventoryView.LootX, Top), new Vector2(InventoryView.LootW, InventoryView.PanelH));
            view._title = Label(rt, string.Empty, Pad, Top + 22f, ListW, 25, TextAnchor.UpperLeft, Color.white);
            view._title.fontStyle = FontStyle.Bold;
            view._listRoot = UiFactory.Rect("Receitas", rt, Vector2.zero, size);
            view._detailRoot = UiFactory.Rect("Detalhe", rt, Vector2.zero, size);
            return view;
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
            string what = r.repairsHeld ? "arma como nova" : r.washes != null ? "bandagens limpas" : r.outputCount > 1 ? $"{r.output.displayName} x{r.outputCount}" : r.output.displayName;
            ShowMessage(dropped ? $"Pronto: {what}. Não coube tudo: caiu no chão" : $"Pronto: {what}", dropped ? InventoryView.Accent : Green);
        }

        private void OnFailed(CraftResult r) => ShowMessage(CraftingLogic.Describe(r), Red);

        private void ShowMessage(string text, Color color)
        {
            _message = text;
            _messageColor = color;
            _messageUntil = Time.time + 3f;
            _dirty = true;
        }

        /// <summary>Chamado pela InventoryView ao trocar de tela, abrir ou fechar.</summary>
        internal void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            _messageUntil = 0f;
            _bench = BenchKind.Nenhuma;
            if (!visible)
            {
                if (_crafting != null && _crafting.Current != null)
                    _crafting.RequestCancel();
                return;
            }
            BindLocal();
            Redraw();
        }

        /// <summary>Escolhe uma receita (como o clique na lista).</summary>
        public void Select(RecipeDefinition recipe)
        {
            _count = 1;
            _messageUntil = 0f;
            SetSelected(recipe);
            _dirty = true;
        }

        /// <summary>Mostra só as receitas desta bancada, até clicar num filtro.</summary>
        internal void ShowBench(BenchKind kind)
        {
            SetFilter(RecipeGroup.Todas, false);
            _bench = kind;
            _selected = null;
            Redraw();
        }

        private void SetSelected(RecipeDefinition recipe)
        {
            if (_selected == recipe)
                return;
            _selected = recipe;
            SelectionChanged?.Invoke();
        }

        private void BindLocal()
        {
            if (_inventory != PlayerInventory.Local || _crafting != PlayerCrafting.Local)
                Bind(PlayerInventory.Local, PlayerCrafting.Local);
        }

        private bool Ready => _inventory != null && _inventory.Model != null && _crafting != null && _crafting.Book != null;

        private void Update()
        {
            BindLocal();
            if (!Ready)
                return;
            if (_messageUntil > 0f && Time.time >= _messageUntil)
            {
                _messageUntil = 0f;
                _dirty = true;
            }
            int near = Workbench.Near(_crafting.transform.position).Bits;
            if (near != _nearBenches) // andou para perto ou para longe de uma bancada
            {
                _nearBenches = near;
                _dirty = true;
            }
            HandleMouse();
            if (_dirty)
                Redraw();
            UpdateProgress();
        }

        // ------------------------------------------------------------------ Mouse

        private static Rect GroupArea(int i) => new Rect(Pad + i * 61f, Top + 69f, 55f, 52f);

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
                return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, mouse.position.ReadValue(), null, out Vector2 local);
            Vector2 p = new Vector2(local.x, -local.y);

            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f && p.x >= 0f && p.x < ListW)
            {
                _firstRow -= (int)Mathf.Sign(wheel); // o Redraw limita
                _dirty = true;
            }
            if (mouse.leftButton.wasPressedThisFrame)
                Click(p);
        }

        private void Click(Vector2 p)
        {
            bool busy = _crafting.Current != null;
            if (MainArea.Contains(p))
            {
                if (busy)
                    _crafting.RequestCancel();
                else if (_selected != null)
                    _crafting.RequestCraft(_selected, _count); // sem material, o servidor responde o motivo
                return;
            }
            if (busy)
                return; // enquanto fabrica, só dá para cancelar

            for (int i = 0; i <= (int)RecipeGroup.Comida; i++)
            {
                if (GroupArea(i).Contains(p))
                    SetFilter((RecipeGroup)i, _onlyReady);
            }
            if (ReadyArea.Contains(p))
                SetFilter(_group, !_onlyReady);
            else if (MinusArea.Contains(p))
                _count--;
            else if (PlusArea.Contains(p))
                _count++;
            _dirty = true;

            int row = Mathf.FloorToInt((p.y - ListTop) / RowH);
            if (p.x >= Pad && p.x <= ListW - Pad && row >= 0 && row < VisibleRows && _firstRow + row < _rows.Count)
                Select(_rows[_firstRow + row].Recipe);
        }

        /// <summary>Filtra a lista (como os ícones e a caixinha embaixo).</summary>
        public void SetFilter(RecipeGroup group, bool onlyReady)
        {
            _group = group;
            _onlyReady = onlyReady;
            _bench = BenchKind.Nenhuma;
            _firstRow = 0;
            _dirty = true;
        }

        // ------------------------------------------------------------------ Desenho

        private void Redraw()
        {
            _dirty = false;
            Clear(_listRoot);
            Clear(_detailRoot);
            _progressFill = null;
            if (!Ready)
                return;

            // As que dá para fazer primeiro; dentro de cada parte, a ordem do livro de receitas.
            List<Row> all = _crafting.Book.Recipes.Where(r => r != null).Select(r => new Row { Recipe = r, Result = Check(r) })
                .OrderBy(r => r.Result == CraftResult.Ok ? 0 : 1).ToList();
            _rows.Clear();
            _rows.AddRange(all.Where(r => (_group == RecipeGroup.Todas || CraftingLogic.GroupOf(r.Recipe) == _group) && (!_onlyReady || r.Result == CraftResult.Ok)
                && (_bench == BenchKind.Nenhuma || r.Recipe.bench == _bench)));
            _title.text = _bench == BenchKind.Nenhuma ? "RECEITAS" : Workbench.NameOf(_bench).ToUpperInvariant();

            if (_crafting.Current != null)
                SetSelected(_crafting.Current);
            else if (_selected == null && _rows.Count > 0)
                SetSelected(_rows[0].Recipe);

            DrawFilters();
            _firstRow = Mathf.Clamp(_firstRow, 0, Mathf.Max(0, _rows.Count - VisibleRows));
            for (int i = 0; i < VisibleRows && _firstRow + i < _rows.Count; i++)
                DrawRow(_rows[_firstRow + i], ListTop + i * RowH);
            if (_rows.Count == 0)
                Label(_listRoot, "Nenhuma receita dá para fazer agora", Pad, ListTop + 12f, ListW - Pad * 2f, 17, TextAnchor.UpperLeft, Faded);
            if (_selected != null)
                DrawDetail(_selected);
        }

        private CraftResult Check(RecipeDefinition r) => CraftingLogic.Check(_inventory.Model, r, _inventory.Database, _crafting.Context);

        private void DrawFilters()
        {
            for (int i = 0; i <= (int)RecipeGroup.Comida; i++)
            {
                RecipeGroup group = (RecipeGroup)i;
                bool active = group == _group && _bench == BenchKind.Nenhuma;
                Rect a = GroupArea(i);
                UiShapes.Fill("Filtro_" + group, _listRoot, a.position, a.size, active ? InventoryView.Accent : InventoryView.SlotColor, 6);
                UiShapes.Outline("Contorno", _listRoot, a.position, a.size, active ? InventoryView.Accent : InventoryView.LineColor, 6);
                if (group == RecipeGroup.Todas)
                {
                    Text t = Label(_listRoot, "Todas", a.x, a.y + 14f, a.width, 16, TextAnchor.MiddleCenter, active ? InventoryView.DarkText : Color.white);
                    t.GetComponent<Shadow>().enabled = !active;
                    continue;
                }
                // O desenho é o do primeiro resultado do grupo: filtro novo não precisa de arte.
                RecipeDefinition sample = _crafting.Book.Recipes.FirstOrDefault(r => r != null && CraftingLogic.GroupOf(r) == group);
                if (sample != null)
                    Icon(_listRoot, sample.output, a.position + new Vector2(7.5f, 6f), 40f);
            }

            Vector2 box = ReadyArea.position + new Vector2(0f, 3f);
            UiShapes.Fill("Caixa", _listRoot, box, Vector2.one * 24f, InventoryView.SlotColor);
            UiShapes.Outline("Contorno", _listRoot, box, Vector2.one * 24f, _onlyReady ? InventoryView.Accent : InventoryView.BorderColor);
            if (_onlyReady)
                UiShapes.Fill("Marca", _listRoot, box + Vector2.one * 6f, Vector2.one * 12f, InventoryView.Accent, 2);
            Label(_listRoot, "Só o que dá para fazer agora", ReadyArea.x + 34f, box.y, 260f, 16, TextAnchor.MiddleLeft, InventoryView.SoftText);
        }

        private void DrawRow(Row row, float y)
        {
            bool ready = row.Result == CraftResult.Ok;
            Vector2 pos = new Vector2(Pad, y), size = new Vector2(ListW - Pad * 2f, RowH - 6f);
            UiShapes.Fill("Receita", _listRoot, pos, size, InventoryView.SlotColor, 6);
            UiShapes.Outline("Contorno", _listRoot, pos, size, row.Recipe == _selected ? InventoryView.Accent : InventoryView.LineColor, 6);
            Icon(_listRoot, row.Recipe.IconItem, pos + new Vector2(8f, 4f), 42f).color = new Color(1f, 1f, 1f, ready ? 1f : 0.45f);
            Label(_listRoot, row.Recipe.Title, Pad + 62f, y + 12f, 240f, 18, TextAnchor.MiddleLeft, ready ? Color.white : Faded);
            if (!ready)
            {
                string why = ShortReason(row.Result);
                Label(_listRoot, why, pos.x + size.x - 132f, y + 14f, 120f, 14, TextAnchor.MiddleRight, Faded);
            }
        }

        private static string ShortReason(CraftResult result)
        {
            switch (result)
            {
                case CraftResult.FaltaFerramenta: return "falta ferramenta";
                case CraftResult.FaltaBancada: return "na bancada";
                case CraftResult.FaltaPlanta: return "falta a planta";
                case CraftResult.NadaParaConsertar: return "sem arma gasta";
                default: return "falta material";
            }
        }

        private void DrawDetail(RecipeDefinition recipe)
        {
            float x = DetailX, w = DetailW, y = Top + Pad;
            UiShapes.Fill("Resultado", _detailRoot, new Vector2(x, y), Vector2.one * 150f, InventoryView.SlotColor, 6);
            UiShapes.Outline("Contorno", _detailRoot, new Vector2(x, y), Vector2.one * 150f, InventoryView.LineColor, 6);
            Icon(_detailRoot, recipe.output, new Vector2(x + 11f, y + 11f), 128f);
            Label(_detailRoot, recipe.Title, x + 170f, y + 2f, w - 170f, 25, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            string gives = recipe.repairsHeld ? "Deixa como nova a arma da mão" : recipe.washes != null ? "Limpa a pilha inteira" : $"Resultado: {recipe.output.displayName} x{recipe.outputCount}";
            Label(_detailRoot, $"{gives}     |     {_crafting.SecondsFor(recipe):0.#} s", x + 170f, y + 42f, w - 170f, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
            if (!recipe.repairsHeld)
                Label(_detailRoot, recipe.output.description, x + 170f, y + 72f, w - 170f, 16, TextAnchor.UpperLeft, InventoryView.SoftText);

            List<CraftRequirement> needs = CraftingLogic.GetRequirements(_inventory.Model, recipe, _inventory.Database);
            y = DrawNeeds("Materiais", needs.Where(n => !n.IsTool), Top + 198f);
            y = DrawNeeds("Ferramenta (não é gasta)", needs.Where(n => n.IsTool), y + 14f);
            List<CraftRequirement> where = new List<CraftRequirement>();
            CraftContext context = _crafting.Context;
            if (recipe.bench != BenchKind.Nenhuma)
                where.Add(new CraftRequirement
                {
                    Name = Workbench.NameOf(recipe.bench),
                    Item = _inventory.Database.Items.FirstOrDefault(i => i != null && i.places != null && i.places.TryGetComponent(out Workbench b) && b.Kind == recipe.bench),
                    Have = context.Benches.Has(recipe.bench) ? 1 : 0, Need = 1, IsTool = true,
                });
            if (recipe.needsBlueprint)
                where.Add(new CraftRequirement
                {
                    Name = "Planta aprendida", Item = _inventory.Database.Items.FirstOrDefault(i => i != null && i.teaches == recipe),
                    Have = context.Knows(recipe) ? 1 : 0, Need = 1, IsTool = true,
                });
            DrawNeeds("Também precisa", where, y + 14f);

            bool busy = _crafting.Current != null;
            CraftResult check = Check(recipe);
            _max = CraftingLogic.MaxCrafts(_inventory.Model, recipe, _inventory.Database);
            if (!busy)
            {
                _count = Mathf.Clamp(_count, 1, Mathf.Max(1, _max));
                DrawButton(MinusArea, "-", _count > 1, InventoryView.SlotColor, Color.white);
                DrawButton(PlusArea, "+", _count < _max, InventoryView.SlotColor, Color.white);
                Label(_detailRoot, _count.ToString(), MinusArea.xMax, MinusArea.y + 13f, PlusArea.x - MinusArea.xMax, 22, TextAnchor.MiddleCenter, Color.white);
            }
            else
            {
                Label(_detailRoot, _crafting.Remaining > 1 ? $"Faltam {_crafting.Remaining}" : "Último", MinusArea.x, MinusArea.y + 15f, PlusArea.xMax - MinusArea.x, 18, TextAnchor.MiddleCenter, Color.white);
            }
            DrawButton(MainArea, busy ? "Cancelar" : "Fabricar", busy || check == CraftResult.Ok, InventoryView.Accent, InventoryView.DarkText);

            bool notice = _messageUntil > 0f;
            string status = notice ? _message : busy ? "Fabricando..." : CraftingLogic.Describe(check);
            Color statusColor = notice ? _messageColor : busy ? Color.white : check == CraftResult.Ok ? Green : Red;
            Label(_detailRoot, status, x, BarY - 32f, w - 70f, 17, TextAnchor.MiddleLeft, statusColor);
            _progressText = Label(_detailRoot, string.Empty, x, BarY - 32f, w, 17, TextAnchor.MiddleRight, InventoryView.SoftText);
            UiShapes.Fill("Barra_Fundo", _detailRoot, new Vector2(x, BarY), new Vector2(w, 18f), new Color(0f, 0f, 0f, 0.6f), 4);
            _progressFill = UiShapes.Fill("Barra", _detailRoot, new Vector2(x, BarY), new Vector2(0f, 18f), InventoryView.Accent, 4).rectTransform;
            UpdateProgress();
        }

        /// <returns>Onde a lista terminou (y).</returns>
        private float DrawNeeds(string title, IEnumerable<CraftRequirement> needs, float y)
        {
            bool first = true;
            foreach (CraftRequirement r in needs)
            {
                if (first)
                {
                    Label(_detailRoot, title, DetailX, y, DetailW, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
                    y += 32f;
                    first = false;
                }
                Vector2 pos = new Vector2(DetailX, y), size = new Vector2(DetailW, 60f);
                UiShapes.Fill("Material", _detailRoot, pos, size, InventoryView.SlotColor, 6);
                UiShapes.Outline("Contorno", _detailRoot, pos, size, InventoryView.LineColor, 6);
                Icon(_detailRoot, r.Item, pos + new Vector2(10f, 8f), 44f);
                Label(_detailRoot, r.Name, pos.x + 68f, y + 17f, DetailW - 190f, 18, TextAnchor.MiddleLeft, Color.white);
                string amount = r.IsTool ? (r.Met ? "tem" : "falta") : $"{r.Have} / {r.Need}";
                Label(_detailRoot, amount, pos.x + DetailW - 116f, y + 16f, 100f, 19, TextAnchor.MiddleRight, r.Met ? Green : Red).fontStyle = FontStyle.Bold;
                y += 66f;
            }
            return y;
        }

        private void UpdateProgress()
        {
            if (_progressFill == null)
                return;
            float progress = _crafting.Progress;
            _progressFill.sizeDelta = new Vector2(DetailW * progress, 18f);
            _progressFill.gameObject.SetActive(progress > 0.02f); // mais estreita que os cantos ficaria deformada
            _progressText.text = _crafting.Current != null ? $"{(1f - progress) * _crafting.SecondsFor(_crafting.Current):0.0} s" : string.Empty;
        }

        private void DrawButton(Rect area, string text, bool enabled, Color color, Color textColor)
        {
            UiShapes.Fill("Botao_" + text, _detailRoot, area.position, area.size, enabled ? color : DisabledColor, 6);
            Text t = Label(_detailRoot, text, area.x, area.y + 13f, area.width, 21, TextAnchor.MiddleCenter, enabled ? textColor : Faded);
            t.fontStyle = FontStyle.Bold;
            t.GetComponent<Shadow>().enabled = !enabled || textColor == Color.white;
        }

        private static Image Icon(Transform parent, ItemDefinition item, Vector2 pos, float size)
        {
            Image img = UiFactory.Image("Icone", parent, pos, Vector2.one * size, Color.white);
            img.preserveAspect = true;
            img.rectTransform.pivot = new Vector2(0.5f, 0.5f); // o Unity alinha pelo pivô: no meio, ícone comprido fica centralizado
            img.rectTransform.anchoredPosition = new Vector2(pos.x + size * 0.5f, -pos.y - size * 0.5f);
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
