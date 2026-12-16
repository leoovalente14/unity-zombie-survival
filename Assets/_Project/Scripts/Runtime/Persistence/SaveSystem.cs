using System;
using System.IO;
using UnityEngine;
using ZombieSurvival.Items;

namespace ZombieSurvival.Persistence
{
    /// <summary>Tudo o que é salvo de um jogador. "version" permite mudar o formato no futuro sem perder saves antigos.</summary>
    [Serializable]
    public sealed class PlayerSaveData
    {
        public int version = 1;
        public Vector3 position;
        public float yaw;
        public float health;
        public float hunger;
        public float thirst;
        public float timeAlive;
        public InventorySnapshot inventory;
    }

    /// <summary>
    /// Salva e carrega arquivos JSON (texto legível) na pasta de dados do jogo
    /// (Windows: %USERPROFILE%\AppData\LocalLow\&lt;empresa&gt;\&lt;jogo&gt;\saves).
    /// Grava num arquivo temporário e depois troca, para não corromper o save se o jogo fechar no meio.
    /// </summary>
    public static class SaveSystem
    {
        public static string Folder => Path.Combine(Application.persistentDataPath, "saves");

        public static string PathFor(string slot) => Path.Combine(Folder, slot + ".json");

        public static string ToJson(PlayerSaveData data) => JsonUtility.ToJson(data, true);

        public static PlayerSaveData FromJson(string json) => string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<PlayerSaveData>(json);

        public static void Save(string slot, PlayerSaveData data)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string path = PathFor(slot);
                string temp = path + ".tmp";
                File.WriteAllText(temp, ToJson(data));
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Não consegui salvar '{slot}': {e.Message}");
            }
        }

        public static bool TryLoad(string slot, out PlayerSaveData data)
        {
            data = null;
            string path = PathFor(slot);
            if (!File.Exists(path))
                return false;
            try
            {
                data = FromJson(File.ReadAllText(path));
                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Save '{slot}' ilegível: {e.Message}");
                return false;
            }
        }

        public static void Delete(string slot)
        {
            string path = PathFor(slot);
            if (File.Exists(path))
                File.Delete(path);
        }

        public static void DeleteAll()
        {
            if (Directory.Exists(Folder))
                Directory.Delete(Folder, true);
        }
    }
}
