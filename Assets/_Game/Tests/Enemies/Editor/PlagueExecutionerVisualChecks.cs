using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class PlagueExecutionerChecks
    {
        private sealed partial class Arena
        {
            private static bool Imported(Sprite sprite, string name)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (path != "Assets/_Game/Art/Characters/Enemies/PlagueExecutioner/" + name + ".png") return false;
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

            private bool Grip()
            {
                Vector3 hand = rig.Primary.InverseTransformPoint(rig.HandBack.position);
                return Vector3.Distance(rig.Primary.position, rig.HandFront.position) < .001f
                    && Mathf.Abs(hand.x) < .008f && hand.y > .1f && hand.y < 1.13f;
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
                Check(profile != null && profile.IsValid() && profile.UsesSharedGrip && rig.IsBuilt && !placeholder.enabled
                    && rig.Primary.parent == rig.HandFront && rig.Secondary == null, "Runtime shared rig and fallback visibility");
                string[] names = { "Head", "Body", "ArmFront", "ArmBack", "ShinFront", "ShinBack", "Axe" };
                Transform[] nodes = { rig.Head, rig.Body, rig.ArmFront, rig.ArmBack, rig.ShinFront, rig.ShinBack, rig.Primary };
                int[] orders = { 4, 3, 7, 0, 2, 1, 6 };
                bool sorting = true;
                for (int i = 0; i < nodes.Length; i++)
                {
                    var renderer = nodes[i].GetComponent<SpriteRenderer>();
                    if (!Imported(renderer.sprite, names[i])) throw new System.Exception("Invalid sprite or import: " + names[i]);
                    sorting &= renderer.sortingOrder == orders[i] && renderer.sortingLayerID == profile.sortingLayerId;
                }
                Check(sorting && rig.Rig.GetComponent<UnityEngine.Rendering.SortingGroup>().sortingOrder == 14,
                    "Seven assigned sprites, import settings, pivots and sorting");
                anim.ResetVisual();
                float left = rig.Primary.position.x;
                bool aligned = Grip() && Near(Sole, Floor, .01f);
                motor.Face(1);
                anim.Step(0);
                Check(aligned && Grip() && Near(Sole, Floor, .01f) && left < 0 && Near(left, -rig.Primary.position.x),
                    "Both grips and soles in both directions");
                var original = rig.Rig;
                Check(!rig.SetProfile(null) && placeholder.enabled && !original.gameObject.activeSelf, "Missing profile fallback");
                rig.SetProfile(profile);
                for (int i = 0; i < 20; i++) rig.Build();
                Check(rig.Rig == original && rig.Rig.parent.childCount == 3
                    && rig.Rig.GetComponentsInChildren<SpriteRenderer>(true).Length == 7, "One rig after repeated construction");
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
                Check(profile.animationStyle == EnemyVisualProfile.AnimationStyle.HeavyAxe, "Heavy animation style");
                anim.Step(.3f);
                Check(Mathf.Abs(anim.Current.ArmFront) > .1f && Grip(), "Idle breathing with shared grip");
                Reset(4.5f);
                for (int i = 0; i < 9; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Patrol && Mathf.Abs(anim.Current.ShinFront) > 1 && Grip(), "Patrol stride");
                Place(hero, motor.Position.x - 2.9f);
                for (int i = 0; i < 10; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -5 && Grip(), "Chase lean from motion");
                Reset(.5f);
                for (int i = 0; i < 5; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Retreat && anim.Current.BodyAngle > 3 && Grip(), "Retreat leans back");

                Reset(1.35f, true);
                hero.RequestLightAttack();
                hero.Tick(0);
                anim.Step(.4f);
                Check(ai.State == EnemyState.Block && anim.Current.Primary > 10 && Grip(), "Defensive pose on real telegraph");
                for (int i = 0; i < 40 && ai.State == EnemyState.Block; i++) yield return tick;
                anim.Step(0);
                Check(ai.SuccessfulBlocks == 1 && hp.CurrentHealth == 134 && ai.CounterattackCount == 1
                    && anim.IsCounterattack && runner.AttackCount == 1 && runner.Stage == Stage.Windup, "Block reduces 15 to 6 and starts single counter");
                for (int i = 0; i < 85 && runner.Stage != Stage.None; i++) yield return tick;
                Check(Life == 85 && ai.SuccessfulHitCount == 1 && runner.CompletedSequenceCount == 1 && ai.RetreatCount == 0,
                    "One heavy counter without post-combo retreat");

                Reset();
                var head = rig.Head.GetComponent<SpriteRenderer>();
                hp.ReceiveHit(new HitInfo(8, Player));
                anim.Step(0);
                Check(head.color.g < .75f && anim.Current.HeadAngle > 5, "Hurt flash and recoil");
                anim.Step(.3f);
                anim.Step(0);
                Check(head.color == Color.white && Mathf.Abs(anim.Current.HeadAngle) < 1, "Hurt tint clears");

                Reset();
                StartSwing();
                float floor = Floor;
                Vector3 root = ai.transform.position;
                float high = 0, contact = 0, recovery = 0;
                bool valid = true;
                for (int i = 1; i <= 152; i++)
                {
                    runner.Advance(.01f, Player);
                    anim.Step(.01f);
                    valid &= Grip() && Near(Sole, floor, .012f) && anim.AttackStage == runner.Stage;
                    if (i == 48 && runner.Stage == Stage.Windup) high = anim.Current.ArmFront;
                    if (i == 71 && runner.Stage == Stage.Active) contact = anim.Current.ArmFront;
                    if (i == 150 && runner.Stage == Stage.Recovery) recovery = anim.Current.ArmFront;
                }
                Check(valid && high > 70 && contact > 30 && contact < 40 && Mathf.Abs(recovery) < 2,
                    "Phase synchronization, distinct poses, grip and ground across 152 samples");
                Vector3 tip = rig.Primary.TransformPoint(Vector3.up);
                float progress = runner.StageProgress;
                for (int i = 0; i < 500; i++) anim.Step(0);
                Check(Vector3.Distance(tip, rig.Primary.TransformPoint(Vector3.up)) < .0001f && root == ai.transform.position
                    && Life == 85 && hp.CurrentHealth == 140 && runner.StageProgress == progress && runner.SuccessfulHitCount == 1,
                    "No visual drift, extra damage, root movement or timing changes");

                Reset();
                yield return tick;
                runner.Advance(.5f, Player);
                anim.Step(0);
                hp.ReceiveHit(new HitInfo(140, Player));
                anim.Step(.3f);
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && runner.Stage == Stage.None,
                    "Interrupted swing starts a fall");
                anim.Step(1);
                var end = rig.Primary.position;
                for (int i = 0; i < 5; i++) { anim.enabled = false; anim.enabled = true; anim.Step(.1f); }
                Check(Near(anim.Current.RootAngle, -90) && rig.Primary.position == end && Grip()
                    && ai.State == EnemyState.Dead && hp.CurrentHealth == 0 && Life == 100, "Stable death across animator cycles");
                box.ResetScenario();
                Check(Near(anim.Current.RootAngle, 0) && Grip() && hp.IsAlive && runner.IsReady, "Living pose after reset");
                hp.ReceiveHit(new HitInfo(140, Player));
                anim.Step(.35f);
                bool falling = anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90;
                anim.Step(1);
                Check(falling && Near(anim.Current.RootAngle, -90) && head.color == Color.white, "Second death after reset");
            }
        }
    }
}
