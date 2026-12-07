using SilentBlade.Audio;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Localization;
using SilentBlade.Save;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Variant 2 (Bottom Dock) Main Menu view: Forge, PLAY, Arenas, Options + top-right Quick Mute.
    /// Language selection lives strictly inside SettingsModalView.
    /// </summary>
    public class MainMenuView : MonoBehaviour
    {
        [SerializeField] private UINavigationController navigation;
        [SerializeField] private Button btnForge;
        [SerializeField] private Button btnPlay;
        [SerializeField] private Button btnArenas;
        [SerializeField] private Button btnOptions;
        [SerializeField] private Button btnQuickMute;
        [SerializeField] private TMP_Text quickMuteLabel;
        [SerializeField] private TMP_Text nextOpponentLabel;
        [SerializeField] private string duelSceneName = "Scene_Duel";

        public void Configure(
            UINavigationController nav,
            Button forge,
            Button play,
            Button arenas,
            Button options,
            Button mute,
            TMP_Text muteText,
            TMP_Text nextOppText)
        {
            navigation = nav;
            btnForge = forge;
            btnPlay = play;
            btnArenas = arenas;
            btnOptions = options;
            btnQuickMute = mute;
            quickMuteLabel = muteText;
            nextOpponentLabel = nextOppText;
        }

        private void OnEnable()
        {
            if (btnForge != null) btnForge.onClick.AddListener(HandleForge);
            if (btnPlay != null) btnPlay.onClick.AddListener(HandlePlay);
            if (btnArenas != null) btnArenas.onClick.AddListener(HandleArenas);
            if (btnOptions != null) btnOptions.onClick.AddListener(HandleOptions);
            if (btnQuickMute != null) btnQuickMute.onClick.AddListener(HandleQuickMute);

            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged += Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (btnForge != null) btnForge.onClick.RemoveListener(HandleForge);
            if (btnPlay != null) btnPlay.onClick.RemoveListener(HandlePlay);
            if (btnArenas != null) btnArenas.onClick.RemoveListener(HandleArenas);
            if (btnOptions != null) btnOptions.onClick.RemoveListener(HandleOptions);
            if (btnQuickMute != null) btnQuickMute.onClick.RemoveListener(HandleQuickMute);

            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged -= Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        private void OnLangChanged(LanguageCode _) => Refresh();

        public void Refresh()
        {
            if (quickMuteLabel != null && SaveManager.Instance != null && LocalizationManager.Instance != null)
            {
                bool allMuted = SaveManager.Instance.Data.musicMuted && SaveManager.Instance.Data.sfxMuted;
                quickMuteLabel.text = LocalizationManager.Instance.Get(allMuted ? "ui.common.sound_off" : "ui.common.sound_on");
            }

            if (nextOpponentLabel != null && GameSessionState.Instance != null && SaveManager.Instance != null)
            {
                int idx = Mathf.Clamp(
                    SaveManager.Instance.Data.unlockedOpponentIndex,
                    0,
                    Mathf.Max(0, GameSessionState.Instance.Opponents.Count - 1));
                OpponentData nextOpp = GameSessionState.Instance.GetOpponentById(idx);
                if (nextOpp != null && LocalizationManager.Instance != null)
                {
                    string prefix = LocalizationManager.Instance.Get("ui.menu.next_target");
                    string name = LocalizationManager.Instance.Get(nextOpp.nameKey);
                    nextOpponentLabel.text = $"{prefix} {name}";
                }
            }
        }

        private void HandlePlay()
        {
            CombatEvents.RaiseUiClick();
            if (GameSessionState.Instance != null && SaveManager.Instance != null)
            {
                GameSessionState.Instance.SelectOpponent(SaveManager.Instance.Data.unlockedOpponentIndex);
            }
            SceneManager.LoadScene(duelSceneName);
        }

        private void HandleForge() => navigation?.ShowForge();
        private void HandleArenas() => navigation?.ShowArenas();
        private void HandleOptions() => navigation?.OpenSettings();

        private void HandleQuickMute()
        {
            if (SaveManager.Instance == null) return;
            SaveData data = SaveManager.Instance.Data;
            bool nextMuted = !(data.musicMuted && data.sfxMuted);
            SaveManager.Instance.SetAudioSettings(data.musicVolume, data.sfxVolume, nextMuted, nextMuted);
            if (AudioManager.Instance != null) AudioManager.Instance.ApplySavedVolumes();
            CombatEvents.RaiseUiClick();
            Refresh();
        }
    }
}
