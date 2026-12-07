using System;
using SilentBlade.Ads;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Localization;
using SilentBlade.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Forge upgrades screen reading UpgradeConfig and granting AdMob Shard Chest strictly in callback.
    /// </summary>
    public class ForgeView : MonoBehaviour
    {
        [Serializable]
        public class UpgradeCardSlot
        {
            public string trackId;
            public TMP_Text titleLabel;
            public TMP_Text descLabel;
            public TMP_Text levelLabel;
            public TMP_Text buttonLabel;
            public Button upgradeButton;
        }

        [SerializeField] private UINavigationController navigation;
        [SerializeField] private Button btnBack;
        [SerializeField] private UpgradeCardSlot[] slots = new UpgradeCardSlot[3];
        [SerializeField] private Button btnAdShardChest;
        [SerializeField] private TMP_Text adShardBtnLabel;

        public void Configure(
            UINavigationController nav,
            Button back,
            UpgradeCardSlot[] cardSlots,
            Button adChestBtn,
            TMP_Text adChestLabel)
        {
            navigation = nav;
            btnBack = back;
            slots = cardSlots;
            btnAdShardChest = adChestBtn;
            adShardBtnLabel = adChestLabel;
        }

        private void OnEnable()
        {
            if (btnBack != null) btnBack.onClick.AddListener(HandleBack);
            if (btnAdShardChest != null) btnAdShardChest.onClick.AddListener(HandleAdShardChest);
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged += Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;
            Refresh();
        }

        private void OnDisable()
        {
            if (btnBack != null) btnBack.onClick.RemoveListener(HandleBack);
            if (btnAdShardChest != null) btnAdShardChest.onClick.RemoveListener(HandleAdShardChest);
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged -= Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        private void OnLangChanged(LanguageCode _) => Refresh();

        public void Refresh()
        {
            if (SaveManager.Instance == null || LocalizationManager.Instance == null) return;
            UpgradeConfig cfg = GameSessionState.Instance != null ? GameSessionState.Instance.UpgradeConfig : null;
            if (cfg == null) return;

            foreach (UpgradeCardSlot slot in slots)
            {
                if (slot == null) continue;
                UpgradeConfig.UpgradeTrack track = cfg.GetTrack(slot.trackId);
                if (track == null) continue;

                int lvl = SaveManager.Instance.GetUpgradeLevel(track.id);
                bool maxed = lvl >= track.goldCosts.Length;
                int nextCost = maxed ? 0 : track.goldCosts[lvl];

                if (slot.titleLabel != null) slot.titleLabel.text = LocalizationManager.Instance.Get(track.titleKey);
                if (slot.descLabel != null) slot.descLabel.text = LocalizationManager.Instance.Get(track.descriptionKey);
                if (slot.levelLabel != null)
                {
                    slot.levelLabel.text = $"{LocalizationManager.Instance.Get("ui.forge.level")} {lvl}/{track.goldCosts.Length}";
                }

                if (slot.buttonLabel != null)
                {
                    slot.buttonLabel.text = maxed
                        ? LocalizationManager.Instance.Get("ui.forge.max")
                        : $"{LocalizationManager.Instance.Get("ui.forge.upgrade")} ({nextCost} G)";
                }

                if (slot.upgradeButton != null)
                {
                    slot.upgradeButton.interactable = !maxed && SaveManager.Instance.Data.gold >= nextCost;
                    slot.upgradeButton.onClick.RemoveAllListeners();
                    string capturedId = track.id;
                    slot.upgradeButton.onClick.AddListener(() => TryPurchaseUpgrade(capturedId));
                }
            }

            if (adShardBtnLabel != null)
            {
                adShardBtnLabel.text = LocalizationManager.Instance.Get("ui.forge.chest_btn");
            }
        }

        private void TryPurchaseUpgrade(string trackId)
        {
            if (SaveManager.Instance == null || GameSessionState.Instance == null) return;
            UpgradeConfig cfg = GameSessionState.Instance.UpgradeConfig;
            UpgradeConfig.UpgradeTrack track = cfg != null ? cfg.GetTrack(trackId) : null;
            if (track == null) return;

            int lvl = SaveManager.Instance.GetUpgradeLevel(trackId);
            if (lvl >= track.goldCosts.Length) return;
            int cost = track.goldCosts[lvl];

            if (!SaveManager.Instance.SpendGold(cost)) return;
            SaveManager.Instance.SetUpgradeLevel(trackId, lvl + 1);
            CombatEvents.RaiseUpgradePurchased();
            Refresh();
        }

        private void HandleAdShardChest()
        {
            CombatEvents.RaiseUiClick();
            if (AdMobTestRewardedService.Instance == null) return;

            if (btnAdShardChest != null) btnAdShardChest.interactable = false;
            AdMobTestRewardedService.Instance.ShowRewardedAd(
                onRewardEarned: () =>
                {
                    SaveManager.Instance?.AddShards(5);
                    CombatEvents.RaiseUpgradePurchased();
                    if (btnAdShardChest != null) btnAdShardChest.interactable = true;
                    Refresh();
                },
                onClosedWithoutReward: () =>
                {
                    if (btnAdShardChest != null) btnAdShardChest.interactable = true;
                });
        }

        private void HandleBack() => navigation?.ShowMainMenu();
    }
}
