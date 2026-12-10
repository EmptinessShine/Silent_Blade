using System;
using System.Collections;
using System.Collections.Generic;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using AttackStage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Enemies
{
    public static partial class EnemyBehaviorChecks
    {
        private const string ScenePath = "Assets/_Game/Tests/Enemies/Scenes/Scene_EnemyAITest.unity";
        private const string RunKey = "SilentBlade.EnemyBehaviorChecks.Run";
        private const string ResultKey = "SilentBlade.EnemyBehaviorChecks.Result";
        private const string SuiteKey = "SilentBlade.EnemyBehaviorChecks.Suite";
        private static readonly WaitForFixedUpdate FixedStep = new WaitForFixedUpdate();

        private enum Suite { Behavior, Tactics, All }

        [MenuItem("Silent Blade/Tests/Run Enemy Behavior Checks (Play Mode)")]
        public static void Run() => StartChecks(Suite.Behavior);

        [MenuItem("Silent Blade/Tests/Run Enemy Tactical Checks (Play Mode)")]
        public static void RunTactics() => StartChecks(Suite.Tactics);

        public static void RunAll()
        {
            EnemyFoundationChecks.Run();
            StartChecks(Suite.All);
        }

        private static void StartChecks(Suite suite)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting the checks.");

            if (Application.isBatchMode) EditorSceneManager.OpenScene(ScenePath);
            else if (SceneManager.GetActiveScene().path != ScenePath || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_EnemyAITest scene before starting the checks.");

            SessionState.SetBool(RunKey, true);
            SessionState.SetInt(ResultKey, 1);
            SessionState.SetInt(SuiteKey, (int)suite);
            RestoreCallback();
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void RestoreCallback()
        {
            if (!SessionState.GetBool(RunKey, false)) return;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                try
                {
                    var fixture = new Fixture();
                    var suite = (Suite)SessionState.GetInt(SuiteKey, (int)Suite.Behavior);
                    fixture.Player.StartCoroutine(Observe(RunSelectedChecks(fixture, suite)));
                }
                catch (Exception error)
                {
                    Finish(error);
                }
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                SessionState.EraseBool(RunKey);
                int result = SessionState.GetInt(ResultKey, 1);
                SessionState.EraseInt(ResultKey);
                SessionState.EraseInt(SuiteKey);
                if (Application.isBatchMode) EditorApplication.Exit(result);
            }
        }

        private static IEnumerator RunSelectedChecks(Fixture fixture, Suite suite)
        {
            if (suite != Suite.Tactics) yield return Sequence(fixture);
            if (suite != Suite.Behavior) yield return TacticalSequence(fixture);
        }

        // Drive nested checks so an assertion failure exits batch mode with a nonzero status.
        private static IEnumerator Observe(IEnumerator checks)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(checks);
            while (stack.Count > 0)
            {
                IEnumerator current = stack.Peek();
                bool hasNext;
                try
                {
                    hasNext = current.MoveNext();
                }
                catch (Exception error)
                {
                    Finish(error);
                    yield break;
                }

                if (!hasNext) stack.Pop();
                else if (current.Current is IEnumerator nested) stack.Push(nested);
                else yield return current.Current;
            }

            Finish(null);
        }

        private static void Finish(Exception error)
        {
            SessionState.SetInt(ResultKey, error == null ? 0 : 1);
            if (error != null) Debug.LogException(error);
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator Sequence(Fixture fixture)
        {
            (string Name, Func<Fixture, IEnumerator> Check)[] checks =
            {
                ("Patrol moves and turns at its boundary", Patrol),
                ("Detection, chase direction and target-loss hysteresis", DetectionAndLoss),
                ("Kinematic movement stays within arena walls", ArenaWalls),
                ("Attack starts in range and damages once in Active", AttackTiming),
                ("Cooldown starts after Recovery and prevents continuous damage", Cooldown),
                ("Leaving hit range in Windup causes a miss", MissByDistance),
                ("Crossing behind the enemy in Windup causes a miss", MissByFacing),
                ("Enemy death cancels the attack and stops movement", EnemyDeath),
                ("Dead targets take no damage and are not pursued", DeadTarget),
                ("Scenario reset restores both fighters and attack state", ResetScenario)
            };

            foreach (var test in checks)
            {
                fixture.Player.ResetScenario();
                yield return FixedStep;
                yield return test.Check(fixture);
                Debug.Log($"[Enemy Behavior] PASS: {test.Name}");
            }

            Debug.Log($"[Enemy Behavior] {checks.Length}/{checks.Length} checks passed.");
        }

        private static IEnumerator Patrol(Fixture f)
        {
            float start = f.EnemyMotor.SpawnPosition.x;
            float right = f.EnemyMotor.ClampX(start + f.Enemy.OpponentData.patrolDistance);
            yield return WaitFor(() => f.Enemy.Position.x >= right - 0.03f, "Enemy never reached the patrol endpoint.");
            Require(f.Controller.State == EnemyState.Patrol, "Remote player should not interrupt patrol.");
            yield return WaitFor(() => f.Enemy.Position.x < right - 0.15f, "Enemy never turned at the patrol endpoint.");
            Require(f.Enemy.FacingDirection == -1, "Enemy should face its new patrol direction.");
        }

        private static IEnumerator DetectionAndLoss(Fixture f)
        {
            float detection = f.Controller.Behavior.DetectionRange;
            float loss = f.Controller.Behavior.TargetLossRange;
            f.PlacePlayer(-detection - 0.25f);
            yield return Steps(2);
            Require(f.Controller.State == EnemyState.Patrol, "Detection began outside its range.");
            f.PlacePlayer(-(detection + f.Enemy.OpponentData.attackRange) * 0.5f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Enemy did not detect the player.");
            float x = f.Enemy.Position.x;
            yield return Steps(2);
            Require(f.Enemy.Position.x < x && f.Enemy.FacingDirection == -1, "Chase must move and face toward the player.");

            f.PlacePlayer(-(detection + loss) * 0.5f);
            yield return Steps(2);
            Require(f.Controller.State == EnemyState.Chase, "Enemy lost the target inside the hysteresis band.");
            f.PlacePlayer(-loss - 0.5f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Patrol, "Enemy did not lose the distant target.");
        }

        private static IEnumerator ArenaWalls(Fixture f)
        {
            f.Controller.enabled = false;
            f.Player.enabled = false;
            float right = GameObject.Find("Right Boundary").GetComponent<BoxCollider2D>().bounds.min.x;
            float left = GameObject.Find("Left Boundary").GetComponent<BoxCollider2D>().bounds.max.x;
            EnemyMotor2D playerMotor = f.Player.GetComponent<EnemyMotor2D>();
            for (int i = 0; i < 45; i++)
            {
                f.EnemyMotor.StepTowards(right + 5f, 4f, Time.fixedDeltaTime);
                playerMotor.StepTowards(left - 5f, 4f, Time.fixedDeltaTime);
                yield return FixedStep;
            }

            Require(Near(f.Enemy.GetComponent<BoxCollider2D>().bounds.max.x, right), "Enemy crossed or failed to reach the right wall.");
            Require(Near(f.Player.GetComponent<BoxCollider2D>().bounds.min.x, left), "Player crossed or failed to reach the left wall.");
            f.Player.enabled = true;
            f.Controller.enabled = true;
        }

        private static IEnumerator AttackTiming(Fixture f)
        {
            float range = f.Enemy.OpponentData.attackRange;
            f.PlacePlayer(-range - 0.4f);
            yield return Steps(2);
            Require(f.Controller.State == EnemyState.Chase && f.Controller.AttackStage == AttackStage.None,
                "An attack started outside melee range.");
            yield return StartAttack(f);
            float x = f.Enemy.Position.x;
            yield return Steps(4);
            Require(f.Controller.AttackStage == AttackStage.Windup && f.Player.CurrentHealth == f.Player.MaxHealth,
                "Windup should not deal damage.");
            Require(Near(f.Enemy.Position.x, x), "The enemy moved during Windup.");
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Active, "Attack never became Active.");
            int expected = f.Player.MaxHealth - f.Enemy.OpponentData.baseDamage;
            Require(f.Player.CurrentHealth == expected && f.Controller.SuccessfulHitCount == 1, "Active did not deal one data-driven hit.");
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Recovery, "Attack never entered Recovery.");
            Require(f.Player.CurrentHealth == expected && f.Controller.SuccessfulHitCount == 1, "One thrust applied damage more than once.");
        }

        private static IEnumerator Cooldown(Fixture f)
        {
            yield return StartAttack(f);
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Recovery, "No Recovery before cooldown.");
            Require(f.Controller.CooldownRemaining == 0f, "Cooldown should begin after Recovery.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Enemy did not return to Chase.");
            float cooldown = f.Controller.CooldownRemaining;
            Require(cooldown > 0f && Mathf.Abs(cooldown - f.Enemy.OpponentData.attackCooldown) <= Time.fixedDeltaTime + 0.001f,
                "Cooldown should start at the configured duration.");
            yield return Steps(8);
            Require(f.Controller.CooldownRemaining < cooldown && f.Controller.CooldownRemaining > 0f &&
                f.Controller.AttackStage == AttackStage.None && f.Controller.SuccessfulHitCount == 1,
                "A second attack started during cooldown.");
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Windup, "Enemy did not attack after cooldown.");
        }

        private static IEnumerator MissByDistance(Fixture f)
        {
            yield return StartAttack(f);
            f.PlacePlayer(-f.Enemy.OpponentData.attackRange - 0.8f);
            yield return AssertMiss(f);
        }

        private static IEnumerator MissByFacing(Fixture f)
        {
            yield return StartAttack(f);
            f.PlacePlayer(1f);
            yield return AssertMiss(f);
        }

        private static IEnumerator EnemyDeath(Fixture f)
        {
            yield return StartAttack(f);
            float x = f.Enemy.Position.x;
            f.Enemy.ReceiveHit(new HitInfo(int.MaxValue));
            Require(f.Controller.State == EnemyState.Dead && f.Controller.AttackStage == AttackStage.None,
                "Death should cancel the prepared attack immediately.");
            yield return Steps(28);
            Require(Near(f.Enemy.Position.x, x) && f.Player.CurrentHealth == f.Player.MaxHealth && f.Controller.SuccessfulHitCount == 0,
                "Dead enemy moved or dealt damage.");
        }

        private static IEnumerator DeadTarget(Fixture f)
        {
            yield return StartAttack(f);
            f.Player.ReceiveHit(new HitInfo(int.MaxValue));
            Require(!f.Player.ReceiveHit(new HitInfo(1)).WasApplied, "Dead player accepted damage.");
            yield return WaitFor(() => f.Controller.State == EnemyState.Patrol, "Enemy should return to Patrol after the target dies.");
            Require(!f.Player.IsAlive && f.Player.CurrentHealth == 0 && f.Controller.SuccessfulHitCount == 0,
                "Enemy counted a hit on a dead target.");
        }

        private static IEnumerator ResetScenario(Fixture f)
        {
            yield return StartAttack(f);
            yield return WaitFor(() => f.Controller.State == EnemyState.Chase, "Attack did not finish before reset.");
            Require(f.Controller.SuccessfulHitCount == 1 && f.Controller.CooldownRemaining > 0f, "Test did not establish attack history.");
            f.Player.ReceiveHit(new HitInfo(int.MaxValue));
            f.Enemy.ReceiveHit(new HitInfo(int.MaxValue));
            f.Player.ResetScenario();
            Require(f.Controller.State == EnemyState.Patrol && f.Controller.AttackStage == AttackStage.None &&
                f.Controller.CooldownRemaining == 0f && f.Controller.SuccessfulHitCount == 0, "Reset did not clear FSM and attack history.");
            Require(f.Enemy.IsAlive && f.Player.IsAlive && f.Enemy.CurrentHealth == f.Enemy.MaxHealth &&
                f.Player.CurrentHealth == f.Player.MaxHealth, "Reset did not restore both fighters.");
            Require(Near(f.Enemy.Position.x, f.EnemyMotor.SpawnPosition.x) && Near(f.Player.Position.x, f.PlayerSpawnX),
                "Reset did not restore spawn positions.");
            yield return FixedStep;
        }

        private static IEnumerator StartAttack(Fixture f)
        {
            f.PlacePlayer(-1f);
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Windup, "Enemy did not begin its spear thrust.");
        }

        private static IEnumerator AssertMiss(Fixture f)
        {
            yield return WaitFor(() => f.Controller.AttackStage == AttackStage.Recovery, "Missed thrust did not finish its Active window.");
            Require(f.Player.CurrentHealth == f.Player.MaxHealth && f.Controller.SuccessfulHitCount == 0, "The spear hit an invalid target position.");
        }

        private static IEnumerator Steps(int count)
        {
            for (int i = 0; i < count; i++) yield return FixedStep;
        }

        private static IEnumerator WaitFor(Func<bool> condition, string failure)
        {
            for (int i = 0; i < 220 && !condition(); i++) yield return FixedStep;
            Require(condition(), failure);
        }

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.03f;

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException($"[Enemy Behavior] {message}");
        }

        private sealed class Fixture
        {
            private readonly Rigidbody2D _playerBody;
            public TestCombatTarget Player { get; }
            public EnemyCombatant Enemy { get; }
            public EnemyController Controller { get; }
            public EnemyMotor2D EnemyMotor { get; }
            public float PlayerSpawnX { get; }

            public Fixture()
            {
                Player = Object.FindAnyObjectByType<TestCombatTarget>();
                Enemy = Object.FindAnyObjectByType<EnemyCombatant>();
                Require(Player != null && Enemy != null, "The Stage 2 test scene is missing a fighter.");
                _playerBody = Player.GetComponent<Rigidbody2D>();
                Controller = Enemy.GetComponent<EnemyController>();
                EnemyMotor = Enemy.GetComponent<EnemyMotor2D>();
                PlayerSpawnX = Player.GetComponent<EnemyMotor2D>().SpawnPosition.x;
            }

            public void PlacePlayer(float offsetFromEnemy)
            {
                Vector2 position = new Vector2(Enemy.Position.x + offsetFromEnemy, _playerBody.position.y);
                _playerBody.position = position;
                _playerBody.MovePosition(position);
            }

            public void PlacePlayerRelativeToFacing(float frontOffset)
            {
                PlacePlayer(frontOffset * Enemy.FacingDirection);
                Player.GetComponent<EnemyMotor2D>().FaceTowards(Enemy.Position.x);
            }

            public void PlaceEnemy(float x)
            {
                Rigidbody2D body = Enemy.GetComponent<Rigidbody2D>();
                Vector2 position = new Vector2(x, body.position.y);
                body.position = position;
                body.MovePosition(position);
            }
        }
    }
}
