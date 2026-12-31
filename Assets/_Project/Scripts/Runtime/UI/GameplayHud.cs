using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Combat;
using ZombieSurvival.Debugging;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// HUD dos sistemas 3 a 8 (apresentação pura), criada por código:
    /// mira, "[E] Pegar...", peso, barulho, arma na mão, marcador de acerto, tela vermelha ao levar dano,
    /// tempo vivo na morte, avisos ("Jogo salvo", "Não cabe") e a lista de atalhos de teste.
    /// </summary>
    public sealed class GameplayHud : MonoBehaviour
    {
        [Tooltip("Texto da ajuda de atalhos (canto superior direito). Vazio = sem ajuda.")]
        [TextArea(4, 20)] [SerializeField] private string helpText;

        private Text _crosshair;
        private Text _prompt;
        private Text _status;
        private Text _hitMarker;
        private Text _toast;
        private Text _deathInfo;
        private Text _help;
        private Image _damageFlash;

        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerInteractor _interactor;
        private PlayerNoise _noise;
        private PlayerCombat _combat;
        private PlayerLife _life;
        private float _lastHealth = -1f;
        private float _hitTimer;
        private float _toastTimer;
        private InventoryView _inventoryView;

        private void Awake()
        {
            Transform t = transform;
            _damageFlash = UiFactory.Image("Dano", t, Vector2.zero, Vector2.zero, new Color(0.8f, 0f, 0f, 0f));
            UiFactory.Stretch(_damageFlash.rectTransform);

            _crosshair = UiFactory.Text("Mira", t, Vector2.zero, Vector2.zero, 26, TextAnchor.MiddleCenter);
            UiFactory.Center(_crosshair.rectTransform, new Vector2(40f, 40f));
            _crosshair.text = "+";

            _hitMarker = UiFactory.Text("Acerto", t, Vector2.zero, Vector2.zero, 34, TextAnchor.MiddleCenter, new Color(1f, 0.3f, 0.3f));
            UiFactory.Center(_hitMarker.rectTransform, new Vector2(60f, 60f));
            _hitMarker.text = "X";

            _prompt = UiFactory.Text("Interagir", t, Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter);
            UiFactory.Center(_prompt.rectTransform, new Vector2(900f, 40f), new Vector2(0f, -70f));

            _toast = UiFactory.Text("Aviso", t, Vector2.zero, Vector2.zero, 22, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.5f));
            UiFactory.Center(_toast.rectTransform, new Vector2(900f, 40f), new Vector2(0f, 180f));

            _status = UiFactory.Text("Status", t, Vector2.zero, Vector2.zero, 17, TextAnchor.LowerRight);
            UiFactory.Anchor(_status.rectTransform, new Vector2(1f, 0f), new Vector2(600f, 110f), new Vector2(-24f, 24f));

            _deathInfo = UiFactory.Text("Morte", t, Vector2.zero, Vector2.zero, 24, TextAnchor.MiddleCenter);
            UiFactory.Center(_deathInfo.rectTransform, new Vector2(1000f, 120f), new Vector2(0f, -120f));

            _help = UiFactory.Text("Ajuda_Prototipo", t, Vector2.zero, Vector2.zero, 15, TextAnchor.UpperRight, new Color(0.9f, 0.9f, 0.9f));
            UiFactory.Anchor(_help.rectTransform, new Vector2(1f, 1f), new Vector2(560f, 400f), new Vector2(-24f, -20f));
            _help.text = helpText;

            PrototypeDebugCommands.Feedback += ShowToast;
            PlayerPersistence.Saved += OnSaved;
        }

        private void OnDestroy()
        {
            PrototypeDebugCommands.Feedback -= ShowToast;
            PlayerPersistence.Saved -= OnSaved;
            BindInventory(null);
            if (_combat != null)
                _combat.HitConfirmed -= OnHit;
        }

        private void OnSaved() => ShowToast("Jogo salvo");

        private void ShowToast(string message)
        {
            _toast.text = message;
            _toastTimer = 2.5f;
        }

        private void OnHit(bool _) => _hitTimer = 0.2f;

        private void OnInventoryFailed(InventoryResult r)
        {
            if (_inventoryView == null || !_inventoryView.IsOpen)
                ShowToast(InventoryText.Describe(r));
        }

        private void BindInventory(PlayerInventory inv)
        {
            if (_inventory != null)
                _inventory.ActionFailed -= OnInventoryFailed;
            _inventory = inv;
            if (_inventory != null)
                _inventory.ActionFailed += OnInventoryFailed;
        }

        private void Update()
        {
            if (_inventoryView == null)
                _inventoryView = FindAnyObjectByType<InventoryView>();

            if (_vitals != PlayerVitals.Local)
            {
                _vitals = PlayerVitals.Local;
                BindInventory(_vitals != null ? _vitals.GetComponent<PlayerInventory>() : null);
                _interactor = _vitals != null ? _vitals.GetComponent<PlayerInteractor>() : null;
                _noise = _vitals != null ? _vitals.GetComponent<PlayerNoise>() : null;
                _life = _vitals != null ? _vitals.GetComponent<PlayerLife>() : null;
                if (_combat != null)
                    _combat.HitConfirmed -= OnHit;
                _combat = _vitals != null ? _vitals.GetComponent<PlayerCombat>() : null;
                if (_combat != null)
                    _combat.HitConfirmed += OnHit;
                _lastHealth = -1f;
            }

            bool hasPlayer = _vitals != null;
            bool dead = hasPlayer && _vitals.IsDead;
            bool menu = _inventoryView != null && _inventoryView.IsOpen;

            _crosshair.enabled = hasPlayer && !dead && !menu;

            string prompt = _interactor != null && !menu ? _interactor.CurrentPrompt : null;
            _prompt.text = string.IsNullOrEmpty(prompt) ? string.Empty : $"<b>[E]</b> {prompt}";

            // Marcador de acerto.
            _hitTimer -= Time.deltaTime;
            _hitMarker.enabled = _hitTimer > 0f;

            // Aviso temporário.
            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f)
                    _toast.text = string.Empty;
            }

            // Tela vermelha ao perder vida.
            if (hasPlayer)
            {
                if (_lastHealth >= 0f && _vitals.Health < _lastHealth - 0.5f)
                    _damageFlash.color = new Color(0.8f, 0f, 0f, Mathf.Clamp(0.15f + (_lastHealth - _vitals.Health) * 0.02f, 0.15f, 0.5f));
                _lastHealth = _vitals.Health;
            }
            Color fc = _damageFlash.color;
            fc.a = Mathf.MoveTowards(fc.a, 0f, Time.deltaTime * 0.8f);
            _damageFlash.color = fc;

            // Status (canto inferior direito).
            if (!hasPlayer)
            {
                _status.text = string.Empty;
                _deathInfo.text = string.Empty;
                return;
            }

            string status = string.Empty;
            if (_inventory != null && _inventory.Settings != null)
            {
                LoadLevel level = _inventory.Load;
                string color = level == LoadLevel.Leve ? "#9be29b" : level == LoadLevel.Pesado ? "#ffcc55" : "#ff6655";
                status += $"Peso: <color={color}>{_inventory.Weight:0.0} / {_inventory.Settings.carryCapacity:0} kg</color>" +
                          (level != LoadLevel.Leve ? $"  <color={color}>{InventoryText.Describe(level)}</color>" : "") + "\n";
                ItemDefinition held = _inventory.Model?.HeldItem?.Definition;
                status += $"Na mão: {(held != null ? held.displayName : "soco")}\n";
            }
            if (_noise != null)
            {
                NoiseLevel n = _noise.Level;
                string nc = n == NoiseLevel.Alto ? "#ff6655" : n == NoiseLevel.Medio ? "#ffcc55" : "#9be29b";
                status += $"Barulho: <color={nc}>{n}</color>\n";
            }
            if (_life != null)
                status += $"Tempo vivo: {FormatTime(_life.TimeAlive)}";
            _status.text = menu ? string.Empty : status; // o inventário já mostra peso e arma

            _deathInfo.text = dead && _life != null
                ? $"Você sobreviveu {FormatTime(_life.LastLifeSeconds)}.\n<b>Aperte R para renascer.</b>\n<size=18>Seus itens ficaram numa sacola onde você morreu.</size>"
                : string.Empty;

            _help.enabled = !menu && _inventory != null && _inventory.Settings != null && _inventory.Settings.allowDebugCommands;
        }

        private static string FormatTime(float seconds)
        {
            int s = Mathf.FloorToInt(seconds);
            return s >= 60 ? $"{s / 60} min {s % 60:00} s" : $"{s} s";
        }
    }
}
