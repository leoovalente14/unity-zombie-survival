using System;
using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Building
{
    /// <summary>Números, materiais e modelos da construção (Data/BuildingSettings.asset).</summary>
    [CreateAssetMenu(fileName = "BuildingSettings", menuName = "Zombie Survival/Building Settings")]
    public sealed class BuildingSettings : ScriptableObject
    {
        [Serializable]
        public struct PieceCost
        {
            [Tooltip("Tábuas para construir.")]
            [Min(1)] public int wood;
            [Tooltip("Pedras para melhorar.")]
            [Min(1)] public int stone;
            [Tooltip("Sucatas para melhorar de pedra para metal.")]
            [Min(1)] public int metal;
        }

        [Tooltip("Custo de cada peça, na ordem de PieceKind.")]
        public List<PieceCost> costs = new List<PieceCost>();
        [Tooltip("Parte do material que volta ao demolir (da etapa atual).")]
        [Range(0f, 1f)] public float refund = 0.5f;
        [Tooltip("Alcance para construir, a partir dos olhos.")]
        [Min(2f)] public float reach = 7f;
        [Tooltip("Raio protegido pelo armário da base: outros jogadores não constroem e zumbis não nascem.")]
        [Min(1f)] public float territoryRadius = 20f;
        [Tooltip("XP por peça construída.")]
        [Min(0f)] public float xpPerPiece = 1f;

        [Header("Materiais")]
        public ItemDefinition wood;
        public ItemDefinition stone;
        public ItemDefinition metal;

        [Header("Modelos (gerados pelo menu)")]
        [Tooltip("Um por peça e nível: PieceKind x 3 + PieceTier.")]
        public List<GameObject> models = new List<GameObject>();
        public Material material;
        public NetworkObject buildingPrefab;

        public ItemDefinition MaterialOf(PieceTier tier) => tier == PieceTier.Madeira ? wood : tier == PieceTier.Pedra ? stone : metal;

        public int CostOf(PieceKind kind, PieceTier tier)
        {
            PieceCost c = costs[(int)kind];
            return tier == PieceTier.Madeira ? c.wood : tier == PieceTier.Pedra ? c.stone : c.metal;
        }

        public int RefundOf(Piece piece) => Mathf.FloorToInt(CostOf(piece.Kind, piece.Tier) * refund);

        public GameObject ModelOf(PieceKind kind, PieceTier tier) => models[(int)kind * 3 + (int)tier];
    }
}
