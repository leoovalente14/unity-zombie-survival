namespace ZombieSurvival.Items
{
    /// <summary>Textos em português para mostrar ao jogador.</summary>
    public static class InventoryText
    {
        public static string Describe(InventoryResult result)
        {
            switch (result)
            {
                case InventoryResult.Ok: return "Ok";
                case InventoryResult.ItemNaoEncontrado: return "Item não encontrado";
                case InventoryResult.SemEspaco: return "Não cabe";
                case InventoryResult.PesadoDemais: return "Peso máximo atingido";
                case InventoryResult.MochilaNaoVazia: return "Esvazie a mochila antes";
                case InventoryResult.NaoEMochila: return "Isso não é uma mochila";
                case InventoryResult.SemMochila: return "Você não está de mochila";
                case InventoryResult.DestinoInvalido: return "Não dá para colocar aí";
                case InventoryResult.NaoConsumivel: return "Esse item ainda não tem uso";
                case InventoryResult.NaoEmpilha: return "Esses itens não empilham";
                case InventoryResult.NaoEArma: return "Isso não é uma arma";
                case InventoryResult.Morto: return "Você está morto";
                case InventoryResult.NaoIdentificado: return "Ainda procurando esse item...";
                case InventoryResult.LongeDemais: return "Longe demais";
                case InventoryResult.LootNaoAceita: return "Não dá para fazer isso aqui";
                case InventoryResult.NaoERoupa: return "Isso não se veste aí";
                case InventoryResult.SemFerimento: return "Você não está sangrando";
                case InventoryResult.SemLimpeza: return "Precisa de álcool ou produto de limpeza";
                case InventoryResult.SemEspacoParaArma: return "Sem espaço para guardar a arma da mão";
                case InventoryResult.NaoVaiNaHotbar: return "Só armas, comida, bebida e remédios vão na hotbar";
                case InventoryResult.NadaParaLimpar: return "Nada sujo para limpar";
                case InventoryResult.NadaParaConsertar: return "Nenhuma arma precisa de conserto";
                case InventoryResult.JaAprendida: return "Você já sabe fazer isso";
                default: return result.ToString();
            }
        }

        public static string SlotName(ClothingSlot slot)
        {
            switch (slot)
            {
                case ClothingSlot.Cabeca: return "Cabeça";
                case ClothingSlot.Tronco: return "Tronco";
                case ClothingSlot.Pernas: return "Pernas";
                case ClothingSlot.Cintura: return "Cintura";
                case ClothingSlot.Maos: return "Mãos";
                case ClothingSlot.Pes: return "Pés";
                default: return "-";
            }
        }

        public static string Describe(LoadLevel level)
        {
            switch (level)
            {
                case LoadLevel.Pesado: return "PESADO (mais lento, cansa mais)";
                case LoadLevel.Sobrecarregado: return "SOBRECARREGADO (não corre nem pula)";
                default: return "leve";
            }
        }
    }
}
