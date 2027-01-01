using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Avisos curtos ("Você está com frio", "Jogo salvo") numa fila só, acima dos ícones.
    /// Qualquer tela avisa com NoticeHud.Show; o mais novo fica embaixo.
    /// </summary>
    public sealed class NoticeHud : MonoBehaviour
    {
        public static readonly Color Good = new Color(0.7f, 1f, 0.7f);
        public static readonly Color Bad = new Color(1f, 0.55f, 0.45f);

        private const int MaxLines = 3;
        private const float LineHeight = 28f;
        private const float FadeSeconds = 0.5f;

        private struct Notice
        {
            public string Message;
            public Color Color;
            public float EndsAt;
        }

        private static NoticeHud _instance;

        private readonly List<Notice> _notices = new List<Notice>();
        private readonly Text[] _lines = new Text[MaxLines];

        public static NoticeHud Create(Transform canvas, int siblingIndex)
        {
            RectTransform rt = UiFactory.Rect("HUD_Avisos", canvas, Vector2.zero, Vector2.zero);
            UiFactory.Anchor(rt, Vector2.zero, new Vector2(1000f, LineHeight * MaxLines), new Vector2(40f, 118f));
            rt.SetSiblingIndex(siblingIndex);
            return rt.gameObject.AddComponent<NoticeHud>();
        }

        public static void Show(string message, Color color, float seconds = 4f)
        {
            if (_instance == null || string.IsNullOrEmpty(message))
                return;
            List<Notice> list = _instance._notices;
            list.RemoveAll(n => n.Message == message); // repetido: só renova o tempo
            if (list.Count == MaxLines)
                list.RemoveAt(0);
            list.Add(new Notice { Message = message, Color = color, EndsAt = Time.time + seconds });
        }

        private void Awake()
        {
            _instance = this;
            for (int i = 0; i < MaxLines; i++)
                _lines[i] = UiFactory.Text($"Linha_{i + 1}", transform, new Vector2(0f, i * LineHeight), new Vector2(1000f, LineHeight), 18, TextAnchor.LowerLeft);
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        private void Update()
        {
            // Na tela de morte os avisos ("use uma bandagem") não servem mais.
            if (PlayerVitals.Local != null && PlayerVitals.Local.IsDead)
                _notices.Clear();
            _notices.RemoveAll(n => Time.time >= n.EndsAt);

            for (int i = 0; i < MaxLines; i++)
            {
                int index = i - (MaxLines - _notices.Count); // alinhado embaixo
                _lines[i].enabled = index >= 0;
                if (index < 0)
                    continue;
                Notice n = _notices[index];
                _lines[i].text = n.Message;
                n.Color.a = Mathf.Clamp01((n.EndsAt - Time.time) / FadeSeconds);
                _lines[i].color = n.Color;
            }
        }
    }
}
