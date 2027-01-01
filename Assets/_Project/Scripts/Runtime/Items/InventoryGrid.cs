using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>Um item posicionado na grade. X/Y = célula do canto superior esquerdo.</summary>
    public struct GridEntry
    {
        public ItemInstance Item;
        public int X;
        public int Y;
        /// <summary>Girado 90°: largura e altura trocam.</summary>
        public bool Rotated;

        public Vector2Int Size => InventoryGrid.Footprint(Item.Definition, Rotated);
    }

    /// <summary>
    /// Grade de células estilo jogos de extração (C# puro, sem Unity Components e sem rede).
    /// Cada item ocupa um retângulo de células (ex.: 2x3) e pode ser girado.
    /// (0,0) é a célula do canto superior esquerdo.
    /// </summary>
    public sealed class InventoryGrid
    {
        public int Width { get; }
        public int Height { get; }

        private readonly List<GridEntry> _entries = new List<GridEntry>();
        public IReadOnlyList<GridEntry> Entries => _entries;

        public InventoryGrid(int width, int height)
        {
            Width = Mathf.Max(1, width);
            Height = Mathf.Max(1, height);
        }

        public bool IsEmpty => _entries.Count == 0;

        public float TotalWeight
        {
            get
            {
                float total = 0f;
                foreach (GridEntry e in _entries)
                    total += e.Item.TotalWeight;
                return total;
            }
        }

        /// <summary>Tamanho que o item ocupa na grade, considerando se está girado.</summary>
        public static Vector2Int Footprint(ItemDefinition def, bool rotated)
        {
            return rotated ? new Vector2Int(def.height, def.width) : new Vector2Int(def.width, def.height);
        }

        /// <summary>
        /// O item cabe nesta posição? Verifica as bordas e se bate em outro item.
        /// <paramref name="ignore"/> = item que está sendo movido (não colide consigo mesmo).
        /// </summary>
        public bool CanPlace(ItemDefinition def, int x, int y, bool rotated, ItemInstance ignore = null)
        {
            if (def == null)
                return false;

            Vector2Int size = Footprint(def, rotated);
            if (x < 0 || y < 0 || x + size.x > Width || y + size.y > Height)
                return false;

            foreach (GridEntry e in _entries)
            {
                if (e.Item == ignore)
                    continue;
                Vector2Int other = e.Size;
                bool overlap = x < e.X + other.x && e.X < x + size.x && y < e.Y + other.y && e.Y < y + size.y;
                if (overlap)
                    return false;
            }
            return true;
        }

        public bool TryPlace(ItemInstance item, int x, int y, bool rotated)
        {
            if (item == null || Contains(item) || !CanPlace(item.Definition, x, y, rotated))
                return false;

            _entries.Add(new GridEntry { Item = item, X = x, Y = y, Rotated = rotated });
            return true;
        }

        /// <summary>Procura o primeiro espaço livre (de cima para baixo, da esquerda para a direita), tentando em pé e depois girado.</summary>
        public bool TryFindSpace(ItemDefinition def, out int x, out int y, out bool rotated)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                rotated = pass == 1;
                if (rotated && def.width == def.height)
                    break;

                for (y = 0; y < Height; y++)
                {
                    for (x = 0; x < Width; x++)
                    {
                        if (CanPlace(def, x, y, rotated))
                            return true;
                    }
                }
            }

            x = y = 0;
            rotated = false;
            return false;
        }

        public bool TryAutoPlace(ItemInstance item)
        {
            return item != null && TryFindSpace(item.Definition, out int x, out int y, out bool rot) && TryPlace(item, x, y, rot);
        }

        /// <summary>
        /// Arruma a grade: itens maiores primeiro, iguais lado a lado.
        /// Se nessa ordem algum item não couber, deixa tudo como estava e devolve false.
        /// </summary>
        public bool Sort()
        {
            List<GridEntry> before = new List<GridEntry>(_entries);
            List<GridEntry> order = new List<GridEntry>(_entries);
            order.Sort((a, b) =>
            {
                ItemDefinition da = a.Item.Definition, db = b.Item.Definition;
                int c = (db.width * db.height).CompareTo(da.width * da.height);
                if (c == 0) c = Mathf.Max(db.width, db.height).CompareTo(Mathf.Max(da.width, da.height));
                if (c == 0) c = da.category.CompareTo(db.category);
                if (c == 0) c = string.CompareOrdinal(da.id, db.id);
                if (c == 0) c = b.Item.Count.CompareTo(a.Item.Count);
                return c != 0 ? c : a.Item.Uid.CompareTo(b.Item.Uid);
            });

            _entries.Clear();
            foreach (GridEntry e in order)
            {
                if (TryAutoPlace(e.Item))
                    continue;
                _entries.Clear();
                _entries.AddRange(before);
                return false;
            }
            return true;
        }

        public bool Remove(ItemInstance item)
        {
            int index = IndexOf(item);
            if (index < 0)
                return false;
            _entries.RemoveAt(index);
            return true;
        }

        public bool Contains(ItemInstance item) => IndexOf(item) >= 0;

        public bool TryGetEntry(ItemInstance item, out GridEntry entry)
        {
            int index = IndexOf(item);
            entry = index >= 0 ? _entries[index] : default;
            return index >= 0;
        }

        /// <summary>Item que ocupa a célula (x, y), ou null se estiver vazia.</summary>
        public ItemInstance ItemAt(int x, int y)
        {
            foreach (GridEntry e in _entries)
            {
                Vector2Int s = e.Size;
                if (x >= e.X && x < e.X + s.x && y >= e.Y && y < e.Y + s.y)
                    return e.Item;
            }
            return null;
        }

        private int IndexOf(ItemInstance item)
        {
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Item == item)
                    return i;
            }
            return -1;
        }
    }
}
