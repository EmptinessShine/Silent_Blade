using SilentBlade.Ads;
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
    /// End-of-duel Victory / Defeat modal with strict AdMob callback rewards (2x Gold / Second Wind).
    /// </summary>
    public class ResultModalView : MonoBehaviour
    {
        [SerializeField] private TMP_Text titleLabel;
        [SerializeField] private TMP_Text rewardLabel;
        [SerializeField] private Button btnAdReward;
        [SerializeField] private TMP_Text adRewardLabel;
        [SerializeField] private Button btnPrimary;
        [SerializeField] private TMP_Text primaryLabel;
        [SerializeField] private Button btnForge;
        [SerializeField] private Button btnArenas;
        [SerializeField] private CombatHUDController combatHud;
        [SerializeField] private string mainMenuSceneName = "Scene_MainMenu";

        private bool _isVictory;
        private bool _adClaimedThisMatch;
        private bool _secondWindUsedThisMatch;

        public void Configure(
            TMP_Text title,
            TMP_Text reward,
            Button adBtn,
            TMP_Text adText,
            Button primaryBtn,
            TMP_Text primaryText,
            Button forgeBtn,
            Button arenasBtn,
            CombatHUDController hud)
        {
            titleLabel = title;
            rewardLabel = reward;
            btnAdReward = adBtn;
            adRewardLabel = adText;
            btnPrimary = primaryBtn;
            primaryLabel = primaryText;
            btnForge = forgeBtn;
            btnArenas = arenasBtn;
            combatHud = hud;
        }

        private void OnEnable()
        {
            AdMobTestRewardedService.AvailabilityChanged += Refresh;
            if (btnAdReward != null) btnAdReward.onClick.AddListener(HandleAdReward);
            if (btnPrimary != null) btnPrimary.onClick.AddListener(HandlePrimary);
            if (btnForge != null) btnForge.onClick.AddListener(() => GoToMenuPanel("forge"));
            if (btnArenas != null) btnArenas.onClick.AddListener(() => GoToMenuPanel("arenas"));
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;
        }

        private void OnDisable()
        {
            AdMobTestRewardedService.AvailabilityChanged -= Refresh;
            if (btnAdReward != null) btnAdReward.onClick.RemoveListener(HandleAdReward);
            if (btnPrimary != null) btnPrimary.onClick.RemoveListener(HandlePrimary);
            if (btnForge != null) btnForge.onClick.RemoveAllListeners();
            if (btnArenas != null) btnArenas.onClick.RemoveAllListeners();
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        public void Show(bool victory)
        {
            _isVictory = victory;
            OpponentData opp = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;
            if (victory && opp != null && SaveManager.Instance != null)
            {
                SaveManager.Instance.AddGold(opp.goldReward);
                SaveManager.Instance.AddShards(opp.shardReward);
                int count = GameSessionState.Instance.Opponents.Count;
                SaveManager.Instance.MarkOpponentDefeated(opp.id, count);
            }

            gameObject.SetActive(true);
            Refresh();
        }

        private void OnLangChanged(LanguageCode _) => Refresh();

        public void Refresh()
        {
            if (LocalizationManager.Instance == null) return;
            OpponentData opp = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;

            bool campaignDone = IsCampaignComplete(opp);
            if (titleLabel != null)
            {
                titleLabel.text = LocalizationManager.Instance.Get(
                    campaignDone ? "ui.result.campaign_complete" : _isVictory ? "ui.result.victory" : "ui.result.defeat");
                titleLabel.color = _isVictory
                    ? new Color(0.90f, 0.72f, 0.36f, 1f)
                    : new Color(0.72f, 0.16f, 0.18f, 1f);
            }

            if (rewardLabel != null && opp != null)
            {
                string oppName = LocalizationManager.Instance.Get(opp.nameKey);
                rewardLabel.text = _isVictory
                    ? $"{oppName} · +{opp.goldReward} G · +{opp.shardReward} S"
                    : $"{oppName} · +0 G";
            }

            bool ready = AdMobTestRewardedService.Instance?.IsRewardedReady == true;
            if (_isVictory)
            {
                if (btnAdReward != null) btnAdReward.interactable = ready && !_adClaimedThisMatch;
                if (adRewardLabel != null)
                {
                    adRewardLabel.text = LocalizationManager.Instance.Get(
                        _adClaimedThisMatch ? "ui.result.claimed" : ready ? "ui.result.double_gold" : "ui.ad.unavailable");
                }
                if (primaryLabel != null) primaryLabel.text = LocalizationManager.Instance.Get(campaignDone ? "ui.result.to_menu" : "ui.result.next");
            }
            else
            {
                if (btnAdReward != null) btnAdReward.interactable = ready && !_secondWindUsedThisMatch;
                if (adRewardLabel != null)
                {
                    adRewardLabel.text = LocalizationManager.Instance.Get(
                        _secondWindUsedThisMatch ? "ui.result.claimed" : ready ? "ui.result.second_wind" : "ui.ad.unavailable");
                }
                if (primaryLabel != null) primaryLabel.text = LocalizationManager.Instance.Get("ui.result.retry");
            }
        }

        private void HandleAdReward()
        {
            CombatEvents.RaiseUiClick();
            if (AdMobTestRewardedService.Instance == null) return;
            OpponentData opp = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;

            if (_isVictory && !_adClaimedThisMatch)
            {
                if (btnAdReward != null) btnAdReward.interactable = false;
                AdMobTestRewardedService.Instance.ShowRewardedAd(
                    onRewardEarned: () =>
                    {
                        _adClaimedThisMatch = true;
                        if (opp != null) SaveManager.Instance?.AddGold(opp.goldReward);
                        CombatEvents.RaiseUpgradePurchased();
                        Refresh();
                    },
                    onClosedWithoutReward: Refresh);
            }
            else if (!_isVictory && !_secondWindUsedThisMatch)
            {
                if (btnAdReward != null) btnAdReward.interactable = false;
                AdMobTestRewardedService.Instance.ShowRewardedAd(
                    onRewardEarned: () =>
                    {
                        _secondWindUsedThisMatch = true;
                        gameObject.SetActive(false);
                        combatHud?.ApplySecondWindRestore(0.4f);
                    },
                    onClosedWithoutReward: Refresh);
            }
        }

        private void HandlePrimary()
        {
            CombatEvents.RaiseUiClick();
            if (IsCampaignComplete(GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null))
            {
                // The last boss is down: the campaign ends in the main menu instead of replaying him.
                if (GameSessionState.Instance != null) GameSessionState.Instance.PendingMenuPanel = null;
                SceneManager.LoadScene(mainMenuSceneName);
                return;
            }
            if (_isVictory && GameSessionState.Instance != null)
            {
                int currentId = GameSessionState.Instance.SelectedOpponent != null
                    ? GameSessionState.Instance.SelectedOpponent.id
                    : 0;
                int nextId = Mathf.Min(currentId + 1, Mathf.Max(0, GameSessionState.Instance.Opponents.Count - 1));
                if (!GameSessionState.Instance.SelectOpponent(nextId)) return;
            }
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// <summary>True after beating the last opponent of the roster (the final boss).</summary>
        private bool IsCampaignComplete(OpponentData opp)
        {
            if (!_isVictory || opp == null || GameSessionState.Instance == null) return false;
            int lastId = -1;
            foreach (OpponentData o in GameSessionState.Instance.Opponents)
                if (o != null && o.id > lastId) lastId = o.id;
            return opp.id == lastId;
        }

        private void GoToMenuPanel(string panelKey)
        {
            CombatEvents.RaiseUiClick();
            if (GameSessionState.Instance != null) GameSessionState.Instance.PendingMenuPanel = panelKey;
            SceneManager.LoadScene(mainMenuSceneName);
        }
    }
}
