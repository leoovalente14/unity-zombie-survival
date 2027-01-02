using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Persistence;
using ZombieSurvival.Progression;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela de nível (apresentação pura), dentro da janela do Tab: nível e XP à esquerda, atributos e habilidades à direita.
    /// Quem abre e fecha é a InventoryView. Só mostra e pede: quem decide é o servidor (PlayerProgression).
    /// </summary>
    public sealed class ProgressionView : MonoBehaviour
    {
        // Medidas da janela do inventário (x direita, y baixo).
        private const float Pad = InventoryView.Pad;
        private const float Top = InventoryView.Top;
        private const float LeftW = InventoryView.PanelW - Pad * 2f;
        private const float RightX = InventoryView.LootX + Pad;
        private const float RightW = InventoryView.LootW - Pad * 2f;
        private const float RowH = 108f;
        private const float ButtonSize = 56f;

        private static readonly Color Faded = new Color(0.62f, 0.66f, 0.65f);
        private static readonly Color DisabledColor = new Color(0.25f, 0.28f, 0.29f, 0.9f);

        private RectTransform _content;
        private Text _alive;
        private (int level, int xp, int spent) _shown;

        internal static ProgressionView Create(Transform window, Vector2 size, BackgroundBlur blur)
        {
            RectTransform rt = UiFactory.Rect("Tela_Nivel", window, Vector2.zero, size);
            ProgressionView view = rt.gameObject.AddComponent<ProgressionView>();
            InventoryView.BuildGlass(blur, rt, "Painel_Nivel", new Vector2(0f, Top), new Vector2(InventoryView.PanelW, InventoryView.PanelH));
            InventoryView.BuildGlass(blur, rt, "Painel_Atributos", new Vector2(InventoryView.LootX, Top), new Vector2(InventoryView.LootW, InventoryView.PanelH));
            Label(rt, "NÍVEL", Pad, Top + 22f, LeftW, 25, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            view._content = UiFactory.Rect("Conteudo", rt, Vector2.zero, size);
            view._alive = Label(rt, string.Empty, Pad, Top + 26f, LeftW, 17, TextAnchor.UpperRight, InventoryView.SoftText);
            return view;
        }

        /// <summary>Chamado pela InventoryView ao trocar de tela, abrir ou fechar.</summary>
        internal void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
            _shown = default; // nível 0 não existe: desenha de novo no próximo quadro
        }

        private void Update()
        {
            PlayerProgression p = PlayerProgression.Local;
            if (p == null || p.Settings == null)
                return;

            _alive.text = p.TryGetComponent(out PlayerLife life) ? $"Vivo há {Mathf.FloorToInt(life.TimeAlive / 60f)} min" : string.Empty;

            Mouse mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, mouse.position.ReadValue(), null, out Vector2 local);
                for (int i = 0; i < ProgressionLogic.PerkCount; i++)
                {
                    if (ButtonArea(i).Contains(new Vector2(local.x, -local.y)))
                        p.RequestSpend((Perk)i);
                }
            }

            (int, int, int) now = (p.Level, Mathf.FloorToInt(p.Xp), p.Spent);
            if (now == _shown)
                return;
            _shown = now;
            Redraw(p);
        }

        // ------------------------------------------------------------------ Desenho

        /// <summary>Os atributos vêm primeiro; as habilidades ficam embaixo do segundo título.</summary>
        private static float RowY(int perk) => Top + 96f + perk * RowH + (perk >= (int)Perk.Mira ? 56f : 0f);

        private static Rect ButtonArea(int perk) => new Rect(RightX + RightW - ButtonSize - 16f, RowY(perk) + 22f, ButtonSize, ButtonSize);

        private void Redraw(PlayerProgression p)
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
                Destroy(_content.GetChild(i).gameObject);

            DrawLevel(p);
            Title("ATRIBUTOS", Top + 22f);
            int free = p.PointsFree;
            string points = free == 0 ? "Nenhum ponto para usar" : free == 1 ? "1 ponto para usar" : $"{free} pontos para usar";
            Label(_content, points, RightX, Top + 26f, RightW, 18, TextAnchor.UpperRight, free > 0 ? InventoryView.Accent : Faded);
            Title("HABILIDADES", RowY((int)Perk.Mira) - 42f);
            for (int i = 0; i < ProgressionLogic.PerkCount; i++)
                DrawPerk(p, (Perk)i);
        }

        private void DrawLevel(PlayerProgression p)
        {
            ProgressionSettings s = p.Settings;
            int level = p.Level;
            bool max = level >= s.maxLevel;
            Text number = Label(_content, level.ToString(), Pad, Top + 84f, LeftW, 110, TextAnchor.UpperCenter, Color.white);
            number.fontStyle = FontStyle.Bold;

            float y = Top + 262f, need = ProgressionLogic.XpToNext(level, s), have = p.Xp - ProgressionLogic.TotalXpFor(level, s);
            Label(_content, max ? "Nível máximo" : $"Próximo nível: {level + 1}", Pad, y - 30f, LeftW, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
            if (!max)
                Label(_content, $"{Mathf.FloorToInt(have)} / {need:0} XP", Pad, y - 30f, LeftW, 17, TextAnchor.UpperRight, Color.white);
            float t = max ? 1f : Mathf.Clamp01(have / need);
            UiShapes.Fill("Barra_Fundo", _content, new Vector2(Pad, y), new Vector2(LeftW, 18f), new Color(0f, 0f, 0f, 0.6f), 4);
            if (t > 0.02f) // mais estreita que os cantos ficaria deformada
                UiShapes.Fill("Barra", _content, new Vector2(Pad, y), new Vector2(LeftW * t, 18f), InventoryView.Accent, 4);

            y += 62f;
            Label(_content, "Como ganhar XP", Pad, y, LeftW, 19, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            Info("Ficar vivo", $"{s.xpPerMinuteAlive:0.#} por minuto", y + 38f);
            Info("Matar zumbis", "depende do zumbi", y + 70f);
            Info("Fabricar", $"{s.xpPerCraft:0.#} por item", y + 102f);

            y += 168f;
            Label(_content, "Se você morrer", Pad, y, LeftW, 19, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            Label(_content, $"Perde {s.deathLevelLoss * 100f:0}% do nível. Se os pontos usados não couberem mais no nível novo, eles voltam para você redistribuir.",
                Pad, y + 36f, LeftW, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
        }

        private void DrawPerk(PlayerProgression p, Perk perk)
        {
            ProgressionSettings s = p.Settings;
            int rank = p.RankOf(perk);
            float y = RowY((int)perk);
            Vector2 pos = new Vector2(RightX, y), size = new Vector2(RightW, RowH - 10f);
            UiShapes.Fill("Atributo", _content, pos, size, InventoryView.SlotColor, 6);
            UiShapes.Outline("Contorno", _content, pos, size, InventoryView.LineColor, 6);

            (string name, string each, string total) = Describe(perk, rank, s);
            Label(_content, name, RightX + 18f, y + 10f, 300f, 20, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;
            string now = rank > 0 ? $"{each}     |     <color=#8ce680>agora: {total}</color>" : each;
            Label(_content, now, RightX + 18f, y + 40f, RightW - 120f, 16, TextAnchor.UpperLeft, InventoryView.SoftText);
            for (int i = 0; i < s.maxRank; i++)
                UiShapes.Fill("Ponto", _content, new Vector2(RightX + 18f + i * 46f, y + 74f), new Vector2(40f, 10f), i < rank ? InventoryView.Accent : new Color(0f, 0f, 0f, 0.6f), 3);

            Rect b = ButtonArea((int)perk);
            if (rank >= s.maxRank)
            {
                Label(_content, "máx.", b.x, b.y + 16f, b.width, 17, TextAnchor.MiddleCenter, InventoryView.Accent);
                return;
            }
            bool can = ProgressionLogic.CanSpend(p.Level, p.Spent, perk, s);
            UiShapes.Fill("Botao_Mais", _content, b.position, b.size, can ? InventoryView.Accent : DisabledColor, 6);
            Text plus = Label(_content, "+", b.x, b.y + 10f, b.width, 28, TextAnchor.MiddleCenter, can ? InventoryView.DarkText : Faded);
            plus.fontStyle = FontStyle.Bold;
            plus.GetComponent<Shadow>().enabled = !can;
        }

        private static (string name, string each, string total) Describe(Perk perk, int rank, ProgressionSettings s)
        {
            switch (perk)
            {
                case Perk.Vitalidade: return ("Vitalidade", $"+{s.healthPerRank:0.#} de vida máxima por ponto", $"+{s.healthPerRank * rank:0.#}");
                case Perk.Folego: return ("Fôlego", $"+{s.staminaPerRank:0.#} de stamina por ponto", $"+{s.staminaPerRank * rank:0.#}");
                case Perk.Forca: return ("Força", $"+{s.carryPerRank:0.#} kg por ponto", $"+{s.carryPerRank * rank:0.#} kg");
                case Perk.Mira: return ("Mira", $"-{s.aimPerRank * 100f:0}% de recuo e desvio por ponto", $"-{s.aimPerRank * rank * 100f:0}%");
                case Perk.Cozinha: return ("Cozinha", $"refeições quentes rendem +{s.cookPerRank * 100f:0}% por ponto", $"+{s.cookPerRank * rank * 100f:0}%");
                default: return ("Artesanato", $"-{s.craftPerRank * 100f:0}% do tempo de fabricar por ponto", $"-{s.craftPerRank * rank * 100f:0}%");
            }
        }

        private void Title(string text, float y) =>
            Label(_content, text, RightX, y, RightW, 25, TextAnchor.UpperLeft, Color.white).fontStyle = FontStyle.Bold;

        private void Info(string name, string value, float y)
        {
            Label(_content, name, Pad, y, LeftW, 17, TextAnchor.UpperLeft, InventoryView.SoftText);
            Label(_content, value, Pad, y, LeftW, 17, TextAnchor.UpperRight, Color.white);
        }

        private static Text Label(Transform parent, string text, float x, float y, float width, int size, TextAnchor anchor, Color color)
        {
            Text t = UiFactory.Text("Texto", parent, new Vector2(x, y), new Vector2(width, size + 8f), size, anchor, color);
            t.text = text;
            return t;
        }
    }
}
