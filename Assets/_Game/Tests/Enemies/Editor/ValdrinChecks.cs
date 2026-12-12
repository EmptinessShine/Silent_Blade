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
    public static partial class ValdrinChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_ValdrinTest.unity";
        private const string Key = "SilentBlade.ValdrinChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Valdrin/";
        [MenuItem(Path + "Behavior")] public static void BehaviorOnly() => StartChecks("Behavior");
        [MenuItem(Path + "Boss Phase Foundation")] public static void FoundationOnly() => StartChecks("Foundation");
        [MenuItem(Path + "Combo and Defense")] public static void ComboOnly() => StartChecks("Combo");
        [MenuItem(Path + "Shadow Dash Foundation")] public static void DashOnly() => StartChecks("Dash");
        [MenuItem(Path + "Shadow Dash Integration")] public static void IntegrationOnly() => StartChecks("Integration");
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
                throw new InvalidOperationException("Open the saved Scene_ValdrinTest first.");
            // Prefab links are available in Edit Mode before Unity starts the scene.
            var hero = Object.FindAnyObjectByType<PlayerController>();
            var guard = Object.FindAnyObjectByType<EnemyController>();
            if (hero == null || guard == null ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(hero) != "Assets/_Game/Prefabs/Player/Player.prefab" ||
                PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(guard) != "Assets/_Game/Prefabs/Enemies/Valdrin.prefab")
                throw new InvalidOperationException("Expected the real Player and Valdrin prefab instances.");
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
                    Debug.LogError("Missing Valdrin.");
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
                    Debug.Log($"[Valdrin] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Valdrin] FAIL " + description);
            _passed++;
            Debug.Log("[Valdrin] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            string suite = SessionState.GetString(Key + ".suite", "All");
            SessionState.EraseString(Key + ".suite");
            foreach (var name in new[] { "Foundation", "Behavior", "Combo", "Dash", "Integration", "Visual", "Animation" })
            {
                if (suite != "All" && suite != name) continue;
                int start = _passed;
                arena.Reset();
                if (name == "Visual") arena.Visual();
                else
                {
                    var checks = name == "Behavior" ? arena.Behavior() : name == "Foundation" ? arena.Foundation() : name == "Combo" ? arena.Combo() : name == "Dash" ? arena.Dash()
                        : name == "Integration" ? arena.Integration() : arena.Animation();
                    while (checks.MoveNext()) yield return checks.Current;
                }
                Debug.Log($"[Valdrin {name}] {_passed - start} checks passed.");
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
            private PlayerMotor2D PlayerMotor => hero.GetComponent<PlayerMotor2D>();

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

            private void Awaken() => hp.ReceiveHit(new HitInfo(hp.CurrentHealth - 119));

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

                Check(phases.Phase == BossPhase.One && hp.MaxHealth == 240 && hp.CurrentHealth == 240 &&
                    phases.TransitionCount == 0, "Full HP starts in Phase 1");
                hp.ReceiveHit(new HitInfo(119));
                Check(hp.CurrentHealth == 121 && phases.Phase == BossPhase.One, "121 HP stays in Phase 1");
                hp.ReceiveHit(new HitInfo(1));
                Check(hp.CurrentHealth == 120 && phases.Phase == BossPhase.One && up == 0, "Exactly 50% stays in Phase 1");
                hp.ReceiveHit(new HitInfo(1));
                Check(hp.CurrentHealth == 119 && phases.Phase == BossPhase.Two && up == 1 &&
                    ai.Behavior == settings.PhaseTwoBehavior, "119 HP immediately enters Phase 2");

                // Enemy has no heal API. Feed the existing health observer a simulated healing event.
                var changed = typeof(EnemyCombatant).GetField("HealthChanged",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                ((Action<int, int>)changed.GetValue(hp)).Invoke(170, 240);
                Check(phases.Phase == BossPhase.Two && up == 1, "Health increase alone does not revert Phase 2");
                for (int i = 0; i < 5; i++) { phases.enabled = false; phases.enabled = true; }
                hp.ReceiveHit(new HitInfo(3));
                Check(up == 1 && phases.TransitionCount == 1 && globalEvents == 0,
                    "Re-enable and later hits preserve single transition without production event");
                Reset();
                Check(down == 1 && hp.CurrentHealth == 240 && phases.Phase == BossPhase.One && ai.Behavior == first,
                    "Reset emits one return to Phase 1 and restores original profile");
                hp.ReceiveHit(new HitInfo(240));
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

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/Valdrin.prefab");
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

                foreach (float elapsed in new[] { .1f, .32f, .48f })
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
                    runner.Advance(1.16f - elapsed + .001f, Player);
                    Check(Life == 56 && runner.SuccessfulHitCount == 2 && runner.CompletedSequenceCount == 1
                        && Near(runner.CooldownRemaining, 1.349f) && runner.ReleasedProjectileCount == 0,
                        $"Transition in {stage} preserves damage, duration, delivery and original cooldown");
                }
                var malkar = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Game/Prefabs/Enemies/LordMalkar.prefab"), new Vector3(20, 0, 0), Quaternion.identity);
                var malkarHP = malkar.GetComponent<EnemyCombatant>();
                var malkarPhase = malkar.GetComponent<BossPhaseController>();
                malkarHP.ReceiveHit(new HitInfo(90));
                bool equal = malkarHP.CurrentHealth == 90 && malkarPhase.Phase == BossPhase.One;
                malkarHP.ReceiveHit(new HitInfo(1));
                Check(equal && malkarPhase.Phase == BossPhase.Two && malkarPhase.TransitionCount == 1 &&
                    malkarPhase.Profile.SpecialAttack.Delivery == AttackDelivery.Projectile, "Malkar threshold and projectile special preserved");
                malkar.SetActive(false);
                Object.Destroy(malkar);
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
                Check(data == AssetDatabase.LoadAssetAtPath<OpponentData>("Assets/_Game/Data/Opponents/Opponent_08.asset") &&
                    data.id == 7 && hp.MaxHealth == 240 && hp.CurrentHealth == 240 && Life == 100 &&
                    data.baseDamage == 22 && Near(data.blockChance, .35f), "Opponent_08 and real Hero initial stats");
                Check(Near(profile.ChaseSpeed(data), 4) && Near(data.patrolDistance, 2.5f) &&
                    Near(profile.PatrolSpeedMultiplier, .4f) && Near(profile.DetectionRange, 4.2f) &&
                    Near(profile.TargetLossRange, 5.2f), "Phase 1 movement profile");
                Check(Near(profile.AttackRange(data), 1.65f) && Near(profile.AttackCooldown(data), 1.35f) &&
                    Near(profile.BlockDuration, .4f) && Near(profile.BlockDamageReduction, .6f) &&
                    Near(profile.BlockCooldown, 1.5f) && Near(profile.BlockReactionRange(data), 1.9f) &&
                    Near(profile.CounterattackChance, .55f) && Near(profile.RetreatTriggerDistance, .65f) &&
                    Near(profile.RetreatDuration, .3f) && Near(profile.RetreatCooldown, 2.5f), "Phase 1 melee and tactics");
                Reset(5.45f);
                yield return tick;
                Check(ai.State == EnemyState.Patrol && Near(motor.Position.x, 1.6f * Time.fixedDeltaTime), "Patrol actual speed");
                Place(hero, -3.5f);
                float x = motor.Position.x;
                yield return tick;
                Check(ai.State == EnemyState.Chase && Near(x - motor.Position.x, 4f * Time.fixedDeltaTime),
                    "Phase 1 approaches at four units per second");
                Check(runner.RepositionCount == 0 && !runner.IsSpecial, "Phase 1 cannot select Shadow Dash");
                for (int i = 0; i < 60 && runner.Stage == Stage.None; i++) yield return tick;
                float gap = Vector2.Distance(Player.Position, hp.Position);
                Check(runner.Stage == Stage.Windup && runner.AttackCount == 2 && gap <= 1.65f && gap > 1.59f,
                    "Natural Phase 1 combo within melee range");

                Reset(4.9f);
                Awaken();
                profile = ai.Behavior;
                x = motor.Position.x;
                // Enter tracking inside the wider Phase 2 acquisition range, then move outside special range.
                Place(hero, -4.4f);
                yield return tick;
                runner.Advance(.001f, null);
                yield return tick;
                Place(hero, -4.9f);
                yield return tick;
                Check(ai.State == EnemyState.Chase && runner.Stage == Stage.None &&
                    Near(x - motor.Position.x, 4.8f * Time.fixedDeltaTime), "Phase 2 chases at 4.8 while special is cooling");
                Check(Near(profile.AttackCooldown(data), 1.05f) && Near(profile.AttackRange(data), 1.65f) &&
                    Near(profile.BasicAttack.WindupSeconds, .24f) && Near(profile.BasicAttack.ActiveSeconds, .10f) &&
                    Near(profile.BasicAttack.RecoverySeconds, .10f) && Near(profile.FollowUpAttacks[0].WindupSeconds, .18f) &&
                    Near(profile.FollowUpAttacks[0].ActiveSeconds, .10f) &&
                    Near(profile.FollowUpAttacks[0].RecoverySeconds, .28f), "Phase 2 combo timing and range");

                Reset(.5f);
                yield return tick;
                Check(ai.State == EnemyState.Retreat && ai.RetreatCount == 1 && motor.Position.x > 0, "Close-range retreat steps away");
                for (int i = 0; i < 16; i++) yield return tick;
                Check(ai.RetreatCooldownRemaining > 2.4f && Near(motor.Position.x, .96f, .011f),
                    "Retreat distance and cooldown");

                Reset();
                ai.AssignTarget(null);
                for (int strike = 1; strike <= 5; strike++)
                {
                    for (int i = 0; i < 40 && hero.State == PlayerState.Hurt; i++) yield return tick;
                    Place(hero, hp.Position.x - 1.05f);
                    hero.AddBlight(1);
                    hero.RequestDarkStrike();
                    yield return tick;
                    for (int i = 0; i < 60 && hero.State == PlayerState.Attack; i++) yield return tick;
                    if (strike == 2)
                        Check(hp.CurrentHealth == 136 && phases.Phase == BossPhase.One, "Two real Dark Strikes keep Phase 1 at 136 HP");
                    if (strike == 3)
                        Check(hp.CurrentHealth == 84 && phases.Phase == BossPhase.Two && phases.TransitionCount == 1,
                            "Third real Dark Strike awakens Valdrin");
                }
                Check(hp.CurrentHealth == 0 && ai.State == EnemyState.Dead && hero.SuccessfulHits == 5,
                    "Five real Dark Strikes defeat Valdrin");
                box.ResetScenario();
                ai.AssignTarget(Player);
                Check(Life == 100 && hp.CurrentHealth == 240 && phases.Phase == BossPhase.One &&
                    phases.TransitionCount == 0 && runner.IsReady && runner.IsSpecialReady &&
                    hp.Position == motor.SpawnPosition && Player.Position == PlayerMotor.SpawnPosition &&
                    ai.SuccessfulBlocks == 0 && ai.CounterattackCount == 0 && runner.RepositionCount == 0,
                    "Scenario restores health, positions, counters, phase and cooldowns");
            }

            public IEnumerator Combo()
            {
                var first = ai.Behavior.BasicAttack;
                var second = ai.Behavior.FollowUpAttacks[0];
                Check(Near(first.WindupSeconds, .30f) && Near(first.ActiveSeconds, .10f) && Near(first.RecoverySeconds, .12f) &&
                    Near(second.WindupSeconds, .22f) && Near(second.ActiveSeconds, .10f) && Near(second.RecoverySeconds, .32f),
                    "Configured two independent attack windows");
                StartSwing();
                int contacts = 0;
                bool activeOnly = true;
                void Record(HitResult hit) { contacts++; activeOnly &= runner.Stage == Stage.Active; }
                Player.Damaged += Record;
                runner.Advance(.299f, Player);
                Check(Life == 100 && runner.Stage == Stage.Windup && runner.CurrentAttackIndex == 0, "First windup is damage-free");
                runner.Advance(.092f, Player);
                Check(Life == 78 && contacts == 1 && runner.Stage == Stage.Active, "First contact deals 22 once");
                runner.Advance(.128f, Player);
                Check(Life == 78 && contacts == 1 && runner.Stage == Stage.Recovery && runner.CurrentAttackIndex == 0,
                    "First Recovery grants no extra hit");
                runner.Advance(.220f, Player);
                Check(Life == 78 && runner.CurrentAttackIndex == 1 && runner.Stage == Stage.Windup,
                    "Second windup remains readable and damage-free");
                runner.Advance(.05f, Player);
                Check(Life == 56 && contacts == 2 && activeOnly && runner.Stage == Stage.Active, "Both clean hits deal 44 total");
                runner.Advance(.372f, Player);
                Player.Damaged -= Record;
                Check(contacts == 2 && runner.CompletedSequenceCount == 1 && Near(runner.CooldownRemaining, 1.349f),
                    "Cooldown starts after final Recovery");

                Reset();
                hero.SetHeldBlock(true);
                hero.Tick(0);
                StartSwing();
                runner.Advance(1.161f, Player);
                Check(Life == 86 && hero.SuccessfulBlocks == 2 && runner.SuccessfulHitCount == 2,
                    "Real Hero blocks both hits; each rounds to seven damage");

                Reset();
                StartSwing();
                runner.Advance(.31f, Player);
                Place(hero, -2.3f);
                runner.Advance(.86f, Player);
                Check(Life == 78 && runner.SuccessfulHitCount == 1, "Second element misses after Hero leaves melee range");
                Reset();
                StartSwing();
                Place(hero, -2.3f);
                runner.Advance(1.17f, Player);
                Check(Life == 100 && runner.SuccessfulHitCount == 0, "Missing first does not grant second contact");
                Reset();
                StartSwing();
                Place(hero, 1.4f);
                runner.Advance(1.17f, Player);
                Check(Life == 100 && motor.FacingDirection == -1 && runner.SuccessfulHitCount == 0,
                    "Both committed elements miss a target behind Valdrin");

                Reset();
                yield return tick;
                hero.SetHeldMove(-1);
                for (int i = 0; i < 46 && runner.CurrentAttackIndex != 1; i++) yield return tick;
                Check(Life == 100 && Player.Position.x < -1.75f, "Real Hero can walk out on first telegraph");

                Reset();
                for (int i = 0; i < 38 && Life == 100; i++) yield return tick;
                bool firstLanded = Life == 78 && runner.CurrentAttackIndex == 0;
                hero.SetHeldMove(-1);
                for (int i = 0; i < 45 && runner.Stage != Stage.None; i++) yield return tick;
                Check(firstLanded && Life == 78 && runner.SuccessfulHitCount == 1 && Player.Position.x < -1.8f,
                    "Real Hero recovers after first hit and walks out of the second");

                Reset(1.4f, true);
                int rolls = 0;
                ai.SetTacticalRandomSource(() => ++rolls == 1 ? .34f : .54f);
                hero.RequestLightAttack();
                hero.Tick(0);
                Check(ai.State == EnemyState.Block && rolls == 1 && !ai.NotifyIncomingAttack(Player, 1),
                    "Real frontal telegraph gets one defensive opportunity");
                for (int i = 0; i < 45 && ai.State == EnemyState.Block; i++) yield return tick;
                Check(hp.CurrentHealth == 234 && rolls == 2 && ai.SuccessfulBlocks == 1 && ai.CounterattackCount == 1 &&
                    runner.AttackCount == 1 && !runner.IsSpecial, "Block reduces damage and triggers one sword counter");
                runner.Advance(.521f, Player);
                Check(Life == 78 && runner.SuccessfulHitCount == 1 && runner.CompletedSequenceCount == 1 &&
                    ai.CounterattackCount == 1, "Counter ends without follow-up or Shadow Dash");

                Reset(1.4f, true);
                Check(ai.NotifyIncomingAttack(Player, 1), "Frontal defensive stance enters Block");
                Place(hero, 1.4f);
                var rear = hp.ReceiveHit(new HitInfo(15, Player));
                Check(!rear.WasBlocked && rear.DamageApplied == 15 && ai.SuccessfulBlocks == 0 &&
                    !ai.NotifyIncomingAttack(Player, 2), "Rear attacks bypass damage reduction and counter opportunity");
                for (int i = 0; i < 24; i++) yield return tick;
                Check(ai.CounterattackCount == 0, "Rear hit cannot schedule a counter");

                Reset();
                StartSwing();
                runner.Advance(.31f, Player);
                hp.ReceiveHit(new HitInfo(240));
                runner.Advance(2, Player);
                Check(Life == 78 && runner.Stage == Stage.None && ai.State == EnemyState.Dead &&
                    !ai.NotifyIncomingAttack(Player, 77), "Valdrin death cancels next element and defense");

                Reset();
                Player.ReceiveHit(new HitInfo(90, hp));
                StartSwing();
                runner.Advance(1.17f, Player);
                Check(!Player.IsAlive && runner.SuccessfulHitCount == 1 && runner.Stage == Stage.None &&
                    runner.CompletedSequenceCount == 0, "Hero death cancels remaining element");
                Reset();
                Check(runner.IsReady && ai.SuccessfulBlocks == 0 && ai.CounterattackCount == 0 && Life == 100,
                    "Reset clears combo and defense");
            }
            private IEnumerator BeginDash(float distance = 3.6f, int side = -1, float casterX = 0)
            {
                Reset();
                Place(ai, casterX);
                Place(hero, casterX + side * distance);
                motor.Face(side);
                PlayerMotor.Face(-side);
                Awaken();
                yield return tick;
                if (runner.Stage != Stage.Prepare || !runner.IsRepositionAttack)
                    throw new InvalidOperationException($"Expected Shadow Dash at {distance} on side {side}: {runner.Stage}");
            }

            private void PrepareDash(float delta = .001f)
            {
                float left = runner.CurrentAttackDefinition.Reposition.preparationSeconds * (1f - runner.StageProgress);
                runner.Advance(left + delta, Player);
            }

            private void LandDash(float delta = .001f)
            {
                float left = runner.CurrentAttackDefinition.Reposition.transitSeconds * (1f - runner.StageProgress);
                runner.Advance(left + delta, Player);
            }

            private bool Separated()
            {
                Physics2D.SyncTransforms();
                return !ai.GetComponent<BoxCollider2D>().bounds.Intersects(hero.GetComponent<BoxCollider2D>().bounds);
            }

            public IEnumerator Dash()
            {
                Reset(4.51f);
                Awaken();
                yield return tick;
                Check(ai.State == EnemyState.Patrol && runner.RepositionCount == 0, "Outside Phase 2 acquisition and special range");
                Reset(1.95f);
                Awaken();
                yield return tick;
                Check(ai.State == EnemyState.Chase && runner.RepositionCount == 0, "Below special minimum distance");
                foreach (int side in new[] { -1, 1 })
                {
                    var dash = BeginDash(3.6f, side);
                    while (dash.MoveNext()) yield return dash.Current;
                    Check(runner.RepositionCount == 1 && runner.AttackCount == 1 && Life == 100 &&
                        hp.CurrentHealth == 119 && runner.LastRepositionResult == RepositionResult.Validating,
                        $"Phase 2 reserves one special on side {side}");
                    Vector2 origin = hp.Position;
                    runner.Advance(.448f, Player);
                    Check(runner.Stage == Stage.Prepare && Life == 100 && hp.Position == origin,
                        $"Preparation lasts .45 seconds on side {side}");
                    PrepareDash();
                    Check(runner.Stage == Stage.Reposition && runner.LastRepositionResult == RepositionResult.Planned &&
                        Near(runner.RepositionDestination, Player.Position.x + side * 1.15f),
                        $"Plan follows current Hero facing on side {side}");
                    runner.Advance(.177f, Player);
                    Check(runner.Stage == Stage.Reposition && Life == 100 && hp.Position == origin &&
                        runner.LandingCount == 0, $"Transit lasts .18 seconds and does no contact damage on side {side}");
                    LandDash();
                    float x = hp.Position.x;
                    Check(runner.Stage == Stage.Windup && runner.LastRepositionResult == RepositionResult.Landed &&
                        runner.LandingCount == 1 && Near(x, Player.Position.x + side * 1.15f) &&
                        motor.FacingDirection == -side && Separated() && Life == 100,
                        $"Landing behind Hero keeps collider clearance and turns toward Hero on side {side}");
                    runner.Advance(.345f, Player);
                    Check(runner.Stage == Stage.Windup && Life == 100 && hp.Position.x == x,
                        $"Separate .35-second follow-up windup on side {side}");
                    runner.Advance(.09f, Player);
                    Check(runner.Stage == Stage.Active && Life == 78 && runner.SuccessfulHitCount == 1,
                        $"One active follow-up hit on side {side}");
                    runner.Advance(.42f, Player);
                    Check(runner.Stage == Stage.None && runner.IsReady && !runner.IsSpecialReady &&
                        runner.SpecialCooldownRemaining > 4.9f && runner.RepositionCount == 1 &&
                        runner.CompletedSequenceCount == 1 && runner.LandingCount == 1 && Life == 78,
                        $"Final Recovery starts special timer once, melee ready on side {side}");
                    float cooldown = runner.SpecialCooldownRemaining;
                    StartSwing();
                    runner.Advance(.941f + .06f, Player);
                    Check(runner.RepositionCount == 1 && runner.SpecialCooldownRemaining < cooldown &&
                        runner.CooldownRemaining > .9f && runner.CompletedSequenceCount == 2,
                        $"Ordinary combo runs during independent special cooldown on side {side}");
                }

                var next = BeginDash();
                while (next.MoveNext()) yield return next.Current;
                float initialHero = Player.Position.x;
                hero.SetHeldMove(1);
                for (int i = 0; i < 4; i++) yield return tick;
                hero.SetHeldMove(0);
                Check(Player.Position.x > initialHero + .20f, "Hero can move during preparation");
                PlayerMotor.Face(-1);
                PrepareDash();
                Check(runner.LastRepositionResult == RepositionResult.Planned &&
                    Near(runner.RepositionDestination, Player.Position.x + 1.15f), "Plan uses new Hero position and facing");
                LandDash();
                Check(hp.Position.x > Player.Position.x && Separated(), "Changed-facing target still has safe landing");

                next = BeginDash();
                while (next.MoveNext()) yield return next.Current;
                PrepareDash();
                float originX = hp.Position.x;
                hero.SetHeldMove(-1);
                for (int i = 0; i < 4; i++) yield return tick;
                hero.SetHeldMove(0);
                LandDash();
                Check(runner.Stage == Stage.None && runner.LastRepositionResult == RepositionResult.TargetMoved &&
                    runner.LandingCount == 0 && Near(hp.Position.x, originX) && Life == 100 &&
                    runner.SpecialCooldownRemaining > 4.9f, "Movement into reserved landing cancels without relocation or damage");

                next = BeginDash();
                while (next.MoveNext()) yield return next.Current;
                PrepareDash();
                hero.SetHeldMove(1);
                for (int i = 0; i < 4; i++) yield return tick;
                hero.SetHeldMove(0);
                LandDash();
                Check(runner.LastRepositionResult == RepositionResult.Landed && Separated() &&
                    hp.Position.x < Player.Position.x - 1.3f && Life == 100,
                    "Movement away preserves a valid landing with extra clearance");

                foreach (int side in new[] { -1, 1 })
                {
                    float wall = PlayerMotor.ClampX(side * 100);
                    next = BeginDash(3.5f, side, wall - side * 3.5f);
                    while (next.MoveNext()) yield return next.Current;
                    float caster = motor.Position.x;
                    PrepareDash();
                    Check(runner.LastRepositionResult == RepositionResult.OutsideArena &&
                        runner.Stage == Stage.None && Life == 100 && Near(caster, hp.Position.x) &&
                        runner.LandingCount == 0 && runner.SpecialCooldownRemaining > 4.9f,
                        $"Unsafe landing at wall {side} cancels without clamping through Hero");
                }

                next = BeginDash();
                while (next.MoveNext()) yield return next.Current;
                var obstacle = new GameObject("Landing obstacle", typeof(BoxCollider2D));
                obstacle.transform.position = new Vector3(Player.Position.x - 1.15f, hp.Position.y + .8f);
                obstacle.GetComponent<BoxCollider2D>().size = new Vector2(.34f, .75f);
                Physics2D.SyncTransforms();
                PrepareDash();
                Check(runner.LastRepositionResult == RepositionResult.Occupied && runner.LandingCount == 0 &&
                    runner.RepositionCount == 1 && Life == 100, "Solid obstacle blocks landing");
                obstacle.SetActive(false);
                Object.Destroy(obstacle);
                for (int i = 0; i < 8; i++) yield return tick;
                Check(runner.RepositionCount == 1 && runner.SpecialCooldownRemaining > 4f,
                    "Invalid destination does not immediately retry");

                next = BeginDash();
                while (next.MoveNext()) yield return next.Current;
                PrepareDash();
                var added = new GameObject("Late landing obstacle", typeof(BoxCollider2D));
                added.transform.position = new Vector3(runner.RepositionDestination, hp.Position.y + .8f);
                added.GetComponent<BoxCollider2D>().size = new Vector2(.34f, .75f);
                Physics2D.SyncTransforms();
                LandDash();
                Check(runner.LastRepositionResult == RepositionResult.Occupied && runner.LandingCount == 0 &&
                    Life == 100, "New obstacle after plan blocks commit");
                added.SetActive(false);
                Object.Destroy(added);
            }
            public IEnumerator Integration()
            {
                var dash = BeginDash();
                while (dash.MoveNext()) yield return dash.Current;
                PrepareDash();
                LandDash();
                yield return tick;
                Check(Near(ai.transform.position.x, hp.Position.x, .01f) &&
                    Near(ai.GetComponent<BoxCollider2D>().bounds.center.x, hp.Position.x, .01f) && Separated(),
                    "Physics and rendered root reach the validated landing");
                int facingBefore = Player.FacingDirection;
                hero.SetHeldBlock(true);
                hero.Tick(.02f);
                runner.Advance(.37f, Player);
                Check(facingBefore == 1 && Player.FacingDirection == -1 && Life == 93 &&
                    hero.SuccessfulBlocks == 1 && runner.SuccessfulHitCount == 1,
                    "Hero turns and blocks the landed follow-up for seven damage");

                dash = BeginDash();
                while (dash.MoveNext()) yield return dash.Current;
                PrepareDash();
                LandDash();
                hero.SetHeldMove(1);
                for (int i = 0; i < 30 && runner.Stage != Stage.Recovery; i++) yield return tick;
                Check(runner.Stage == Stage.Recovery && !runner.IsInRange(Player.Position) &&
                    Life == 100 && runner.SuccessfulHitCount == 0, "Real Hero walks out during follow-up windup");

                foreach (var interrupted in new[] { Stage.Prepare, Stage.Reposition, Stage.Windup })
                {
                    dash = BeginDash();
                    while (dash.MoveNext()) yield return dash.Current;
                    if (interrupted != Stage.Prepare) PrepareDash();
                    if (interrupted == Stage.Windup) LandDash();
                    bool reached = runner.Stage == interrupted;
                    Vector2 stopped = hp.Position;
                    hp.ReceiveHit(new HitInfo(240));
                    runner.Advance(2, Player);
                    anim.Step(.3f);
                    Check(reached && ai.State == EnemyState.Dead && runner.Stage == Stage.None &&
                        runner.LastRepositionResult == RepositionResult.Interrupted && hp.Position == stopped && Life == 100,
                        $"Death during {interrupted} cancels all pending movement and damage");
                }

                foreach (var interrupted in new[] { Stage.Prepare, Stage.Reposition, Stage.Recovery })
                {
                    dash = BeginDash();
                    while (dash.MoveNext()) yield return dash.Current;
                    if (interrupted != Stage.Prepare) PrepareDash();
                    if (interrupted == Stage.Recovery)
                    {
                        LandDash();
                        runner.Advance(.47f, Player);
                    }
                    bool reached = runner.Stage == interrupted;
                    box.ResetScenario();
                    Check(reached && hp.Position == motor.SpawnPosition && Player.Position == PlayerMotor.SpawnPosition &&
                        phases.Phase == BossPhase.One && runner.IsReady && runner.IsSpecialReady &&
                        runner.LastRepositionResult == RepositionResult.None && runner.RepositionCount == 0 &&
                        runner.LandingCount == 0 && Life == 100 && hp.CurrentHealth == 240,
                        $"Reset during {interrupted} restores both fighters and special state");
                    for (int i = 0; i < 36; i++) yield return tick;
                    Check(Life == 100 && runner.LandingCount == 0 && runner.RepositionCount == 0,
                        $"No delayed movement or damage after {interrupted} reset");
                }

                dash = BeginDash();
                while (dash.MoveNext()) yield return dash.Current;
                Player.ReceiveHit(new HitInfo(100, hp));
                float start = hp.Position.x;
                runner.Advance(1f, Player);
                Check(!Player.IsAlive && runner.LastRepositionResult == RepositionResult.TargetInvalid &&
                    runner.Stage == Stage.None && Near(start, hp.Position.x) && runner.LandingCount == 0,
                    "Dead target prevents dash commit");

                dash = BeginDash();
                while (dash.MoveNext()) yield return dash.Current;
                PrepareDash();
                Player.enabled = false;
                runner.Advance(.3f, Player);
                Check(runner.LastRepositionResult == RepositionResult.TargetInvalid && runner.LandingCount == 0 &&
                    runner.Stage == Stage.None && Life == 100, "Disabled target during transit prevents relocation");
                Player.enabled = true;

                dash = BeginDash();
                while (dash.MoveNext()) yield return dash.Current;
                PrepareDash();
                ai.enabled = false;
                runner.Advance(2, Player);
                Check(runner.LastRepositionResult == RepositionResult.Interrupted && runner.Stage == Stage.None &&
                    runner.LandingCount == 0 && Life == 100, "Controller disable cancels the pending special");
                ai.enabled = true;

                dash = BeginDash();
                while (dash.MoveNext()) yield return dash.Current;
                PrepareDash();
                LandDash();
                runner.Advance(.86f, Player);
                float applied = runner.SpecialCooldownRemaining;
                Place(ai, 0);
                Place(hero, -3.6f);
                motor.Face(-1);
                PlayerMotor.Face(1);
                yield return tick;
                yield return tick;
                Check(runner.RepositionCount == 1 && runner.LandingCount == 1 &&
                    runner.SpecialCooldownRemaining < applied && runner.SpecialCooldownRemaining > 4.7f,
                    "A completed dash does not repeat during its cooldown");
                runner.Advance(5, Player);
                yield return tick;
                Check(runner.RepositionCount == 2 && runner.Stage == Stage.Prepare && runner.LandingCount == 1,
                    "Exactly one new dash can begin after its cooldown");

                Reset(4.8f);
                ai.AssignTarget(null);
                var additive = SceneManager.CreateScene("ValdrinCleanup");
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/Valdrin.prefab");
                var clone = Object.Instantiate(prefab);
                SceneManager.MoveGameObjectToScene(clone, additive);
                Place(clone.transform, 1.4f);
                Place(hero, -2f);
                var cloneAI = clone.GetComponent<EnemyController>();
                var cloneRunner = clone.GetComponent<EnemyAttackRunner>();
                clone.GetComponent<EnemyMotor2D>().SetArenaBounds(-5.6f, 5.6f);
                clone.GetComponent<EnemyCombatant>().ReceiveHit(new HitInfo(121));
                cloneAI.AssignTarget(Player);
                yield return tick;
                cloneRunner.Advance(.54f, Player);
                clone.GetComponent<EnemyAnimator>().Step(0);
                Check(cloneRunner.Stage == Stage.Reposition && clone.transform.Find("ShadowEcho1"),
                    "In-flight scene-local boss owns a pooled trail");
                yield return SceneManager.UnloadSceneAsync(additive);
                Check(!clone && !cloneRunner && Life == 100, "Scene unload destroys pending dash and attached visuals");
                ai.AssignTarget(Player);
            }

        }
    }
}
