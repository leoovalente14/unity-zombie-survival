using FishNet.Object;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Crafting;
using ZombieSurvival.Diseases;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Progression;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Persistence
{
    /// <summary>
    /// Salva e carrega o jogador (posição, vida/fome/sede, temperatura, doenças, sangramento, inventário, tempo vivo, nível). Só no servidor.
    /// Salva sozinho a cada autosaveSeconds, ao renascer e ao fechar o jogo.
    /// Um save por cena por enquanto (cada cena de teste tem o seu).
    /// </summary>
    public sealed class PlayerPersistence : NetworkBehaviour
    {
        [SerializeField] private float autosaveSeconds = 30f;

        /// <summary>(Servidor) acabou de salvar. A HUD mostra "Jogo salvo".</summary>
        public static event System.Action Saved;

        private PlayerVitals _vitals;
        private PlayerMotor _motor;
        private PlayerInventory _inventory;
        private PlayerLife _life;
        private PlayerTemperature _temperature;
        private PlayerDisease _disease;
        private PlayerBleeding _bleeding;
        private PlayerProgression _progression;
        private PlayerCrafting _crafting;
        private float _timer;
        private bool _loaded;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
            _motor = GetComponent<PlayerMotor>();
            _inventory = GetComponent<PlayerInventory>();
            _life = GetComponent<PlayerLife>();
            _temperature = GetComponent<PlayerTemperature>();
            _disease = GetComponent<PlayerDisease>();
            _bleeding = GetComponent<PlayerBleeding>();
            _progression = GetComponent<PlayerProgression>();
            _crafting = GetComponent<PlayerCrafting>();
        }

        /// <summary>Nome do arquivo. No multiplayer de verdade vai usar a conta do jogador.</summary>
        public string Slot
        {
            get
            {
                string who = Owner.IsValid && Owner.IsLocalClient ? "local" : "cliente" + OwnerId;
                return $"{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}_{who}";
            }
        }

        private void Update()
        {
            if (!IsServerInitialized)
                return;

            // Carrega no primeiro frame depois de nascer (quando vida/inventário já iniciaram).
            if (!_loaded)
            {
                _loaded = true;
                ServerLoad();
                _timer = autosaveSeconds;
                return;
            }

            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                _timer = autosaveSeconds;
                ServerSaveNow();
            }
        }

        private void OnApplicationQuit()
        {
            if (IsServerInitialized && _loaded)
                ServerSaveNow();
        }

        [Server]
        public void ServerSaveNow()
        {
            if (_vitals == null)
                return;

            VitalsState v = _vitals.ServerState;
            PlayerSaveData data = new PlayerSaveData
            {
                position = transform.position,
                yaw = transform.eulerAngles.y,
                health = v.Health,
                hunger = v.Hunger,
                thirst = v.Thirst,
                timeAlive = _life != null ? _life.TimeAlive : 0f,
                inventory = _inventory != null ? _inventory.ServerSnapshot() : default,
            };
            if (_temperature != null && _temperature.Settings != null)
            {
                TemperatureState t = _temperature.ServerState;
                data.hasTemperature = true;
                data.bodyTemperature = t.Body;
                data.wetness = t.Wetness;
            }
            if (_disease != null)
            {
                DiseaseState d = _disease.ServerState;
                data.infection = d.Infection;
                data.poison = d.Poison;
                data.infectionHold = d.InfectionHold;
            }
            if (_bleeding != null)
                data.bleeding = _bleeding.ServerState;
            if (_progression != null)
            {
                data.xp = _progression.Xp;
                data.perks = _progression.Spent;
            }
            if (_crafting != null)
                data.recipes = _crafting.ServerLearned;
            SaveSystem.Save(Slot, data);
            Saved?.Invoke();
        }

        [Server]
        private void ServerLoad()
        {
            if (!SaveSystem.TryLoad(Slot, out PlayerSaveData data))
                return;

            // O nível vem antes: ele muda a vida máxima e vale até para quem salvou morto (a perda já foi descontada).
            if (_progression != null)
                _progression.ServerLoadState(data.xp, data.perks);
            if (_crafting != null)
                _crafting.ServerLoadLearned(data.recipes);

            // Salvou morto (fechou na tela de morte): começa uma vida nova, sem itens.
            if (data.health <= 0f)
            {
                Debug.Log("[Save] O save era de um jogador morto; começando do zero.");
                return;
            }

            if (_vitals != null)
            {
                VitalsState v = _vitals.ServerState;
                v.Health = data.health;
                v.Hunger = data.hunger;
                v.Thirst = data.thirst;
                _vitals.ServerLoadState(v);
            }
            if (_inventory != null)
                _inventory.ServerLoad(data.inventory);
            if (_life != null)
                _life.ServerSetTimeAlive(data.timeAlive);
            if (_temperature != null && _temperature.Settings != null && data.hasTemperature)
            {
                TemperatureState t = _temperature.ServerState;
                t.Body = data.bodyTemperature;
                t.Wetness = data.wetness;
                _temperature.ServerLoadState(t);
            }
            if (_disease != null)
                _disease.ServerLoadState(new DiseaseState { Infection = data.infection, Poison = data.poison, InfectionHold = data.infectionHold });
            if (_bleeding != null)
                _bleeding.ServerLoadState(data.bleeding);
            if (_motor != null)
                _motor.ServerTeleport(data.position, data.yaw);

            Debug.Log($"[Save] Jogo carregado de {SaveSystem.PathFor(Slot)}");
        }
    }
}
