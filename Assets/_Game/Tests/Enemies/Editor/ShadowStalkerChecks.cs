using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using SilentBlade.Enemies;
using SilentBlade.Player;
using SilentBlade.Tests.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static class ShadowStalkerChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_ShadowStalkerTest.unity";
        private const string Key = "SilentBlade.ShadowStalkerChecks";
        private static int _passed;

        [MenuItem("Silent Blade/Tests/Run Shadow Stalker Checks (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting.");
            if (Application.isBatchMode) EditorSceneManager.OpenScene(Scene);
            else if (SceneManager.GetActiveScene().path != Scene || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_ShadowStalkerTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var stalker = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || stalker == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(stalker) != "Assets/_Game/Prefabs/Enemies/ShadowStalker.prefab")
                throw new InvalidOperationException("Expected the real Player and Shadow Stalker prefab instances.");
            SessionState.SetInt(Key, 1);
            Attach();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void Attach()
        {
            if (SessionState.GetInt(Key, -1) < 0) return;
            EditorApplication.playModeStateChanged -= OnMode;
            EditorApplication.playModeStateChanged += OnMode;
        }

        private static void OnMode(PlayModeStateChange mode)
        {
            if (mode == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnMode;
                int code = SessionState.GetInt(Key, 1);
                SessionState.EraseInt(Key);
                if (Application.isBatchMode) EditorApplication.Exit(code);
            }
            else if (mode == PlayModeStateChange.EnteredPlayMode)
            {
                var stalker = Object.FindAnyObjectByType<EnemyController>();
                if (stalker != null) stalker.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing scene Stalker.");
                    EditorApplication.ExitPlaymode();
                }
            }
        }

        private static IEnumerator Observe(IEnumerator sequence)
        {
            _passed = 0;
            while (true)
            {
                bool more;
                try { more = sequence.MoveNext(); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    break;
                }
                if (!more)
                {
                    Debug.Log($"[Shadow Stalker] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private sealed class Target : ICombatTarget
        {
            public Vector2 Position { get; set; }
            public int FacingDirection => 1;
            public bool IsAlive { get; set; } = true;
            public int Hits { get; private set; }

            public HitResult ReceiveHit(HitInfo hit)
            {
                Hits++;
                return new HitResult(hit.Damage, false);
            }
        }

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[Shadow Stalker] FAIL: " + name);
            _passed++;
            Debug.Log("[Shadow Stalker] PASS: " + name);
        }

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.0001f;

        private static IEnumerator Sequence()
        {
            yield return null; // PlayerSandbox.Start binds both fighters and CombatFeel.
            var ai = Object.FindAnyObjectByType<EnemyController>();
            var hp = ai.GetComponent<EnemyCombatant>();
            var motor = ai.GetComponent<EnemyMotor2D>();
            var runner = ai.GetComponent<EnemyAttackRunner>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var hero = player.Combatant;
            var input = player.GetComponent<PlayerInputBridge>();
            var sandbox = Object.FindAnyObjectByType<PlayerSandbox>();
            var data = hp.OpponentData;
            var profile = ai.Behavior;
            var tick = new WaitForFixedUpdate();
            var spawn = motor.SpawnPosition;
            var target = new Target();
            var playerBody = player.GetComponent<Rigidbody2D>();
            GameObject guard = null;

            void Setup(float distance = 1f)
            {
                sandbox.ResetScenario();
                target.IsAlive = true;
                target.Position = spawn + Vector2.left * distance;
                ai.AssignTarget(target);
                motor.Face(-1);
            }

            void RealDuel()
            {
                sandbox.ResetScenario();
                ai.AssignTarget(hero);
                playerBody.position = spawn + Vector2.left * 1.05f;
                player.transform.position = playerBody.position;
                motor.Face(-1);
            }

            bool Idle() => runner.Stage == Stage.None && runner.CurrentAttackIndex == -1 && runner.AttackCount == 0;

            input.enabled = false; // Only scripted PlayerController requests during checks.
            try
            {
                sandbox.ResetScenario();
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_02.asset")
                    && data.id == 1 && profile == AssetDatabase.LoadAssetAtPath<EnemyBehaviorProfile>(
                        "Assets/_Game/Data/EnemyBehaviors/ShadowStalkerBehavior.asset"), "Scene data and profile");
                Check(hp.CurrentHealth == 115 && hp.MaxHealth == 115, "Initial HP");
                Check(data.baseDamage == 12, "Base damage");
                Check(Near(data.blockChance, 0.15f), "Block chance");
                Check(Near(profile.ChaseSpeed(data), 4.2f) && Near(profile.PatrolSpeedMultiplier, 0.4f)
                    && Near(data.patrolDistance, 2.5f), "Effective speed and patrol");
                Check(Near(profile.AttackRange(data), 1.15f) && Near(data.attackCooldown, 1.4f), "Reach and cooldown");
                var first = profile.BasicAttack;
                var second = profile.FollowUpAttacks[0];
                Check(profile.FollowUpAttacks.Count == 1 && Near(first.WindupSeconds, 0.24f)
                    && Near(first.ActiveSeconds, 0.1f) && Near(first.RecoverySeconds, 0.12f)
                    && Near(second.WindupSeconds, 0.16f) && Near(second.ActiveSeconds, 0.1f)
                    && Near(second.RecoverySeconds, 0.3f), "Both element timings");
                Check(profile.RetreatAfterCombo && Near(profile.RetreatDuration, 0.3f)
                    && Near(profile.RetreatSpeedMultiplier, 1f) && Near(profile.RetreatCooldown, 2f)
                    && Near(profile.RetreatTriggerDistance, 0.65f), "Retreat configuration");
                Check(Near(profile.BlockDuration, 0.4f) && Near(profile.BlockCooldown, 1.8f)
                    && Near(profile.CounterattackChance, 0.3f) && Near(profile.BlockDamageReduction, 0.6f), "Block settings");
                var appearance = ai.GetComponent<EnemyAppearance>();
                var body = ai.transform.Find("Visual/Placeholder Body").GetComponent<SpriteRenderer>();
                // Exercise the original no-profile case explicitly now that the prefab has artwork.
                var equipped = appearance.Profile;
                appearance.SetProfile(null);
                Check(appearance.Profile == null && !appearance.IsBuilt && ai.GetComponent<EnemyAnimator>() != null &&
                    body.enabled && body.gameObject.activeInHierarchy && body.sprite != null,
                    "Visible placeholder without a final rig");
                if (equipped == null || !appearance.SetProfile(equipped) || body.enabled)
                    throw new InvalidOperationException("Failed to restore the Stalker rig after the fallback check.");
                Check(ReferenceEquals(player.Target, hp) && hero.CurrentHealth == 100 && sandbox.GetComponent<CombatFeel>() != null && sandbox.GetComponent<CombatFeel>().isActiveAndEnabled,
                    "Real Player prefab, target and effects");

                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(profile.DetectionRange, 3.4f)
                    && Near(profile.TargetLossRange, 4.4f), "Patrol outside detection");
                Setup(3.3f);
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(spawn.x - motor.Position.x, 4.2f * Time.fixedDeltaTime),
                    "Chase at effective speed");
                target.Position = motor.Position + Vector2.left * 4.5f;
                yield return tick;
                Check(ai.State == EnemyState.Patrol, "Lost target returns to patrol");

                Setup(1.16f);
                ai.SetTacticalRandomSource(() => 0f);
                Check(!ai.NotifyIncomingAttack(target, 1), "No block beyond own reach even on a winning roll");
                yield return tick;
                Check(ai.State == EnemyState.Chase && Idle(), "No attack just outside reach");
                Setup(1.14f);
                yield return tick;
                Check(runner.AttackCount == 2 && runner.CurrentAttackIndex == 0, "Starts just inside reach");
                target.Position = spawn + Vector2.left * 1.16f;
                runner.Advance(0.45f, target);
                Check(target.Hits == 0 && runner.Stage == Stage.Recovery, "First active window respects reduced reach");
                target.Position = spawn + Vector2.left * 1.14f;
                runner.Advance(0.56f, target);
                Check(target.Hits == 1 && runner.CurrentAttackIndex == 1 && runner.Stage == Stage.Recovery
                    && ai.RetreatCount == 0 && runner.CooldownRemaining == 0, "First miss, second hit, still recovering");
                yield return tick;
                Check(ai.State == EnemyState.Retreat && ai.RetreatCount == 1 && runner.CompletedSequenceCount == 1
                    && runner.CooldownRemaining > 1.37f, "Final recovery starts retreat and shared cooldown");
                float distance = Vector2.Distance(target.Position, motor.Position);
                float cooldown = ai.CooldownRemaining;
                yield return tick;
                Check(Vector2.Distance(target.Position, motor.Position) > distance, "Retreat moves away from stationary target");
                Check(ai.CooldownRemaining > 0 && ai.CooldownRemaining < cooldown, "Attack cooldown ticks during retreat");
                for (int i = 0; i < 18; i++) yield return tick;
                Check(ai.RetreatCount == 1 && ai.State == EnemyState.Chase && ai.RetreatCooldownRemaining > 1.8f,
                    "One completion processed once");
                target.Position = motor.Position + Vector2.left * 0.5f;
                yield return tick;
                Check(ai.RetreatCount == 1 && ai.State != EnemyState.Retreat, "Cooldown suppresses emergency retreat");

                Setup();
                yield return tick;
                int hitsBefore = target.Hits;
                target.Position = spawn + Vector2.left * 2f;
                runner.Advance(1.01f, target);
                yield return tick;
                Check(ai.State == EnemyState.Retreat && runner.CompletedSequenceCount == 1 && target.Hits == hitsBefore,
                    "Two misses still complete a combo");
                target.IsAlive = false;
                yield return tick;
                Check(ai.State == EnemyState.Patrol && ai.RetreatCooldownRemaining > 0, "Dead target stops retreat");
                Setup();
                yield return tick;
                runner.Advance(0.5f, target);
                ai.AssignTarget(null);
                yield return tick;
                Check(Idle() && ai.RetreatCount == 0 && runner.CompletedSequenceCount == 0, "Cancelled combo has no retreat");
                Setup();
                yield return tick;
                runner.Advance(0.36f, target);
                target.IsAlive = false;
                yield return tick;
                Check(Idle() && runner.SuccessfulHitCount == 1 && ai.RetreatCount == 0, "Target death cancels follow-up");

                Setup();
                float wall = motor.ClampX(100f);
                ai.GetComponent<Rigidbody2D>().position = new Vector2(wall, spawn.y);
                motor.Stop();
                target.Position = motor.Position + Vector2.left;
                yield return tick;
                runner.Advance(1.01f, target);
                yield return tick;
                Check(wall < 100f && Near(motor.Position.x, wall) && runner.CompletedSequenceCount == 1
                    && ai.RetreatCount == 0 && ai.RetreatCooldownRemaining > 0, "Blocked escape at arena wall");
                Setup();
                yield return tick;
                hp.ReceiveHit(new HitInfo(115, target));
                Check(ai.State == EnemyState.Dead && Idle() && ai.RetreatCount == 0, "Death cancels attack");
                Setup();
                yield return tick;
                runner.Advance(1.01f, target);
                yield return tick;
                bool retreating = ai.State == EnemyState.Retreat;
                hp.ReceiveHit(new HitInfo(115, target));
                Vector2 stopped = motor.Position;
                yield return tick;
                Check(retreating && ai.State == EnemyState.Dead && motor.Position == stopped, "Death stops retreat");

                // Use actual fixed steps, hurt stun, hit stop and movement for Player interactions.
                RealDuel();
                for (int i = 0; i < 20 && runner.SuccessfulHitCount == 0; i++) yield return tick;
                Check(hero.CurrentHealth == 88 && player.State == PlayerState.Hurt && runner.CurrentAttackIndex == 0,
                    "Player takes 12 and enters hurt");
                for (int i = 0; i < 18 && runner.CurrentAttackIndex == 0; i++) yield return tick;
                Check(hero.CurrentHealth == 88 && runner.SuccessfulHitCount == 1 && runner.CurrentAttackIndex == 1,
                    "First hit exactly once");
                for (int i = 0; i < 25 && runner.Stage != Stage.Recovery; i++) yield return tick;
                Check(hero.CurrentHealth == 76 && runner.SuccessfulHitCount == 2 && runner.Stage == Stage.Recovery,
                    "Second hit exactly once");
                for (int i = 0; i < 20 && runner.CompletedSequenceCount == 0; i++) yield return tick;
                Check(hero.CurrentHealth == 76 && runner.CompletedSequenceCount == 1 && ai.State == EnemyState.Retreat,
                    "Stationary Player 100 to 76, then retreat");

                for (int blockIndex = 0; blockIndex < 2; blockIndex++)
                {
                    RealDuel();
                    player.SetHeldBlock(blockIndex == 0);
                    for (int i = 0; i < 30 && runner.CurrentAttackIndex != 1; i++) yield return tick;
                    Check(player.SuccessfulBlocks == 1 - blockIndex && hero.CurrentHealth == (blockIndex == 0 ? 96 : 88),
                        $"First window with block on index {blockIndex}: HP={hero.CurrentHealth}, blocks={player.SuccessfulBlocks}, state={player.State}, index={runner.CurrentAttackIndex}, distance={Vector2.Distance(hp.Position,hero.Position)}, AI={ai.State}");
                    player.SetHeldBlock(blockIndex == 1);
                    for (int i = 0; i < 30 && runner.CompletedSequenceCount == 0; i++) yield return tick;
                    Check(player.SuccessfulBlocks == 1 && hero.CurrentHealth == 84 && runner.SuccessfulHitCount == 2,
                        $"Only element {blockIndex} blocked: HP={hero.CurrentHealth}, blocks={player.SuccessfulBlocks}, hits={runner.SuccessfulHitCount}");
                }

                RealDuel();
                for (int i = 0; i < 20 && runner.SuccessfulHitCount == 0; i++) yield return tick;
                player.SetHeldMove(-1);
                for (int i = 0; i < 46 && runner.CompletedSequenceCount == 0; i++) yield return tick;
                player.SetHeldMove(0);
                Check(hero.CurrentHealth == 88 && runner.CompletedSequenceCount == 1 && runner.SuccessfulHitCount == 1
                    && !runner.IsInRange(hero.Position), "Moving after hurt avoids second hit");

                RealDuel();
                player.RequestLightAttack();
                player.Tick(0f); // Issue the real telegraph before the next enemy AI step.
                Check(ai.State == EnemyState.Block, "Player telegraph triggers deterministic block");
                for (int i = 0; i < 25 && ai.CounterattackCount == 0; i++) yield return tick;
                Check(hp.CurrentHealth == 109 && ai.SuccessfulBlocks == 1 && ai.CounterattackCount == 1
                    && runner.AttackCount == 1 && runner.CurrentAttackDefinition == first, "Block leads to BasicAttack only");
                for (int i = 0; i < 28 && runner.CompletedSequenceCount == 0; i++) yield return tick;
                Check(runner.CompletedSequenceCount == 1 && ai.RetreatCount == 0 && hero.CurrentHealth == 88,
                    "Single counter hits without combo retreat");

                // Isolate outgoing damage: no enemy pursuit, re-establish contact between attacks after knockback.
                RealDuel();
                ai.AssignTarget(null);
                ai.SetTacticalRandomSource(() => 1f);
                for (int i = 0; i < 3; i++)
                {
                    playerBody.position = motor.Position + Vector2.left * 1.05f;
                    player.AddBlight(1f);
                    player.RequestDarkStrike();
                    yield return tick;
                    for (int j = 0; j < 55 && player.State == PlayerState.Attack; j++) yield return tick;
                    if (i == 0) Check(hp.CurrentHealth == 63, "Player damages Stalker with Dark Strike");
                }
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && player.SuccessfulHits == 3,
                    "Player can kill Stalker");

                RealDuel();
                for (int i = 0; i < 58 && ai.State != EnemyState.Retreat; i++) yield return tick;
                Check(ai.RetreatCount == 1 && runner.SuccessfulHitCount == 2 && ai.CooldownRemaining > 0,
                    "Live sequence state before reset");
                sandbox.ResetScenario();
                Check(hero.CurrentHealth == 100 && hp.CurrentHealth == 115 && player.State == PlayerState.Idle
                    && ai.State == EnemyState.Patrol && motor.Position == spawn
                    && hero.Position == player.GetComponent<PlayerMotor2D>().SpawnPosition
                    && Idle() && runner.CompletedSequenceCount == 0 && ai.SuccessfulHitCount == 0
                    && ai.RetreatCount == 0 && ai.SuccessfulBlocks == 0 && ai.CounterattackCount == 0
                    && ai.RetreatCooldownRemaining == 0 && ai.CooldownRemaining == 0 && ai.BlockCooldownRemaining == 0,
                    "Scenario reset restores both fighters and clears sequence and tactical state");
                yield return tick;
                Check(ai.State == EnemyState.Patrol && ai.RetreatCount == 0, "No pending retreat after reset");

                // No teleport or scripted attack start: walk from the scene spawn and stop on detection.
                player.SetHeldMove(1);
                for (int i = 0; i < 75 && ai.State == EnemyState.Patrol; i++) yield return tick;
                player.SetHeldMove(0);
                for (int i = 0; i < 50 && ai.State == EnemyState.Chase; i++) yield return tick;
                float approachDistance = Vector2.Distance(hero.Position, hp.Position);
                Check(ai.State == EnemyState.Attack && approachDistance <= 1.15f && approachDistance > 0.65f,
                    $"Normal approach starts combo at {approachDistance:F3}");
                for (int i = 0; i < 60 && runner.CompletedSequenceCount == 0; i++) yield return tick;
                Check(runner.CompletedSequenceCount == 1 && ai.State == EnemyState.Retreat &&
                    hero.CurrentHealth == 100 - runner.SuccessfulHitCount * 12 && runner.SuccessfulHitCount > 0,
                    $"Approach from spawns: hits={runner.SuccessfulHitCount}, HP={hero.CurrentHealth}, retreats={ai.RetreatCount}");

                Setup();
                yield return tick;
                runner.Advance(0.55f, target);
                Check(runner.CurrentAttackIndex == 1 && runner.Stage == Stage.Windup, "Follow-up pending before reset");
                sandbox.ResetScenario();
                ai.AssignTarget(hero);
                yield return tick;
                Check(Idle() && ai.State == EnemyState.Patrol && ai.SuccessfulHitCount == 0 &&
                    runner.CompletedSequenceCount == 0 && ai.RetreatCount == 0, "Reset clears active sequence");

                guard = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab"), Vector3.right * 20f, Quaternion.identity);
                var original = guard.GetComponent<EnemyController>();
                var guardData = guard.GetComponent<EnemyCombatant>().OpponentData;
                var behavior = original.Behavior;
                Check(!behavior.RetreatAfterCombo && behavior.FollowUpAttacks.Count == 0
                    && Near(behavior.ChaseSpeed(guardData), guardData.chaseSpeed)
                    && Near(behavior.AttackRange(guardData), guardData.attackRange)
                    && guard.GetComponent<EnemyAppearance>().IsBuilt, "Guard retains defaults and rig");
            }
            finally
            {
                if (guard != null) Object.Destroy(guard);
                ai.SetTacticalRandomSource(null);
                ai.AssignTarget(hero);
                sandbox.ResetScenario();
                input.enabled = true;
            }
            yield return null;
            Check(guard == null && input.enabled && Object.FindObjectsByType<EnemyController>().Length == 1, "Temporary Guard removed and input restored");
        }
    }
}
