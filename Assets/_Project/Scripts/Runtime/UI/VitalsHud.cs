using UnityEngine;
using UnityEngine.UI;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.UI
{
    /// <summary>
    /// HUD de necessidades (apresentação pura): lê os valores do jogador local e atualiza as barras.
    /// Não muda nada do jogo. Fica num Canvas da cena (uma por máquina).
    /// </summary>
    public sealed class VitalsHud : MonoBehaviour
    {
        [SerializeField] private HudBar health;
        [SerializeField] private HudBar hunger;
        [SerializeField] private HudBar thirst;
        [SerializeField] private HudBar stamina;
        [Tooltip("Aviso no centro da tela quando o jogador morre.")]
        [SerializeField] private GameObject deathPanel;
        [Tooltip("Mostra o multiplicador do tempo quando os testes aceleram fome/sede.")]
        [SerializeField] private Text timeScaleLabel;
        [Tooltip("Lista de atalhos de teste (some quando os atalhos estão desligados).")]
        [SerializeField] private GameObject debugHelp;

        private PlayerVitals _vitals;
        private PlayerMotor _motor;

        private void Awake()
        {
            // Os ícones de status ficam logo depois das barras no Canvas, atrás do aviso de morte e do inventário.
            int index = health != null ? health.transform.GetSiblingIndex() + 1 : transform.childCount;
            StatusHud.Create(transform, index);
        }

        private void Update()
        {
            if (_vitals != PlayerVitals.Local)
            {
                _vitals = PlayerVitals.Local;
                _motor = _vitals != null ? _vitals.GetComponent<PlayerMotor>() : null;
            }

            bool hasPlayer = _vitals != null && _vitals.Settings != null;
            SetVisible(health, hasPlayer);
            SetVisible(hunger, hasPlayer);
            SetVisible(thirst, hasPlayer);
            SetVisible(stamina, hasPlayer && _motor != null && _motor.StaminaSettings != null);

            if (!hasPlayer)
            {
                if (deathPanel != null) deathPanel.SetActive(false);
                return;
            }

            VitalsSettings s = _vitals.Settings;
            if (health != null) health.SetValue(_vitals.Health, s.maxHealth);
            if (hunger != null) hunger.SetValue(_vitals.Hunger, s.maxHunger, _vitals.Hunger <= 0f ? "FAMINTO" : null);
            if (thirst != null) thirst.SetValue(_vitals.Thirst, s.maxThirst, _vitals.Thirst <= 0f ? "DESIDRATADO" : null);

            if (stamina != null && _motor != null && _motor.StaminaSettings != null)
            {
                StaminaState st = _motor.State.Stamina;
                stamina.SetValue(st.Current, _motor.StaminaSettings.maxStamina, st.Exhausted ? "EXAUSTO" : null);
            }

            if (deathPanel != null)
                deathPanel.SetActive(_vitals.IsDead);

            if (timeScaleLabel != null)
            {
                bool fast = _vitals.TimeScale > 1f;
                timeScaleLabel.gameObject.SetActive(fast);
                if (fast)
                    timeScaleLabel.text = $"Tempo de fome/sede acelerado x{_vitals.TimeScale:0}";
            }

            if (debugHelp != null)
                debugHelp.SetActive(s.allowDebugCommands);
        }

        private static void SetVisible(HudBar bar, bool visible)
        {
            if (bar != null && bar.gameObject.activeSelf != visible)
                bar.gameObject.SetActive(visible);
        }
    }
}
