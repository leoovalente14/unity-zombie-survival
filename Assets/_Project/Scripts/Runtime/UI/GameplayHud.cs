using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Combat;
using ZombieSurvival.Debugging;
using ZombieSurvival.Firearms;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// HUD dos sistemas 3 a 8 (apresentação pura), criada por código: mira, "[E] Pegar...", marcador de acerto,
    /// bordas vermelhas com dano ou pouca vida, avisos ("Jogo salvo", "Não cabe") e a lista de atalhos de teste (H).
    /// </summary>
    public sealed class GameplayHud : MonoBehaviour
    {
        [Tooltip("Texto da ajuda de atalhos (canto superior direito). Vazio = sem ajuda.")]
        [TextArea(4, 20)] [SerializeField] private string helpText;

        private const float LowHealth = 0.35f;

        private Image _crosshair;
        private KeyPrompt _prompt;
        private Text _hitMarker;
        private Text _help;
        private Image _damageEdges;
        private float _damage;

        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerInteractor _interactor;
        private PlayerCombat _combat;
        private PlayerFirearm _firearm;
        private float _lastHealth = -1f;
        private float _hitTimer;
        private InventoryView _inventoryView;

        private void Awake()
        {
            Transform t = transform;
            _damageEdges = UiShapes.Vignette("Dano", t, Color.clear);

            _crosshair = UiShapes.Fill("Mira", t, Vector2.zero, Vector2.zero, Color.white, 2);
            UiFactory.Center(_crosshair.rectTransform, new Vector2(5f, 5f));
            _crosshair.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.8f);

            _hitMarker = UiFactory.Text("Acerto", t, Vector2.zero, Vector2.zero, 26, TextAnchor.MiddleCenter, new Color(1f, 0.3f, 0.3f));
            UiFactory.Center(_hitMarker.rectTransform, new Vector2(60f, 60f));
            _hitMarker.text = "X";

            _prompt = new KeyPrompt("Interagir", t, -64f);

            _help = UiFactory.Text("Ajuda_Prototipo", t, Vector2.zero, Vector2.zero, 15, TextAnchor.UpperRight, new Color(0.9f, 0.9f, 0.9f));
            UiFactory.Anchor(_help.rectTransform, new Vector2(1f, 1f), new Vector2(560f, 400f), new Vector2(-24f, -20f));
            _help.text = helpText;

            PrototypeDebugCommands.Feedback += ShowToast;
            PlayerPersistence.Saved += OnSaved;
        }

        private void Start()
        {
            // As bordas vermelhas ficam atrás dos ícones (a VitalsHud já criou a fileira no Awake).
            _damageEdges.transform.SetParent(transform.parent, false);
            _damageEdges.transform.SetAsFirstSibling();
        }

        private void OnDestroy()
        {
            PrototypeDebugCommands.Feedback -= ShowToast;
            PlayerPersistence.Saved -= OnSaved;
            BindInventory(null);
            BindWeapons(null);
        }

        private void OnSaved() => ShowToast("Jogo salvo");

        private static void ShowToast(string message) => NoticeHud.Show(message, new Color(1f, 0.9f, 0.5f), 2.5f);

        private void OnHit(bool _) => ShowHit(false);

        /// <summary>Marcador de acerto; na cabeça é amarelo e maior.</summary>
        private void ShowHit(bool head)
        {
            _hitTimer = 0.2f;
            _hitMarker.color = head ? HudRules.Yellow : new Color(1f, 0.3f, 0.3f);
            _hitMarker.fontSize = head ? 34 : 26;
        }

        private static void OnDryFired(bool hasAmmo) =>
            NoticeHud.Show(hasAmmo ? "Pente vazio: R recarrega" : "Sem munição", NoticeHud.Bad, 2f);

        private void BindWeapons(PlayerVitals player)
        {
            if (_combat != null)
                _combat.HitConfirmed -= OnHit;
            if (_firearm != null)
            {
                _firearm.HitConfirmed -= ShowHit;
                _firearm.DryFired -= OnDryFired;
            }
            _combat = player != null ? player.GetComponent<PlayerCombat>() : null;
            _firearm = player != null ? player.GetComponent<PlayerFirearm>() : null;
            if (_combat != null)
                _combat.HitConfirmed += OnHit;
            if (_firearm != null)
            {
                _firearm.HitConfirmed += ShowHit;
                _firearm.DryFired += OnDryFired;
            }
        }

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
                BindWeapons(_vitals);
                _lastHealth = -1f;
            }

            bool hasPlayer = _vitals != null;
            bool dead = hasPlayer && _vitals.IsDead;
            bool menu = _inventoryView != null && _inventoryView.IsOpen;

            _crosshair.enabled = hasPlayer && !dead && !menu;

            string prompt = _interactor != null && !menu ? _interactor.CurrentPrompt : null;
            _prompt.Show("E", prompt);

            // Marcador de acerto.
            _hitTimer -= Time.deltaTime;
            _hitMarker.enabled = _hitTimer > 0f;

            UpdateDamageEdges(hasPlayer && !dead);

            _help.enabled = VitalsHud.HelpVisible && !menu && _inventory != null && _inventory.Settings != null && _inventory.Settings.allowDebugCommands;
        }

        /// <summary>Clarão ao perder vida e um vermelho constante, fraco, quando resta pouca.</summary>
        private void UpdateDamageEdges(bool alive)
        {
            _damage = Mathf.MoveTowards(_damage, 0f, Time.deltaTime * 0.8f);
            float low = 0f;
            if (alive && _vitals.Settings != null)
            {
                if (_lastHealth >= 0f && _vitals.Health < _lastHealth - 0.5f)
                    _damage = Mathf.Clamp(0.3f + (_lastHealth - _vitals.Health) * 0.02f, 0.3f, 0.75f);
                _lastHealth = _vitals.Health;
                low = 0.5f * Mathf.InverseLerp(LowHealth, 0f, _vitals.Health / _vitals.Settings.maxHealth);
            }
            else
            {
                _lastHealth = -1f;
                _damage = 0f;
            }
            _damageEdges.color = new Color(0.75f, 0.06f, 0.03f, Mathf.Max(_damage, low));
        }
    }
}
