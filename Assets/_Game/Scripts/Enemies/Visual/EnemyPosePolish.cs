using UnityEngine;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
using Style = SilentBlade.Enemies.EnemyVisualProfile.AnimationStyle;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    internal static class EnemyPosePolish
    {
        // Only additive local pose offsets. The feet and grip are solved afterwards.
        internal static void Apply(ref Pose pose, EnemyVisualProfile p, EnemyAttackRunner attack,
            EnemyState state, float breath, float stride, float motion, float recoil)
        {
            float amount = p.vfx?.motionWeight ?? 0;
            if (amount <= 0) return;
            Stage stage = attack ? attack.Stage : Stage.None;
            Style style = p.animationStyle;
            if (stage == Stage.None)
            {
                float air = Mathf.Sin(breath);
                float weight = Mathf.Cos(stride) * motion;
                float step = Mathf.Sin(stride) * motion;
                bool heavy = style == Style.HeavyAxe || style == Style.Greatsword || style == Style.Inquisitor;
                if (state == EnemyState.Block)
                {
                    pose.BodyAngle += recoil * amount * 2;
                    pose.Primary -= recoil * amount * (style == Style.SwordShield ? 3 : 6);
                    if (style == Style.SwordShield) pose.Secondary += recoil * amount * 10;
                    return;
                }

                pose.HeadAngle += amount * (air * .9f - step * (heavy ? 2.5f : 1.2f));
                pose.BodyAngle += amount * (weight * (heavy ? 2.8f : 1.9f) + air * .7f);
                pose.BodyOffset.x += amount * step * (heavy ? .023f : .013f);
                pose.BodyOffset.y += air * amount * .005f;
                pose.ArmFront += amount * (air * (style == Style.MagicStaff ? 2.2f : .85f) - step * 2f);
                pose.ArmBack += amount * step * (style == Style.DualDaggers ? 3f : 1.5f);
                pose.Secondary -= amount * step * 1.4f;
                return;
            }

            float t = attack.StageProgress;
            float pulse = Mathf.Sin(t * Mathf.PI) * amount;
            float heft = style == Style.HeavyAxe ? 1.4f : style == Style.Greatsword || style == Style.Inquisitor ? 1.2f : 1;
            if (stage == Stage.Windup || stage == Stage.Prepare)
            {
                pose.BodyOffset.x -= pulse * .022f * heft;
                pose.BodyAngle += pulse * 2.5f * heft;
                pose.HeadAngle -= pulse * 1.3f;
                if (attack.CurrentAttackDefinition.Delivery == SilentBlade.Data.AttackDelivery.Projectile)
                    pose.ArmBack += pulse * (style == Style.MagicStaff ? 5 : 2);
            }
            else if (stage == Stage.Active)
            {
                pose.BodyOffset.x += pulse * (style == Style.Default ? .034f : .026f) * heft;
                pose.BodyAngle -= pulse * 3.2f * heft;
                pose.Primary -= pulse * (style == Style.Default ? 1.5f : 5.5f);
                pose.Secondary += pulse * (style == Style.DualDaggers ? 4.5f : 1.4f);
            }
            else if (stage == Stage.Recovery)
            {
                pose.HeadAngle += pulse * 2f;
                pose.BodyAngle -= pulse * 2.2f * heft;
                pose.ArmFront += pulse * 1.4f;
            }
        }
    }
}