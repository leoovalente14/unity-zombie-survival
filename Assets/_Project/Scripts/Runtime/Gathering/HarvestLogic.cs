using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Gathering
{
    public enum ResourceKind : byte
    {
        Madeira,
        Pedra,
        Metal,
    }

    /// <summary>Algo do cenário que dá material quando se bate com a ferramenta certa. Só no servidor.</summary>
    public interface IHarvestable
    {
        /// <returns>true se o golpe tirou material (gasta a ferramenta).</returns>
        bool ServerHarvest(PlayerInventory inventory, Vector3 point, Vector3 normal);
    }

    /// <summary>Regras da coleta em C# puro (Sistema 17).</summary>
    public static class HarvestLogic
    {
        /// <summary>Unidades por golpe com o que está na mão (0 = não serve ou está quebrada).</summary>
        public static int Power(ItemInstance held, ResourceKind kind) =>
            held == null || DurabilityLogic.IsBroken(held) ? 0 : held.Definition.HarvestPower(kind);

        /// <summary>Quanto sai neste golpe, sem passar do que resta.</summary>
        public static int Yield(int power, int remaining) => Mathf.Clamp(power, 0, Mathf.Max(0, remaining));

        public static string MissingTool(ResourceKind kind) => kind == ResourceKind.Madeira ? "Precisa de um machado" : "Precisa de uma picareta";
    }
}
