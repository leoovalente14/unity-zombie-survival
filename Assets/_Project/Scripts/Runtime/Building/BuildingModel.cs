using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ZombieSurvival.Building
{
    /// <summary>Peças da construção. A ordem vai para o save: peça nova entra no fim.</summary>
    public enum PieceKind : byte
    {
        Fundacao,
        Parede,
        ParedePorta,
        ParedeJanela,
        Piso,
        Escada,
        Porta,
    }

    public enum PieceTier : byte
    {
        Madeira,
        Pedra,
        Metal,
    }

    /// <summary>Lugar dentro de uma célula da grade. LadoX e LadoZ são as paredes do lado de menor X e de menor Z.</summary>
    public enum PieceSlot : byte
    {
        Chao,
        LadoX,
        LadoZ,
        Interior,
        PortaX,
        PortaZ,
    }

    public enum BuildResult : byte
    {
        Ok,
        SemLugar,
        SemApoio,
        Ocupado,
        AltoDemais,
        FaltaMaterial,
        LongeDemais,
        AlgoNoCaminho,
        TerrenoIrregular,
        BaseDeOutro,
        TemCoisaDentro,
        NivelMaximo,
        NadaNaMira,
    }

    /// <summary>Endereço de uma peça na grade da construção.</summary>
    public readonly struct PieceKey : IEquatable<PieceKey>
    {
        public readonly int X, Y, Z;
        public readonly PieceSlot Slot;

        public PieceKey(int x, int y, int z, PieceSlot slot)
        {
            X = x;
            Y = y;
            Z = z;
            Slot = slot;
        }

        /// <summary>Num número só, para a rede e o save. X e Z de -128 a 127, andar de 0 a 15.</summary>
        public int Pack() => (X + 128) | ((Z + 128) << 8) | (Y << 16) | ((int)Slot << 20);
        public static PieceKey Unpack(int v) => new PieceKey((v & 255) - 128, (v >> 16) & 15, ((v >> 8) & 255) - 128, (PieceSlot)((v >> 20) & 7));

        public PieceKey At(int dx, int dy, int dz, PieceSlot slot) => new PieceKey(X + dx, Y + dy, Z + dz, slot);
        public bool Equals(PieceKey o) => X == o.X && Y == o.Y && Z == o.Z && Slot == o.Slot;
        public override bool Equals(object o) => o is PieceKey k && Equals(k);
        public override int GetHashCode() => Pack();
        public override string ToString() => $"{Slot}({X},{Y},{Z})";
    }

    public struct Piece
    {
        public PieceKind Kind;
        public PieceTier Tier;
        /// <summary>Escada: quartos de volta. Porta: 1 = abre para o outro lado.</summary>
        public int Turn;
        /// <summary>Porta aberta.</summary>
        public bool Open;

        public int Pack() => (int)Kind | ((int)Tier << 4) | ((Turn & 3) << 6) | (Open ? 256 : 0);
        public static Piece Unpack(int v) => new Piece { Kind = (PieceKind)(v & 15), Tier = (PieceTier)((v >> 4) & 3), Turn = (v >> 6) & 3, Open = (v & 256) != 0 };
    }

    /// <summary>
    /// Regras da construção em C# puro (Sistema 19): onde cada peça encaixa, o que a segura e o que cai quando outra sai.
    /// Fundação fica no chão; parede precisa de chão (ou parede) embaixo; piso precisa de parede embaixo ou de um piso vizinho
    /// até MaxOverhang casas; escada precisa de chão embaixo e de um buraco em cima; porta precisa do vão.
    /// </summary>
    public sealed class BuildingModel
    {
        public const float Cell = 3f;
        public const float Height = 2.6f;
        public const int MaxLevel = 6;
        /// <summary>Quantas casas um piso avança sem parede embaixo.</summary>
        public const int MaxOverhang = 2;
        private const int MaxCell = 60;

        private readonly Dictionary<PieceKey, Piece> _pieces = new Dictionary<PieceKey, Piece>();

        public IReadOnlyDictionary<PieceKey, Piece> Pieces => _pieces;

        /// <summary>Para que lado a porta abre (Piece.Turn) para se afastar deste ponto (no espaço da construção).</summary>
        public static int DoorTurnAwayFrom(PieceKey key, Vector3 localPoint)
        {
            LocalPose(key, 0, out Vector3 position, out Quaternion rotation);
            return (Quaternion.Inverse(rotation) * (localPoint - position)).z > 0f ? 1 : 0; // a porta se estende para -X: giro positivo leva a ponta para +Z
        }

        public bool IsEmpty => _pieces.Count == 0;
        public bool Has(PieceKey key) => _pieces.ContainsKey(key);
        public bool TryGet(PieceKey key, out Piece piece) => _pieces.TryGetValue(key, out piece);

        public void Set(PieceKey key, Piece piece) => _pieces[key] = piece;
        public bool Remove(PieceKey key) => _pieces.Remove(key);
        public void Clear() => _pieces.Clear();

        public static bool IsEdge(PieceSlot slot) => slot == PieceSlot.LadoX || slot == PieceSlot.LadoZ;
        private static bool IsDoor(PieceSlot slot) => slot == PieceSlot.PortaX || slot == PieceSlot.PortaZ;

        private static bool Fits(PieceKind kind, PieceKey key)
        {
            switch (kind)
            {
                case PieceKind.Fundacao: return key.Slot == PieceSlot.Chao && key.Y == 0;
                case PieceKind.Piso: return key.Slot == PieceSlot.Chao && key.Y > 0;
                case PieceKind.Escada: return key.Slot == PieceSlot.Interior;
                case PieceKind.Porta: return IsDoor(key.Slot);
                default: return IsEdge(key.Slot);
            }
        }

        /// <summary>A peça encaixa aqui? Só olha a estrutura (não olha terreno, material nem quem está no caminho).</summary>
        public BuildResult Check(PieceKind kind, PieceKey key)
        {
            if (!Fits(kind, key) || Mathf.Abs(key.X) > MaxCell || Mathf.Abs(key.Z) > MaxCell || key.Y < 0)
                return BuildResult.SemLugar;
            if (key.Y > MaxLevel || (key.Y == MaxLevel && key.Slot != PieceSlot.Chao))
                return BuildResult.AltoDemais;
            if (Has(key))
                return BuildResult.Ocupado;
            // A escada sai pelo buraco de cima: ali não pode haver piso.
            if (key.Slot == PieceSlot.Interior && Has(key.At(0, 1, 0, PieceSlot.Chao)))
                return BuildResult.Ocupado;
            if (key.Slot == PieceSlot.Chao && key.Y > 0 && Has(key.At(0, -1, 0, PieceSlot.Interior)))
                return BuildResult.Ocupado;
            if (kind == PieceKind.Fundacao)
                return IsEmpty || Neighbors(key).Any(Has) ? BuildResult.Ok : BuildResult.SemLugar;

            _pieces[key] = new Piece { Kind = kind };
            bool held = Supported().Contains(key);
            _pieces.Remove(key);
            return held ? BuildResult.Ok : BuildResult.SemApoio;
        }

        /// <summary>Peças que ficam sem apoio agora (têm de cair).</summary>
        public List<PieceKey> Unsupported()
        {
            HashSet<PieceKey> held = Supported();
            return _pieces.Keys.Where(k => !held.Contains(k)).ToList();
        }

        private HashSet<PieceKey> Supported()
        {
            HashSet<PieceKey> held = new HashSet<PieceKey>();
            for (int y = 0; y <= MaxLevel; y++)
            {
                // 1º o chão do andar: fundação, ou piso com parede embaixo; depois os pisos vizinhos, casa por casa.
                List<PieceKey> floors = _pieces.Keys.Where(k => k.Y == y && k.Slot == PieceSlot.Chao).ToList();
                foreach (PieceKey f in floors)
                {
                    if (y == 0 || EdgesOf(f.At(0, -1, 0, PieceSlot.Chao)).Any(held.Contains))
                        held.Add(f);
                }
                for (int step = 0; step < MaxOverhang && y > 0; step++)
                {
                    List<PieceKey> next = floors.Where(f => !held.Contains(f) && Neighbors(f).Any(held.Contains)).ToList();
                    held.UnionWith(next);
                }
                // 2º as paredes: em cima do chão de um dos lados, ou de outra parede.
                foreach (PieceKey k in _pieces.Keys)
                {
                    if (k.Y != y || !IsEdge(k.Slot))
                        continue;
                    PieceKey other = k.Slot == PieceSlot.LadoX ? k.At(-1, 0, 0, PieceSlot.Chao) : k.At(0, 0, -1, PieceSlot.Chao);
                    if (held.Contains(k.At(0, 0, 0, PieceSlot.Chao)) || held.Contains(other) || held.Contains(k.At(0, -1, 0, k.Slot)))
                        held.Add(k);
                }
                foreach (PieceKey k in _pieces.Keys)
                {
                    if (k.Y != y)
                        continue;
                    if (k.Slot == PieceSlot.Interior && held.Contains(k.At(0, 0, 0, PieceSlot.Chao)))
                        held.Add(k);
                    if (IsDoor(k.Slot) && held.Contains(DoorwayOf(k)) && _pieces[DoorwayOf(k)].Kind == PieceKind.ParedePorta)
                        held.Add(k);
                }
            }
            return held;
        }

        public static PieceKey DoorwayOf(PieceKey door) => door.At(0, 0, 0, door.Slot == PieceSlot.PortaX ? PieceSlot.LadoX : PieceSlot.LadoZ);

        /// <summary>As 4 células vizinhas, no mesmo andar.</summary>
        private static IEnumerable<PieceKey> Neighbors(PieceKey c)
        {
            yield return c.At(1, 0, 0, PieceSlot.Chao);
            yield return c.At(-1, 0, 0, PieceSlot.Chao);
            yield return c.At(0, 0, 1, PieceSlot.Chao);
            yield return c.At(0, 0, -1, PieceSlot.Chao);
        }

        /// <summary>Os 4 lados da célula.</summary>
        private static IEnumerable<PieceKey> EdgesOf(PieceKey c)
        {
            yield return c.At(0, 0, 0, PieceSlot.LadoX);
            yield return c.At(1, 0, 0, PieceSlot.LadoX);
            yield return c.At(0, 0, 0, PieceSlot.LadoZ);
            yield return c.At(0, 0, 1, PieceSlot.LadoZ);
        }

        /// <summary>Lugares livres onde esta peça encaixa, em volta do que já existe.</summary>
        public List<PieceKey> Candidates(PieceKind kind)
        {
            HashSet<PieceKey> found = new HashSet<PieceKey>();
            foreach (PieceKey k in _pieces.Keys)
            {
                switch (kind)
                {
                    case PieceKind.Fundacao:
                        if (k.Slot == PieceSlot.Chao && k.Y == 0)
                            found.UnionWith(Neighbors(k));
                        break;
                    case PieceKind.Piso:
                        if (k.Slot == PieceSlot.Chao && k.Y > 0)
                            found.UnionWith(Neighbors(k));
                        else if (k.Slot == PieceSlot.LadoX)
                            found.UnionWith(new[] { k.At(0, 1, 0, PieceSlot.Chao), k.At(-1, 1, 0, PieceSlot.Chao) });
                        else if (k.Slot == PieceSlot.LadoZ)
                            found.UnionWith(new[] { k.At(0, 1, 0, PieceSlot.Chao), k.At(0, 1, -1, PieceSlot.Chao) });
                        break;
                    case PieceKind.Escada:
                        if (k.Slot == PieceSlot.Chao)
                            found.Add(k.At(0, 0, 0, PieceSlot.Interior));
                        break;
                    case PieceKind.Porta:
                        if (_pieces[k].Kind == PieceKind.ParedePorta)
                            found.Add(k.At(0, 0, 0, k.Slot == PieceSlot.LadoX ? PieceSlot.PortaX : PieceSlot.PortaZ));
                        break;
                    default:
                        if (k.Slot == PieceSlot.Chao)
                            found.UnionWith(EdgesOf(k));
                        else if (IsEdge(k.Slot))
                            found.Add(k.At(0, 1, 0, k.Slot));
                        break;
                }
            }
            return found.Where(k => !Has(k)).ToList();
        }

        /// <summary>Posição e giro da peça em relação à construção (origem = meio do topo da 1ª fundação).</summary>
        public static void LocalPose(PieceKey key, int turn, out Vector3 position, out Quaternion rotation)
        {
            position = new Vector3(key.X * Cell, key.Y * Height, key.Z * Cell);
            rotation = Quaternion.identity;
            if (key.Slot == PieceSlot.LadoX || key.Slot == PieceSlot.PortaX)
            {
                position.x -= Cell * 0.5f;
                rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            else if (key.Slot == PieceSlot.LadoZ || key.Slot == PieceSlot.PortaZ)
            {
                position.z -= Cell * 0.5f;
            }
            else if (key.Slot == PieceSlot.Interior)
            {
                rotation = Quaternion.Euler(0f, turn * 90f, 0f);
            }
        }

        /// <summary>Há piso em cima deste ponto (em relação à construção)? Serve de abrigo.</summary>
        public bool HasRoofOver(Vector3 local)
        {
            int x = Mathf.RoundToInt(local.x / Cell), z = Mathf.RoundToInt(local.z / Cell);
            for (int y = Mathf.Max(1, Mathf.CeilToInt(local.y / Height)); y <= MaxLevel; y++)
            {
                if (Has(new PieceKey(x, y, z, PieceSlot.Chao)))
                    return true;
            }
            return false;
        }
    }
}
