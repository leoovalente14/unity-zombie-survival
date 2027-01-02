using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;
using ZombieSurvival.Bleeding;
using ZombieSurvival.Diseases;
using ZombieSurvival.Items;
using ZombieSurvival.Noise;
using ZombieSurvival.Persistence;
using ZombieSurvival.Progression;
using ZombieSurvival.World;
using ZombieSurvival.Zombies;

namespace ZombieSurvival.Debugging
{
    /// <summary>
    /// Atalhos de teste dos sistemas 3 a 8 (só o jogador local aperta; o servidor executa).
    /// F6 kit de itens | F7 próxima mochila | F8 item pesado | F9 esvaziar inventário
    /// F10 barulho alto | F11 salvar agora | F12 apagar save | Z zumbi comum na frente | X chefe na frente
    /// N pular para o próximo amanhecer/anoitecer | T tempo do dia acelerado | K kit de roupas (Sistema 10)
    /// J kit de doenças e remédios | Y mordida de teste, +25% de infecção (Sistema 11)
    /// U kit de bandagens | L ferimento de teste, +30% de sangramento (Sistema 12)
    /// G rifle e 90 balas (Sistema 13) | P materiais de fabricação (Sistema 14)
    /// M +100 de XP (Sistema 15) | 7 gasta 30% da arma na mão (Sistema 16) | 8 machado e picareta (Sistema 17)
    /// 9 plantas e materiais para as bancadas (Sistema 18) | 0 martelo e materiais para construir (Sistema 19)
    /// Desligue em InventorySettings.allowDebugCommands.
    /// </summary>
    public sealed class PrototypeDebugCommands : NetworkBehaviour
    {
        public enum Command : byte
        {
            GiveKit,
            GiveBackpack,
            GiveHeavy,
            ClearInventory,
            LoudNoise,
            SaveNow,
            DeleteSave,
            SpawnZombie,
            SpawnBoss,
            SkipDayPhase,
            ToggleFastDay,
            GiveClothes,
            GiveDiseaseKit,
            TestBite,
            GiveBleedingKit,
            TestWound,
            GiveGunKit,
            GiveCraftingKit,
            GiveXp,
            WearWeapon,
            GiveGatherKit,
            GiveBenchKit,
            GiveBuildKit,
            GiveCookKit,
        }

        [SerializeField] private float testBiteInfection = 25f;
        [SerializeField] private float testWoundBleeding = 30f;

        [SerializeField] private float testXp = 100f;
        [SerializeField] private float testWear = 0.3f;
        [SerializeField] private float loudNoiseRadius = 35f;

        /// <summary>(Dono) mensagem curta para a HUD ("Jogo salvo", "Save apagado"...).</summary>
        public static event System.Action<string> Feedback;

        private PlayerInventory _inventory;
        private int _nextBackpack;

        public bool Allowed => _inventory != null && _inventory.Settings != null && _inventory.Settings.allowDebugCommands;

        private void Awake() => _inventory = GetComponent<PlayerInventory>();

        private void Update()
        {
            if (!IsOwner || !Allowed)
                return;

            Keyboard kb = Keyboard.current;
            if (kb == null)
                return;

            if (kb.f6Key.wasPressedThisFrame) ServerCommand(Command.GiveKit);
            if (kb.f7Key.wasPressedThisFrame) ServerCommand(Command.GiveBackpack);
            if (kb.f8Key.wasPressedThisFrame) ServerCommand(Command.GiveHeavy);
            if (kb.f9Key.wasPressedThisFrame) ServerCommand(Command.ClearInventory);
            if (kb.f10Key.wasPressedThisFrame) ServerCommand(Command.LoudNoise);
            if (kb.f11Key.wasPressedThisFrame) ServerCommand(Command.SaveNow);
            if (kb.f12Key.wasPressedThisFrame) ServerCommand(Command.DeleteSave);

            // Z e X só com o mouse preso (para não disparar enquanto o inventário está aberto).
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                if (kb.zKey.wasPressedThisFrame) ServerCommand(Command.SpawnZombie);
                if (kb.xKey.wasPressedThisFrame) ServerCommand(Command.SpawnBoss);
                if (kb.nKey.wasPressedThisFrame) ServerCommand(Command.SkipDayPhase);
                if (kb.tKey.wasPressedThisFrame) ServerCommand(Command.ToggleFastDay);
                if (kb.kKey.wasPressedThisFrame) ServerCommand(Command.GiveClothes);
                if (kb.jKey.wasPressedThisFrame) ServerCommand(Command.GiveDiseaseKit);
                if (kb.yKey.wasPressedThisFrame) ServerCommand(Command.TestBite);
                if (kb.uKey.wasPressedThisFrame) ServerCommand(Command.GiveBleedingKit);
                if (kb.lKey.wasPressedThisFrame) ServerCommand(Command.TestWound);
                if (kb.gKey.wasPressedThisFrame) ServerCommand(Command.GiveGunKit);
                if (kb.pKey.wasPressedThisFrame) ServerCommand(Command.GiveCraftingKit);
                if (kb.mKey.wasPressedThisFrame) ServerCommand(Command.GiveXp);
                if (kb.digit7Key.wasPressedThisFrame) ServerCommand(Command.WearWeapon);
                if (kb.digit8Key.wasPressedThisFrame) ServerCommand(Command.GiveGatherKit);
                if (kb.digit9Key.wasPressedThisFrame) ServerCommand(Command.GiveBenchKit);
                if (kb.digit0Key.wasPressedThisFrame) ServerCommand(Command.GiveBuildKit);
                if (kb.qKey.wasPressedThisFrame) ServerCommand(Command.GiveCookKit);
            }
        }

        [ServerRpc]
        private void ServerCommand(Command command)
        {
            if (!Allowed)
                return;

            InventorySettings s = _inventory.Settings;
            switch (command)
            {
                case Command.GiveKit:
                    foreach (InventorySettings.DebugKitEntry e in s.debugKit)
                    {
                        if (e.item != null)
                            Give(e.item, e.count);
                    }
                    break;
                case Command.GiveBackpack:
                    if (s.debugBackpacks.Count > 0)
                    {
                        Give(s.debugBackpacks[_nextBackpack % s.debugBackpacks.Count], 1);
                        _nextBackpack++;
                    }
                    break;
                case Command.GiveHeavy:
                    if (s.debugHeavyItem != null)
                        Give(s.debugHeavyItem, 3);
                    break;
                case Command.GiveClothes:
                    foreach (ItemDefinition c in s.debugClothes)
                    {
                        if (c != null)
                            Give(c, 1);
                    }
                    break;
                case Command.GiveDiseaseKit:
                    foreach (ItemDefinition c in s.debugDiseaseKit)
                    {
                        if (c != null)
                            Give(c, 2);
                    }
                    break;
                case Command.TestBite:
                    PlayerDisease disease = GetComponent<PlayerDisease>();
                    if (disease == null || disease.Settings == null)
                        TargetFeedback(Owner, "Este jogador não tem doenças");
                    else
                        disease.ServerAddInfection(testBiteInfection);
                    break;
                case Command.GiveBleedingKit:
                    foreach (InventorySettings.DebugKitEntry e in s.debugBleedingKit)
                    {
                        if (e.item != null)
                            Give(e.item, e.count);
                    }
                    break;
                case Command.GiveGunKit:
                case Command.GiveCraftingKit:
                case Command.GiveGatherKit:
                case Command.GiveBenchKit:
                case Command.GiveBuildKit:
                case Command.GiveCookKit:
                    foreach (InventorySettings.DebugKitEntry e in command == Command.GiveGunKit ? s.debugGunKit
                        : command == Command.GiveCraftingKit ? s.debugCraftingKit
                        : command == Command.GiveGatherKit ? s.debugGatherKit
                        : command == Command.GiveBenchKit ? s.debugBenchKit
                        : command == Command.GiveBuildKit ? s.debugBuildKit : s.debugCookKit)
                    {
                        // A arma e a mochila só vêm uma vez; depois, só munição e materiais.
                        if (e.item != null && !((e.item.IsWeapon || e.item.IsBackpack) && _inventory.ServerModel.CountOf(e.item) > 0))
                            Give(e.item, e.count);
                    }
                    break;
                case Command.TestWound:
                    PlayerBleeding bleeding = GetComponent<PlayerBleeding>();
                    if (bleeding == null || bleeding.Settings == null)
                        TargetFeedback(Owner, "Este jogador não sangra");
                    else
                        bleeding.ServerHit(1f, testWoundBleeding);
                    break;
                case Command.GiveXp:
                    if (TryGetComponent(out PlayerProgression progression))
                        progression.ServerReward(testXp);
                    break;
                case Command.WearWeapon:
                    ItemInstance held = _inventory.ServerModel.HeldItem;
                    if (held == null || !held.Definition.HasDurability)
                        TargetFeedback(Owner, "Segure uma arma para gastar");
                    else
                        _inventory.ServerWearHeld(held.Definition.durability * testWear);
                    break;
                case Command.ClearInventory:
                    _inventory.ServerClear();
                    break;
                case Command.LoudNoise:
                    NoiseSystem.Emit(transform.position, loudNoiseRadius);
                    TargetFeedback(Owner, $"Barulho alto ({loudNoiseRadius:0} m)!");
                    break;
                case Command.SaveNow:
                    GetComponent<PlayerPersistence>()?.ServerSaveNow();
                    TargetFeedback(Owner, "Jogo salvo");
                    break;
                case Command.DeleteSave:
                    PlayerPersistence p = GetComponent<PlayerPersistence>();
                    if (p != null)
                        SaveSystem.Delete(p.Slot);
                    SaveSystem.Delete(DayNightCycle.WorldSlot);
                    SaveSystem.Delete(Building.BaseWorld.Slot);
                    TargetFeedback(Owner, "Save apagado (pare e aperte Play para começar do zero)");
                    break;
                case Command.SpawnZombie:
                case Command.SpawnBoss:
                    SpawnZombieInFront(command == Command.SpawnBoss);
                    break;
                case Command.SkipDayPhase:
                case Command.ToggleFastDay:
                    DayNightCycle cycle = DayNightCycle.Instance;
                    if (cycle == null || cycle.Settings == null)
                        TargetFeedback(Owner, "Esta cena não tem dia e noite");
                    else
                        TargetFeedback(Owner, command == Command.SkipDayPhase ? cycle.ServerSkipToNextTransition() : cycle.ServerToggleFastTime());
                    break;
            }
        }

        private void Give(ItemDefinition def, int count)
        {
            int added = _inventory.ServerAdd(def, count);
            if (added < count)
                _inventory.ServerReportFailure(_inventory.WouldExceedMaxWeight(def) ? InventoryResult.PesadoDemais : InventoryResult.SemEspaco);
        }

        private void SpawnZombieInFront(bool boss)
        {
            ZombieSpawner spawner = ZombieSpawner.Instance;
            if (spawner == null)
            {
                TargetFeedback(Owner, "Esta cena não tem zumbis");
                return;
            }

            int index = -1;
            for (int i = 0; i < spawner.Options.Count; i++)
            {
                ZombieController prefab = spawner.Options[i].prefab;
                if (prefab != null && prefab.Definition != null && prefab.Definition.isBoss == boss)
                {
                    index = i;
                    break;
                }
            }

            Vector3 pos = transform.position + transform.forward * 8f;
            spawner.Spawn(pos, index);
        }

        [TargetRpc]
        private void TargetFeedback(FishNet.Connection.NetworkConnection conn, string message) => Feedback?.Invoke(message);
    }
}
