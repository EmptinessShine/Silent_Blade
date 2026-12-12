using System;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [Serializable]
    public sealed class EnemyVfxSettings
    {
        public enum FlightStyle { None, Magic, Fire }

        public Sprite streak, spark, halo, flame;
        public bool primaryTrail, secondaryTrail, shieldSparks, bossAura, shadowDash;
        public FlightStyle flightStyle;
        public Color accent = Color.white;
        public Color alternate = Color.white;
        [Range(.02f, .4f)] public float trailWidth = .08f;
        [Range(1, 6)] public int trailSegments = 5;
        [Range(4, 24)] public int burstCapacity = 16;
        [Range(0f, 1f)] public float motionWeight = .8f;
        [Range(0f, 1f)] public float impactWeight = .55f;
        public bool HasSprites => streak || spark || halo || flame;

        internal int TrailCapacity => Mathf.Clamp(trailSegments, 1, 6) *
            ((primaryTrail ? 1 : 0) + (secondaryTrail ? 1 : 0));
        internal int BurstCapacity => Mathf.Clamp(burstCapacity, 4, 24);
    }
}