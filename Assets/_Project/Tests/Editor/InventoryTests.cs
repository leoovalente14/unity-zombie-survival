using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Player;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos do inventário em grade, das mochilas e do peso (Sistema 3).</summary>
    public sealed class InventoryTests
    {
        private ItemDefinition _lata;     // 1x1
        private ItemDefinition _garrafa;  // 1x2
        private ItemDefinition _rifle;    // 4x2
        private ItemDefinition _pedra;    // 1x1, pilha 10, 1.5 kg
        private ItemDefinition _mochilaP; // 2x2, grade 4x3
        private ItemDefinition _mochilaG; // 3x4, grade 7x6
        private ItemDefinition _machado;  // arma
        private ItemDatabase _db;
        private InventorySettings _settings;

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
            _lata.food = 30f;
            _garrafa = Def("garrafa", 1, 2, 0.6f);
            _rifle = Def("rifle", 4, 2, 4f);
            _pedra = Def("pedra", 1, 1, 1.5f, 10);
            _mochilaP = Def("mochila_p", 2, 2, 0.5f);
            _mochilaP.backpackWidth = 4;
            _mochilaP.backpackHeight = 3;
            _mochilaG = Def("mochila_g", 3, 4, 1.5f);
            _mochilaG.backpackWidth = 7;
            _mochilaG.backpackHeight = 6;
            _machado = Def("machado", 1, 3, 2.5f);
            _machado.meleeDamage = 45f;

            _db = ScriptableObject.CreateInstance<ItemDatabase>();
            _db.SetItems(new[] { _lata, _garrafa, _rifle, _pedra, _mochilaP, _mochilaG, _machado });

            _settings = ScriptableObject.CreateInstance<InventorySettings>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in new Object[] { _lata, _garrafa, _rifle, _pedra, _mochilaP, _mochilaG, _machado, _db, _settings })
                Object.DestroyImmediate(o);
        }

        // ------------------------------------------------------------------ Grade

        [Test]
        public void ItemOcupaVariasCelulas()
        {
            InventoryGrid g = new InventoryGrid(5, 3);
            ItemInstance rifle = new ItemInstance(1, _rifle, 1);
            Assert.IsTrue(g.TryPlace(rifle, 0, 0, false));
            Assert.AreEqual(rifle, g.ItemAt(3, 1));
            Assert.IsNull(g.ItemAt(4, 0));
            Assert.IsFalse(g.CanPlace(_lata, 2, 1, false), "célula ocupada pelo rifle");
            Assert.IsTrue(g.CanPlace(_lata, 4, 0, false));
        }

        [Test]
        public void NaoPassaDaBorda()
        {
            InventoryGrid g = new InventoryGrid(5, 3);
            Assert.IsFalse(g.CanPlace(_rifle, 2, 0, false), "4 de largura a partir da coluna 2 sai da grade");
            Assert.IsFalse(g.CanPlace(_garrafa, 0, 2, false));
            Assert.IsFalse(g.CanPlace(_lata, -1, 0, false));
        }

        [Test]
        public void GirarTrocaLarguraEAltura()
        {
            InventoryGrid g = new InventoryGrid(2, 4);
            Assert.IsFalse(g.CanPlace(_rifle, 0, 0, false), "4x2 não cabe em 2 de largura");
            Assert.IsTrue(g.CanPlace(_rifle, 0, 0, true), "girado vira 2x4");
            Assert.AreEqual(new Vector2Int(2, 4), InventoryGrid.Footprint(_rifle, true));
        }

        [Test]
        public void ProcuraEspacoGiraSePrecisar()
        {
            InventoryGrid g = new InventoryGrid(2, 4);
            ItemInstance rifle = new ItemInstance(1, _rifle, 1);
            Assert.IsTrue(g.TryAutoPlace(rifle));
            Assert.IsTrue(g.TryGetEntry(rifle, out GridEntry e));
            Assert.IsTrue(e.Rotated);
        }

        // ------------------------------------------------------------------ Inventário

        [Test]
        public void AdicionarEmpilhaAntesDeOcuparNovaCelula()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            Assert.AreEqual(7, inv.TryAdd(_pedra, 7));
            Assert.AreEqual(6, inv.TryAdd(_pedra, 6));
            Assert.AreEqual(13, inv.CountOf(_pedra));
            Assert.AreEqual(2, inv.Pockets.Entries.Count, "10 + 3");
        }

        [Test]
        public void SemEspacoAdicionaSoOQueCabe()
        {
            InventoryModel inv = new InventoryModel(2, 1);
            Assert.AreEqual(2, inv.TryAdd(_lata, 5));
        }

        [Test]
        public void PesoMaximoLimitaOQueEntra()
        {
            InventoryModel inv = new InventoryModel(10, 10);
            // 10 kg de limite / 1,5 kg por pedra = 6 pedras.
            Assert.AreEqual(6, inv.TryAdd(_pedra, 20, maxWeight: 10f));
            Assert.AreEqual(9f, inv.TotalWeight, 0.001f);
        }

        [Test]
        public void MochilaEVestidaEAumentaOEspaco()
        {
            InventoryModel inv = new InventoryModel(2, 1);
            Assert.AreEqual(1, inv.TryAdd(_mochilaP, 1));
            Assert.AreEqual(_mochilaP, inv.Backpack.Definition);
            Assert.AreEqual(4, inv.BackpackGrid.Width);
            // 2 nos bolsos + 12 na mochila
            Assert.AreEqual(14, inv.TryAdd(_lata, 20));
        }

        [Test]
        public void MoverEGirar()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_garrafa, 1);
            int uid = inv.Pockets.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.Ok, inv.TryMove(uid, ContainerId.Pockets, 3, 3, true));
            inv.Pockets.TryGetEntry(inv.Find(uid), out GridEntry e);
            Assert.AreEqual(3, e.X);
            Assert.IsTrue(e.Rotated);
            Assert.AreEqual(InventoryResult.SemEspaco, inv.TryMove(uid, ContainerId.Pockets, 5, 3, true));
        }

        [Test]
        public void MoverParaMochila()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_mochilaP, 1);
            inv.TryAdd(_lata, 1);
            // A lata foi para a mochila (preferência); move para os bolsos e de volta.
            ItemInstance lata = inv.BackpackGrid.Entries[0].Item;
            Assert.AreEqual(InventoryResult.Ok, inv.TryMove(lata.Uid, ContainerId.Pockets, 0, 0, false));
            Assert.IsTrue(inv.BackpackGrid.IsEmpty);
            Assert.AreEqual(InventoryResult.Ok, inv.TryMove(lata.Uid, ContainerId.Backpack, 3, 2, false));
        }

        [Test]
        public void NaoTrocaMochilaComItensDentro()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_mochilaP, 1);
            inv.TryAdd(_lata, 1); // vai para dentro da mochila
            ItemInstance grande = new ItemInstance(99, _mochilaG, 1);
            inv.Pockets.TryPlace(grande, 0, 0, false);
            Assert.AreEqual(InventoryResult.MochilaNaoVazia, inv.TryMove(99, ContainerId.BackpackSlot, 0, 0, false));
            Assert.AreEqual(InventoryResult.MochilaNaoVazia, inv.TryMove(inv.Backpack.Uid, ContainerId.Pockets, 3, 0, false));
        }

        [Test]
        public void TrocarMochilaVaziaDevolveAAntigaParaOsBolsos()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_mochilaP, 1);
            int pequena = inv.Backpack.Uid;
            ItemInstance grande = new ItemInstance(99, _mochilaG, 1);
            inv.Pockets.TryPlace(grande, 0, 0, false);

            Assert.AreEqual(InventoryResult.Ok, inv.TryMove(99, ContainerId.BackpackSlot, 0, 0, false));
            Assert.AreEqual(_mochilaG, inv.Backpack.Definition);
            Assert.AreEqual(ContainerId.Pockets, FindContainer(inv, pequena));
        }

        [Test]
        public void MochilaNaoEntraNelaMesma()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_mochilaP, 1);
            Assert.AreEqual(InventoryResult.DestinoInvalido, inv.TryMove(inv.Backpack.Uid, ContainerId.Backpack, 0, 0, false));
        }

        [Test]
        public void JuntarPilhas()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            ItemInstance a = new ItemInstance(1, _pedra, 8);
            ItemInstance b = new ItemInstance(2, _pedra, 5);
            inv.Pockets.TryPlace(a, 0, 0, false);
            inv.Pockets.TryPlace(b, 1, 0, false);
            Assert.AreEqual(InventoryResult.Ok, inv.TryMerge(2, 1));
            Assert.AreEqual(10, a.Count);
            Assert.AreEqual(3, b.Count);
            Assert.AreEqual(InventoryResult.DestinoInvalido, inv.TryMerge(1, 1));
        }

        [Test]
        public void ComerGastaUmaUnidade()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_lata, 1);
            int uid = inv.Pockets.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.Ok, inv.TryConsume(uid, out ItemDefinition eaten));
            Assert.AreEqual(_lata, eaten);
            Assert.IsNull(inv.Find(uid));
            inv.TryAdd(_pedra, 1);
            Assert.AreEqual(InventoryResult.NaoConsumivel, inv.TryConsume(inv.Pockets.Entries[0].Item.Uid, out _));
        }

        [Test]
        public void SegurarArmaELargarTiraDaMao()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_machado, 1);
            int uid = inv.Pockets.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.Ok, inv.ToggleHold(uid));
            Assert.AreEqual(uid, inv.HeldUid);
            inv.Discard(uid);
            Assert.AreEqual(0, inv.HeldUid);
        }

        [Test]
        public void ArmaDeFogoVaiParaAMao()
        {
            ItemDefinition rifle = Def("rifle_teste", 4, 2, 4f);
            rifle.category = ItemCategory.Arma; // sem dano corpo a corpo
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(rifle, 1);
            inv.TryAdd(_lata, 1);
            int uid = inv.Pockets.Entries[0].Item.Uid;
            Assert.AreEqual(InventoryResult.Ok, inv.ToggleHold(uid));
            Assert.AreEqual(uid, inv.HeldUid);
            Assert.AreEqual(InventoryResult.NaoEArma, inv.ToggleHold(inv.Pockets.Entries[0].Item.Uid));
            Assert.AreEqual(uid, inv.HeldUid);
            Object.DestroyImmediate(rifle);
        }

        [Test]
        public void ArmaNaMaoNaoOcupaAGrade()
        {
            InventoryModel inv = new InventoryModel(1, 3);
            inv.TryAdd(_machado, 1);
            int uid = inv.Pockets.Entries[0].Item.Uid;
            float weight = inv.TotalWeight;
            Assert.AreEqual(InventoryResult.Ok, inv.ToggleHold(uid));
            Assert.IsTrue(inv.Pockets.IsEmpty);
            Assert.AreEqual(weight, inv.TotalWeight, 0.001f, "na mão continua pesando");

            inv.TryAdd(_lata, 3);
            Assert.AreEqual(InventoryResult.SemEspacoParaArma, inv.ToggleHold(uid), "não há onde guardar");
            Assert.AreEqual(uid, inv.HeldUid);
            inv.Discard(inv.Pockets.Entries[0].Item.Uid);
            inv.Discard(inv.Pockets.Entries[0].Item.Uid);
            inv.Discard(inv.Pockets.Entries[0].Item.Uid);
            Assert.AreEqual(InventoryResult.Ok, inv.TryMove(uid, ContainerId.Pockets, 0, 0, false));
            Assert.AreEqual(0, inv.HeldUid, "arrastar para a grade guarda");
        }

        [Test]
        public void TrocarDeArmaTrocaDeLugar()
        {
            InventoryModel inv = new InventoryModel(2, 3);
            inv.TryAdd(_machado, 2);
            int a = inv.Pockets.Entries[0].Item.Uid, b = inv.Pockets.Entries[1].Item.Uid;
            inv.ToggleHold(a);
            inv.TryAdd(_lata, 3); // só cabe de volta no lugar da outra
            Assert.AreEqual(InventoryResult.Ok, inv.ToggleHold(b));
            Assert.AreEqual(b, inv.HeldUid);
            Assert.IsNotNull(inv.Find(a, out ContainerId where));
            Assert.AreEqual(ContainerId.Pockets, where);
        }

        [Test]
        public void ArmaDeForaVaiParaAMaoComBolsosCheios()
        {
            InventoryModel inv = new InventoryModel(1, 1);
            inv.TryAdd(_lata, 1);
            Assert.AreEqual(InventoryResult.Ok, inv.TryAddToHand(_machado, 0f));
            Assert.AreEqual(InventoryResult.SemEspacoParaArma, inv.TryAddToHand(_machado, 0f), "a da mão não tem para onde ir");
            Assert.AreEqual(1, inv.CountOf(_machado));
            Assert.AreEqual(InventoryResult.NaoEArma, inv.TryAddToHand(_lata, 0f));

            InventoryModel other = new InventoryModel(1, 1);
            Assert.AreEqual(InventoryResult.PesadoDemais, other.TryAddToHand(_machado, 1f));
            Assert.AreEqual(1, other.TryAdd(_machado, 2), "ao pegar com E, vai para a mão livre e só uma");
            Assert.AreEqual(_machado, other.HeldItem.Definition);
        }

        [Test]
        public void SaveAntigoComArmaNaGradeVaiParaAMao()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.Load(new InventorySnapshot
            {
                HeldUid = 2,
                Items = new[] { new InventoryItemData { Uid = 2, ItemId = "machado", Count = 1, Container = ContainerId.Pockets } },
            }, _db);
            Assert.AreEqual(2, inv.HeldUid);
            Assert.IsTrue(inv.Pockets.IsEmpty);
        }

        [Test]
        public void OrganizarJuntaPilhasEPoeOsGrandesPrimeiro()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAddAt(_pedra, 7, ContainerId.Pockets, 5, 3, false, 0f, out _);
            inv.TryAddAt(_pedra, 5, ContainerId.Pockets, 0, 3, false, 0f, out _);
            inv.TryAddAt(_rifle, 1, ContainerId.Pockets, 1, 1, false, 0f, out _);
            float weight = inv.TotalWeight;
            inv.Sort();

            Assert.AreEqual(3, inv.Pockets.Entries.Count);
            Assert.AreEqual(_rifle, inv.Pockets.ItemAt(0, 0).Definition);
            Assert.AreEqual(12, inv.CountOf(_pedra));
            Assert.AreEqual(10, inv.Pockets.ItemAt(4, 0).Count, "a pilha cheia vem antes");
            Assert.AreEqual(weight, inv.TotalWeight, 0.001f);
        }

        [Test]
        public void OrganizarGradeCheiaNaoPerdeNada()
        {
            InventoryGrid g = new InventoryGrid(5, 4);
            ItemInstance[] items =
            {
                new ItemInstance(1, _rifle, 1), new ItemInstance(2, _rifle, 1), new ItemInstance(3, _garrafa, 1), new ItemInstance(4, _garrafa, 1),
            };
            Assert.IsTrue(g.TryPlace(items[0], 0, 0, false));
            Assert.IsTrue(g.TryPlace(items[1], 0, 2, false));
            Assert.IsTrue(g.TryPlace(items[2], 4, 0, false));
            Assert.IsTrue(g.TryPlace(items[3], 4, 2, false));
            g.Sort();
            Assert.AreEqual(4, g.Entries.Count);
            foreach (ItemInstance i in items)
                Assert.IsTrue(g.Contains(i));
        }

        [Test]
        public void FotoIdaEVoltaMantemTudo()
        {
            InventoryModel inv = new InventoryModel(6, 2);
            inv.TryAdd(_mochilaG, 1);
            inv.TryAdd(_rifle, 1);
            inv.TryAdd(_pedra, 13);
            inv.TryAdd(_machado, 1);
            int machado = inv.AllItems().Find(i => i.Definition == _machado).Uid;
            Assert.AreEqual(InventoryResult.Ok, inv.ToggleHold(machado));

            InventorySnapshot snap = inv.ToSnapshot();
            InventoryModel copy = new InventoryModel(6, 2);
            copy.Load(snap, _db);

            Assert.AreEqual(inv.TotalWeight, copy.TotalWeight, 0.001f);
            Assert.AreEqual(13, copy.CountOf(_pedra));
            Assert.AreEqual(_mochilaG, copy.Backpack.Definition);
            Assert.AreEqual(inv.HeldUid, copy.HeldUid);
            // Novos itens não repetem números.
            copy.TryAdd(_lata, 1);
            Assert.AreEqual(0, CountDuplicateUids(copy));
        }

        // ------------------------------------------------------------------ Hotbar

        [Test]
        public void HotbarApontaParaOItemSemTirarDoLugar()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_machado, 1);
            inv.TryAdd(_pedra, 1);
            int machado = inv.Pockets.Entries[0].Item.Uid, pedra = inv.Pockets.Entries[1].Item.Uid;

            Assert.AreEqual(InventoryResult.Ok, inv.SetHotbar(0, machado));
            Assert.IsNotNull(inv.Find(machado, out ContainerId where));
            Assert.AreEqual(ContainerId.Pockets, where);
            inv.ToggleHold(machado);
            Assert.AreEqual(machado, inv.GetHotbarItem(0).Uid, "continua valendo com a arma na mão");

            Assert.AreEqual(InventoryResult.NaoVaiNaHotbar, inv.SetHotbar(1, pedra));
            Assert.AreEqual(InventoryResult.ItemNaoEncontrado, inv.SetHotbar(1, 999));
            Assert.AreEqual(InventoryResult.DestinoInvalido, inv.SetHotbar(3, machado), "sem cinto são só 3");
            Assert.AreEqual(InventoryResult.DestinoInvalido, inv.SetHotbar(-1, machado));
            Assert.AreEqual(InventoryResult.Ok, inv.SetHotbar(0, 0));
            Assert.IsNull(inv.GetHotbarItem(0));
        }

        [Test]
        public void HotbarTrocaDeEspaco()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_machado, 1);
            inv.TryAdd(_lata, 1);
            int machado = inv.Pockets.Entries[0].Item.Uid, lata = inv.Pockets.Entries[1].Item.Uid;
            inv.SetHotbar(0, machado);
            inv.SetHotbar(1, lata);
            inv.SetHotbar(1, machado);
            Assert.AreEqual(lata, inv.GetHotbarItem(0).Uid);
            Assert.AreEqual(machado, inv.GetHotbarItem(1).Uid);
            inv.SetHotbar(2, machado);
            Assert.IsNull(inv.GetHotbarItem(1), "o item fica num espaço só");
            inv.SetHotbar(2, machado);
            Assert.AreEqual(machado, inv.GetHotbarItem(2).Uid, "pôr no mesmo lugar não muda nada");
        }

        [Test]
        public void HotbarPassaParaOutroIgualQuandoAcaba()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.TryAdd(_lata, 3);
            int a = inv.Pockets.Entries[0].Item.Uid, b = inv.Pockets.Entries[1].Item.Uid, c = inv.Pockets.Entries[2].Item.Uid;
            inv.SetHotbar(0, a);
            inv.SetHotbar(1, b);
            inv.TryConsume(a, out _);
            Assert.AreEqual(c, inv.GetHotbarItem(0).Uid, "a que já está no outro espaço não conta");
            inv.TryConsume(c, out _);
            Assert.IsNull(inv.GetHotbarItem(0));
            Assert.AreEqual(_lata, inv.GetHotbarDefinition(0), "o espaço lembra do que era");
            inv.TryConsume(b, out _);
            inv.TryAdd(_lata, 2);
            Assert.IsNotNull(inv.GetHotbarItem(0), "achou outra: volta a valer");
            Assert.AreNotEqual(inv.GetHotbarItem(0), inv.GetHotbarItem(1));
        }

        [Test]
        public void CintoLiberaEspacosELembraOsAtalhos()
        {
            ItemDefinition cinto = Def("cinto", 2, 1, 0.4f);
            cinto.clothingSlot = ClothingSlot.Cintura;
            cinto.extraHotbarSlots = 3;
            _db.SetItems(new[] { _lata, _machado, cinto });
            try
            {
                InventoryModel inv = new InventoryModel(6, 4);
                Assert.AreEqual(3, inv.HotbarSlots);
                inv.TryAdd(cinto, 1);
                Assert.AreEqual(cinto, inv.GetClothing(ClothingSlot.Cintura).Definition);
                Assert.AreEqual(6, inv.HotbarSlots);
                inv.TryAdd(_lata, 1);
                int lata = inv.Pockets.Entries[0].Item.Uid, uid = inv.GetClothing(ClothingSlot.Cintura).Uid;
                Assert.AreEqual(InventoryResult.Ok, inv.SetHotbar(5, lata));

                // O cinto e os atalhos sobrevivem à rede e ao save (JSON).
                InventoryModel copy = new InventoryModel(6, 4);
                copy.Load(JsonUtility.FromJson<InventorySnapshot>(JsonUtility.ToJson(inv.ToSnapshot())), _db);
                Assert.AreEqual(6, copy.HotbarSlots);
                Assert.AreEqual(lata, copy.GetHotbarItem(5).Uid);

                inv.TryUndress(uid);
                Assert.AreEqual(3, inv.HotbarSlots);
                Assert.IsNull(inv.GetHotbarItem(5), "espaço bloqueado não funciona");
                inv.TryMove(uid, ContainerId.Clothing, 0, 0, false);
                Assert.AreEqual(lata, inv.GetHotbarItem(5).Uid, "vestiu de novo: o atalho volta");

                inv.TryUndress(uid);
                inv.SetHotbar(0, lata);
                inv.TryMove(uid, ContainerId.Clothing, 0, 0, false);
                Assert.IsNull(inv.GetHotbarDefinition(5), "o item não fica em dois espaços");
                cinto.extraHotbarSlots = 20;
                Assert.AreEqual(InventoryModel.MaxHotbarSlots, inv.HotbarSlots);
                inv.Clear();
                Assert.IsNull(inv.GetHotbarDefinition(0));
            }
            finally
            {
                Object.DestroyImmediate(cinto);
            }
        }

        [Test]
        public void SaveAntigoSemHotbarCarrega()
        {
            InventoryModel inv = new InventoryModel(6, 4);
            inv.Load(new InventorySnapshot { Items = new InventoryItemData[0] }, _db);
            for (int i = 0; i < InventoryModel.MaxHotbarSlots; i++)
                Assert.IsNull(inv.GetHotbarDefinition(i));
        }

        // ------------------------------------------------------------------ Peso

        [Test]
        public void NiveisDePeso()
        {
            Assert.AreEqual(LoadLevel.Leve, CarryLogic.GetLevel(10f, _settings));
            Assert.AreEqual(LoadLevel.Pesado, CarryLogic.GetLevel(30f, _settings));
            Assert.AreEqual(LoadLevel.Sobrecarregado, CarryLogic.GetLevel(45f, _settings));
            CarryModifiers m = CarryLogic.GetModifiers(45f, _settings);
            Assert.IsFalse(m.CanRun);
            Assert.IsFalse(m.CanJump);
            Assert.Less(m.SpeedMultiplier, 1f);
        }

        [Test]
        public void PesoDeixaMaisLentoENaoCorre()
        {
            MovementSettings move = ScriptableObject.CreateInstance<MovementSettings>();
            try
            {
                MoveCommand cmd = new MoveCommand { Move = Vector2.up, Run = true };
                MotorState leve = new MotorState { Grounded = true };
                MotorState pesado = new MotorState { Grounded = true };
                for (int i = 0; i < 60; i++)
                {
                    MovementLogic.Step(ref leve, cmd, move, null, CarryModifiers.None, true, 1f / 30f);
                    MovementLogic.Step(ref pesado, cmd, move, null, CarryLogic.GetModifiers(45f, _settings), true, 1f / 30f);
                }
                Assert.IsTrue(leve.Running);
                Assert.IsFalse(pesado.Running);
                Assert.Less(new Vector2(pesado.Velocity.x, pesado.Velocity.z).magnitude, move.walkSpeed);
            }
            finally
            {
                Object.DestroyImmediate(move);
            }
        }

        [Test]
        public void PesoGastaMaisStamina()
        {
            StaminaSettings st = ScriptableObject.CreateInstance<StaminaSettings>();
            try
            {
                StaminaState a = StaminaLogic.Full(st);
                StaminaState b = StaminaLogic.Full(st);
                StaminaLogic.Tick(ref a, true, st, 1f);
                StaminaLogic.Tick(ref b, true, st, 1f, 1.5f);
                Assert.AreEqual(st.maxStamina - st.runCostPerSecond, a.Current, 0.001f);
                Assert.AreEqual(st.maxStamina - st.runCostPerSecond * 1.5f, b.Current, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(st);
            }
        }

        private static ContainerId FindContainer(InventoryModel inv, int uid)
        {
            inv.Find(uid, out ContainerId c);
            return c;
        }

        private static int CountDuplicateUids(InventoryModel inv)
        {
            System.Collections.Generic.HashSet<int> seen = new System.Collections.Generic.HashSet<int>();
            int duplicates = 0;
            foreach (ItemInstance i in inv.AllItems())
            {
                if (!seen.Add(i.Uid))
                    duplicates++;
            }
            return duplicates;
        }
    }
}
