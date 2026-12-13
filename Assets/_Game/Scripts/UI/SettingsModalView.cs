using SilentBlade.Audio;
using SilentBlade.Core;
using SilentBlade.Localization;
using SilentBlade.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace SilentBlade.UI
{
    /// <summary>
    /// Shared Settings Modal prefab controller (MainMenu Options and Duel Pause Settings).
    /// Handles Music/SFX sliders + mutes, KZ/RU/EN language selector, and Privacy Policy.
    /// </summary>
    public class SettingsModalView : MonoBehaviour
    {
        [Header("Audio Controls")]
        [SerializeField] private Slider sliderMusic;
        [SerializeField] private Slider sliderSfx;
        [SerializeField] private Button btnMusicMute;
        [SerializeField] private Button btnSfxMute;
        [SerializeField] private TMP_Text musicValueLabel;
        [SerializeField] private TMP_Text sfxValueLabel;

        [Header("Language Controls (KZ / RU / EN)")]
        [SerializeField] private Button btnLangKz;
        [SerializeField] private Button btnLangRu;
        [SerializeField] private Button btnLangEn;

        [Header("Display Options")]
        [SerializeField] private Button btnFpsToggle;
        [SerializeField] private TMP_Text fpsToggleValueLabel;

        [Header("Footer & Privacy")]
        [SerializeField] private Button btnPrivacy;
        [SerializeField] private GameObject privacyDrawer;
        [SerializeField] private Button btnClose;
        [SerializeField] private Button btnCloseX;
        [SerializeField] private string privacyPolicyUrl = "https://github.com/EmptinessShine/Silent_Blade/blob/main/PRIVACY.md";

        [Header("Sound and progress")]
        [SerializeField] private Button btnQuickMute;
        [SerializeField] private TMP_Text quickMuteLabel;
        [SerializeField] private Button btnReset;
        [SerializeField] private GameObject resetDialog;
        [SerializeField] private Button btnConfirmReset;
        [SerializeField] private Button btnCancelReset;
        [SerializeField] private TMP_Text resetMessage;

        private bool _suppressSliderEvents;

        public void ConfigureProgress(Button mute, TMP_Text muteLabel, Button reset, GameObject dialog,
            Button confirm, Button cancel, TMP_Text message)
        {
            btnQuickMute = mute;
            quickMuteLabel = muteLabel;
            btnReset = reset;
            resetDialog = dialog;
            btnConfirmReset = confirm;
            btnCancelReset = cancel;
            resetMessage = message;
        }

        public void Configure(
            Slider music,
            Slider sfx,
            Button musicMute,
            Button sfxMute,
            TMP_Text musicVal,
            TMP_Text sfxVal,
            Button langKz,
            Button langRu,
            Button langEn,
            Button privacy,
            GameObject privacyPanel,
            Button close,
            Button closeX = null,
            Button fpsToggle = null,
            TMP_Text fpsValLabel = null)
        {
            sliderMusic = music;
            sliderSfx = sfx;
            btnMusicMute = musicMute;
            btnSfxMute = sfxMute;
            musicValueLabel = musicVal;
            sfxValueLabel = sfxVal;
            btnLangKz = langKz;
            btnLangRu = langRu;
            btnLangEn = langEn;
            btnPrivacy = privacy;
            privacyDrawer = privacyPanel;
            btnClose = close;
            btnCloseX = closeX;
            btnFpsToggle = fpsToggle;
            fpsToggleValueLabel = fpsValLabel;
        }

        private void OnEnable()
        {
            if (btnQuickMute) btnQuickMute.onClick.AddListener(ToggleSound);
            if (btnReset) btnReset.onClick.AddListener(AskReset);
            if (btnConfirmReset) btnConfirmReset.onClick.AddListener(ConfirmReset);
            if (btnCancelReset) btnCancelReset.onClick.AddListener(CancelReset);
            if (sliderMusic != null) sliderMusic.onValueChanged.AddListener(OnMusicSliderChanged);
            if (sliderSfx != null) sliderSfx.onValueChanged.AddListener(OnSfxSliderChanged);
            if (btnMusicMute != null) btnMusicMute.onClick.AddListener(ToggleMusicMute);
            if (btnSfxMute != null) btnSfxMute.onClick.AddListener(ToggleSfxMute);

            if (btnLangKz != null) btnLangKz.onClick.AddListener(() => SelectLanguage(LanguageCode.Kz));
            if (btnLangRu != null) btnLangRu.onClick.AddListener(() => SelectLanguage(LanguageCode.Ru));
            if (btnLangEn != null) btnLangEn.onClick.AddListener(() => SelectLanguage(LanguageCode.En));

            if (btnFpsToggle != null) btnFpsToggle.onClick.AddListener(ToggleFpsCounter);
            if (btnPrivacy != null) btnPrivacy.onClick.AddListener(TogglePrivacyDrawer);
            if (PrivacyLinkButton() is Button privacyLink) privacyLink.onClick.AddListener(OpenPrivacyPolicy);
            if (btnClose != null) btnClose.onClick.AddListener(HandleClose);
            if (btnCloseX != null) btnCloseX.onClick.AddListener(HandleClose);

            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;
            SyncFromSave();
        }

        private void OnDisable()
        {
            if (btnQuickMute) btnQuickMute.onClick.RemoveListener(ToggleSound);
            if (btnReset) btnReset.onClick.RemoveListener(AskReset);
            if (btnConfirmReset) btnConfirmReset.onClick.RemoveListener(ConfirmReset);
            if (btnCancelReset) btnCancelReset.onClick.RemoveListener(CancelReset);
            if (sliderMusic != null) sliderMusic.onValueChanged.RemoveListener(OnMusicSliderChanged);
            if (sliderSfx != null) sliderSfx.onValueChanged.RemoveListener(OnSfxSliderChanged);
            if (btnMusicMute != null) btnMusicMute.onClick.RemoveListener(ToggleMusicMute);
            if (btnSfxMute != null) btnSfxMute.onClick.RemoveListener(ToggleSfxMute);

            if (btnLangKz != null) btnLangKz.onClick.RemoveAllListeners();
            if (btnLangRu != null) btnLangRu.onClick.RemoveAllListeners();
            if (btnLangEn != null) btnLangEn.onClick.RemoveAllListeners();

            if (btnFpsToggle != null) btnFpsToggle.onClick.RemoveListener(ToggleFpsCounter);
            if (btnPrivacy != null) btnPrivacy.onClick.RemoveListener(TogglePrivacyDrawer);
            if (PrivacyLinkButton() is Button privacyLink) privacyLink.onClick.RemoveListener(OpenPrivacyPolicy);
            if (btnClose != null) btnClose.onClick.RemoveListener(HandleClose);
            if (btnCloseX != null) btnCloseX.onClick.RemoveListener(HandleClose);
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        private void OnLangChanged(LanguageCode _) => SyncFromSave();

        public void Open()
        {
            if (resetDialog) resetDialog.SetActive(false);
            gameObject.SetActive(true);
            if (privacyDrawer != null) privacyDrawer.SetActive(false);
            SyncFromSave();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        private void ToggleSound()
        {
            if (!SaveManager.Instance) return;
            var d = SaveManager.Instance.Data;
            bool mute = !(d.musicMuted && d.sfxMuted);
            SaveManager.Instance.SetAudioSettings(d.musicVolume, d.sfxVolume, mute, mute);
            if (AudioManager.Instance) AudioManager.Instance.ApplySavedVolumes();
            CombatEvents.RaiseUiClick();
            SyncFromSave();
        }

        private void AskReset()
        {
            CombatEvents.RaiseUiClick();
            if (privacyDrawer) privacyDrawer.SetActive(false);
            resetMessage.text = LocalizationManager.Instance.Get("ui.settings.reset_warning");
            resetDialog.SetActive(true);
            btnCancelReset.Select();
        }

        private void CancelReset()
        {
            CombatEvents.RaiseUiClick();
            resetDialog.SetActive(false);
            btnReset.Select();
        }

        private void ConfirmReset()
        {
            if (!resetDialog.activeSelf) return;
            if (!SaveManager.Instance || !SaveManager.Instance.ResetProgress())
            {
                resetMessage.text = LocalizationManager.Instance.Get("ui.settings.reset_failed");
                return;
            }
            if (GameSessionState.Instance)
            {
                GameSessionState.Instance.PendingMenuPanel = null;
                GameSessionState.Instance.SelectOpponent(0);
            }
            resetDialog.SetActive(false);
            Close();
            if (gameObject.scene.name == "Scene_Duel")
            {
                Time.timeScale = 1f;
                if (AudioManager.Instance) AudioManager.Instance.SetPausedDucking(false);
                SceneManager.LoadScene("Scene_MainMenu");
            }
        }

        private void HandleClose()
        {
            CombatEvents.RaiseUiClick();
            Close();
        }

        private void SyncFromSave()
        {
            if (SaveManager.Instance == null) return;
            SaveData d = SaveManager.Instance.Data;

            if (quickMuteLabel && LocalizationManager.Instance)
                quickMuteLabel.text = LocalizationManager.Instance.Get(d.musicMuted && d.sfxMuted
                    ? "ui.settings.sound_off" : "ui.settings.sound_on");
            _suppressSliderEvents = true;
            if (sliderMusic != null) sliderMusic.value = d.musicVolume;
            if (sliderSfx != null) sliderSfx.value = d.sfxVolume;
            _suppressSliderEvents = false;

            if (musicValueLabel != null) musicValueLabel.text = d.musicMuted ? "0%" : $"{Mathf.RoundToInt(d.musicVolume * 100)}%";
            if (sfxValueLabel != null) sfxValueLabel.text = d.sfxMuted ? "0%" : $"{Mathf.RoundToInt(d.sfxVolume * 100)}%";

            LanguageCode active = LocalizationManager.Instance != null
                ? LocalizationManager.Instance.CurrentLanguage
                : LanguageCode.Ru;
            HighlightLangButton(btnLangKz, active == LanguageCode.Kz);
            HighlightLangButton(btnLangRu, active == LanguageCode.Ru);
            HighlightLangButton(btnLangEn, active == LanguageCode.En);

            if (btnFpsToggle != null)
            {
                HighlightLangButton(btnFpsToggle, d.showFpsCounter);
            }
            if (fpsToggleValueLabel != null)
            {
                string key = d.showFpsCounter ? "ui.common.on" : "ui.common.off";
                fpsToggleValueLabel.text = LocalizationManager.Instance != null
                    ? LocalizationManager.Instance.Get(key)
                    : (d.showFpsCounter ? "ON" : "OFF");
            }
        }

        private static void HighlightLangButton(Button btn, bool active)
        {
            if (btn == null || btn.targetGraphic == null) return;
            btn.targetGraphic.color = active
                ? new Color(0.72f, 0.16f, 0.18f, 1f)
                : new Color(0.14f, 0.12f, 0.17f, 1f);
        }

        private void OnMusicSliderChanged(float val)
        {
            if (_suppressSliderEvents || SaveManager.Instance == null) return;
            SaveData d = SaveManager.Instance.Data;
            SaveManager.Instance.SetAudioSettings(val, d.sfxVolume, val <= 0.001f, d.sfxMuted);
            if (AudioManager.Instance != null) AudioManager.Instance.ApplySavedVolumes();
            SyncFromSave();
        }

        private void OnSfxSliderChanged(float val)
        {
            if (_suppressSliderEvents || SaveManager.Instance == null) return;
            SaveData d = SaveManager.Instance.Data;
            SaveManager.Instance.SetAudioSettings(d.musicVolume, val, d.musicMuted, val <= 0.001f);
            if (AudioManager.Instance != null) AudioManager.Instance.ApplySavedVolumes();
            SyncFromSave();
        }

        private void ToggleMusicMute()
        {
            if (SaveManager.Instance == null) return;
            SaveData d = SaveManager.Instance.Data;
            SaveManager.Instance.SetAudioSettings(d.musicVolume, d.sfxVolume, !d.musicMuted, d.sfxMuted);
            if (AudioManager.Instance != null) AudioManager.Instance.ApplySavedVolumes();
            CombatEvents.RaiseUiClick();
            SyncFromSave();
        }

        private void ToggleSfxMute()
        {
            if (SaveManager.Instance == null) return;
            SaveData d = SaveManager.Instance.Data;
            SaveManager.Instance.SetAudioSettings(d.musicVolume, d.sfxVolume, d.musicMuted, !d.sfxMuted);
            if (AudioManager.Instance != null) AudioManager.Instance.ApplySavedVolumes();
            CombatEvents.RaiseUiClick();
            SyncFromSave();
        }

        private void SelectLanguage(LanguageCode code)
        {
            if (SaveManager.Instance != null) SaveManager.Instance.SetLanguage(code);
            else if (LocalizationManager.Instance != null) LocalizationManager.Instance.SetLanguage(code);

            CombatEvents.RaiseUiClick();
            SyncFromSave();
        }

        private void ToggleFpsCounter()
        {
            if (SaveManager.Instance == null) return;
            SaveManager.Instance.SetShowFpsCounter(!SaveManager.Instance.Data.showFpsCounter);
            CombatEvents.RaiseUiClick();
            SyncFromSave();
        }

        /// <summary>The short privacy note doubles as a link: tapping it opens the full policy page.</summary>
        private Button PrivacyLinkButton()
        {
            if (privacyDrawer == null || string.IsNullOrEmpty(privacyPolicyUrl)) return null;
            if (privacyDrawer.TryGetComponent(out Button existing)) return existing;
            var link = privacyDrawer.AddComponent<Button>();
            link.transition = Selectable.Transition.None;
            if (privacyDrawer.TryGetComponent(out Image background))
            {
                background.raycastTarget = true;
                link.targetGraphic = background;
            }
            return link;
        }

        private void OpenPrivacyPolicy()
        {
            CombatEvents.RaiseUiClick();
            Application.OpenURL(privacyPolicyUrl);
        }

        private void TogglePrivacyDrawer()
        {
            CombatEvents.RaiseUiClick();
            if (privacyDrawer != null)
            {
                privacyDrawer.SetActive(!privacyDrawer.activeSelf);
            }
            else if (!string.IsNullOrEmpty(privacyPolicyUrl))
            {
                Application.OpenURL(privacyPolicyUrl);
            }
        }
    }
}
