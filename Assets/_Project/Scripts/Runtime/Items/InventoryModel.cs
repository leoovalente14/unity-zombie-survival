using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieSurvival.Items
{
    /// <summary>Onde um item está no inventário do jogador.</summary>
    public enum ContainerId : byte
    {
        /// <summary>Bolsos (grade fixa, sempre existe).</summary>
        Pockets,
        /// <summary>Espaço da mochila vestida (1 item).</summary>
        BackpackSlot,
        /// <summary>Grade dentro da mochila vestida.</summary>
        Backpack,
        /// <summary>Roupa vestida. X = parte do corpo (ClothingSlot).</summary>
        Clothing,
        /// <summary>Arma na mão (1 item). Não ocupa espaço nas grades.</summary>
        Hand,
    }

    /// <summary>Resultado de uma ação no inventário (a UI mostra o motivo quando falha).</summary>
    public enum InventoryResult : byte
    {
        Ok,
        ItemNaoEncontrado,
        SemEspaco,
        PesadoDemais,
        MochilaNaoVazia,
        NaoEMochila,
        SemMochila,
        DestinoInvalido,
        NaoConsumivel,
        NaoEmpilha,
        NaoEArma,
        Morto,
        /// <summary>Item do armário ainda não foi identificado (busca em andamento).</summary>
        NaoIdentificado,
        /// <summary>Longe demais do armário/item.</summary>
        LongeDemais,
        /// <summary>Esse painel de loot não aceita isso (ex.: arrumar itens no chão).</summary>
        LootNaoAceita,
        /// <summary>O item não é roupa, ou é de outra parte do corpo.</summary>
        NaoERoupa,
        /// <summary>Bandagem sem ferimento para cobrir.</summary>
        SemFerimento,
        /// <summary>Falta um item de limpeza (álcool, produto de limpeza).</summary>
        SemLimpeza,
        /// <summary>A arma que está na mão não tem onde ser guardada.</summary>
        SemEspacoParaArma,
        /// <summary>A hotbar só aceita o que se usa ou se segura.</summary>
        NaoVaiNaHotbar,
        /// <summary>Item de limpeza sem nada sujo guardado.</summary>
        NadaParaLimpar,
        /// <summary>Kit de arma sem arma gasta por perto.</summary>
        NadaParaConsertar,
        /// <summary>Planta de uma receita que o jogador já sabe.</summary>
        JaAprendida,
    }

    /// <summary>Um item na "foto" do inventário que o servidor envia ao dono.</summary>
    [System.Serializable]
    public struct InventoryItemData
    {
        public int Uid;
        public string ItemId;
        public int Count;
        /// <summary>Balas no pente (0 em saves antigos).</summary>
        public int Loaded;
        /// <summary>Desgaste da arma, de 0 a 1 (0 em saves antigos = nova).</summary>
        public float Wear;
        public bool Jammed;
        public ContainerId Container;
        public byte X;
        public byte Y;
        public bool Rotated;
    }

    /// <summary>Um atalho da hotbar: aponta para um item, que continua guardado na mochila, nos bolsos ou na mão.</summary>
    [System.Serializable]
    public struct HotbarSlotData
    {
        /// <summary>Vazio = espaço livre.</summary>
        public string ItemId;
        public int Uid;
    }

    /// <summary>"Foto" completa do inventário (servidor -> dono). No futuro, também é o que vai no salvamento.</summary>
    [System.Serializable]
    public struct InventorySnapshot
    {
        public InventoryItemData[] Items;
        /// <summary>Uid da arma na mão (0 = mãos livres).</summary>
        public int HeldUid;
        /// <summary>Atalhos da hotbar (null em saves antigos).</summary>
        public HotbarSlotData[] Hotbar;
    }

    /// <summary>
    /// Inventário do jogador em C# puro (sem rede, sem tela), fácil de testar:
    /// bolsos (grade fixa) + mochila vestida (a grade dela depende do modelo da mochila)
    /// + roupas vestidas (1 por parte do corpo: cabeça, tronco, cintura, pernas) + arma na mão
    /// + hotbar (atalhos para itens que estão nesses lugares).
    ///
    /// Regras:
    /// - Itens ocupam um retângulo de células e podem ser girados.
    /// - Itens iguais empilham até maxStack.
    /// - Há um peso máximo absoluto para pegar coisas (o peso também deixa o jogador lento, ver CarryLogic).
    /// - Mochila com coisas dentro não pode ser guardada em outra grade nem trocada: esvazie antes.
    /// </summary>
    public sealed class InventoryModel
    {
        public InventoryGrid Pockets { get; }
        /// <summary>Mochila vestida (null = sem mochila).</summary>
        public ItemInstance Backpack { get; private set; }
        public InventoryGrid BackpackGrid => Backpack?.Contents;

        /// <summary>Arma na mão (null = soco). Tem espaço próprio: não ocupa a grade, mas pesa.</summary>
        public ItemInstance HeldItem { get; private set; }
        public int HeldUid => HeldItem?.Uid ?? 0;

        /// <summary>Partes do corpo que aceitam roupa (na ordem em que aparecem na tela).</summary>
        public static readonly ClothingSlot[] ClothingSlots =
        {
            ClothingSlot.Cabeca, ClothingSlot.Tronco, ClothingSlot.Cintura, ClothingSlot.Pernas, ClothingSlot.Pes, ClothingSlot.Maos,
        };

        private const int ClothingArraySize = (int)ClothingSlot.Pes + 1;
        // Índice = (int)ClothingSlot. O 0 (Nenhum) fica sempre vazio.
        private readonly ItemInstance[] _clothing = new ItemInstance[ClothingArraySize];
        private int _nextUid = 1;

        public InventoryModel(int pocketsWidth, int pocketsHeight)
        {
            Pockets = new InventoryGrid(pocketsWidth, pocketsHeight);
        }

        public float TotalWeight
        {
            get
            {
                float w = Pockets.TotalWeight + (Backpack?.TotalWeight ?? 0f) + (HeldItem?.TotalWeight ?? 0f);
                foreach (ItemInstance c in _clothing)
                {
                    if (c != null)
                        w += c.TotalWeight;
                }
                return w;
            }
        }

        /// <summary>Roupa vestida nessa parte do corpo (null = nada).</summary>
        public ItemInstance GetClothing(ClothingSlot slot) => IsValidSlot(slot) ? _clothing[(int)slot] : null;

        /// <summary>Soma do "agasalho" (°C) de todas as roupas vestidas. A temperatura (Sistema 10) usa isto.</summary>
        public float ClothingWarmth
        {
            get
            {
                float total = 0f;
                foreach (ItemInstance c in _clothing)
                {
                    if (c != null)
                        total += c.Definition.warmth;
                }
                return total;
            }
        }

        /// <summary>Quanto as roupas vestidas poupam a ferramenta (1 = nada).</summary>
        public float ToolWear => ClothingProduct(d => d.toolWear);
        /// <summary>Quanto as roupas vestidas abafam os passos (1 = nada).</summary>
        public float StepNoise => ClothingProduct(d => d.stepNoise);

        private float ClothingProduct(Func<ItemDefinition, float> value)
        {
            float total = 1f;
            foreach (ItemInstance c in _clothing)
            {
                if (c != null)
                    total *= value(c.Definition);
            }
            return total;
        }

        private static bool IsValidSlot(ClothingSlot slot) => slot > ClothingSlot.Nenhum && (int)slot < ClothingArraySize;

        public InventoryGrid GetGrid(ContainerId container)
        {
            switch (container)
            {
                case ContainerId.Pockets: return Pockets;
                case ContainerId.Backpack: return BackpackGrid;
                default: return null;
            }
        }

        // ------------------------------------------------------------------ Consultas

        /// <summary>Acha um item pelo número único (bolsos, mochila vestida ou dentro dela).</summary>
        public ItemInstance Find(int uid, out ContainerId container)
        {
            container = ContainerId.BackpackSlot;
            if (Backpack != null && Backpack.Uid == uid)
                return Backpack;

            if (HeldItem != null && HeldItem.Uid == uid)
            {
                container = ContainerId.Hand;
                return HeldItem;
            }

            foreach (ItemInstance c in _clothing)
            {
                if (c != null && c.Uid == uid)
                {
                    container = ContainerId.Clothing;
                    return c;
                }
            }

            foreach (GridEntry e in Pockets.Entries)
            {
                if (e.Item.Uid == uid)
                {
                    container = ContainerId.Pockets;
                    return e.Item;
                }
            }

            if (BackpackGrid != null)
            {
                foreach (GridEntry e in BackpackGrid.Entries)
                {
                    if (e.Item.Uid == uid)
                    {
                        container = ContainerId.Backpack;
                        return e.Item;
                    }
                }
            }
            return null;
        }

        public ItemInstance Find(int uid) => Find(uid, out _);

        /// <summary>Quantas unidades deste item o jogador tem no total.</summary>
        public int CountOf(ItemDefinition def)
        {
            int total = 0;
            if (Backpack != null && Backpack.Definition == def)
                total += Backpack.Count;
            if (HeldItem != null && HeldItem.Definition == def)
                total += HeldItem.Count;
            foreach (ItemInstance c in _clothing)
            {
                if (c != null && c.Definition == def)
                    total += c.Count;
            }
            foreach (InventoryGrid grid in Grids())
            {
                foreach (GridEntry e in grid.Entries)
                {
                    if (e.Item.Definition == def)
                        total += e.Item.Count;
                }
            }
            return total;
        }

        /// <summary>Quantas unidades estão guardadas nos bolsos e na mochila (sem contar o que está vestido ou na mão).</summary>
        public int CountStored(ItemDefinition def)
        {
            int total = 0;
            foreach (ItemInstance item in Stored(def))
                total += item.Count;
            return total;
        }

        /// <summary>A primeira pilha deste item nos bolsos ou na mochila (null = nenhuma).</summary>
        public ItemInstance FindStored(ItemDefinition def)
        {
            List<ItemInstance> stacks = Stored(def);
            return stacks.Count > 0 ? stacks[0] : null;
        }

        /// <summary>Gasta unidades guardadas, pelas pilhas menores primeiro (libera espaço). Se não tiver tudo, não gasta nada.</summary>
        public bool TryTakeStored(ItemDefinition def, int count)
        {
            if (CountStored(def) < count)
                return false;
            List<ItemInstance> stacks = Stored(def);
            stacks.Sort((a, b) => a.Count.CompareTo(b.Count));
            foreach (ItemInstance stack in stacks)
            {
                int taken = Mathf.Min(count, stack.Count);
                if (taken <= 0)
                    break;
                TryTakeCount(stack.Uid, taken);
                count -= taken;
            }
            return true;
        }

        private List<ItemInstance> Stored(ItemDefinition def)
        {
            List<ItemInstance> list = new List<ItemInstance>();
            foreach (InventoryGrid grid in Grids())
            {
                foreach (GridEntry e in grid.Entries)
                {
                    if (e.Item.Definition == def)
                        list.Add(e.Item);
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ Hotbar

        public const int BaseHotbarSlots = 3;
        public const int MaxHotbarSlots = 6;

        private struct HotbarLink
        {
            public ItemDefinition Definition; // null = espaço livre
            public int Uid;
        }

        private readonly HotbarLink[] _hotbar = new HotbarLink[MaxHotbarSlots];

        /// <summary>Espaços liberados agora: 3, mais os que as roupas e a mochila vestidas dão.</summary>
        public int HotbarSlots
        {
            get
            {
                int slots = BaseHotbarSlots + (Backpack?.Definition.extraHotbarSlots ?? 0);
                foreach (ItemInstance c in _clothing)
                {
                    if (c != null)
                        slots += c.Definition.extraHotbarSlots;
                }
                return Mathf.Min(slots, MaxHotbarSlots);
            }
        }

        /// <summary>O que foi posto neste espaço, mesmo que tenha acabado (null = livre ou bloqueado).</summary>
        public ItemDefinition GetHotbarDefinition(int slot) =>
            slot >= 0 && slot < HotbarSlots ? _hotbar[slot].Definition : null;

        /// <summary>
        /// O item que este espaço usa agora. Se aquele item acabou, vale outro igual que não esteja em outro espaço.
        /// Null = espaço livre, bloqueado ou o jogador não tem mais nenhum.
        /// </summary>
        public ItemInstance GetHotbarItem(int slot)
        {
            ItemDefinition def = GetHotbarDefinition(slot);
            if (def == null)
                return null;
            ItemInstance exact = ExactHotbarItem(slot);
            if (exact != null)
                return exact;

            // Espaços anteriores também sem o item original escolhem primeiro.
            int skip = 0;
            for (int i = 0; i < slot; i++)
            {
                if (_hotbar[i].Definition == def && ExactHotbarItem(i) == null)
                    skip++;
            }
            foreach (ItemInstance item in AllItems())
            {
                if (item.Definition == def && !IsExactInHotbar(item) && skip-- == 0)
                    return item;
            }
            return null;
        }

        /// <summary>
        /// Põe um item num espaço (uid 0 = esvaziar o espaço). O item não sai de onde está.
        /// Se ele já estava em outro espaço, os dois trocam de lugar.
        /// </summary>
        public InventoryResult SetHotbar(int slot, int uid)
        {
            int slots = HotbarSlots;
            if (slot < 0 || slot >= slots)
                return InventoryResult.DestinoInvalido;
            if (uid == 0)
            {
                _hotbar[slot] = default;
                return InventoryResult.Ok;
            }

            ItemInstance item = Find(uid);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            if (!item.Definition.FitsHotbar)
                return InventoryResult.NaoVaiNaHotbar;

            int from = -1;
            for (int i = 0; i < slots && from < 0; i++)
            {
                if (GetHotbarItem(i) == item)
                    from = i;
            }
            if (from >= 0)
                _hotbar[from] = _hotbar[slot];
            // Espaços bloqueados (sem o cinto) também soltam o item: ele só fica num lugar.
            for (int i = slots; i < MaxHotbarSlots; i++)
            {
                if (_hotbar[i].Uid == uid)
                    _hotbar[i] = default;
            }
            _hotbar[slot] = new HotbarLink { Definition = item.Definition, Uid = uid };
            return InventoryResult.Ok;
        }

        private ItemInstance ExactHotbarItem(int slot)
        {
            if (_hotbar[slot].Definition == null)
                return null;
            ItemInstance item = Find(_hotbar[slot].Uid);
            return item != null && item.Definition == _hotbar[slot].Definition ? item : null;
        }

        private bool IsExactInHotbar(ItemInstance item)
        {
            int slots = HotbarSlots;
            for (int i = 0; i < slots; i++)
            {
                if (_hotbar[i].Definition == item.Definition && _hotbar[i].Uid == item.Uid)
                    return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ Ações

        /// <summary>
        /// Coloca itens novos onde couber (primeiro completa pilhas, depois procura espaço; mochila antes dos bolsos).
        /// Uma mochila sem outra vestida é vestida direto; uma roupa com a parte do corpo livre também.
        /// Uma arma sem espaço nas grades vai para a mão, se estiver livre.
        /// </summary>
        /// <param name="maxWeight">Peso máximo total (0 = sem limite).</param>
        /// <param name="wear">Desgaste com que a arma chega (0 = nova).</param>
        /// <returns>Quantas unidades entraram (pode ser menos que o pedido, por espaço ou peso).</returns>
        public int TryAdd(ItemDefinition def, int count, float maxWeight = 0f, float wear = 0f)
        {
            if (def == null || count <= 0)
                return 0;

            if (maxWeight > 0f && def.weight > 0f)
            {
                int allowed = Mathf.FloorToInt((maxWeight - TotalWeight) / def.weight + 0.0001f);
                count = Mathf.Min(count, Mathf.Max(0, allowed));
            }

            int remaining = count;

            // 1) Completa pilhas que já existem.
            if (def.IsStackable)
            {
                foreach (InventoryGrid grid in Grids())
                {
                    foreach (GridEntry e in grid.Entries)
                    {
                        if (remaining <= 0)
                            break;
                        if (e.Item.Definition != def || e.Item.Count >= def.maxStack)
                            continue;
                        int moved = Mathf.Min(remaining, def.maxStack - e.Item.Count);
                        e.Item.Count += moved;
                        remaining -= moved;
                    }
                }
            }

            // 2) Pilhas novas no primeiro espaço livre.
            while (remaining > 0)
            {
                int amount = Mathf.Min(remaining, def.maxStack);
                ItemInstance item = new ItemInstance(_nextUid, def, amount) { Wear = wear };

                bool placed;
                if (def.IsBackpack && Backpack == null)
                {
                    Backpack = item;
                    placed = true;
                }
                else if (def.IsClothing && IsValidSlot(def.clothingSlot) && _clothing[(int)def.clothingSlot] == null)
                {
                    _clothing[(int)def.clothingSlot] = item;
                    placed = true;
                }
                else
                {
                    placed = TryStore(item);
                    if (!placed && def.IsWeapon && HeldItem == null)
                    {
                        HeldItem = item;
                        placed = true;
                    }
                }

                if (!placed)
                    break;

                _nextUid++;
                remaining -= amount;
            }

            return count - remaining;
        }

        /// <summary>
        /// Coloca itens NOVOS (vindos de fora: armário, chão) numa posição exata de uma grade, ou veste a mochila
        /// se o destino for o espaço da mochila. Respeita o peso máximo (pode entrar só parte da pilha).
        /// </summary>
        /// <returns>Quantas unidades entraram.</returns>
        public int TryAddAt(ItemDefinition def, int count, ContainerId target, int x, int y, bool rotated, float maxWeight, out InventoryResult result, float wear = 0f)
        {
            result = InventoryResult.DestinoInvalido;
            if (def == null || count <= 0)
                return 0;

            int amount = Mathf.Min(count, def.maxStack, AllowedByWeight(def, maxWeight));
            if (amount <= 0)
            {
                result = InventoryResult.PesadoDemais;
                return 0;
            }

            ItemInstance item = new ItemInstance(_nextUid, def, amount) { Wear = wear };
            if (target == ContainerId.BackpackSlot)
            {
                if (!def.IsBackpack)
                {
                    result = InventoryResult.NaoEMochila;
                    return 0;
                }
                if (Backpack != null)
                {
                    result = InventoryResult.SemEspaco;
                    return 0;
                }
                Backpack = item;
            }
            else if (target == ContainerId.Clothing)
            {
                if (!def.IsClothing || !IsValidSlot(def.clothingSlot) || (x != 0 && x != (int)def.clothingSlot))
                {
                    result = InventoryResult.NaoERoupa;
                    return 0;
                }
                if (_clothing[(int)def.clothingSlot] != null)
                {
                    result = InventoryResult.SemEspaco;
                    return 0;
                }
                _clothing[(int)def.clothingSlot] = item;
            }
            else
            {
                InventoryGrid grid = GetGrid(target);
                if (grid == null)
                {
                    result = InventoryResult.SemMochila;
                    return 0;
                }
                if (!grid.TryPlace(item, x, y, rotated))
                {
                    result = InventoryResult.SemEspaco;
                    return 0;
                }
            }

            _nextUid++;
            result = amount < count && AllowedByWeight(def, maxWeight) <= 0 ? InventoryResult.PesadoDemais : InventoryResult.Ok;
            return amount;
        }

        /// <summary>Põe na mão uma arma NOVA (vinda de fora). A que estava na mão vai para a mochila ou os bolsos.</summary>
        public InventoryResult TryAddToHand(ItemDefinition def, float maxWeight, float wear = 0f)
        {
            if (def == null || !def.IsWeapon)
                return InventoryResult.NaoEArma;
            if (AllowedByWeight(def, maxWeight) <= 0)
                return InventoryResult.PesadoDemais;
            if (HeldItem != null && !TryStore(HeldItem))
                return InventoryResult.SemEspacoParaArma;
            HeldItem = new ItemInstance(_nextUid++, def, 1) { Wear = wear };
            return InventoryResult.Ok;
        }

        /// <summary>Junta itens NOVOS (vindos de fora) numa pilha que já está no inventário. Devolve quantos entraram.</summary>
        public int TryAddToStack(int targetUid, ItemDefinition def, int count, float maxWeight, out InventoryResult result)
        {
            ItemInstance target = Find(targetUid);
            if (target == null)
            {
                result = InventoryResult.ItemNaoEncontrado;
                return 0;
            }
            if (def == null || target.Definition != def || !def.IsStackable)
            {
                result = InventoryResult.NaoEmpilha;
                return 0;
            }

            int amount = Mathf.Min(count, def.maxStack - target.Count, AllowedByWeight(def, maxWeight));
            if (amount <= 0)
            {
                result = target.Count >= def.maxStack ? InventoryResult.SemEspaco : InventoryResult.PesadoDemais;
                return 0;
            }
            target.Count += amount;
            result = InventoryResult.Ok;
            return amount;
        }

        /// <summary>
        /// Tira um item inteiro do inventário para ir para outro lugar (armário, chão).
        /// Mochila com coisas dentro não sai (esvazie antes).
        /// </summary>
        public InventoryResult TryTakeOut(int uid, out ItemDefinition def, out int count)
        {
            def = null;
            count = 0;
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            if (item.HasContents)
                return InventoryResult.MochilaNaoVazia;
            def = item.Definition;
            count = item.Count;
            RemoveFromContainer(item, from);
            return InventoryResult.Ok;
        }

        /// <summary>Tira só algumas unidades de uma pilha (o resto fica).</summary>
        public InventoryResult TryTakeCount(int uid, int count)
        {
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            if (count >= item.Count)
                return TryTakeOut(uid, out _, out _);
            item.Count -= Mathf.Max(0, count);
            return InventoryResult.Ok;
        }

        private int AllowedByWeight(ItemDefinition def, float maxWeight)
        {
            if (maxWeight <= 0f || def.weight <= 0f)
                return int.MaxValue;
            return Mathf.Max(0, Mathf.FloorToInt((maxWeight - TotalWeight) / def.weight + 0.0001f));
        }

        /// <summary>Move (e/ou gira) um item para uma posição de uma grade, ou veste uma mochila.</summary>
        public InventoryResult TryMove(int uid, ContainerId target, int x, int y, bool rotated)
        {
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;

            if (target == ContainerId.BackpackSlot)
                return EquipBackpack(item, from);
            if (target == ContainerId.Clothing)
                return EquipClothing(item, from, x);
            if (target == ContainerId.Hand)
                return from == ContainerId.Hand ? InventoryResult.Ok : ToggleHold(uid);

            InventoryGrid targetGrid = GetGrid(target);
            if (targetGrid == null)
                return InventoryResult.SemMochila;

            if (item == Backpack && target == ContainerId.Backpack)
                return InventoryResult.DestinoInvalido; // mochila dentro dela mesma
            if (item.HasContents)
                return InventoryResult.MochilaNaoVazia;

            if (!targetGrid.CanPlace(item.Definition, x, y, rotated, ignore: item))
                return InventoryResult.SemEspaco;

            RemoveFromContainer(item, from);
            targetGrid.TryPlace(item, x, y, rotated);
            return InventoryResult.Ok;
        }

        /// <summary>Junta as pilhas iguais e arruma os bolsos e a mochila (cada um na sua grade; nada troca de grade).</summary>
        public void Sort()
        {
            foreach (InventoryGrid grid in Grids())
            {
                MergeStacks(grid);
                grid.Sort();
            }
        }

        private static void MergeStacks(InventoryGrid grid)
        {
            List<GridEntry> entries = new List<GridEntry>(grid.Entries);
            for (int i = 0; i < entries.Count; i++)
            {
                ItemInstance target = entries[i].Item;
                int max = target.Definition.maxStack;
                if (max <= 1 || target.Count <= 0)
                    continue;
                for (int j = i + 1; j < entries.Count && target.Count < max; j++)
                {
                    ItemInstance source = entries[j].Item;
                    if (source.Definition != target.Definition)
                        continue;
                    int moved = Mathf.Min(max - target.Count, source.Count);
                    target.Count += moved;
                    source.Count -= moved;
                }
            }
            foreach (GridEntry e in entries)
            {
                if (e.Item.Count <= 0)
                    grid.Remove(e.Item);
            }
        }

        /// <summary>Junta a pilha de origem na pilha de destino (mesmo item). O que não couber fica na origem.</summary>
        public InventoryResult TryMerge(int sourceUid, int targetUid)
        {
            if (sourceUid == targetUid)
                return InventoryResult.DestinoInvalido;

            ItemInstance source = Find(sourceUid, out ContainerId from);
            ItemInstance target = Find(targetUid);
            if (source == null || target == null)
                return InventoryResult.ItemNaoEncontrado;
            if (CanWash(source.Definition, target.Definition))
                return TryWash(source.Uid, target.Uid);
            if (CanRepair(source.Definition, target.Definition))
                return TryRepair(source.Uid, target.Uid);
            if (source.Definition != target.Definition || !source.Definition.IsStackable)
                return InventoryResult.NaoEmpilha;

            int free = target.Definition.maxStack - target.Count;
            if (free <= 0)
                return InventoryResult.SemEspaco;

            int moved = Mathf.Min(free, source.Count);
            target.Count += moved;
            source.Count -= moved;
            if (source.Count <= 0)
                RemoveFromContainer(source, from);
            return InventoryResult.Ok;
        }

        /// <summary>Este item sujo pode ser limpo com este outro? (Ex.: bandagem suja com álcool.)</summary>
        public static bool CanWash(ItemDefinition dirty, ItemDefinition washer) =>
            dirty != null && washer != null && dirty.washedItem != null && washer.washesItems;

        /// <summary>
        /// Limpa a pilha inteira e gasta 1 unidade do item de limpeza. Sem washerUid, usa o primeiro que achar.
        /// </summary>
        public InventoryResult TryWash(int dirtyUid, int washerUid = 0)
        {
            ItemInstance dirty = Find(dirtyUid, out ContainerId dirtyFrom);
            if (dirty == null)
                return InventoryResult.ItemNaoEncontrado;
            ItemInstance washer = washerUid != 0 ? Find(washerUid) : AllItems().Find(i => i.Definition.washesItems);
            if (washer == null || !CanWash(dirty.Definition, washer.Definition))
                return InventoryResult.SemLimpeza;

            InventoryGrid grid = GetGrid(dirtyFrom);
            if (grid == null || !grid.TryGetEntry(dirty, out GridEntry entry))
                return InventoryResult.DestinoInvalido;

            // A limpa fica no mesmo lugar da suja.
            ItemInstance clean = new ItemInstance(_nextUid, dirty.Definition.washedItem, dirty.Count);
            grid.Remove(dirty);
            if (!grid.TryPlace(clean, entry.X, entry.Y, entry.Rotated))
            {
                grid.TryPlace(dirty, entry.X, entry.Y, entry.Rotated);
                return InventoryResult.SemEspaco;
            }
            _nextUid++;
            return TryTakeCount(washer.Uid, 1);
        }

        /// <summary>Este kit conserta esta arma?</summary>
        public static bool CanRepair(ItemDefinition kit, ItemDefinition weapon) =>
            kit != null && weapon != null && kit.IsRepairKit && weapon.HasDurability;

        /// <summary>Gasta 1 kit e devolve parte do estado da arma. Sem weaponUid: a da mão ou, se ela está nova, a mais gasta.</summary>
        public InventoryResult TryRepair(int kitUid, int weaponUid = 0)
        {
            ItemInstance kit = Find(kitUid);
            if (kit == null)
                return InventoryResult.ItemNaoEncontrado;
            ItemInstance weapon = weaponUid != 0 ? Find(weaponUid) : HeldItem;
            if (weaponUid == 0 && (weapon == null || weapon.Wear <= 0f))
            {
                foreach (ItemInstance item in AllItems())
                {
                    if (weapon == null || item.Wear > weapon.Wear)
                        weapon = item;
                }
            }
            if (weapon == null || weapon.Wear <= 0f || !CanRepair(kit.Definition, weapon.Definition))
                return InventoryResult.NadaParaConsertar;
            weapon.Wear = Mathf.Max(0f, weapon.Wear - kit.Definition.repairsWeapon);
            return TryTakeCount(kitUid, 1);
        }

        /// <summary>Gasta 1 unidade de um consumível. Quem chama aplica o efeito (comer/beber/curar).</summary>
        public InventoryResult TryConsume(int uid, out ItemDefinition consumed)
        {
            consumed = null;
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            if (!item.Definition.IsConsumable)
                return InventoryResult.NaoConsumivel;

            consumed = item.Definition;
            item.Count--;
            if (item.Count <= 0)
                RemoveFromContainer(item, from);
            return InventoryResult.Ok;
        }

        /// <summary>Enche o pente da arma na mão com a munição guardada (ou só destrava, se travou). Devolve quantas balas entraram.</summary>
        public int ReloadHeld()
        {
            if (HeldItem == null || !HeldItem.Definition.IsFirearm)
                return 0;
            if (HeldItem.Jammed)
            {
                HeldItem.Jammed = false;
                return 0;
            }

            ItemDefinition ammo = HeldItem.Definition.ammo;
            List<ItemInstance> stacks = AllItems().FindAll(i => i.Definition == ammo);
            stacks.Sort((a, b) => a.Count.CompareTo(b.Count)); // gasta primeiro as pilhas menores, para liberar espaço
            int before = HeldItem.Loaded;
            foreach (ItemInstance stack in stacks)
            {
                int moved = Mathf.Min(HeldItem.Definition.firearm.magazineSize - HeldItem.Loaded, stack.Count);
                if (moved <= 0)
                    break;
                TryTakeCount(stack.Uid, moved);
                HeldItem.Loaded += moved;
            }
            return HeldItem.Loaded - before;
        }

        /// <summary>Tira o item do inventário (some). No Sistema 4 vai cair no chão em vez de sumir.</summary>
        public InventoryResult Discard(int uid)
        {
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            RemoveFromContainer(item, from);
            return InventoryResult.Ok;
        }

        /// <summary>
        /// Põe a arma na mão; a que já estava lá troca de lugar com ela.
        /// Se ela já está na mão, guarda na mochila ou nos bolsos (onde couber).
        /// </summary>
        public InventoryResult ToggleHold(int uid)
        {
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            if (!item.Definition.IsWeapon)
                return InventoryResult.NaoEArma;

            if (from == ContainerId.Hand)
            {
                if (!TryStore(item))
                    return InventoryResult.SemEspacoParaArma;
                HeldItem = null;
                return InventoryResult.Ok;
            }

            InventoryGrid fromGrid = GetGrid(from);
            if (fromGrid == null || !fromGrid.TryGetEntry(item, out GridEntry entry))
                return InventoryResult.DestinoInvalido;
            fromGrid.Remove(item);
            if (HeldItem != null && !fromGrid.TryPlace(HeldItem, entry.X, entry.Y, entry.Rotated) && !TryStore(HeldItem))
            {
                fromGrid.TryPlace(item, entry.X, entry.Y, entry.Rotated);
                return InventoryResult.SemEspacoParaArma;
            }
            HeldItem = item;
            return InventoryResult.Ok;
        }

        /// <summary>Guarda no primeiro espaço livre: mochila, depois bolsos.</summary>
        private bool TryStore(ItemInstance item) =>
            (BackpackGrid != null && BackpackGrid.TryAutoPlace(item)) || Pockets.TryAutoPlace(item);

        /// <summary>Tira a roupa e guarda na mochila ou nos bolsos (onde couber).</summary>
        public InventoryResult TryUndress(int uid)
        {
            ItemInstance item = Find(uid, out ContainerId from);
            if (item == null)
                return InventoryResult.ItemNaoEncontrado;
            if (from != ContainerId.Clothing)
                return InventoryResult.Ok;

            if (!TryStore(item))
                return InventoryResult.SemEspaco;
            _clothing[(int)item.Definition.clothingSlot] = null;
            return InventoryResult.Ok;
        }

        /// <summary>Todas as pilhas (inclusive a mochila, o que tem dentro, as roupas e a arma na mão), para largar tudo ao morrer.</summary>
        public List<ItemInstance> AllItems()
        {
            List<ItemInstance> list = new List<ItemInstance>();
            if (Backpack != null)
                list.Add(Backpack);
            if (HeldItem != null)
                list.Add(HeldItem);
            foreach (ItemInstance c in _clothing)
            {
                if (c != null)
                    list.Add(c);
            }
            foreach (InventoryGrid grid in Grids())
            {
                foreach (GridEntry e in grid.Entries)
                    list.Add(e.Item);
            }
            return list;
        }

        public void Clear()
        {
            HeldItem = null;
            Backpack = null;
            System.Array.Clear(_clothing, 0, _clothing.Length);
            System.Array.Clear(_hotbar, 0, _hotbar.Length);
            foreach (GridEntry e in new List<GridEntry>(Pockets.Entries))
                Pockets.Remove(e.Item);
        }

        // ------------------------------------------------------------------ Foto (rede / salvamento)

        public InventorySnapshot ToSnapshot()
        {
            List<InventoryItemData> list = new List<InventoryItemData>();
            if (Backpack != null)
                list.Add(ToData(Backpack, ContainerId.BackpackSlot, 0, 0, false));
            if (HeldItem != null)
                list.Add(ToData(HeldItem, ContainerId.Hand, 0, 0, false));
            foreach (ItemInstance c in _clothing)
            {
                if (c != null)
                    list.Add(ToData(c, ContainerId.Clothing, (int)c.Definition.clothingSlot, 0, false));
            }
            foreach (GridEntry e in Pockets.Entries)
                list.Add(ToData(e.Item, ContainerId.Pockets, e.X, e.Y, e.Rotated));
            if (BackpackGrid != null)
            {
                foreach (GridEntry e in BackpackGrid.Entries)
                    list.Add(ToData(e.Item, ContainerId.Backpack, e.X, e.Y, e.Rotated));
            }
            HotbarSlotData[] hotbar = new HotbarSlotData[MaxHotbarSlots];
            for (int i = 0; i < hotbar.Length; i++)
                hotbar[i] = new HotbarSlotData { ItemId = _hotbar[i].Definition != null ? _hotbar[i].Definition.id : string.Empty, Uid = _hotbar[i].Uid };
            return new InventorySnapshot { Items = list.ToArray(), HeldUid = HeldUid, Hotbar = hotbar };
        }

        /// <summary>Recria o inventário a partir de uma foto (o cliente faz isso ao receber do servidor).</summary>
        public void Load(InventorySnapshot snapshot, ItemDatabase database)
        {
            Clear();
            if (snapshot.Items == null)
                return;

            int maxUid = 0;
            // A mochila (e as roupas) vêm primeiro, porque a grade da mochila precisa existir antes do que vai dentro.
            for (int pass = 0; pass < 2; pass++)
            {
                foreach (InventoryItemData d in snapshot.Items)
                {
                    bool isSlot = d.Container == ContainerId.BackpackSlot || d.Container == ContainerId.Clothing || d.Container == ContainerId.Hand;
                    if (isSlot != (pass == 0))
                        continue;

                    ItemDefinition def = database != null ? database.Get(d.ItemId) : null;
                    if (def == null)
                    {
                        Debug.LogWarning($"[Inventário] Item desconhecido '{d.ItemId}' (falta no ItemDatabase?).");
                        continue;
                    }

                    ItemInstance item = new ItemInstance(d.Uid, def, d.Count) { Loaded = def.IsFirearm ? Mathf.Clamp(d.Loaded, 0, def.firearm.magazineSize) : 0, Wear = def.HasDurability ? Mathf.Clamp01(d.Wear) : 0f, Jammed = d.Jammed };
                    maxUid = Mathf.Max(maxUid, d.Uid);
                    if (d.Container == ContainerId.BackpackSlot)
                        Backpack = item;
                    else if (d.Container == ContainerId.Hand)
                        HeldItem = item;
                    else if (d.Container == ContainerId.Clothing)
                    {
                        if (def.IsClothing && IsValidSlot(def.clothingSlot))
                            _clothing[(int)def.clothingSlot] = item;
                    }
                    else
                        GetGrid(d.Container)?.TryPlace(item, d.X, d.Y, d.Rotated);
                }
            }
            _nextUid = maxUid + 1;
            // Saves antigos: a arma na mão ainda estava guardada na grade.
            if (HeldItem == null && snapshot.HeldUid != 0)
                ToggleHold(snapshot.HeldUid);

            for (int i = 0; snapshot.Hotbar != null && database != null && i < Mathf.Min(snapshot.Hotbar.Length, MaxHotbarSlots); i++)
            {
                HotbarSlotData h = snapshot.Hotbar[i];
                if (!string.IsNullOrEmpty(h.ItemId))
                    _hotbar[i] = new HotbarLink { Definition = database.Get(h.ItemId), Uid = h.Uid };
            }
        }

        // ------------------------------------------------------------------ Interno

        private InventoryResult EquipBackpack(ItemInstance item, ContainerId from)
        {
            if (!item.Definition.IsBackpack)
                return InventoryResult.NaoEMochila;
            if (from == ContainerId.BackpackSlot)
                return InventoryResult.Ok;

            ItemInstance old = Backpack;
            if (old != null && old.HasContents)
                return InventoryResult.MochilaNaoVazia;

            InventoryGrid fromGrid = GetGrid(from);
            fromGrid.TryGetEntry(item, out GridEntry entry);
            fromGrid.Remove(item);

            if (old != null)
            {
                // A mochila antiga (vazia) vai para onde a nova estava, ou para qualquer espaço livre.
                bool placed = fromGrid.TryPlace(old, entry.X, entry.Y, entry.Rotated) || fromGrid.TryAutoPlace(old);
                if (!placed)
                {
                    fromGrid.TryPlace(item, entry.X, entry.Y, entry.Rotated);
                    return InventoryResult.SemEspaco;
                }
            }

            Backpack = item;
            return InventoryResult.Ok;
        }

        private InventoryResult EquipClothing(ItemInstance item, ContainerId from, int slotIndex)
        {
            ItemDefinition def = item.Definition;
            if (!def.IsClothing || !IsValidSlot(def.clothingSlot) || (slotIndex != 0 && slotIndex != (int)def.clothingSlot))
                return InventoryResult.NaoERoupa;
            if (from == ContainerId.Clothing)
                return InventoryResult.Ok;

            int slot = (int)def.clothingSlot;
            ItemInstance old = _clothing[slot];
            InventoryGrid fromGrid = GetGrid(from);
            if (fromGrid == null)
                return InventoryResult.DestinoInvalido;
            fromGrid.TryGetEntry(item, out GridEntry entry);
            fromGrid.Remove(item);

            if (old != null)
            {
                // A roupa antiga vai para onde a nova estava, ou para qualquer espaço livre.
                bool placed = fromGrid.TryPlace(old, entry.X, entry.Y, entry.Rotated) || fromGrid.TryAutoPlace(old);
                if (!placed)
                {
                    fromGrid.TryPlace(item, entry.X, entry.Y, entry.Rotated);
                    return InventoryResult.SemEspaco;
                }
            }

            _clothing[slot] = item;
            return InventoryResult.Ok;
        }

        private void RemoveFromContainer(ItemInstance item, ContainerId from)
        {
            if (from == ContainerId.Hand)
            {
                HeldItem = null;
            }
            else if (from == ContainerId.BackpackSlot)
            {
                if (Backpack == item)
                    Backpack = null;
            }
            else if (from == ContainerId.Clothing)
            {
                for (int i = 0; i < _clothing.Length; i++)
                {
                    if (_clothing[i] == item)
                        _clothing[i] = null;
                }
            }
            else
            {
                GetGrid(from)?.Remove(item);
            }
        }

        /// <summary>Grades onde itens ficam, na ordem de preferência para guardar (mochila, depois bolsos).</summary>
        private IEnumerable<InventoryGrid> Grids()
        {
            if (BackpackGrid != null)
                yield return BackpackGrid;
            yield return Pockets;
        }

        private static InventoryItemData ToData(ItemInstance item, ContainerId container, int x, int y, bool rotated)
        {
            return new InventoryItemData
            {
                Uid = item.Uid,
                ItemId = item.Definition.id,
                Count = item.Count,
                Loaded = item.Loaded,
                Wear = item.Wear,
                Jammed = item.Jammed,
                Container = container,
                X = (byte)x,
                Y = (byte)y,
                Rotated = rotated,
            };
        }
    }
}
