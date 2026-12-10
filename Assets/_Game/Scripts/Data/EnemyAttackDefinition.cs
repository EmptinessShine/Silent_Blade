using System;
using UnityEngine;

namespace SilentBlade.Data
{
    [Serializable]
    public sealed class EnemyAttackDefinition
    {
        [SerializeField, Min(0.01f)] private float windupSeconds = 0.4f;
        [SerializeField, Min(0.01f)] private float activeSeconds = 0.12f;
        [SerializeField, Min(0.01f)] private float recoverySeconds = 0.36f;

        public float WindupSeconds => Mathf.Max(0.01f, windupSeconds);
        public float ActiveSeconds => Mathf.Max(0.01f, activeSeconds);
        public float RecoverySeconds => Mathf.Max(0.01f, recoverySeconds);
    }
}
