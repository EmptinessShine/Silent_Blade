using UnityEngine;

namespace SilentBlade.Data
{
    [CreateAssetMenu(fileName = "EnemyBehavior", menuName = "Silent Blade/Enemy Behavior")]
    public sealed class EnemyBehaviorProfile : ScriptableObject
    {
        [SerializeField, Min(0.1f)] private float detectionRange = 2.8f;
        [SerializeField, Min(0.2f)] private float targetLossRange = 3.8f;
        [SerializeField, Range(0.1f, 1f)] private float patrolSpeedMultiplier = 0.45f;
        [SerializeField] private EnemyAttackDefinition basicAttack = new EnemyAttackDefinition();

        public float DetectionRange => Mathf.Max(0.1f, detectionRange);
        public float TargetLossRange => Mathf.Max(DetectionRange + 0.1f, targetLossRange);
        public float PatrolSpeedMultiplier => Mathf.Clamp(patrolSpeedMultiplier, 0.1f, 1f);
        public EnemyAttackDefinition BasicAttack => basicAttack;
    }
}
