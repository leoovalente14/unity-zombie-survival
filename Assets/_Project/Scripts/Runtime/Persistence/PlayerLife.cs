using FishNet.Component.Spawning;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Building;
using ZombieSurvival.Diseases;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Persistence
{
    /// <summary>
    /// Morte e renascimento:
    /// - Ao morrer, tudo do inventário cai numa sacola no lugar da morte (dá para voltar e pegar).
    /// - Perde parte do nível (Sistema 15, PlayerProgression).
    /// - R pede para renascer: o servidor enche vida/fome/sede e leva o jogador a um ponto de nascimento.
    /// - Conta o tempo vivo (mostrado na tela de morte e na de nível).
    /// </summary>
    public sealed class PlayerLife : NetworkBehaviour
    {
        private readonly SyncVar<float> _timeAlive = new SyncVar<float>(new SyncTypeSettings(1f));
        private readonly SyncVar<float> _lastLifeSeconds = new SyncVar<float>();

        private PlayerVitals _vitals;
        private PlayerMotor _motor;
        private PlayerInventory _inventory;
        private bool _wasDead;

        /// <summary>Segundos vivo nesta vida.</summary>
        public float TimeAlive => _timeAlive.Value;
        /// <summary>Quanto durou a última vida (mostrado na tela de morte).</summary>
        public float LastLifeSeconds => _lastLifeSeconds.Value;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            _motor = GetComponent<PlayerMotor>();
            _inventory = GetComponent<PlayerInventory>();
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            if (_vitals != null)
                _vitals.Died += OnDied;
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            if (_vitals != null)
                _vitals.Died -= OnDied;
        }

        private void Update()
        {
            if (IsServerInitialized && _vitals != null)
            {
                bool dead = _vitals.IsDead;
                if (!dead)
                    _timeAlive.Value += Time.deltaTime;
                else if (!_wasDead)
                    _lastLifeSeconds.Value = _timeAlive.Value; // guardado aqui: pelo evento Died o valor chegava 0 na tela
                _wasDead = dead;
            }

            if (IsOwner && _vitals != null && _vitals.IsDead)
            {
                Keyboard kb = Keyboard.current;
                if (kb != null && kb.rKey.wasPressedThisFrame)
                    ServerRequestRespawn();
            }
        }

        private void OnDied(PlayerVitals vitals)
        {
            if (!IsServerInitialized)
                return;

            if (TryGetComponent(out PlayerProgression progression)) progression.ServerDied();
            if (_inventory != null)
                _inventory.ServerDropAllAsBag(transform.position, "Seus itens");
            // Morreu: as doenças e o ferimento acabam junto (não continuam na tela de morte nem passam para a próxima vida).
            if (TryGetComponent(out PlayerDisease disease)) disease.ServerReset();
            if (TryGetComponent(out PlayerBleeding bleeding)) bleeding.ServerReset();
        }

        [ServerRpc]
        private void ServerRequestRespawn()
        {
            if (_vitals == null || !_vitals.IsDead)
                return;
            ServerRespawn();
        }

        /// <summary>Renasce num ponto de nascimento (servidor).</summary>
        [Server]
        public void ServerRespawn()
        {
            _vitals.RestoreAll();
            // Vida nova começa limpa. Feito aqui direto (e não só pelo evento Revived, que no host chega
            // depois do salvamento abaixo e às vezes não reseta a tempo).
            if (TryGetComponent(out PlayerDisease disease)) disease.ServerReset();
            if (TryGetComponent(out PlayerTemperature temperature)) temperature.ServerReset();
            if (TryGetComponent(out PlayerBleeding bleeding)) bleeding.ServerReset();
            _timeAlive.Value = 0f;
            if (_motor != null)
                _motor.ServerTeleport(PickSpawnPoint(), Random.Range(0f, 360f));
            GetComponent<PlayerPersistence>()?.ServerSaveNow();
        }

        [Server]
        public void ServerSetTimeAlive(float seconds) => _timeAlive.Value = Mathf.Max(0f, seconds);

        private Vector3 PickSpawnPoint()
        {
            // Cama marcada (Sistema 19).
            Bed bed = TryGetComponent(out PlayerBuilding building) ? Bed.Of(building.ServerKey) : null;
            if (bed != null)
                return bed.transform.position + Vector3.up * 0.6f;
            PlayerSpawner spawner = NetworkManager != null ? NetworkManager.GetComponent<PlayerSpawner>() : null;
            if (spawner != null && spawner.Spawns != null && spawner.Spawns.Length > 0)
            {
                Transform t = spawner.Spawns[Random.Range(0, spawner.Spawns.Length)];
                if (t != null)
                    return t.position;
            }
            return Vector3.up * 0.1f;
        }
    }
}
