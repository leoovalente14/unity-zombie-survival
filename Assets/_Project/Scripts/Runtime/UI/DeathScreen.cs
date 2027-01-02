using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Persistence;
using ZombieSurvival.Progression;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>Tela de morte: jogo borrado e escuro, quanto tempo sobreviveu e a tecla para renascer.</summary>
    public sealed class DeathScreen : MonoBehaviour
    {
        private GameObject _root;
        private BackgroundBlur _blur;
        private Text _time;
        private Text _bag;
        private Text _level;
        private KeyPrompt _prompt;

        /// <summary>Cria a tela por cima de tudo no Canvas da HUD.</summary>
        public static DeathScreen Create(Transform canvas)
        {
            RectTransform rt = UiFactory.Rect("Tela_Morte", canvas, Vector2.zero, Vector2.zero);
            UiFactory.Stretch(rt);
            rt.SetAsLastSibling();
            return rt.gameObject.AddComponent<DeathScreen>();
        }

        private void Awake()
        {
            RectTransform root = UiFactory.Rect("Conteudo", transform, Vector2.zero, Vector2.zero);
            UiFactory.Stretch(root);
            _root = root.gameObject;

            UiFactory.Stretch(UiFactory.Image("Escuro", root, Vector2.zero, Vector2.zero, new Color(0.02f, 0.015f, 0.015f, 0.8f)).rectTransform);
            _blur = gameObject.AddComponent<BackgroundBlur>();
            _blur.enabled = false;
            _blur.AddFullScreen(root);

            Line("Titulo", root, 46, 60f, Color.white).text = "Você morreu";
            Color soft = new Color(0.73f, 0.76f, 0.74f);
            _time = Line("Tempo", root, 19, 2f, soft);
            _bag = Line("Sacola", root, 16, -28f, soft);
            _bag.text = "Seus itens ficaram numa sacola onde você morreu.";
            _level = Line("Nivel", root, 16, -56f, soft);
            _prompt = new KeyPrompt("Renascer", root, -116f);
            _root.SetActive(false);
        }

        private static Text Line(string name, Transform parent, int size, float y, Color color)
        {
            Text t = UiFactory.Text(name, parent, Vector2.zero, Vector2.zero, size, TextAnchor.MiddleCenter, color);
            UiFactory.Center(t.rectTransform, new Vector2(1000f, size + 14f), new Vector2(0f, y));
            return t;
        }

        private void Update()
        {
            PlayerVitals vitals = PlayerVitals.Local;
            bool dead = vitals != null && vitals.Settings != null && vitals.IsDead;
            if (_root.activeSelf != dead)
            {
                _root.SetActive(dead);
                _blur.enabled = dead;
            }
            if (!dead)
                return;

            // Na cena de teste do Sistema 2 não existe renascimento: lá é o atalho F5 que revive.
            bool hasLife = vitals.TryGetComponent(out PlayerLife life);
            _time.text = hasLife ? $"Sobreviveu {FormatTime(life.LastLifeSeconds)}" : string.Empty;
            _bag.enabled = hasLife;
            _level.text = hasLife && vitals.TryGetComponent(out PlayerProgression p) && p.LevelBeforeDeath > p.Level
                ? $"Seu nível caiu de {p.LevelBeforeDeath} para {p.Level}"
                : string.Empty;
            _prompt.Show(hasLife ? "R" : "F5", hasLife ? "Renascer" : "Reviver (teste)");
        }

        private static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return s >= 60 ? $"{s / 60} min" : $"{s} s";
        }
    }
}
