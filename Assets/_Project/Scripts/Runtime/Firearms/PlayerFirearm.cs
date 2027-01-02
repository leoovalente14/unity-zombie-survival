using System;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Combat;
using ZombieSurvival.Items;
using ZombieSurvival.Noise;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.UI;
using ZombieSurvival.Vitals;
using Random = UnityEngine.Random;

namespace ZombieSurvival.Firearms
{
    /// <summary>
    /// Arma de fogo na mão (Sistema 13): clique atira, botão direito mira, R recarrega, B troca o modo de tiro.
    ///
    /// "Jogador pede, servidor decide": o dono pede cada tiro com a direção da mira e já vê o clarão, o som e o recuo;
    /// o servidor confere pente e cadência, sorteia o espalhamento, traça a bala, aplica o dano e faz o barulho.
    /// A bala sai dos olhos do personagem (o servidor usa a posição dele, não a que o cliente diz).
    /// Para PvP no futuro falta compensar o atraso da rede: hoje o servidor usa a posição atual dos alvos.
    /// </summary>
    public sealed class PlayerFirearm : NetworkBehaviour, IFirearmStatus
    {
        /// <summary>O que o jogador está apertando neste quadro.</summary>
        public struct Controls
        {
            public bool FirePressed;
            public bool FireHeld;
            public bool AimHeld;
            public bool Reload;
            public bool SwitchMode;
        }

        private const float DrawSeconds = 0.35f;
        private const float MovingSpeed = 0.5f;

        /// <summary>(Dono) o tiro acertou um alvo vivo; true = na cabeça.</summary>
        public event Action<bool> HitConfirmed;
        /// <summary>(Dono) apertou o gatilho com o pente vazio; true = ainda tem munição guardada.</summary>
        public event Action<bool> DryFired;

        /// <summary>(Dono) apertou o gatilho com a arma travada ou quebrada.</summary>
        public event Action Blocked;

        private readonly SyncVar<bool> _reloading = new SyncVar<bool>();

        private PlayerMotor _motor;
        private PlayerVitals _vitals;
        private PlayerInventory _inventory;
        private PlayerInputReader _input;
        private PlayerCombat _combat;
        private PlayerProgression _progression;

        // Dono
        private readonly Dictionary<int, int> _modes = new Dictionary<int, int>(); // uid da arma -> modo de tiro
        private FireClock _clock;
        private BurstTracker _burst;
        private int _heldUid;
        private float _readyAt;
        private bool _wasLocked;
        private bool _triggerArmed;
        private float _localReloadStart;
        private float _localReloadEnd;

        // Servidor
        private FireRateGuard _serverRate;
        private BurstTracker _serverBurst;
        private int _serverReloadUid;
        private float _serverReloadEnd;
        private readonly RaycastHit[] _hits = new RaycastHit[32];

        /// <summary>0 = arma na cintura, 1 = mirando.</summary>
        public float AimBlend { get; private set; }
        /// <summary>Visão da luneta: 0 = não aparece, 1 = tela inteira. Só em 1ª pessoa, no fim do movimento de mirar.</summary>
        public float ScopeBlend { get; private set; }
        /// <summary>Tranco do último tiro (1 = acabou de atirar).</summary>
        public float Kick { get; private set; }
        /// <summary>Quanto a arma está abaixada (recarregando ou acabou de ser empunhada).</summary>
        public float Lowered { get; private set; }
        public bool IsReloading => Time.time < _localReloadEnd || _reloading.Value;

        /// <summary>Testes automáticos usam isto no lugar do teclado e do mouse.</summary>
        public Func<Controls> ControlsOverride { get; set; }

        /// <summary>Habilidade Mira (Sistema 15): multiplica recuo e espalhamento.</summary>
        private float AimSkill => _progression != null ? _progression.AimMultiplier : 1f;
        private bool IsDead => _vitals != null && _vitals.IsDead;
        private ItemInstance LocalGun
        {
            get
            {
                ItemInstance held = _inventory != null ? _inventory.Model?.HeldItem : null;
                return held != null && held.Definition.IsFirearm ? held : null;
            }
        }

        private void Awake()
        {
            _motor = GetComponent<PlayerMotor>();
            _vitals = GetComponent<PlayerVitals>();
            _inventory = GetComponent<PlayerInventory>();
            _input = GetComponent<PlayerInputReader>();
            _combat = GetComponent<PlayerCombat>();
            _progression = GetComponent<PlayerProgression>();
        }

        public bool TryGetFirearm(out int loaded, out string fireMode)
        {
            ItemInstance gun = LocalGun;
            loaded = gun != null ? gun.Loaded : 0;
            fireMode = gun == null ? null : ModeOf(gun) == FireMode.Auto ? "Auto" : "Semi";
            return gun != null;
        }

        private FireMode ModeOf(ItemInstance gun) => gun.Definition.firearm.ModeAt(_modes.TryGetValue(gun.Uid, out int i) ? i : 0);

        private void Update()
        {
            if (IsServerInitialized)
                UpdateServerReload();
            if (IsOwner && _input != null)
                UpdateOwner();
        }

        // ------------------------------------------------------------------ Dono

        private Controls ReadControls()
        {
            if (ControlsOverride != null)
                return ControlsOverride();

            // O clique que prende o mouse de volta (ou que fecha uma tela) não atira.
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            bool usable = locked && _wasLocked;
            _wasLocked = locked;
            Mouse mouse = Mouse.current;
            Keyboard kb = Keyboard.current;
            if (!usable || mouse == null || kb == null || ZombieSurvival.Building.PlayerBuilding.IsBusy)
                return default;
            return new Controls
            {
                FirePressed = mouse.leftButton.wasPressedThisFrame,
                FireHeld = mouse.leftButton.isPressed,
                AimHeld = mouse.rightButton.isPressed,
                Reload = kb.rKey.wasPressedThisFrame,
                SwitchMode = kb.bKey.wasPressedThisFrame,
            };
        }

        private void UpdateOwner()
        {
            float now = Time.time, dt = Time.deltaTime;
            Controls c = ReadControls();
            ItemInstance gun = IsDead ? null : LocalGun;
            int uid = gun != null ? gun.Uid : 0;
            if (uid != _heldUid)
            {
                // Trocou de arma: larga o gatilho, cancela a recarga e leva um instante para levantar.
                _heldUid = uid;
                _readyAt = now + DrawSeconds;
                _triggerArmed = false;
                _localReloadEnd = 0f;
                _burst = default;
                AimBlend = 0f;
                Lowered = 1f;
            }

            if (c.FirePressed)
                _triggerArmed = true;
            else if (!c.FireHeld)
                _triggerArmed = false;

            FirearmStats stats = gun?.Definition.firearm;
            bool reloading = gun != null && IsReloading;
            bool aiming = gun != null && c.AimHeld && !reloading && now >= _readyAt;

            if (gun != null && now >= _readyAt)
            {
                if (c.SwitchMode && stats.fireModes != null && stats.fireModes.Length > 1)
                {
                    _modes[uid] = ((_modes.TryGetValue(uid, out int i) ? i : 0) + 1) % stats.fireModes.Length;
                    ShotEffects.Instance.PlayClick(transform.position, ShotEffects.Click.Mode);
                }
                if (c.Reload && !reloading)
                    reloading = TryStartReload(gun);
                if (!reloading)
                    UpdateTrigger(gun, stats, c.FirePressed, _triggerArmed, aiming, now);
            }

            _input.BlockRun = gun != null && (aiming || (_triggerArmed && !reloading));
            UpdatePose(stats, aiming, reloading, now, dt);
        }

        private bool TryStartReload(ItemInstance gun)
        {
            FirearmStats s = gun.Definition.firearm;
            if (!gun.Jammed && gun.Loaded >= s.magazineSize)
                return false;
            if (!gun.Jammed && _inventory.Model.CountOf(gun.Definition.ammo) <= 0)
            {
                DryFired?.Invoke(false);
                return false;
            }
            _localReloadStart = Time.time;
            _localReloadEnd = Time.time + (gun.Jammed ? DurabilityLogic.UnjamSeconds : s.reloadSeconds);
            ServerReload();
            return true;
        }

        private void UpdateTrigger(ItemInstance gun, FirearmStats s, bool pressed, bool held, bool aiming, float now)
        {
            if (gun.Jammed || DurabilityLogic.IsBroken(gun))
            {
                if (pressed)
                {
                    ShotEffects.Instance.PlayClick(transform.position, ShotEffects.Click.Dry);
                    Blocked?.Invoke();
                }
                return;
            }
            if (pressed && gun.Loaded <= 0)
            {
                ShotEffects.Instance.PlayClick(transform.position, ShotEffects.Click.Dry);
                DryFired?.Invoke(_inventory.Model.CountOf(gun.Definition.ammo) > 0);
                return;
            }

            int shots = _clock.Tick(now, s.ShotInterval, ModeOf(gun), pressed, held, gun.Loaded);
            for (int i = 0; i < shots; i++)
            {
                gun.Loaded--; // previsão: o servidor desconta o dele e corrige se recusar
                DurabilityLogic.Use(gun);
                ServerShoot(AimDirection(s), aiming);

                Vector2 recoil = FirearmLogic.Recoil(s, _burst.Shoot(now, s), aiming) * AimSkill;
                _input.Recoil += recoil;
                Kick = 1f;
                ShotEffects.Instance.PlayShot(MuzzlePosition(s), _input.AimRotation * Vector3.forward);
            }
        }

        /// <summary>
        /// Direção dos olhos do personagem até o ponto que está no meio da tela.
        /// Em 1ª pessoa é a própria câmera; em 3ª, a câmera fica ao lado, então acha primeiro o ponto mirado.
        /// </summary>
        private Vector3 AimDirection(FirearmStats s)
        {
            Vector3 forward = _input.AimRotation * Vector3.forward;
            PlayerCameraRig rig = PlayerCameraRig.Instance;
            if (rig == null || rig.Mode == PlayerCameraRig.ViewMode.FirstPerson)
                return forward;

            Vector3 eye = EyePosition;
            Vector3 cam = rig.transform.position;
            // Começa na altura do personagem: nada entre a câmera e ele conta como alvo.
            Vector3 start = cam + forward * Mathf.Max(0f, Vector3.Dot(eye - cam, forward));
            Vector3 point = Trace(start, forward, s.maxRange, out RaycastHit hit) ? hit.point : start + forward * s.maxRange;
            return (point - eye).normalized;
        }

        private void UpdatePose(FirearmStats s, bool aiming, bool reloading, float now, float dt)
        {
            AimBlend = Mathf.MoveTowards(AimBlend, aiming ? 1f : 0f, dt / (s != null ? s.aimSeconds : 0.18f));
            Kick = Mathf.MoveTowards(Kick, 0f, dt * 10f);

            // Abaixa no começo da recarga e sobe no fim.
            bool low = now < _readyAt - DrawSeconds * 0.6f || (reloading && now < _localReloadEnd - 0.25f && now >= _localReloadStart);
            Lowered = Mathf.MoveTowards(Lowered, s != null && low ? 1f : 0f, dt * 5f);

            if (s == null || _burst.SecondsSinceShot(now) > s.ShotInterval * 1.5f)
                _input.Recoil = Vector2.Lerp(_input.Recoil, Vector2.zero, 1f - Mathf.Exp(-(s != null ? s.recoilRecovery : 9f) * dt));

            PlayerCameraRig rig = PlayerCameraRig.Instance;
            if (rig == null)
                return;
            float smooth = Mathf.SmoothStep(0f, 1f, AimBlend);
            float fov = s != null ? s.aimFov : rig.NormalFov;
            rig.SetAim(smooth, fov);
            bool scope = s != null && s.scoped && rig.Mode == PlayerCameraRig.ViewMode.FirstPerson;
            ScopeBlend = scope ? Mathf.InverseLerp(0.7f, 1f, AimBlend) : 0f;
            _input.LookScale = Mathf.Lerp(1f, FirearmLogic.AimSensitivity(fov, rig.NormalFov), smooth);
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (IsOwner && PlayerCameraRig.Instance != null)
                PlayerCameraRig.Instance.SetAim(0f, PlayerCameraRig.Instance.NormalFov);
        }

        [TargetRpc]
        private void TargetHit(NetworkConnection conn, bool head) => HitConfirmed?.Invoke(head);

        // ------------------------------------------------------------------ Servidor

        [ServerRpc]
        private void ServerShoot(Vector3 direction, bool aiming)
        {
            ItemInstance gun = _inventory != null ? _inventory.ServerModel.HeldItem : null;
            bool validDirection = direction.sqrMagnitude > 0.5f && direction.sqrMagnitude < 2f; // NaN também cai fora
            if (IsDead || _reloading.Value || gun == null || !gun.Definition.IsFirearm || gun.Loaded <= 0 || gun.Jammed || DurabilityLogic.IsBroken(gun) || !validDirection
                || !_serverRate.TryShoot(Time.time, gun.Definition.firearm.ShotInterval))
            {
                _inventory?.ServerResync();
                return;
            }

            FirearmStats s = gun.Definition.firearm;
            gun.Loaded--;
            float condition = DurabilityLogic.Condition(gun);
            DurabilityLogic.Use(gun);

            MotorState state = _motor.State;
            bool moving = new Vector2(state.Velocity.x, state.Velocity.z).magnitude > MovingSpeed;
            float spread = FirearmLogic.Spread(s, _serverBurst.Heat(Time.time, s), aiming, moving, !state.Grounded) * AimSkill * DurabilityLogic.SpreadMultiplier(condition);
            _serverBurst.Shoot(Time.time, s);
            direction = FirearmLogic.ApplySpread(direction.normalized, spread, Random.value, Random.value);

            Vector3 eye = EyePosition;
            ShotSurface surface = ShotSurface.None;
            Vector3 end = eye + direction * s.maxRange, normal = -direction;
            if (Trace(eye, direction, s.maxRange, out RaycastHit hit))
            {
                end = hit.point;
                normal = hit.normal;
                surface = ShotSurface.Solid;
                IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive)
                {
                    surface = ShotSurface.Flesh;
                    bool head = target.IsHeadshot(new Ray(eye, direction));
                    target.ServerTakeDamage(FirearmLogic.Damage(s, hit.distance, head), transform.position, this);
                    if (Owner.IsValid)
                        TargetHit(Owner, head);
                }
            }

            NoiseSystem.Emit(transform.position, s.noiseRadius);
            ObserversShot(gun.Definition.id, end, normal, surface);

            // A bala sai e a cápsula fica presa: o próximo tiro é que não acontece.
            if (Random.value < DurabilityLogic.JamChance(condition))
            {
                gun.Jammed = true;
                _inventory.ServerResync();
            }
        }

        [ServerRpc]
        private void ServerReload()
        {
            ItemInstance gun = _inventory != null ? _inventory.ServerModel.HeldItem : null;
            if (IsDead || _reloading.Value || gun == null || !gun.Definition.IsFirearm
                || (!gun.Jammed && (gun.Loaded >= gun.Definition.firearm.magazineSize || _inventory.ServerModel.CountOf(gun.Definition.ammo) <= 0)))
                return;
            _serverReloadUid = gun.Uid;
            _serverReloadEnd = Time.time + (gun.Jammed ? DurabilityLogic.UnjamSeconds : gun.Definition.firearm.reloadSeconds);
            _reloading.Value = true;
            ObserversReload();
        }

        private void UpdateServerReload()
        {
            if (!_reloading.Value)
                return;
            bool sameGun = _inventory.ServerModel.HeldUid == _serverReloadUid;
            if (!IsDead && sameGun && Time.time < _serverReloadEnd)
                return;
            _reloading.Value = false;
            if (!IsDead && sameGun)
                _inventory.ServerReloadHeld();
        }

        // ------------------------------------------------------------------ Todos

        private Vector3 EyePosition => transform.position + Vector3.up * _motor.EyeHeight;

        /// <summary>Primeira coisa que a bala encontra, ignorando quem atirou e as áreas invisíveis (triggers).</summary>
        private bool Trace(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            nearest = default;
            bool found = false;
            int count = Physics.RaycastNonAlloc(origin, direction, _hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (_hits[i].transform.IsChildOf(transform) || (found && _hits[i].distance >= nearest.distance))
                    continue;
                nearest = _hits[i];
                found = true;
            }
            return found;
        }

        private Vector3 MuzzlePosition(FirearmStats s)
        {
            if (IsOwner && _combat != null && _combat.TryGetViewPoint(s.muzzle, out Vector3 world))
                return world;
            Transform body = _motor.VisualRoot;
            return body.position + Vector3.up * (_motor.EyeHeight - 0.25f) + body.forward * 0.7f + body.right * 0.2f;
        }

        [ObserversRpc]
        private void ObserversShot(string itemId, Vector3 end, Vector3 normal, ShotSurface surface)
        {
            ItemDefinition def = _inventory.Database.Get(itemId);
            if (def == null)
                return;
            Vector3 muzzle = MuzzlePosition(def.firearm);
            if (!IsOwner) // o dono já viu e ouviu na hora do clique
                ShotEffects.Instance.PlayShot(muzzle, end - muzzle);
            ShotEffects.Instance.PlayBullet(muzzle, end, normal, surface);
        }

        [ObserversRpc]
        private void ObserversReload() => ShotEffects.Instance.PlayClick(transform.position, ShotEffects.Click.Reload);
    }
}
