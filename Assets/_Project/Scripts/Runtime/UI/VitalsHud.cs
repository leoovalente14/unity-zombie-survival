using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// Raiz da HUD (apresentação pura). Cria os ícones, os avisos, o item na mão, a hotbar e a tela de morte, então vale em todas as cenas,
    /// e controla os textos de teste (H mostra e esconde a lista de atalhos).
    /// Não muda nada do jogo. Fica num Canvas da cena (uma por máquina).
    /// </summary>
    public sealed class VitalsHud : MonoBehaviour
    {
        [Tooltip("Mostra o multiplicador do tempo quando os testes aceleram fome/sede.")]
        [SerializeField] private Text timeScaleLabel;
        [Tooltip("Lista de atalhos de teste (some quando os atalhos estão desligados).")]
        [SerializeField] private GameObject debugHelp;

        /// <summary>A lista de atalhos de teste está aberta (tecla H)?</summary>
        public static bool HelpVisible { get; private set; }

        private void Awake()
        {
            HelpVisible = false;
            // No começo do Canvas: atrás do inventário.
            StatusHud.Create(transform, 0);
            NoticeHud.Create(transform, 1);
            HeldItemHud.Create(transform, 2);
            HotbarHud.Create(transform, 3);
            DeathScreen.Create(transform);
        }

        private void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.hKey.wasPressedThisFrame)
                HelpVisible = !HelpVisible;

            PlayerVitals vitals = PlayerVitals.Local;
            bool hasPlayer = vitals != null && vitals.Settings != null;

            if (timeScaleLabel != null)
            {
                bool fast = hasPlayer && vitals.TimeScale > 1f;
                timeScaleLabel.gameObject.SetActive(fast);
                if (fast)
                    timeScaleLabel.text = $"Tempo de fome/sede acelerado x{vitals.TimeScale:0}";
            }

            if (debugHelp != null)
                debugHelp.SetActive(HelpVisible && hasPlayer && vitals.Settings.allowDebugCommands);
        }
    }
}
