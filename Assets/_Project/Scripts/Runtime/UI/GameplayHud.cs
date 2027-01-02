using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Building;
using ZombieSurvival.Combat;
using ZombieSurvival.Debugging;
using ZombieSurvival.Firearms;
using ZombieSurvival.Gathering;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Persistence;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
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
        private RectTransform _scope;
        private CanvasGroup _scopeGroup;
        private float _damage;

        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerInteractor _interactor;
        private PlayerCombat _combat;
        private PlayerFirearm _firearm;
        private float _lastHealth = -1f;
        private float _hitTimer;
        private bool _weaponBad;
        private int _weaponUid;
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
            PlayerProgression.XpGained += OnXpGained;
            PlayerProgression.LeveledUp += OnLeveledUp;
            ResourceNode.Feedback += OnHarvest;
            PlayerBuilding.Notice += OnHarvest;
            BuildHud.Create(t);
        }

        private void Start()
        {
            // As bordas vermelhas ficam atrás dos ícones (a VitalsHud já criou a fileira no Awake).
            _damageEdges.transform.SetParent(transform.parent, false);
            _damageEdges.transform.SetAsFirstSibling();
            CreateScope();
        }

        /// <summary>Luneta: a imagem redonda no meio e preto nos lados da tela. Fica atrás de todos os ícones.</summary>
        private void CreateScope()
        {
            _scope = UiFactory.Rect("Luneta", transform.parent, Vector2.zero, Vector2.zero);
            _scope.SetAsFirstSibling();
            _scopeGroup = _scope.gameObject.AddComponent<CanvasGroup>();
            _scopeGroup.alpha = 0f;
            UiFactory.Stretch(UiShapes.Scope("Visao", _scope).rectTransform);
            for (int side = 0; side <= 1; side++)
            {
                RectTransform bar = UiFactory.Image(side == 0 ? "Lado_E" : "Lado_D", _scope, Vector2.zero, Vector2.zero, Color.black).rectTransform;
                bar.anchorMin = new Vector2(side, 0f);
                bar.anchorMax = new Vector2(side, 1f);
                bar.pivot = new Vector2(1f - side, 0.5f);
                bar.sizeDelta = new Vector2(3000f, 0f);
                bar.anchoredPosition = Vector2.zero;
            }
        }

        private void UpdateScope(bool visible)
        {
            float blend = visible && _firearm != null ? _firearm.ScopeBlend : 0f;
            _scopeGroup.alpha = blend;
            if (blend <= 0f)
                return;
            float height = ((RectTransform)_scope.parent).rect.height;
            UiFactory.Center(_scope, new Vector2(height, height));
        }

        private void OnDestroy()
        {
            PrototypeDebugCommands.Feedback -= ShowToast;
            PlayerPersistence.Saved -= OnSaved;
            PlayerProgression.XpGained -= OnXpGained;
            PlayerProgression.LeveledUp -= OnLeveledUp;
            ResourceNode.Feedback -= OnHarvest;
            PlayerBuilding.Notice -= OnHarvest;
            BindInventory(null);
            BindWeapons(null);
        }

        private static void OnXpGained(float amount) => NoticeHud.Show($"+{amount:0} XP", HudRules.White, 2f);

        private static void OnLeveledUp(int level) =>
            NoticeHud.Show($"Você chegou ao nível {level}! Use seus pontos na estrela do Tab", NoticeHud.Good, 6f);

        private static void OnHarvest(string message, bool good) => NoticeHud.Show(message, good ? HudRules.White : NoticeHud.Bad, 2f);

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
                _firearm.Blocked -= ShowWeaponProblem;
            }
            _combat = player != null ? player.GetComponent<PlayerCombat>() : null;
            _firearm = player != null ? player.GetComponent<PlayerFirearm>() : null;
            if (_combat != null)
                _combat.HitConfirmed += OnHit;
            if (_firearm != null)
            {
                _firearm.HitConfirmed += ShowHit;
                _firearm.DryFired += OnDryFired;
                _firearm.Blocked += ShowWeaponProblem;
            }
        }

        /// <summary>A arma da mão travou ou quebrou agora? (Troca de arma não conta.)</summary>
        private void WatchWeapon()
        {
            ItemInstance held = _inventory != null ? _inventory.Model?.HeldItem : null;
            bool bad = held != null && (held.Jammed || DurabilityLogic.IsBroken(held));
            if (bad && !_weaponBad && held.Uid == _weaponUid)
                ShowWeaponProblem();
            _weaponBad = bad;
            _weaponUid = held != null ? held.Uid : 0;
        }

        private void ShowWeaponProblem()
        {
            bool broken = DurabilityLogic.IsBroken(_inventory.Model?.HeldItem);
            NoticeHud.Show(broken ? "Sua arma quebrou: conserte com um kit de arma" : "A arma travou: R destrava", NoticeHud.Bad, 3f);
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
            bool menu = PlayerCameraRig.Instance != null && PlayerCameraRig.Instance.MenuOpen;

            UpdateScope(hasPlayer && !dead);
            _crosshair.enabled = hasPlayer && !dead && !menu;

            string prompt = _interactor != null && !menu ? _interactor.CurrentPrompt : null;
            _prompt.Show("E", prompt);

            WatchWeapon();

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
                low = 0.5f * Mathf.InverseLerp(LowHealth, 0f, _vitals.Health / _vitals.MaxHealth);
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
