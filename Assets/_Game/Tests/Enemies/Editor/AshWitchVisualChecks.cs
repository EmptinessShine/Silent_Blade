using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class AshWitchChecks
    {
        private sealed partial class Arena
        {
            private static bool Imported(Sprite sprite, string name)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (path != "Assets/_Game/Art/Characters/Enemies/AshWitch/" + name + ".png") return false;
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

            private bool Attached() => rig.Primary.parent == rig.HandFront && rig.HandFront.parent == rig.ArmFront
                && rig.HandBack.parent == rig.ArmBack && rig.Secondary == null
                && Vector3.Distance(rig.Primary.position, rig.HandFront.position) < .001f
                && Mathf.Abs(Mathf.DeltaAngle(rig.Primary.localEulerAngles.z,
                    rig.Profile.primaryEquipment.restAngle + anim.Current.Primary)) < .01f;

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
                    && rig.Primary.parent == rig.HandFront && rig.Secondary == null, "Staff and free hand rig and fallback visibility");
                string[] names = { "Head", "Body", "ArmFront", "ArmBack", "ShinFront", "ShinBack", "Staff" };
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
                var orb = Fire();
                var rendererOrb = orb.GetComponent<SpriteRenderer>();
                Check(Imported(rendererOrb.sprite, "Orb") && rendererOrb.enabled && rendererOrb.sortingOrder > 14
                    && rendererOrb.bounds.size.x > .4f, "Visible orb and independent import settings");
                Reset();
                anim.ResetVisual();
                float left = rig.Primary.position.x;
                bool aligned = Attached() && Near(Sole, Floor, .01f);
                motor.Face(1);
                anim.Step(0);
                Check(aligned && Attached() && Near(Sole, Floor, .01f) && left < 0 && Near(left, -rig.Primary.position.x),
                    "Staff and soles in both directions");
                var original = rig.Rig;
                Check(!rig.SetProfile(null) && placeholder.enabled && !original.gameObject.activeSelf, "Missing profile fallback");
                Place(hero, 3.5f);
                StartCast();
                runner.Advance(.65f, Player);
                Check(runner.ActiveProjectileCount == 1 && Near(runner.LatestProjectile.Position.x, .96f)
                    && Near(runner.LatestProjectile.Position.y, hp.Position.y + 1.13f), "Mirrored release works without rig");
                runner.ResetAttacks();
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
                Check(profile.animationStyle == EnemyVisualProfile.AnimationStyle.MagicStaff, "Magic style");
                anim.Step(.3f);
                Check(Mathf.Abs(anim.Current.ArmBack) > .1f && Attached(), "Idle breathing with staff");
                Reset(5.3f);
                for (int i = 0; i < 10; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Patrol && Mathf.Abs(anim.Current.ShinFront) > 1 && Attached(), "Patrol stride");
                Place(hero, motor.Position.x - 4.9f);
                for (int i = 0; i < 10; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -5 && Attached(), "Chase lean from motion");
                Reset(1.3f);
                for (int i = 0; i < 5; i++) yield return tick;
                anim.Step(.4f);
                Check(ai.State == EnemyState.Retreat && anim.Current.BodyAngle > 3 && Attached(), "Protected retreat");
                Reset(1.4f, true);
                ai.NotifyIncomingAttack(Player, 1);
                anim.Step(.4f);
                Check(ai.State == EnemyState.Block && anim.Current.ArmBack > 50 && Attached()
                    && runner.ReleasedProjectileCount == 0, "Staff block without spell release");
                Reset();
                var head = rig.Head.GetComponent<SpriteRenderer>();
                hp.ReceiveHit(new HitInfo(8, Player));
                anim.Step(0);
                Check(head.color.g < .75f && anim.Current.HeadAngle > 5, "Hurt flash and recoil");
                anim.Step(.3f);
                anim.Step(0);
                Check(head.color == Color.white && Mathf.Abs(anim.Current.HeadAngle) < 1, "Hurt tint clears");

                foreach (int side in new[] { -1, 1 })
                {
                    Reset(-side * 3.5f);
                    motor.Face(side);
                    StartCast();
                    float floor = Floor;
                    Vector3 root = ai.transform.position;
                    Vector3 hand = rig.HandBack.position;
                    runner.Advance(.43f, Player);
                    anim.Step(.43f);
                    Check(anim.AttackStage == Stage.Windup && anim.Current.ArmFront > 35 && rig.HandBack.position.y > hand.y + .25f
                        && runner.ReleasedProjectileCount == 0, $"Visible casting gesture, side {side}");
                    runner.Advance(.221f, Player);
                    anim.Step(0);
                    var shot = runner.LatestProjectile;
                    float error = Vector2.Distance(shot.Position, rig.Primary.TransformPoint(0, .846f, 0));
                    Check(anim.AttackStage == Stage.Active && anim.Current.ArmFront < -10 && error < .055f,
                        $"Staff crystal meets release, side {side}, error {error}");
                    float progress = runner.StageProgress;
                    Vector3 tip = rig.Primary.TransformPoint(Vector3.up);
                    for (int i = 0; i < 500; i++) anim.Step(.016f);
                    Check(Vector3.Distance(tip, rig.Primary.TransformPoint(Vector3.up)) < .0001f && root == ai.transform.position
                        && Life == 100 && hp.CurrentHealth == 160 && runner.StageProgress == progress && runner.SuccessfulHitCount == 0
                        && runner.ReleasedProjectileCount == 1 && runner.LatestProjectile == shot && ai.State == EnemyState.Patrol,
                        $"No drift, damage, spawning or FSM side effects, side {side}");
                    bool stable = true;
                    for (int i = 0; i < 66; i++)
                    {
                        runner.Advance(.01f, Player);
                        anim.Step(.01f);
                        stable &= Attached() && Near(Sole, floor, .012f) && anim.AttackStage == runner.Stage;
                    }
                    Check(stable && anim.AttackStage == Stage.Recovery && Mathf.Abs(anim.Current.ArmFront) < 2,
                        $"Staff, ground and recovery, side {side}");
                }

                Reset();
                yield return tick;
                runner.Advance(.4f, Player);
                anim.Step(0);
                hp.ReceiveHit(new HitInfo(160, Player));
                anim.Step(.3f);
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && runner.Stage == Stage.None
                    && runner.ReleasedProjectileCount == 0 && Attached(), "KO during cast starts fall");
                anim.Step(1);
                var end = rig.Primary.position;
                for (int i = 0; i < 5; i++) { anim.enabled = false; anim.enabled = true; anim.Step(.1f); }
                Check(Near(anim.Current.RootAngle, -90) && rig.Primary.position == end && Attached()
                    && ai.State == EnemyState.Dead && hp.CurrentHealth == 0 && Life == 100, "Stable death across animator cycles");
                box.ResetScenario();
                Check(Near(anim.Current.RootAngle, 0) && Attached() && hp.IsAlive && runner.IsReady, "Living pose after reset");
                hp.ReceiveHit(new HitInfo(160, Player));
                anim.Step(.35f);
                bool falling = anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90;
                anim.Step(1);
                Check(falling && Near(anim.Current.RootAngle, -90) && head.color == Color.white && Attached(), "Second death after reset");
            }
        }
    }
}
