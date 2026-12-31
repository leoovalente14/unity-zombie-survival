using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Formas com cantos arredondados desenhadas por código (não precisam de imagem).
    /// São sprites "9-slice": os cantos ficam do mesmo tamanho e só o meio estica.
    /// </summary>
    public static class UiShapes
    {
        private const int PixelsPerUnit = 2; // 2 pixels por unidade de tela, para ficar nítido em telas maiores que Full HD
        private const int OutlineUnits = 2;

        private static readonly Dictionary<int, Sprite> _cache = new Dictionary<int, Sprite>();

        /// <summary>Retângulo arredondado cheio.</summary>
        public static Image Fill(string name, Transform parent, Vector2 pos, Vector2 size, Color color, int radius = 5) =>
            Make(name, parent, pos, size, color, radius, false);

        /// <summary>Só o contorno do retângulo arredondado.</summary>
        public static Image Outline(string name, Transform parent, Vector2 pos, Vector2 size, Color color, int radius = 5) =>
            Make(name, parent, pos, size, color, radius, true);

        private static Image Make(string name, Transform parent, Vector2 pos, Vector2 size, Color color, int radius, bool outline)
        {
            Image img = UiFactory.Image(name, parent, pos, size, color);
            img.sprite = GetSprite(radius, outline);
            img.type = Image.Type.Sliced;
            return img;
        }

        private static Sprite GetSprite(int radius, bool outline)
        {
            int key = radius * 2 + (outline ? 1 : 0);
            if (_cache.TryGetValue(key, out Sprite cached) && cached != null)
                return cached;

            float r = radius * PixelsPerUnit;
            int border = Mathf.Max(radius, OutlineUnits) * PixelsPerUnit + 1;
            int size = border * 2 + 2;
            float line = OutlineUnits * PixelsPerUnit;
            Color32[] pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distância até a borda (negativa = dentro).
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - r);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - r);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                    float d = outside + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
                    float a = Mathf.Clamp01(0.5f - d);
                    if (outline)
                        a *= Mathf.Clamp01(d + line + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "UI_Arredondado",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f * PixelsPerUnit, 0,
                SpriteMeshType.FullRect, Vector4.one * border);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            _cache[key] = sprite;
            return sprite;
        }
    }
}
