using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;

namespace ZombieSurvival.Loot
{
    /// <summary>
    /// Armário / gaveteiro / caixa militar. E = abrir (o inventário abre com o conteúdo ao lado).
    /// Os itens começam ESCONDIDOS e vão sendo identificados um por um enquanto alguém está com ele aberto.
    /// O que já foi identificado fica identificado (para todos). Quando esvazia, enche de novo depois de um tempo.
    /// O conteúdo mora só no servidor; quem está olhando recebe uma "foto" (PlayerLooting).
    /// </summary>
    public sealed class LootContainer : NetworkBehaviour, IInteractable
    {
        [SerializeField] private string title = "Armário";
        [Min(1)] [SerializeField] private int width = 5;
        [Min(1)] [SerializeField] private int height = 4;
        [SerializeField] private SearchTiming timing = SearchTiming.Default;

        [Header("Loot")]
        [SerializeField] private LootTable table;
        [Tooltip("Quantos sorteios da tabela ao encher (mínimo e máximo).")]
        [Min(0)] [SerializeField] private int minRolls = 2;
        [Min(0)] [SerializeField] private int maxRolls = 4;
        [Tooltip("Segundos vazio (e sem ninguém olhando) até encher de novo.")]
        [Min(1f)] [SerializeField] private float respawnSeconds = 120f;

        /// <summary>(Servidor) o conteúdo mudou: quem está olhando precisa de uma foto nova.</summary>
        public event Action ServerChanged;

        private readonly SyncVar<string> _title = new SyncVar<string>();
        private readonly SyncVar<bool> _open = new SyncVar<bool>();
        private readonly List<PlayerLooting> _viewers = new List<PlayerLooting>();
        private LootContainerModel _model;
        private float _respawnTimer;
        private ContainerDoors _doors;

        public string Title => string.IsNullOrEmpty(_title.Value) ? title : _title.Value;
        public string Prompt => $"Abrir {Title}";
        public LootContainerModel ServerModel => _model;

        /// <summary>Ajusta o armário antes de spawnar (só no servidor; usado pelo LootContainerPoint).</summary>
        public void ServerConfigure(string newTitle, int gridWidth, int gridHeight, LootTable lootTable, int rollsMin, int rollsMax, float respawn)
        {
            title = newTitle;
            width = Mathf.Clamp(gridWidth, 1, 8);
            height = Mathf.Clamp(gridHeight, 1, 8);
            table = lootTable;
            minRolls = Mathf.Max(0, rollsMin);
            maxRolls = Mathf.Max(minRolls, rollsMax);
            respawnSeconds = Mathf.Max(1f, respawn);
        }

        private void Awake()
        {
            _doors = GetComponent<ContainerDoors>();
            _open.OnChange += (_, open, _) =>
            {
                if (_doors != null)
                    _doors.SetOpen(open, instant: false);
            };
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (_doors != null)
                _doors.SetOpen(_open.Value, instant: true); // quem entra depois já vê a porta como está
        }

        public override void OnStartServer()
        {
            base.OnStartServer();
            _title.Value = title;
            _model = new LootContainerModel(Mathf.Clamp(width, 1, 8), Mathf.Clamp(height, 1, 8), timing);
            Refill();
        }

        public override void OnStopServer()
        {
            base.OnStopServer();
            foreach (PlayerLooting viewer in _viewers.ToArray())
            {
                if (viewer != null)
                    viewer.ServerCloseIfViewing(this);
            }
            _viewers.Clear();
        }

        private void Update()
        {
            if (!IsServerInitialized || _model == null)
                return;

            _viewers.RemoveAll(v => v == null);
            _open.Value = _viewers.Count > 0; // portas abertas enquanto alguém mexe
            if (_model.Tick(Time.deltaTime, _viewers.Count > 0))
                NotifyChanged();

            if (_model.IsEmpty && _viewers.Count == 0)
            {
                _respawnTimer -= Time.deltaTime;
                if (_respawnTimer <= 0f)
                    Refill();
            }
            else
            {
                _respawnTimer = respawnSeconds;
            }
        }

        public void ServerInteract(GameObject player)
        {
            if (!IsServerInitialized)
                return;
            PlayerLooting looting = player.GetComponent<PlayerLooting>();
            if (looting != null)
                looting.ServerOpenContainer(this);
        }

        internal void AddViewer(PlayerLooting viewer)
        {
            if (!_viewers.Contains(viewer))
                _viewers.Add(viewer);
        }

        internal void RemoveViewer(PlayerLooting viewer) => _viewers.Remove(viewer);

        /// <summary>(Servidor) avisa quem está olhando que algo mudou.</summary>
        public void NotifyChanged() => ServerChanged?.Invoke();

        private void Refill()
        {
            _respawnTimer = respawnSeconds;
            _model.Clear();
            if (table != null)
            {
                int rolls = UnityEngine.Random.Range(minRolls, maxRolls + 1);
                for (int i = 0; i < rolls; i++)
                {
                    if (table.Roll(out var item, out int count))
                        _model.AddAuto(item, count, hidden: true, DurabilityLogic.LootWear(item, UnityEngine.Random.value));
                }
            }
            NotifyChanged();
        }
    }
}
