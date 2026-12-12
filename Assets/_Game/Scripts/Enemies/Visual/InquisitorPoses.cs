using SilentBlade.Data;
using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class InquisitorPoses
    {
        public static Pose Stance(EnemyVisualProfile profile, EnemyState state,
            float breath, float stride, float motion, bool awakened)
        {
            var pose = GreatswordPoses.Stance(profile, state, breath, stride, motion);
            if (awakened && state != EnemyState.Block)
            {
                pose.BodyAngle -= 4;
                pose.ArmFront += 7;
                pose.Primary -= 12;
            }
            return pose;
        }

        public static Pose Attack(EnemyAttackRunner runner, Pose entry, Pose stance, float reach, bool counter)
        {
            float t = runner.StageProgress;
            if (runner.CurrentAttackDefinition.Delivery != AttackDelivery.Projectile)
            {
                var strike = GreatswordPoses.Attack(runner, entry, stance, reach);
                if (counter)
                {
                    strike.HeadAngle -= 4;
                    strike.BodyOffset.x *= .75f;
                }
                return strike;
            }

            var gather = new Pose
            {
                ArmFront = 27, Primary = 30, BodyAngle = 9,
                HeadAngle = -6, BodyOffset = new Vector2(-.10f, -.02f)
            };
            var release = new Pose
            {
                ArmFront = 21, Primary = -29, BodyAngle = -13,
                HeadAngle = 8, BodyOffset = new Vector2(.14f, -.025f)
            };
            if (runner.Stage == Stage.Windup)
                return Pose.Blend(entry, gather, Mathf.SmoothStep(0, 1, t * 1.5f));
            if (runner.Stage == Stage.Active)
                return Pose.Blend(release, gather, .16f * t);
            return Pose.Blend(entry, stance, Mathf.SmoothStep(0, 1, t));
        }

        public static Pose Fall(EnemyVisualProfile profile, Pose from, float progress) =>
            GreatswordPoses.Fall(profile, from, progress);
    }
}