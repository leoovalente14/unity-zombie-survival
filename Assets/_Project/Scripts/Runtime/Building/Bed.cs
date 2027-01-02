using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;
using ZombieSurvival.Interaction;

namespace ZombieSurvival.Building
{
    /// <summary>Cama: E marca como o lugar onde o jogador renasce.</summary>
    public sealed class Bed : NetworkBehaviour, IInteractable
    {
        private static readonly List<Bed> All = new List<Bed>();

        private readonly SyncVar<string> _sleeper = new SyncVar<string>();

        /// <summary>(Servidor) quem renasce aqui (vazio = ninguém).</summary>
        public string ServerSleeper
        {
            get => _sleeper.Value;
            set => _sleeper.Value = value;
        }

        public string Prompt => string.IsNullOrEmpty(_sleeper.Value) ? "Renascer nesta cama" : "Cama marcada para renascer";

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void ServerInteract(GameObject player)
        {
            if (!player.TryGetComponent(out PlayerBuilding building))
                return;
            string key = building.ServerKey;
            if (!string.IsNullOrEmpty(_sleeper.Value) && _sleeper.Value != key)
            {
                building.ServerNotify("Esta cama já é de outro jogador", false);
                return;
            }
            Bed old = Of(key);
            if (old != null)
                old.ServerSleeper = string.Empty;
            ServerSleeper = key;
            building.ServerNotify("Você vai renascer nesta cama", true);
        }

        /// <summary>(Servidor) a cama deste jogador (null = não tem).</summary>
        public static Bed Of(string key) => All.Find(b => b.IsSpawned && b._sleeper.Value == key);
    }
}
