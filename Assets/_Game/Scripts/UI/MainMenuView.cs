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
    /// Three centred actions and a separate settings button.
    /// Language selection lives strictly inside SettingsModalView.
    /// </summary>
    public class MainMenuView : MonoBehaviour
    {
        [SerializeField] private UINavigationController navigation;
        [SerializeField] private Button btnForge;
        [SerializeField] private Button btnPlay;
        [SerializeField] private Button btnArenas;
        [SerializeField] private Button btnOptions;
        [SerializeField] private TMP_Text nextOpponentLabel;
        [SerializeField] private string duelSceneName = "Scene_Duel";

        public void Configure(
            UINavigationController nav,
            Button forge,
            Button play,
            Button arenas,
            Button options,
            TMP_Text nextOppText)
        {
            navigation = nav;
            btnForge = forge;
            btnPlay = play;
            btnArenas = arenas;
            btnOptions = options;
            nextOpponentLabel = nextOppText;
        }

        private void OnEnable()
        {
            if (btnForge != null) btnForge.onClick.AddListener(HandleForge);
            if (btnPlay != null) btnPlay.onClick.AddListener(HandlePlay);
            if (btnArenas != null) btnArenas.onClick.AddListener(HandleArenas);
            if (btnOptions != null) btnOptions.onClick.AddListener(HandleOptions);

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

            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged -= Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        private void OnLangChanged(LanguageCode _) => Refresh();

        public void Refresh()
        {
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
            if (!GameSessionState.Instance || !SaveManager.Instance ||
                !GameSessionState.Instance.SelectOpponent(SaveManager.Instance.Data.unlockedOpponentIndex)) return;
            SceneManager.LoadScene(duelSceneName);
        }

        private void HandleForge() => navigation?.ShowForge();
        private void HandleArenas() => navigation?.ShowArenas();
        private void HandleOptions() => navigation?.OpenSettings();

    }
}
