using System;
using SilentBlade.Audio;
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
    /// Duel HUD listening to CombatEvents and exposing TouchControls events for PlayerController.
    /// Includes a standalone sandbox loop when no external PlayerController is attached.
    /// </summary>
    public class CombatHUDController : MonoBehaviour
    {
        [Header("Player Bars")]
        [SerializeField] private Image playerHpFill;
        [SerializeField] private Image playerHpTrail;
        [SerializeField] private TMP_Text playerHpLabel;
        [SerializeField] private Image blightFill;
        [SerializeField] private TMP_Text blightPercentLabel;

        [Header("Center Round & Timer")]
        [SerializeField] private TMP_Text timerLabel;
        [SerializeField] private Image[] playerRoundDots = new Image[2];
        [SerializeField] private Image[] enemyRoundDots = new Image[2];
        [SerializeField] private Button btnPause;

        [Header("Enemy Bars")]
        [SerializeField] private TMP_Text enemyNameLabel;
        [SerializeField] private TMP_Text arenaNameLabel;
        [SerializeField] private Image enemyHpFill;
        [SerializeField] private Image enemyHpTrail;
        [SerializeField] private TMP_Text enemyHpLabel;
        [SerializeField] private GameObject bossPhase2Badge;

        [Header("Touch Controls")]
        [SerializeField] private Button btnLeft;
        [SerializeField] private Button btnRight;
        [SerializeField] private Button btnBlock;
        [SerializeField] private Button btnLight;
        [SerializeField] private Button btnHeavy;
        [SerializeField] private Button btnDarkStrike;

        [Header("Modals")]
        [SerializeField] private PauseModalView pauseModal;
        [SerializeField] private ResultModalView resultModal;

        public event Action OnMoveLeft;
        public event Action OnMoveRight;
        public event Action OnLightAttack;
        public event Action OnHeavyAttack;
        public event Action OnBlock;
        public event Action OnDarkStrike;

        private bool _externalCombatBound;
        private int _demoPlayerHp;
        private int _demoPlayerMaxHp;
        private int _demoEnemyHp;
        private int _demoEnemyMaxHp;
        private float _demoBlight;
        private bool _demoDuelEnded;
        private float _roundTimer = 90f;
        private float _playerTrailTarget = 1f;
        private float _enemyTrailTarget = 1f;

        public void Configure(
            Image pHpFill, Image pHpTrail, TMP_Text pHpText, Image bFill, TMP_Text bText,
            TMP_Text timerTxt, Image[] pDots, Image[] eDots, Button pauseBtn,
            TMP_Text eNameTxt, TMP_Text arenaTxt, Image eHpFill, Image eHpTrail, TMP_Text eHpText, GameObject phase2Badge,
            Button leftBtn, Button rightBtn, Button blockBtn, Button lightBtn, Button heavyBtn, Button darkBtn,
            PauseModalView pause,
            ResultModalView result = null)
        {
            playerHpFill = pHpFill;
            playerHpTrail = pHpTrail;
            playerHpLabel = pHpText;
            blightFill = bFill;
            blightPercentLabel = bText;
            timerLabel = timerTxt;
            playerRoundDots = pDots;
            enemyRoundDots = eDots;
            btnPause = pauseBtn;
            enemyNameLabel = eNameTxt;
            arenaNameLabel = arenaTxt;
            enemyHpFill = eHpFill;
            enemyHpTrail = eHpTrail;
            enemyHpLabel = eHpText;
            bossPhase2Badge = phase2Badge;
            btnLeft = leftBtn;
            btnRight = rightBtn;
            btnBlock = blockBtn;
            btnLight = lightBtn;
            btnHeavy = heavyBtn;
            btnDarkStrike = darkBtn;
            pauseModal = pause;
            resultModal = result;
        }

        public void SetExternalCombatBound(bool bound) => _externalCombatBound = bound;

        private void Start()
        {
            Time.timeScale = 1f;
            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayDuelMusic();
                AudioManager.Instance.SetPausedDucking(false);
            }

            InitializeFromSession();
        }

        private void OnEnable()
        {
            CombatEvents.OnPlayerHpChanged += HandlePlayerHpChanged;
            CombatEvents.OnEnemyHpChanged += HandleEnemyHpChanged;
            CombatEvents.OnBlightChanged += HandleBlightChanged;
            CombatEvents.OnRoundUpdated += HandleRoundUpdated;
            CombatEvents.OnBossPhaseChanged += HandleBossPhaseChanged;
            CombatEvents.OnDuelFinished += HandleDuelFinished;

            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.OnLanguageChanged += OnLangChanged;
            }

            if (btnPause != null) btnPause.onClick.AddListener(HandlePauseClicked);
            if (btnLeft != null) btnLeft.onClick.AddListener(HandleLeft);
            if (btnRight != null) btnRight.onClick.AddListener(HandleRight);
            if (btnBlock != null) btnBlock.onClick.AddListener(HandleBlock);
            if (btnLight != null) btnLight.onClick.AddListener(HandleLight);
            if (btnHeavy != null) btnHeavy.onClick.AddListener(HandleHeavy);
            if (btnDarkStrike != null) btnDarkStrike.onClick.AddListener(HandleDarkStrike);
        }

        private void OnDisable()
        {
            CombatEvents.OnPlayerHpChanged -= HandlePlayerHpChanged;
            CombatEvents.OnEnemyHpChanged -= HandleEnemyHpChanged;
            CombatEvents.OnBlightChanged -= HandleBlightChanged;
            CombatEvents.OnRoundUpdated -= HandleRoundUpdated;
            CombatEvents.OnBossPhaseChanged -= HandleBossPhaseChanged;
            CombatEvents.OnDuelFinished -= HandleDuelFinished;

            if (LocalizationManager.Instance != null)
            {
                LocalizationManager.Instance.OnLanguageChanged -= OnLangChanged;
            }

            if (btnPause != null) btnPause.onClick.RemoveListener(HandlePauseClicked);
            if (btnLeft != null) btnLeft.onClick.RemoveListener(HandleLeft);
            if (btnRight != null) btnRight.onClick.RemoveListener(HandleRight);
            if (btnBlock != null) btnBlock.onClick.RemoveListener(HandleBlock);
            if (btnLight != null) btnLight.onClick.RemoveListener(HandleLight);
            if (btnHeavy != null) btnHeavy.onClick.RemoveListener(HandleHeavy);
            if (btnDarkStrike != null) btnDarkStrike.onClick.RemoveListener(HandleDarkStrike);
        }

        private void Update()
        {
            if (playerHpTrail != null)
            {
                playerHpTrail.fillAmount = Mathf.MoveTowards(playerHpTrail.fillAmount, _playerTrailTarget, Time.deltaTime * 0.45f);
            }
            if (enemyHpTrail != null)
            {
                enemyHpTrail.fillAmount = Mathf.MoveTowards(enemyHpTrail.fillAmount, _enemyTrailTarget, Time.deltaTime * 0.45f);
            }

            if (!_demoDuelEnded && Time.timeScale > 0f && _roundTimer > 0f)
            {
                _roundTimer = Mathf.Max(0f, _roundTimer - Time.deltaTime);
                if (timerLabel != null) timerLabel.text = Mathf.CeilToInt(_roundTimer).ToString();
            }
        }

        public void ApplySecondWindRestore(float ratio = 0.4f)
        {
            _demoDuelEnded = false;
            _demoPlayerHp = Mathf.Max(1, Mathf.RoundToInt(_demoPlayerMaxHp * ratio));
            CombatEvents.RaisePlayerHpChanged(_demoPlayerHp, _demoPlayerMaxHp);
        }

        private void InitializeFromSession()
        {
            OpponentData opp = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;
            int armorLvl = SaveManager.Instance != null ? SaveManager.Instance.Data.armorLevel : 0;

            _demoPlayerMaxHp = Mathf.RoundToInt(100 * (1f + armorLvl * 0.05f));
            _demoPlayerHp = _demoPlayerMaxHp;
            _demoEnemyMaxHp = opp != null ? opp.maxHp : 100;
            _demoEnemyHp = _demoEnemyMaxHp;
            _demoBlight = 0.4f;
            _demoDuelEnded = false;

            RefreshOpponentHeader();
            HandlePlayerHpChanged(_demoPlayerHp, _demoPlayerMaxHp);
            HandleEnemyHpChanged(_demoEnemyHp, _demoEnemyMaxHp);
            HandleBlightChanged(_demoBlight);
            HandleRoundUpdated(0, 0);
            HandleBossPhaseChanged(1);
        }

        private void OnLangChanged(LanguageCode _) => RefreshOpponentHeader();

        private void RefreshOpponentHeader()
        {
            OpponentData opp = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;
            if (opp == null || LocalizationManager.Instance == null) return;
            if (enemyNameLabel != null) enemyNameLabel.text = LocalizationManager.Instance.Get(opp.nameKey);
            if (arenaNameLabel != null) arenaNameLabel.text = LocalizationManager.Instance.Get(opp.arenaKey);
        }

        private void HandlePlayerHpChanged(int current, int max)
        {
            float pct = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (playerHpFill != null) playerHpFill.fillAmount = pct;
            _playerTrailTarget = pct;
            if (playerHpLabel != null) playerHpLabel.text = $"{Mathf.Max(0, current)} / {max}";
        }

        private void HandleEnemyHpChanged(int current, int max)
        {
            float pct = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (enemyHpFill != null) enemyHpFill.fillAmount = pct;
            _enemyTrailTarget = pct;
            if (enemyHpLabel != null) enemyHpLabel.text = $"{Mathf.Max(0, current)} / {max}";
        }

        private void HandleBlightChanged(float normalized)
        {
            float clamped = Mathf.Clamp01(normalized);
            if (blightFill != null) blightFill.fillAmount = clamped;
            if (blightPercentLabel != null) blightPercentLabel.text = $"{Mathf.RoundToInt(clamped * 100f)}%";
            if (btnDarkStrike != null) btnDarkStrike.interactable = clamped >= 0.999f;
        }

        private void HandleRoundUpdated(int pWins, int eWins)
        {
            Color active = new Color(0.90f, 0.72f, 0.36f, 1f);
            Color idle = new Color(0.14f, 0.12f, 0.17f, 1f);
            for (int i = 0; i < playerRoundDots.Length; i++)
            {
                if (playerRoundDots[i] != null) playerRoundDots[i].color = i < pWins ? active : idle;
            }
            for (int i = 0; i < enemyRoundDots.Length; i++)
            {
                if (enemyRoundDots[i] != null) enemyRoundDots[i].color = i < eWins ? active : idle;
            }
        }

        private void HandleBossPhaseChanged(int phase)
        {
            if (bossPhase2Badge != null) bossPhase2Badge.SetActive(phase >= 2);
        }

        private void HandleDuelFinished(bool victory)
        {
            _demoDuelEnded = true;
            if (resultModal != null)
            {
                resultModal.Show(victory);
            }
        }

        private void HandlePauseClicked()
        {
            CombatEvents.RaiseUiClick();
            if (pauseModal != null) pauseModal.Open();
        }

        private void HandleLeft()
        {
            CombatEvents.RaiseUiClick();
            OnMoveLeft?.Invoke();
        }

        private void HandleRight()
        {
            CombatEvents.RaiseUiClick();
            OnMoveRight?.Invoke();
        }

        private void HandleBlock()
        {
            OnBlock?.Invoke();
            if (_externalCombatBound || _demoDuelEnded) return;
            CombatEvents.RaiseBlock();
            _demoBlight = Mathf.Clamp01(_demoBlight + 0.15f);
            CombatEvents.RaiseBlightChanged(_demoBlight);
        }

        private void HandleLight()
        {
            OnLightAttack?.Invoke();
            if (_externalCombatBound || _demoDuelEnded) return;
            RunDemoPlayerStrike(15, 0.18f, false);
        }

        private void HandleHeavy()
        {
            OnHeavyAttack?.Invoke();
            if (_externalCombatBound || _demoDuelEnded) return;
            RunDemoPlayerStrike(28, 0.25f, true);
        }

        private void HandleDarkStrike()
        {
            OnDarkStrike?.Invoke();
            if (_externalCombatBound || _demoDuelEnded || _demoBlight < 0.999f) return;
            _demoBlight = 0f;
            CombatEvents.RaiseBlightChanged(_demoBlight);
            CombatEvents.RaiseDarkStrike();
            RunDemoPlayerStrike(52, 0f, true);
        }

        private void RunDemoPlayerStrike(int baseDmg, float blightGain, bool isHeavy)
        {
            int bladeLvl = SaveManager.Instance != null ? SaveManager.Instance.Data.bladeLevel : 0;
            int blightLvl = SaveManager.Instance != null ? SaveManager.Instance.Data.blightLevel : 0;
            int dmg = Mathf.RoundToInt(baseDmg * (1f + bladeLvl * 0.05f));

            _demoEnemyHp = Mathf.Max(0, _demoEnemyHp - dmg);
            _demoBlight = Mathf.Clamp01(_demoBlight + blightGain * (1f + blightLvl * 0.1f));

            CombatEvents.RaiseAttackHit(isHeavy);
            CombatEvents.RaiseEnemyHpChanged(_demoEnemyHp, _demoEnemyMaxHp);
            CombatEvents.RaiseBlightChanged(_demoBlight);

            OpponentData opp = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;
            if (opp != null && opp.isBoss && _demoEnemyHp <= _demoEnemyMaxHp * 0.5f)
            {
                CombatEvents.RaiseBossPhaseChanged(2);
            }

            if (_demoEnemyHp <= 0)
            {
                HandleRoundUpdated(2, 0);
                CombatEvents.RaiseDuelFinished(true);
                return;
            }

            int enemyDmg = opp != null ? opp.baseDamage : 12;
            _demoPlayerHp = Mathf.Max(0, _demoPlayerHp - enemyDmg);
            CombatEvents.RaisePlayerHpChanged(_demoPlayerHp, _demoPlayerMaxHp);
            if (_demoPlayerHp <= 0)
            {
                HandleRoundUpdated(0, 2);
                CombatEvents.RaiseDuelFinished(false);
            }
        }
    }
}
