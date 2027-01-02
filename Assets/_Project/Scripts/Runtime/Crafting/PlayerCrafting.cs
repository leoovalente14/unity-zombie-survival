using System;
using System.Collections.Generic;
using System.Linq;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Progression;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Crafting
{
    /// <summary>
    /// Liga a fabricação à rede: o dono pede, o servidor conta o tempo e decide.
    /// Os materiais só são gastos no fim, então cancelar (ou morrer) no meio não perde nada.
    /// </summary>
    public sealed class PlayerCrafting : NetworkBehaviour
    {
        /// <summary>O jogador desta máquina (null até ele nascer). A tela usa isto.</summary>
        public static PlayerCrafting Local { get; private set; }

        [SerializeField] private RecipeBook book;

        /// <summary>(Dono) começou, parou ou passou para o próximo da fila.</summary>
        public event Action ProgressChanged;
        /// <summary>(Dono) um item ficou pronto. true = não coube e caiu no chão.</summary>
        public event Action<RecipeDefinition, bool> Crafted;
        /// <summary>(Dono) o servidor recusou ou parou no meio.</summary>
        public event Action<CraftResult> Failed;

        /// <summary>(Dono) usou uma bancada: a tela abre nas receitas dela.</summary>
        public static event Action<BenchKind> BenchOpened;
        /// <summary>(Dono) aprendeu uma receita com uma planta.</summary>
        public static event Action<RecipeDefinition> Learned;

        public RecipeBook Book => book;

        /// <summary>Bancadas por perto e receitas aprendidas. Vale no servidor e no dono.</summary>
        public CraftContext Context => new CraftContext { Benches = Workbench.Near(transform.position), Learned = _learned };

        /// <summary>(Dono) receita em andamento (null = nada).</summary>
        public RecipeDefinition Current { get; private set; }
        /// <summary>(Dono) quantos faltam, contando o atual.</summary>
        public int Remaining { get; private set; }
        /// <summary>(Dono) andamento do item atual, de 0 a 1.</summary>
        public float Progress => Current != null ? Mathf.Clamp01((Time.time - _clientStart) / SecondsFor(Current)) : 0f;

        /// <summary>Tempo de uma receita para este jogador, contando o Artesanato.</summary>
        public float SecondsFor(RecipeDefinition recipe) => recipe.seconds * (_progression != null ? _progression.CraftTimeMultiplier : 1f);

        private readonly SyncList<string> _learned = new SyncList<string>(new SyncTypeSettings(ReadPermission.OwnerOnly));
        private PlayerInventory _inventory;
        private PlayerProgression _progression;
        private PlayerVitals _vitals;
        private float _clientStart;

        private RecipeDefinition _serverRecipe;
        private int _serverRemaining;
        private float _serverEndsAt;

        private void Awake()
        {
            _inventory = GetComponent<PlayerInventory>();
            _vitals = GetComponent<PlayerVitals>();
            _progression = GetComponent<PlayerProgression>();
            _learned.OnChange += (_, _, _, _, _) => ProgressChanged?.Invoke();
        }

        public override void OnStartClient()
        {
            base.OnStartClient();
            if (IsOwner)
                Local = this;
        }

        public override void OnStopClient()
        {
            base.OnStopClient();
            if (Local == this)
                Local = null;
        }

        public void RequestCraft(RecipeDefinition recipe, int count) => ServerStart(recipe.id, (byte)Mathf.Clamp(count, 1, CraftingLogic.MaxBatch));
        public void RequestCancel() => ServerCancel();

        [ServerRpc]
        private void ServerStart(string recipeId, byte count)
        {
            if (_serverRecipe != null)
                return; // um por vez

            RecipeDefinition recipe = book != null ? book.Get(recipeId) : null;
            CraftResult check = _vitals != null && _vitals.IsDead
                ? CraftResult.Morto
                : CraftingLogic.Check(_inventory.ServerModel, recipe, _inventory.Database, Context);
            if (check != CraftResult.Ok)
            {
                TargetFailed(Owner, check);
                return;
            }
            _serverRecipe = recipe;
            _serverRemaining = Mathf.Clamp(count, 1, CraftingLogic.MaxBatch);
            StartNext();
        }

        [ServerRpc]
        private void ServerCancel() => Stop();

        private void Update()
        {
            if (!IsServerInitialized || _serverRecipe == null)
                return;

            if (_vitals != null && _vitals.IsDead)
            {
                Stop();
                return;
            }
            if (Time.time < _serverEndsAt)
                return;

            // O inventário pode ter mudado enquanto fabricava: confere tudo de novo.
            CraftResult result = _inventory.ServerCraft(_serverRecipe, Context, out bool dropped);
            if (result != CraftResult.Ok)
            {
                TargetFailed(Owner, result);
                Stop();
                return;
            }

            TargetCrafted(Owner, _serverRecipe.id, dropped);
            if (_progression != null && _progression.Settings != null)
                _progression.ServerReward(_progression.Settings.xpPerCraft);
            _serverRemaining--;
            if (_serverRemaining > 0)
                StartNext();
            else
                Stop();
        }

        // ------------------------------------------------------------------ Bancadas e plantas (Sistema 18)

        [Server]
        public void ServerOpenBench(BenchKind kind) => TargetOpenBench(Owner, kind);

        /// <summary>Aprende uma receita. false = já sabia.</summary>
        [Server]
        public bool ServerLearn(RecipeDefinition recipe)
        {
            if (recipe == null || _learned.Contains(recipe.id))
                return false;
            _learned.Add(recipe.id);
            TargetLearned(Owner, recipe.id);
            return true;
        }

        /// <summary>(Servidor) receitas aprendidas, para o save. Não se perdem ao morrer.</summary>
        public List<string> ServerLearned => _learned.ToList();

        [Server]
        public void ServerLoadLearned(IEnumerable<string> ids)
        {
            _learned.Clear();
            foreach (string id in ids ?? Enumerable.Empty<string>())
            {
                if (book.Get(id) != null && !_learned.Contains(id))
                    _learned.Add(id);
            }
        }

        [TargetRpc]
        private void TargetOpenBench(NetworkConnection conn, BenchKind kind) => BenchOpened?.Invoke(kind);

        [TargetRpc]
        private void TargetLearned(NetworkConnection conn, string recipeId) => Learned?.Invoke(book.Get(recipeId));

        private void StartNext()
        {
            _serverEndsAt = Time.time + SecondsFor(_serverRecipe);
            TargetProgress(Owner, _serverRecipe.id, (byte)_serverRemaining);
        }

        private void Stop()
        {
            if (_serverRecipe == null)
                return;
            _serverRecipe = null;
            _serverRemaining = 0;
            TargetProgress(Owner, string.Empty, 0);
        }

        [TargetRpc]
        private void TargetProgress(NetworkConnection conn, string recipeId, byte remaining)
        {
            Current = book.Get(recipeId);
            Remaining = remaining;
            _clientStart = Time.time;
            ProgressChanged?.Invoke();
        }

        [TargetRpc]
        private void TargetCrafted(NetworkConnection conn, string recipeId, bool dropped) => Crafted?.Invoke(book.Get(recipeId), dropped);

        [TargetRpc]
        private void TargetFailed(NetworkConnection conn, CraftResult result) => Failed?.Invoke(result);
    }
}
