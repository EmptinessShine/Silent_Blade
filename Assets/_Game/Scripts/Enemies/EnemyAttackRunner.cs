using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [RequireComponent(typeof(EnemyCombatant), typeof(EnemyMotor2D))]
    public sealed class EnemyAttackRunner : MonoBehaviour
    {
        public enum AttackStage { None, Windup, Active, Recovery }

        private EnemyCombatant _combatant;
        private EnemyMotor2D _motor;
        private EnemyAttackDefinition _attack;
        private float _stageRemaining;
        private bool _contactResolved;

        public AttackStage Stage { get; private set; }
        public float CooldownRemaining { get; private set; }
        public int SuccessfulHitCount { get; private set; }
        public bool IsReady => Stage == AttackStage.None && CooldownRemaining <= 0f;

        private void Awake()
        {
            _combatant = GetComponent<EnemyCombatant>();
            _motor = GetComponent<EnemyMotor2D>();
        }

        public bool IsInRange(Vector2 targetPosition)
        {
            float range = Mathf.Max(0f, _combatant.OpponentData.attackRange);
            return (targetPosition - _motor.Position).sqrMagnitude <= range * range;
        }

        public bool TryStart(EnemyAttackDefinition attack)
        {
            if (!IsReady || !_combatant.IsAlive || attack == null) return false;
            _attack = attack;
            Stage = AttackStage.Windup;
            _stageRemaining = attack.WindupSeconds;
            _contactResolved = false;
            return true;
        }

        public void Advance(float seconds, ICombatTarget target)
        {
            while (Stage != AttackStage.None)
            {
                if (Stage == AttackStage.Active) TryHit(target);
                if (Stage == AttackStage.None) return;

                if (seconds < _stageRemaining)
                {
                    _stageRemaining -= seconds;
                    return;
                }

                seconds -= _stageRemaining;
                switch (Stage)
                {
                    case AttackStage.Windup:
                        Stage = AttackStage.Active;
                        _stageRemaining = _attack.ActiveSeconds;
                        break;
                    case AttackStage.Active:
                        Stage = AttackStage.Recovery;
                        _stageRemaining = _attack.RecoverySeconds;
                        break;
                    case AttackStage.Recovery:
                        Cancel();
                        CooldownRemaining = Mathf.Max(0f, _combatant.OpponentData.attackCooldown);
                        break;
                }
            }

            CooldownRemaining = Mathf.Max(0f, CooldownRemaining - seconds);
        }

        public void Cancel()
        {
            Stage = AttackStage.None;
            _attack = null;
            _stageRemaining = 0f;
            _contactResolved = false;
        }

        public void ResetAttacks()
        {
            Cancel();
            CooldownRemaining = 0f;
            SuccessfulHitCount = 0;
        }

        private void TryHit(ICombatTarget target)
        {
            if (_contactResolved || !_combatant.IsAlive || target == null || !target.IsAlive) return;

            Vector2 targetPosition = target.Position;
            if ((targetPosition.x - _motor.Position.x) * _motor.FacingDirection < 0f || !IsInRange(targetPosition)) return;

            _contactResolved = true;
            if (target.ReceiveHit(new HitInfo(_combatant.OpponentData.baseDamage, _combatant)).WasApplied)
            {
                SuccessfulHitCount++;
            }
        }
    }
}
