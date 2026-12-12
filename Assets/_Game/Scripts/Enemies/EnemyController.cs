using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [RequireComponent(typeof(EnemyCombatant), typeof(EnemyMotor2D), typeof(EnemyAttackRunner))]
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private EnemyBehaviorProfile behavior;

        private BossPhaseController _bossPhase;
        private EnemyCombatant _combatant;
        private EnemyMotor2D _motor;
        private EnemyAttackRunner _attacks;
        private ICombatTarget _target;
        private int _patrolDirection = 1;
        private readonly System.Random _random = new System.Random();
        private Func<float> _tacticalRoll;
        private int _lastIncomingOpportunity;
        private float _tacticRemaining;
        private int _retreatDirection;
        private bool _blockHadContact;
        private bool _counterattackPending;

        public EnemyState State { get; private set; }
        public bool CombatActive => _combatant && _combatant.CombatActive;
        public EnemyBehaviorProfile Behavior => _bossPhase ? _bossPhase.SelectBehavior(behavior) : behavior;
        public EnemyAttackRunner.AttackStage AttackStage => _attacks.Stage;
        public float CooldownRemaining => _attacks.CooldownRemaining;
        public int SuccessfulHitCount => _attacks.SuccessfulHitCount;
        public float BlockRemaining => State == EnemyState.Block ? _tacticRemaining : 0f;
        public float BlockCooldownRemaining { get; private set; }
        public float RetreatCooldownRemaining { get; private set; }
        public int SuccessfulBlocks { get; private set; }
        public int CounterattackCount { get; private set; }
        public int RetreatCount { get; private set; }

        private void Awake()
        {
            _bossPhase = GetComponent<BossPhaseController>();
            _combatant = GetComponent<EnemyCombatant>();
            _motor = GetComponent<EnemyMotor2D>();
            _attacks = GetComponent<EnemyAttackRunner>();
        }

        private void OnEnable() => _combatant.Died += EnterDead;

        private void OnDisable()
        {
            _combatant.Died -= EnterDead;
            _attacks.Cancel();
            CancelTactics();
            State = _combatant.IsAlive ? EnemyState.Patrol : EnemyState.Dead;
            _motor.CancelMotion();
        }

        public void AssignTarget(ICombatTarget target)
        {
            if (ReferenceEquals(_target, target)) return;
            if (_attacks != null) _attacks.Cancel();
            _target = target;
            _lastIncomingOpportunity = 0;
            _counterattackPending = false;
        }

        // An optional test source keeps these rolls independent of UnityEngine.Random.
        public void SetTacticalRandomSource(Func<float> nextRoll) => _tacticalRoll = nextRoll;

        // Opportunity IDs increase per assigned target and restart on a full scenario reset.
        public bool NotifyIncomingAttack(ICombatTarget attacker, int opportunityId)
        {
            if (attacker == null || !ReferenceEquals(attacker, LivingTarget()) || opportunityId <= _lastIncomingOpportunity)
                return false;

            _lastIncomingOpportunity = opportunityId;
            if (!isActiveAndEnabled || !CombatActive || !_combatant.IsAlive || behavior == null ||
                (State != EnemyState.Patrol && State != EnemyState.Chase) || BlockCooldownRemaining > 0f ||
                !IsFrontal(attacker)) return false;

            float range = Behavior.BlockReactionRange(_combatant.OpponentData);
            if ((attacker.Position - _motor.Position).sqrMagnitude > range * range || !Roll(_combatant.OpponentData.blockChance))
                return false;

            State = EnemyState.Block;
            _tacticRemaining = Behavior.BlockDuration;
            _blockHadContact = false;
            _counterattackPending = false;
            _motor.Stop();
            return true;
        }

        internal bool TryBlockHit(ICombatTarget source, out float reduction)
        {
            reduction = 0f;
            if (State != EnemyState.Block || _tacticRemaining <= 0f || source == null ||
                !ReferenceEquals(source, LivingTarget()) || !IsFrontal(source)) return false;

            reduction = Behavior.BlockDamageReduction;
            SuccessfulBlocks++;
            if (!_blockHadContact)
            {
                _blockHadContact = true;
                _counterattackPending = Roll(Behavior.CounterattackChance);
            }

            return true;
        }

        // Standalone arenas never close combat. Production calls this at the round boundary.
        public void SetCombatActive(bool active)
        {
            if (!_combatant || active == _combatant.CombatActive) return;
            _combatant.SetCombatActive(active);
            _motor.SetCombatMovement(active);
            if (active) return;
            _attacks.Cancel();
            CancelTactics();
            State = _combatant.IsAlive ? EnemyState.Patrol : EnemyState.Dead;
        }

        public void ResetEnemy()
        {
            _combatant.ResetHealth();
            _attacks.ResetAttacks();
            _motor.ResetPose();
            _patrolDirection = 1;
            _lastIncomingOpportunity = 0;
            CancelTactics();
            SuccessfulBlocks = 0;
            CounterattackCount = 0;
            RetreatCount = 0;
            State = _combatant.IsAlive ? EnemyState.Patrol : EnemyState.Dead;
        }

        private void FixedUpdate()
        {
            if (!CombatActive) return;
            if (!_combatant.IsAlive)
            {
                if (State != EnemyState.Dead) EnterDead();
                return;
            }

            OpponentData data = _combatant.OpponentData;
            if (behavior == null || data == null) return;
            if (State == EnemyState.Dead) State = EnemyState.Patrol;

            ICombatTarget target = LivingTarget();
            float step = Time.fixedDeltaTime;
            if (_bossPhase && TrackingState(target) == EnemyState.Patrol)
            {
                _attacks.ClearProjectiles();
                if (_attacks.IsSpecial || _attacks.Stage == EnemyAttackRunner.AttackStage.None)
                    target = null;
            }
            BlockCooldownRemaining = Mathf.Max(0f, BlockCooldownRemaining - step);
            RetreatCooldownRemaining = Mathf.Max(0f, RetreatCooldownRemaining - step);
            // Detect the completion edge in this tick only. Cancel also clears AttackCount.
            bool retreatOnCompletion = Behavior.RetreatAfterCombo && _attacks.AttackCount > 1;
            int completed = _attacks.CompletedSequenceCount;
            _attacks.Advance(step, target);
            if (!CombatActive || State == EnemyState.Dead) return;

            if (State == EnemyState.Attack)
            {
                if (_attacks.Stage != EnemyAttackRunner.AttackStage.None) return;
                State = EnemyState.Chase;
                if (retreatOnCompletion && _attacks.CompletedSequenceCount > completed &&
                    TrackingState(target) == EnemyState.Chase)
                {
                    _motor.FaceTowards(target.Position.x);
                    TryStartRetreat(target, data, step);
                }
                return;
            }

            if (State == EnemyState.Block)
            {
                AdvanceBlock(target, step);
                return;
            }

            if (State == EnemyState.Retreat)
            {
                AdvanceRetreat(target, data, step);
                return;
            }

            float distance = target != null ? Vector2.Distance(_motor.Position, target.Position) : float.PositiveInfinity;
            if (State == EnemyState.Patrol && distance <= Behavior.DetectionRange) State = EnemyState.Chase;
            else if (State == EnemyState.Chase && distance > Behavior.TargetLossRange) State = EnemyState.Patrol;

            if (State == EnemyState.Patrol)
            {
                Patrol(data, step);
                return;
            }

            Vector2 targetPosition = target.Position;
            _motor.FaceTowards(targetPosition.x);
            // Separation can keep two wide colliders farther apart than the configured center distance.
            if ((distance <= Behavior.RetreatTriggerDistance || _motor.IsAtDuelContact) &&
                TryStartRetreat(target, data, step)) return;

            if (_bossPhase && IsFrontal(target) && _bossPhase.CanSelectSpecial(distance) &&
                _attacks.TryStartSpecial(_bossPhase.Profile.SpecialAttack, _bossPhase.Profile.SpecialCooldown))
            {
                _motor.Stop();
                State = EnemyState.Attack;
                return;
            }

            if (_attacks.IsInRange(targetPosition))
            {
                _motor.Stop();
                if (_attacks.TryStart(Behavior.BasicAttack, Behavior.FollowUpAttacks)) State = EnemyState.Attack;
                return;
            }

            // Stop at melee distance instead of walking through the target between physics steps.
            float verticalOffset = targetPosition.y - _motor.Position.y;
            float range = Behavior.AttackRange(data);
            float horizontalReach = Mathf.Sqrt(Mathf.Max(0f, range * range - verticalOffset * verticalOffset));
            float destination = targetPosition.x - _motor.FacingDirection * Mathf.Max(0f, horizontalReach - 0.04f);
            _motor.StepTowards(destination, Behavior.ChaseSpeed(data), step);
        }

        private ICombatTarget LivingTarget()
        {
            if (_target == null || (_target is UnityEngine.Object unityObject && unityObject == null) || !_target.IsAlive)
            {
                return null;
            }

            return _target;
        }

        private bool IsFrontal(ICombatTarget target) =>
            (target.Position.x - _motor.Position.x) * _motor.FacingDirection > 0.001f;

        private bool Roll(float chance) => chance > 0f && (_tacticalRoll?.Invoke() ?? (float)_random.NextDouble()) < chance;

        private void AdvanceBlock(ICombatTarget target, float step)
        {
            _tacticRemaining = Mathf.Max(0f, _tacticRemaining - step);
            if (target != null && _tacticRemaining > 0f) return;

            bool wantsCounterattack = _counterattackPending;
            _tacticRemaining = 0f;
            _counterattackPending = false;
            _blockHadContact = false;
            BlockCooldownRemaining = Behavior.BlockCooldown;
            State = TrackingState(target);

            if (!wantsCounterattack || State != EnemyState.Chase || !_attacks.IsReady || !_attacks.IsInRange(target.Position)) return;
            _motor.FaceTowards(target.Position.x);
            if (_attacks.TryStart(Behavior.BasicAttack))
            {
                State = EnemyState.Attack;
                CounterattackCount++;
            }
        }

        private bool TryStartRetreat(ICombatTarget target, OpponentData data, float step)
        {
            if (RetreatCooldownRemaining > 0f) return false;
            float x = _motor.Position.x;
            if (Mathf.Abs(_motor.ClampX(x - _motor.FacingDirection) - x) <= 0.001f)
            {
                RetreatCooldownRemaining = Behavior.RetreatCooldown;
                return false;
            }
            _retreatDirection = -_motor.FacingDirection;
            State = EnemyState.Retreat;
            _tacticRemaining = Behavior.RetreatDuration;
            RetreatCount++;
            AdvanceRetreat(target, data, step);
            return true;
        }

        private void AdvanceRetreat(ICombatTarget target, OpponentData data, float step)
        {
            float x = _motor.Position.x;
            float speed = Behavior.ChaseSpeed(data) * Behavior.RetreatSpeedMultiplier;
            float destination = _motor.ClampX(x + _retreatDirection * speed * Mathf.Min(step, _tacticRemaining));
            EnemyState trackingState = TrackingState(target);
            if (trackingState == EnemyState.Patrol || _tacticRemaining <= 0f ||
                (target.Position.x - x) * _retreatDirection > 0.001f || Mathf.Abs(destination - x) <= 0.0001f)
            {
                _tacticRemaining = 0f;
                _retreatDirection = 0;
                RetreatCooldownRemaining = Behavior.RetreatCooldown;
                State = trackingState;
                _motor.Stop();
                return;
            }

            _motor.StepTowards(destination, speed, step);
            _tacticRemaining = Mathf.Max(0f, _tacticRemaining - step);
        }

        private EnemyState TrackingState(ICombatTarget target) =>
            target != null && (target.Position - _motor.Position).sqrMagnitude <= Behavior.TargetLossRange * Behavior.TargetLossRange
                ? EnemyState.Chase
                : EnemyState.Patrol;

        private void CancelTactics()
        {
            _tacticRemaining = 0f;
            _retreatDirection = 0;
            _counterattackPending = false;
            _blockHadContact = false;
            BlockCooldownRemaining = 0f;
            RetreatCooldownRemaining = 0f;
        }

        private void Patrol(OpponentData data, float step)
        {
            float distance = Mathf.Max(0f, data.patrolDistance);
            float origin = _motor.SpawnPosition.x;
            float destination = _motor.ClampX(origin + distance * _patrolDirection);
            if (Mathf.Abs(_motor.Position.x - destination) <= 0.01f)
            {
                _patrolDirection = -_patrolDirection;
                destination = _motor.ClampX(origin + distance * _patrolDirection);
            }

            _motor.FaceTowards(destination);
            _motor.StepTowards(destination, Behavior.ChaseSpeed(data) * Behavior.PatrolSpeedMultiplier, step);
        }

        private void EnterDead()
        {
            State = EnemyState.Dead;
            _attacks.Cancel();
            CancelTactics();
            _motor.CancelMotion();
        }

        private void OnDrawGizmosSelected()
        {
            if (behavior == null) return;
            Vector3 position = transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(position, Behavior.DetectionRange);
            Gizmos.color = new Color(0.65f, 0.5f, 0.2f);
            Gizmos.DrawWireSphere(position, Behavior.TargetLossRange);

            EnemyCombatant combatant = _combatant != null ? _combatant : GetComponent<EnemyCombatant>();
            if (combatant == null || combatant.OpponentData == null) return;
            OpponentData data = combatant.OpponentData;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(position, Behavior.AttackRange(data));

            float origin = Application.isPlaying && _motor != null ? _motor.SpawnPosition.x : position.x;
            float left = origin - data.patrolDistance;
            float right = origin + data.patrolDistance;
            if (Application.isPlaying && _motor != null)
            {
                left = _motor.ClampX(left);
                right = _motor.ClampX(right);
            }

            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(new Vector3(left, position.y, position.z), new Vector3(right, position.y, position.z));
            Gizmos.DrawLine(new Vector3(left, position.y, position.z), new Vector3(left, position.y + 0.25f, position.z));
            Gizmos.DrawLine(new Vector3(right, position.y, position.z), new Vector3(right, position.y + 0.25f, position.z));
        }
    }
}
