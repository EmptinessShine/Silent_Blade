using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class MagicStaffPoses
    {
        private static Pose Hold(float arm, float tilt, float gesture, float lean, float reach) => new Pose
        {
            ArmFront = arm, Primary = tilt - arm, ArmBack = gesture,
            BodyAngle = lean, HeadAngle = -lean * .7f, BodyOffset = Vector2.right * reach
        };

        public static Pose Stance(EnemyVisualProfile profile, EnemyState state, float breath, float stride, float motion)
        {
            if (state == EnemyState.Block) return Hold(13f, -27f, 55f, 5f, -.035f);
            bool back = state == EnemyState.Retreat;
            float lean = back ? 7f : state == EnemyState.Chase ? -6f : -2f;
            float step = Mathf.Sin(stride) * Mathf.Sqrt(motion);
            float lift = Mathf.Cos(stride) * motion * .036f;
            float air = Mathf.Sin(breath) * profile.breathingAmplitude;
            var pose = Hold(air * 175f - step * 4f, air * 150f + step * 2f,
                (back ? 24f : 0f) + step * 5f - air * 310f, lean * motion, air);
            pose.ShinFront = step * profile.strideDegrees;
            pose.ShinBack = -pose.ShinFront;
            pose.LiftFront = Mathf.Max(0f, lift);
            pose.LiftBack = Mathf.Max(0f, -lift);
            return pose;
        }

        public static Pose Cast(EnemyAttackRunner runner, Pose entry, Pose stance, float reach)
        {
            float t = runner.StageProgress;
            // The release pose meets the gameplay origin. It never creates or moves an orb.
            var release = Hold(-12f, -49f, 46f, -4f, reach);
            if (runner.Stage == Stage.Windup)
            {
                var gather = Hold(39f, 18f, 77f, 6f, -reach);
                var lift = Pose.Blend(entry, gather, Mathf.SmoothStep(0f, 1f, t / .68f));
                return Pose.Blend(lift, release, Mathf.SmoothStep(0f, 1f, (t - .78f) / .22f));
            }
            if (runner.Stage == Stage.Active)
                return Pose.Blend(release, Hold(-8f, -44f, 36f, -3f, reach), t * t);
            return Pose.Blend(entry, stance, Mathf.SmoothStep(0f, 1f, t));
        }

        public static Pose Fall(EnemyVisualProfile profile, Pose from, float t)
        {
            var down = Hold(-48f, 16f, -54f, 0f, 0f);
            down.RootAngle = -90f;
            down.RootOffset = Vector2.up * profile.fallenHeight;
            down.HeadAngle = -12f;
            down.ShinFront = -10f;
            down.ShinBack = 10f;
            var fall = Pose.Blend(from, down, Mathf.SmoothStep(0f, 1f, t * t));
            float tuck = Mathf.SmoothStep(0f, 1f, t * 2.2f);
            fall.ArmFront = Mathf.Lerp(from.ArmFront, down.ArmFront, tuck);
            fall.ArmBack = Mathf.Lerp(from.ArmBack, down.ArmBack, tuck);
            fall.Primary = Mathf.Lerp(from.Primary, down.Primary, tuck);
            return fall;
        }
    }
}