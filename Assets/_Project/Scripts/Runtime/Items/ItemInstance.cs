namespace ZombieSurvival.Items
{
    /// <summary>
    /// Um item que existe no jogo (ex.: "esta lata de feijão nos meus bolsos").
    /// Aponta para a ficha (ItemDefinition) e guarda o que muda: quantidade e, se for mochila, o que tem dentro.
    /// Nas armas, também o desgaste. No futuro: acessórios...
    /// </summary>
    public sealed class ItemInstance
    {
        /// <summary>Número único dentro do inventário. É como o cliente diz ao servidor "este item aqui".</summary>
        public int Uid { get; }
        public ItemDefinition Definition { get; }
        public int Count { get; set; }
        /// <summary>Balas no pente (só armas de fogo).</summary>
        public int Loaded { get; set; }
        /// <summary>Desgaste da arma: 0 = nova, 1 = quebrada (DurabilityLogic).</summary>
        public float Wear { get; set; }
        /// <summary>Arma de fogo travada: não atira até destravar (R). Guardar num armário ou largar destrava.</summary>
        public bool Jammed { get; set; }
        /// <summary>Grade interna (só mochilas; null nos outros itens).</summary>
        public InventoryGrid Contents { get; }

        public ItemInstance(int uid, ItemDefinition definition, int count)
        {
            Uid = uid;
            Definition = definition;
            Count = count;
            if (definition != null && definition.IsBackpack)
                Contents = new InventoryGrid(definition.backpackWidth, definition.backpackHeight);
        }

        /// <summary>Peso desta pilha + o que tiver dentro (mochila ou pente).</summary>
        public float TotalWeight => (Definition != null ? Definition.weight * Count : 0f) + (Contents?.TotalWeight ?? 0f)
            + (Loaded > 0 && Definition != null && Definition.ammo != null ? Definition.ammo.weight * Loaded : 0f);

        public bool HasContents => Contents != null && !Contents.IsEmpty;

        public override string ToString() => $"{(Definition != null ? Definition.id : "?")} x{Count} (#{Uid})";
    }
}
