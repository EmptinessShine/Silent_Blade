using System;
using System.Collections.Generic;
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
    /// Act I / Act II opponent map screen reading OpponentData ScriptableObjects.
    /// </summary>
    public class ArenaSelectView : MonoBehaviour
    {
        [Serializable]
        public class OpponentCardSlot
        {
            public Button button;
            public Image borderImage;
            public Image portrait;
            public GameObject bossIcon;
            public TMP_Text arenaLabel;
            public TMP_Text nameLabel;
            public TMP_Text statusLabel;
            public TMP_Text rewardLabel;
        }

        [SerializeField] private UINavigationController navigation;
        [SerializeField] private Button btnBack;
        [SerializeField] private Button btnTabAct1;
        [SerializeField] private Button btnTabAct2;
        [SerializeField] private OpponentCardSlot[] cardSlots = new OpponentCardSlot[4];
        [SerializeField] private TMP_Text detailNameLabel;
        [SerializeField] private TMP_Text detailDescLabel;
        [SerializeField] private TMP_Text detailRewardLabel;
        [SerializeField] private Button btnStartDuel;
        [SerializeField] private Sprite cardFrameSprite;
        [SerializeField] private Sprite cardSelectedSprite;
        [SerializeField] private Sprite cardBossSprite;
        [SerializeField] private string duelSceneName = "Scene_Duel";

        private int _activeAct = 1;
        private int _selectedOpponentId = 0;

        public void Configure(
            UINavigationController nav,
            Button back,
            Button act1,
            Button act2,
            OpponentCardSlot[] slots,
            TMP_Text detailName,
            TMP_Text detailDesc,
            TMP_Text detailReward,
            Button startDuel,
            Sprite frameSprite = null,
            Sprite selectedSprite = null,
            Sprite bossSprite = null)
        {
            navigation = nav;
            btnBack = back;
            btnTabAct1 = act1;
            btnTabAct2 = act2;
            cardSlots = slots;
            detailNameLabel = detailName;
            detailDescLabel = detailDesc;
            detailRewardLabel = detailReward;
            btnStartDuel = startDuel;
            cardFrameSprite = frameSprite;
            cardSelectedSprite = selectedSprite;
            cardBossSprite = bossSprite;
        }

        private void OnEnable()
        {
            if (btnBack != null) btnBack.onClick.AddListener(HandleBack);
            if (btnTabAct1 != null) btnTabAct1.onClick.AddListener(() => SelectAct(1));
            if (btnTabAct2 != null) btnTabAct2.onClick.AddListener(() => SelectAct(2));
            if (btnStartDuel != null) btnStartDuel.onClick.AddListener(HandleStartDuel);

            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;

            if (SaveManager.Instance != null)
            {
                _selectedOpponentId = SaveManager.Instance.Data.unlockedOpponentIndex;
                _activeAct = _selectedOpponentId >= 4 ? 2 : 1;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (btnBack != null) btnBack.onClick.RemoveListener(HandleBack);
            if (btnTabAct1 != null) btnTabAct1.onClick.RemoveAllListeners();
            if (btnTabAct2 != null) btnTabAct2.onClick.RemoveAllListeners();
            if (btnStartDuel != null) btnStartDuel.onClick.RemoveListener(HandleStartDuel);

            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        private void OnLangChanged(LanguageCode _) => Refresh();

        private void SelectAct(int act)
        {
            CombatEvents.RaiseUiClick();
            if (act == 2 && !ActTwoUnlocked) return;
            _activeAct = act;
            List<OpponentData> list = GetOpponentsForAct(act);
            if (list.Count > 0) _selectedOpponentId = list[0].id;
            Refresh();
        }

        private static bool ActTwoUnlocked => (SaveManager.Instance?.Data.unlockedOpponentIndex ?? 0) >= 4;

        public void Refresh()
        {
            if (GameSessionState.Instance == null || LocalizationManager.Instance == null) return;

            if (btnTabAct2 != null) btnTabAct2.interactable = ActTwoUnlocked;
            UpdateTabVisuals();
            List<OpponentData> actOpps = GetOpponentsForAct(_activeAct);
            int unlocked = SaveManager.Instance != null ? SaveManager.Instance.Data.unlockedOpponentIndex : 0;

            for (int i = 0; i < cardSlots.Length; i++)
            {
                OpponentCardSlot slot = cardSlots[i];
                if (slot == null || slot.button == null) continue;

                if (i >= actOpps.Count)
                {
                    slot.button.gameObject.SetActive(false);
                    continue;
                }

                OpponentData opp = actOpps[i];
                slot.button.gameObject.SetActive(true);
                slot.button.interactable = opp.id <= unlocked;
                int capturedId = opp.id;
                slot.button.onClick.RemoveAllListeners();
                slot.button.onClick.AddListener(() =>
                {
                    CombatEvents.RaiseUiClick();
                    if (!slot.button.interactable) return;
                    _selectedOpponentId = capturedId;
                    Refresh();
                });

                if (slot.portrait != null)
                {
                    slot.portrait.sprite = opp.portrait;
                    slot.portrait.enabled = opp.portrait != null;
                    slot.portrait.color = slot.button.interactable
                        ? Color.white
                        : new Color(0.78f, 0.78f, 0.82f, 0.85f);
                }
                if (slot.bossIcon != null) slot.bossIcon.SetActive(opp.isBoss);
                if (slot.arenaLabel != null) slot.arenaLabel.text = LocalizationManager.Instance.Get(opp.arenaKey);
                if (slot.nameLabel != null)
                {
                    string baseName = LocalizationManager.Instance.Get(opp.nameKey);
                    slot.nameLabel.text = opp.isBoss
                        ? $"[{LocalizationManager.Instance.Get("ui.arenas.boss")}] {baseName}"
                        : baseName;
                }

                if (slot.statusLabel != null)
                {
                    string statusKey = opp.id < unlocked
                        ? "ui.arenas.defeated"
                        : opp.id == unlocked ? "ui.arenas.next" : "ui.arenas.locked";
                    slot.statusLabel.text = LocalizationManager.Instance.Get(statusKey);
                    slot.statusLabel.color = opp.id < unlocked
                        ? new Color(0.42f, 0.84f, 0.52f, 1f)
                        : opp.id == unlocked
                            ? new Color(0.92f, 0.74f, 0.36f, 1f)
                            : new Color(0.60f, 0.56f, 0.52f, 0.85f);
                }

                if (slot.rewardLabel != null) slot.rewardLabel.text = $"+{opp.goldReward} G  ·  +{opp.shardReward} S";

                if (slot.borderImage != null)
                {
                    bool isSelected = opp.id == _selectedOpponentId;
                    if (cardFrameSprite != null && cardSelectedSprite != null)
                    {
                        slot.borderImage.sprite = isSelected
                            ? cardSelectedSprite
                            : (opp.isBoss && cardBossSprite != null ? cardBossSprite : cardFrameSprite);
                        slot.borderImage.type = Image.Type.Sliced;
                        slot.borderImage.pixelsPerUnitMultiplier = 2f;
                        slot.borderImage.color = opp.id <= unlocked
                            ? Color.white
                            : new Color(0.62f, 0.60f, 0.65f, 0.88f);
                    }
                    else
                    {
                        slot.borderImage.color = isSelected
                            ? new Color(0.90f, 0.72f, 0.36f, 1f)
                            : opp.id <= unlocked
                                ? new Color(0.55f, 0.43f, 0.27f, 0.85f)
                                : new Color(0.23f, 0.21f, 0.25f, 0.7f);
                    }
                }
            }

            OpponentData selected = GameSessionState.Instance.GetOpponentById(_selectedOpponentId);
            if (selected != null)
            {
                if (detailNameLabel != null)
                {
                    detailNameLabel.text = $"{LocalizationManager.Instance.Get(selected.nameKey)}  ·  {LocalizationManager.Instance.Get(selected.arenaKey)}";
                }
                if (detailDescLabel != null) detailDescLabel.text = LocalizationManager.Instance.Get(selected.descriptionKey);
                if (detailRewardLabel != null)
                {
                    string rw = LocalizationManager.Instance.Get("ui.arenas.reward");
                    detailRewardLabel.text = $"{rw} +{selected.goldReward} G · +{selected.shardReward} S";
                }
                if (btnStartDuel != null) btnStartDuel.interactable = selected.id <= unlocked;
            }
        }

        private List<OpponentData> GetOpponentsForAct(int act)
        {
            var result = new List<OpponentData>();
            if (GameSessionState.Instance == null) return result;
            foreach (OpponentData opp in GameSessionState.Instance.Opponents)
            {
                if (opp != null && opp.actIndex == act) result.Add(opp);
            }
            return result;
        }

        private void UpdateTabVisuals()
        {
            if (btnTabAct1 != null && btnTabAct1.targetGraphic != null)
            {
                btnTabAct1.targetGraphic.color = _activeAct == 1
                    ? new Color(0.88f, 0.28f, 0.26f, 1f)
                    : new Color(0.38f, 0.34f, 0.42f, 0.9f);
            }
            if (btnTabAct2 != null && btnTabAct2.targetGraphic != null)
            {
                btnTabAct2.targetGraphic.color = _activeAct == 2
                    ? new Color(0.88f, 0.28f, 0.26f, 1f)
                    : new Color(0.38f, 0.34f, 0.42f, 0.9f);
            }
        }

        private void HandleBack() => navigation?.ShowMainMenu();

        private void HandleStartDuel()
        {
            CombatEvents.RaiseUiClick();
            if (!GameSessionState.Instance || !GameSessionState.Instance.SelectOpponent(_selectedOpponentId)) return;
            SceneManager.LoadScene(duelSceneName);
        }
    }
}
