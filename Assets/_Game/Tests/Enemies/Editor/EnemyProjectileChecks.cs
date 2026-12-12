using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using SilentBlade.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class AshWitchChecks
    {
        private sealed partial class Arena
        {
            // Clone plain settings for stress cases. Never mutate the shared behavior asset.
            private EnemyProjectile StressShot(float speed, float lifetime, float range)
            {
                Reset();
                var attack = JsonUtility.FromJson<EnemyAttackDefinition>(JsonUtility.ToJson(ai.Behavior.BasicAttack));
                attack.Projectile.speed = speed;
                attack.Projectile.lifetime = lifetime;
                attack.Projectile.distance = range;
                if (!runner.TryStart(attack)) throw new InvalidOperationException("Stress cast failed");
                runner.Advance(.65f, Player);
                return runner.LatestProjectile;
            }

            private static EnemyProjectile OtherCast(EnemyController clone, ICombatTarget target)
            {
                var other = clone.GetComponent<EnemyAttackRunner>();
                clone.GetComponent<EnemyMotor2D>().Face(-1);
                clone.AssignTarget(target);
                if (!other.TryStart(clone.Behavior.BasicAttack)) throw new InvalidOperationException("Clone cast failed");
                other.Advance(.65f, target);
                return other.LatestProjectile;
            }

            public IEnumerator Foundation()
            {
                var attack = ai.Behavior.BasicAttack;
                var settings = attack.Projectile;
                Check(new EnemyAttackDefinition().Delivery == AttackDelivery.Melee && attack.Delivery == AttackDelivery.Projectile
                    && Near(settings.speed, 3.5f) && Near(settings.distance, 5) && Near(settings.lifetime, 2)
                    && Near(settings.halfSize, .12f), "Melee default and data-driven orb settings");
                StartCast();
                runner.Advance(.64f, Player);
                Check(runner.Stage == Stage.Windup && runner.ActiveProjectileCount == 0 && Life == 100, "No windup orb");
                motor.Face(1);
                runner.Advance(.011f, Player);
                var orb = runner.LatestProjectile;
                Check(orb && orb.Owner == hp && orb.Damage == 17 && orb.FacingDirection == -1 && Near(orb.Speed, 3.5f)
                    && Near(orb.Position.x, -settings.origin.x) && Near(orb.Position.y, hp.Position.y + settings.origin.y),
                    "Owner, damage, origin and locked facing");
                for (int i = 0; i < 10; i++) runner.Advance(.01f, Player);
                Check(runner.Stage == Stage.Active && runner.ReleasedProjectileCount == 1 && runner.ActiveProjectileCount == 1
                    && Life == 100 && runner.SuccessfulHitCount == 0, "Repeated Active ticks do not duplicate release or apply damage");
                float x = orb.Position.x;
                orb.Step(.2f);
                Check(Near(orb.Position.x, x - .7f) && Life == 100, "Travel at configured speed before contact");
                runner.Advance(.7f, Player);
                orb.Step(.7f);
                orb.Step(.7f);
                Check(runner.Stage == Stage.None && Life == 83 && !orb.IsAlive && runner.ActiveProjectileCount == 0
                    && runner.SuccessfulHitCount == 1 && hp.CurrentHealth == 160, "Exactly one late hit and cleanup");

                Reset();
                runner.TryStart(attack, new[] { attack });
                runner.Advance(2.04f, Player);
                Check(runner.ActiveProjectileCount == 2 && runner.ReleasedProjectileCount == 2 && Life == 100,
                    "One release per element even across a large attack tick");
                runner.ClearProjectiles();
                runner.ClearProjectiles();
                Check(runner.ActiveProjectileCount == 0 && Life == 100, "Repeated explicit cleanup");

                foreach (float dt in new[] { .01f, .02f, .1f, .5f })
                {
                    orb = StressShot(150, 2, 5);
                    for (int i = 0; i < 5 && orb.IsAlive; i++) orb.Step(dt);
                    Check(Life == 83 && runner.SuccessfulHitCount == 1 && !orb.IsAlive, $"Swept hit at 150 units/s, step {dt}");
                }
                orb = Fire();
                Place(hero, -.25f);
                orb.Step(.02f);
                Check(Life == 83 && !orb.IsAlive, "Target crossing the projectile between ticks");
                orb = Fire();
                hero.SetHeldBlock(true);
                hero.Tick(.02f);
                Place(ai, -4.5f);
                motor.Face(1);
                orb.Step(1);
                Check(hero.SuccessfulBlocks == 1 && Life == 95, $"Frontal orb after caster crosses Player 100 -> {Life}");
                orb = Fire();
                hero.SetHeldBlock(true);
                hero.Tick(.02f);
                hero.GetComponent<SilentBlade.Player.PlayerMotor2D>().Face(-1);
                orb.Step(1);
                Check(hero.SuccessfulBlocks == 0 && Life == 83, "Rear impact bypasses held block");

                orb = StressShot(1, .2f, 5);
                orb.Step(.25f);
                Check(!orb.IsAlive && Near(orb.Position.x, -settings.origin.x - .2f) && Life == 100, "Lifetime truncates sweep");
                orb = StressShot(3.5f, 2, 1);
                orb.Step(1);
                Check(!orb.IsAlive && Near(orb.Position.x, -settings.origin.x - 1) && Life == 100, "Distance truncates sweep");
                Reset();
                Place(ai, -4);
                Place(hero, -1);
                motor.Face(-1);
                StartCast();
                runner.Advance(.65f, Player);
                orb = runner.LatestProjectile;
                float edge = motor.ClampX(-100) - ai.GetComponent<BoxCollider2D>().bounds.extents.x;
                orb.Step(1);
                Check(!orb.IsAlive && Near(orb.Position.x, edge + settings.halfSize) && Life == 100, "Arena wall truncates sweep");
                orb = Fire();
                Place(hero, -5.2f);
                orb.Step(.4f);
                Check(orb.IsAlive && Near(orb.Position.y, hp.Position.y + settings.origin.y) && Near(orb.Position.x, -2.36f),
                    "No change of direction or speed when target moves");
                ai.AssignTarget(null);
                Check(!orb.IsAlive && runner.ActiveProjectileCount == 0, "Target unbound");
                ai.AssignTarget(Player);
                orb = Fire();
                Player.ReceiveHit(new HitInfo(100, hp));
                orb.Step(.02f);
                Check(!orb.IsAlive && runner.ActiveProjectileCount == 0 && runner.SuccessfulHitCount == 0, "Dead target invalidation");
                orb = Fire();
                Player.enabled = false;
                orb.Step(.02f);
                Player.enabled = true;
                Check(!orb.IsAlive && Life == 100, "Disabled target invalidation");
                Reset();
                StartCast();
                runner.Advance(.65f, hp);
                Check(runner.ActiveProjectileCount == 0 && hp.CurrentHealth == 160, "Cannot target caster");

                Reset();
                StartCast();
                hp.ReceiveHit(new HitInfo(160, Player));
                runner.Advance(2, Player);
                Check(runner.Stage == Stage.None && runner.ReleasedProjectileCount == 0, "Caster dies before release");
                orb = Fire();
                hp.ReceiveHit(new HitInfo(160, Player));
                orb.Step(1);
                Check(!orb.IsAlive && runner.ActiveProjectileCount == 0 && Life == 100, "Death retires in-flight orb");
                orb = Fire();
                box.ResetScenario();
                orb.Step(1);
                Check(!orb.IsAlive && runner.ReleasedProjectileCount == 0 && Life == 100, "Reset prevents stale damage");
                orb = Fire();
                ai.enabled = false;
                Check(!orb.IsAlive && runner.ActiveProjectileCount == 0, "Controller disable cleans up");
                ai.enabled = true;

                orb = Fire();
                var other = Object.Instantiate(ai, new Vector3(-2, hp.Position.y, 0), Quaternion.identity);
                var second = OtherCast(other, Player);
                orb.Step(.35f);
                Check(orb.IsAlive && other.GetComponent<EnemyCombatant>().CurrentHealth == 160 && second.Owner != hp,
                    "Intervening fighter is not an intended target");
                ai.ResetEnemy();
                Check(!orb.IsAlive && second.IsAlive, "Reset affects only its owner");
                Object.Destroy(other.gameObject);
                yield return null;
                Check(!second || !second.IsAlive, "Destruction removes owned orb");

                Reset();
                var scene = SceneManager.CreateScene("Temporary projectile test");
                other = Object.Instantiate(ai);
                SceneManager.MoveGameObjectToScene(other.gameObject, scene);
                second = OtherCast(other, Player);
                Check(second.gameObject.scene == scene, "Additive scene owns its projectiles");
                yield return SceneManager.UnloadSceneAsync(scene);
                Check(!second && !other, "Scene unload removes caster and orb");
                for (int i = 0; i < 32; i++)
                {
                    Fire();
                    runner.ClearProjectiles();
                    runner.ClearProjectiles();
                }
                box.ResetScenario();
                yield return null;
                Check(runner.ActiveProjectileCount == 0 && Object.FindObjectsByType<EnemyProjectile>(FindObjectsInactive.Include).Length == 0, "No orphan objects after 32 cleanup cycles");
            }
        }
    }
}
