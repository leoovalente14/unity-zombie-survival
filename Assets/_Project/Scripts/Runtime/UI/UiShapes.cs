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
        private static Sprite _chevron;
        private static Sprite _vignette;
        private static Sprite _scope;

        /// <summary>Retângulo arredondado cheio.</summary>
        public static Image Fill(string name, Transform parent, Vector2 pos, Vector2 size, Color color, int radius = 5) =>
            Make(name, parent, pos, size, color, radius, false);

        /// <summary>Só o contorno do retângulo arredondado.</summary>
        public static Image Outline(string name, Transform parent, Vector2 pos, Vector2 size, Color color, int radius = 5) =>
            Make(name, parent, pos, size, color, radius, true);

        /// <summary>Setinha "v" (para apontar para cima, inverta a escala Y).</summary>
        public static Image Chevron(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            Image img = UiFactory.Image(name, parent, pos, size, Color.white);
            img.sprite = _chevron != null ? _chevron : (_chevron = Draw(64, 36, (x, y) =>
            {
                // Distância até as duas linhas que se encontram embaixo, no meio.
                Vector2 p = new Vector2(Mathf.Abs(x - 32f), y);
                Vector2 a = new Vector2(0f, 7f), b = new Vector2(26f, 29f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
                return Mathf.Clamp01(5.5f - Vector2.Distance(p, a + (b - a) * t));
            }));
            return img;
        }

        /// <summary>Cobre o pai inteiro: transparente no meio e colorido nas bordas.</summary>
        public static Image Vignette(string name, Transform parent, Color color)
        {
            Image img = UiFactory.Image(name, parent, Vector2.zero, Vector2.zero, color);
            UiFactory.Stretch(img.rectTransform);
            img.sprite = _vignette != null ? _vignette : (_vignette = Draw(160, 90, (x, y) =>
            {
                float d = new Vector2((x - 80f) / 80f, (y - 45f) / 45f).magnitude / Mathf.Sqrt(2f);
                return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, d));
            }));
            return img;
        }

        /// <summary>Visão da luneta: um quadrado preto com um furo redondo e as linhas da mira.</summary>
        public static Image Scope(string name, Transform parent)
        {
            Image img = UiFactory.Image(name, parent, Vector2.zero, Vector2.zero, Color.black);
            img.sprite = _scope != null ? _scope : (_scope = Draw(1024, 1024, (x, y) =>
            {
                float dx = Mathf.Abs(x - 512f), dy = Mathf.Abs(y - 512f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(430f, 490f, d));
                // Linhas finas que param antes do centro e engrossam perto da borda.
                float along = Mathf.Max(dx, dy), across = Mathf.Min(dx, dy);
                float line = along < 22f ? 0f : Mathf.Clamp01((along > 250f ? 3.5f : 1.1f) + 0.5f - across) * 0.85f;
                return Mathf.Max(rim, line);
            }));
            return img;
        }

        private static Sprite Draw(int width, int height, System.Func<float, float, float> alpha)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "UI_Forma",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
            };
            Color32[] pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha(x + 0.5f, y + 0.5f) * 255f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            Sprite sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.hideFlags = HideFlags.HideAndDontSave;
            return sprite;
        }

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
