using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// "Vidro fosco": mostra o jogo borrado na tela inteira e atrás dos painéis.
    /// Enquanto está ligado, uma segunda câmera copia a principal e desenha a cena numa imagem pequena;
    /// a imagem é reduzida e ampliada algumas vezes (isso borra) e cada painel mostra o seu pedaço dela.
    /// Desligado, não custa nada.
    /// </summary>
    public sealed class BackgroundBlur : MonoBehaviour
    {
        [Tooltip("Altura da imagem capturada, em pixels. Menor = mais borrado e mais leve.")]
        [SerializeField] private int captureHeight = 270;
        [Tooltip("Quantas vezes a imagem é reduzida pela metade. Mais = mais borrado.")]
        [Range(1, 6)] [SerializeField] private int passes = 3;

        private readonly List<RawImage> _panels = new List<RawImage>();
        private readonly Vector3[] _corners = new Vector3[4];
        private Camera _camera;
        private RenderTexture _capture;
        private RenderTexture _result;

        /// <summary>Cria o fundo borrado de um painel arredondado. Devolve o painel (os filhos podem ir em cima).</summary>
        public RectTransform AddPanel(string name, Transform parent, Vector2 pos, Vector2 size, int radius)
        {
            Image shape = UiShapes.Fill(name, parent, pos, size, Color.white, radius);
            shape.gameObject.AddComponent<Mask>().showMaskGraphic = false;

            AddGlass(shape.transform);
            return shape.rectTransform;
        }

        /// <summary>Cria o fundo borrado da tela inteira. Fica atrás de tudo no Canvas, então a HUD continua nítida.</summary>
        public void AddFullScreen(Transform canvas)
        {
            RawImage raw = AddGlass(canvas);
            raw.name = "Vidro_Tela_Inteira";
            raw.transform.SetAsFirstSibling();
        }

        private RawImage AddGlass(Transform parent)
        {
            RawImage raw = new GameObject("Vidro", typeof(RectTransform)).AddComponent<RawImage>();
            raw.transform.SetParent(parent, false);
            UiFactory.Stretch(raw.rectTransform);
            raw.raycastTarget = false;
            raw.color = Color.white;
            raw.enabled = false; // só aparece quando existir imagem
            _panels.Add(raw);
            return raw;
        }

        private void OnDisable()
        {
            if (_camera != null)
                _camera.enabled = false;
            foreach (RawImage raw in _panels)
            {
                if (raw != null)
                    raw.enabled = false;
            }
            ReleaseTextures();
        }

        private void OnDestroy()
        {
            ReleaseTextures();
            if (_camera != null)
                Destroy(_camera.gameObject);
        }

        private void LateUpdate()
        {
            Camera main = Camera.main;
            if (main == null || main.pixelHeight <= 0)
                return;

            bool first = EnsureTextures((float)main.pixelWidth / main.pixelHeight);
            if (_camera == null)
            {
                _camera = new GameObject("Camera_Vidro_Fosco").AddComponent<Camera>();
                _camera.gameObject.hideFlags = HideFlags.DontSave;
            }

            _camera.CopyFrom(main);
            _camera.targetTexture = _capture;
            _camera.depth = main.depth - 10f;
            _camera.enabled = true;

            if (first)
                return; // a câmera ainda não desenhou nada; mostra a partir do próximo quadro

            Blur();
            foreach (RawImage raw in _panels)
            {
                raw.texture = _result;
                raw.enabled = true;
                raw.rectTransform.GetWorldCorners(_corners);
                Vector2 min = ToViewport(raw.canvas, _corners[0]);
                Vector2 max = ToViewport(raw.canvas, _corners[2]);
                raw.uvRect = new Rect(min, max - min);
            }
        }

        /// <summary>Posição de 0 a 1 na tela. Num Canvas "Overlay" os cantos já vêm em pixels.</summary>
        private static Vector2 ToViewport(Canvas canvas, Vector3 corner)
        {
            canvas = canvas.rootCanvas;
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && canvas.worldCamera != null)
                return canvas.worldCamera.WorldToViewportPoint(corner);
            return new Vector2(corner.x / Screen.width, corner.y / Screen.height);
        }

        private void Blur()
        {
            RenderTexture[] chain = new RenderTexture[passes];
            RenderTexture source = _capture;
            for (int i = 0; i < passes; i++)
            {
                chain[i] = Temp(_capture.width >> (i + 1), _capture.height >> (i + 1));
                Graphics.Blit(source, chain[i]);
                source = chain[i];
            }
            for (int i = passes - 2; i >= 0; i--)
                Graphics.Blit(chain[i + 1], chain[i]);
            Graphics.Blit(chain[0], _result);
            foreach (RenderTexture rt in chain)
                RenderTexture.ReleaseTemporary(rt);
        }

        private RenderTexture Temp(int w, int h)
        {
            RenderTexture rt = RenderTexture.GetTemporary(Mathf.Max(2, w), Mathf.Max(2, h), 0, _capture.format);
            rt.filterMode = FilterMode.Bilinear;
            rt.wrapMode = TextureWrapMode.Clamp;
            return rt;
        }

        /// <returns>true se as imagens acabaram de ser criadas (ainda vazias).</returns>
        private bool EnsureTextures(float aspect)
        {
            int h = Mathf.Max(64, captureHeight);
            int w = Mathf.Max(64, Mathf.RoundToInt(h * aspect));
            if (_capture != null && _capture.width == w && _capture.height == h)
                return false;

            ReleaseTextures();
            _capture = new RenderTexture(w, h, 24) { name = "RT_Vidro_Captura", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            _result = new RenderTexture(w, h, 0) { name = "RT_Vidro", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            return true;
        }

        private void ReleaseTextures()
        {
            if (_camera != null)
                _camera.targetTexture = null;
            Release(ref _capture);
            Release(ref _result);
        }

        private static void Release(ref RenderTexture rt)
        {
            if (rt == null)
                return;
            rt.Release();
            Destroy(rt);
            rt = null;
        }
    }
}
