using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class GreatswordPoses
    {
        // The blade inherits the lead shoulder. Turn it independently in body space.
        private static Pose Guard(float arm, float blade, float lean, float reach) => new Pose
        {
            ArmFront = arm, Primary = blade - arm, BodyAngle = lean,
            HeadAngle = -lean * .65f, BodyOffset = Vector2.right * reach
        };

        public static Pose Stance(EnemyVisualProfile p, EnemyState state, float breath, float stride, float motion)
        {
            if (state == EnemyState.Block) return Guard(21, 48, 4, -.035f);
            float step = Mathf.Sin(stride) * Mathf.Sqrt(motion);
            float lift = Mathf.Cos(stride) * motion * .036f;
            float sway = Mathf.Sin(breath) * p.breathingAmplitude;
            float lean = state == EnemyState.Retreat ? 6 : state == EnemyState.Chase ? -8 : -2;
            var pose = Guard(130 * sway - 4 * step, 180 * sway + 6 * step, lean * motion, sway);
            pose.ShinFront = step * p.strideDegrees;
            pose.ShinBack = -pose.ShinFront;
            pose.LiftFront = Mathf.Max(0, lift);
            pose.LiftBack = Mathf.Max(0, -lift);
            return pose;
        }

        public static Pose Attack(EnemyAttackRunner runner, Pose entry, Pose stance, float reach)
        {
            float t = runner.StageProgress;
            var contact = Guard(20, -7, -8, reach);
            if (runner.Stage == Stage.Windup)
            {
                var drawn = Guard(43, 75, 9, -reach * .75f);
                var ready = Pose.Blend(entry, drawn, Mathf.SmoothStep(0, 1, t / .68f));
                return Pose.Blend(ready, contact, Mathf.SmoothStep(0, 1, (t - .82f) / .18f));
            }
            if (runner.Stage == Stage.Active)
                return Pose.Blend(contact, Guard(2, -48, -7, reach), Mathf.SmoothStep(0, 1, t));
            return Pose.Blend(entry, stance, Mathf.SmoothStep(0, 1, t * t));
        }

        public static Pose Fall(EnemyVisualProfile p, Pose from, float t)
        {
            var down = Guard(-17, 72, 0, 0);
            down.RootAngle = -90;
            down.RootOffset = Vector2.up * p.fallenHeight;
            down.HeadAngle = -12;
            down.ShinFront = -9;
            down.ShinBack = 12;
            // Fold the sword in before the torso rotates to the floor.
            var tucked = Pose.Blend(from, down, Mathf.SmoothStep(0, 1, t * 3));
            var pose = Pose.Blend(from, down, Mathf.SmoothStep(0, 1, t * t));
            pose.ArmFront = tucked.ArmFront;
            pose.Primary = tucked.Primary;
            return pose;
        }
    }
}
