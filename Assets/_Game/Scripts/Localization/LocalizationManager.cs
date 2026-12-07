using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentBlade.Localization
{
    /// <summary>
    /// Loads KZ/RU/EN UI strings from Resources/Localization/ui_strings.json and broadcasts language changes.
    /// </summary>
    [DefaultExecutionOrder(-110)]
    public class LocalizationManager : MonoBehaviour
    {
        [Serializable]
        private class LocalizationEntry
        {
            public string key;
            public string kz;
            public string ru;
            public string en;
        }

        [Serializable]
        private class LocalizationTable
        {
            public List<LocalizationEntry> entries = new List<LocalizationEntry>();
        }

        public static LocalizationManager Instance { get; private set; }

        [SerializeField] private string resourcePath = "Localization/ui_strings";
        [SerializeField] private LanguageCode defaultLanguage = LanguageCode.Ru;

        private readonly Dictionary<string, LocalizationEntry> _table = new Dictionary<string, LocalizationEntry>();
        private bool _isLoaded;

        public LanguageCode CurrentLanguage { get; private set; }

        public event Action<LanguageCode> OnLanguageChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            CurrentLanguage = defaultLanguage;
            EnsureLoaded();
        }

        public void EnsureLoaded()
        {
            if (_isLoaded) return;
            _isLoaded = true;
            _table.Clear();

            TextAsset asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null || string.IsNullOrWhiteSpace(asset.text))
            {
                Debug.LogWarning($"[LocalizationManager] Missing localization resource at Resources/{resourcePath}");
                return;
            }

            try
            {
                LocalizationTable parsed = JsonUtility.FromJson<LocalizationTable>(asset.text);
                if (parsed?.entries == null) return;
                foreach (LocalizationEntry entry in parsed.entries)
                {
                    if (entry != null && !string.IsNullOrEmpty(entry.key))
                    {
                        _table[entry.key] = entry;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[LocalizationManager] Failed to parse localization JSON: {ex.Message}");
            }
        }

        public void SetLanguage(LanguageCode lang)
        {
            EnsureLoaded();
            if (CurrentLanguage == lang)
            {
                OnLanguageChanged?.Invoke(CurrentLanguage);
                return;
            }

            CurrentLanguage = lang;
            OnLanguageChanged?.Invoke(CurrentLanguage);
        }

        public string Get(string key)
        {
            if (string.IsNullOrEmpty(key)) return string.Empty;
            EnsureLoaded();

            if (!_table.TryGetValue(key, out LocalizationEntry entry))
            {
                return key;
            }

            string value = CurrentLanguage switch
            {
                LanguageCode.Kz => entry.kz,
                LanguageCode.Ru => entry.ru,
                _ => entry.en
            };

            if (string.IsNullOrEmpty(value))
            {
                value = !string.IsNullOrEmpty(entry.en) ? entry.en : key;
            }

            return value;
        }
    }
}
