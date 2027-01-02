using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using ZombieSurvival.Building;
using ZombieSurvival.Crafting;
using ZombieSurvival.Items;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes da construção (Sistema 19): encaixe, apoio, o que cai, save e os dados do projeto.</summary>
    public sealed class BuildingTests
    {
        private BuildingModel _b;

        [SetUp]
        public void SetUp() => _b = new BuildingModel();

        private static PieceKey Floor(int x, int y, int z) => new PieceKey(x, y, z, PieceSlot.Chao);
        private static PieceKey WallX(int x, int y, int z) => new PieceKey(x, y, z, PieceSlot.LadoX);
        private static PieceKey WallZ(int x, int y, int z) => new PieceKey(x, y, z, PieceSlot.LadoZ);

        private void Put(PieceKind kind, PieceKey key)
        {
            Assert.AreEqual(BuildResult.Ok, _b.Check(kind, key), $"{kind} {key}");
            _b.Set(key, new Piece { Kind = kind });
        }

        [Test]
        public void EnderecoEPecaCabemNumNumero()
        {
            foreach (PieceKey key in new[] { new PieceKey(-60, 6, 60, PieceSlot.PortaZ), Floor(0, 0, 0), WallX(5, 3, -7) })
                Assert.AreEqual(key, PieceKey.Unpack(key.Pack()));
            Piece p = Piece.Unpack(new Piece { Kind = PieceKind.Porta, Tier = PieceTier.Metal, Turn = 3, Open = true }.Pack());
            Assert.AreEqual((PieceKind.Porta, PieceTier.Metal, 3, true), (p.Kind, p.Tier, p.Turn, p.Open));
        }

        [Test]
        public void FundacaoSoEncostaEmFundacao()
        {
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Put(PieceKind.Fundacao, Floor(1, 0, 0));
            Assert.AreEqual(BuildResult.Ocupado, _b.Check(PieceKind.Fundacao, Floor(1, 0, 0)));
            Assert.AreEqual(BuildResult.SemLugar, _b.Check(PieceKind.Fundacao, Floor(3, 0, 0)));
            Assert.AreEqual(BuildResult.SemLugar, _b.Check(PieceKind.Fundacao, Floor(0, 1, 0)), "fundação não sobe");
            Assert.AreEqual(6, _b.Candidates(PieceKind.Fundacao).Count);
        }

        [Test]
        public void ParedePrecisaDeChaoOuParedeEmbaixo()
        {
            Assert.AreEqual(BuildResult.SemApoio, _b.Check(PieceKind.Parede, WallX(0, 0, 0)));
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Put(PieceKind.Parede, WallX(0, 0, 0));
            Put(PieceKind.Parede, WallX(1, 0, 0)); // o outro lado da mesma célula
            Put(PieceKind.Parede, WallX(0, 1, 0)); // em cima da primeira
            Assert.AreEqual(BuildResult.SemApoio, _b.Check(PieceKind.Parede, WallZ(0, 1, 0)));
            Assert.AreEqual(BuildResult.Ocupado, _b.Check(PieceKind.ParedeJanela, WallX(0, 0, 0)), "parede e janela disputam o mesmo lado");
        }

        [Test]
        public void PisoAvancaSoDuasCasas()
        {
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Assert.AreEqual(BuildResult.SemApoio, _b.Check(PieceKind.Piso, Floor(0, 1, 0)));
            Put(PieceKind.Parede, WallX(0, 0, 0));
            Put(PieceKind.Piso, Floor(0, 1, 0));
            Put(PieceKind.Piso, Floor(1, 1, 0));
            Put(PieceKind.Piso, Floor(2, 1, 0));
            Assert.AreEqual(BuildResult.SemApoio, _b.Check(PieceKind.Piso, Floor(3, 1, 0)));
        }

        [Test]
        public void EscadaPedeBuracoEmCima()
        {
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Put(PieceKind.Parede, WallX(0, 0, 0));
            PieceKey stairs = new PieceKey(0, 0, 0, PieceSlot.Interior);
            Put(PieceKind.Escada, stairs);
            Assert.AreEqual(BuildResult.Ocupado, _b.Check(PieceKind.Piso, Floor(0, 1, 0)));
            _b.Remove(stairs);
            Put(PieceKind.Piso, Floor(0, 1, 0));
            Assert.AreEqual(BuildResult.Ocupado, _b.Check(PieceKind.Escada, stairs));
        }

        [Test]
        public void PortaSoNoVao()
        {
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Put(PieceKind.Parede, WallX(0, 0, 0));
            Assert.AreEqual(BuildResult.SemApoio, _b.Check(PieceKind.Porta, new PieceKey(0, 0, 0, PieceSlot.PortaX)));
            Put(PieceKind.ParedePorta, WallZ(0, 0, 0));
            Assert.AreEqual(new PieceKey(0, 0, 0, PieceSlot.PortaZ), _b.Candidates(PieceKind.Porta).Single());
            Put(PieceKind.Porta, new PieceKey(0, 0, 0, PieceSlot.PortaZ));
        }

        [Test]
        public void TirarAFundacaoDerrubaSoOQueElaSegurava()
        {
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Put(PieceKind.Fundacao, Floor(1, 0, 0));
            Put(PieceKind.Parede, WallX(0, 0, 0)); // só da célula 0
            Put(PieceKind.Parede, WallX(1, 0, 0)); // entre as duas
            Put(PieceKind.Piso, Floor(0, 1, 0));
            _b.Remove(Floor(0, 0, 0));
            CollectionAssert.AreEquivalent(new[] { WallX(0, 0, 0) }, _b.Unsupported());
            _b.Remove(WallX(0, 0, 0));
            Assert.IsEmpty(_b.Unsupported(), "o piso ainda tem a parede do meio");
            _b.Remove(Floor(1, 0, 0));
            CollectionAssert.AreEquivalent(new[] { WallX(1, 0, 0), Floor(0, 1, 0) }, _b.Unsupported());
        }

        [Test]
        public void TetoServeDeAbrigo()
        {
            Put(PieceKind.Fundacao, Floor(0, 0, 0));
            Put(PieceKind.Parede, WallX(0, 0, 0));
            Put(PieceKind.Piso, Floor(0, 1, 0));
            Assert.IsTrue(_b.HasRoofOver(new Vector3(0.5f, 0.5f, 0.5f)));
            Assert.IsFalse(_b.HasRoofOver(new Vector3(0.5f, BuildingModel.Height + 0.5f, 0.5f)), "em cima do teto");
            Assert.IsFalse(_b.HasRoofOver(new Vector3(3f, 0.5f, 0f)), "do lado de fora");
        }

        [Test]
        public void EscadaCabeNaInclinacaoDoJogador()
        {
            CharacterController cc = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Jogador.prefab").GetComponent<CharacterController>();
            Assert.Less(Mathf.Atan2(BuildingModel.Height, BuildingModel.Cell) * Mathf.Rad2Deg, cc.slopeLimit);
        }

        [Test]
        public void DadosCompletos()
        {
            BuildingSettings s = AssetDatabase.LoadAssetAtPath<BuildingSettings>("Assets/_Project/Data/BuildingSettings.asset");
            Assert.AreEqual(7, s.costs.Count);
            Assert.AreEqual(21, s.models.Count);
            Assert.IsFalse(s.models.Contains(null), "falta modelo de peça");
            Assert.IsNotNull(s.buildingPrefab);
            Assert.IsTrue(s.wood != null && s.stone != null && s.metal != null && s.material != null);

            ItemDatabase db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Project/Data/ItemDatabase.asset");
            RecipeBook book = AssetDatabase.LoadAssetAtPath<RecipeBook>("Assets/_Project/Data/RecipeBook.asset");
            ItemDefinition[] furniture = db.Items.Where(i => i != null && i.places != null).ToArray();
            Assert.AreEqual(7, furniture.Length);
            foreach (ItemDefinition item in furniture)
            {
                Assert.AreEqual(item, item.places.GetComponent<Placeable>().Item, item.id);
                Assert.IsNotNull(item.places.GetComponent<BoxCollider>(), item.id);
                Assert.IsNotNull(book.Get(item.id), item.id + " sem receita");
            }
            Assert.IsTrue(db.Get("martelo").buildsBase && db.Get("martelo").IsWeapon, "o martelo vai para a mão");
            foreach (string icon in new[] { "fundacao", "parede", "vao", "janela", "piso", "escada", "porta", "melhorar", "demolir" })
                Assert.IsNotNull(Resources.Load<Sprite>("IconesTela/construir_" + icon), icon);
        }
    }
}
