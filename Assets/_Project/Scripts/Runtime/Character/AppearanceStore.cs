using System;
using UnityEngine;
using ZombieSurvival.Persistence;

namespace ZombieSurvival.Character
{
    /// <summary>
    /// A aparência escolhida por quem está jogando NESTA máquina, salva em "saves/personagem.json".
    /// Vale para todas as cenas e sobrevive à morte (renascer não muda a aparência).
    ///
    /// No multiplayer cada jogador guarda a sua e manda para o servidor ao entrar (PlayerAppearance);
    /// quando houver contas, isto passa a ser salvo junto da conta no servidor.
    /// </summary>
    public static class AppearanceStore
    {
        public const string Slot = "personagem";

        [Serializable]
        private sealed class SaveData
        {
            public int version = CharacterAppearance.Version;
            public CharacterAppearance appearance;
        }

        private static bool _loaded;
        private static bool _hasSaved;
        private static CharacterAppearance _current;

        /// <summary>Já existe uma aparência salva (o jogador já passou pela tela de criação)?</summary>
        public static bool HasSaved
        {
            get
            {
                EnsureLoaded();
                return _hasSaved;
            }
        }

        /// <summary>A aparência atual (a padrão se nunca foi criada).</summary>
        public static CharacterAppearance Current
        {
            get
            {
                EnsureLoaded();
                return _current;
            }
        }

        public static void Save(CharacterAppearance appearance)
        {
            _current = appearance.Sanitized();
            _hasSaved = true;
            _loaded = true;
            SaveSystem.SaveText(Slot, JsonUtility.ToJson(new SaveData { appearance = _current }, true));
        }

        public static void Delete()
        {
            SaveSystem.Delete(Slot);
            _loaded = false;
        }

        public static string ToJson(CharacterAppearance appearance) =>
            JsonUtility.ToJson(new SaveData { appearance = appearance.Sanitized() }, true);

        public static bool TryFromJson(string json, out CharacterAppearance appearance)
        {
            appearance = CharacterAppearance.Default;
            if (string.IsNullOrEmpty(json))
                return false;
            try
            {
                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null)
                    return false;
                appearance = data.appearance.Sanitized();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Aparência] Arquivo ilegível, usando a aparência padrão: {e.Message}");
                return false;
            }
        }

        private static void EnsureLoaded()
        {
            if (_loaded)
                return;
            _loaded = true;
            _hasSaved = SaveSystem.TryLoadText(Slot, out string json) && TryFromJson(json, out _current);
            if (!_hasSaved)
                _current = CharacterAppearance.Default;
        }

        // Entrar no Play sem recarregar o domínio não pode reaproveitar o valor da sessão anterior.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _loaded = false;
    }
}
