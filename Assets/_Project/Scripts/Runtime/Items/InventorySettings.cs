using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>
    /// Números do inventário e do peso (dados, não lógica). Ajuste no Inspector: Data/InventorySettings.asset.
    /// </summary>
    [CreateAssetMenu(fileName = "InventorySettings", menuName = "Zombie Survival/Inventory Settings")]
    public sealed class InventorySettings : ScriptableObject
    {
        [Header("Bolsos (sempre disponíveis)")]
        [Min(1)] public int pocketsWidth = 6;
        [Min(1)] public int pocketsHeight = 2;

        [Header("Peso (kg)")]
        [Tooltip("Até este peso o jogador se move normalmente.")]
        [Min(0f)] public float carryCapacity = 25f;
        [Tooltip("Acima de carryCapacity e até este peso: PESADO. Acima: SOBRECARREGADO.")]
        [Min(0f)] public float overloadedAt = 40f;
        [Tooltip("Limite absoluto: não dá para pegar nada que passe deste peso.")]
        [Min(0f)] public float maxWeight = 50f;

        [Header("Pesado")]
        [Range(0.1f, 1f)] public float heavySpeedMultiplier = 0.85f;
        [Tooltip("Correr e pular gastam esta quantidade de vezes mais stamina.")]
        [Min(1f)] public float heavyStaminaCostMultiplier = 1.5f;

        [Header("Sobrecarregado")]
        [Range(0.1f, 1f)] public float overloadedSpeedMultiplier = 0.6f;
        [Min(1f)] public float overloadedStaminaCostMultiplier = 2f;
        [Tooltip("Sobrecarregado não corre nem pula.")]
        public bool overloadedBlocksRunAndJump = true;

        [Header("Testes")]
        [Tooltip("Liga os atalhos de teste (F6-F9). Desligue numa versão final.")]
        public bool allowDebugCommands = true;
        [Tooltip("Itens que F6 dá ao jogador.")]
        public List<DebugKitEntry> debugKit = new List<DebugKitEntry>();
        [Tooltip("Mochilas que F7 dá, uma de cada vez, em ordem.")]
        public List<ItemDefinition> debugBackpacks = new List<ItemDefinition>();
        [Tooltip("Item pesado que F8 dá (para testar o peso).")]
        public ItemDefinition debugHeavyItem;
        [Tooltip("Roupas que K dá (Sistema 10).")]
        public List<ItemDefinition> debugClothes = new List<ItemDefinition>();
        [Tooltip("Itens que J dá (Sistema 11): comida estragada, água suja e remédios.")]
        public List<ItemDefinition> debugDiseaseKit = new List<ItemDefinition>();

        [Tooltip("Itens que U dá (Sistema 12): bandagens limpas e sujas e kit médico.")]
        public List<DebugKitEntry> debugBleedingKit = new List<DebugKitEntry>();

        [Tooltip("Itens que G dá (Sistema 13): rifle e munição.")]
        public List<DebugKitEntry> debugGunKit = new List<DebugKitEntry>();

        [Tooltip("Itens que P dá (Sistema 14): mochila e materiais de fabricação.")]
        public List<DebugKitEntry> debugCraftingKit = new List<DebugKitEntry>();

        [Tooltip("Itens que 8 dá (Sistema 17): ferramentas de coleta.")]
        public List<DebugKitEntry> debugGatherKit = new List<DebugKitEntry>();

        [Tooltip("Itens que 9 dá (Sistema 18): plantas e materiais para as bancadas.")]
        public List<DebugKitEntry> debugBenchKit = new List<DebugKitEntry>();

        [Tooltip("Itens que 0 dá (Sistema 19): martelo, materiais e objetos da base.")]
        public List<DebugKitEntry> debugBuildKit = new List<DebugKitEntry>();

        [Tooltip("Itens que Q dá (Sistema 20): fogueira, panela, comida crua, luvas e calçados.")]
        public List<DebugKitEntry> debugCookKit = new List<DebugKitEntry>();

        [System.Serializable]
        public struct DebugKitEntry
        {
            public ItemDefinition item;
            [Min(1)] public int count;
        }
    }
}
