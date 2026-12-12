using System.Collections.Generic;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [RequireComponent(typeof(EnemyCombatant), typeof(EnemyMotor2D))]
    public sealed class EnemyAttackRunner : MonoBehaviour
    {
        public enum AttackStage { None, Windup, Active, Recovery, Prepare, Reposition }

        private EnemyCombatant _combatant;
        private EnemyMotor2D _motor;
        private EnemyController _controller;
        private IReadOnlyList<EnemyAttackDefinition> _followUps;
        private ICombatTarget _sequenceTarget;
        private float _stageRemaining, _stageDuration;
        private bool _contactResolved;
        private float _committedRange, _committedCooldown;
        private int _committedDamage;
        private int _castFacing;
        private RepositionSettings _repositionSettings;
        private EnemyReposition _reposition;
        public int RepositionCount { get; private set; }
        public int LandingCount { get; private set; }
        public RepositionResult LastRepositionResult { get; private set; }
        public bool IsRepositionAttack => IsSpecial && _repositionSettings.enabled;
        public float RepositionOrigin => _reposition?.Origin ?? 0f;
        public float RepositionDestination => _reposition?.Destination ?? 0f;
        private List<EnemyProjectile> _shots;
        public int ActiveProjectileCount => _shots?.Count ?? 0;
        public int ReleasedProjectileCount { get; private set; }
        public EnemyProjectile LatestProjectile => ActiveProjectileCount > 0 ? _shots[_shots.Count - 1] : null;

        public event System.Action<HitResult, ICombatTarget, EnemyProjectile> VisualHit;
        public event System.Action<EnemyProjectile> VisualProjectileReleased;
        public event System.Action<EnemyProjectile> VisualProjectileRemoved;

        internal void Forget(EnemyProjectile shot)
        {
            _shots?.Remove(shot);
            VisualProjectileRemoved?.Invoke(shot);
        }

        internal void RecordProjectileContact(HitResult hit, ICombatTarget target, EnemyProjectile shot)
        {
            if (hit.WasApplied) SuccessfulHitCount++;
            if (hit.WasApplied || hit.WasBlocked) VisualHit?.Invoke(hit, target, shot);
        }

        public void ClearProjectiles()
        {
            while (ActiveProjectileCount > 0)
            {
                var shot = LatestProjectile;
                _shots.RemoveAt(_shots.Count - 1);
                if (shot) shot.Despawn();
            }
        }

        private void OnDisable() => Cancel();

        public AttackStage Stage { get; private set; }
        // Zero-based while running. Idle has no current element.
        public int CurrentAttackIndex { get; private set; } = -1;
        public int AttackCount { get; private set; }
        public EnemyAttackDefinition CurrentAttackDefinition { get; private set; }
        public float StageProgress => _stageDuration > 0f
            ? Mathf.Clamp01(1f - _stageRemaining / _stageDuration) : 0f;
        public int CompletedSequenceCount { get; private set; }
        public float CooldownRemaining { get; private set; }
        public int SuccessfulHitCount { get; private set; }
        public float SpecialCooldownRemaining { get; private set; }
        public bool IsSpecial { get; private set; }
        public bool IsReady => Stage == AttackStage.None && CooldownRemaining <= 0f;
        public bool IsSpecialReady => Stage == AttackStage.None && SpecialCooldownRemaining <= 0f;

        private void Awake()
        {
            _combatant = GetComponent<EnemyCombatant>();
            _motor = GetComponent<EnemyMotor2D>();
            _controller = GetComponent<EnemyController>();
        }

        public bool IsInRange(Vector2 targetPosition)
        {
            var data = _combatant.OpponentData;
            var profile = _controller != null ? _controller.Behavior : null;
            float range = profile != null ? profile.AttackRange(data) : Mathf.Max(0f, data.attackRange);
            return IsInRange(targetPosition, range);
        }

        private bool IsInRange(Vector2 position, float range) =>
            (position - _motor.Position).sqrMagnitude <= range * range;

        public bool TryStart(EnemyAttackDefinition attack) => TryStart(attack, null);

        public bool TryStart(EnemyAttackDefinition attack, IReadOnlyList<EnemyAttackDefinition> followUps)
            => TryStartSequence(attack, followUps, false, 0f);

        internal bool TryStartSpecial(EnemyAttackDefinition attack, float cooldown) =>
            TryStartSequence(attack, null, true, cooldown);

        private bool TryStartSequence(EnemyAttackDefinition attack, IReadOnlyList<EnemyAttackDefinition> followUps,
            bool special, float specialCooldown)
        {
            if (!(special ? IsSpecialReady : IsReady) || !_combatant.CombatActive || !_combatant.IsAlive || attack == null || !attack.IsValid ||
                (!special && attack.Reposition.enabled))
                return false;
            int count = followUps?.Count ?? 0;
            for (int i = 0; i < count; i++)
                if (followUps[i] == null || !followUps[i].IsValid || followUps[i].Reposition.enabled) return false;

            var data = _combatant.OpponentData;
            var profile = _controller != null ? _controller.Behavior : null;
            IsSpecial = special;
            _committedRange = profile ? profile.AttackRange(data) : Mathf.Max(0f, data.attackRange);
            _committedCooldown = special ? specialCooldown :
                (profile ? profile.AttackCooldown(data) : Mathf.Max(0f, data.attackCooldown));
            _committedDamage = data.baseDamage;
            _repositionSettings = attack.Reposition;
            _followUps = followUps;
            AttackCount = 1 + count;
            BeginElement(attack);
            return true;
        }

        private void BeginElement(EnemyAttackDefinition attack)
        {
            CurrentAttackIndex++;
            CurrentAttackDefinition = attack;
            _castFacing = _motor.FacingDirection;
            _contactResolved = false;
            if (IsRepositionAttack)
            {
                _reposition ??= new EnemyReposition(_motor);
                RepositionCount++;
                LastRepositionResult = RepositionResult.Validating;
                BeginStage(AttackStage.Prepare, _repositionSettings.preparationSeconds);
            }
            else BeginStage(AttackStage.Windup, attack.WindupSeconds);
        }

        private void BeginStage(AttackStage stage, float duration)
        {
            Stage = stage;
            _stageRemaining = _stageDuration = duration;
        }

        private bool CanContinue(ICombatTarget target) =>
            _combatant.CombatActive && _combatant.IsAlive && target != null && !(target is Object obj && obj == null) &&
            target.IsAlive && (_sequenceTarget == null || ReferenceEquals(_sequenceTarget, target));

        public void Advance(float seconds, ICombatTarget target)
        {
            if (!_combatant.CombatActive || !float.IsFinite(seconds) || seconds < 0f) return;
            bool special = IsSpecial;
            if (special) CooldownRemaining = Mathf.Max(0f, CooldownRemaining - seconds);
            else SpecialCooldownRemaining = Mathf.Max(0f, SpecialCooldownRemaining - seconds);

            while (Stage != AttackStage.None)
            {
                if (!CanContinue(target) || !CurrentAttackDefinition.IsValid ||
                    (IsRepositionAttack && (!(target is Behaviour actor) || !actor.isActiveAndEnabled)))
                {
                    if (IsRepositionAttack) CancelReposition(RepositionResult.TargetInvalid, seconds);
                    else Cancel();
                    return;
                }
                _sequenceTarget = target;
                if (Stage == AttackStage.Active)
                {
                    TryHit(target);
                    // ReceiveHit can kill a fighter or synchronously cancel the sequence.
                    if (Stage == AttackStage.None) return;
                    if (!CanContinue(target))
                    {
                        Cancel();
                        return;
                    }
                }

                if (seconds < _stageRemaining)
                {
                    _stageRemaining -= seconds;
                    return;
                }

                seconds -= _stageRemaining;
                switch (Stage)
                {
                    case AttackStage.Prepare:
                        LastRepositionResult = _reposition.Plan(target, _repositionSettings.separation);
                        if (LastRepositionResult != RepositionResult.Planned)
                        {
                            CancelReposition(LastRepositionResult, seconds);
                            return;
                        }
                        BeginStage(AttackStage.Reposition, _repositionSettings.transitSeconds);
                        break;
                    case AttackStage.Reposition:
                        LastRepositionResult = _reposition.Land(target);
                        if (LastRepositionResult != RepositionResult.Landed)
                        {
                            CancelReposition(LastRepositionResult, seconds);
                            return;
                        }
                        LandingCount++;
                        BeginStage(AttackStage.Windup, CurrentAttackDefinition.WindupSeconds);
                        break;
                    case AttackStage.Windup:
                        BeginStage(AttackStage.Active, CurrentAttackDefinition.ActiveSeconds);
                        break;
                    case AttackStage.Active:
                        BeginStage(AttackStage.Recovery, CurrentAttackDefinition.RecoverySeconds);
                        break;
                    case AttackStage.Recovery:
                        if (CurrentAttackIndex + 1 < AttackCount)
                        {
                            // The first follow-up is element 1 and lives at array index 0.
                            var next = CurrentAttackIndex < _followUps.Count ? _followUps[CurrentAttackIndex] : null;
                            if (next == null || !next.IsValid)
                            {
                                Cancel();
                                return;
                            }
                            BeginElement(next);
                            break;
                        }
                        CompletedSequenceCount++;
                        ClearSequence();
                        if (special) SpecialCooldownRemaining = _committedCooldown;
                        else CooldownRemaining = _committedCooldown;
                        break;
                }
            }

            if (special) SpecialCooldownRemaining = Mathf.Max(0f, SpecialCooldownRemaining - seconds);
            else CooldownRemaining = Mathf.Max(0f, CooldownRemaining - seconds);
        }

        private void CancelReposition(RepositionResult reason, float elapsedAfterCancellation)
        {
            LastRepositionResult = reason;
            SpecialCooldownRemaining = Mathf.Max(0f, _committedCooldown - elapsedAfterCancellation);
            ClearSequence();
        }

        public void Cancel()
        {
            if (IsRepositionAttack) CancelReposition(RepositionResult.Interrupted, 0f);
            else ClearSequence();
            ClearProjectiles();
        }

        private void ClearSequence()
        {
            Stage = AttackStage.None;
            IsSpecial = false;
            _repositionSettings = default;
            _followUps = null;
            _sequenceTarget = null;
            CurrentAttackDefinition = null;
            CurrentAttackIndex = -1;
            AttackCount = 0;
            _stageRemaining = _stageDuration = 0f;
            _contactResolved = false;
        }

        public void ResetAttacks()
        {
            Cancel();
            CooldownRemaining = SpecialCooldownRemaining = 0f;
            SuccessfulHitCount = 0;
            ReleasedProjectileCount = 0;
            CompletedSequenceCount = 0;
            RepositionCount = LandingCount = 0;
            LastRepositionResult = RepositionResult.None;
        }

        private void TryHit(ICombatTarget target)
        {
            if (_contactResolved) return;

            if (CurrentAttackDefinition.Delivery == AttackDelivery.Projectile)
            {
                _contactResolved = true;
                if (ReferenceEquals(target, _combatant) || (target is Behaviour actor && !actor.isActiveAndEnabled)) return;
                _shots ??= new List<EnemyProjectile>(2);
                var shot = EnemyProjectile.Launch(this, _combatant, _motor, target,
                    CurrentAttackDefinition.Projectile, _castFacing, _committedDamage);
                _shots.Add(shot);
                ReleasedProjectileCount++;
                VisualProjectileReleased?.Invoke(shot);
                return;
            }

            Vector2 targetPosition = target.Position;
            if ((targetPosition.x - _motor.Position.x) * _motor.FacingDirection < 0f || !IsInRange(targetPosition, _committedRange)) return;

            _contactResolved = true;
            bool requestsImpact = CurrentAttackDefinition.RequestsImpact;
            int impactDirection = targetPosition.x >= _motor.Position.x ? 1 : -1;
            var result = target.ReceiveHit(new HitInfo(_committedDamage, _combatant));
            if (requestsImpact && result.WasApplied && !result.WasBlocked && target.IsAlive && _combatant.IsAlive &&
                _combatant.CombatActive &&
                target is IEnemyImpactReceiver receiver)
                receiver.RequestEnemyImpact(_combatant, impactDirection);
            if (result.WasApplied) SuccessfulHitCount++;
            if (result.WasApplied || result.WasBlocked) VisualHit?.Invoke(result, target, null);
        }
    }
}
