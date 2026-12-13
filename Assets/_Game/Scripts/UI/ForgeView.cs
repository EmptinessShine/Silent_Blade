using System;
using System.Collections.Generic;
using SilentBlade.Ads;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Localization;
using SilentBlade.Player;
using SilentBlade.Save;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Interactive Forge upgrades screen with card selection, tier progress pips,
    /// live stat deltas, anvil spark bursts, and Shard Chest reward hook.
    /// </summary>
    public class ForgeView : MonoBehaviour
    {
        [Serializable]
        public class UpgradeCardSlot
        {
            public string trackId;
            public RectTransform cardRoot;
            public Image cardBackground;
            public Button selectButton;
            public Image[] tierPips = new Image[3];
            public TMP_Text titleLabel;
            public TMP_Text descLabel;
            public TMP_Text statDeltaLabel;
            public TMP_Text levelLabel;
            public TMP_Text buttonLabel;
            public Button upgradeButton;
        }

        private struct SparkParticle
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Vel;
            public float Life;
            public float MaxLife;
        }

        [SerializeField] private UINavigationController navigation;
        [SerializeField] private Button btnBack;
        [SerializeField] private UpgradeCardSlot[] slots = new UpgradeCardSlot[3];
        [SerializeField] private TMP_Text knightStatsSummaryLabel;
        [SerializeField] private TMP_Text feedbackToastLabel;
        [SerializeField] private Button btnAdShardChest;
        [SerializeField] private TMP_Text adShardBtnLabel;
        [SerializeField] private Sprite cardFrameSprite;
        [SerializeField] private Sprite cardSelectedSprite;
        [SerializeField] private Sprite sparkSprite;

        private string _focusedTrackId = "blade";
        private float _toastTimer;
        private readonly float[] _cardPunch = new float[3];
        private SparkParticle[] _sparks;
        private RectTransform _sparkLayer;

        /// <summary>"&lt; Equipped: name &gt;" picker on the blade and armor cards, built at runtime.</summary>
        private sealed class EquipPicker
        {
            public string TrackId;
            public Image Preview;
            public TMP_Text Label;
            public Button Prev, Next;
        }

        private readonly List<EquipPicker> _pickers = new List<EquipPicker>();
        private HeroWardrobe _wardrobe;

        public void Configure(
            UINavigationController nav,
            Button back,
            UpgradeCardSlot[] cardSlots,
            Button adChestBtn,
            TMP_Text adChestLabel,
            TMP_Text statsSummary = null,
            TMP_Text toastLabel = null,
            Sprite frameSprite = null,
            Sprite selectedSprite = null,
            Sprite anvilSparkSprite = null)
        {
            navigation = nav;
            btnBack = back;
            slots = cardSlots;
            btnAdShardChest = adChestBtn;
            adShardBtnLabel = adChestLabel;
            knightStatsSummaryLabel = statsSummary;
            feedbackToastLabel = toastLabel;
            cardFrameSprite = frameSprite;
            cardSelectedSprite = selectedSprite;
            sparkSprite = anvilSparkSprite;
        }

        private void Awake()
        {
            BuildSparkPool();
            BuildEquipPickers();
        }

        private void OnEnable()
        {
            AdMobTestRewardedService.AvailabilityChanged += RefreshAdButton;
            if (btnBack != null) btnBack.onClick.AddListener(HandleBack);
            if (btnAdShardChest != null) btnAdShardChest.onClick.AddListener(HandleAdShardChest);
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged += Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;
            if (feedbackToastLabel != null) feedbackToastLabel.gameObject.SetActive(false);
            Refresh();
        }

        private void OnDisable()
        {
            AdMobTestRewardedService.AvailabilityChanged -= RefreshAdButton;
            if (btnBack != null) btnBack.onClick.RemoveListener(HandleBack);
            if (btnAdShardChest != null) btnAdShardChest.onClick.RemoveListener(HandleAdShardChest);
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged -= Refresh;
            if (LocalizationManager.Instance != null) LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < slots.Length && i < _cardPunch.Length; i++)
            {
                if (_cardPunch[i] > 0f && slots[i]?.cardRoot != null)
                {
                    _cardPunch[i] = Mathf.Max(0f, _cardPunch[i] - dt * 4f);
                    float s = 1f + _cardPunch[i] * 0.06f;
                    slots[i].cardRoot.localScale = new Vector3(s, s, 1f);
                }
            }

            if (_toastTimer > 0f && feedbackToastLabel != null)
            {
                _toastTimer -= dt;
                Color c = feedbackToastLabel.color;
                c.a = Mathf.Clamp01(_toastTimer * 1.4f);
                feedbackToastLabel.color = c;
                if (_toastTimer <= 0f) feedbackToastLabel.gameObject.SetActive(false);
            }

            if (_sparks != null)
            {
                for (int i = 0; i < _sparks.Length; i++)
                {
                    SparkParticle sp = _sparks[i];
                    if (sp.Life <= 0f || sp.Rect == null) continue;
                    sp.Life -= dt;
                    sp.Vel.y -= 520f * dt;
                    sp.Rect.anchoredPosition += sp.Vel * dt;
                    Color c = sp.Image.color;
                    c.a = Mathf.Clamp01(sp.Life / Mathf.Max(0.01f, sp.MaxLife));
                    sp.Image.color = c;
                    if (sp.Life <= 0f) sp.Image.gameObject.SetActive(false);
                    _sparks[i] = sp;
                }
            }
        }

        private void OnLangChanged(LanguageCode _) => Refresh();

        public void Refresh()
        {
            if (SaveManager.Instance == null || LocalizationManager.Instance == null) return;
            UpgradeConfig cfg = GameSessionState.Instance != null ? GameSessionState.Instance.UpgradeConfig : null;
            if (cfg == null) return;

            for (int idx = 0; idx < slots.Length; idx++)
            {
                UpgradeCardSlot slot = slots[idx];
                if (slot == null) continue;
                UpgradeConfig.UpgradeTrack track = cfg.GetTrack(slot.trackId);
                if (track == null) continue;

                int lvl = SaveManager.Instance.GetUpgradeLevel(track.id);
                int maxLvl = track.goldCosts.Length;
                bool maxed = lvl >= maxLvl;
                int nextCost = maxed ? 0 : track.goldCosts[lvl];
                bool isFocused = slot.trackId == _focusedTrackId;

                if (slot.cardBackground != null && cardFrameSprite != null && cardSelectedSprite != null)
                {
                    slot.cardBackground.sprite = isFocused ? cardSelectedSprite : cardFrameSprite;
                    slot.cardBackground.type = Image.Type.Sliced;
                    slot.cardBackground.pixelsPerUnitMultiplier = 2f;
                    slot.cardBackground.color = Color.white;
                }

                if (slot.selectButton != null)
                {
                    slot.selectButton.onClick.RemoveAllListeners();
                    string capturedFocus = track.id;
                    int capturedIdx = idx;
                    slot.selectButton.onClick.AddListener(() =>
                    {
                        CombatEvents.RaiseUiClick();
                        _focusedTrackId = capturedFocus;
                        if (capturedIdx < _cardPunch.Length) _cardPunch[capturedIdx] = 0.6f;
                        Refresh();
                    });
                }

                if (slot.tierPips != null)
                {
                    Color filledCol = new Color(0.92f, 0.72f, 0.34f, 1f);
                    Color emptyCol = new Color(0.16f, 0.14f, 0.20f, 1f);
                    for (int p = 0; p < slot.tierPips.Length; p++)
                    {
                        if (slot.tierPips[p] != null)
                        {
                            slot.tierPips[p].color = p < lvl ? filledCol : emptyCol;
                        }
                    }
                }

                if (slot.titleLabel != null) slot.titleLabel.text = LocalizationManager.Instance.Get(track.titleKey);
                if (slot.descLabel != null) slot.descLabel.text = LocalizationManager.Instance.Get(track.descriptionKey);

                int stepPct = Mathf.RoundToInt(track.bonusPerLevel * 100f);
                int curPct = lvl * stepPct;
                int nextPct = (lvl + 1) * stepPct;
                if (slot.statDeltaLabel != null)
                {
                    slot.statDeltaLabel.text = maxed
                        ? string.Format(LocalizationManager.Instance.Get("ui.forge.maxed_stat"), curPct)
                        : string.Format(LocalizationManager.Instance.Get("ui.forge.current_next"), curPct, nextPct);
                }

                if (slot.levelLabel != null)
                {
                    slot.levelLabel.text = $"{LocalizationManager.Instance.Get("ui.forge.level")} {lvl}/{maxLvl}";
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
                    int capturedSlotIdx = idx;
                    slot.upgradeButton.onClick.AddListener(() => TryPurchaseUpgrade(capturedId, capturedSlotIdx));
                }
            }

            RefreshEquipPickers();

            if (knightStatsSummaryLabel != null)
            {
                int dmgTotal = 100 + SaveManager.Instance.Data.bladeLevel * 5;
                int hpTotal = Mathf.RoundToInt(100 * (1f + SaveManager.Instance.Data.armorLevel * 0.05f));
                int blightBonus = SaveManager.Instance.Data.blightLevel * 10;
                string prefix = LocalizationManager.Instance.Get("ui.forge.summary");
                knightStatsSummaryLabel.text = $"{prefix}:  {dmgTotal}% ATK  ·  {hpTotal} HP  ·  +{blightBonus}% {LocalizationManager.Instance.Get("ui.combat.blight")}";
            }

            RefreshAdButton();
        }

        private void RefreshAdButton()
        {
            bool ready = AdMobTestRewardedService.Instance?.IsRewardedReady == true;
            if (btnAdShardChest != null) btnAdShardChest.interactable = ready;
            if (adShardBtnLabel != null && LocalizationManager.Instance != null)
                adShardBtnLabel.text = LocalizationManager.Instance.Get(ready ? "ui.forge.chest_btn" : "ui.ad.unavailable");
        }

        private void TryPurchaseUpgrade(string trackId, int slotIdx)
        {
            if (SaveManager.Instance == null || GameSessionState.Instance == null) return;
            UpgradeConfig cfg = GameSessionState.Instance.UpgradeConfig;
            UpgradeConfig.UpgradeTrack track = cfg != null ? cfg.GetTrack(trackId) : null;
            if (track == null) return;

            int lvl = SaveManager.Instance.GetUpgradeLevel(trackId);
            if (lvl >= track.goldCosts.Length) return;
            int cost = track.goldCosts[lvl];

            if (!SaveManager.Instance.SpendGold(cost)) return;
            _focusedTrackId = trackId;
            SaveManager.Instance.SetUpgradeLevel(trackId, lvl + 1);
            CombatEvents.RaiseUpgradePurchased();

            if (slotIdx >= 0 && slotIdx < _cardPunch.Length) _cardPunch[slotIdx] = 1f;
            if (slotIdx >= 0 && slotIdx < slots.Length && slots[slotIdx]?.cardRoot != null)
            {
                TriggerSparks(slots[slotIdx].cardRoot);
            }
            ShowToast(LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("ui.forge.upgraded_toast") : "Forged!");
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
                    if (btnAdShardChest != null)
                    {
                        TriggerSparks(btnAdShardChest.GetComponent<RectTransform>());
                    }
                    ShowToast(LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("ui.forge.chest_claimed") : "+5 Shards!");
                    Refresh();
                },
                onClosedWithoutReward: RefreshAdButton);
        }

        private void ShowToast(string message)
        {
            if (feedbackToastLabel == null) return;
            feedbackToastLabel.text = message;
            feedbackToastLabel.color = new Color(0.94f, 0.78f, 0.38f, 1f);
            feedbackToastLabel.gameObject.SetActive(true);
            _toastTimer = 1.4f;
        }

        private void BuildSparkPool()
        {
            GameObject layerGo = new GameObject("AnvilSparksLayer", typeof(RectTransform));
            layerGo.transform.SetParent(transform, false);
            _sparkLayer = layerGo.GetComponent<RectTransform>();
            _sparkLayer.anchorMin = Vector2.zero;
            _sparkLayer.anchorMax = Vector2.one;
            _sparkLayer.offsetMin = Vector2.zero;
            _sparkLayer.offsetMax = Vector2.zero;

            _sparks = new SparkParticle[16];
            for (int i = 0; i < _sparks.Length; i++)
            {
                GameObject go = new GameObject($"Spark_{i:00}", typeof(RectTransform), typeof(Image));
                go.transform.SetParent(_sparkLayer, false);
                RectTransform rt = go.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(18f, 18f);
                Image img = go.GetComponent<Image>();
                img.sprite = sparkSprite;
                img.raycastTarget = false;
                go.SetActive(false);
                _sparks[i] = new SparkParticle { Rect = rt, Image = img };
            }
        }

        private void TriggerSparks(RectTransform source)
        {
            if (_sparks == null || _sparkLayer == null || sparkSprite == null || source == null) return;
            Vector2 localOrigin = _sparkLayer.InverseTransformPoint(source.position);

            for (int i = 0; i < _sparks.Length; i++)
            {
                float angle = (i / (float)_sparks.Length) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.2f, 0.2f);
                float speed = UnityEngine.Random.Range(180f, 380f);
                SparkParticle sp = _sparks[i];
                sp.Rect.anchoredPosition = localOrigin;
                sp.Vel = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed + 160f);
                sp.MaxLife = UnityEngine.Random.Range(0.45f, 0.80f);
                sp.Life = sp.MaxLife;
                sp.Image.sprite = sparkSprite;
                sp.Image.color = (i % 2 == 0) ? new Color(1f, 0.72f, 0.26f, 1f) : new Color(0.95f, 0.34f, 0.16f, 1f);
                sp.Image.gameObject.SetActive(true);
                _sparks[i] = sp;
            }
        }

        // ---------- Equipped gear picker ----------

        private void BuildEquipPickers()
        {
            _wardrobe = Resources.Load<HeroWardrobe>(HeroWardrobe.ResourcesPath);
            if (slots == null) return;
            foreach (UpgradeCardSlot slot in slots)
            {
                if (slot == null || slot.cardRoot == null) continue;
                if (slot.trackId != "blade" && slot.trackId != "armor") continue;
                TMP_Text style = slot.levelLabel != null ? slot.levelLabel : slot.titleLabel;
                var picker = new EquipPicker { TrackId = slot.trackId };

                var previewGo = new GameObject("EquipPreview", typeof(RectTransform), typeof(Image));
                previewGo.transform.SetParent(slot.cardRoot, false);
                Place(previewGo.GetComponent<RectTransform>(), 0.5f, 0.5f, 0.5f, 0.5f, new Vector2(-56, 150), new Vector2(56, 262));
                picker.Preview = previewGo.GetComponent<Image>();
                picker.Preview.preserveAspect = true;
                picker.Preview.raycastTarget = false;

                var row = new GameObject("EquipPicker", typeof(RectTransform));
                row.transform.SetParent(slot.cardRoot, false);
                Place((RectTransform)row.transform, 0, 0.5f, 1, 0.5f, new Vector2(26, 88), new Vector2(-26, 140));

                picker.Prev = ArrowButton(row.transform, "Btn_PrevGear", "<", style, true);
                picker.Next = ArrowButton(row.transform, "Btn_NextGear", ">", style, false);
                picker.Label = NewText(row.transform, "EquippedLabel", style, 22f, new Color(0.93f, 0.88f, 0.78f, 1f));
                Place(picker.Label.rectTransform, 0, 0, 1, 1, new Vector2(70, 0), new Vector2(-70, 0));

                string id = slot.trackId;
                picker.Prev.onClick.AddListener(() => StepEquipped(id, -1));
                picker.Next.onClick.AddListener(() => StepEquipped(id, +1));
                _pickers.Add(picker);
            }
        }

        private void RefreshEquipPickers()
        {
            SaveManager save = SaveManager.Instance;
            if (save == null) return;
            foreach (EquipPicker p in _pickers)
            {
                int owned = save.GetUpgradeLevel(p.TrackId);
                int worn = save.GetEquippedLevel(p.TrackId);
                string name = LocalizationManager.Instance != null ? LocalizationManager.Instance.Get($"gear.{p.TrackId}.{worn}") : $"{worn}";
                string prefix = LocalizationManager.Instance != null ? LocalizationManager.Instance.Get("ui.forge.equipped") : "Equipped";
                p.Label.text = $"{prefix}: {name}";
                p.Prev.interactable = worn > 0;
                p.Next.interactable = worn < owned;
                p.Prev.gameObject.SetActive(owned > 0);
                p.Next.gameObject.SetActive(owned > 0);

                Sprite icon = null;
                if (_wardrobe != null)
                {
                    if (p.TrackId == "blade") icon = _wardrobe.GetWeapon(worn)?.sprite;
                    else icon = _wardrobe.GetArmor(worn)?.shield;
                }
                p.Preview.sprite = icon;
                p.Preview.enabled = icon != null;
                p.Preview.rectTransform.localRotation = Quaternion.Euler(0, 0, p.TrackId == "blade" ? -45f : 0f);
            }
        }

        private void StepEquipped(string trackId, int delta)
        {
            SaveManager save = SaveManager.Instance;
            if (save == null) return;
            int next = Mathf.Clamp(save.GetEquippedLevel(trackId) + delta, 0, save.GetUpgradeLevel(trackId));
            if (next == save.GetEquippedLevel(trackId)) return;
            CombatEvents.RaiseUiClick();
            _focusedTrackId = trackId;
            save.SetEquippedLevel(trackId, next);   // OnSaveChanged refreshes the cards
        }

        private static Button ArrowButton(Transform parent, string name, string glyph, TMP_Text style, bool left)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            Place((RectTransform)go.transform, left ? 0 : 1, 0, left ? 0 : 1, 1,
                new Vector2(left ? 0 : -60, 0), new Vector2(left ? 60 : 0, 0));
            Image bg = go.GetComponent<Image>();
            bg.color = new Color(0.16f, 0.14f, 0.20f, 1f);
            Button button = go.GetComponent<Button>();
            button.targetGraphic = bg;
            ColorBlock colors = button.colors;
            colors.disabledColor = new Color(1f, 1f, 1f, 0.35f);
            button.colors = colors;
            TMP_Text text = NewText(go.transform, "Glyph", style, 30f, new Color(0.92f, 0.72f, 0.34f, 1f));
            text.text = glyph;
            Place(text.rectTransform, 0, 0, 1, 1, Vector2.zero, Vector2.zero);
            return button;
        }

        private static TMP_Text NewText(Transform parent, string name, TMP_Text style, float size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (style != null) text.font = style.font;
            text.fontSize = size;
            text.fontStyle = FontStyles.Bold;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static void Place(RectTransform rt, float minX, float minY, float maxX, float maxY, Vector2 offsetMin, Vector2 offsetMax)
        {
            rt.anchorMin = new Vector2(minX, minY);
            rt.anchorMax = new Vector2(maxX, maxY);
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
        }

        private void HandleBack() => navigation?.ShowMainMenu();
    }
}
