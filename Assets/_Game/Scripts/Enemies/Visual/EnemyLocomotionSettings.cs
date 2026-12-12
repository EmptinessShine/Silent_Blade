using System;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [Serializable]
    public sealed class EnemyLocomotionSettings
    {
        public bool enabled;
        [Min(.1f)] public float walkCycleDistance = .76f;
        [Min(.1f)] public float runCycleDistance = 1.16f;
        [Min(.1f)] public float walkSpeed = 1.05f;
        [Min(.15f)] public float runSpeed = 2.65f;
        [Min(0)] public float walkLift = .085f;
        [Min(0)] public float runLift = .15f;
        [Min(0)] public float runLean = 8f;
        [Min(0)] public float contactDrop = .023f;
        [Min(0)] public float armInertia = 3f;
        [Min(.05f)] public float maxLegCorrection = .20f;
        [Range(.5f, .7f)] public float walkContact = .62f;
    }
}