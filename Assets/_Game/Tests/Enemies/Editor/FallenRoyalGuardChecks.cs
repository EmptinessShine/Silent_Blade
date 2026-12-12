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
    public static partial class FallenRoyalGuardChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_FallenRoyalGuardTest.unity";
        private const string Key = "SilentBlade.FallenRoyalGuardChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Fallen Royal Guard/";
        [MenuItem(Path + "Behavior")] public static void BehaviorOnly() => StartChecks("Behavior");
        [MenuItem(Path + "Heavy Sweep and Knockback")] public static void SweepOnly() => StartChecks("Sweep");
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
                throw new InvalidOperationException("Open the saved Scene_FallenRoyalGuardTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var guard = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || guard == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(guard) != "Assets/_Game/Prefabs/Enemies/FallenRoyalGuard.prefab")
                throw new InvalidOperationException("Expected the real Player and Fallen Royal Guard prefab instances.");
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
                var guard = Object.FindAnyObjectByType<EnemyController>();
                if (guard != null) guard.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing Royal Guard.");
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
                    Debug.Log($"[Fallen Royal Guard] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Fallen Royal Guard] FAIL " + description);
            _passed++;
            Debug.Log("[Fallen Royal Guard] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            string suite = SessionState.GetString(Key + ".suite", "All");
            SessionState.EraseString(Key + ".suite");
            foreach (var name in new[] { "Behavior", "Sweep", "Visual", "Animation" })
            {
                if (suite != "All" && suite != name) continue;
                int start = _passed;
                arena.Reset();
                if (name == "Visual") arena.Visual();
                else
                {
                    var checks = name == "Behavior" ? arena.Behavior() : name == "Sweep" ? arena.Sweep() : arena.Animation();
                    while (checks.MoveNext()) yield return checks.Current;
                }
                Debug.Log($"[Royal Guard {name}] {_passed - start} checks passed.");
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

            public IEnumerator Sweep()
            {
                var profile = ai.Behavior;
                var feel = box.GetComponent<CombatFeel>();
                Check(profile.BasicAttack.Delivery == AttackDelivery.Melee && profile.FollowUpAttacks.Count == 0
                    && Life == 100 && hp.CurrentHealth == 195, "One melee element against real Hero");
                Reset();
                StartSwing();
                int contacts = 0;
                Stage contact = Stage.None;
                void Record(HitResult hit) { contacts++; contact = runner.Stage; }
                Player.Damaged += Record;
                runner.Advance(.599f, Player);
                Check(Life == 100 && runner.Stage == Stage.Windup && Near(runner.StageProgress, .599f / .60f),
                    "Long windup without damage");
                runner.Advance(.002f, Player);
                runner.Advance(.158f, Player);
                Check(runner.Stage == Stage.Active && contact == Stage.Active && contacts == 1 && Life == 81
                    && Near(runner.StageProgress, .159f / .16f), $"One Active contact, Player 100 -> {Life}");
                runner.Advance(.550f, Player);
                Check(runner.Stage == Stage.Recovery && Near(runner.StageProgress, .549f / .55f)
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
                Check(hero.SuccessfulBlocks == 1 && Life == 94, $"Player blocked 100 -> {Life}");
                Reset();
                StartSwing();
                Place(hero, 1.4f);
                runner.Advance(1.54f, Player);
                Check(Life == 100 && runner.SuccessfulHitCount == 0, "Wrong facing misses");
                Reset(1.7f);
                yield return tick;
                Check(runner.Stage == Stage.Windup, "Player starts in reach");
                hero.SetHeldMove(-1);
                for (int i = 0; i < 50 && runner.Stage != Stage.Recovery; i++) yield return tick;
                Check(runner.Stage == Stage.Recovery && Life == 100 && motor.FacingDirection == -1 && !runner.IsInRange(Player.Position)
                    && runner.SuccessfulHitCount == 0, $"Player walks out, HP {Life}");


                // Measure what the current Hero actually supports. No incoming push API exists.
                var playerMotor = hero.GetComponent<PlayerMotor2D>();
                foreach (int direction in new[] { -1, 1 })
                foreach (bool block in new[] { false, true })
                {
                    Reset();
                    Place(hero, direction * 1.45f);
                    motor.Face(direction);
                    playerMotor.Face(-direction);
                    hero.SetHeldBlock(block);
                    float origin = Player.Position.x;
                    float peak = 0;
                    int events = 0;
                    void Count(HitResult result) => events++;
                    Player.Damaged += Count;
                    for (int i = 0; i < 40 && events == 0; i++) yield return tick;
                    bool reacted = hero.State == (block ? PlayerState.Block : PlayerState.Hurt);
                    for (int i = 0; i < 20; i++)
                    {
                        yield return tick;
                        peak = Mathf.Max(peak, Mathf.Abs(Player.Position.x - origin));
                    }
                    Player.Damaged -= Count;
                    Check(reacted && Life == (block ? 94 : 81) && events == 1 && runner.SuccessfulHitCount == 1
                        && runner.ReleasedProjectileCount == 0 && feel.LastKnockback == 0 && peak < .001f,
                        $"Hero impact dir={direction} block={block} HP={Life} peak dx={peak:F6} over {20 * Time.fixedDeltaTime:F3}s; push unsupported");
                }

                Reset();
                float edge = playerMotor.ClampX(-100);
                Place(hero, edge);
                Place(ai, edge + 1.45f);
                for (int i = 0; i < 50; i++) yield return tick;
                Check(Life == 81 && edge > -10 && Near(Player.Position.x, edge), "Hero stays inside left wall on impact");

                Reset();
                Player.ReceiveHit(new HitInfo(90, hp));
                StartSwing();
                runner.Advance(.61f, Player);
                Check(!Player.IsAlive && runner.Stage == Stage.None && runner.SuccessfulHitCount == 1
                    && feel.LastKnockback == 0, "Lethal contact cancels sequence without impulse");

                Reset();
                yield return tick;
                Place(hero, 1.4f);
                for (int i = 0; i < 40; i++) yield return tick;
                Check(motor.FacingDirection == -1 && runner.Stage == Stage.Recovery && Life == 100
                    && Near(Player.Position.x, 1.4f), "Crossing behind during windup locks facing and misses");

                Reset();
                yield return tick;
                runner.Advance(.59f, Player);
                Reset(4.5f);
                for (int i = 0; i < 45; i++) yield return tick;
                Check(Life == 100 && runner.IsReady && ai.SuccessfulHitCount == 0 && Near(Player.Position.x, -4.5f),
                    "Reset before Active leaves no delayed impact");
            }

            public IEnumerator Behavior()
            {
                var data = hp.OpponentData;
                var profile = ai.Behavior;
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_07.asset")
                    && data.id == 6 && hp.CurrentHealth == 195 && hp.MaxHealth == 195 && data.baseDamage == 19
                    && Near(data.blockChance, 0.25f), "Opponent_07 stats and initial health");
                Check(Near(profile.ChaseSpeed(data), 2.8f) && Near(profile.AttackRange(data), 1.9f)
                    && Near(data.patrolDistance, 2.5f) && Near(profile.PatrolSpeedMultiplier, 0.40f)
                    && Near(profile.DetectionRange, 3.5f) && Near(profile.TargetLossRange, 4.5f), "Movement and tracking settings");
                Check(Near(profile.BlockDuration, .45f) && Near(profile.BlockCooldown, 2)
                    && Near(profile.BlockDamageReduction, .6f) && Near(profile.CounterattackChance, .35f)
                    && Near(profile.BlockReactionRange(data), 2) && !profile.RetreatAfterCombo && Near(profile.RetreatTriggerDistance, .65f)
                    && Near(profile.RetreatDuration, .35f) && Near(profile.RetreatSpeedMultiplier, .8f)
                    && Near(profile.RetreatCooldown, 3), "Defensive tactics");
                Reset(4.5f);
                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(motor.Position.x, 1.12f * Time.fixedDeltaTime), "Patrol step");
                Place(hero, -2.7f);
                float x = motor.Position.x;
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(x - motor.Position.x, 2.8f * Time.fixedDeltaTime), "Chase speed");
                for (int i = 0; i < 40 && ai.State == EnemyState.Chase; i++) yield return tick;
                float gap = Vector2.Distance(hp.Position, Player.Position);
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 1 && gap > 1.84f && gap <= 1.9f,
                    "Natural single attack at melee range");

                Reset();
                int rolls = 0;
                ai.SetTacticalRandomSource(() => ++rolls == 1 ? .24f : .34f);
                if (!ai.NotifyIncomingAttack(Player, 1)) throw new InvalidOperationException("Expected eligible block");
                var blocked = hp.ReceiveHit(new HitInfo(15, Player));
                for (int i = 0; i < 32 && ai.State == EnemyState.Block; i++) yield return tick;
                Check(blocked.WasBlocked && blocked.DamageApplied == 6 && rolls == 2 && ai.SuccessfulBlocks == 1
                    && ai.CounterattackCount == 1 && runner.AttackCount == 1 && runner.Stage == Stage.Windup,
                    "Deterministic block and single counter");
                box.ResetScenario();
                Check(runner.IsReady && runner.AttackCount == 0 && ai.BlockCooldownRemaining == 0 && ai.SuccessfulBlocks == 0
                    && ai.CounterattackCount == 0 && hp.CurrentHealth == 195, "Reset interrupts counter and clears tactics");
                Reset(.5f);
                yield return tick;
                Check(ai.State == EnemyState.Retreat && motor.Position.x > 0 && ai.RetreatCount == 1, "Emergency retreat");
                for (int i = 0; i < 18; i++) yield return tick;
                Check(ai.RetreatCooldownRemaining > 2.9f && Near(motor.Position.x, .784f, .01f), "Retreat distance and cooldown");
                Reset();
                float wall = motor.ClampX(100);
                Place(ai, wall - .01f);
                Place(hero, wall - .5f);
                yield return tick;
                Check(wall < 10 && Near(motor.Position.x, wall), "Right wall stops retreat");
                Reset();
                yield return tick;
                hp.ReceiveHit(new HitInfo(195, Player));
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
                    if (i == 0) Check(hp.CurrentHealth == 143, "Player Dark Strike deals 52");
                }
                ai.AssignTarget(Player);
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && hero.SuccessfulHits == 4, "Player kills Royal Guard");
                box.ResetScenario();
                Check(Life == 100 && hp.CurrentHealth == 195 && ai.State == EnemyState.Patrol && hero.SuccessfulHits == 0
                    && runner.IsReady && ai.RetreatCount == 0 && ai.CounterattackCount == 0 && ai.SuccessfulHitCount == 0
                    && hp.Position == motor.SpawnPosition && Player.Position == hero.GetComponent<PlayerMotor2D>().SpawnPosition,
                    "Scenario restores health, states, positions and counters");
            }
        }
    }
}
