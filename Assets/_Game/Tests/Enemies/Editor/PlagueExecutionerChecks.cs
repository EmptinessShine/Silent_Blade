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
    public static partial class PlagueExecutionerChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_PlagueExecutionerTest.unity";
        private const string Key = "SilentBlade.PlagueExecutionerChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Plague Executioner/";
        [MenuItem(Path + "Behavior")] public static void BehaviorOnly() => StartChecks("Behavior");
        [MenuItem(Path + "Visual")] public static void VisualOnly() => StartChecks("Visual");
        [MenuItem(Path + "Animation")] public static void AnimationOnly() => StartChecks("Animation");
        [MenuItem(Path + "Run All (Play Mode)")]
        public static void Run() => StartChecks("All");

        private static void StartChecks(string suite)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting.");
            if (Application.isBatchMode) EditorSceneManager.OpenScene(Scene);
            else if (SceneManager.GetActiveScene().path != Scene || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_PlagueExecutionerTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var executioner = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || executioner == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(executioner) != "Assets/_Game/Prefabs/Enemies/PlagueExecutioner.prefab")
                throw new InvalidOperationException("Expected the real Player and Plague Executioner prefab instances.");
            SessionState.SetString(Key + ".suite", suite);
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
                var executioner = Object.FindAnyObjectByType<EnemyController>();
                if (executioner != null) executioner.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing Executioner.");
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
                    Debug.Log($"[Plague Executioner] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Plague Executioner] FAIL " + description);
            _passed++;
            Debug.Log("[Plague Executioner] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            string suite = SessionState.GetString(Key + ".suite", "All");
            SessionState.EraseString(Key + ".suite");
            foreach (var name in new[] { "Behavior", "Visual", "Animation" })
            {
                if (suite != "All" && suite != name) continue;
                int start = _passed;
                arena.Reset();
                if (name == "Visual") arena.Visual();
                else
                {
                    var checks = name == "Behavior" ? arena.Behavior() : arena.Animation();
                    while (checks.MoveNext()) yield return checks.Current;
                }
                Debug.Log($"[Executioner {name}] {_passed - start} checks passed.");
            }
        }

        private sealed partial class Arena
        {
            private readonly WaitForFixedUpdate tick = new WaitForFixedUpdate();
            private readonly PlayerSandbox box = Object.FindAnyObjectByType<PlayerSandbox>();
            private readonly PlayerController hero = Object.FindAnyObjectByType<PlayerController>();
            private readonly EnemyController ai = Object.FindAnyObjectByType<EnemyController>();
            private readonly EnemyMotor2D motor;
            private readonly EnemyCombatant hp;
            private readonly EnemyAttackRunner runner;
            private readonly EnemyAnimator anim;
            private readonly EnemyAppearance rig;
            private PlayerCombatant Player => hero.Combatant;
            private int Life => Player.CurrentHealth;

            public Arena()
            {
                hero.GetComponent<PlayerInputBridge>().enabled = false;
                motor = ai.GetComponent<EnemyMotor2D>();
                hp = ai.GetComponent<EnemyCombatant>();
                runner = ai.GetComponent<EnemyAttackRunner>();
                anim = ai.GetComponent<EnemyAnimator>();
                rig = ai.GetComponent<EnemyAppearance>();
            }

            private static void Place(Component fighter, float x)
            {
                var body = fighter.GetComponent<Rigidbody2D>();
                var pos = new Vector2(x, body.position.y);
                fighter.transform.position = pos;
                body.position = pos;
                body.MovePosition(pos);
                Physics2D.SyncTransforms();
            }

            public void Reset(float distance = 1.4f, bool forceBlock = false)
            {
                box.ResetScenario();
                Place(ai, 0);
                Place(hero, -distance);
                motor.Face(-1);
                ai.SetTacticalRandomSource(() => forceBlock ? 0f : 0.99f);
            }

            private void StartSwing()
            {
                if (!runner.TryStart(ai.Behavior.BasicAttack, ai.Behavior.FollowUpAttacks))
                    throw new InvalidOperationException("Expected a ready attack.");
                anim.Step(0);
            }

            public IEnumerator Behavior()
            {
                var data = hp.OpponentData;
                var profile = ai.Behavior;
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_03.asset")
                    && data.id == 2 && hp.CurrentHealth == 140 && hp.MaxHealth == 140 && data.baseDamage == 15
                    && Near(data.blockChance, 0.2f), "Opponent_03 stats and initial health");
                Check(Near(profile.ChaseSpeed(data), 2) && Near(profile.AttackRange(data), 1.75f)
                    && Near(data.patrolDistance, 2.5f) && Near(profile.PatrolSpeedMultiplier, 0.35f)
                    && Near(profile.DetectionRange, 3) && Near(profile.TargetLossRange, 4), "Movement and tracking settings");
                Check(Near(profile.BlockDuration, .55f) && Near(profile.BlockCooldown, 2)
                    && Near(profile.BlockDamageReduction, .6f) && Near(profile.CounterattackChance, .25f)
                    && !profile.RetreatAfterCombo && Near(profile.RetreatTriggerDistance, .65f)
                    && Near(profile.RetreatDuration, .3f) && Near(profile.RetreatSpeedMultiplier, .65f)
                    && Near(profile.RetreatCooldown, 3.5f), "Defensive tactics");
                Reset(4.5f);
                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(motor.Position.x, .7f * Time.fixedDeltaTime), "Patrol step");
                Place(hero, -2.7f);
                float x = motor.Position.x;
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(x - motor.Position.x, 2 * Time.fixedDeltaTime), "Chase speed");
                for (int i = 0; i < 40 && ai.State == EnemyState.Chase; i++) yield return tick;
                float gap = Vector2.Distance(hp.Position, Player.Position);
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 1 && gap > 1.69f && gap <= 1.75f,
                    "Natural single attack at melee range");

                Reset();
                StartSwing();
                int contacts = 0;
                Stage contact = Stage.None;
                void Record(HitResult hit) { contacts++; contact = runner.Stage; }
                Player.Damaged += Record;
                runner.Advance(.699f, Player);
                Check(Life == 100 && runner.Stage == Stage.Windup && Near(runner.StageProgress, .699f / .70f),
                    "Long windup without damage");
                runner.Advance(.002f, Player);
                runner.Advance(.178f, Player);
                Check(runner.Stage == Stage.Active && contact == Stage.Active && contacts == 1 && Life == 85
                    && Near(runner.StageProgress, .179f / .18f), $"One Active contact, Player 100 -> {Life}");
                runner.Advance(.650f, Player);
                Check(runner.Stage == Stage.Recovery && Near(runner.StageProgress, .649f / .65f)
                    && runner.CooldownRemaining == 0 && contacts == 1, "Recovery without damage or early cooldown");
                Player.Damaged -= Record;
                runner.Advance(.002f, Player);
                Check(runner.Stage == Stage.None && Near(runner.CooldownRemaining, 1.799f)
                    && !runner.TryStart(profile.BasicAttack) && runner.CompletedSequenceCount == 1, "Cooldown starts after Recovery");
                runner.Advance(1.8f, Player);
                Check(runner.IsReady && runner.SuccessfulHitCount == 1, "Cooldown expires without duplicate hits");

                Reset();
                hero.SetHeldBlock(true);
                hero.Tick(.02f);
                StartSwing();
                runner.Advance(.71f, Player);
                Check(hero.SuccessfulBlocks == 1 && Life == 95, $"Player blocked 100 -> {Life}");
                Reset();
                StartSwing();
                motor.Face(1);
                runner.Advance(1.54f, Player);
                Check(Life == 100 && runner.SuccessfulHitCount == 0, "Wrong facing misses");
                Reset(1.7f);
                yield return tick;
                Check(runner.Stage == Stage.Windup, "Player starts in reach");
                hero.SetHeldMove(-1);
                for (int i = 0; i < 50 && runner.Stage != Stage.Recovery; i++) yield return tick;
                Check(runner.Stage == Stage.Recovery && Life == 100 && !runner.IsInRange(Player.Position)
                    && runner.SuccessfulHitCount == 0, $"Player walks out, HP {Life}");

                Reset();
                int rolls = 0;
                ai.SetTacticalRandomSource(() => ++rolls == 1 ? .19f : .24f);
                if (!ai.NotifyIncomingAttack(Player, 1)) throw new InvalidOperationException("Expected eligible block");
                var blocked = hp.ReceiveHit(new HitInfo(15, Player));
                for (int i = 0; i < 32 && ai.State == EnemyState.Block; i++) yield return tick;
                Check(blocked.WasBlocked && blocked.DamageApplied == 6 && rolls == 2 && ai.SuccessfulBlocks == 1
                    && ai.CounterattackCount == 1 && runner.AttackCount == 1 && runner.Stage == Stage.Windup,
                    "Deterministic block and single counter");
                box.ResetScenario();
                Check(runner.IsReady && runner.AttackCount == 0 && ai.BlockCooldownRemaining == 0 && ai.SuccessfulBlocks == 0
                    && ai.CounterattackCount == 0 && hp.CurrentHealth == 140, "Reset interrupts counter and clears tactics");
                Reset(.5f);
                yield return tick;
                Check(ai.State == EnemyState.Retreat && motor.Position.x > 0 && ai.RetreatCount == 1, "Emergency retreat");
                for (int i = 0; i < 18; i++) yield return tick;
                Check(ai.RetreatCooldownRemaining > 3.3f && Near(motor.Position.x, .39f, .01f), "Retreat distance and cooldown");
                Reset();
                float wall = motor.ClampX(100);
                Place(ai, wall - .01f);
                Place(hero, wall - .5f);
                yield return tick;
                Check(wall < 10 && Near(motor.Position.x, wall), "Right wall stops retreat");
                Reset();
                yield return tick;
                hp.ReceiveHit(new HitInfo(140, Player));
                runner.Advance(2, Player);
                Check(ai.State == EnemyState.Dead && runner.Stage == Stage.None && Life == 100, "KO cancels pending damage");
                Reset();
                yield return tick;
                Player.ReceiveHit(new HitInfo(100, hp));
                yield return tick;
                yield return tick;
                Check(!Player.IsAlive && ai.State == EnemyState.Patrol && runner.Stage == Stage.None
                    && runner.SuccessfulHitCount == 0, "Target KO cancels attack");

                // Re-establish range after each impact to isolate the real Player attack path.
                Reset();
                ai.AssignTarget(null);
                for (int i = 0; i < 3; i++)
                {
                    Place(hero, motor.Position.x - 1.05f);
                    hero.AddBlight(1);
                    hero.RequestDarkStrike();
                    yield return tick;
                    for (int j = 0; j < 55 && hero.State == PlayerState.Attack; j++) yield return tick;
                    if (i == 0) Check(hp.CurrentHealth == 88, "Player Dark Strike deals 52");
                }
                ai.AssignTarget(Player);
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && hero.SuccessfulHits == 3, "Player kills Executioner");
                box.ResetScenario();
                Check(Life == 100 && hp.CurrentHealth == 140 && ai.State == EnemyState.Patrol && hero.SuccessfulHits == 0
                    && runner.IsReady && ai.RetreatCount == 0 && ai.CounterattackCount == 0 && ai.SuccessfulHitCount == 0
                    && hp.Position == motor.SpawnPosition && Player.Position == hero.GetComponent<PlayerMotor2D>().SpawnPosition,
                    "Scenario restores health, states, positions and counters");
            }
        }
    }
}