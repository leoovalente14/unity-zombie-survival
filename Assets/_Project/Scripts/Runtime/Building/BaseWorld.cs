using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using UnityEngine;
using ZombieSurvival.Interaction;
using ZombieSurvival.Items;
using ZombieSurvival.Loot;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.Building
{
    /// <summary>
    /// Cria, salva e carrega tudo o que os jogadores construíram nesta cena. Só no servidor.
    /// Salva junto com o jogador, no arquivo "&lt;cena&gt;_base".
    /// </summary>
    public sealed class BaseWorld : MonoBehaviour
    {
        public static BaseWorld Instance { get; private set; }
        public static string Slot => UnityEngine.SceneManagement.SceneManager.GetActiveScene().name + "_base";

        [SerializeField] private BuildingSettings settings;
        [SerializeField] private ItemDatabase database;
        [SerializeField] private WorldItem worldItemPrefab;

        public WorldItem WorldItemPrefab => worldItemPrefab;

        private bool _loaded;

        [Serializable]
        public sealed class SaveData
        {
            public int version = 1;
            public List<BuildingData> buildings = new List<BuildingData>();
            public List<PlaceableData> placeables = new List<PlaceableData>();
        }

        [Serializable]
        public sealed class BuildingData
        {
            public Vector3 position;
            public float yaw;
            public string owner;
            /// <summary>Pares: endereço da peça (PieceKey.Pack) e peça (Piece.Pack).</summary>
            public List<int> pieces = new List<int>();
        }

        [Serializable]
        public sealed class PlaceableData
        {
            public string item;
            public Vector3 position;
            public float yaw;
            public string owner;
            /// <summary>Cama: quem renasce nela.</summary>
            public string sleeper;
            public List<StoredItem> contents = new List<StoredItem>();
        }

        [Serializable]
        public struct StoredItem
        {
            public string item;
            public int count;
            public float wear;
            public int x;
            public int y;
            public bool rotated;
        }

        private void Awake() => Instance = this;
        private void OnEnable() => PlayerPersistence.Saved += Save;
        private void OnDisable() => PlayerPersistence.Saved -= Save;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Update()
        {
            if (_loaded || !InstanceFinder.IsServerStarted)
                return;
            _loaded = true;
            if (SaveSystem.TryLoadText(Slot, out string json) && !string.IsNullOrEmpty(json))
                Load(JsonUtility.FromJson<SaveData>(json));
        }

        public Building ServerCreateBuilding(Vector3 position, float yaw, string owner)
        {
            NetworkObject nob = Instantiate(settings.buildingPrefab, position, Quaternion.Euler(0f, yaw, 0f));
            InstanceFinder.ServerManager.Spawn(nob);
            Building building = nob.GetComponent<Building>();
            building.ServerOwner = owner;
            return building;
        }

        public Placeable ServerPlace(ItemDefinition item, Vector3 position, float yaw, string owner)
        {
            NetworkObject nob = Instantiate(item.places, position, Quaternion.Euler(0f, yaw, 0f));
            InstanceFinder.ServerManager.Spawn(nob);
            Placeable placeable = nob.GetComponent<Placeable>();
            placeable.ServerOwner = owner;
            return placeable;
        }

        private void Save()
        {
            if (_loaded && InstanceFinder.IsServerStarted)
                SaveSystem.SaveText(Slot, JsonUtility.ToJson(Capture(), true));
        }

        /// <summary>A "foto" de tudo o que foi construído.</summary>
        public static SaveData Capture()
        {
            SaveData data = new SaveData();
            foreach (Building b in Building.All)
            {
                BuildingData d = new BuildingData { position = b.transform.position, yaw = b.transform.eulerAngles.y, owner = b.ServerOwner };
                foreach (KeyValuePair<PieceKey, Piece> p in b.Model.Pieces)
                {
                    d.pieces.Add(p.Key.Pack());
                    d.pieces.Add(p.Value.Pack());
                }
                data.buildings.Add(d);
            }
            foreach (Placeable p in Placeable.All)
            {
                if (string.IsNullOrEmpty(p.ServerOwner))
                    continue; // do mapa
                PlaceableData d = new PlaceableData { item = p.Item.id, position = p.transform.position, yaw = p.transform.eulerAngles.y, owner = p.ServerOwner };
                if (p.TryGetComponent(out Bed bed))
                    d.sleeper = bed.ServerSleeper;
                if (p.TryGetComponent(out LootContainer container) && container.ServerModel != null)
                {
                    foreach (GridEntry e in container.ServerModel.Grid.Entries)
                        d.contents.Add(new StoredItem { item = e.Item.Definition.id, count = e.Item.Count, wear = e.Item.Wear, x = e.X, y = e.Y, rotated = e.Rotated });
                }
                data.placeables.Add(d);
            }
            return data;
        }

        public void Load(SaveData data)
        {
            foreach (BuildingData d in data.buildings)
            {
                Building b = ServerCreateBuilding(d.position, d.yaw, d.owner);
                for (int i = 0; i + 1 < d.pieces.Count; i += 2)
                    b.ServerSet(PieceKey.Unpack(d.pieces[i]), Piece.Unpack(d.pieces[i + 1]));
            }
            foreach (PlaceableData d in data.placeables)
            {
                ItemDefinition item = database.Get(d.item);
                if (item == null || item.places == null)
                    continue; // item que saiu do jogo
                Placeable p = ServerPlace(item, d.position, d.yaw, d.owner);
                if (p.TryGetComponent(out Bed bed))
                    bed.ServerSleeper = d.sleeper;
                if (!p.TryGetComponent(out LootContainer container))
                    continue;
                foreach (StoredItem s in d.contents)
                    container.ServerModel.AddAt(database.Get(s.item), s.count, s.x, s.y, s.rotated, s.wear);
            }
            Physics.SyncTransforms();
        }
    }
}
