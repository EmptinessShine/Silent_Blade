using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class BoneShieldbearerChecks
    {
        private sealed partial class Arena
        {
            private static bool Imported(Sprite sprite, string name)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (path != "Assets/_Game/Art/Characters/Enemies/BoneShieldbearer/" + name + ".png") return false;
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                return importer.textureType == TextureImporterType.Sprite && importer.spriteImportMode == SpriteImportMode.Single
                    && importer.filterMode == FilterMode.Bilinear && importer.alphaIsTransparency && !importer.mipmapEnabled
                    && importer.textureCompression == TextureImporterCompression.Uncompressed
                    && settings.spriteAlignment == (int)SpriteAlignment.Custom && !settings.spriteGenerateFallbackPhysicsShape
                    && sprite.GetPhysicsShapeCount() == 0 && Near(sprite.pixelsPerUnit, 300)
                    && Vector2.Distance(sprite.pivot, Vector2.Scale(settings.spritePivot, sprite.rect.size)) < .01f;
            }

            private bool Attached()
            {
                var p = rig.Profile;
                return rig.Primary.parent == rig.HandFront && rig.Secondary.parent == rig.HandBack
                    && rig.HandFront.parent == rig.ArmFront && rig.HandBack.parent == rig.ArmBack
                    && Vector3.Distance(rig.Primary.position, rig.HandFront.TransformPoint(p.primaryEquipment.offset)) < .001f
                    && Vector3.Distance(rig.Secondary.position, rig.HandBack.TransformPoint(p.secondaryEquipment.offset)) < .001f
                    && Mathf.Abs(Mathf.DeltaAngle(rig.Primary.localEulerAngles.z, p.primaryEquipment.restAngle + anim.Current.Primary)) < .01f
                    && Mathf.Abs(Mathf.DeltaAngle(rig.Secondary.localEulerAngles.z, p.secondaryEquipment.restAngle + anim.Current.Secondary)) < .01f;
            }

            private float Floor => GameObject.Find("Ground").GetComponent<SpriteRenderer>().bounds.max.y;
            private static float Bottom(Transform shin, Vector3 sole) =>
                Mathf.Min(shin.TransformPoint(sole.x, sole.z, 0).y, shin.TransformPoint(sole.y, sole.z, 0).y);
            private float Sole => Mathf.Min(Bottom(rig.ShinFront, rig.Profile.frontSole), Bottom(rig.ShinBack, rig.Profile.backSole));

            public void Visual()
            {
                var profile = rig.Profile;
                var body = ai.GetComponent<BoxCollider2D>();
                var bounds = body.bounds;
                var root = ai.transform.position;
                var placeholder = ai.transform.Find("Visual/Placeholder Body").GetComponent<SpriteRenderer>();
                Check(profile != null && profile.IsValid() && !profile.UsesSharedGrip && rig.IsBuilt && !placeholder.enabled
                    && rig.Primary.parent == rig.HandFront && rig.Secondary != null, "Independent equipment rig and fallback visibility");
                string[] names = { "Head", "Body", "ArmFront", "ArmBack", "ShinFront", "ShinBack", "Sword", "Shield" };
                Transform[] nodes = { rig.Head, rig.Body, rig.ArmFront, rig.ArmBack, rig.ShinFront, rig.ShinBack, rig.Primary, rig.Secondary };
                int[] orders = { 4, 3, 9, 0, 2, 1, 8, 6 };
                bool sorting = true;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var renderer = nodes[i].GetComponent<SpriteRenderer>();
                    if (!Imported(renderer.sprite, names[i])) throw new System.Exception("Invalid sprite or import: " + names[i]);
                    sorting &= renderer.sortingOrder == orders[i] && renderer.sortingLayerID == profile.sortingLayerId;
                }
                Check(sorting && rig.Rig.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder == 14,
                    "Eight assigned sprites, import settings, pivots and sorting");
                anim.ResetVisual();
                Check(Near(rig.Secondary.localPosition.x, .035f) && Near(rig.Secondary.localPosition.y, .05f)
                    && Near(Mathf.DeltaAngle(0, rig.Secondary.localEulerAngles.z), -58f), "Shield rest offset and rotation");
                float left = rig.Primary.position.x;
                float shieldX = rig.Secondary.position.x;
                bool aligned = Attached() && Near(Sole, Floor, .01f);
                motor.Face(1);
                anim.Step(0);
                Check(aligned && Attached() && Near(Sole, Floor, .01f) && Near(shieldX, -rig.Secondary.position.x) && shieldX < left && left < 0 && Near(left, -rig.Primary.position.x),
                    "Both grips and soles in both directions");
                var original = rig.Rig;
                Check(!rig.SetProfile(null) && placeholder.enabled && !original.gameObject.activeSelf, "Missing profile fallback");
                rig.SetProfile(profile);
                for (int i = 0; i < 20; i++) rig.Build();
                Check(rig.Rig == original && rig.Rig.parent.childCount == 3
                    && rig.Rig.GetComponentsInChildren<SpriteRenderer>(true).Length == 8, "One rig after repeated construction");
                rig.enabled = false;
                Check(!rig.IsBuilt && placeholder.enabled && !original.gameObject.activeSelf, "Disable cleans up active visuals");
                rig.enabled = true;
                anim.ResetVisual();
                Check(rig.IsBuilt && !placeholder.enabled && bounds == body.bounds && root == ai.transform.position,
                    "Restore without root or collider changes");
            }

            public IEnumerator Animation()
            {
                var profile = rig.Profile;
                Check(profile.animationStyle == EnemyVisualProfile.AnimationStyle.SwordShield, "Independent sword and shield style");
                anim.Step(.3f);
                Check(Mathf.Abs(anim.Current.ArmFront) > .1f && Attached(), "Idle breathing with shared grip");
                Reset(4.5f);
                for (int i = 0; i < 9; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Patrol && Mathf.Abs(anim.Current.ShinFront) > 1 && Attached(), "Patrol stride");
                Place(hero, motor.Position.x - 2.9f);
                for (int i = 0; i < 10; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -4.9f && Attached(), "Chase lean from motion");
                Reset(.5f);
                for (int i = 0; i < 5; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Retreat && anim.Current.BodyAngle > 3 && anim.Current.ArmBack > 18 && Attached(), "Retreat leans back");

                Reset();
                var head = rig.Head.GetComponent<SpriteRenderer>();
                hp.ReceiveHit(new HitInfo(15, Player));
                anim.Step(0);
                float recoil = anim.Current.HeadAngle;
                float green = head.color.g;
                Check(green < .75f && recoil > 5, "Normal hurt flash and recoil");
                anim.Step(.3f);
                anim.Step(0);
                Check(head.color == Color.white && Mathf.Abs(anim.Current.HeadAngle) < 1, "Hurt tint clears");

                Reset(1.18f, true);
                float readyY = rig.Secondary.position.y;
                hero.RequestLightAttack();
                hero.Tick(0);
                anim.Step(.4f);
                Check(ai.State == EnemyState.Block && rig.Secondary.position.y > readyY + .25f
                    && anim.Current.ArmBack > 30 && Attached() && ai.SuccessfulBlocks == 0, "Shield rises before contact");
                float guardedAngle = anim.Current.HeadAngle;
                hero.Tick(.13f);
                anim.Step(0);
                Check(hero.SuccessfulHits == 1 && ai.SuccessfulBlocks == 1 && hp.CurrentHealth == 162
                    && anim.Current.HeadAngle > guardedAngle && anim.Current.HeadAngle - guardedAngle < recoil * .4f
                    && head.color.g > green && head.color.g < 1, $"Reduced recoil and tint, Player light 165 -> {hp.CurrentHealth}");
                for (int i = 0; i < 42 && ai.State == EnemyState.Block; i++) yield return tick;
                anim.Step(0);
                Check(ai.CounterattackCount == 1 && anim.IsCounterattack && runner.AttackCount == 1
                    && runner.Stage == Stage.Windup && Attached(), "Block to counter windup");
                for (int i = 0; i < 15; i++) yield return tick;
                anim.Step(0);
                Check(anim.Current.ArmFront > 60 && anim.Current.ArmBack > 25 && Attached(), "Counter keeps shield up on draw");
                for (int i = 0; i < 50 && runner.Stage != Stage.None; i++) yield return tick;
                anim.Step(0);
                Check(Life == 84 && ai.SuccessfulHitCount == 1 && runner.CompletedSequenceCount == 1
                    && !anim.IsCounterattack && ai.RetreatCount == 0 && head.color == Color.white,
                    "One counter ends without combo, retreat or lingering tint");

                Reset(1.3f);
                hero.RequestLightAttack();
                hero.Tick(0);
                hero.Tick(.13f);
                anim.Step(.2f);
                Check(hp.CurrentHealth == 150 && ai.State != EnemyState.Block && !anim.IsCounterattack
                    && ai.CounterattackCount == 0 && anim.Current.ArmBack < 10, "Failed defense does not show a counter");
                for (int i = 0; i < 8; i++) yield return tick;

                Reset();
                StartSwing();
                float floor = Floor;
                Vector3 root = ai.transform.position;
                float high = 0, contact = 0, recovery = float.PositiveInfinity;
                bool valid = true;
                for (int i = 1; i <= 103; i++)
                {
                    runner.Advance(.01f, Player);
                    anim.Step(.01f);
                    valid &= Attached() && Near(Sole, floor, .012f) && anim.AttackStage == runner.Stage;
                    if (i == 30 && runner.Stage == Stage.Windup) high = anim.Current.ArmFront;
                    if (i == 46 && runner.Stage == Stage.Active) contact = anim.Current.ArmFront;
                    if (i == 103 && runner.Stage == Stage.Recovery) recovery = anim.Current.ArmFront;
                }
                Check(valid && high > 60 && contact > 42 && contact < 47 && Mathf.Abs(recovery) < 2,
                    "Sword phases, independent attachments and ground across 103 samples");
                Vector3 tip = rig.Primary.TransformPoint(Vector3.up);
                Vector3 center = rig.Secondary.position;
                float progress = runner.StageProgress;
                for (int i = 0; i < 500; i++) anim.Step(0);
                Check(Vector3.Distance(tip, rig.Primary.TransformPoint(Vector3.up)) < .0001f && root == ai.transform.position
                    && center == rig.Secondary.position && Life == 84 && hp.CurrentHealth == 165 && ai.State == EnemyState.Patrol
                    && runner.StageProgress == progress && runner.SuccessfulHitCount == 1,
                    "No drift, FSM, extra damage, root or timing changes");

                Reset();
                yield return tick;
                runner.Advance(.3f, Player);
                anim.Step(0);
                hp.ReceiveHit(new HitInfo(165, Player));
                anim.Step(.3f);
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && runner.Stage == Stage.None && Attached(),
                    "Interrupted swing starts a fall");
                anim.Step(1);
                var end = rig.Primary.position;
                var shield = rig.Secondary.position;
                for (int i = 0; i < 5; i++) { anim.enabled = false; anim.enabled = true; anim.Step(.1f); }
                Check(Near(anim.Current.RootAngle, -90) && rig.Primary.position == end && rig.Secondary.position == shield
                    && Attached() && ai.State == EnemyState.Dead && hp.CurrentHealth == 0 && Life == 100, "Stable death across animator cycles");
                Reset(1.2f, true);
                Check(Near(anim.Current.RootAngle, 0) && Attached() && hp.IsAlive && runner.IsReady, "Living pose after reset");
                ai.NotifyIncomingAttack(Player, 1);
                hp.ReceiveHit(new HitInfo(15, Player));
                anim.Step(.3f);
                Place(hero, 1.2f);
                hp.ReceiveHit(new HitInfo(165, Player));
                anim.Step(.35f);
                Check(!hp.IsAlive && ai.State == EnemyState.Dead && ai.BlockRemaining == 0 && anim.Current.RootAngle < -1
                    && anim.Current.RootAngle > -90 && Attached(), "Rear KO interrupts shield during second fall");
                anim.Step(1);
                yield return tick;
                Check(ai.CounterattackCount == 0 && runner.Stage == Stage.None && Near(anim.Current.RootAngle, -90)
                    && head.color == Color.white && Attached(), "No pending counter after death");
            }
        }
    }
}
