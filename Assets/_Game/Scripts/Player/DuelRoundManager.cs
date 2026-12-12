using System.Collections;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Enemies;
using SilentBlade.UI;
using TMPro;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Best-of-N duel rules: round timer, KO and time-out scoring, fighter reset between rounds,
    /// the final result and the result window's "Second Wind". Talks to the HUD only through CombatEvents
    /// (plus the HUD's timer label, which has no event yet).
    /// </summary>
    public sealed class DuelRoundManager : MonoBehaviour
    {
        public enum Phase { Fighting, RoundOver, DuelOver }

        private DuelSetup _setup;
        private PlayerController _player;
        private EnemyCombatant _enemy;
        private EnemyController _enemyAi;
        private BossPhaseController _boss;
        private TMP_Text _timerLabel;
        private bool _lastDuelWasVictory;

        public Phase State { get; private set; } = Phase.Fighting;
        public int PlayerWins { get; private set; }
        public int EnemyWins { get; private set; }
        public int Round { get; private set; } = 1;
        public float TimeRemaining { get; private set; }
        public bool IsDuelOver => State == Phase.DuelOver;

        public void Begin(DuelSetup setup, PlayerController player, EnemyCombatant enemy, OpponentData opponent)
        {
            if (_setup) return;
            _setup = setup;
            _player = player;
            _enemy = enemy;
            _enemyAi = enemy.GetComponent<EnemyController>();
            _boss = enemy.GetComponent<BossPhaseController>();
            TimeRemaining = setup.roundSeconds;

            _enemy.HealthChanged += HandleEnemyHealth;
            _enemy.Died += HandleEnemyKo;
            _player.Combatant.Died += HandlePlayerKo;
            CombatEvents.OnPlayerHpChanged += HandleHudPlayerHp;
            if (_boss)
            {
                _boss.PhaseChanged += HandleBossPhaseChanged;
                HandleBossPhaseChanged(_boss.Phase);
            }
            SetFightersActive(true);

            var hud = FindAnyObjectByType<CombatHUDController>();
            if (hud != null)
            {
                Transform timer = hud.transform.Find("CenterInfo/Timer");
                if (timer != null) _timerLabel = timer.GetComponent<TMP_Text>();
            }
        }

        private void OnDestroy()
        {
            CombatEvents.OnPlayerHpChanged -= HandleHudPlayerHp;
            if (_boss) _boss.PhaseChanged -= HandleBossPhaseChanged;
            if (_enemy != null)
            {
                _enemy.HealthChanged -= HandleEnemyHealth;
                _enemy.Died -= HandleEnemyKo;
            }

            if (_player != null) _player.Combatant.Died -= HandlePlayerKo;
        }

        private void Update() => AdvanceTimer(Time.deltaTime);

        // The HUD runs its own demo countdown in Update; overwrite its label afterwards with the real round time.
        private void LateUpdate()
        {
            if (_timerLabel != null) _timerLabel.text = Mathf.CeilToInt(TimeRemaining).ToString();
        }

        /// <summary>Counts the round clock down; at zero the fighter with more HP (by share) takes the round.</summary>
        public void AdvanceTimer(float seconds)
        {
            if (State != Phase.Fighting || _setup == null || seconds <= 0f) return;
            TimeRemaining = Mathf.Max(0f, TimeRemaining - seconds);
            if (TimeRemaining > 0f) return;

            float playerShare = (float)_player.Combatant.CurrentHealth / Mathf.Max(1, _player.Combatant.MaxHealth);
            float enemyShare = (float)_enemy.CurrentHealth / Mathf.Max(1, _enemy.MaxHealth);
            if (Mathf.Approximately(playerShare, enemyShare)) EndRound(null);
            else EndRound(playerShare > enemyShare);
        }

        /// <summary>Resets both fighters and the clock. Called automatically after a short pause; public for checks.</summary>
        public void StartNextRound()
        {
            if (State != Phase.RoundOver) return;
            Round++;
            TimeRemaining = _setup.roundSeconds;
            _player.ResetPlayer(keepBlight: true);
            if (_enemyAi != null) _enemyAi.ResetEnemy();
            else _enemy.ResetHealth();

            State = Phase.Fighting;
            SetFightersActive(true);
        }

        private void HandleEnemyKo() => EndRound(true);
        private void HandlePlayerKo() => EndRound(false);

        /// <param name="playerWon">null = draw (nobody scores, round is replayed).</param>
        private void EndRound(bool? playerWon)
        {
            if (State != Phase.Fighting) return;
            if (playerWon == true) PlayerWins++;
            else if (playerWon == false) EnemyWins++;
            bool duelOver = PlayerWins >= _setup.roundsToWin || EnemyWins >= _setup.roundsToWin;
            State = duelOver ? Phase.DuelOver : Phase.RoundOver;
            if (duelOver) _lastDuelWasVictory = PlayerWins >= _setup.roundsToWin;
            SetFightersActive(false);
            CombatEvents.RaiseRoundUpdated(PlayerWins, EnemyWins);

            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(AfterRound(duelOver, Round));
            else if (duelOver) CombatEvents.RaiseDuelFinished(_lastDuelWasVictory);
        }

        private IEnumerator AfterRound(bool duelOver, int round)
        {
            yield return new WaitForSeconds(duelOver ? _setup.resultDelaySeconds : _setup.roundRestartDelay);
            if (Round != round) yield break;
            if (duelOver && State == Phase.DuelOver) CombatEvents.RaiseDuelFinished(_lastDuelWasVictory);
            else if (!duelOver) StartNextRound();
        }

        private void SetFightersActive(bool active)
        {
            if (_player) _player.SetRoundCombatActive(active);
            if (_enemyAi) _enemyAi.SetCombatActive(active);
            else if (_enemy) _enemy.SetCombatActive(active);
        }

        private void HandleEnemyHealth(int current, int max) => CombatEvents.RaiseEnemyHpChanged(current, max);
        private void HandleBossPhaseChanged(BossPhase phase) => CombatEvents.RaiseBossPhaseChanged((int)phase);

        // The result window's "Second Wind" ad restores HP through CombatHUDController.ApplySecondWindRestore,
        // which raises PlayerHpChanged. Mirror it onto the real hero: the lost deciding round is taken back
        // and the fight continues where it stopped.
        private void HandleHudPlayerHp(int current, int max)
        {
            if (State != Phase.DuelOver || _lastDuelWasVictory || current <= 0 || max <= 0) return;
            EnemyWins = Mathf.Max(0, EnemyWins - 1);
            State = Phase.Fighting;
            if (TimeRemaining <= 0f) TimeRemaining = _setup.roundSeconds;
            PlayerCombatant hero = _player.Combatant;
            if (!hero.IsAlive) hero.Revive((float)current / max);
            else CombatEvents.RaisePlayerHpChanged(hero.CurrentHealth, hero.MaxHealth); // lost on time: keep real HP
            SetFightersActive(true);
            CombatEvents.RaiseRoundUpdated(PlayerWins, EnemyWins);
        }
    }
}
