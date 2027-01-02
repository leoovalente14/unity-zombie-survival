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
        public void PortaAbreParaLongeDeQuemUsa([Values(PieceSlot.PortaX, PieceSlot.PortaZ)] PieceSlot slot, [Values(-1f, 1f)] float side)
        {
            PieceKey door = new PieceKey(0, 0, 0, slot);
            BuildingModel.LocalPose(door, 0, out Vector3 position, out Quaternion rotation);
            Vector3 user = position + rotation * new Vector3(0f, 0f, side);
            float angle = BuildingModel.DoorTurnAwayFrom(door, user) == 1 ? -90f : 90f;
            Vector3 tip = Quaternion.Inverse(rotation) * (rotation * Quaternion.Euler(0f, angle, 0f) * -PieceShapes.Hinge); // da dobradiça para o meio da porta
            Assert.Less(tip.z * side, 0f);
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

        /// <summary>O que se vê tem de estar onde se bate: cada modelo ocupa o mesmo lugar que os colisores da peça.</summary>
        [Test]
        public void ModeloFicaNoLugarDaColisao()
        {
            BuildingSettings s = AssetDatabase.LoadAssetAtPath<BuildingSettings>("Assets/_Project/Data/BuildingSettings.asset");
            System.Collections.Generic.List<string> wrong = new System.Collections.Generic.List<string>();
            foreach (PieceKind kind in System.Enum.GetValues(typeof(PieceKind)))
            {
                GameObject shape = new GameObject("Colisao");
                PieceShapes.AddColliders(shape, kind);
                Bounds solid = BoundsOf(shape.GetComponentsInChildren<BoxCollider>().SelectMany(b => Corners(new Bounds(b.center, b.size)).Select(b.transform.TransformPoint)));
                Object.DestroyImmediate(shape);
                foreach (PieceTier tier in System.Enum.GetValues(typeof(PieceTier)))
                {
                    GameObject visual = Object.Instantiate(s.ModelOf(kind, tier));
                    Vector3[] points = visual.GetComponentsInChildren<MeshFilter>().SelectMany(m => m.sharedMesh.vertices.Select(m.transform.TransformPoint)).ToArray();
                    Object.DestroyImmediate(visual);
                    Bounds seen = BoundsOf(points);
                    string where = $"{kind}_{tier}: modelo {seen.min:F2} a {seen.max:F2}, colisão {solid.min:F2} a {solid.max:F2}";
                    // Largura e fundo valem para todas; a altura da fundação some no chão e a rampa é lisa.
                    if (Mathf.Abs(seen.center.x - solid.center.x) > 0.1f || Mathf.Abs(seen.center.z - solid.center.z) > 0.1f
                        || Mathf.Abs(seen.size.x - solid.size.x) > 0.25f || Mathf.Abs(seen.size.z - solid.size.z) > 0.35f || Mathf.Abs(seen.max.y - solid.max.y) > 0.15f)
                        wrong.Add(where);
                    if (kind == PieceKind.Escada && points.Where(p => p.y > BuildingModel.Height * 0.8f).Average(p => p.z) < 0.5f)
                        wrong.Add("sobe para o lado errado: " + where);
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private static System.Collections.Generic.IEnumerable<Vector3> Corners(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
        }

        private static Bounds BoundsOf(System.Collections.Generic.IEnumerable<Vector3> points)
        {
            Bounds b = new Bounds(points.First(), Vector3.zero);
            foreach (Vector3 p in points)
                b.Encapsulate(p);
            return b;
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
