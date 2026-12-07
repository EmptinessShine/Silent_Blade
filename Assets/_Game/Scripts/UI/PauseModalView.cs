using SilentBlade.Audio;
using SilentBlade.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Pause overlay for Scene_Duel: handles Time.timeScale, audio ducking, and shared SettingsModal.
    /// </summary>
    public class PauseModalView : MonoBehaviour
    {
        [SerializeField] private Button btnResume;
        [SerializeField] private Button btnRestart;
        [SerializeField] private Button btnSettings;
        [SerializeField] private Button btnExitMenu;
        [SerializeField] private SettingsModalView modalSettings;
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

        public void Configure(
            Button resume,
            Button restart,
            Button settings,
            Button exitMenu,
            SettingsModalView settingsModal)
        {
            btnResume = resume;
            btnRestart = restart;
            btnSettings = settings;
            btnExitMenu = exitMenu;
            modalSettings = settingsModal;
        }

        private void OnEnable()
        {
            if (btnResume != null) btnResume.onClick.AddListener(Close);
            if (btnRestart != null) btnRestart.onClick.AddListener(HandleRestart);
            if (btnSettings != null) btnSettings.onClick.AddListener(HandleSettings);
            if (btnExitMenu != null) btnExitMenu.onClick.AddListener(HandleExitMenu);
        }

        private void OnDisable()
        {
            if (btnResume != null) btnResume.onClick.RemoveListener(Close);
            if (btnRestart != null) btnRestart.onClick.RemoveListener(HandleRestart);
            if (btnSettings != null) btnSettings.onClick.RemoveListener(HandleSettings);
            if (btnExitMenu != null) btnExitMenu.onClick.RemoveListener(HandleExitMenu);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Time.timeScale = 0f;
            if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDucking(true);
        }

        public void Close()
        {
            CombatEvents.RaiseUiClick();
            Time.timeScale = 1f;
            if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDucking(false);
            gameObject.SetActive(false);
        }

        private void HandleRestart()
        {
            CombatEvents.RaiseUiClick();
            Time.timeScale = 1f;
            if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDucking(false);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void HandleSettings()
        {
            CombatEvents.RaiseUiClick();
            if (modalSettings != null) modalSettings.Open();
        }

        private void HandleExitMenu()
        {
            CombatEvents.RaiseUiClick();
            Time.timeScale = 1f;
            if (AudioManager.Instance != null) AudioManager.Instance.SetPausedDucking(false);
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
