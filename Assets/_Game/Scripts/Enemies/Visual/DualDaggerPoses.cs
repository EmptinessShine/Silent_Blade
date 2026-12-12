using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    // Pure local pose samples. The shared animator owns transforms, tint, mirroring inputs and lifecycle.
    internal static class DualDaggerPoses
    {
        public static Pose Ready(float breath) => new Pose
        {
            BodyAngle = -5f + breath, HeadAngle = 3f - breath * 1.5f,
            BodyOffset = new Vector2(0.015f, -0.035f),
            ArmFront = 5f + 2f * breath, ArmBack = -1.5f * breath,
            ShinFront = 12f, ShinBack = -12f,
            Primary = -breath, Secondary = 2f * breath
        };

        private static Pose Guard => new Pose
        {
            BodyAngle = 3f, HeadAngle = -9f, BodyOffset = new Vector2(-0.035f, -0.055f),
            ArmFront = 41f, ArmBack = -15f, Primary = 72f, Secondary = 18f,
            ShinFront = 16f, ShinBack = -15f
        };

        public static Pose Stance(EnemyVisualProfile p, EnemyState state, float breath, float stride, float motion)
        {
            if (state == EnemyState.Block) return Guard;
            float inhale = Mathf.Sin(breath);
            var ready = Ready(inhale);
            ready.BodyOffset.y += inhale * p.breathingAmplitude;
            bool retreat = state == EnemyState.Retreat;
            bool chase = state == EnemyState.Chase;
            var moving = retreat ? Guard : ready;
            float swing = Mathf.Sin(stride);
            float lift = Mathf.Cos(stride) * (chase ? 0.065f : 0.045f);
            moving.BodyAngle = retreat ? 7f : chase ? -14f : -6f;
            moving.HeadAngle = -moving.BodyAngle * 0.72f;
            moving.ShinFront = swing * p.strideDegrees + 5f;
            moving.ShinBack = -moving.ShinFront;
            moving.LiftFront = Mathf.Max(0f, lift);
            moving.LiftBack = Mathf.Max(0f, -lift);
            moving.BodyOffset.y = -0.02f + 0.014f * swing * swing;
            if (!retreat)
            {
                moving.ArmFront = (chase ? -14f : 0f) - swing * 10f;
                moving.ArmBack = (chase ? -22f : -6f) + swing * 9f;
                moving.Primary = (chase ? 36f : 9f) + swing * 6f;
                moving.Secondary = (chase ? 40f : 10f) - swing * 5f;
            }
            else
            {
                moving.ArmFront += swing * 4f;
                moving.ArmBack -= swing * 4f;
            }
            return Pose.Blend(retreat ? Guard : ready, moving, Mathf.Sqrt(motion));
        }

        // Shared endpoint of recovery 0 and windup 1, even if a render frame skips the transition.
        private static Pose Link => new Pose
        {
            BodyAngle = -7f, HeadAngle = 5f, ArmFront = 29f, Primary = 40f,
            ArmBack = -26f, Secondary = 37f, ShinFront = 13f, ShinBack = -15f
        };

        public static Pose Attack(EnemyAttackRunner runner, Pose entry, Pose stance, bool counter, float reach)
        {
            if (runner.CurrentAttackDefinition == null || runner.CurrentAttackIndex < 0) return stance;
            int index = runner.CurrentAttackIndex;
            bool rear = (index & 1) != 0;
            bool more = index + 1 < runner.AttackCount;
            counter &= runner.AttackCount == 1;
            float t = runner.StageProgress;
            var draw = rear ? new Pose
            {
                BodyAngle = 6f, HeadAngle = -6f, ArmFront = 36f, Primary = 65f,
                ArmBack = -45f, Secondary = 65f, ShinFront = 14f, ShinBack = -13f
            } : counter ? Guard : new Pose
            {
                BodyAngle = 4f, HeadAngle = -8f, ArmFront = -30f, Primary = 50f,
                ArmBack = 10f, Secondary = 12f, ShinFront = 13f, ShinBack = -12f
            };
            draw.BodyOffset = new Vector2(-reach * 0.7f, -0.04f);
            var contact = new Pose
            {
                BodyAngle = rear ? -15f : counter ? -7f : -11f, HeadAngle = 7f,
                BodyOffset = new Vector2(reach * (rear ? 1.45f : 1f), -0.035f),
                ShinFront = 15f, ShinBack = -18f,
                ArmFront = rear ? 14f : counter ? 65f : 54f,
                Primary = rear ? 74f : counter ? -30f : -8f,
                ArmBack = rear ? 30f : -12f, Secondary = rear ? -68f : 25f
            };
            if (runner.Stage == Stage.Windup)
            {
                var start = index == 0 ? entry : Link;
                float release = counter ? 0.4f : 0.62f;
                var load = Pose.Blend(start, draw, Mathf.SmoothStep(0f, 1f, t / release));
                return Pose.Blend(load, contact, Mathf.SmoothStep(0f, 1f, (t - release) / (1f - release)));
            }
            var finish = contact;
            if (rear) { finish.ArmBack += 22f; finish.Secondary += 16f; }
            else { finish.ArmFront -= counter ? 10f : 29f; finish.Primary -= 13f; }
            if (runner.Stage == Stage.Active)
                return Pose.Blend(contact, finish, Mathf.SmoothStep(0f, 1f, t));
            return Pose.Blend(finish, more ? Link : counter ? stance : Guard, Mathf.SmoothStep(0f, 1f, t));
        }

        public static Pose Fall(Pose from, Pose down, float t)
        {
            // Fold the arms before the body turns over, including when interrupted mid-swing.
            var folded = down;
            folded.RootOffset = Vector2.zero;
            folded.RootAngle = 0f;
            folded.BodyAngle = -9f;
            folded.HeadAngle = 8f;
            var release = Pose.Blend(from, folded, Mathf.SmoothStep(0f, 1f, t * 3.2f));
            float turn = Mathf.SmoothStep(0f, 1f, t * t);
            var fall = Pose.Blend(release, down, turn);
            // Keep the feet near the floor until the torso takes the weight.
            fall.RootOffset = down.RootOffset * (turn * turn * turn);
            return fall;
        }
    }
}
