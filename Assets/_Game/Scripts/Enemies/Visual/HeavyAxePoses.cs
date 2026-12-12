using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class HeavyAxePoses
    {
        // The primary sprite inherits shoulder rotation. Specify the shaft tilt in body space.
        private static Pose Hold(float arm, float tilt, float lean, float reach)
        {
            return new Pose
            {
                ArmFront = arm, Primary = tilt - arm,
                BodyAngle = lean, HeadAngle = -lean * 0.65f, BodyOffset = Vector2.right * reach
            };
        }

        public static Pose Stance(EnemyVisualProfile p, EnemyState state, float breath, float stride, float motion)
        {
            if (state == EnemyState.Block) return Hold(13f, 30f, 5f, -0.04f);
            float step = Mathf.Sin(stride) * Mathf.Sqrt(motion);
            float lift = Mathf.Cos(stride) * motion * 0.047f;
            float lean = state == EnemyState.Retreat ? 7f : state == EnemyState.Chase ? -7f : -3f;
            float air = Mathf.Sin(breath) * p.breathingAmplitude;
            var pose = Hold(air * 155f - step * 5f, air * 220f + step * 4f, lean * motion, air);
            pose.ShinFront = step * p.strideDegrees;
            pose.ShinBack = -pose.ShinFront;
            pose.LiftFront = Mathf.Max(0f, lift);
            pose.LiftBack = Mathf.Max(0f, -lift);
            return pose;
        }

        public static Pose Attack(EnemyAttackRunner runner, Pose entry, Pose stance, float reach)
        {
            float t = runner.StageProgress;
            // Finish the downswing at first possible contact, then carry the weight through.
            var impact = Hold(34f, -32f, -10f, reach);
            if (runner.Stage == Stage.Windup)
            {
                var high = Hold(78f, 66f, 6f, -reach * 0.55f);
                var raised = Pose.Blend(entry, high, Mathf.SmoothStep(0f, 1f, t / 0.64f));
                return Pose.Blend(raised, impact, Mathf.Pow(Mathf.Clamp01((t - 0.77f) / 0.23f), 2f));
            }
            if (runner.Stage == Stage.Active)
                return Pose.Blend(impact, Hold(20f, -43f, -12f, reach), Mathf.SmoothStep(0f, 1f, t));
            return Pose.Blend(entry, stance, Mathf.SmoothStep(0f, 1f, t));
        }

        public static Pose Fall(EnemyVisualProfile profile, Pose from, float t)
        {
            var down = Hold(10f, 66f, 0f, 0f);
            down.RootAngle = -90f;
            down.RootOffset = Vector2.up * profile.fallenHeight;
            down.HeadAngle = -14f;
            down.ShinFront = -12f;
            down.ShinBack = 8f;
            var fall = Pose.Blend(from, down, Mathf.SmoothStep(0f, 1f, t * t));
            // Bring the shaft alongside the body before it rolls onto the floor.
            float tuck = Mathf.SmoothStep(0f, 1f, t * 2.5f);
            fall.ArmFront = Mathf.Lerp(from.ArmFront, down.ArmFront, tuck);
            fall.Primary = Mathf.Lerp(from.Primary, down.Primary, tuck);
            return fall;
        }
    }
}