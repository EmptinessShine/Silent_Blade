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
    public static partial class BoneShieldbearerChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_BoneShieldbearerTest.unity";
        private const string Key = "SilentBlade.BoneShieldbearerChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Bone Shieldbearer/";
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
                throw new InvalidOperationException("Open the saved Scene_BoneShieldbearerTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var shieldbearer = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || shieldbearer == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(shieldbearer) != "Assets/_Game/Prefabs/Enemies/BoneShieldbearer.prefab")
                throw new InvalidOperationException("Expected the real Player and Bone Shieldbearer prefab instances.");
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
                var shieldbearer = Object.FindAnyObjectByType<EnemyController>();
                if (shieldbearer != null) shieldbearer.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing Shieldbearer.");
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
                    Debug.Log($"[Bone Shieldbearer] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Bone Shieldbearer] FAIL " + description);
            _passed++;
            Debug.Log("[Bone Shieldbearer] PASS " + description);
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
                Debug.Log($"[Shieldbearer {name}] {_passed - start} checks passed.");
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
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_05.asset")
                    && data.id == 4 && Life == 100 && hp.CurrentHealth == 165 && hp.MaxHealth == 165 && data.baseDamage == 16
                    && Near(data.blockChance, 0.45f), "Opponent_05 stats and initial health");
                Check(Near(profile.ChaseSpeed(data), 2.4f) && Near(profile.AttackRange(data), 1.45f)
                    && Near(data.patrolDistance, 2.5f) && Near(profile.PatrolSpeedMultiplier, 0.4f)
                    && Near(profile.DetectionRange, 3) && Near(profile.TargetLossRange, 4), "Movement and tracking settings");
                Check(Near(profile.BlockDuration, .75f) && Near(profile.BlockCooldown, 1.2f) && Near(profile.BlockReactionRange(data), 1.8f)
                    && Near(profile.BlockDamageReduction, .8f) && Near(profile.CounterattackChance, .7f)
                    && !profile.RetreatAfterCombo && Near(profile.RetreatTriggerDistance, .65f)
                    && Near(profile.RetreatDuration, .25f) && Near(profile.RetreatSpeedMultiplier, .65f)
                    && Near(profile.RetreatCooldown, 3.5f), "Defensive tactics");
                Reset(4.5f);
                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(motor.Position.x, .96f * Time.fixedDeltaTime), "Patrol step");
                Place(hero, -2.7f);
                float x = motor.Position.x;
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(x - motor.Position.x, 2.4f * Time.fixedDeltaTime), "Chase speed");
                for (int i = 0; i < 40 && ai.State == EnemyState.Chase; i++) yield return tick;
                float gap = Vector2.Distance(hp.Position, Player.Position);
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 1 && gap > 1.395f && gap <= 1.45f,
                    "Natural single attack at melee range");

                Reset();
                StartSwing();
                int contacts = 0;
                Stage contact = Stage.None;
                void Record(HitResult hit) { contacts++; contact = runner.Stage; }
                Player.Damaged += Record;
                runner.Advance(.449f, Player);
                Check(Life == 100 && runner.Stage == Stage.Windup && Near(runner.StageProgress, .449f / .45f),
                    "Sword windup without damage");
                runner.Advance(.002f, Player);
                runner.Advance(.138f, Player);
                Check(runner.Stage == Stage.Active && contact == Stage.Active && contacts == 1 && Life == 84
                    && Near(runner.StageProgress, .139f / .14f), $"One Active contact, Player 100 -> {Life}");
                runner.Advance(.450f, Player);
                Check(runner.Stage == Stage.Recovery && Near(runner.StageProgress, .449f / .45f)
                    && runner.CooldownRemaining == 0 && contacts == 1, "Recovery without damage or early cooldown");
                Player.Damaged -= Record;
                runner.Advance(.002f, Player);
                Check(runner.Stage == Stage.None && Near(runner.CooldownRemaining, 1.599f)
                    && !runner.TryStart(profile.BasicAttack) && runner.CompletedSequenceCount == 1, "Cooldown starts after Recovery");
                runner.Advance(1.6f, Player);
                Check(runner.IsReady && runner.SuccessfulHitCount == 1, "Cooldown expires without duplicate hits");

                Reset();
                hero.SetHeldBlock(true);
                hero.Tick(.02f);
                StartSwing();
                runner.Advance(.46f, Player);
                Check(hero.SuccessfulBlocks == 1 && Life == 95, $"Player blocked 100 -> {Life}");
                Reset();
                StartSwing();
                motor.Face(1);
                runner.Advance(1.05f, Player);
                Check(Life == 100 && runner.SuccessfulHitCount == 0, "Wrong facing misses");
                Reset(1.4f);
                yield return tick;
                Check(runner.Stage == Stage.Windup, "Player starts in reach");
                hero.SetHeldMove(-1);
                for (int i = 0; i < 50 && runner.Stage != Stage.Recovery; i++) yield return tick;
                Check(runner.Stage == Stage.Recovery && Life == 100 && !runner.IsInRange(Player.Position)
                    && runner.SuccessfulHitCount == 0, $"Player walks out, HP {Life}");

                Reset(1.81f);
                int rolls = 0;
                ai.SetTacticalRandomSource(() => { rolls++; return 0f; });
                Check(!ai.NotifyIncomingAttack(Player, 1) && rolls == 0, "Outside reaction distance");
                Place(hero, -1.8f);
                Check(ai.NotifyIncomingAttack(Player, 2) && !runner.IsInRange(Player.Position), "Extended reaction only");
                var hit = hp.ReceiveHit(new HitInfo(28, Player));
                Check(hit.WasBlocked && hit.DamageApplied == 6 && rolls == 2, "Heavy hit reduced to 5.6 and rounded to 6");
                for (int i = 0; i < 38; i++) yield return tick;
                Check(ai.State == EnemyState.Chase && ai.CounterattackCount == 0 && runner.IsReady && Life == 100,
                    "Counter cannot use extended reaction distance");
                Check(ai.BlockCooldownRemaining > 1.16f && !ai.NotifyIncomingAttack(Player, 3) && rolls == 2,
                    "Block cooldown suppresses rolls");

                Reset();
                rolls = 0;
                ai.SetTacticalRandomSource(() => { rolls++; return .45f; });
                Check(!ai.NotifyIncomingAttack(Player, 1) && !ai.NotifyIncomingAttack(Player, 1) && rolls == 1,
                    "One failed 45 percent roll per opportunity");
                hit = hp.ReceiveHit(new HitInfo(15, Player));
                Check(!hit.WasBlocked && ai.CounterattackCount == 0 && rolls == 1, "Failed block gives no counter");

                Reset(1.2f, true);
                motor.Face(1);
                hero.RequestLightAttack();
                hero.Tick(0);
                hero.Tick(.13f);
                Check(hero.SuccessfulHits == 1 && hp.CurrentHealth == 150 && ai.SuccessfulBlocks == 0
                    && ai.State != EnemyState.Block, $"Real rear light 165 -> {hp.CurrentHealth}");
                for (int i = 0; i < 8; i++) yield return tick;

                Reset(1.2f, true);
                ai.NotifyIncomingAttack(Player, 1);
                motor.Face(1);
                hit = hp.ReceiveHit(new HitInfo(15, Player));
                Check(!hit.WasBlocked && hit.DamageApplied == 15 && ai.SuccessfulBlocks == 0, "Rear bypass during active block");
                for (int i = 0; i < 37; i++) yield return tick;
                Check(ai.State == EnemyState.Block && ai.BlockRemaining > 0 && ai.BlockRemaining < .03f, "Block lasts 0.75 s");
                yield return tick;
                Check(ai.State == EnemyState.Chase && ai.CounterattackCount == 0 && runner.IsReady,
                    "Expired block without frontal contact");

                Reset();
                rolls = 0;
                ai.SetTacticalRandomSource(() => ++rolls == 1 ? .449f : .70f);
                ai.NotifyIncomingAttack(Player, 1);
                hp.ReceiveHit(new HitInfo(15, Player));
                for (int i = 0; i < 38; i++) yield return tick;
                Check(rolls == 2 && ai.SuccessfulBlocks == 1 && ai.CounterattackCount == 0 && runner.IsReady,
                    "Counter roll at 70 percent fails");

                Reset();
                rolls = 0;
                ai.SetTacticalRandomSource(() => ++rolls == 1 ? .44f : .69f);
                ai.NotifyIncomingAttack(Player, 1);
                hp.ReceiveHit(new HitInfo(15, Player));
                hp.ReceiveHit(new HitInfo(15, Player));
                for (int i = 0; i < 38; i++) yield return tick;
                Check(rolls == 2 && ai.SuccessfulBlocks == 2 && ai.CounterattackCount == 1 && runner.AttackCount == 1,
                    "Repeated contacts schedule one single counter");
                Place(hero, -1.6f);
                for (int i = 0; i < 54; i++) yield return tick;
                Check(ai.CounterattackCount == 1 && Life == 100 && runner.CompletedSequenceCount == 1,
                    "Target leaves sword range during counter");
                box.ResetScenario();
                Check(runner.IsReady && ai.CounterattackCount == 0 && ai.BlockCooldownRemaining == 0
                    && ai.SuccessfulBlocks == 0, "Reset clears tactics and cooldowns");

                Reset(1.3f, true);
                StartSwing();
                runner.Advance(1.05f, Player);
                ai.NotifyIncomingAttack(Player, 1);
                hp.ReceiveHit(new HitInfo(15, Player));
                for (int i = 0; i < 38; i++) yield return tick;
                Check(ai.SuccessfulBlocks == 1 && ai.CounterattackCount == 0 && runner.CooldownRemaining > 0,
                    "Attack cooldown prevents counter");
                Reset();
                yield return tick;
                ai.AssignTarget(null);
                runner.Advance(1, Player);
                Check(runner.Stage == Stage.None && Life == 100, "Unbinding cancels pending strike");
                ai.AssignTarget(Player);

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
                hp.ReceiveHit(new HitInfo(165, Player));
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
                for (int i = 0; i < 4; i++)
                {
                    Place(hero, motor.Position.x - 1.05f);
                    hero.AddBlight(1);
                    hero.RequestDarkStrike();
                    yield return tick;
                    for (int j = 0; j < 55 && hero.State == PlayerState.Attack; j++) yield return tick;
                    if (i == 0) Check(hp.CurrentHealth == 113, "Player Dark Strike deals 52");
                }
                ai.AssignTarget(Player);
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && hero.SuccessfulHits == 4, "Player kills Shieldbearer");
                box.ResetScenario();
                Check(Life == 100 && hp.CurrentHealth == 165 && ai.State == EnemyState.Patrol && hero.SuccessfulHits == 0
                    && runner.IsReady && ai.RetreatCount == 0 && ai.CounterattackCount == 0 && ai.SuccessfulHitCount == 0
                    && hp.Position == motor.SpawnPosition && Player.Position == hero.GetComponent<PlayerMotor2D>().SpawnPosition,
                    "Scenario restores health, states, positions and counters");
            }
        }
    }
}