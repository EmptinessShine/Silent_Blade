using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class LordMalkarChecks
    {
        private sealed partial class Arena
        {
            private static bool Imported(Sprite sprite, string name)
            {
                string path = AssetDatabase.GetAssetPath(sprite);
                if (path != "Assets/_Game/Art/Characters/Enemies/LordMalkar/" + name + ".png") return false;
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
                    && Mathf.Abs(hand.x) < .008f && Near(hand.y, .29f) && Near(rig.Profile.gripSpacing, .29f);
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
                string[] names = { "Head", "Body", "ArmFront", "ArmBack", "ShinFront", "ShinBack", "InquisitorSword" };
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
                Check(Imported(phases.Profile.SpecialAttack.Projectile.sprite, "DarkFlameWave")
                    && phases.Profile.SpecialAttack.Projectile.visualPulse > 0,
                    "Eighth sprite is the imported flame wave with a visual pulse");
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
                Check(rig.Profile.animationStyle == EnemyVisualProfile.AnimationStyle.Inquisitor, "Inquisitor style");
                var head = rig.Head.GetComponent<SpriteRenderer>();
                var weapon = rig.Primary.GetComponent<SpriteRenderer>();
                Check(head.color == Color.white && Near(Sole, Floor, .01f) && Grip(), "Phase 1 idle grip and floor");
                Reset(5.4f);
                for (int i = 0; i < 10; i++) yield return tick;
                anim.Step(.3f);
                Check(ai.State == EnemyState.Patrol && Mathf.Abs(anim.Current.ShinFront) > 1 && Grip(),
                    "Patrol pose follows actual motor displacement");
                Place(hero, motor.Position.x - 3.4f);
                for (int i = 0; i < 9; i++) yield return tick;
                anim.Step(.3f);
                Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -5 && Grip(), "Moving chase lean and grip");
                Reset(.5f);
                for (int i = 0; i < 5; i++) yield return tick;
                anim.Step(.3f);
                Check(ai.State == EnemyState.Retreat && anim.Current.BodyAngle > 3 && Grip(), "Moving retreat uses a backward lean");

                Reset(1.4f, true);
                hero.RequestLightAttack();
                hero.Tick(0);
                anim.Step(.4f);
                Check(ai.State == EnemyState.Block && anim.Current.Primary > 10 && Grip(), "Defensive sword pose from real telegraph");
                for (int i = 0; i < 33 && ai.State == EnemyState.Block; i++) yield return tick;
                anim.Step(0);
                Check(anim.IsCounterattack && runner.Stage == Stage.Windup && !runner.IsSpecial,
                    "Visual observes authoritative counterattack identity");

                Reset();
                StartSwing();
                runner.Advance(.40f, Player);
                anim.Step(0);
                Vector3 meleeDraw = rig.Primary.TransformVector(Vector3.up);
                Check(runner.Stage == Stage.Windup && Life == 100 && Grip() && Near(Sole, Floor, .012f),
                    "Melee windup draws blade without side effects");
                runner.Advance(.16f, Player);
                anim.Step(0);
                Vector3 meleeContact = rig.Primary.TransformVector(Vector3.up);
                Check(anim.AttackStage == Stage.Active && Life == 82 && Grip() &&
                    Vector3.Angle(meleeDraw, meleeContact) > 35, "Sword reaches contact pose during Active only");
                runner.Advance(.14f, Player);
                anim.Step(0);
                Check(anim.AttackStage == Stage.Recovery && Life == 82 && Grip(), "Sword recovery keeps contact count");

                Reset(4);
                Awaken();
                anim.Step(0);
                Check(weapon.color.g < .58f && anim.Current.BodyAngle > 8 && Life == 100 &&
                    runner.Stage == Stage.None && runner.ActiveProjectileCount == 0, "Transition flare and flinch are visual only");
                anim.Step(.44f);
                anim.Step(0);
                Check(Near(weapon.color.g, .82f) && Grip(), "Transition settles to crimson stance");

                foreach (int direction in new[] { -1, 1 })
                {
                    var cast = StartWave(3.6f, direction);
                    while (cast.MoveNext()) yield return cast.Current;
                    runner.Advance(.65f, Player);
                    anim.Step(.24f);
                    Vector3 gather = rig.Primary.TransformVector(Vector3.up);
                    Check(runner.Stage == Stage.Windup && anim.AttackStage == Stage.Windup && Grip() &&
                        weapon.color.g < .65f && Mathf.Abs(anim.Current.ArmFront - 27) < 1 &&
                        runner.ActiveProjectileCount == 0 && Life == 100,
                        $"Readable casting preparation on side {direction}");
                    runner.Advance(.16f, Player);
                    anim.Step(0);
                    var root = ai.transform.position;
                    var playerRoot = hero.transform.position;
                    float progress = runner.StageProgress;
                    var blade = rig.Primary.TransformPoint(Vector3.up);
                    for (int i = 0; i < 750; i++) anim.Step(0);
                    Check(anim.AttackStage == Stage.Active && runner.StageProgress == progress && Grip() &&
                        Vector3.Angle(gather, rig.Primary.TransformVector(Vector3.up)) > 35 &&
                        (rig.Primary.TransformPoint(Vector3.up) - blade).sqrMagnitude < 1e-8f &&
                        Near(Sole, Floor, .012f) && runner.ReleasedProjectileCount == 1 &&
                        runner.LatestProjectile && Life == 100 && root == ai.transform.position &&
                        playerRoot == hero.transform.position, $"Release pose stable across 750 samples on side {direction}");
                    runner.Advance(.28f, Player);
                    anim.Step(0);
                    Check(anim.AttackStage == Stage.Recovery && Grip() && runner.ReleasedProjectileCount == 1,
                        $"Flame recovery tracks real attack on side {direction}");
                }

                Reset();
                yield return tick;
                anim.Step(.03f);
                hp.ReceiveHit(new HitInfo(180));
                anim.Step(.32f);
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && runner.Stage == Stage.None &&
                    Life == 100 && Grip(), "Death during melee windup falls without a contact");
                anim.Step(1);
                Vector3 bladeDown = rig.Primary.position;
                for (int i = 0; i < 5; i++) { anim.enabled = false; anim.enabled = true; anim.Step(.1f); }
                Check(Near(anim.Current.RootAngle, -90) && rig.Primary.position == bladeDown && Grip()
                    && ai.State == EnemyState.Dead && hp.CurrentHealth == 0, "V45-01 stable fall across enable cycles");

                var next = StartWave();
                while (next.MoveNext()) yield return next.Current;
                Check(Near(anim.Current.RootAngle, 0) && hp.IsAlive && Grip(), "Reset restores living rig");
                hp.ReceiveHit(new HitInfo(180));
                anim.Step(.3f);
                bool falling = anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90;
                anim.Step(1);
                Check(falling && Near(anim.Current.RootAngle, -90) && runner.ActiveProjectileCount == 0 &&
                    runner.ReleasedProjectileCount == 0 && head.color == Color.white,
                    "Subsequent death during cast has no wave or leftover tint");

                Reset(4);
                Awaken();
                anim.Step(0);
                hp.ReceiveHit(new HitInfo(180));
                anim.Step(.3f);
                Check(anim.Current.RootAngle < -1 && anim.Current.RootAngle > -90 && Grip() && ai.State == EnemyState.Dead,
                    "Death overrides visual phase transition");
                anim.Step(1);
                box.ResetScenario();
                Check(phases.Phase == BossPhase.One && head.color == Color.white && rig.Rig.childCount == 1 &&
                    rig.Rig.GetComponentsInChildren<SpriteRenderer>(true).Length == 7 && runner.ActiveProjectileCount == 0,
                    "Reset clears transition visual without duplicate rig or effects");
            }
        }
    }
}