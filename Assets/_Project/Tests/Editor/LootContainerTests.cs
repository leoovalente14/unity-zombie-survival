using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes do armário com busca (itens escondidos sendo identificados) e das transferências com o inventário.</summary>
    public sealed class LootContainerTests
    {
        private ItemDefinition _lata;   // 1x1
        private ItemDefinition _rifle;  // 4x2
        private ItemDefinition _pedra;  // 1x1, pilha 10, 1.5 kg
        private ItemDefinition _mochila; // 2x2, grade 4x3

        private static readonly SearchTiming Timing = new SearchTiming { baseSeconds = 1f, secondsPerCell = 0.5f, maxSeconds = 10f };

        private static ItemDefinition Def(string id, int w, int h, float kg, int stack = 1)
        {
            ItemDefinition d = ScriptableObject.CreateInstance<ItemDefinition>();
            d.id = id;
            d.displayName = id;
            d.width = w;
            d.height = h;
            d.weight = kg;
            d.maxStack = stack;
            return d;
        }

        [SetUp]
        public void SetUp()
        {
            _lata = Def("lata", 1, 1, 0.4f);
            _rifle = Def("rifle", 4, 2, 4f);
            _pedra = Def("pedra", 1, 1, 1.5f, 10);
            _mochila = Def("mochila", 2, 2, 0.5f);
            _mochila.backpackWidth = 4;
            _mochila.backpackHeight = 3;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_lata);
            Object.DestroyImmediate(_rifle);
            Object.DestroyImmediate(_pedra);
            Object.DestroyImmediate(_mochila);
        }

        // ------------------------------------------------------------------ Busca

        [Test]
        public void TempoDeBuscaCresceComOTamanho()
        {
            Assert.AreEqual(1.5f, Timing.For(_lata), 0.001f);   // 1 + 0,5 x 1 célula
            Assert.AreEqual(5f, Timing.For(_rifle), 0.001f);    // 1 + 0,5 x 8 células
            SearchTiming curto = new SearchTiming { baseSeconds = 1f, secondsPerCell = 0.5f, maxSeconds = 2f };
            Assert.AreEqual(2f, curto.For(_rifle), 0.001f, "respeita o máximo");
        }

        [Test]
        public void ItensComecamEscondidosENaoPodemSerPegos()
        {
            LootContainerModel c = new LootContainerModel(5, 4, Timing);
            Assert.AreEqual(1, c.AddAuto(_lata, 1, hidden: true));
            int uid = c.Grid.Entries[0].Item.Uid;

            Assert.IsTrue(c.IsHidden(uid));
            Assert.AreEqual(InventoryResult.NaoIdentificado, c.CanTake(uid));
            Assert.AreEqual(InventoryResult.NaoIdentificado, c.Remove(uid, 1));
            Assert.AreEqual(1, c.Grid.Entries.Count, "item escondido continua lá");
        }

        [Test]
        public void BuscaSoAndaComAlguemOlhando()
        {
            LootContainerModel c = new LootContainerModel(5, 4, Timing);
            c.AddAuto(_lata, 1, hidden: true);
            int uid = c.Grid.Entries[0].Item.Uid;

            c.Tick(10f, searching: false);
            Assert.IsTrue(c.IsHidden(uid), "ninguém olhando: não identifica");

            Assert.IsTrue(c.Tick(0.1f, searching: true), "começou a procurar");
            Assert.AreEqual(uid, c.SearchingUid);
            Assert.IsTrue(c.IsHidden(uid));

            c.Tick(1.5f, searching: true);
            Assert.IsFalse(c.IsHidden(uid));
            Assert.AreEqual(InventoryResult.Ok, c.CanTake(uid));
            Assert.AreEqual(0, c.SearchingUid, "nada mais para procurar");
        }

        [Test]
        public void IdentificaNaOrdemDeLeituraUmPorVez()
        {
            LootContainerModel c = new LootContainerModel(5, 4, Timing);
            c.AddAuto(_rifle, 1, hidden: true); // (0,0) 4x2 -> 5 s
            c.AddAuto(_lata, 1, hidden: true);  // (4,0) -> 1,5 s
            c.AddAuto(_pedra, 3, hidden: true); // (4,1) -> 1,5 s
            int rifle = c.Grid.Entries[0].Item.Uid, lata = c.Grid.Entries[1].Item.Uid, pedra = c.Grid.Entries[2].Item.Uid;

            c.Tick(4.9f, true);
            Assert.AreEqual(rifle, c.SearchingUid);
            Assert.AreEqual(3, c.HiddenCount);

            c.Tick(0.2f, true); // rifle pronto, sobra 0,1 s para a lata
            Assert.IsFalse(c.IsHidden(rifle));
            Assert.AreEqual(lata, c.SearchingUid);
            Assert.AreEqual(0.1f, c.SearchElapsed, 0.001f);

            c.Tick(10f, true); // quadro enorme: identifica o resto
            Assert.IsFalse(c.IsHidden(lata));
            Assert.IsFalse(c.IsHidden(pedra));
            Assert.AreEqual(0, c.HiddenCount);
        }

        [Test]
        public void FotoNaoEntregaItemEscondido()
        {
            LootContainerModel c = new LootContainerModel(5, 4, Timing);
            c.AddAuto(_rifle, 1, hidden: true);
            c.AddAuto(_lata, 1, hidden: false);

            LootSnapshot s = c.ToSnapshot(LootSourceKind.Container, "Armário");
            Assert.AreEqual(2, s.Items.Length);
            LootItemData hidden = s.Items[0], visible = s.Items[1];
            Assert.IsTrue(hidden.Hidden);
            Assert.AreEqual(string.Empty, hidden.ItemId, "cliente não sabe o que é");
            Assert.AreEqual(4, hidden.W);
            Assert.AreEqual(2, hidden.H);
            Assert.IsFalse(visible.Hidden);
            Assert.AreEqual("lata", visible.ItemId);
            Assert.AreEqual(5, s.Width);
            Assert.AreEqual("Armário", s.Title);
        }

        [Test]
        public void PegarParteDaPilhaDeixaORestante()
        {
            LootContainerModel c = new LootContainerModel(5, 4, Timing);
            c.AddAuto(_pedra, 8, hidden: false);
            int uid = c.Grid.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.Ok, c.Remove(uid, 3));
            Assert.AreEqual(5, c.Find(uid).Count);
            Assert.AreEqual(InventoryResult.Ok, c.Remove(uid, 5));
            Assert.IsTrue(c.IsEmpty);
        }

        [Test]
        public void GuardarNoArmarioRespeitaEspacoEPilhas()
        {
            LootContainerModel c = new LootContainerModel(4, 2, Timing);
            Assert.IsNotNull(c.AddAt(_rifle, 1, 0, 0, false));
            Assert.IsNull(c.AddAt(_lata, 1, 0, 0, false), "em cima do rifle não cabe");

            LootContainerModel p = new LootContainerModel(3, 1, Timing);
            ItemInstance pilha = p.AddAt(_pedra, 7, 0, 0, false);
            Assert.AreEqual(3, p.AddToStack(pilha.Uid, _pedra, 5), "só cabem mais 3 (pilha de 10)");
            Assert.AreEqual(10, pilha.Count);
            Assert.AreEqual(0, p.AddToStack(pilha.Uid, _lata, 1), "itens diferentes não juntam");

            // Item visível não se junta com pilha escondida (entregaria o segredo).
            LootContainerModel e = new LootContainerModel(3, 1, Timing);
            e.AddAuto(_pedra, 2, hidden: true);
            e.AddAuto(_pedra, 2, hidden: false);
            Assert.AreEqual(2, e.Grid.Entries.Count);
        }

        [Test]
        public void ArrumarDentroDoArmario()
        {
            LootContainerModel c = new LootContainerModel(5, 4, Timing);
            c.AddAuto(_lata, 1, hidden: true);
            int uid = c.Grid.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.NaoIdentificado, c.Move(uid, 2, 2, false));
            c.Tick(5f, true);
            Assert.AreEqual(InventoryResult.Ok, c.Move(uid, 2, 2, false));
            Assert.AreEqual(c.Find(uid), c.Grid.ItemAt(2, 2));
        }

        // ------------------------------------------------------------------ Inventário recebendo de fora

        [Test]
        public void InventarioRecebeItemNumaPosicaoExata()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            Assert.AreEqual(1, inv.TryAddAt(_lata, 1, ContainerId.Pockets, 3, 1, false, 0f, out InventoryResult r));
            Assert.AreEqual(InventoryResult.Ok, r);
            Assert.AreEqual("lata", inv.Pockets.ItemAt(3, 1).Definition.id);

            Assert.AreEqual(0, inv.TryAddAt(_lata, 1, ContainerId.Pockets, 3, 1, false, 0f, out r));
            Assert.AreEqual(InventoryResult.SemEspaco, r);
            Assert.AreEqual(0, inv.TryAddAt(_lata, 1, ContainerId.Backpack, 0, 0, false, 0f, out r));
            Assert.AreEqual(InventoryResult.SemMochila, r);
        }

        [Test]
        public void InventarioRecebeMochilaNoEspacoDela()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            Assert.AreEqual(0, inv.TryAddAt(_lata, 1, ContainerId.BackpackSlot, 0, 0, false, 0f, out InventoryResult r));
            Assert.AreEqual(InventoryResult.NaoEMochila, r);
            Assert.AreEqual(1, inv.TryAddAt(_mochila, 1, ContainerId.BackpackSlot, 0, 0, false, 0f, out r));
            Assert.IsNotNull(inv.Backpack);
            Assert.AreEqual(0, inv.TryAddAt(_mochila, 1, ContainerId.BackpackSlot, 0, 0, false, 0f, out r), "já tem mochila");
        }

        [Test]
        public void InventarioRespeitaPesoAoReceber()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            // Limite 5 kg: cabem 3 pedras (4,5 kg).
            Assert.AreEqual(3, inv.TryAddAt(_pedra, 8, ContainerId.Pockets, 0, 0, false, 5f, out InventoryResult r));
            Assert.AreEqual(InventoryResult.PesadoDemais, r);
            Assert.AreEqual(0, inv.TryAddAt(_pedra, 1, ContainerId.Pockets, 1, 0, false, 5f, out r));
            Assert.AreEqual(InventoryResult.PesadoDemais, r);

            InventoryModel inv2 = new InventoryModel(6, 2);
            inv2.TryAdd(_pedra, 2);
            int uid = inv2.Pockets.Entries[0].Item.Uid;
            Assert.AreEqual(1, inv2.TryAddToStack(uid, _pedra, 4, 4.5f, out r), "3 kg + 1 pedra = 4,5 kg");
            Assert.AreEqual(3, inv2.Find(uid).Count);
        }

        [Test]
        public void TirarDoInventarioParaOArmario()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_pedra, 6);
            int uid = inv.Pockets.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.Ok, inv.TryTakeCount(uid, 2));
            Assert.AreEqual(4, inv.Find(uid).Count);
            Assert.AreEqual(InventoryResult.Ok, inv.TryTakeOut(uid, out ItemDefinition def, out int count));
            Assert.AreEqual(_pedra, def);
            Assert.AreEqual(4, count);
            Assert.IsNull(inv.Find(uid));

            // Mochila com coisas dentro não sai.
            InventoryModel inv2 = new InventoryModel(6, 2);
            inv2.TryAdd(_mochila, 1);
            inv2.TryAdd(_lata, 1);
            Assert.AreEqual(InventoryResult.MochilaNaoVazia, inv2.TryTakeOut(inv2.Backpack.Uid, out _, out _));
        }
    }
}
