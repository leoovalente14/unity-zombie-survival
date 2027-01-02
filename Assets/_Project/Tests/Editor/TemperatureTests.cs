using NUnit.Framework;
using UnityEngine;
using ZombieSurvival.Items;
using ZombieSurvival.Temperature;
using ZombieSurvival.Vitals;

namespace ZombieSurvival.Tests
{
    /// <summary>Testes automáticos da temperatura e das roupas (Sistema 10).</summary>
    public sealed class TemperatureTests
    {
        private TemperatureSettings _s;

        [SetUp]
        public void SetUp()
        {
            _s = ScriptableObject.CreateInstance<TemperatureSettings>();
            _s.airMin = 4f;
            _s.airMax = 24f;
            _s.coldestHour = 5f;
            _s.hottestHour = 15f;
            _s.comfortMin = 15f;
            _s.comfortMax = 28f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_s);

        private static TemperatureInputs Air(float air) => new TemperatureInputs { Air = air };

        // ------------------------------------------------------------------ Ar pelo horário

        [Test]
        public void ArMaisFrioDeMadrugadaEMaisQuenteATarde()
        {
            Assert.AreEqual(4f, TemperatureLogic.AirAt(5f, _s), 0.001f);
            Assert.AreEqual(24f, TemperatureLogic.AirAt(15f, _s), 0.001f);
            Assert.AreEqual(14f, TemperatureLogic.AirAt(10f, _s), 0.001f, "meio do caminho entre 5h e 15h");
            Assert.Less(TemperatureLogic.AirAt(23f, _s), TemperatureLogic.AirAt(19f, _s), "esfria durante a noite");
            Assert.Less(TemperatureLogic.AirAt(2f, _s), TemperatureLogic.AirAt(23f, _s));
        }

        [Test]
        public void ArNaoPulaNaViradaDaMeiaNoite()
        {
            Assert.AreEqual(TemperatureLogic.AirAt(23.999f, _s), TemperatureLogic.AirAt(0f, _s), 0.01f);
        }

        // ------------------------------------------------------------------ Sensação térmica

        [Test]
        public void RoupasEsquentamNoFrioMasNaoPassamDoConforto()
        {
            TemperatureInputs i = Air(5f);
            Assert.AreEqual(5f, TemperatureLogic.Felt(i, 0f, _s), 0.001f);
            i.Insulation = 8f;
            Assert.AreEqual(13f, TemperatureLogic.Felt(i, 0f, _s), 0.001f);
            i.Insulation = 40f;
            Assert.AreEqual(_s.ComfortMid, TemperatureLogic.Felt(i, 0f, _s), 0.001f, "roupa demais no frio não esquenta além do meio do conforto");
        }

        [Test]
        public void RoupasEsquentamPoucoNoCalor()
        {
            TemperatureInputs i = Air(30f);
            i.Insulation = 8f;
            Assert.AreEqual(30f + 8f * _s.clothingHeatFactor, TemperatureLogic.Felt(i, 0f, _s), 0.001f);
        }

        [Test]
        public void AbrigoProtegeDoFrioEDoSol()
        {
            TemperatureInputs frio = Air(5f);
            frio.Sheltered = true;
            Assert.AreEqual(5f + _s.shelterBonus, TemperatureLogic.Felt(frio, 0f, _s), 0.001f);

            TemperatureInputs calor = Air(40f);
            calor.Sheltered = true;
            Assert.AreEqual(40f - _s.shelterBonus, TemperatureLogic.Felt(calor, 0f, _s), 0.001f);

            TemperatureInputs ameno = Air(20f);
            ameno.Sheltered = true;
            Assert.AreEqual(_s.ComfortMid, TemperatureLogic.Felt(ameno, 0f, _s), 0.001f, "abrigo não passa do meio do conforto");
        }

        [Test]
        public void MolhadoDaMaisFrioEReduzARoupa()
        {
            TemperatureInputs i = Air(10f);
            i.Insulation = 4f;
            float seco = TemperatureLogic.Felt(i, 0f, _s);
            float molhado = TemperatureLogic.Felt(i, 1f, _s);
            Assert.AreEqual(14f, seco, 0.001f);
            Assert.AreEqual(10f - _s.wetPenalty + 4f * _s.wetClothingEfficiency, molhado, 0.001f);
        }

        [Test]
        public void FogueiraECorridaEsquentam()
        {
            TemperatureInputs i = Air(5f);
            i.Heat = 10f;
            i.Running = true;
            Assert.AreEqual(5f + 10f + _s.runningBonus, TemperatureLogic.Felt(i, 0f, _s), 0.001f);
        }

        [Test]
        public void FogueiraEsquentaMaisPerto()
        {
            GameObject go = new GameObject("Fogueira");
            try
            {
                HeatSource h = go.AddComponent<HeatSource>();
                float perto = h.HeatAt(go.transform.position + Vector3.right * 1f);
                float longe = h.HeatAt(go.transform.position + Vector3.right * 4f);
                Assert.Greater(perto, longe);
                Assert.AreEqual(0f, h.HeatAt(go.transform.position + Vector3.right * 20f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ------------------------------------------------------------------ Corpo

        [Test]
        public void CorpoEsfriaNoFrioEVoltaAoNormalNoConforto()
        {
            TemperatureState st = TemperatureLogic.Normal(_s);
            TemperatureInputs frio = Air(5f); // 10 °C abaixo do conforto
            TemperatureLogic.Tick(ref st, frio, _s, 60f);
            Assert.AreEqual(37f - 10f * _s.coolingPerMinutePerDegree, st.Body, 0.001f);

            TemperatureInputs bom = Air(20f);
            for (int i = 0; i < 10; i++)
                TemperatureLogic.Tick(ref st, bom, _s, 60f);
            Assert.AreEqual(37f, st.Body, 0.001f, "volta ao normal e não passa");
        }

        [Test]
        public void CorpoEsquentaNoCalor()
        {
            TemperatureState st = TemperatureLogic.Normal(_s);
            TemperatureLogic.Tick(ref st, Air(38f), _s, 60f);
            Assert.AreEqual(37f + 10f * _s.heatingPerMinutePerDegree, st.Body, 0.001f);
        }

        [Test]
        public void CorpoFicaDentroDosLimites()
        {
            TemperatureState st = TemperatureLogic.Normal(_s);
            TemperatureLogic.Tick(ref st, Air(-200f), _s, 3600f);
            Assert.AreEqual(_s.bodyMin, st.Body, 0.001f);
            TemperatureLogic.Tick(ref st, Air(300f), _s, 36000f);
            Assert.AreEqual(_s.bodyMax, st.Body, 0.001f);
        }

        [Test]
        public void AguaMolhaEFogoSecaMaisRapido()
        {
            TemperatureState st = TemperatureLogic.Normal(_s);
            TemperatureInputs agua = Air(20f);
            agua.InWater = true;
            TemperatureLogic.Tick(ref st, agua, _s, 5f);
            Assert.AreEqual(1f, st.Wetness, 0.001f);

            TemperatureState semFogo = st, comFogo = st;
            TemperatureInputs fogo = Air(20f);
            fogo.Heat = 10f;
            TemperatureLogic.Tick(ref semFogo, Air(20f), _s, 30f);
            TemperatureLogic.Tick(ref comFogo, fogo, _s, 30f);
            Assert.Less(comFogo.Wetness, semFogo.Wetness);
            Assert.AreEqual(1f - 30f / (_s.dryMinutes * 60f), semFogo.Wetness, 0.001f);
        }

        // ------------------------------------------------------------------ Efeitos

        [Test]
        public void EstadosEEfeitos()
        {
            Assert.AreEqual(TemperatureStatus.Normal, TemperatureLogic.Status(37f, _s));
            Assert.AreEqual(TemperatureStatus.Frio, TemperatureLogic.Status(35.5f, _s));
            Assert.AreEqual(TemperatureStatus.Hipotermia, TemperatureLogic.Status(34f, _s));
            Assert.AreEqual(TemperatureStatus.Calor, TemperatureLogic.Status(38.2f, _s));
            Assert.AreEqual(TemperatureStatus.Insolacao, TemperatureLogic.Status(40f, _s));

            Assert.AreEqual(1f, TemperatureLogic.StaminaCostMultiplier(TemperatureStatus.Normal, _s));
            Assert.AreEqual(_s.coldStaminaCost, TemperatureLogic.StaminaCostMultiplier(TemperatureStatus.Frio, _s));
            Assert.AreEqual(_s.hotThirstMultiplier, TemperatureLogic.ThirstMultiplier(TemperatureStatus.Calor, _s));
            Assert.AreEqual(1f, TemperatureLogic.ThirstMultiplier(TemperatureStatus.Frio, _s));

            Assert.AreEqual(0f, TemperatureLogic.DamagePerSecond(36f, _s));
            Assert.AreEqual(_s.damagePerSecond + _s.extraDamagePerDegree, TemperatureLogic.DamagePerSecond(_s.hypothermiaBelow - 1f, _s), 0.001f);
            Assert.Greater(TemperatureLogic.DamagePerSecond(40f, _s), 0f);
        }

        [Test]
        public void CalorAumentaASede()
        {
            VitalsSettings v = ScriptableObject.CreateInstance<VitalsSettings>();
            try
            {
                VitalsState a = VitalsLogic.Full(v), b = VitalsLogic.Full(v);
                VitalsLogic.Tick(ref a, v, false, 60f);
                VitalsLogic.Tick(ref b, v, false, 60f, 2f);
                Assert.AreEqual(v.maxThirst - v.thirstPerMinute, a.Thirst, 0.001f);
                Assert.AreEqual(v.maxThirst - v.thirstPerMinute * 2f, b.Thirst, 0.001f);
                Assert.AreEqual(a.Hunger, b.Hunger, 0.001f, "fome não muda com o calor");
            }
            finally
            {
                Object.DestroyImmediate(v);
            }
        }

        // ------------------------------------------------------------------ Roupas no inventário

        private static ItemDefinition Clothing(string id, ClothingSlot slot, float warmth, int w = 2, int h = 2)
        {
            ItemDefinition d = ScriptableObject.CreateInstance<ItemDefinition>();
            d.id = id;
            d.displayName = id;
            d.width = w;
            d.height = h;
            d.weight = 1f;
            d.maxStack = 1;
            d.clothingSlot = slot;
            d.warmth = warmth;
            return d;
        }

        [Test]
        public void RoupaNovaEVestidaSeAParteDoCorpoEstaLivre()
        {
            ItemDefinition gorro = Clothing("gorro", ClothingSlot.Cabeca, 3f, 1, 1);
            ItemDefinition jaqueta = Clothing("jaqueta", ClothingSlot.Tronco, 7f);
            ItemDefinition casaco = Clothing("casaco", ClothingSlot.Tronco, 13f, 2, 3);
            try
            {
                InventoryModel inv = new InventoryModel(6, 3);
                inv.TryAdd(gorro, 1);
                inv.TryAdd(jaqueta, 1);
                inv.TryAdd(casaco, 1);
                Assert.AreEqual(gorro, inv.GetClothing(ClothingSlot.Cabeca)?.Definition);
                Assert.AreEqual(jaqueta, inv.GetClothing(ClothingSlot.Tronco)?.Definition);
                Assert.AreEqual(10f, inv.ClothingWarmth, 0.001f);
                Assert.AreEqual(3f, inv.TotalWeight, 0.001f, "roupa vestida conta no peso");

                // Trocar: o casaco (nos bolsos) vai para o tronco e a jaqueta volta para os bolsos.
                int casacoUid = FindUid(inv, casaco);
                Assert.AreEqual(InventoryResult.Ok, inv.TryMove(casacoUid, ContainerId.Clothing, (int)ClothingSlot.Tronco, 0, false));
                Assert.AreEqual(casaco, inv.GetClothing(ClothingSlot.Tronco).Definition);
                Assert.AreEqual(16f, inv.ClothingWarmth, 0.001f);
                inv.Find(FindUid(inv, jaqueta), out ContainerId c);
                Assert.AreEqual(ContainerId.Pockets, c);

                // Gorro não vai no tronco.
                Assert.AreEqual(InventoryResult.NaoERoupa, inv.TryMove(FindUid(inv, gorro), ContainerId.Clothing, (int)ClothingSlot.Tronco, 0, false));

                // Tirar a roupa guarda nos bolsos.
                Assert.AreEqual(InventoryResult.Ok, inv.TryUndress(casacoUid));
                Assert.IsNull(inv.GetClothing(ClothingSlot.Tronco));
                Assert.AreEqual(3f, inv.ClothingWarmth, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(gorro);
                Object.DestroyImmediate(jaqueta);
                Object.DestroyImmediate(casaco);
            }
        }

        [Test]
        public void RoupasVoltamDoSave([Values(ClothingSlot.Pernas, ClothingSlot.Maos, ClothingSlot.Pes)] ClothingSlot slot)
        {
            ItemDefinition calca = Clothing("calca", slot, 3f);
            ItemDatabase db = ScriptableObject.CreateInstance<ItemDatabase>();
            try
            {
                db.SetItems(new[] { calca });
                InventoryModel a = new InventoryModel(6, 2);
                a.TryAdd(calca, 1);
                InventorySnapshot snap = a.ToSnapshot();

                InventoryModel b = new InventoryModel(6, 2);
                b.Load(snap, db);
                Assert.AreEqual(calca, b.GetClothing(slot)?.Definition);
                Assert.AreEqual(1, b.AllItems().Count);
            }
            finally
            {
                Object.DestroyImmediate(calca);
                Object.DestroyImmediate(db);
            }
        }

        [Test]
        public void SoRoupaEntraNoEspacoDeRoupaVindoDoArmario()
        {
            ItemDefinition calca = Clothing("calca", ClothingSlot.Pernas, 3f);
            ItemDefinition pedra = ScriptableObject.CreateInstance<ItemDefinition>();
            pedra.id = "pedra";
            try
            {
                InventoryModel inv = new InventoryModel(6, 2);
                Assert.AreEqual(0, inv.TryAddAt(pedra, 1, ContainerId.Clothing, (int)ClothingSlot.Pernas, 0, false, 0f, out InventoryResult r));
                Assert.AreEqual(InventoryResult.NaoERoupa, r);
                Assert.AreEqual(1, inv.TryAddAt(calca, 1, ContainerId.Clothing, (int)ClothingSlot.Pernas, 0, false, 0f, out r));
                Assert.AreEqual(InventoryResult.Ok, r);
                Assert.AreEqual(0, inv.TryAddAt(calca, 1, ContainerId.Clothing, (int)ClothingSlot.Pernas, 0, false, 0f, out r), "já tem calça");
            }
            finally
            {
                Object.DestroyImmediate(calca);
                Object.DestroyImmediate(pedra);
            }
        }

        private static int FindUid(InventoryModel inv, ItemDefinition def)
        {
            foreach (ItemInstance i in inv.AllItems())
            {
                if (i.Definition == def)
                    return i.Uid;
            }
            return 0;
        }
    }
}
