using System;

namespace SilentBlade.Core
{
    /// <summary>
    /// Static event bus decoupling Player (Yelnur), Enemy AI (Damir), and UI/Audio (Rassul).
    /// </summary>
    public static class CombatEvents
    {
        public static event Action<int, int> OnPlayerHpChanged;
        public static event Action<int, int> OnEnemyHpChanged;
        public static event Action<float> OnBlightChanged;
        public static event Action<int, int> OnRoundUpdated;
        public static event Action<int> OnBossPhaseChanged;
        public static event Action<bool> OnAttackHit; // true = heavy/dark hit, false = light hit
        public static event Action OnBlock;
        public static event Action OnDarkStrike;
        public static event Action<bool> OnDuelFinished; // true = victory, false = defeat
        public static event Action OnUiClick;
        public static event Action OnUpgradePurchased;

        public static void RaisePlayerHpChanged(int current, int max) => OnPlayerHpChanged?.Invoke(current, max);
        public static void RaiseEnemyHpChanged(int current, int max) => OnEnemyHpChanged?.Invoke(current, max);
        public static void RaiseBlightChanged(float normalized01) => OnBlightChanged?.Invoke(normalized01);
        public static void RaiseRoundUpdated(int playerWins, int enemyWins) => OnRoundUpdated?.Invoke(playerWins, enemyWins);
        public static void RaiseBossPhaseChanged(int phase) => OnBossPhaseChanged?.Invoke(phase);
        public static void RaiseAttackHit(bool isHeavy) => OnAttackHit?.Invoke(isHeavy);
        public static void RaiseBlock() => OnBlock?.Invoke();
        public static void RaiseDarkStrike() => OnDarkStrike?.Invoke();
        public static void RaiseDuelFinished(bool victory) => OnDuelFinished?.Invoke(victory);
        public static void RaiseUiClick() => OnUiClick?.Invoke();
        public static void RaiseUpgradePurchased() => OnUpgradePurchased?.Invoke();
    }
}
