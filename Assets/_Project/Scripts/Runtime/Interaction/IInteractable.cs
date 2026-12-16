using UnityEngine;

namespace ZombieSurvival.Interaction
{
    /// <summary>
    /// Qualquer coisa do mundo que o jogador usa com a tecla E (item no chão, sacola, no futuro porta, bancada...).
    /// Fica num objeto com NetworkObject, para o cliente poder dizer ao servidor "quero usar ESTE".
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Texto mostrado na tela (ex.: "Pegar Lata de feijão").</summary>
        string Prompt { get; }

        /// <summary>Executado só no servidor, depois de ele conferir a distância.</summary>
        void ServerInteract(GameObject player);
    }
}
