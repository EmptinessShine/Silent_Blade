using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [RequireComponent(typeof(EnemyCombatant), typeof(EnemyMotor2D), typeof(EnemyAttackRunner))]
    public sealed class EnemyController : MonoBehaviour
    {
        [SerializeField] private EnemyBehaviorProfile behavior;

        private EnemyCombatant _combatant;
        private EnemyMotor2D _motor;
        private EnemyAttackRunner _attacks;
        private ICombatTarget _target;
        private int _patrolDirection = 1;

        public EnemyState State { get; private set; }
        public EnemyBehaviorProfile Behavior => behavior;
        public EnemyAttackRunner.AttackStage AttackStage => _attacks.Stage;
        public float CooldownRemaining => _attacks.CooldownRemaining;
        public int SuccessfulHitCount => _attacks.SuccessfulHitCount;

        private void Awake()
        {
            _combatant = GetComponent<EnemyCombatant>();
            _motor = GetComponent<EnemyMotor2D>();
            _attacks = GetComponent<EnemyAttackRunner>();
        }

        private void OnEnable() => _combatant.Died += EnterDead;

        private void OnDisable()
        {
            _combatant.Died -= EnterDead;
            _attacks.Cancel();
            _motor.Stop();
        }

        public void AssignTarget(ICombatTarget target) => _target = target;

        public void ResetEnemy()
        {
            _combatant.ResetHealth();
            _attacks.ResetAttacks();
            _motor.ResetPose();
            _patrolDirection = 1;
            State = _combatant.IsAlive ? EnemyState.Patrol : EnemyState.Dead;
        }

        private void FixedUpdate()
        {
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
            _attacks.Advance(step, target);
            if (State == EnemyState.Dead) return;

            if (State == EnemyState.Attack)
            {
                if (_attacks.Stage == EnemyAttackRunner.AttackStage.None) State = EnemyState.Chase;
                return;
            }

            float distance = target != null ? Vector2.Distance(_motor.Position, target.Position) : float.PositiveInfinity;
            if (State == EnemyState.Patrol && distance <= behavior.DetectionRange) State = EnemyState.Chase;
            else if (State == EnemyState.Chase && distance > behavior.TargetLossRange) State = EnemyState.Patrol;

            if (State == EnemyState.Patrol)
            {
                Patrol(data, step);
                return;
            }

            Vector2 targetPosition = target.Position;
            _motor.FaceTowards(targetPosition.x);
            if (_attacks.IsInRange(targetPosition))
            {
                _motor.Stop();
                if (_attacks.TryStart(behavior.BasicAttack)) State = EnemyState.Attack;
                return;
            }

            // Stop at melee distance instead of walking through the target between physics steps.
            float verticalOffset = targetPosition.y - _motor.Position.y;
            float range = Mathf.Max(0f, data.attackRange);
            float horizontalReach = Mathf.Sqrt(Mathf.Max(0f, range * range - verticalOffset * verticalOffset));
            float destination = targetPosition.x - _motor.FacingDirection * Mathf.Max(0f, horizontalReach - 0.04f);
            _motor.StepTowards(destination, data.chaseSpeed, step);
        }

        private ICombatTarget LivingTarget()
        {
            if (_target == null || (_target is Object unityObject && unityObject == null) || !_target.IsAlive)
            {
                return null;
            }

            return _target;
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
            _motor.StepTowards(destination, data.chaseSpeed * behavior.PatrolSpeedMultiplier, step);
        }

        private void EnterDead()
        {
            State = EnemyState.Dead;
            _attacks.Cancel();
            _motor.Stop();
        }

        private void OnDrawGizmosSelected()
        {
            if (behavior == null) return;
            Vector3 position = transform.position;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(position, behavior.DetectionRange);
            Gizmos.color = new Color(0.65f, 0.5f, 0.2f);
            Gizmos.DrawWireSphere(position, behavior.TargetLossRange);

            EnemyCombatant combatant = _combatant != null ? _combatant : GetComponent<EnemyCombatant>();
            if (combatant == null || combatant.OpponentData == null) return;
            OpponentData data = combatant.OpponentData;
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(position, data.attackRange);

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
