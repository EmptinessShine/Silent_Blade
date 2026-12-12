using System;
using UnityEngine;

namespace SilentBlade.Data
{
    public enum AttackDelivery { Melee = 0, Projectile = 1 }

    [Serializable]
    public sealed class ProjectileSettings
    {
        public Sprite sprite;
        [Min(.01f)] public float speed = 3.5f;
        [Min(.01f)] public float distance = 5f;
        [Min(.01f)] public float lifetime = 2f;
        [Min(.01f)] public float halfSize = .12f;
        [Range(0f, .3f)] public float visualPulse;
        public Vector2 origin = new Vector2(.65f, 1.15f);

        internal bool Valid => float.IsFinite(speed) && speed > 0 && float.IsFinite(distance) && distance > 0
            && float.IsFinite(lifetime) && lifetime > 0 && float.IsFinite(halfSize) && halfSize > 0
            && float.IsFinite(visualPulse) && visualPulse >= 0f && visualPulse <= .3f
            && float.IsFinite(origin.x) && float.IsFinite(origin.y);
    }

    [Serializable]
    public struct RepositionSettings
    {
        public bool enabled;
        [Min(.01f)] public float preparationSeconds;
        [Min(.01f)] public float transitSeconds;
        [Min(.01f)] public float separation;

        internal bool Valid => float.IsFinite(preparationSeconds) && preparationSeconds > 0f
            && float.IsFinite(transitSeconds) && transitSeconds > 0f
            && float.IsFinite(separation) && separation > 0f;
    }

    [Serializable]
    public sealed class EnemyAttackDefinition
    {
        [SerializeField, Min(0.01f)] private float windupSeconds = 0.4f;
        [SerializeField, Min(0.01f)] private float activeSeconds = 0.12f;
        [SerializeField, Min(0.01f)] private float recoverySeconds = 0.36f;

        [SerializeField] private bool requestImpact;
        [SerializeField] private AttackDelivery delivery;
        [SerializeField] private ProjectileSettings projectile;
        [SerializeField] private RepositionSettings reposition;
        public bool RequestsImpact => requestImpact;
        public AttackDelivery Delivery => delivery;
        public RepositionSettings Reposition => reposition;
        public ProjectileSettings Projectile => projectile;

        public float WindupSeconds => Mathf.Max(0.01f, windupSeconds);
        public float ActiveSeconds => Mathf.Max(0.01f, activeSeconds);
        public float RecoverySeconds => Mathf.Max(0.01f, recoverySeconds);

        // Validate serialized values before the public duration getters clamp them.
        internal bool IsValid => float.IsFinite(windupSeconds) && windupSeconds > 0f &&
            float.IsFinite(activeSeconds) && activeSeconds > 0f &&
            float.IsFinite(recoverySeconds) && recoverySeconds > 0f &&
            (!reposition.enabled || (delivery == AttackDelivery.Melee && reposition.Valid)) &&
            (delivery == AttackDelivery.Melee || (delivery == AttackDelivery.Projectile && projectile != null && projectile.Valid));
    }
}
