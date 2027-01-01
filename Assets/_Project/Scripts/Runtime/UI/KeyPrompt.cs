using UnityEngine;
using UnityEngine.UI;

namespace ZombieSurvival.UI
{
    /// <summary>"[E] Abrir armário": a tecla num quadradinho e a ação ao lado, centralizados, sem painel.</summary>
    public sealed class KeyPrompt
    {
        private const float KeyHeight = 26f;
        private const float Gap = 10f;

        private readonly GameObject _root;
        private readonly RectTransform _box;
        private readonly Text _key;
        private readonly Text _label;
        private string _shown;

        /// <param name="offsetY">Distância do centro da tela (negativo = para baixo).</param>
        public KeyPrompt(string name, Transform parent, float offsetY)
        {
            RectTransform root = UiFactory.Rect(name, parent, Vector2.zero, Vector2.zero);
            UiFactory.Center(root, new Vector2(900f, KeyHeight), new Vector2(0f, offsetY));
            _root = root.gameObject;
            _box = UiShapes.Outline("Tecla", root, Vector2.zero, new Vector2(KeyHeight, KeyHeight), Color.white, 4).rectTransform;
            _key = UiFactory.Text("Letra", _box, Vector2.zero, Vector2.zero, 16, TextAnchor.MiddleCenter);
            _key.fontStyle = FontStyle.Bold;
            UiFactory.Stretch(_key.rectTransform);
            _label = UiFactory.Text("Acao", root, Vector2.zero, new Vector2(900f, KeyHeight), 18, TextAnchor.MiddleLeft);
            _root.SetActive(false);
        }

        /// <summary>Mostra a tecla e a ação. Ação vazia esconde.</summary>
        public void Show(string key, string action)
        {
            bool visible = !string.IsNullOrEmpty(action);
            if (_root.activeSelf != visible)
                _root.SetActive(visible);
            if (!visible || _shown == key + action)
                return;

            _shown = key + action;
            _key.text = key;
            _label.text = action;
            float keyWidth = Mathf.Max(KeyHeight, _key.preferredWidth + 14f);
            float left = (900f - keyWidth - Gap - _label.preferredWidth) * 0.5f;
            _box.sizeDelta = new Vector2(keyWidth, KeyHeight);
            _box.anchoredPosition = new Vector2(left, 0f);
            _label.rectTransform.anchoredPosition = new Vector2(left + keyWidth + Gap, 0f);
        }
    }
}
