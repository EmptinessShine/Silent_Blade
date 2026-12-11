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
    public static partial class AshWitchChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_AshWitchTest.unity";
        private const string Key = "SilentBlade.AshWitchChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Ash Witch/";
        [MenuItem(Path + "Projectile Foundation")] public static void FoundationOnly() => StartChecks("Projectile");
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
                throw new InvalidOperationException("Open the saved Scene_AshWitchTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var witch = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || witch == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(witch) != "Assets/_Game/Prefabs/Enemies/AshWitch.prefab")
                throw new InvalidOperationException("Expected the real Player and Ash Witch prefab instances.");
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
                var witch = Object.FindAnyObjectByType<EnemyController>();
                if (witch != null) witch.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing Ash Witch.");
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
                    Debug.Log($"[Ash Witch] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Ash Witch] FAIL " + description);
            _passed++;
            Debug.Log("[Ash Witch] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            string suite = SessionState.GetString(Key + ".suite", "All");
            SessionState.EraseString(Key + ".suite");
            foreach (var name in new[] { "Projectile", "Behavior", "Visual", "Animation" })
            {
                if (suite != "All" && suite != name) continue;
                int start = _passed;
                arena.Reset();
                if (name == "Visual") arena.Visual();
                else
                {
                    var checks = name == "Projectile" ? arena.Foundation() : name == "Behavior" ? arena.Behavior() : arena.Animation();
                    while (checks.MoveNext()) yield return checks.Current;
                }
                Debug.Log($"[Ash Witch {name}] {_passed - start} checks passed.");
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

            public void Reset(float distance = 3.5f, bool forceBlock = false)
            {
                box.ResetScenario();
                Place(ai, 0);
                Place(hero, -distance);
                motor.Face(-1);
                ai.SetTacticalRandomSource(() => forceBlock ? 0f : 0.99f);
            }

            private void StartCast()
            {
                if (!runner.TryStart(ai.Behavior.BasicAttack, ai.Behavior.FollowUpAttacks))
                    throw new InvalidOperationException("Expected a ready attack.");
                anim.Step(0);
            }

            private EnemyProjectile Fire(float range = 3.5f)
            {
                Reset(range);
                StartCast();
                runner.Advance(.65f, Player);
                if (!runner.LatestProjectile) throw new InvalidOperationException("Expected an orb at Active.");
                return runner.LatestProjectile;
            }

            public IEnumerator Behavior()
            {
                var data = hp.OpponentData;
                var profile = ai.Behavior;
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_06.asset")
                    && data.id == 5 && Life == 100 && hp.CurrentHealth == 160 && hp.MaxHealth == 160
                    && data.baseDamage == 17 && Near(data.blockChance, .15f), "Opponent_06 and real Player health");
                Check(Near(profile.ChaseSpeed(data), 2.2f) && Near(profile.AttackRange(data), 4)
                    && Near(profile.PatrolSpeedMultiplier, .4f) && Near(profile.DetectionRange, 5)
                    && Near(profile.TargetLossRange, 6) && Near(data.patrolDistance, 2.5f), "Ranged movement settings");
                Check(Near(profile.BlockDuration, .4f) && Near(profile.BlockCooldown, 2) && Near(profile.BlockReactionRange(data), 1.8f)
                    && Near(profile.BlockDamageReduction, .6f) && profile.CounterattackChance == 0 && !profile.RetreatAfterCombo
                    && Near(profile.RetreatTriggerDistance, 1.8f) && Near(profile.RetreatDuration, .45f)
                    && Near(profile.RetreatSpeedMultiplier, 1) && Near(profile.RetreatCooldown, 2.5f), "Defensive settings");
                Reset(5.25f);
                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(motor.Position.x, .88f * Time.fixedDeltaTime), "Patrol beyond detection");
                Place(hero, -4.7f);
                float x = motor.Position.x;
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(x - motor.Position.x, 2.2f * Time.fixedDeltaTime), "Chase outside casting range");
                for (int i = 0; i < 30 && ai.State == EnemyState.Chase; i++) yield return tick;
                float gap = Vector2.Distance(hp.Position, Player.Position);
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 1 && gap > 3.94f && gap <= 4,
                    "Natural attack at casting range");
                for (int i = 0; i < 40 && runner.Stage == Stage.Windup; i++) yield return tick;
                Check(runner.Stage == Stage.Active && runner.ActiveProjectileCount == 1 && Life == 100, "Live release without melee damage");
                for (int i = 0; i < 48 && Life == 100; i++) yield return tick;
                Check(Life == 83 && runner.SuccessfulHitCount == 1 && runner.ActiveProjectileCount == 0
                    && runner.CooldownRemaining > 0, $"Live impact after Recovery, Player 100 -> {Life}");

                Reset();
                StartCast();
                runner.Advance(.649f, Player);
                Check(runner.Stage == Stage.Windup && Near(runner.StageProgress, .649f / .65f) && Life == 100, "0.65 s telegraph");
                runner.Advance(.12f, Player);
                Check(runner.Stage == Stage.Active && Near(runner.StageProgress, .119f / .12f) && Life == 100, "0.12 s release window");
                runner.Advance(.55f, Player);
                Check(runner.Stage == Stage.Recovery && Near(runner.StageProgress, .549f / .55f)
                    && runner.CooldownRemaining == 0, "0.55 s recovery before cooldown");
                runner.Advance(.002f, Player);
                Check(Near(runner.CooldownRemaining, 1.999f) && !runner.TryStart(profile.BasicAttack)
                    && runner.ActiveProjectileCount == 1, "Cooldown keeps released orb alive");

                Reset();
                Place(ai, 2.5f);
                Place(hero, -1f);
                yield return tick;
                for (int i = 0; i < 40 && !runner.LatestProjectile; i++) yield return tick;
                var dodge = runner.LatestProjectile;
                if (!dodge) throw new InvalidOperationException("Missing live shot");
                hero.SetHeldMove(-1);
                for (int i = 0; i < 80 && dodge && dodge.IsAlive; i++) yield return tick;
                Check(Life == 100 && Player.Position.x < -4 && runner.ActiveProjectileCount == 0
                    && runner.SuccessfulHitCount == 0, "Player outruns orb, HP 100");

                Reset(1.78f);
                hero.SetHeldMove(1);
                hero.Tick(.02f);
                yield return tick;
                yield return tick;
                Check(ai.State == EnemyState.Retreat && ai.RetreatCount == 1, "Approach triggers retreat");
                Reset(1.5f);
                for (int i = 0; i < 24; i++) yield return tick;
                Check(Near(motor.Position.x, .99f, .01f) && ai.RetreatCooldownRemaining > 2.4f,
                    "Retreat displacement and cooldown");
                Place(hero, motor.Position.x - 1.2f);
                yield return tick;
                Check(ai.State == EnemyState.Attack && ai.RetreatCount == 1, "Close range during cooldown resumes casting");
                Reset();
                float wall = motor.ClampX(100);
                Place(ai, wall);
                Place(hero, wall - 1.4f);
                yield return tick;
                Check(wall < 10 && Near(motor.Position.x, wall) && ai.State == EnemyState.Attack
                    && ai.RetreatCooldownRemaining > 0, "No retreat loop against wall");

                Reset(1.25f, true);
                hero.RequestLightAttack();
                hero.Tick(0);
                hero.Tick(.13f);
                Check(ai.State == EnemyState.Block && ai.SuccessfulBlocks == 1 && hp.CurrentHealth == 154, "Real light blocked for 6");
                for (int i = 0; i < 22; i++) yield return tick;
                Check(ai.CounterattackCount == 0 && ai.BlockCooldownRemaining > 0 && runner.ReleasedProjectileCount == 0,
                    "No spell counterattack");

                Reset(2.3f);
                hero.SetHeldMove(1);
                for (int i = 0; i < 16 && Player.Position.x < -1.25f; i++) yield return tick;
                hero.SetHeldMove(0);
                hero.RequestLightAttack();
                for (int i = 0; i < 26; i++) yield return tick;
                Check(hp.CurrentHealth == 145 && hero.SuccessfulHits == 1, "Player closes in and damages caster during windup");
                // Re-establish contact after knockback and refill Blight to isolate the kill path.
                ai.AssignTarget(null);
                // The first close-range orb can put the real Player in Hurt. Wait for input eligibility.
                for (int wait = 0; wait < 20 && hero.State == PlayerState.Hurt; wait++) yield return tick;
                if (hero.State == PlayerState.Hurt) throw new InvalidOperationException("Player did not recover after impact");
                for (int i = 0; i < 3; i++)
                {
                    Place(hero, motor.Position.x - 1.2f);
                    hero.AddBlight(1);
                    hero.RequestDarkStrike();
                    yield return tick;
                    for (int j = 0; j < 55 && hero.State == PlayerState.Attack; j++) yield return tick;
                    if (hero.SuccessfulHits != i + 2 || hp.CurrentHealth != Mathf.Max(0, 145 - (i + 1) * 52))
                        throw new InvalidOperationException($"Dark Strike {i + 1} failed: {hp.CurrentHealth} HP, {hero.State}");
                }
                ai.AssignTarget(Player);
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && hero.SuccessfulHits == 4, "Player kills Witch");
                box.ResetScenario();
                Check(Life == 100 && hp.CurrentHealth == 160 && ai.State == EnemyState.Patrol && hero.SuccessfulHits == 0
                    && runner.IsReady && runner.ReleasedProjectileCount == 0 && runner.ActiveProjectileCount == 0
                    && hp.Position == motor.SpawnPosition && Player.Position == hero.GetComponent<PlayerMotor2D>().SpawnPosition,
                    "Scenario restores both fighters and counters");
            }
        }
    }
}