using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Crafting;
using ZombieSurvival.Firearms;
using ZombieSurvival.Gathering;

namespace ZombieSurvival.Items
{
    /// <summary>Tipo geral do item (por enquanto só organiza; no futuro filtra loot e crafting).</summary>
    public enum ItemCategory : byte
    {
        Diversos,
        Comida,
        Bebida,
        Medico,
        Recurso,
        Ferramenta,
        Arma,
        Municao,
        Mochila,
        Roupa,
    }

    /// <summary>Onde uma roupa é vestida (cada parte do corpo tem 1 espaço).</summary>
    public enum ClothingSlot : byte
    {
        Nenhum,
        Cabeca,
        Tronco,
        Pernas,
        Cintura,
        Maos,
        Pes,
    }

    /// <summary>O item é uma bandagem? (Sangramento, Sistema 12.)</summary>
    public enum BandageKind : byte
    {
        Nenhuma,
        Limpa,
        Suja,
    }

    /// <summary>
    /// Ficha de um tipo de item (dados, não lógica). Cada item do jogo é um arquivo .asset
    /// em Data/Items, ajustável no Inspector: tamanho na grade, peso, pilha, efeitos ao usar.
    /// O item "de verdade" que o jogador carrega é um ItemInstance que aponta para esta ficha.
    /// </summary>
    [CreateAssetMenu(fileName = "Item", menuName = "Zombie Survival/Item")]
    public sealed class ItemDefinition : ScriptableObject
    {
        [Tooltip("Identificador único e fixo (ex.: 'lata_feijao'). É o que vai pela rede e no salvamento. Não troque depois de lançado.")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        public ItemCategory category;

        [Header("Grade (em células)")]
        [Min(1)] public int width = 1;
        [Min(1)] public int height = 1;

        [Header("Peso e pilha")]
        [Tooltip("Peso de UMA unidade, em kg.")]
        [Min(0f)] public float weight = 0.1f;
        [Tooltip("Quantas unidades cabem numa mesma célula (1 = não empilha).")]
        [Min(1)] public int maxStack = 1;

        [Header("Ícone")]
        [Tooltip("Desenho do item na grade, em pé (128 px por célula). Vazio = quadrado colorido com o nome.")]
        public Sprite icon;
        [Tooltip("Cor do quadrado na grade (fundo do ícone).")]
        public Color color = new Color(0.5f, 0.5f, 0.5f);
        [Tooltip("Texto curto mostrado no quadrado (ex.: 'FEIJÃO').")]
        public string shortName;

        [Header("Consumível (clique direito para usar)")]
        [Min(0f)] public float food;
        [Min(0f)] public float water;
        [Min(0f)] public float heal;

        [Tooltip("Minutos que esta refeição quente ajuda contra o frio (Sistema 20). 0 = não é refeição quente. O quanto esquenta fica em TemperatureSettings.")]
        [Min(0f)] public float warmMinutes;

        [Header("Doenças (Sistema 11)")]
        [Tooltip("Quanto de infecção (%) este remédio tira (antibiótico). Também segura a infecção por alguns minutos.")]
        [Min(0f)] public float cureInfection;
        [Tooltip("Quanto de intoxicação (%) este remédio tira (carvão ativado).")]
        [Min(0f)] public float curePoison;
        [Tooltip("Chance (0 a 1) de intoxicar ao consumir (comida estragada, água suja).")]
        [Range(0f, 1f)] public float poisonChance;
        [Tooltip("Quanto de intoxicação (%) dá, se o sorteio acontecer.")]
        [Min(0f)] public float poison;

        [Header("Sangramento (Sistema 12)")]
        [Tooltip("Limpa = estanca. Suja = estanca, mas pode infeccionar.")]
        public BandageKind bandage;
        [Tooltip("Estanca o sangramento sem risco (kit médico).")]
        public bool closesWound;
        [Tooltip("O que este item vira depois de limpo (bandagem suja -> bandagem). Vazio = não se limpa.")]
        public ItemDefinition washedItem;
        [Tooltip("Serve para limpar (álcool, produto de limpeza). É gasto: 1 unidade limpa uma pilha inteira.")]
        public bool washesItems;

        [Header("Arma corpo a corpo (dano 0 = não é arma)")]
        [Min(0f)] public float meleeDamage;
        [Tooltip("Alcance do golpe, em metros.")]
        [Min(0.5f)] public float meleeRange = 2f;
        [Tooltip("Segundos entre golpes.")]
        [Min(0.1f)] public float meleeCooldown = 0.7f;

        [Header("Arma de fogo (Sistema 13)")]
        [Tooltip("Munição que a arma usa. Vazio = não é arma de fogo.")]
        public ItemDefinition ammo;
        public FirearmStats firearm = new FirearmStats();

        [Header("Durabilidade (Sistema 16)")]
        [Tooltip("Golpes que acertam (ou tiros) até quebrar. 0 = não gasta.")]
        [Min(0)] public int durability;
        [Tooltip("Quanto do estado de uma arma este kit devolve (0,5 = metade). É gasto no uso. 0 = não conserta.")]
        [Range(0f, 1f)] public float repairsWeapon;

        [Header("Coleta (Sistema 17): unidades por golpe, 0 = não serve")]
        [Min(0)] public int harvestWood;
        [Min(0)] public int harvestStone;
        [Min(0)] public int harvestMetal;

        [Header("Planta (Sistema 18)")]
        [Tooltip("Receita que este item ensina ao ser usado. É gasto. Vazio = não é planta.")]
        public RecipeDefinition teaches;

        [Header("Base (Sistema 19)")]
        [Tooltip("Objeto que este item vira ao ser colocado no chão (baú, bancada...). Vazio = não se coloca.")]
        public NetworkObject places;
        [Tooltip("Martelo: na mão, liga o modo de construir.")]
        public bool buildsBase;

        [Header("Mochila (0 = não é mochila)")]
        [Min(0)] public int backpackWidth;
        [Min(0)] public int backpackHeight;

        [Header("Roupa (Nenhum = não é roupa)")]
        [Tooltip("Parte do corpo onde a roupa é vestida.")]
        public ClothingSlot clothingSlot;
        [Tooltip("Quanto a roupa esquenta, em °C de sensação térmica no frio (Sistema 10).")]
        [Min(0f)] public float warmth;

        [Tooltip("Multiplica o gasto de arma corpo a corpo e ferramenta enquanto vestida (luva de trabalho). 1 = normal.")]
        [Range(0.1f, 1f)] public float toolWear = 1f;
        [Tooltip("Multiplica o alcance do barulho dos passos enquanto vestida (tênis). 1 = normal.")]
        [Range(0.1f, 1f)] public float stepNoise = 1f;

        [Header("Hotbar")]
        [Tooltip("Espaços a mais na hotbar enquanto a roupa ou a mochila está vestida (cinto, colete...).")]
        [Min(0)] public int extraHotbarSlots;

        public bool IsClothing => clothingSlot != ClothingSlot.Nenhum;
        public bool IsConsumable => food > 0f || water > 0f || heal > 0f || cureInfection > 0f || curePoison > 0f || IsBandage || closesWound;
        public bool IsBandage => bandage != BandageKind.Nenhuma;
        public bool IsBackpack => backpackWidth > 0 && backpackHeight > 0;
        public bool IsMeleeWeapon => meleeDamage > 0f;
        public bool IsFirearm => ammo != null && firearm != null && firearm.magazineSize > 0;
        public int HarvestPower(ResourceKind kind) =>
            kind == ResourceKind.Madeira ? harvestWood : kind == ResourceKind.Pedra ? harvestStone : harvestMetal;
        public bool HasDurability => durability > 0;
        public bool IsRepairKit => repairsWeapon > 0f;
        /// <summary>Pode ir para a mão: armas brancas e de fogo.</summary>
        public bool IsWeapon => IsMeleeWeapon || category == ItemCategory.Arma;
        /// <summary>Pode ir na hotbar: tudo que se usa ou se segura.</summary>
        public bool FitsHotbar => IsWeapon || IsConsumable || places != null;
        public bool IsStackable => maxStack > 1;
        public string Label => string.IsNullOrEmpty(shortName) ? displayName : shortName;
    }
}
