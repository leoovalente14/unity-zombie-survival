using FishNet.Managing;
using UnityEngine;

namespace ZombieSurvival.Networking
{
    /// <summary>
    /// Single player = "host": esta máquina é servidor e cliente ao mesmo tempo.
    /// Assim todo o código já nasce pronto para multiplayer: quando tivermos menu de
    /// "Hospedar / Entrar", basta trocar este script.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class AutoStartHost : MonoBehaviour
    {
        [Tooltip("Desligue para iniciar a rede manualmente (ex.: testes de multiplayer).")]
        [SerializeField] private bool startOnPlay = true;

        private void Start()
        {
            if (!startOnPlay)
                return;

            NetworkManager networkManager = GetComponent<NetworkManager>();
            networkManager.ServerManager.StartConnection();
            networkManager.ClientManager.StartConnection();
        }
    }
}
