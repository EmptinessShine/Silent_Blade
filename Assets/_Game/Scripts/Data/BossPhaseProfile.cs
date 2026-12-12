using UnityEngine;

namespace SilentBlade.Data
{
    [CreateAssetMenu(fileName = "BossPhase", menuName = "Silent Blade/Boss Phase")]
    public sealed class BossPhaseProfile : ScriptableObject
    {
        [SerializeField, Range(.01f, 1f)] private float healthThreshold = .5f;
        [SerializeField] private EnemyBehaviorProfile phaseTwoBehavior;
        [SerializeField] private EnemyAttackDefinition specialAttack;
        [SerializeField, Min(0f)] private float specialMinRange = 2f;
        [SerializeField, Min(0f)] private float specialMaxRange = 5f;
        [SerializeField, Min(.01f)] private float specialCooldown = 4f;

        public float HealthThreshold => healthThreshold;
        public EnemyBehaviorProfile PhaseTwoBehavior => phaseTwoBehavior;
        public EnemyAttackDefinition SpecialAttack => specialAttack;
        public float SpecialCooldown => specialCooldown;

        internal bool IsValid => healthThreshold == .5f && phaseTwoBehavior &&
            phaseTwoBehavior.BasicAttack != null && phaseTwoBehavior.BasicAttack.IsValid &&
            float.IsFinite(specialMinRange) && specialMinRange >= 0f && float.IsFinite(specialMaxRange) &&
            specialMinRange <= specialMaxRange && CanSelectSpecial(specialMinRange);

        public bool CanSelectSpecial(float distance) =>
            specialAttack != null && specialAttack.IsValid &&
            float.IsFinite(specialCooldown) && specialCooldown > 0f &&
            distance >= specialMinRange && distance <= specialMaxRange;
    }
}