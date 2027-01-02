using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Loot
{
    /// <summary>Tempo de busca de um item escondido (estilo jogos de extração).</summary>
    [Serializable]
    public struct SearchTiming
    {
        [Tooltip("Segundos fixos para identificar qualquer item.")]
        [Min(0f)] public float baseSeconds;
        [Tooltip("Segundos a mais por célula que o item ocupa (itens grandes demoram mais).")]
        [Min(0f)] public float secondsPerCell;
        [Tooltip("Tempo máximo para um item.")]
        [Min(0.1f)] public float maxSeconds;

        public static SearchTiming Default => new SearchTiming { baseSeconds = 0.8f, secondsPerCell = 0.35f, maxSeconds = 4f };

        public float For(ItemDefinition def)
        {
            if (def == null)
                return 0f;
            float t = baseSeconds + secondsPerCell * def.width * def.height;
            return Mathf.Clamp(t, 0.1f, Mathf.Max(0.1f, maxSeconds));
        }
    }

    /// <summary>
    /// Conteúdo de um armário/caixa (ou do "chão" em volta do jogador), em C# puro e testável.
    /// É uma grade como a do inventário, mas os itens podem estar ESCONDIDOS: alguém precisa ficar
    /// com o armário aberto e eles vão sendo identificados um por um, na ordem de leitura
    /// (de cima para baixo, da esquerda para a direita). Item escondido não pode ser pego.
    /// </summary>
    public sealed class LootContainerModel
    {
        public InventoryGrid Grid { get; }
        public SearchTiming Timing { get; set; }

        /// <summary>Item sendo identificado agora (0 = nenhum).</summary>
        public int SearchingUid { get; private set; }
        /// <summary>Segundos que já se passaram na busca do item atual.</summary>
        public float SearchElapsed { get; private set; }
        /// <summary>Segundos que a busca do item atual leva no total.</summary>
        public float SearchDuration { get; private set; }

        private readonly HashSet<int> _hidden = new HashSet<int>();
        private int _nextUid = 1;

        public LootContainerModel(int width, int height, SearchTiming? timing = null)
        {
            Grid = new InventoryGrid(width, height);
            Timing = timing ?? SearchTiming.Default;
        }

        public bool IsEmpty => Grid.IsEmpty;
        public int HiddenCount => _hidden.Count;
        public bool IsHidden(int uid) => _hidden.Contains(uid);

        // ------------------------------------------------------------------ Encher

        /// <summary>Coloca itens no primeiro espaço livre. Devolve quantas unidades entraram.</summary>
        public int AddAuto(ItemDefinition def, int count, bool hidden, float wear = 0f)
        {
            if (def == null || count <= 0)
                return 0;
            int remaining = count;

            // Itens visíveis completam pilhas visíveis (nunca mistura com escondidos: entregaria o segredo).
            if (!hidden && def.IsStackable)
            {
                foreach (GridEntry e in Grid.Entries)
                {
                    if (remaining <= 0)
                        break;
                    if (e.Item.Definition != def || _hidden.Contains(e.Item.Uid) || e.Item.Count >= def.maxStack)
                        continue;
                    int moved = Mathf.Min(remaining, def.maxStack - e.Item.Count);
                    e.Item.Count += moved;
                    remaining -= moved;
                }
            }

            while (remaining > 0)
            {
                int amount = Mathf.Min(remaining, def.maxStack);
                ItemInstance item = new ItemInstance(_nextUid, def, amount) { Wear = wear };
                if (!Grid.TryAutoPlace(item))
                    break;
                _nextUid++;
                if (hidden)
                    _hidden.Add(item.Uid);
                remaining -= amount;
            }
            return count - remaining;
        }

        /// <summary>Coloca um item (visível) numa posição exata. Devolve o item criado, ou null se não couber.</summary>
        public ItemInstance AddAt(ItemDefinition def, int count, int x, int y, bool rotated, float wear = 0f)
        {
            if (def == null || count <= 0 || count > def.maxStack || !Grid.CanPlace(def, x, y, rotated))
                return null;
            ItemInstance item = new ItemInstance(_nextUid++, def, count) { Wear = wear };
            Grid.TryPlace(item, x, y, rotated);
            return item;
        }

        /// <summary>Junta unidades numa pilha visível que já existe. Devolve quantas entraram.</summary>
        public int AddToStack(int uid, ItemDefinition def, int count)
        {
            ItemInstance target = Find(uid);
            if (target == null || _hidden.Contains(uid) || target.Definition != def || !def.IsStackable)
                return 0;
            int moved = Mathf.Clamp(def.maxStack - target.Count, 0, count);
            target.Count += moved;
            return moved;
        }

        public void Clear()
        {
            foreach (GridEntry e in new List<GridEntry>(Grid.Entries))
                Grid.Remove(e.Item);
            _hidden.Clear();
            ResetSearch();
        }

        // ------------------------------------------------------------------ Busca

        /// <summary>
        /// Avança a busca. Só anda se alguém estiver olhando (searching = true).
        /// Devolve true se algo mudou que a tela precisa saber (começou um item novo ou um item foi identificado).
        /// </summary>
        public bool Tick(float deltaTime, bool searching)
        {
            if (!searching || _hidden.Count == 0)
                return false;

            bool changed = false;
            if (SearchingUid == 0 || !_hidden.Contains(SearchingUid))
            {
                StartNext();
                changed = true;
            }

            SearchElapsed += Mathf.Max(0f, deltaTime);
            // Um quadro longo pode identificar mais de um item de uma vez.
            while (SearchingUid != 0 && SearchElapsed >= SearchDuration)
            {
                float extra = SearchElapsed - SearchDuration;
                _hidden.Remove(SearchingUid);
                StartNext();
                SearchElapsed = SearchingUid != 0 ? extra : 0f;
                changed = true;
            }
            return changed;
        }

        /// <summary>Próximo item escondido na ordem de leitura (de cima para baixo, da esquerda para a direita).</summary>
        public int NextHiddenUid()
        {
            int best = 0, bestY = int.MaxValue, bestX = int.MaxValue;
            foreach (GridEntry e in Grid.Entries)
            {
                if (!_hidden.Contains(e.Item.Uid))
                    continue;
                if (e.Y < bestY || (e.Y == bestY && e.X < bestX))
                {
                    best = e.Item.Uid;
                    bestY = e.Y;
                    bestX = e.X;
                }
            }
            return best;
        }

        private void StartNext()
        {
            SearchingUid = NextHiddenUid();
            SearchElapsed = 0f;
            ItemInstance item = SearchingUid != 0 ? Find(SearchingUid) : null;
            SearchDuration = item != null ? Timing.For(item.Definition) : 0f;
        }

        private void ResetSearch()
        {
            SearchingUid = 0;
            SearchElapsed = 0f;
            SearchDuration = 0f;
        }

        // ------------------------------------------------------------------ Tirar / mover

        public ItemInstance Find(int uid)
        {
            foreach (GridEntry e in Grid.Entries)
            {
                if (e.Item.Uid == uid)
                    return e.Item;
            }
            return null;
        }

        /// <summary>Confere se um item pode ser pego (existe e já foi identificado).</summary>
        public InventoryResult CanTake(int uid)
        {
            if (Find(uid) == null)
                return InventoryResult.ItemNaoEncontrado;
            return _hidden.Contains(uid) ? InventoryResult.NaoIdentificado : InventoryResult.Ok;
        }

        /// <summary>Tira unidades de uma pilha identificada (a pilha some se zerar).</summary>
        public InventoryResult Remove(int uid, int count)
        {
            InventoryResult r = CanTake(uid);
            if (r != InventoryResult.Ok)
                return r;
            ItemInstance item = Find(uid);
            item.Count -= Mathf.Clamp(count, 0, item.Count);
            if (item.Count <= 0)
                Grid.Remove(item);
            return InventoryResult.Ok;
        }

        /// <summary>Move/gira um item identificado dentro da própria grade.</summary>
        public InventoryResult Move(int uid, int x, int y, bool rotated)
        {
            InventoryResult r = CanTake(uid);
            if (r != InventoryResult.Ok)
                return r;
            ItemInstance item = Find(uid);
            if (!Grid.CanPlace(item.Definition, x, y, rotated, ignore: item))
                return InventoryResult.SemEspaco;
            Grid.Remove(item);
            Grid.TryPlace(item, x, y, rotated);
            return InventoryResult.Ok;
        }

        // ------------------------------------------------------------------ Foto (servidor -> cliente)

        /// <summary>
        /// Foto para a tela. Itens escondidos vão SEM o id (só o tamanho), para um cliente trapaceiro não saber o que é.
        /// </summary>
        public LootSnapshot ToSnapshot(LootSourceKind kind, string title)
        {
            List<LootItemData> items = new List<LootItemData>();
            foreach (GridEntry e in Grid.Entries)
            {
                bool hidden = _hidden.Contains(e.Item.Uid);
                Vector2Int size = e.Size;
                items.Add(new LootItemData
                {
                    Uid = e.Item.Uid,
                    ItemId = hidden ? string.Empty : e.Item.Definition.id,
                    Count = hidden ? 0 : e.Item.Count,
                    Wear = hidden ? 0f : e.Item.Wear,
                    X = (byte)e.X,
                    Y = (byte)e.Y,
                    W = (byte)size.x,
                    H = (byte)size.y,
                    Rotated = e.Rotated,
                    Hidden = hidden,
                });
            }

            return new LootSnapshot
            {
                Kind = kind,
                Title = title ?? string.Empty,
                Width = (byte)Grid.Width,
                Height = (byte)Grid.Height,
                Items = items.ToArray(),
                SearchingUid = SearchingUid,
                SearchRemaining = SearchingUid != 0 ? Mathf.Max(0f, SearchDuration - SearchElapsed) : 0f,
                SearchDuration = SearchDuration,
            };
        }
    }

    /// <summary>De onde vem o painel de loot que aparece ao lado do inventário.</summary>
    public enum LootSourceKind : byte
    {
        None,
        /// <summary>Itens no chão e nas mesas em volta do jogador (aba "Chão").</summary>
        Ground,
        /// <summary>Armário/caixa aberto com E (itens precisam ser identificados).</summary>
        Container,
    }

    /// <summary>Um item no painel de loot.</summary>
    [Serializable]
    public struct LootItemData
    {
        public int Uid;
        /// <summary>Vazio se ainda não foi identificado.</summary>
        public string ItemId;
        public int Count;
        public float Wear;
        public byte X;
        public byte Y;
        /// <summary>Tamanho ocupado na grade (já considerando a rotação).</summary>
        public byte W;
        public byte H;
        public bool Rotated;
        public bool Hidden;
    }

    /// <summary>"Foto" do painel de loot que o servidor manda para quem está olhando.</summary>
    [Serializable]
    public struct LootSnapshot
    {
        public LootSourceKind Kind;
        public string Title;
        public byte Width;
        public byte Height;
        public LootItemData[] Items;
        /// <summary>Item sendo identificado (0 = nenhum).</summary>
        public int SearchingUid;
        /// <summary>Segundos que faltam para identificar o item atual (no momento da foto).</summary>
        public float SearchRemaining;
        public float SearchDuration;
    }
}
