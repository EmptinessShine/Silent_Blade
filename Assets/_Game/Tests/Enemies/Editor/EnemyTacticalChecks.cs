using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEngine;
using AttackStage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static partial class EnemyBehaviorChecks
    {
        private static IEnumerator TacticalSequence(Fixture fixture)
        {
            (string Name, Func<Fixture, IEnumerator> Check)[] checks =
            {
                ("Player's telegraphed frontal strike is blocked", SuccessfulFrontalBlock),
                ("Blocked damage is reduced and direct damage still bypasses defense", BlockedDamage),
                ("Rear attacks bypass the block", RearBypass),
                ("Failed block probability leaves normal damage", FailedProbability),
                ("A telegraph rolls at most once per opportunity", OneOpportunity),
                ("Block cooldown prevents a fresh block", BlockCooldown),
                ("Block expires without contact", BlockExpires),
                ("Retreat increases the distance from the target", RetreatMovesAway),
                ("Retreat stops safely at the arena wall", RetreatAtWall),
                ("Retreat cooldown prevents an immediate new retreat", RetreatCooldown),
                ("Counterattack requires an in-range living target", CounterattackRange),
                ("Counterattack respects attack cooldown", CounterattackCooldown),
                ("Counterattack uses Windup, Active, and Recovery", CounterattackTiming),
                ("Death cancels Block and Retreat", DeathCancelsTactics),
                ("Scenario reset clears defensive state and counters", ResetTactics),
                ("An existing attack cannot be interrupted by a defensive decision", AttackCannotBeInterrupted),
                ("A successful block does not guarantee a counterattack", CounterattackProbability)
            };

            foreach (var test in checks)
            {
                fixture.Player.ResetScenario();
                yield return FixedStep;
                yield return test.Check(fixture);
                Debug.Log($"[Enemy Tactics] PASS: {test.Name}");
            }

            Debug.Log($"[Enemy Tactics] {checks.Length}/{checks.Length} checks passed.");
        }

        private static IEnumerator SuccessfulFrontalBlock(Fixture f)
        {
            f.Controller.SetTacticalRandomSource(() => 0f);
            f.PlacePlayerRelativeToFacing(0.95f);
            Require(f.Player.StartTestStrike(), "Test player did not start Windup.");
            Require(f.Controller.State == EnemyState.Block && f.Enemy.CurrentHealth == f.Enemy.MaxHealth,
                "The telegraph should open Block before any health changes.");
            yield return WaitFor(() => !f.Player.IsPreparingStrike, "Player Windup never resolved.");
            Require(f.Player.LastStrikeResult.WasBlocked && f.Controller.SuccessfulBlocks == 1,
                "The frontal test strike did not count as one successful block.");
        }

        private static IEnumerator BlockedDamage(Fixture f)
        {
            OpenBlock(f);
            int expected = Mathf.RoundToInt(25 * (1f - f.Controller.Behavior.BlockDamageReduction));
            HitResult hit = f.Enemy.ReceiveHit(new HitInfo(25, f.Player));
            Require(hit.WasBlocked && hit.DamageApplied == expected && f.Enemy.CurrentHealth == f.Enemy.MaxHealth - expected,
                "Reduced damage does not match the profile.");
            HitResult direct = f.Enemy.ReceiveHit(new HitInfo(10));
            Require(!direct.WasBlocked && direct.DamageApplied == 10 && f.Controller.SuccessfulBlocks == 1,
                "Direct health-test damage should still apply without any defense.");
            yield return FixedStep;
        }

        private static IEnumerator RearBypass(Fixture f)
        {
            OpenBlock(f);
            f.PlacePlayerRelativeToFacing(-0.95f);
            Require(f.Controller.State == EnemyState.Block, "The test must strike during Block.");
            HitResult hit = f.Enemy.ReceiveHit(new HitInfo(20, f.Player));
            Require(!hit.WasBlocked && hit.DamageApplied == 20 && f.Controller.SuccessfulBlocks == 0,
                "A rear hit was blocked or counted toward a counterattack.");
            yield return FixedStep;
        }

        private static IEnumerator FailedProbability(Fixture f)
        {
            f.Controller.SetTacticalRandomSource(() => 0.95f);
            f.PlacePlayerRelativeToFacing(0.95f);
            Require(!f.Controller.NotifyIncomingAttack(f.Player, 1), "A high roll should fail the 15% block chance.");
            HitResult hit = f.Enemy.ReceiveHit(new HitInfo(20, f.Player));
            Require(!hit.WasBlocked && hit.DamageApplied == 20 && f.Controller.SuccessfulBlocks == 0,
                "Failed probability should leave normal damage.");
            yield return FixedStep;
        }

        private static IEnumerator OneOpportunity(Fixture f)
        {
            int rolls = 0;
            f.Controller.SetTacticalRandomSource(() => ++rolls == 1 ? 0.95f : 0f);
            f.PlacePlayerRelativeToFacing(0.95f);
            Require(!f.Controller.NotifyIncomingAttack(f.Player, 1), "The first roll should fail.");
            for (int i = 0; i < 3; i++)
                Require(!f.Controller.NotifyIncomingAttack(f.Player, 1), "A repeated notification opened a block.");
            Require(rolls == 1, "The repeated opportunity rolled again.");
            Require(f.Controller.NotifyIncomingAttack(f.Player, 2) && rolls == 2, "A fresh opportunity should get one new roll.");
            yield return Steps(3);
            Require(rolls == 2, "Block rolled probability on a frame without a new opportunity or contact.");
        }

        private static IEnumerator BlockCooldown(Fixture f)
        {
            int rolls = 0;
            f.Controller.SetTacticalRandomSource(() => { rolls++; return 0f; });
            f.PlacePlayerRelativeToFacing(0.95f);
            Require(f.Controller.NotifyIncomingAttack(f.Player, 1), "First opportunity should block.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "The first block never finished.");
            Require(f.Controller.BlockCooldownRemaining > 0f && !f.Controller.NotifyIncomingAttack(f.Player, 2) && rolls == 1,
                "A fresh opportunity bypassed the block cooldown or caused a roll during it.");
        }

        private static IEnumerator BlockExpires(Fixture f)
        {
            OpenBlock(f);
            yield return Steps(Mathf.FloorToInt(f.Controller.Behavior.BlockDuration / Time.fixedDeltaTime / 2f));
            Require(f.Controller.State == EnemyState.Block && f.Controller.BlockRemaining > 0f,
                "Block ended well before the configured duration.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Block did not expire without a hit.");
            Require(f.Controller.BlockRemaining == 0f && f.Controller.BlockCooldownRemaining > 0f && f.Controller.SuccessfulBlocks == 0,
                "Block expiry should clear its window and start cooldown without counting a block.");
        }

        private static IEnumerator RetreatMovesAway(Fixture f)
        {
            f.PlacePlayerRelativeToFacing(0.35f);
            float initial = Vector2.Distance(f.Enemy.Position, f.Player.Position);
            yield return WaitFor(() => f.Controller.State == EnemyState.Retreat, "Close player did not trigger a retreat.");
            yield return Steps(5);
            Require(Vector2.Distance(f.Enemy.Position, f.Player.Position) > initial + 0.1f &&
                f.Controller.AttackStage == AttackStage.None && f.Controller.RetreatCount == 1,
                "Retreat should increase separation without an attack.");
        }

        private static IEnumerator RetreatAtWall(Fixture f)
        {
            float wallCenterLimit = f.EnemyMotor.ClampX(1000f);
            f.PlaceEnemy(wallCenterLimit - 0.2f);
            f.PlacePlayer(-0.35f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Retreat, "Enemy did not retreat near the wall.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Enemy did not exit Retreat at the wall.");
            Require(Near(f.Enemy.Position.x, wallCenterLimit) && f.Enemy.Position.x <= wallCenterLimit + 0.001f &&
                f.Controller.RetreatCooldownRemaining > 0f, "Retreat crossed the wall or failed to end there.");
        }

        private static IEnumerator RetreatCooldown(Fixture f)
        {
            f.PlacePlayerRelativeToFacing(0.35f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Retreat, "No retreat to establish cooldown.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Retreat did not end.");
            f.PlacePlayerRelativeToFacing(0.35f);
            yield return Steps(4);
            Require(f.Controller.RetreatCount == 1 && f.Controller.State != EnemyState.Retreat && f.Controller.RetreatCooldownRemaining > 0f,
                "Close target caused a repeated retreat during cooldown.");
        }

        private static IEnumerator CounterattackRange(Fixture f)
        {
            OpenBlock(f);
            Require(f.Enemy.ReceiveHit(new HitInfo(20, f.Player)).WasBlocked, "Counterattack test needs a successful block.");
            f.PlacePlayerRelativeToFacing(f.Enemy.OpponentData.attackRange + 0.6f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Block did not finish with a distant target.");
            Require(f.Controller.CounterattackCount == 0 && f.Controller.AttackStage == AttackStage.None,
                "An out-of-range target triggered a counterattack.");

            f.Player.ResetScenario();
            OpenBlock(f);
            f.Enemy.ReceiveHit(new HitInfo(20, f.Player));
            f.Player.ReceiveHit(new HitInfo(int.MaxValue));
            yield return WaitFor(() => f.Controller.State == EnemyState.Patrol, "A dead target should release Block.");
            Require(f.Controller.CounterattackCount == 0 && f.Controller.AttackStage == AttackStage.None,
                "A dead target triggered a counterattack.");
        }

        private static IEnumerator CounterattackCooldown(Fixture f)
        {
            yield return StartAttack(f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Normal attack did not finish.");
            Require(f.Controller.CooldownRemaining > f.Controller.Behavior.BlockDuration, "Test needs an active attack cooldown.");
            OpenBlock(f);
            Require(f.Enemy.ReceiveHit(new HitInfo(20, f.Player)).WasBlocked, "Cooldown test needs a successful block.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Block did not end during attack cooldown.");
            Require(f.Controller.CounterattackCount == 0 && f.Controller.CooldownRemaining > 0f && f.Controller.AttackStage == AttackStage.None,
                "Counterattack bypassed the normal attack cooldown.");
        }

        private static IEnumerator CounterattackTiming(Fixture f)
        {
            OpenBlock(f);
            f.Enemy.ReceiveHit(new HitInfo(20, f.Player));
            yield return WaitFor(() => f.Controller.CounterattackCount == 1, "Eligible block did not start its counterattack.");
            Require(f.Controller.State == EnemyState.Attack && f.Controller.AttackStage == AttackStage.Windup &&
                f.Player.CurrentHealth == f.Player.MaxHealth, "Counterattack should start in normal Windup without dealing damage.");
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Active, "Counterattack never entered Active.");
            int expected = f.Player.MaxHealth - f.Enemy.OpponentData.baseDamage;
            Require(f.Player.CurrentHealth == expected && f.Controller.SuccessfulHitCount == 1, "Counterattack failed to deliver its timed damage.");
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Recovery, "Counterattack never entered Recovery.");
            Require(f.Player.CurrentHealth == expected, "Counterattack applied damage more than once.");
        }

        private static IEnumerator DeathCancelsTactics(Fixture f)
        {
            OpenBlock(f);
            f.Enemy.ReceiveHit(new HitInfo(20, f.Player));
            f.Enemy.ReceiveHit(new HitInfo(int.MaxValue));
            Require(f.Controller.State == EnemyState.Dead && f.Controller.BlockRemaining == 0f &&
                f.Controller.CounterattackCount == 0, "Death failed to cancel the block or pending counterattack.");

            f.Player.ResetScenario();
            f.PlacePlayerRelativeToFacing(0.35f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Retreat, "No retreat to cancel.");
            float x = f.Enemy.Position.x;
            f.Enemy.ReceiveHit(new HitInfo(int.MaxValue));
            yield return Steps(7);
            Require(f.Controller.State == EnemyState.Dead && f.Controller.AttackStage == AttackStage.None && Near(f.Enemy.Position.x, x),
                "A dead enemy continued retreating.");
        }

        private static IEnumerator ResetTactics(Fixture f)
        {
            OpenBlock(f);
            f.Enemy.ReceiveHit(new HitInfo(20, f.Player));
            yield return WaitFor(() => f.Controller.CounterattackCount == 1, "No counterattack history before reset.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "No attack cooldown before reset.");
            f.PlacePlayerRelativeToFacing(0.35f);
            yield return WaitFor(() => f.Controller.RetreatCount == 1, "No retreat history before reset.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "No retreat cooldown before reset.");

            f.Player.ResetScenario();
            Require(f.Controller.State == EnemyState.Patrol && f.Controller.AttackStage == AttackStage.None &&
                f.Controller.BlockRemaining == 0f && f.Controller.BlockCooldownRemaining == 0f &&
                f.Controller.RetreatCooldownRemaining == 0f && f.Controller.CooldownRemaining == 0f &&
                f.Controller.SuccessfulBlocks == 0 && f.Controller.CounterattackCount == 0 && f.Controller.RetreatCount == 0 &&
                f.Controller.SuccessfulHitCount == 0, "Full reset did not clear tactical state and counters.");
            Require(f.Enemy.CurrentHealth == f.Enemy.MaxHealth && f.Player.CurrentHealth == f.Player.MaxHealth,
                "Full reset did not restore both health values.");
        }

        private static IEnumerator AttackCannotBeInterrupted(Fixture f)
        {
            yield return StartAttack(f);
            f.Controller.SetTacticalRandomSource(() => 0f);
            f.PlacePlayerRelativeToFacing(0.4f);
            Require(!f.Controller.NotifyIncomingAttack(f.Player, 1) && f.Controller.AttackStage == AttackStage.Windup,
                "A defensive decision interrupted the ongoing spear thrust.");
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Active, "The original attack did not reach Active.");
            Require(f.Controller.SuccessfulHitCount == 1 && f.Controller.RetreatCount == 0 && f.Controller.SuccessfulBlocks == 0,
                "The original attack failed or overlapped a defensive action.");
        }

        private static IEnumerator CounterattackProbability(Fixture f)
        {
            int rolls = 0;
            f.Controller.SetTacticalRandomSource(() => ++rolls == 1 ? 0f : 0.95f);
            f.PlacePlayerRelativeToFacing(0.95f);
            Require(f.Controller.NotifyIncomingAttack(f.Player, 1), "Opening block should pass the first roll.");
            Require(f.Enemy.ReceiveHit(new HitInfo(20, f.Player)).WasBlocked, "Counterattack probability test requires a block.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Failed counter roll did not end in normal Chase.");
            Require(rolls == 2 && f.Controller.CounterattackCount == 0 && f.Controller.AttackStage == AttackStage.None,
                "Counterattack happened despite a failed roll.");
        }

        private static void OpenBlock(Fixture f)
        {
            f.Controller.SetTacticalRandomSource(() => 0f);
            f.PlacePlayerRelativeToFacing(0.95f);
            Require(f.Controller.NotifyIncomingAttack(f.Player, 1) && f.Controller.State == EnemyState.Block,
                "An eligible frontal opportunity with a low roll should open Block.");
        }
    }
}
