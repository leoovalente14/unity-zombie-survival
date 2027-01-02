using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Building;
using ZombieSurvival.Items;
using ZombieSurvival.Player;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Barra de construir, acima da hotbar: aparece com o martelo na mão ou ao colocar um objeto.
    /// Mostra a peça escolhida, o custo, o que falta e as teclas. Só lê o PlayerBuilding.
    /// </summary>
    public sealed class BuildHud : MonoBehaviour
    {
        private const float Slot = 64f;
        private const float Gap = 6f;
        private static readonly string[] Icons =
        {
            "construir_fundacao", "construir_parede", "construir_vao", "construir_janela", "construir_piso", "construir_escada", "construir_porta",
            "construir_melhorar", "construir_demolir",
        };

        private readonly Image[] _outlines = new Image[PlayerBuilding.ToolCount];
        private GameObject _bar;
        private GameObject _root;
        private Text _title;
        private Text _problem;
        private Text _keys;

        public static BuildHud Create(Transform parent)
        {
            float width = PlayerBuilding.ToolCount * (Slot + Gap) - Gap;
            RectTransform rt = UiFactory.Rect("HUD_Construir", parent, Vector2.zero, Vector2.zero);
            UiFactory.Anchor(rt, new Vector2(0.5f, 0f), new Vector2(width, 160f), new Vector2(0f, 128f));
            BuildHud hud = rt.gameObject.AddComponent<BuildHud>();
            hud.Build(rt, width);
            return hud;
        }

        private void Build(RectTransform parent, float width)
        {
            RectTransform root = UiFactory.Rect("Conteudo", parent, Vector2.zero, new Vector2(width, 160f));
            _root = root.gameObject;
            _title = Line(root, "Titulo", 0f, width, 20, Color.white);
            _title.fontStyle = FontStyle.Bold;
            _problem = Line(root, "Problema", 28f, width, 17, NoticeHud.Bad);
            RectTransform bar = UiFactory.Rect("Pecas", root, new Vector2(0f, 58f), new Vector2(width, Slot));
            _bar = bar.gameObject;
            for (int i = 0; i < _outlines.Length; i++)
            {
                Vector2 pos = new Vector2(i * (Slot + Gap), 0f);
                UiShapes.Fill("Fundo", bar, pos, Vector2.one * Slot, new Color(0.16f, 0.18f, 0.19f, 0.6f), 6);
                Image icon = UiFactory.Image("Icone", bar, pos + Vector2.one * 5f, Vector2.one * (Slot - 10f), Color.white);
                icon.sprite = Resources.Load<Sprite>("IconesTela/" + Icons[i]);
                icon.preserveAspect = true;
                _outlines[i] = UiShapes.Outline("Contorno", bar, pos, Vector2.one * Slot, Color.white, 6);
            }
            _keys = Line(root, "Teclas", 130f, width, 15, new Color(0.85f, 0.87f, 0.86f));
            _root.SetActive(false);
        }

        private static Text Line(RectTransform root, string name, float y, float width, int size, Color color)
        {
            // Mais larga que a barra: o nome e o custo cabem numa linha só.
            Text t = UiFactory.Text(name, root, new Vector2(-150f, y), new Vector2(width + 300f, size + 8f), size, TextAnchor.MiddleCenter, color);
            return t;
        }

        private void Update()
        {
            PlayerBuilding b = PlayerBuilding.Local;
            bool menu = PlayerCameraRig.Instance != null && PlayerCameraRig.Instance.MenuOpen;
            bool visible = PlayerBuilding.IsBusy && !menu;
            if (_root.activeSelf != visible)
                _root.SetActive(visible);
            if (!visible)
                return;

            bool placing = b.Placing != null;
            _bar.SetActive(!placing);
            _keys.text = placing ? "Clique: colocar  |  R: girar  |  Botão direito: desistir"
                : b.Tool == (int)PieceKind.Escada || b.Tool == (int)PieceKind.Fundacao ? "Roda do mouse: trocar  |  Clique: construir  |  R: girar" : "Roda do mouse: trocar  |  Clique: fazer";
            _title.text = placing ? "Colocar: " + b.Placing.displayName : TitleOf(b);
            _problem.text = b.Problem;
            for (int i = 0; i < _outlines.Length; i++)
                _outlines[i].color = i == b.Tool ? InventoryView.Accent : new Color(1f, 1f, 1f, 0.22f);
        }

        private static string TitleOf(PlayerBuilding b)
        {
            BuildingSettings s = b.Settings;
            if (b.Tool == PlayerBuilding.Demolish)
                return b.TryGetAimedPiece(out Piece aimed) ? $"Demolir {BuildingText.NameOf(aimed.Kind).ToLowerInvariant()}: devolve {s.MaterialOf(aimed.Tier).displayName.ToLowerInvariant()} x{s.RefundOf(aimed)}"
                    : "Demolir ou guardar objeto";
            if (b.Tool != PlayerBuilding.Improve)
                return BuildingText.NameOf((PieceKind)b.Tool) + "  |  " + Cost(s, (PieceKind)b.Tool, PieceTier.Madeira);
            if (!b.TryGetAimedPiece(out Piece piece))
                return "Melhorar: madeira > pedra > metal";
            return piece.Tier == PieceTier.Metal ? $"{BuildingText.NameOf(piece.Kind)} de metal"
                : $"Melhorar para {BuildingText.NameOf(piece.Tier + 1)}  |  " + Cost(s, piece.Kind, piece.Tier + 1);
        }

        private static string Cost(BuildingSettings s, PieceKind kind, PieceTier tier)
        {
            ItemDefinition material = s.MaterialOf(tier);
            return $"{material.displayName.ToLowerInvariant()} x{s.CostOf(kind, tier)} (tem {PlayerInventory.Local.Model.CountStored(material)})";
        }
    }
}
