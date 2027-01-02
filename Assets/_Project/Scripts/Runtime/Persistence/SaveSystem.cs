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
        /// <summary>Sistema 10. false em saves antigos (aí o corpo começa normal).</summary>
        public bool hasTemperature;
        public float bodyTemperature;
        public float wetness;
        /// <summary>Sistema 11 (saves antigos ficam com 0 = sem doenças).</summary>
        public float infection;
        public float poison;
        public float infectionHold;
        /// <summary>Sistema 12 (saves antigos ficam sem sangramento).</summary>
        public float bleeding;
        /// <summary>Sistema 15: XP total e pontos gastos (formato de ProgressionLogic). Saves antigos começam no nível 1.</summary>
        public float xp;
        public int perks;
        /// <summary>Sistema 18: receitas aprendidas com plantas.</summary>
        public System.Collections.Generic.List<string> recipes = new System.Collections.Generic.List<string>();
    }

    /// <summary>Tudo o que é salvo do mundo (por enquanto, a hora do ciclo de dia e noite).</summary>
    [Serializable]
    public sealed class WorldSaveData
    {
        public int version = 1;
        /// <summary>Horas desde o Dia 1 às 00:00.</summary>
        public double totalHours;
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

        public static void Save(string slot, PlayerSaveData data) => WriteText(slot, ToJson(data));

        public static bool TryLoad(string slot, out PlayerSaveData data)
        {
            data = null;
            if (!TryReadText(slot, out string json))
                return false;
            try
            {
                data = FromJson(json);
                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Save '{slot}' ilegível: {e.Message}");
                return false;
            }
        }

        public static void SaveWorld(string slot, WorldSaveData data) => WriteText(slot, JsonUtility.ToJson(data, true));

        public static bool TryLoadWorld(string slot, out WorldSaveData data)
        {
            data = null;
            if (!TryReadText(slot, out string json))
                return false;
            try
            {
                data = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<WorldSaveData>(json);
                return data != null;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Save do mundo '{slot}' ilegível: {e.Message}");
                return false;
            }
        }

        /// <summary>Salva qualquer texto (JSON) num slot. Usado por outros sistemas, ex.: a aparência do personagem.</summary>
        public static void SaveText(string slot, string json) => WriteText(slot, json);

        public static bool TryLoadText(string slot, out string json) => TryReadText(slot, out json);

        private static void WriteText(string slot, string json)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string path = PathFor(slot);
                string temp = path + ".tmp";
                File.WriteAllText(temp, json);
                if (File.Exists(path))
                    File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Não consegui salvar '{slot}': {e.Message}");
            }
        }

        private static bool TryReadText(string slot, out string json)
        {
            json = null;
            string path = PathFor(slot);
            if (!File.Exists(path))
                return false;
            try
            {
                json = File.ReadAllText(path);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError($"[Save] Não consegui ler '{slot}': {e.Message}");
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
