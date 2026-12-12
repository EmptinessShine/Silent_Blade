using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class SwordShieldPoses
    {
        // Equipment inherits arm rotation. Keep the shield upright as its elbow lifts.
        private static Pose Hold(float arm, float swordTilt, float raise, float lean, float reach)
        {
            return new Pose
            {
                ArmFront = arm, Primary = swordTilt - arm,
                ArmBack = raise, Secondary = -raise * .9f,
                BodyAngle = lean, HeadAngle = -lean * .7f, BodyOffset = Vector2.right * reach
            };
        }

        public static Pose Stance(EnemyVisualProfile profile, EnemyState state, float breath, float stride, float motion)
        {
            if (state == EnemyState.Block) return Hold(-19f, 15f, 36f, 5f, -.045f);
            bool back = state == EnemyState.Retreat;
            float lean = back ? 6f : state == EnemyState.Chase ? -6f : -2f;
            float step = Mathf.Sin(stride) * Mathf.Sqrt(motion);
            float lift = Mathf.Cos(stride) * motion * .04f;
            float air = Mathf.Sin(breath) * profile.breathingAmplitude;
            var pose = Hold(air * 180f - step * 6f, air * 110f + step * 4f,
                (back ? 23f : 0f) + step * 3f - air * 120f, lean * motion, air);
            pose.ShinFront = step * profile.strideDegrees;
            pose.ShinBack = -pose.ShinFront;
            pose.LiftFront = Mathf.Max(0f, lift);
            pose.LiftBack = Mathf.Max(0f, -lift);
            return pose;
        }

        public static Pose Attack(EnemyAttackRunner runner, Pose entry, Pose stance, bool counter, float reach)
        {
            float t = runner.StageProgress;
            var hit = Hold(45f, -49f, -16f, -9f, reach);
            if (runner.Stage == Stage.Windup)
            {
                var ready = Hold(66f, 57f, counter ? 30f : 12f, 4f, -reach * .5f);
                var draw = Pose.Blend(entry, ready, Mathf.SmoothStep(0f, 1f, t / .63f));
                return Pose.Blend(draw, hit, Mathf.SmoothStep(0f, 1f, (t - .76f) / .24f));
            }
            if (runner.Stage == Stage.Active)
                return Pose.Blend(hit, Hold(28f, -72f, -10f, -10f, reach), Mathf.SmoothStep(0f, 1f, t));
            return Pose.Blend(entry, stance, Mathf.SmoothStep(0f, 1f, t));
        }

        public static Pose Fall(EnemyVisualProfile p, Pose from, float t)
        {
            var down = Hold(-52f, 32f, -74f, 0, 0);
            down.RootAngle = -90f;
            down.RootOffset = Vector2.up * p.fallenHeight;
            down.HeadAngle = -10f;
            down.ShinFront = -13f;
            down.ShinBack = 12f;
            var fall = Pose.Blend(from, down, Mathf.SmoothStep(0f, 1f, t * t));
            float tuck = Mathf.SmoothStep(0f, 1f, t * 2.3f);
            fall.ArmFront = Mathf.Lerp(from.ArmFront, down.ArmFront, tuck);
            fall.ArmBack = Mathf.Lerp(from.ArmBack, down.ArmBack, tuck);
            fall.Primary = Mathf.Lerp(from.Primary, down.Primary, tuck);
            fall.Secondary = Mathf.Lerp(from.Secondary, down.Secondary, tuck);
            return fall;
        }
    }
}