namespace ZombieSurvival.Building
{
    /// <summary>Textos em português da construção.</summary>
    public static class BuildingText
    {
        public static string NameOf(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Fundacao: return "Fundação";
                case PieceKind.Parede: return "Parede";
                case PieceKind.ParedePorta: return "Parede com vão de porta";
                case PieceKind.ParedeJanela: return "Parede com janela";
                case PieceKind.Piso: return "Piso / teto";
                case PieceKind.Escada: return "Escada";
                default: return "Porta";
            }
        }

        public static string NameOf(PieceTier tier) => tier == PieceTier.Madeira ? "madeira" : tier == PieceTier.Pedra ? "pedra" : "metal";

        public static string Describe(BuildResult result)
        {
            switch (result)
            {
                case BuildResult.Ok: return string.Empty;
                case BuildResult.SemLugar: return "Não encaixa aqui";
                case BuildResult.SemApoio: return "Sem apoio embaixo";
                case BuildResult.Ocupado: return "Já tem uma peça aqui";
                case BuildResult.AltoDemais: return "Alto demais";
                case BuildResult.FaltaMaterial: return "Falta material";
                case BuildResult.LongeDemais: return "Longe demais";
                case BuildResult.AlgoNoCaminho: return "Tem algo no caminho";
                case BuildResult.TerrenoIrregular: return "O chão aqui não serve";
                case BuildResult.BaseDeOutro: return "Esta base é de outro jogador";
                case BuildResult.TemCoisaDentro: return "Esvazie antes de tirar";
                case BuildResult.NivelMaximo: return "Já está no nível máximo";
                default: return "Mire numa peça da sua base";
            }
        }
    }
}
