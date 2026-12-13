using System;
using System.IO;
using SilentBlade.Localization;
using UnityEngine;

namespace SilentBlade.Save
{
    /// <summary>
    /// Local JSON persistence with atomic writes, backup (.bak), and safe fallback on corrupted files.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class SaveManager : MonoBehaviour
    {
        public static SaveManager Instance { get; private set; }

        public SaveData Data { get; private set; } = new SaveData();

        public string SaveFilePath => Path.Combine(Application.persistentDataPath, "silent_blade_save.json");
        public string BackupFilePath => SaveFilePath + ".bak";

        public event Action OnSaveChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
            Load();
            ApplyLanguageFromSave();
        }

        public void Load()
        {
            if (TryReadProfile(SaveFilePath, out SaveData primary))
            {
                Data = Sanitize(primary);
                return;
            }

            if (TryReadProfile(BackupFilePath, out SaveData backup))
            {
                Debug.LogWarning("[SaveManager] Primary save file missing or corrupted; restored from .bak.");
                Data = Sanitize(backup);
                Save();
                return;
            }

            Debug.Log("[SaveManager] No valid save found; initialized fresh profile.");
            Data = new SaveData();
            Save();
        }

        public void Save() => WriteProfile(Data);

        private bool WriteProfile(SaveData profile, bool reset = false)
        {
            try
            {
                profile = Sanitize(profile);
                string dir = Path.GetDirectoryName(SaveFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string json = JsonUtility.ToJson(profile, true);
                string tempPath = SaveFilePath + ".tmp";
                File.WriteAllText(tempPath, json);

                // A corrupt primary must not resurrect purchases after a confirmed reset.
                if (reset) File.Copy(tempPath, BackupFilePath, true);
                else if (File.Exists(SaveFilePath)) File.Copy(SaveFilePath, BackupFilePath, true);

                if (File.Exists(SaveFilePath)) File.Replace(tempPath, SaveFilePath, null);
                else File.Move(tempPath, SaveFilePath);
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[SaveManager] Failed to persist save file: {ex.Message}");
                return false;
            }
        }

        public bool ResetProgress()
        {
            var fresh = new SaveData
            {
                language = Data.language,
                musicVolume = Data.musicVolume,
                sfxVolume = Data.sfxVolume,
                musicMuted = Data.musicMuted,
                sfxMuted = Data.sfxMuted,
                showFpsCounter = Data.showFpsCounter
            };
            if (!WriteProfile(fresh, reset: true)) return false;
            Data = fresh;
            OnSaveChanged?.Invoke();
            return true;
        }

        public void ResetToDefaults()
        {
            Data = new SaveData();
            Save();
            ApplyLanguageFromSave();
            OnSaveChanged?.Invoke();
        }

        public void AddGold(int amount)
        {
            if (amount <= 0) return;
            Data.gold += amount;
            Save();
            OnSaveChanged?.Invoke();
        }

        public bool SpendGold(int amount)
        {
            if (amount <= 0 || Data.gold < amount) return false;
            Data.gold -= amount;
            Save();
            OnSaveChanged?.Invoke();
            return true;
        }

        public void AddShards(int amount)
        {
            if (amount <= 0) return;
            Data.shards += amount;
            Save();
            OnSaveChanged?.Invoke();
        }

        public int GetUpgradeLevel(string id)
        {
            return id switch
            {
                "blade" => Data.bladeLevel,
                "armor" => Data.armorLevel,
                "blight" => Data.blightLevel,
                _ => 0
            };
        }

        /// <summary>Tier the hero wears for "blade" or "armor": the chosen one, never above the bought level.</summary>
        public int GetEquippedLevel(string id)
        {
            int owned = GetUpgradeLevel(id);
            int chosen = id switch
            {
                "blade" => Data.equippedBladeLevel,
                "armor" => Data.equippedArmorLevel,
                _ => -1
            };
            return chosen < 0 ? owned : Mathf.Min(chosen, owned);
        }

        /// <summary>Wear an already bought tier of "blade" or "armor". Picking the best tier follows future upgrades.</summary>
        public void SetEquippedLevel(string id, int level)
        {
            int owned = GetUpgradeLevel(id);
            int value = Mathf.Clamp(level, 0, owned);
            if (value == owned) value = -1;
            if (id == "blade") Data.equippedBladeLevel = value;
            else if (id == "armor") Data.equippedArmorLevel = value;
            else return;
            Save();
            OnSaveChanged?.Invoke();
        }

        public void SetUpgradeLevel(string id, int level)
        {
            int clamped = Mathf.Clamp(level, 0, 3);
            // A fresh upgrade is put on right away.
            if (id == "blade") { Data.bladeLevel = clamped; Data.equippedBladeLevel = -1; }
            else if (id == "armor") { Data.armorLevel = clamped; Data.equippedArmorLevel = -1; }
            else if (id == "blight") Data.blightLevel = clamped;
            Save();
            OnSaveChanged?.Invoke();
        }

        public void MarkOpponentDefeated(int opponentId, int maxOpponentsCount)
        {
            if (opponentId == Data.unlockedOpponentIndex && Data.unlockedOpponentIndex < maxOpponentsCount - 1)
            {
                Data.unlockedOpponentIndex = opponentId + 1;
                Save();
                OnSaveChanged?.Invoke();
            }
        }

        public void SetLanguage(LanguageCode code)
        {
            Data.language = code switch
            {
                LanguageCode.Kz => "kz",
                LanguageCode.Ru => "ru",
                _ => "en"
            };
            Save();
            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.SetLanguage(code);
            }
            OnSaveChanged?.Invoke();
        }

        public void SetAudioSettings(float musicVol, float sfxVol, bool musicMuted, bool sfxMuted)
        {
            Data.musicVolume = Mathf.Clamp01(musicVol);
            Data.sfxVolume = Mathf.Clamp01(sfxVol);
            Data.musicMuted = musicMuted;
            Data.sfxMuted = sfxMuted;
            Save();
            OnSaveChanged?.Invoke();
        }

        public void SetShowFpsCounter(bool enabled)
        {
            Data.showFpsCounter = enabled;
            Save();
            OnSaveChanged?.Invoke();
        }

        private void ApplyLanguageFromSave()
        {
            if (LocalizationManager.Instance == null) return;
            LanguageCode code = Data.language switch
            {
                "kz" => LanguageCode.Kz,
                "ru" => LanguageCode.Ru,
                _ => LanguageCode.En
            };
            LocalizationManager.Instance.SetLanguage(code);
        }

        private static bool TryReadProfile(string path, out SaveData loaded)
        {
            loaded = null;
            try
            {
                if (!File.Exists(path)) return false;
                string raw = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(raw)) return false;
                loaded = JsonUtility.FromJson<SaveData>(raw);
                return loaded != null && loaded.version > 0;
            }
            catch
            {
                loaded = null;
                return false;
            }
        }

        private static SaveData Sanitize(SaveData d)
        {
            if (d == null) return new SaveData();
            d.version = Mathf.Max(1, d.version);
            d.gold = Mathf.Max(0, d.gold);
            d.shards = Mathf.Max(0, d.shards);
            d.unlockedOpponentIndex = Mathf.Clamp(d.unlockedOpponentIndex, 0, 7);
            d.bladeLevel = Mathf.Clamp(d.bladeLevel, 0, 3);
            d.armorLevel = Mathf.Clamp(d.armorLevel, 0, 3);
            d.blightLevel = Mathf.Clamp(d.blightLevel, 0, 3);
            d.equippedBladeLevel = Mathf.Clamp(d.equippedBladeLevel, -1, d.bladeLevel);
            d.equippedArmorLevel = Mathf.Clamp(d.equippedArmorLevel, -1, d.armorLevel);
            d.musicVolume = float.IsNaN(d.musicVolume) ? 0.7f : Mathf.Clamp01(d.musicVolume);
            d.sfxVolume = float.IsNaN(d.sfxVolume) ? 0.85f : Mathf.Clamp01(d.sfxVolume);
            if (d.language != "kz" && d.language != "ru" && d.language != "en")
            {
                d.language = "ru";
            }
            return d;
        }
    }
}
