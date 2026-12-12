using System;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    public enum BossPhase { One = 1, Two = 2 }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(EnemyCombatant))]
    public sealed class BossPhaseController : MonoBehaviour
    {
        [SerializeField] private BossPhaseProfile profile;
        private EnemyCombatant _combatant;

        public BossPhaseProfile Profile => profile;
        public BossPhase Phase { get; private set; } = BossPhase.One;
        public int TransitionCount { get; private set; }

        // Instance-local. The duel owns translation into the production CombatEvents bus.
        public event Action<BossPhase> PhaseChanged;

        // Track the combatant for its full lifetime, even if this observer is disabled.
        private void Awake()
        {
            _combatant = GetComponent<EnemyCombatant>();
            _combatant.HealthChanged += Evaluate;
            _combatant.HealthReset += ResetPhase;
            Evaluate(_combatant.CurrentHealth, _combatant.MaxHealth);
        }

        private void OnDestroy()
        {
            if (!_combatant) return;
            _combatant.HealthChanged -= Evaluate;
            _combatant.HealthReset -= ResetPhase;
        }

        internal EnemyBehaviorProfile SelectBehavior(EnemyBehaviorProfile initial) =>
            Phase == BossPhase.Two && profile && profile.PhaseTwoBehavior
                ? profile.PhaseTwoBehavior : initial;

        internal bool CanSelectSpecial(float distance) =>
            Phase == BossPhase.Two && profile && profile.CanSelectSpecial(distance);

        private void Evaluate(int current, int max)
        {
            if (!profile || Phase != BossPhase.One || current <= 0 || max <= 0 ||
                !(current < max * (double)profile.HealthThreshold)) return;

            Phase = BossPhase.Two;
            TransitionCount++;
            PhaseChanged?.Invoke(Phase);
        }

        private void ResetPhase()
        {
            bool changed = Phase != BossPhase.One;
            Phase = BossPhase.One;
            TransitionCount = 0;
            if (changed) PhaseChanged?.Invoke(Phase);
        }
    }
}