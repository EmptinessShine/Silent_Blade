using SilentBlade.Audio;
using SilentBlade.Core;
using SilentBlade.Save;
using TMPro;
using UnityEngine;

namespace SilentBlade.UI
{
    /// <summary>
    /// Coordinates panel visibility in Scene_MainMenu and keeps top currency counters synced.
    /// </summary>
    public class UINavigationController : MonoBehaviour
    {
        [Header("Panels & Modals")]
        [SerializeField] private GameObject panelMainMenu;
        [SerializeField] private GameObject panelArenaSelect;
        [SerializeField] private GameObject panelForge;
        [SerializeField] private SettingsModalView modalSettings;

        [Header("Currency Labels")]
        [SerializeField] private TMP_Text[] goldLabels;
        [SerializeField] private TMP_Text[] shardLabels;

        public void Configure(
            GameObject mainMenu,
            GameObject arenaSelect,
            GameObject forge,
            SettingsModalView settings,
            TMP_Text[] golds,
            TMP_Text[] shards)
        {
            panelMainMenu = mainMenu;
            panelArenaSelect = arenaSelect;
            panelForge = forge;
            modalSettings = settings;
            goldLabels = golds;
            shardLabels = shards;
        }

        private void Start()
        {
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMenuMusic();
                AudioManager.Instance.SetPausedDucking(false);
            }

            string pending = GameSessionState.Instance != null ? GameSessionState.Instance.PendingMenuPanel : null;
            if (GameSessionState.Instance != null) GameSessionState.Instance.PendingMenuPanel = null;

            if (pending == "arenas") ShowArenas();
            else if (pending == "forge") ShowForge();
            else ShowMainMenu();

            RefreshCurrencies();
        }

        private void OnEnable()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnSaveChanged += RefreshCurrencies;
            }
            RefreshCurrencies();
        }

        private void OnDisable()
        {
            if (SaveManager.Instance != null)
            {
                SaveManager.Instance.OnSaveChanged -= RefreshCurrencies;
            }
        }

        public void ShowMainMenu()
        {
            SetActivePanel(panelMainMenu);
        }

        public void ShowArenas()
        {
            SetActivePanel(panelArenaSelect);
        }

        public void ShowForge()
        {
            SetActivePanel(panelForge);
        }

        public void OpenSettings()
        {
            CombatEvents.RaiseUiClick();
            if (modalSettings != null) modalSettings.Open();
        }

        public void RefreshCurrencies()
        {
            if (SaveManager.Instance == null) return;
            string goldStr = SaveManager.Instance.Data.gold.ToString();
            string shardStr = SaveManager.Instance.Data.shards.ToString();

            if (goldLabels != null)
            {
                foreach (TMP_Text lbl in goldLabels)
                {
                    if (lbl != null) lbl.text = goldStr;
                }
            }

            if (shardLabels != null)
            {
                foreach (TMP_Text lbl in shardLabels)
                {
                    if (lbl != null) lbl.text = shardStr;
                }
            }
        }

        private void SetActivePanel(GameObject active)
        {
            CombatEvents.RaiseUiClick();
            if (panelMainMenu != null) panelMainMenu.SetActive(active == panelMainMenu);
            if (panelArenaSelect != null) panelArenaSelect.SetActive(active == panelArenaSelect);
            if (panelForge != null) panelForge.SetActive(active == panelForge);
            if (modalSettings != null) modalSettings.Close();
        }
    }
}
