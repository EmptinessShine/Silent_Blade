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
    public static partial class LordMalkarChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_LordMalkarTest.unity";
        private const string Key = "SilentBlade.LordMalkarChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Lord Malkar/";
        [MenuItem(Path + "Behavior")] public static void BehaviorOnly() => StartChecks("Behavior");
        [MenuItem(Path + "Boss Phase Foundation")] public static void FoundationOnly() => StartChecks("Foundation");
        [MenuItem(Path + "Phase 2 and Dark Flame Wave")] public static void FlameOnly() => StartChecks("Flame");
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
                throw new InvalidOperationException("Open the saved Scene_LordMalkarTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var guard = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || guard == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(guard) != "Assets/_Game/Prefabs/Enemies/LordMalkar.prefab")
                throw new InvalidOperationException("Expected the real Player and Lord Malkar prefab instances.");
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
                    Debug.LogError("Missing Lord Malkar.");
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
                    Debug.Log($"[Lord Malkar] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Lord Malkar] FAIL " + description);
            _passed++;
            Debug.Log("[Lord Malkar] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            string suite = SessionState.GetString(Key + ".suite", "All");
            SessionState.EraseString(Key + ".suite");
            foreach (var name in new[] { "Foundation", "Behavior", "Flame", "Visual", "Animation" })
            {
                if (suite != "All" && suite != name) continue;
                int start = _passed;
                arena.Reset();
                if (name == "Visual") arena.Visual();
                else
                {
                    var checks = name == "Behavior" ? arena.Behavior() : name == "Foundation" ? arena.Foundation() : name == "Flame" ? arena.Flame() : arena.Animation();
                    while (checks.MoveNext()) yield return checks.Current;
                }
                Debug.Log($"[Lord Malkar {name}] {_passed - start} checks passed.");
            }
        }

        private sealed partial class Arena
        {
            private readonly WaitForFixedUpdate tick = new WaitForFixedUpdate();
            private readonly PlayerSandbox box = Object.FindAnyObjectByType<PlayerSandbox>();
            private readonly PlayerController hero = Object.FindAnyObjectByType<PlayerController>();
            private readonly EnemyController ai = Object.FindAnyObjectByType<EnemyController>();
            private readonly BossPhaseController phases;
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
                phases = ai.GetComponent<BossPhaseController>();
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
                ai.AssignTarget(Player);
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

            private void Awaken() => hp.ReceiveHit(new HitInfo(hp.CurrentHealth - 89));

            public IEnumerator Foundation()
            {
                var first = ai.Behavior;
                var settings = phases.Profile;
                int up = 0, down = 0, globalEvents = 0;
                void Count(BossPhase phase)
                {
                    if (phase == BossPhase.Two) up++;
                    else down++;
                }
                void CountGlobal(int phase) => globalEvents++;
                phases.PhaseChanged += Count;
                SilentBlade.Core.CombatEvents.OnBossPhaseChanged += CountGlobal;
                var before = new[] { EditorJsonUtility.ToJson(settings), EditorJsonUtility.ToJson(first),
                    EditorJsonUtility.ToJson(settings.PhaseTwoBehavior), EditorJsonUtility.ToJson(hp.OpponentData) };

                Check(phases.Phase == BossPhase.One && hp.MaxHealth == 180 && hp.CurrentHealth == 180 &&
                    phases.TransitionCount == 0, "Full HP starts in Phase 1");
                hp.ReceiveHit(new HitInfo(89));
                Check(hp.CurrentHealth == 91 && phases.Phase == BossPhase.One, "91 HP stays in Phase 1");
                hp.ReceiveHit(new HitInfo(1));
                Check(hp.CurrentHealth == 90 && phases.Phase == BossPhase.One && up == 0, "Exactly 50% stays in Phase 1");
                hp.ReceiveHit(new HitInfo(1));
                Check(hp.CurrentHealth == 89 && phases.Phase == BossPhase.Two && up == 1 &&
                    ai.Behavior == settings.PhaseTwoBehavior, "89 HP immediately enters Phase 2");

                // Enemy has no heal API. Feed the existing health observer a simulated healing event.
                var changed = typeof(EnemyCombatant).GetField("HealthChanged",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                ((Action<int, int>)changed.GetValue(hp)).Invoke(150, 180);
                Check(phases.Phase == BossPhase.Two && up == 1, "Health increase alone does not revert Phase 2");
                for (int i = 0; i < 5; i++) { phases.enabled = false; phases.enabled = true; }
                hp.ReceiveHit(new HitInfo(3));
                Check(up == 1 && phases.TransitionCount == 1 && globalEvents == 0,
                    "Re-enable and later hits preserve single transition without production event");
                Reset();
                Check(down == 1 && hp.CurrentHealth == 180 && phases.Phase == BossPhase.One && ai.Behavior == first,
                    "Reset emits one return to Phase 1 and restores original profile");
                hp.ReceiveHit(new HitInfo(180));
                hp.ReceiveHit(new HitInfo(1));
                Check(up == 1 && phases.Phase == BossPhase.One && phases.TransitionCount == 0 &&
                    ai.State == EnemyState.Dead && !runner.TryStart(first.BasicAttack),
                    "Lethal and post-KO hits cannot awaken or attack");
                for (int i = 0; i < 6; i++) { Reset(); Awaken(); }
                Check(phases.TransitionCount == 1 && up == 7 && down == 6, "Six exact awaken/reset cycles");
                Reset();
                phases.enabled = false;
                Awaken();
                phases.enabled = true;
                Check(up == 8 && phases.TransitionCount == 1 && globalEvents == 0,
                    "Phase tracks health while observer is disabled");
                var listeners = ((Action<int, int>)changed.GetValue(hp)).GetInvocationList();
                int subscriptions = 0;
                foreach (var listener in listeners) if (ReferenceEquals(listener.Target, phases)) subscriptions++;
                Check(subscriptions == 1, "Exactly one phase health subscription");

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/LordMalkar.prefab");
                var another = Object.Instantiate(prefab, new Vector3(20, 0, 0), Quaternion.identity);
                var otherPhase = another.GetComponent<BossPhaseController>();
                Check(otherPhase.Profile == settings && otherPhase.Phase == BossPhase.One && otherPhase.TransitionCount == 0
                    && phases.Phase == BossPhase.Two, "Shared profile, independent boss instances");
                another.SetActive(false);
                Object.Destroy(another);

                var regularPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/FallenRoyalGuard.prefab");
                var regular = Object.Instantiate(regularPrefab, new Vector3(20, 0, 0), Quaternion.identity);
                var regularAI = regular.GetComponent<EnemyController>();
                var normal = regularAI.Behavior;
                regular.GetComponent<EnemyCombatant>().ReceiveHit(new HitInfo(120));
                Check(!regular.GetComponent<BossPhaseController>() && regularAI.Behavior == normal,
                    "Regular enemy keeps behavior under half health");
                regular.SetActive(false);
                Object.Destroy(regular);

                foreach (float elapsed in new[] { .1f, .59f, .79f })
                {
                    Reset();
                    StartSwing();
                    runner.Advance(elapsed, Player);
                    var stage = runner.Stage;
                    float progress = runner.StageProgress;
                    Awaken();
                    Check(phases.Phase == BossPhase.Two && runner.Stage == stage &&
                        runner.CurrentAttackDefinition == first.BasicAttack && runner.StageProgress == progress && !runner.IsSpecial,
                        $"Transition in {stage} preserves committed attack and progress");
                    runner.Advance(1.19f - elapsed + .001f, Player);
                    Check(Life == 82 && runner.SuccessfulHitCount == 1 && runner.CompletedSequenceCount == 1
                        && Near(runner.CooldownRemaining, 1.699f) && runner.ReleasedProjectileCount == 0,
                        $"Transition in {stage} preserves damage, duration, delivery and original cooldown");
                }
                Check(EditorJsonUtility.ToJson(settings) == before[0] && EditorJsonUtility.ToJson(first) == before[1] &&
                    EditorJsonUtility.ToJson(settings.PhaseTwoBehavior) == before[2] &&
                    EditorJsonUtility.ToJson(hp.OpponentData) == before[3], "Runtime leaves all shared data assets unchanged");
                phases.PhaseChanged -= Count;
                SilentBlade.Core.CombatEvents.OnBossPhaseChanged -= CountGlobal;
                yield break;
            }

            public IEnumerator Behavior()
            {
                var data = hp.OpponentData;
                var profile = ai.Behavior;
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_04.asset")
                    && data.id == 3 && hp.CurrentHealth == 180 && hp.MaxHealth == 180 && data.baseDamage == 18
                    && Near(data.blockChance, 0.30f), "Opponent_04 stats and initial health");
                Check(Near(profile.ChaseSpeed(data), 2.6f) && Near(profile.AttackRange(data), 1.8f)
                    && Near(data.patrolDistance, 2.5f) && Near(profile.PatrolSpeedMultiplier, 0.40f)
                    && Near(profile.DetectionRange, 3.8f) && Near(profile.TargetLossRange, 4.8f), "Movement and tracking settings");
                Check(Near(profile.BlockDuration, .5f) && Near(profile.BlockCooldown, 1.8f)
                    && Near(profile.BlockDamageReduction, .6f) && Near(profile.CounterattackChance, .45f)
                    && Near(profile.BlockReactionRange(data), 2) && !profile.RetreatAfterCombo && Near(profile.RetreatTriggerDistance, .65f)
                    && Near(profile.RetreatDuration, .35f) && Near(profile.RetreatSpeedMultiplier, .8f)
                    && Near(profile.RetreatCooldown, 3), "Defensive tactics");
                Reset(5.1f);
                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(motor.Position.x, 1.04f * Time.fixedDeltaTime), "Patrol step");
                Place(hero, -2.7f);
                float x = motor.Position.x;
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(x - motor.Position.x, 2.6f * Time.fixedDeltaTime), "Chase speed");
                for (int i = 0; i < 40 && ai.State == EnemyState.Chase; i++) yield return tick;
                float gap = Vector2.Distance(hp.Position, Player.Position);
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 1 && gap > 1.74f && gap <= 1.8f,
                    "Natural single attack at melee range");

                Reset();
                StartSwing();
                runner.Advance(.549f, Player);
                Check(Life == 100 && runner.Stage == Stage.Windup && Near(runner.StageProgress, .549f / .55f),
                    "Phase 1 windup does not deal damage");
                runner.Advance(.002f, Player);
                runner.Advance(.138f, Player);
                Check(runner.Stage == Stage.Active && Life == 82 && runner.SuccessfulHitCount == 1
                    && runner.ReleasedProjectileCount == 0, "Single Phase 1 Active contact");
                runner.Advance(.5f, Player);
                Check(runner.Stage == Stage.Recovery && Life == 82 && runner.CooldownRemaining == 0,
                    "Recovery is damage-free and precedes cooldown");
                runner.Advance(.002f, Player);
                Check(runner.Stage == Stage.None && Near(runner.CooldownRemaining, 1.699f),
                    "Phase 1 cooldown starts at the end of Recovery");
                Reset();
                hero.SetHeldBlock(true);
                hero.Tick(.02f);
                StartSwing();
                runner.Advance(.56f, Player);
                Check(Life == 95 && hero.SuccessfulBlocks == 1, "Real Hero frontal block rounds 18 to 5 damage");
                Reset(1.75f);
                yield return tick;
                hero.SetHeldMove(-1);
                for (int i = 0; i < 40 && runner.Stage != Stage.Recovery; i++) yield return tick;
                Check(Life == 100 && runner.Stage == Stage.Recovery && Player.Position.x < -1.8f,
                    "Hero walks out of melee range during the telegraph");

                Reset();
                int rolls = 0;
                ai.SetTacticalRandomSource(() => ++rolls == 1 ? .29f : .44f);
                if (!ai.NotifyIncomingAttack(Player, 1)) throw new InvalidOperationException("Expected eligible block");
                var blocked = hp.ReceiveHit(new HitInfo(15, Player));
                for (int i = 0; i < 32 && ai.State == EnemyState.Block; i++) yield return tick;
                Check(blocked.WasBlocked && blocked.DamageApplied == 6 && rolls == 2 && ai.SuccessfulBlocks == 1
                    && ai.CounterattackCount == 1 && runner.AttackCount == 1 && runner.Stage == Stage.Windup,
                    "Deterministic block and single counter");
                box.ResetScenario();
                Check(runner.IsReady && runner.AttackCount == 0 && ai.BlockCooldownRemaining == 0 && ai.SuccessfulBlocks == 0
                    && ai.CounterattackCount == 0 && hp.CurrentHealth == 180, "Reset interrupts counter and clears tactics");
                Reset(.5f);
                yield return tick;
                Check(ai.State == EnemyState.Retreat && motor.Position.x > 0 && ai.RetreatCount == 1, "Emergency retreat");
                for (int i = 0; i < 18; i++) yield return tick;
                Check(ai.RetreatCooldownRemaining > 2.9f && Near(motor.Position.x, .728f, .01f), "Retreat distance and cooldown");
                Reset();
                float wall = motor.ClampX(100);
                Place(ai, wall - .01f);
                Place(hero, wall - .5f);
                yield return tick;
                Check(wall < 10 && Near(motor.Position.x, wall), "Right wall stops retreat");
                Reset();
                yield return tick;
                hp.ReceiveHit(new HitInfo(180, Player));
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
                    for (int j = 0; j < 35 && hero.State == PlayerState.Hurt; j++) yield return tick;
                    Place(hero, motor.Position.x - 1.05f);
                    hero.AddBlight(1);
                    hero.RequestDarkStrike();
                    yield return tick;
                    for (int j = 0; j < 55 && hero.State == PlayerState.Attack; j++) yield return tick;
                    if (i == 0) Check(hp.CurrentHealth == 128 && phases.Phase == BossPhase.One, "First real Dark Strike deals 52");
                    if (i == 1) Check(hp.CurrentHealth == 76 && phases.Phase == BossPhase.Two &&
                        phases.TransitionCount == 1, "Second real Dark Strike awakens the boss");
                }
                ai.AssignTarget(Player);
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && hero.SuccessfulHits == 4, "Player kills Lord Malkar");
                box.ResetScenario();
                Check(phases.Phase == BossPhase.One && phases.TransitionCount == 0 &&
                    Life == 100 && hp.CurrentHealth == 180 && ai.State == EnemyState.Patrol && hero.SuccessfulHits == 0
                    && runner.IsReady && ai.RetreatCount == 0 && ai.CounterattackCount == 0 && ai.SuccessfulHitCount == 0
                    && hp.Position == motor.SpawnPosition && Player.Position == hero.GetComponent<PlayerMotor2D>().SpawnPosition,
                    "Scenario restores health, states, positions and counters");
            }
            private IEnumerator StartWave(float distance = 3.6f, int direction = -1, bool block = false)
            {
                Reset();
                Place(hero, direction * distance);
                motor.Face(direction);
                hero.GetComponent<PlayerMotor2D>().Face(-direction);
                hero.SetHeldBlock(block);
                Awaken();
                yield return tick;
                if (!runner.IsSpecial || runner.Stage != Stage.Windup)
                    throw new InvalidOperationException($"Expected special at {distance}, found {runner.Stage}");
            }

            private EnemyProjectile ReleaseWave()
            {
                float remaining = runner.CurrentAttackDefinition.WindupSeconds * (1f - runner.StageProgress);
                runner.Advance(remaining + .01f, Player);
                var wave = runner.LatestProjectile;
                if (!wave) throw new InvalidOperationException("Expected one released projectile.");
                return wave;
            }

            public IEnumerator Flame()
            {
                Reset(3.6f);
                for (int i = 0; i < 6; i++) yield return tick;
                Check(ai.State == EnemyState.Chase && !runner.IsSpecial && runner.Stage == Stage.None &&
                    runner.ReleasedProjectileCount == 0, "Phase 1 pursues through the future special range");

                var selection = StartWave();
                while (selection.MoveNext()) yield return selection.Current;
                var profile = ai.Behavior;
                var waveAttack = phases.Profile.SpecialAttack;
                Check(Near(profile.ChaseSpeed(hp.OpponentData), 3.4f) &&
                    Near(profile.AttackRange(hp.OpponentData), 1.8f) && Near(profile.AttackCooldown(hp.OpponentData), 1.2f) &&
                    Near(profile.BasicAttack.WindupSeconds, .40f) && Near(profile.BasicAttack.ActiveSeconds, .14f)
                    && Near(profile.BasicAttack.RecoverySeconds, .40f) && runner.CurrentAttackDefinition == waveAttack,
                    "Phase 2 effective pursuit and melee tuning with separate special");

                runner.Advance(.75f, Player);
                Check(Life == 100 && runner.Stage == Stage.Windup && runner.ReleasedProjectileCount == 0,
                    "No damage or release before Active");
                var wave = ReleaseWave();
                Check(Life == 100 && runner.Stage == Stage.Active && runner.ReleasedProjectileCount == 1 &&
                    wave.Owner == hp && wave.FacingDirection == -1 && Near(wave.Speed, 4) && wave.Damage == 18 &&
                    Near(wave.Position.x, hp.Position.x - 1.02f) && Near(wave.Position.y, hp.Position.y + 1.13f),
                    "Exactly one Active release, correct spawn and no instant melee damage");
                runner.Advance(.01f, Player);
                runner.Advance(.12f, Player);
                Check(runner.Stage == Stage.Recovery && runner.ReleasedProjectileCount == 1 &&
                    runner.ActiveProjectileCount == 1 && runner.SpecialCooldownRemaining == 0 && Life == 100,
                    "Recovery preserves flight and does not spawn or start its cooldown twice");
                float spawn = wave.Position.x;
                wave.Step(.10f);
                Check(wave.IsAlive && Near(wave.Position.x, spawn - .4f) && Life == 100, "Straight horizontal travel at four units per second");
                wave.Step(.9f);
                wave.Step(.9f);
                Check(!wave.IsAlive && Life == 82 && runner.SuccessfulHitCount == 1 &&
                    runner.ActiveProjectileCount == 0, "Swept contact damages Hero once and despawns wave");
                runner.Advance(.6f, Player);
                Check(runner.Stage == Stage.None && runner.IsReady && !runner.IsSpecialReady &&
                    runner.SpecialCooldownRemaining > 3.8f && runner.CooldownRemaining == 0f,
                    "Special recovery starts independent four-second cooldown");
                Place(hero, -1.4f);
                float specialRemaining = runner.SpecialCooldownRemaining;
                StartSwing();
                runner.Advance(.941f, Player);
                Check(Life == 64 && runner.SuccessfulHitCount == 2 && Near(runner.CooldownRemaining, 1.199f) &&
                    Near(runner.SpecialCooldownRemaining, specialRemaining - .941f) && runner.ReleasedProjectileCount == 1,
                    "Phase 2 melee remains usable and spends time on both clocks independently");

                foreach (int direction in new[] { -1, 1 })
                {
                    selection = StartWave(3.6f, direction, true);
                    while (selection.MoveNext()) yield return selection.Current;
                    wave = ReleaseWave();
                    Check(wave.FacingDirection == direction && wave.GetComponent<SpriteRenderer>().flipX == (direction < 0),
                        $"Spawn and sprite face target side {direction}");
                    wave.Step(1);
                    Check(Life == 95 && hero.SuccessfulBlocks == 1 && runner.SuccessfulHitCount == 1 &&
                        runner.ActiveProjectileCount == 0, $"Real Hero blocks incoming wave on side {direction}");
                }

                selection = StartWave(4.9f);
                while (selection.MoveNext()) yield return selection.Current;
                wave = ReleaseWave();
                hero.SetHeldMove(-1);
                for (int i = 0; i < 17 && wave && wave.IsAlive; i++) yield return tick;
                Check((!wave || !wave.IsAlive) && Life == 100 && Player.Position.x < -5.25f &&
                    runner.ActiveProjectileCount == 0, "Hero backsteps out of tracking and the wave is cleared");
                hero.SetHeldMove(0);

                Reset(5.15f);
                Awaken();
                yield return tick;
                Check(ai.State == EnemyState.Patrol && runner.ReleasedProjectileCount == 0,
                    "Outside acquisition and special range, no wave selected");

                Reset(2.4f);
                Awaken();
                Place(hero, -1.4f);
                hero.RequestLightAttack();
                ai.SetTacticalRandomSource(() => 0f);
                hero.Tick(0);
                Check(ai.State == EnemyState.Block, "Real Phase 2 telegraph can trigger a block");
                for (int i = 0; i < 33 && ai.State == EnemyState.Block; i++) yield return tick;
                Check(ai.CounterattackCount == 1 && ai.SuccessfulBlocks == 1 && hp.CurrentHealth == 83 &&
                    runner.AttackCount == 1 && !runner.IsSpecial && runner.CurrentAttackDefinition == ai.Behavior.BasicAttack,
                    "Phase 2 counter is a single sword attack and preserves block damage");

                selection = StartWave();
                while (selection.MoveNext()) yield return selection.Current;
                hp.ReceiveHit(new HitInfo(180));
                runner.Advance(3f, Player);
                Check(ai.State == EnemyState.Dead && runner.Stage == Stage.None &&
                    runner.ReleasedProjectileCount == 0 && Life == 100, "Death before special Active prevents release");

                selection = StartWave();
                while (selection.MoveNext()) yield return selection.Current;
                wave = ReleaseWave();
                hp.ReceiveHit(new HitInfo(180));
                wave.Step(2f);
                Check(!wave.IsAlive && Life == 100 && runner.ActiveProjectileCount == 0, "Death cleans up a wave already in flight");

                selection = StartWave();
                while (selection.MoveNext()) yield return selection.Current;
                wave = ReleaseWave();
                Reset(5.1f);
                wave.Step(2f);
                Check(!wave.IsAlive && Life == 100 && hp.CurrentHealth == 180 && phases.Phase == BossPhase.One &&
                    runner.IsReady && runner.IsSpecialReady && phases.TransitionCount == 0 &&
                    runner.ReleasedProjectileCount == 0, "Reset clears flight, phase and both cooldowns");
                for (int i = 0; i < 20; i++) yield return tick;
                Check(Life == 100 && runner.ActiveProjectileCount == 0, "No delayed effects in the new round");

                selection = StartWave();
                while (selection.MoveNext()) yield return selection.Current;
                wave = ReleaseWave();
                ai.enabled = false;
                Check(!wave.IsAlive && runner.ActiveProjectileCount == 0, "Disabling controller clears owned waves");
                ai.enabled = true;

                selection = StartWave();
                while (selection.MoveNext()) yield return selection.Current;
                wave = ReleaseWave();
                ai.AssignTarget(null);
                Check(!wave.IsAlive && runner.ActiveProjectileCount == 0 && Life == 100,
                    "Unassign target aborts cast and cleans flight");

                box.ResetScenario();
                ai.AssignTarget(null);
                var additive = SceneManager.CreateScene("LordMalkarCleanup");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/LordMalkar.prefab");
                var clone = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(clone, additive);
                Place(clone.transform, 1.2f);
                Place(hero, -2.5f);
                var cloneAI = clone.GetComponent<EnemyController>();
                var cloneRunner = clone.GetComponent<EnemyAttackRunner>();
                clone.GetComponent<EnemyCombatant>().ReceiveHit(new HitInfo(91));
                cloneAI.AssignTarget(Player);
                yield return tick;
                cloneRunner.Advance(.81f, Player);
                wave = cloneRunner.LatestProjectile;
                Check(wave && wave.gameObject.scene == additive, "Projectile belongs to caster scene");
                yield return SceneManager.UnloadSceneAsync(additive);
                Check(!wave && !clone && Life == 100, "Scene unload destroys owned projectile");
                ai.AssignTarget(Player);
            }

        }
    }
}
