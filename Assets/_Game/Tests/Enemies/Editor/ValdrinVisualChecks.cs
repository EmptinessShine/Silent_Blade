using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class ValdrinChecks
    {
        private sealed partial class Arena
        {
            private static bool Imported(Sprite sprite, string name)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (path != "Assets/_Game/Art/Characters/Enemies/Valdrin/" + name + ".png") return false;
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
                    && Mathf.Abs(hand.x) < .008f && Near(hand.y, .22f) && Near(rig.Profile.gripSpacing, .22f);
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
                string[] names = { "Head", "Body", "ArmFront", "ArmBack", "ShinFront", "ShinBack", "CursedSword" };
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
                Check(rig.Profile.animationStyle == EnemyVisualProfile.AnimationStyle.CursedKing, "Cursed King animation style");
                var bodySprite = rig.Body.GetComponent<SpriteRenderer>();
                Vector3 original = ai.transform.position;
                anim.Step(.3f);
                Check(bodySprite.color == Color.white && Grip() && Near(Sole, Floor, .012f), "Alive pose and floor");

                StartSwing();
                runner.Advance(.20f, Player);
                anim.Step(0);
                Vector3 sword = rig.Primary.TransformVector(Vector3.up);
                Check(anim.AttackStage == Stage.Windup && Grip() && Life == 100, "First windup drives grip with no damage");
                runner.Advance(.11f, Player);
                anim.Step(0);
                Vector3 first = rig.Primary.TransformVector(Vector3.up);
                Check(anim.AttackStage == Stage.Active && Vector3.Angle(first, sword) > 35 && Life == 78 && Grip(),
                    "First active strike clearly changes the blade");
                runner.Advance(.2099f, Player);
                anim.Step(0);
                var linked = rig.Primary.TransformVector(Vector3.up);
                runner.Advance(.0003f, Player);
                anim.Step(0);
                Check(runner.CurrentAttackIndex == 1 && runner.Stage == Stage.Windup && Grip() &&
                    Vector3.Angle(linked, rig.Primary.TransformVector(Vector3.up)) < 2,
                    "Combo pose stays continuous across recovery and second windup");
                runner.Advance(.2298f, Player);
                anim.Step(0);
                Check(runner.CurrentAttackIndex == 1 && anim.AttackStage == Stage.Active && Life == 56 &&
                    Vector3.Angle(first, rig.Primary.TransformVector(Vector3.up)) > 30 && Grip(),
                    "Second active strike has a distinct angle");
                runner.Advance(.115f, Player);
                anim.Step(0);
                Vector3 tip = rig.Primary.TransformPoint(Vector3.up);
                float progress = runner.StageProgress;
                for (int i = 0; i < 650; i++) anim.Step(0);
                Check(anim.AttackStage == Stage.Recovery && runner.StageProgress == progress && Grip() &&
                    ai.transform.position == original && Life == 56 && runner.SuccessfulHitCount == 2 &&
                    Vector3.Distance(tip, rig.Primary.TransformPoint(Vector3.up)) < .0001f && Near(Sole, Floor, .012f),
                    "Stable visual sampling preserves root, timing, grip and contact count");

                Reset(5.4f);
                for (int i = 0; i < 8; i++) yield return tick;
                anim.Step(.3f);
                Check(ai.State == EnemyState.Patrol && Mathf.Abs(anim.Current.ShinFront) > 1 && Grip(), "Patrol uses motor displacement");
                Place(hero, hp.Position.x - 3.7f);
                for (int i = 0; i < 6; i++) yield return tick;
                anim.Step(.3f);
                Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -4, "Chase lean from movement");
                Reset(.5f);
                for (int i = 0; i < 5; i++) yield return tick;
                anim.Step(.3f);
                Check(ai.State == EnemyState.Retreat && anim.Current.BodyAngle > 4 && Grip(), "Retreat has distinct pose");

                Reset(1.4f, true);
                hero.RequestLightAttack();
                hero.Tick(0);
                anim.Step(.4f);
                Check(ai.State == EnemyState.Block && anim.Current.Primary > 10 && Grip(), "Sword-parry posture on a real telegraph");
                for (int i = 0; i < 32 && ai.State == EnemyState.Block; i++) yield return tick;
                anim.Step(0);
                Check(anim.IsCounterattack && runner.AttackCount == 1 && runner.Stage == Stage.Windup, "Counterattack identity drives pose");

                Reset(4);
                Awaken();
                anim.Step(0);
                Check(bodySprite.color.g < .6f && anim.Current.BodyAngle > 8 && runner.Stage == Stage.None &&
                    Grip() && Life == 100, "Violet transition flare and reaction are visual only");
                anim.Step(.42f);
                anim.Step(0);
                Check(Near(bodySprite.color.g, .72f) && Grip(), "Phase 2 settles into violet stance");

                for (int side = -1; side <= 1; side += 2)
                {
                    var dash = BeginDash(3.6f, side);
                    while (dash.MoveNext()) yield return dash.Current;
                    runner.Advance(.36f, Player);
                    anim.Step(.3f);
                    Check(anim.AttackStage == Stage.Prepare && Grip() && bodySprite.color.g < .58f &&
                        (!ai.transform.Find("ShadowEcho1") || !ai.transform.Find("ShadowEcho1").GetComponent<SpriteRenderer>().enabled),
                        $"Readable preparation cue on side {side}");
                    PrepareDash();
                    runner.Advance(.09f, Player);
                    anim.Step(0);
                    var echo1 = ai.transform.Find("ShadowEcho1").GetComponent<SpriteRenderer>();
                    var echo2 = ai.transform.Find("ShadowEcho2").GetComponent<SpriteRenderer>();
                    float before = hp.Position.x;
                    tip = rig.Primary.position;
                    Check(anim.AttackStage == Stage.Reposition && Grip() && Near(Sole, Floor, .012f) &&
                        echo1.enabled && echo2.enabled && Near(bodySprite.color.a, .42f, .005f) &&
                        Mathf.Abs(rig.Rig.position.x - before) > 1.0f && Life == 100 && runner.LandingCount == 0,
                        $"Transit is a mirrored visual with one pair of echoes on side {side}");
                    for (int i = 0; i < 500; i++) anim.Step(0);
                    Check(echo1 == ai.transform.Find("ShadowEcho1").GetComponent<SpriteRenderer>() &&
                        echo2 == ai.transform.Find("ShadowEcho2").GetComponent<SpriteRenderer>() &&
                        Near(hp.Position.x, before) && Vector3.Distance(tip, rig.Primary.position) < .0001f &&
                        runner.LandingCount == 0, $"Repeated visual updates do not move or duplicate objects on side {side}");
                    LandDash();
                    anim.Step(0);
                    Check(anim.AttackStage == Stage.Windup && !echo1.enabled && !echo2.enabled &&
                        bodySprite.color.a == 1f && Grip() && Life == 100 && runner.LandingCount == 1,
                        $"Landing pose and separate windup restore opaque rig on side {side}");
                }

                Reset();
                StartSwing();
                runner.Advance(.70f, Player);
                anim.Step(0);
                hp.ReceiveHit(new HitInfo(240));
                anim.Step(.28f);
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && ai.State == EnemyState.Dead &&
                    runner.Stage == Stage.None && Life == 78, "Death interrupts second element and starts fall");
                anim.Step(1);
                Vector3 settled = rig.Primary.position;
                for (int i = 0; i < 5; i++) { anim.enabled = false; anim.enabled = true; anim.Step(.1f); }
                Check(Near(anim.Current.RootAngle, -90) && rig.Primary.position == settled && Grip() &&
                    bodySprite.color == Color.white, "V45-01 death pose survives re-enable");

                var renewed = BeginDash();
                while (renewed.MoveNext()) yield return renewed.Current;
                Check(Near(anim.Current.RootAngle, 0) && Grip(), "Reset restores living pose");
                PrepareDash();
                runner.Advance(.09f, Player);
                anim.Step(0);
                hp.ReceiveHit(new HitInfo(240));
                anim.Step(.28f);
                var echo = ai.transform.Find("ShadowEcho1").GetComponent<SpriteRenderer>();
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && !echo.enabled && Life == 100,
                    "Death during next dash removes visual trail and plays new fall");
                anim.Step(1);
                box.ResetScenario();
                Check(bodySprite.color == Color.white && Near(anim.Current.RootAngle, 0) && !echo.enabled &&
                    rig.Rig.GetComponentsInChildren<SpriteRenderer>(true).Length == 7 && runner.RepositionCount == 0,
                    "Reset clears phase visuals and pools only two reusable echoes");
            }
        }
    }
}