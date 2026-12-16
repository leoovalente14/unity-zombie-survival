using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ZombieSurvival.Vitals
{
    /// <summary>
    /// Atalhos de teste (só no jogador local). Mesmo sendo teste, segue a regra
    /// "jogador pede, servidor decide": a tecla só envia um pedido ao servidor (ServerRpc),
    /// e é o servidor que aplica, se VitalsSettings.allowDebugCommands estiver ligado.
    ///
    /// F1 = levar 10 de dano | F2 = comer | F3 = beber | F4 = tempo x20 liga/desliga | F5 = encher tudo / reviver
    /// </summary>
    public sealed class VitalsDebugCommands : NetworkBehaviour
    {
        public enum Command : byte
        {
            Damage,
            Eat,
            Drink,
            ToggleFastTime,
            RestoreAll,
        }

        [SerializeField] private float damageAmount = 10f;
        [SerializeField] private float foodAmount = 25f;
        [SerializeField] private float waterAmount = 25f;
        [SerializeField] private float fastTimeScale = 20f;

        private PlayerVitals _vitals;

        private void Awake()
        {
            _vitals = GetComponent<PlayerVitals>();
        }

        private void Update()
        {
            if (!IsOwner)
                return;

            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.f1Key.wasPressedThisFrame) RequestCommand(Command.Damage);
            if (kb.f2Key.wasPressedThisFrame) RequestCommand(Command.Eat);
            if (kb.f3Key.wasPressedThisFrame) RequestCommand(Command.Drink);
            if (kb.f4Key.wasPressedThisFrame) RequestCommand(Command.ToggleFastTime);
            if (kb.f5Key.wasPressedThisFrame) RequestCommand(Command.RestoreAll);
        }

        [ServerRpc]
        private void RequestCommand(Command command)
        {
            if (_vitals == null || _vitals.Settings == null || !_vitals.Settings.allowDebugCommands)
                return;

            switch (command)
            {
                case Command.Damage: _vitals.ApplyDamage(damageAmount); break;
                case Command.Eat: _vitals.Eat(foodAmount); break;
                case Command.Drink: _vitals.Drink(waterAmount); break;
                case Command.ToggleFastTime: _vitals.SetTimeScale(_vitals.TimeScale > 1f ? 1f : fastTimeScale); break;
                case Command.RestoreAll: _vitals.RestoreAll(); break;
            }
        }
    }
}
