using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Interaction;

namespace ZombieSurvival.Crafting
{
    /// <summary>Tipos de bancada. A ordem vai para os arquivos das receitas: bancada nova entra no fim.</summary>
    public enum BenchKind : byte
    {
        Nenhuma,
        Carpintaria,
        Metalurgia,
        Armas,
        Cozinha,
    }

    /// <summary>
    /// Bancada (Sistema 18). Basta estar perto para as receitas dela funcionarem; E abre o Fabricar já nas receitas dela.
    /// </summary>
    public sealed class Workbench : NetworkBehaviour, IInteractable
    {
        /// <summary>Até que distância (metros) a bancada conta como "perto".</summary>
        public const float Radius = 3.5f;

        private static readonly List<Workbench> All = new List<Workbench>();

        [SerializeField] private BenchKind kind = BenchKind.Carpintaria;

        public BenchKind Kind => kind;
        public string Prompt => "Usar " + NameOf(kind).ToLowerInvariant();

        private void OnEnable() => All.Add(this);
        private void OnDisable() => All.Remove(this);

        public void ServerInteract(GameObject player)
        {
            if (player.TryGetComponent(out PlayerCrafting crafting))
                crafting.ServerOpenBench(kind);
        }

        /// <summary>Quais bancadas estão perto deste ponto.</summary>
        public static BenchSet Near(Vector3 position)
        {
            BenchSet set = default;
            foreach (Workbench bench in All)
            {
                if (bench.IsSpawned && (bench.transform.position - position).sqrMagnitude <= Radius * Radius)
                    set.Add(bench.kind);
            }
            return set;
        }

        public static string NameOf(BenchKind kind)
        {
            switch (kind)
            {
                case BenchKind.Carpintaria: return "Bancada de carpintaria";
                case BenchKind.Metalurgia: return "Bancada de metal";
                case BenchKind.Armas: return "Bancada de armas";
                case BenchKind.Cozinha: return "Fogueira";
                default: return "-";
            }
        }
    }

    /// <summary>Conjunto de bancadas por perto (um bit por tipo).</summary>
    public struct BenchSet
    {
        public int Bits;
        public void Add(BenchKind kind) => Bits |= 1 << (int)kind;
        public bool Has(BenchKind kind) => kind == BenchKind.Nenhuma || (Bits & (1 << (int)kind)) != 0;
    }

    /// <summary>O que não está no inventário mas muda o que dá para fabricar: bancadas por perto e plantas aprendidas.</summary>
    public struct CraftContext
    {
        public BenchSet Benches;
        /// <summary>Ids das receitas aprendidas (null = nenhuma).</summary>
        public ICollection<string> Learned;

        public bool Knows(RecipeDefinition recipe) => !recipe.needsBlueprint || (Learned != null && Learned.Contains(recipe.id));
    }
}
