using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class CursedKingPoses
    {
        private static Pose Hold(float arm, float blade, float lean, float reach) => new Pose
        {
            ArmFront = arm, Primary = blade - arm, BodyAngle = lean,
            HeadAngle = -lean * .65f, BodyOffset = Vector2.right * reach
        };

        internal static Pose Stance(EnemyVisualProfile p, EnemyState state, float breath,
            float stride, float motion, bool cursed)
        {
            if (state == EnemyState.Block) return Hold(18, 48, 5, -.05f);
            float step = Mathf.Sin(stride) * Mathf.Sqrt(motion);
            float lift = Mathf.Cos(stride) * motion * .045f;
            float lean = state == EnemyState.Chase ? -9 : state == EnemyState.Retreat ? 8 : -2;
            float air = Mathf.Sin(breath) * p.breathingAmplitude;
            var pose = Hold(air * 150 - step * 6, air * 220 + step * 5 + (cursed ? -13 : 0),
                lean * motion - (cursed ? 3 : 0), air);
            pose.ShinFront = step * p.strideDegrees;
            pose.ShinBack = -pose.ShinFront;
            pose.LiftFront = Mathf.Max(0f, lift);
            pose.LiftBack = Mathf.Max(0f, -lift);
            return pose;
        }

        internal static Pose Attack(EnemyAttackRunner runner, Pose entry, Pose stance, float reach, bool counter)
        {
            float t = runner.StageProgress;
            float smooth = Mathf.SmoothStep(0, 1, t);
            bool second = runner.CurrentAttackIndex == 1;
            if (runner.Stage == Stage.Prepare)
                return Pose.Blend(entry, Hold(-13, 73, 12, -.10f), smooth);
            if (runner.Stage == Stage.Reposition)
                return Pose.Blend(entry, Hold(8, -36, -17, .06f), smooth);

            var draw = runner.IsRepositionAttack ? Hold(30, 37, 8, -.05f) :
                counter ? Hold(7, 36, 4, -.06f) :
                second ? Hold(15, -53, -6, -.045f) : Hold(43, 67, 8, -.075f);
            var hit = runner.IsRepositionAttack ? Hold(25, -12, -12, reach) :
                second ? Hold(27, 31, -9, reach) : Hold(16, -21, -9, reach);
            if (runner.Stage == Stage.Windup)
            {
                var wind = Pose.Blend(entry, draw, Mathf.SmoothStep(0, 1, t * 1.5f));
                return Pose.Blend(wind, hit, Mathf.SmoothStep(0, 1, (t - .78f) / .22f));
            }
            if (runner.Stage == Stage.Active)
                return Pose.Blend(hit, second ? Hold(23, 58, -5, reach) :
                    Hold(4, -53, -4, reach * .85f), smooth);
            bool chains = runner.CurrentAttackIndex + 1 < runner.AttackCount;
            return Pose.Blend(entry, chains ? Hold(12, -48, -4, 0) : stance, smooth);
        }
    }
}