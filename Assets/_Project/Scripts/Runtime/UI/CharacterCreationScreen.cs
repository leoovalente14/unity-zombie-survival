using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Character;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Tela de criação de personagem (cena Criacao_Personagem, a primeira do jogo).
    /// Escolhe corpo, cabelo, cor do cabelo, barba e pele; mostra o boneco girando; "Jogar" salva e abre o jogo.
    ///
    /// A tela é montada por código (como as outras HUDs do protótipo) e os cliques são lidos direto do mouse,
    /// sem EventSystem. A arte final da interface vem depois.
    /// </summary>
    public sealed class CharacterCreationScreen : MonoBehaviour
    {
        [SerializeField] private CharacterVisual preview;
        [Tooltip("O que gira (normalmente o próprio preview).")]
        [SerializeField] private Transform turntable;
        [SerializeField] private Camera previewCamera;
        [Tooltip("Cena aberta ao clicar em Jogar (precisa estar na lista de Build).")]
        [SerializeField] private string gameScene = "Teste_Prototipo";
        [SerializeField] private float dragSpeed = 0.4f;
        [SerializeField] private float keySpeed = 120f;

        private sealed class UiButton
        {
            public RectTransform Rect;
            public Image Background;
            public Text Label;
            public Action OnClick;
            public bool Enabled = true;
        }

        private static readonly Color ButtonColor = new Color(0.18f, 0.2f, 0.2f, 0.95f);
        private static readonly Color ButtonHover = new Color(0.32f, 0.38f, 0.32f, 1f);
        private static readonly Color ButtonDisabled = new Color(0.12f, 0.12f, 0.12f, 0.6f);
        private static readonly Color PlayColor = new Color(0.25f, 0.5f, 0.25f, 1f);
        private static readonly Color PlayHover = new Color(0.33f, 0.65f, 0.33f, 1f);

        private readonly List<UiButton> _buttons = new List<UiButton>();
        private UiButton _play;
        private Text _body, _hair, _hairColor, _beard, _skin, _status;
        private Image _hairSwatch, _skinSwatch;
        private UiButton _beardPrev, _beardNext;
        private RectTransform _panel;
        private CharacterAppearance _current;
        private System.Random _rng;
        private bool _dragging;
        private bool _closeUp;
        private Vector3 _camFar, _camNear;
        private Quaternion _camFarRot, _camNearRot;
        private float _camBlend;

        private void Awake()
        {
            _rng = new System.Random();
            _current = AppearanceStore.Current;
            BuildUi();
            if (turntable == null && preview != null)
                turntable = preview.transform;
            if (previewCamera == null)
                previewCamera = Camera.main;
            if (previewCamera != null)
                SetupCameraShots();
        }

        private void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Refresh();
        }

        // ------------------------------------------------------------------ Escolhas

        private void ChangeBody(int step)
        {
            _current.body = (BodyType)CharacterAppearance.Cycle((int)_current.body, 2, step);
            if (!_current.AllowsBeard)
                _current.beard = 0;
            Refresh();
        }

        private void ChangeHair(int step)
        {
            _current.hair = CharacterAppearance.Cycle(_current.hair, CharacterAppearance.StyleCount + 1, step);
            Refresh();
        }

        private void ChangeHairColor(int step)
        {
            _current.hairColor = CharacterAppearance.Cycle(_current.hairColor, AppearancePalette.HairColors.Length, step);
            Refresh();
        }

        private void ChangeBeard(int step)
        {
            if (!_current.AllowsBeard)
                return;
            _current.beard = CharacterAppearance.Cycle(_current.beard, CharacterAppearance.StyleCount + 1, step);
            Refresh();
        }

        private void ChangeSkin(int step)
        {
            _current.skinColor = CharacterAppearance.Cycle(_current.skinColor, AppearancePalette.SkinColors.Length, step);
            Refresh();
        }

        private void Randomize()
        {
            _current = CharacterAppearance.Random(_rng);
            Refresh();
        }

        private void Play()
        {
            AppearanceStore.Save(_current);
            if (string.IsNullOrEmpty(gameScene) || !Application.CanStreamedLevelBeLoaded(gameScene))
            {
                _status.text = $"Personagem salvo. A cena '{gameScene}' não está na lista de Build: monte-a pelo menu Zombie Survival.";
                return;
            }
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameScene);
        }

        private void Refresh()
        {
            _current = _current.Sanitized();
            AppearanceCatalog catalog = preview != null ? preview.Catalog : null;

            _body.text = _current.body == BodyType.Masculino ? "Masculino" : "Feminino";
            _hair.text = catalog != null ? catalog.HairName(_current.hair) : (_current.hair == 0 ? "Sem cabelo" : $"Cabelo {_current.hair}");
            _hairColor.text = AppearancePalette.HairColorNames[_current.hairColor];
            _skin.text = AppearancePalette.SkinNames[_current.skinColor];
            _hairSwatch.color = AppearancePalette.Hair(_current.hairColor);
            _skinSwatch.color = AppearancePalette.Skin(_current.skinColor);

            bool beard = _current.AllowsBeard;
            _beard.text = beard ? (catalog != null ? catalog.BeardName(_current.beard) : $"Barba {_current.beard}") : "—";
            _beardPrev.Enabled = _beardNext.Enabled = beard;

            if (preview != null)
                preview.Apply(_current);
        }

        // ------------------------------------------------------------------ Mouse, teclado e câmera

        private void Update()
        {
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            float dt = Time.unscaledDeltaTime;

            Vector2 mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
            bool overPanel = _panel != null && RectTransformUtility.RectangleContainsScreenPoint(_panel, mousePos, null);

            foreach (UiButton b in _buttons)
            {
                bool hover = b.Enabled && mouse != null && RectTransformUtility.RectangleContainsScreenPoint(b.Rect, mousePos, null);
                b.Background.color = !b.Enabled ? ButtonDisabled
                    : b == _play ? (hover ? PlayHover : PlayColor)
                    : hover ? ButtonHover : ButtonColor;
                b.Label.color = b.Enabled ? Color.white : new Color(1f, 1f, 1f, 0.3f);
                if (hover && mouse.leftButton.wasPressedThisFrame)
                    b.OnClick?.Invoke();
            }

            // Girar o boneco: arrastar fora do painel, ou A/D e setas.
            if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame && !overPanel)
                    _dragging = true;
                if (!mouse.leftButton.isPressed)
                    _dragging = false;
                if (_dragging && turntable != null)
                    turntable.Rotate(0f, -mouse.delta.ReadValue().x * dragSpeed, 0f, Space.World);
                if (!overPanel && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f)
                    _closeUp = mouse.scroll.ReadValue().y > 0f;
            }

            if (kb != null)
            {
                float turn = 0f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) turn += 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) turn -= 1f;
                if (turntable != null && turn != 0f)
                    turntable.Rotate(0f, turn * keySpeed * dt, 0f, Space.World);
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                    Play();
                if (kb.f5Key.wasPressedThisFrame)
                    ReloadModels();
            }

            if (previewCamera != null)
            {
                _camBlend = Mathf.MoveTowards(_camBlend, _closeUp ? 1f : 0f, dt * 3f);
                float t = Mathf.SmoothStep(0f, 1f, _camBlend);
                previewCamera.transform.SetPositionAndRotation(Vector3.Lerp(_camFar, _camNear, t), Quaternion.Slerp(_camFarRot, _camNearRot, t));
            }
        }

        /// <summary>F5: remonta o boneco lendo o catálogo de novo (para ajustar cabelos/barbas com o jogo rodando).</summary>
        private void ReloadModels()
        {
            if (preview == null)
                return;
            preview.Clear();
            preview.Apply(_current);
            _status.text = "Modelos recarregados do catálogo.";
        }

        private void SetupCameraShots()
        {
            Vector3 target = turntable != null ? turntable.position : Vector3.zero;
            _camFar = previewCamera.transform.position;
            _camFarRot = previewCamera.transform.rotation;

            // Close no rosto: mais perto, na altura da cabeça, com o boneco do lado direito da tela (o painel fica à esquerda).
            Vector3 head = target + Vector3.up * 1.6f;
            Vector3 dir = _camFar - target;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.back;
            Vector3 cameraLeft = Vector3.Cross(Vector3.up, dir);
            _camNear = head + dir * 1.1f + cameraLeft * 0.3f;
            _camNearRot = Quaternion.LookRotation(-dir, Vector3.up);
        }

        // ------------------------------------------------------------------ Montagem da tela

        private void BuildUi()
        {
            RectTransform root = (RectTransform)transform;

            _panel = UiFactory.Rect("Painel", root, new Vector2(60f, 90f), new Vector2(560f, 820f));
            Image bg = _panel.gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.06f, 0.06f, 0.82f);
            bg.raycastTarget = false;

            UiFactory.Text("Titulo", _panel, new Vector2(30f, 25f), new Vector2(500f, 50f), 38, TextAnchor.MiddleLeft)
                .text = "<b>CRIAR PERSONAGEM</b>";

            float y = 110f;
            _body = Row("Corpo", ref y, ChangeBody, out _, out _);
            _hair = Row("Cabelo", ref y, ChangeHair, out _, out _);
            _hairColor = Row("Cor do cabelo", ref y, ChangeHairColor, out _, out _);
            _hairSwatch = Swatch(_hairColor);
            _beard = Row("Barba", ref y, ChangeBeard, out _beardPrev, out _beardNext);
            _skin = Row("Pele", ref y, ChangeSkin, out _, out _);
            _skinSwatch = Swatch(_skin);

            y += 20f;
            AddButton(_panel, "Aleatório", new Vector2(30f, y), new Vector2(500f, 56f), 26, Randomize);
            y += 76f;
            _play = AddButton(_panel, "<b>JOGAR</b>", new Vector2(30f, y), new Vector2(500f, 80f), 34, Play);
            y += 100f;

            _status = UiFactory.Text("Status", _panel, new Vector2(30f, y), new Vector2(500f, 60f), 20, TextAnchor.UpperLeft, new Color(1f, 0.85f, 0.4f));

            UiFactory.Text("Ajuda", _panel, new Vector2(30f, 740f), new Vector2(500f, 70f), 19, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.7f))
                .text = "Arraste o boneco ou A/D para girar  |  Rodinha: rosto/corpo\nEnter: jogar  |  F5: recarregar modelos do catálogo";
        }

        private Text Row(string label, ref float y, Action<int> change, out UiButton prev, out UiButton next)
        {
            UiFactory.Text("Rotulo_" + label, _panel, new Vector2(30f, y), new Vector2(500f, 30f), 22, TextAnchor.MiddleLeft, new Color(1f, 1f, 1f, 0.75f))
                .text = label;
            y += 34f;
            prev = AddButton(_panel, "<", new Vector2(30f, y), new Vector2(64f, 56f), 30, () => change(-1));
            next = AddButton(_panel, ">", new Vector2(466f, y), new Vector2(64f, 56f), 30, () => change(1));
            Text value = UiFactory.Text("Valor_" + label, _panel, new Vector2(104f, y), new Vector2(352f, 56f), 26, TextAnchor.MiddleCenter);
            y += 72f;
            return value;
        }

        /// <summary>Quadradinho com a cor escolhida, à esquerda do texto.</summary>
        private Image Swatch(Text value)
        {
            RectTransform rt = (RectTransform)value.transform;
            Image img = UiFactory.Image("Cor", _panel, new Vector2(118f, -rt.anchoredPosition.y + 14f), new Vector2(28f, 28f), Color.white);
            Outline o = img.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f);
            return img;
        }

        private UiButton AddButton(Transform parent, string text, Vector2 pos, Vector2 size, int fontSize, Action onClick)
        {
            Image img = UiFactory.Image("Botao_" + text, parent, pos, size, ButtonColor);
            Text label = UiFactory.Text("Texto", img.transform, Vector2.zero, size, fontSize, TextAnchor.MiddleCenter);
            label.text = text;
            UiButton b = new UiButton { Rect = img.rectTransform, Background = img, Label = label, OnClick = onClick };
            _buttons.Add(b);
            return b;
        }
    }
}
