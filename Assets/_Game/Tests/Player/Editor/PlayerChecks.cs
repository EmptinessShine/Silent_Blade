using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Player;
using SilentBlade.PlayerEditor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Player
{
    /// <summary>
    /// Edit-mode checks for the hero. Menu: Silent Blade → Tests → Run Player Checks.
    /// Batch: -executeMethod SilentBlade.Tests.Player.PlayerChecks.RunBatch
    /// </summary>
    public static class PlayerChecks
    {
        private const float Frame = 1f / 50f;

        private sealed class Dummy : ICombatTarget
        {
            public int Health = 1000;
            public int Hits;
            public bool IsAlive => Health > 0;
            public Vector2 Position { get; set; }
            public int FacingDirection { get; set; } = -1;

            public HitResult ReceiveHit(HitInfo hit)
            {
                Hits++;
                int applied = Mathf.Min(hit.Damage, Health);
                Health -= applied;
                return new HitResult(applied, Health == 0);
            }
        }

        [MenuItem("Silent Blade/Tests/Run Player Checks")]
        public static void Run()
        {
            PlayerConfig config = PlayerSceneBuilder.EnsureConfig();
            int passed = 0;

            Check(config, "HP starts from PlayerConfig and Forge armor raises it", ref passed, (p, _) =>
            {
                Require(p.Combatant.MaxHealth == config.baseMaxHp && p.Combatant.CurrentHealth == config.baseMaxHp, "Base HP wrong.");
                p.SetUpgradeLevels(0, 2, 0);
                int expected = Mathf.RoundToInt(config.baseMaxHp * (1f + 2 * config.armorHpBonusPerLevel));
                Require(p.Combatant.MaxHealth == expected && p.Combatant.CurrentHealth == expected, "Armor bonus not applied.");
            });

            Check(config, "Unblocked hit lowers HP, staggers and cancels the attack", ref passed, (p, d) =>
            {
                p.RequestHeavyAttack();
                p.Tick(Frame);
                Require(p.State == PlayerState.Attack, "Heavy attack should start.");
                HitResult r = p.Combatant.ReceiveHit(new HitInfo(20, d));
                Require(r.DamageApplied == 20 && !r.WasBlocked, "Full damage expected.");
                Require(p.State == PlayerState.Hurt && p.CurrentAttack == PlayerAttackKind.None, "Hit must stagger and cancel.");
                p.Tick(config.hurtStunSeconds + Frame);
                Require(p.State == PlayerState.Idle, "Stagger must end.");
            });

            Check(config, "Frontal block reduces damage and charges Blight; rear hits ignore block", ref passed, (p, d) =>
            {
                p.SetHeldBlock(true);
                p.Tick(Frame);
                Require(p.State == PlayerState.Block, "Holding block should enter Block.");
                HitResult r = p.Combatant.ReceiveHit(new HitInfo(20, d));
                int expected = (int)Math.Round(20 * (1d - config.blockDamageReduction), MidpointRounding.AwayFromZero);
                Require(r.WasBlocked && r.DamageApplied == expected, $"Blocked hit should deal {expected}, got {r.DamageApplied}.");
                Require(Mathf.Approximately(p.Blight, config.blightGainOnBlock), "Block should charge Blight.");

                d.Position = p.Combatant.Position + Vector2.left; // behind (hero faces right toward old spot)
                HitResult rear = p.Combatant.ReceiveHit(new HitInfo(20, d));
                Require(!rear.WasBlocked && rear.DamageApplied == 20, "A hit from behind must not be blocked.");
            });

            Check(config, "Light attack lands once in range and charges Blight", ref passed, (p, d) =>
            {
                p.RequestLightAttack();
                p.Tick(Frame);
                p.Tick(config.lightAttack.TotalSeconds + Frame);
                Require(d.Hits == 1 && d.Health == 1000 - config.lightAttack.damage, "Light attack must hit exactly once.");
                Require(Mathf.Approximately(p.Blight, config.lightAttack.blightGainOnHit), "Hit should charge Blight.");
                Require(p.State == PlayerState.Idle, "Attack must finish.");
            });

            Check(config, "Attack misses when the target leaves reach or steps behind during windup", ref passed, (p, d) =>
            {
                p.RequestHeavyAttack();
                p.Tick(Frame);
                d.Position = p.Combatant.Position + new Vector2(config.heavyAttack.range + 1f, 0f);
                p.Tick(config.heavyAttack.TotalSeconds + Frame);
                Require(d.Hits == 0, "Out-of-range target must not be hit.");

                d.Position = p.Combatant.Position + new Vector2(1f, 0f);
                p.RequestLightAttack();
                p.Tick(Frame);
                d.Position = p.Combatant.Position + new Vector2(-1f, 0f);
                p.Tick(config.lightAttack.TotalSeconds + Frame);
                Require(d.Hits == 0, "Target behind the hero must not be hit.");
            });

            Check(config, "Dark Strike needs full Blight, consumes it and hits hard", ref passed, (p, d) =>
            {
                p.RequestDarkStrike();
                p.Tick(Frame);
                Require(p.State != PlayerState.Attack, "Dark Strike must be locked below 100% Blight.");
                p.AddBlight(1f);
                Require(p.DarkStrikeReady, "Blight should be full.");
                p.RequestDarkStrike();
                p.Tick(Frame);
                Require(p.CurrentAttack == PlayerAttackKind.DarkStrike && p.Blight == 0f, "Dark Strike must start and consume Blight.");
                p.Tick(config.darkStrike.TotalSeconds + Frame);
                Require(d.Health == 1000 - config.darkStrike.damage, "Dark Strike damage wrong.");
            });

            Check(config, "Death fires once and the hero stops acting", ref passed, (p, d) =>
            {
                int deaths = 0;
                p.Combatant.Died += () => deaths++;
                HitResult r = p.Combatant.ReceiveHit(new HitInfo(int.MaxValue, d));
                Require(r.Killed && p.Combatant.CurrentHealth == 0 && deaths == 1, "Overkill must kill once.");
                Require(!p.Combatant.ReceiveHit(new HitInfo(10, d)).WasApplied && deaths == 1, "Dead hero ignores hits.");
                p.Tick(Frame);
                Require(p.State == PlayerState.Dead, "State must be Dead.");
                p.RequestLightAttack();
                p.Tick(Frame);
                Require(p.State == PlayerState.Dead && d.Hits == 0, "Dead hero must not attack.");
                p.ResetPlayer();
                Require(p.Combatant.IsAlive && p.State == PlayerState.Idle, "Reset must revive the hero.");
            });

            Debug.Log($"[Player Checks] {passed}/7 checks passed.");
        }

        /// <summary>Batch entry: builds the player assets and test scene, runs the checks, exits.</summary>
        public static void RunBatch()
        {
            try
            {
                PlayerSceneBuilder.BuildAll();
                Run();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                EditorApplication.Exit(1);
            }
        }

        private static void Check(PlayerConfig config, string name, ref int passed, Action<PlayerController, Dummy> verify)
        {
            var go = new GameObject("Player Check");
            try
            {
                var body = go.AddComponent<Rigidbody2D>();
                body.bodyType = RigidbodyType2D.Kinematic;
                go.AddComponent<BoxCollider2D>();
                go.AddComponent<PlayerMotor2D>();
                var combatant = go.AddComponent<PlayerCombatant>();
                combatant.SetConfig(config);
                var player = go.AddComponent<PlayerController>();
                player.SetBroadcastEvents(false);
                player.ResetPlayer();

                var dummy = new Dummy { Position = combatant.Position + new Vector2(1f, 0f) };
                player.AssignTarget(dummy);
                verify(player, dummy);
                passed++;
                Debug.Log($"[Player Checks] PASS: {name}");
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"[Player Checks] FAIL: {name}", e);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
