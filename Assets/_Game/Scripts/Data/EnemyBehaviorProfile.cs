using System.Collections.Generic;
using UnityEngine;

namespace SilentBlade.Data
{
    [CreateAssetMenu(fileName = "EnemyBehavior", menuName = "Silent Blade/Enemy Behavior")]
    public sealed class EnemyBehaviorProfile : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float detectionRange = 2.8f;
        [SerializeField, Min(0.2f)] private float targetLossRange = 3.8f;
        [SerializeField, Range(0.1f, 1f)] private float patrolSpeedMultiplier = 0.45f;
        [SerializeField, Min(0.01f)] private float chaseSpeedMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float attackRangeMultiplier = 1f;
        [SerializeField, Min(0.01f)] private float attackCooldownMultiplier = 1f;
        [SerializeField] private EnemyAttackDefinition basicAttack = new EnemyAttackDefinition();
        [SerializeField] private EnemyAttackDefinition[] followUpAttacks = System.Array.Empty<EnemyAttackDefinition>();

        [Header("Block and Counterattack")]
        [Tooltip("Reaction distance in world units. Zero uses the normal melee range.")]
        [SerializeField, Min(0f)] private float blockReactionRange;
        [SerializeField, Min(0.02f)] private float blockDuration = 0.5f;
        [SerializeField, Range(0f, 1f)] private float blockDamageReduction = 0.6f;
        [SerializeField, Min(0.02f)] private float blockCooldown = 1.8f;
        [SerializeField, Range(0f, 1f)] private float counterattackChance = 0.45f;

        [Header("Retreat")]
        [SerializeField] private bool retreatAfterCombo;
        [SerializeField, Min(0f)] private float retreatTriggerDistance = 0.65f;
        [SerializeField, Min(0.02f)] private float retreatDuration = 0.35f;
        [SerializeField, Min(0.1f)] private float retreatSpeedMultiplier = 0.8f;
        [SerializeField, Min(0.02f)] private float retreatCooldown = 3f;

        public float DetectionRange => Mathf.Max(0.1f, detectionRange);
        public float TargetLossRange => Mathf.Max(DetectionRange + 0.1f, targetLossRange);
        public float PatrolSpeedMultiplier => Mathf.Clamp(patrolSpeedMultiplier, 0.1f, 1f);
        public float ChaseSpeed(OpponentData data) => data.chaseSpeed * Mathf.Max(0.01f, chaseSpeedMultiplier);
        public float AttackRange(OpponentData data) => Mathf.Max(0f, data.attackRange * Mathf.Max(0.01f, attackRangeMultiplier));
        public float AttackCooldown(OpponentData data) => Mathf.Max(0f, data.attackCooldown * Mathf.Max(0.01f, attackCooldownMultiplier));
        public bool RetreatAfterCombo => retreatAfterCombo;
        public EnemyAttackDefinition BasicAttack => basicAttack;
        public IReadOnlyList<EnemyAttackDefinition> FollowUpAttacks =>
            followUpAttacks ?? System.Array.Empty<EnemyAttackDefinition>();
        public float BlockReactionRange(OpponentData data) => blockReactionRange > 0f ? blockReactionRange : AttackRange(data);
        public float BlockDuration => Mathf.Max(0.02f, blockDuration);
        public float BlockDamageReduction => Mathf.Clamp01(blockDamageReduction);
        public float BlockCooldown => Mathf.Max(0.02f, blockCooldown);
        public float CounterattackChance => Mathf.Clamp01(counterattackChance);
        public float RetreatTriggerDistance => Mathf.Max(0f, retreatTriggerDistance);
        public float RetreatDuration => Mathf.Max(0.02f, retreatDuration);
        public float RetreatSpeedMultiplier => Mathf.Max(0.1f, retreatSpeedMultiplier);
        public float RetreatCooldown => Mathf.Max(0.02f, retreatCooldown);
    }
}
