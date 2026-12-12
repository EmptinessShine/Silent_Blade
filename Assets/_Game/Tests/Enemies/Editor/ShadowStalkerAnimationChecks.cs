using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using Pose = SilentBlade.Enemies.EnemyAnimator.Pose;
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
    public static class ShadowStalkerAnimationChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_ShadowStalkerTest.unity";
        private const string Key = "SilentBlade.ShadowStalkerAnimationChecks";
        private static int _passed;

        [MenuItem("Silent Blade/Tests/Run Shadow Stalker Animation Checks (Play Mode)")]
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
                    Debug.Log($"[Stalker Animation] {_passed}/{_passed} checks passed.");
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
            if (!condition) throw new InvalidOperationException("[Stalker Animation] FAIL: " + name);
            _passed++;
            Debug.Log("[Stalker Animation] PASS: " + name);
        }

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.0001f;

        private static IEnumerator Sequence()
        {
            yield return null;
            var ai = Object.FindAnyObjectByType<EnemyController>();
            var sandbox = Object.FindAnyObjectByType<PlayerSandbox>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var input = player.GetComponent<PlayerInputBridge>();
            var hero = player.Combatant;
            var hp = ai.GetComponent<EnemyCombatant>();
            var rb = ai.GetComponent<Rigidbody2D>();
            var box = ai.GetComponent<BoxCollider2D>();
            var motor = ai.GetComponent<EnemyMotor2D>();
            var runner = ai.GetComponent<EnemyAttackRunner>();
            var anim = ai.GetComponent<EnemyAnimator>();
            var view = ai.GetComponent<EnemyAppearance>();
            var tint = view.Body.GetComponent<SpriteRenderer>();
            var profile = view.Profile;
            var behavior = ai.Behavior;
            var floor = GameObject.Find("Ground").GetComponent<SpriteRenderer>().bounds.max.y;
            var target = new Target();
            var tick = new WaitForFixedUpdate();
            GameObject guard = null;
            EnemyVisualProfile invalid = null;
            int contacts = 0;
            bool activeOnly = true;
            void OnContact(HitResult hit)
            {
                activeOnly &= runner.Stage == Stage.Active && runner.CurrentAttackIndex == contacts && hit.DamageApplied == 12;
                contacts++;
            }
            void Reset()
            {
                sandbox.ResetScenario();
                motor.Face(1);
                target.Position = hp.Position + Vector2.right;
                ai.AssignTarget(target);
            }
            bool Attached() =>
                view.Primary.parent == view.HandFront && view.Secondary.parent == view.HandBack &&
                view.Primary.localPosition == (Vector3)profile.primaryEquipment.offset &&
                view.Secondary.localPosition == (Vector3)profile.secondaryEquipment.offset &&
                view.Primary.localScale == Vector3.one * profile.primaryScale &&
                view.Secondary.localScale == Vector3.one * profile.secondaryScale;
            float Sole(Transform leg, Vector3 marker) => Mathf.Min(leg.TransformPoint(marker.x, marker.z, 0).y,
                leg.TransformPoint(marker.y, marker.z, 0).y);
            bool ClearFloor()
            {
                const float tolerance = 0.015f;
                float limit = floor - tolerance;
                return Sole(view.ShinFront, profile.frontSole) >= limit && Sole(view.ShinBack, profile.backSole) >= limit &&
                    view.Primary.TransformPoint(0, 0.42f, 0).y >= limit &&
                    view.Secondary.TransformPoint(0, 0.43f, 0).y >= limit &&
                    view.HandFront.position.y >= limit && view.HandBack.position.y >= limit;
            }
            void Begin()
            {
                Reset();
                if (!runner.TryStart(behavior.BasicAttack, behavior.FollowUpAttacks))
                    throw new InvalidOperationException("Could not start controlled combo.");
                anim.Step(0);
            }
            Pose Sample(float seconds)
            {
                runner.Advance(seconds, target);
                anim.Step(0);
                if (!Attached() || !ClearFloor()) throw new InvalidOperationException(
                    $"Attachment or floor at {runner.CurrentAttackIndex}/{runner.Stage} {runner.StageProgress}");
                return anim.Current;
            }

            input.enabled = false;
            try
            {
                Reset();
                var initial = anim.Current;
                var spawn = rb.position;
                Check(profile.animationStyle == EnemyVisualProfile.AnimationStyle.DualDaggers && !profile.UsesSharedGrip,
                    "Independent dagger style selected");
                Check(initial.BodyAngle < -3f && initial.ShinFront > 0 && initial.ShinBack < 0 && Attached(),
                    "Low ready stance with split feet");
                anim.Step(0.35f);
                Check(anim.Current.HeadAngle != initial.HeadAngle && anim.Current.ArmFront != initial.ArmFront &&
                    rb.position == spawn && ClearFloor(), "Idle breathing without root motion");

                target.Position = spawn + Vector2.left * 5f;
                for (int i = 0; i < 7; i++) yield return tick;
                anim.Step(0.2f);
                var walk = anim.Current;
                Check(ai.State == EnemyState.Patrol && rb.position.x > spawn.x && walk.ShinFront * walk.ShinBack < 0 &&
                    Mathf.Abs(walk.ShinFront - initial.ShinFront) > 1f && Attached(), "Alternating patrol step");
                target.Position = hp.Position + Vector2.left * 3.2f;
                for (int i = 0; i < 6; i++) yield return tick;
                anim.Step(0.25f);
                Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -11f && anim.Current.ArmBack < -10f &&
                    profile.walkCycleSpeed > 11f && ClearFloor(), "Fast compact chase");
                // Clamp the test motor at its current position while the controller still wants to chase.
                float extent = box.bounds.extents.x;
                var stopped = rb.position;
                var leftWall = GameObject.Find("Left Boundary").GetComponent<BoxCollider2D>();
                var rightWall = GameObject.Find("Right Boundary").GetComponent<BoxCollider2D>();
                motor.SetArenaBounds(stopped.x - extent, stopped.x + extent);
                for (int i = 0; i < 5; i++) yield return tick;
                anim.Step(0.6f);
                var still = anim.Current;
                motor.SetArenaBounds(leftWall.bounds.max.x, rightWall.bounds.min.x);
                Check(ai.State == EnemyState.Chase && Vector2.Distance(stopped, rb.position) < 0.001f &&
                    Mathf.Abs(still.ShinFront - initial.ShinFront) < 0.01f && still.LiftFront + still.LiftBack < 0.001f,
                    "No walking cycle against a boundary");

                Begin();
                int before = target.Hits;
                var draw = Sample(0.12f);
                Check(runner.Stage == Stage.Windup && runner.CurrentAttackIndex == 0 && runner.AttackCount == 2 &&
                    runner.CurrentAttackDefinition == behavior.BasicAttack && Near(runner.StageProgress, 0.5f) &&
                    draw.ArmFront < -20f && target.Hits == before, "First windup at runner midpoint");
                float progress = runner.StageProgress;
                var position = rb.position;
                var velocity = rb.linearVelocity;
                var root = ai.transform.position;
                for (int i = 0; i < 80; i++) anim.Step(0.02f);
                Check(Near(anim.Current.ArmFront, draw.ArmFront) && Near(runner.StageProgress, progress) &&
                    runner.CooldownRemaining == 0 && target.Hits == before && hp.CurrentHealth == 115 &&
                    rb.position == position && rb.linearVelocity == velocity && ai.transform.position == root &&
                    box.size == new Vector2(0.9f, 1.7f) && box.offset == new Vector2(0f, 0.85f),
                    "Rendering cannot advance the runner, hit, or change physics");
                var first = Sample(0.13f);
                Check(runner.Stage == Stage.Active && first.ArmFront > 50 && first.ArmBack < 0 &&
                    target.Hits == before + 1, "First active leads with front arm");
                Check(Attached() && view.Primary.position == view.HandFront.position, "Front equipment follows strike");
                var follow = Sample(0.07f);
                Check(follow.ArmFront < first.ArmFront - 15 && target.Hits == before + 1,
                    "Active follow-through tracks progress without extra damage");
                var recovery = Sample(0.08f);
                Check(runner.Stage == Stage.Recovery && Near(runner.StageProgress, 0.5f) &&
                    recovery.ArmBack < first.ArmBack && recovery.Primary > first.Primary, "First recovery loads rear arm");
                var end = Sample(0.0599f);
                var link = Sample(0.0002f);
                Check(runner.CurrentAttackIndex == 1 && runner.Stage == Stage.Windup &&
                    Mathf.Abs(end.ArmBack - link.ArmBack) < 0.02f && Mathf.Abs(end.Primary - link.Primary) < 0.02f &&
                    link.ArmFront > 25 && link.ArmBack < -20, "Continuous handoff without idle");
                var rearDraw = Sample(0.0799f);
                Check(runner.CurrentAttackDefinition == behavior.FollowUpAttacks[0] && Near(runner.StageProgress, 0.5f) &&
                    rearDraw.ArmBack < -40 && rearDraw.Primary > 55 && target.Hits == before + 1, "Second windup");
                var second = Sample(0.1f);
                Check(runner.Stage == Stage.Active && runner.CurrentAttackIndex == 1 && second.ArmBack > 30 &&
                    second.Secondary < -55 && target.Hits == before + 2, "Second active leads with back arm");
                Check(first.ArmFront - second.ArmFront > 30 && second.ArmBack - first.ArmBack > 35,
                    "Distinct lead arms and silhouettes");
                Check(Attached() && view.Secondary.position == view.HandBack.position, "Rear equipment follows strike");
                float origin = ai.transform.position.x;
                float tip = view.Secondary.TransformPoint(0, 0.43f, 0).x - origin;
                motor.Face(-1);
                Check(Attached() && tip > 0.9f && Mathf.Abs(view.Secondary.TransformPoint(0, 0.43f, 0).x - origin + tip) < 0.001f,
                    "Mirrored active pose and attachments");
                motor.Face(1);
                var recover = Sample(0.23f);
                Check(runner.Stage == Stage.Recovery && Near(runner.StageProgress, 0.5f) &&
                    recover.ArmBack < second.ArmBack && recover.Primary > 60 && target.Hits == before + 2, "Second recovery");
                Sample(0.16f);
                Check(runner.CompletedSequenceCount == 1 && runner.CooldownRemaining > 1.38f &&
                    anim.AttackStage == Stage.None && Attached(), "Sequence ends on runner cooldown");
                Begin();
                target.Position = spawn + Vector2.right * 2;
                before = target.Hits;
                Sample(0.65f);
                Check(anim.Current.ArmBack > 30 && target.Hits == before, "Miss still displays second strike");
                ai.AssignTarget(null);
                anim.Step(0.6f);
                Check(anim.AttackStage == Stage.None && !anim.IsCounterattack && Mathf.Abs(anim.Current.ArmBack) < 2,
                    "Cancellation leaves no stale attack pose");

                Reset();
                hp.ReceiveHit(new HitInfo(10, target));
                anim.Step(0);
                float recoil = anim.Current.BodyAngle - initial.BodyAngle;
                Check(tint.color != Color.white && recoil > 3 && anim.Current.ArmFront < initial.ArmFront &&
                    rb.position == spawn, "Hurt recoil and tint without knockback");
                anim.Step(profile.flashSeconds);
                anim.Step(0);
                Check(tint.color == Color.white && hp.CurrentHealth == 105, "Hurt tint expires");
                Reset();
                ai.SetTacticalRandomSource(() => 0f);
                bool entered = ai.NotifyIncomingAttack(target, 1);
                anim.Step(0.25f);
                var block = anim.Current;
                Check(entered && ai.State == EnemyState.Block && block.Primary > 65 && block.Secondary > 15 &&
                    block.ArmFront > 35 && Attached(), "Defensive block with both weapons");
                var hit = hp.ReceiveHit(new HitInfo(10, target));
                anim.Step(0);
                Check(hit.WasBlocked && hp.CurrentHealth == 111 && anim.Current.BodyAngle - block.BodyAngle < recoil * 0.4f &&
                    tint.color.g > profile.damageTint.g && tint.color.g < 1, "Reduced reaction after confirmed block");
                for (int i = 0; i < 25 && ai.State == EnemyState.Block; i++) yield return tick;
                anim.Step(0);
                Check(anim.IsCounterattack && runner.AttackCount == 1 && runner.CurrentAttackIndex == 0,
                    "Single counter selected");
                before = target.Hits;
                var counter = Sample(0.25f);
                Check(counter.ArmFront > first.ArmFront + 8 && target.Hits == before + 1 &&
                    runner.Stage == Stage.Active, "Counter has a distinct front strike");
                Sample(0.22f);
                Check(!anim.IsCounterattack && runner.Stage == Stage.None && target.Hits == before + 1 &&
                    ai.RetreatCount == 0, "No phantom second counter");
                ai.SetTacticalRandomSource(null);

                foreach (float instant in new[] { 0.25f, 0.64f })
                {
                    Begin();
                    Sample(instant);
                    int index = runner.CurrentAttackIndex;
                    hp.ReceiveHit(new HitInfo(115, target));
                    anim.Step(0.07f);
                    Check(index == (instant < 0.4f ? 0 : 1) && ai.State == EnemyState.Dead &&
                        runner.Stage == Stage.None && anim.Current.RootAngle < 0 && anim.Current.RootAngle > -90 &&
                        !anim.IsCounterattack, $"Death interrupts element {index}");
                    bool safe = true;
                    for (int i = 0; i < 60; i++)
                    {
                        anim.Step(0.01f);
                        safe &= Attached() && ClearFloor();
                    }
                    Check(safe, $"Fall {index} keeps hands, tips and sole markers above floor within 0.015 units");
                    var final = view.Primary.position;
                    var rear = view.Secondary.position;
                    for (int i = 0; i < 100; i++) anim.Step(0.02f);
                    Check(anim.Current.RootAngle == -90 && view.Primary.position == final &&
                        view.Secondary.position == rear, $"Settled death {index} is stable");
                    anim.enabled = false;
                    anim.enabled = true;
                    Check(anim.Current.RootAngle == -90 && hp.CurrentHealth == 0 && ai.State == EnemyState.Dead &&
                        view.Primary.position == final && view.Secondary.position == rear && Attached(),
                        $"V45-01 re-enable after death {index}");
                    Reset();
                    Check(hp.CurrentHealth == 115 && ai.State == EnemyState.Patrol && anim.Current.RootAngle == 0 &&
                        Near(anim.Current.ArmFront, initial.ArmFront) && anim.Current.BodyOffset == initial.BodyOffset &&
                        tint.color == Color.white && runner.CurrentAttackIndex == -1 && Attached(), $"Living reset {index}");
                }
                anim.enabled = false;
                hp.ReceiveHit(new HitInfo(115, target));
                anim.enabled = true;
                Check(anim.Current.RootAngle == -90 && Attached() && ClearFloor(), "Initialize while already dead");
                Reset();
                Vector3 hand = view.HandFront.localPosition;
                Vector3 foot = view.ShinBack.localPosition;
                for (int i = 0; i < 500; i++)
                {
                    anim.Step(0.017f);
                    if (i % 25 == 0) anim.ResetVisual();
                }
                anim.ResetVisual();
                Check(view.HandFront.localPosition == hand && view.ShinBack.localPosition == foot &&
                    view.Body.localPosition == (Vector3)(profile.body.offset + initial.BodyOffset) &&
                    rb.position == spawn && Attached(), "Repeated updates and resets do not drift");

                var placeholder = ai.transform.Find("Visual/Placeholder Body").GetComponent<SpriteRenderer>();
                view.SetProfile(null);
                anim.Step(0.1f);
                Check(!view.IsBuilt && placeholder.enabled, "Missing profile safely shows fallback");
                invalid = Object.Instantiate(profile);
                invalid.body.sprite = null;
                view.SetProfile(invalid);
                anim.Step(0.1f);
                Check(!view.IsBuilt && placeholder.enabled, "Invalid profile safely shows fallback");
                view.SetProfile(profile);
                anim.ResetVisual();
                Check(view.IsBuilt && !placeholder.enabled && Attached(), "Rig restored after fallback");

                // Actual Player and natural distance changes. Only movement requests are scripted.
                ai.AssignTarget(hero);
                sandbox.ResetScenario();
                hero.Damaged += OnContact;
                player.SetHeldMove(1);
                for (int i = 0; i < 80 && ai.State == EnemyState.Patrol; i++) yield return tick;
                player.SetHeldMove(0);
                for (int i = 0; i < 50 && ai.State == EnemyState.Chase; i++) yield return tick;
                Check(ai.State == EnemyState.Attack && runner.CurrentAttackIndex == 0 && hero.CurrentHealth == 100,
                    "Approach from scene spawns with real Player");
                bool frontSeen = false, rearSeen = false, clear = true;
                for (int i = 0; i < 60 && ai.State == EnemyState.Attack; i++)
                {
                    anim.Step(0f);
                    clear &= ClearFloor() && Attached();
                    if (runner.Stage == Stage.Active)
                    {
                        frontSeen |= runner.CurrentAttackIndex == 0 && anim.Current.ArmFront > 40;
                        rearSeen |= runner.CurrentAttackIndex == 1 && anim.Current.ArmBack > 30;
                    }
                    yield return tick;
                }
                hero.Damaged -= OnContact;
                Check(activeOnly && contacts == 2 && hero.CurrentHealth == 76 && runner.SuccessfulHitCount == 2,
                    "Real Player receives damage only in separate active windows");
                Check(frontSeen && rearSeen && clear, "Both lead arms and floor clearance through live combo");
                float distance = Vector2.Distance(hp.Position, hero.Position);
                for (int i = 0; i < 6; i++) yield return tick;
                anim.Step(0.12f);
                Check(ai.State == EnemyState.Retreat && ai.RetreatCount == 1 && anim.Current.BodyAngle > 4 &&
                    anim.Current.Primary > 60 && anim.Current.Secondary > 15 && motor.FacingDirection == -1 &&
                    Vector2.Distance(hp.Position, hero.Position) > distance && Attached(), "Defensive retreat after real combo");
                sandbox.ResetScenario();
                Check(hp.CurrentHealth == 115 && hero.CurrentHealth == 100 && ai.RetreatCount == 0 &&
                    runner.CompletedSequenceCount == 0 && anim.Current.RootAngle == 0 && tint.color == Color.white,
                    "Reset both fighters and visual state");
                guard = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(
                    "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab"), Vector3.right * 20, Quaternion.identity);
                var original = guard.GetComponent<EnemyAppearance>();
                var originalAnim = guard.GetComponent<EnemyAnimator>();
                originalAnim.Step(0);
                Check(original.Profile.animationStyle == EnemyVisualProfile.AnimationStyle.Default &&
                    original.Profile.UsesSharedGrip && originalAnim.Current.BodyAngle == 0 &&
                    Vector3.Cross(original.Primary.TransformVector(Vector3.up).normalized,
                        original.HandBack.position - original.Primary.position).magnitude < 0.001f,
                    "Guard retains default stance and shared grip");
            }
            finally
            {
                hero.Damaged -= OnContact;
                if (guard != null) Object.Destroy(guard);
                if (invalid != null) Object.Destroy(invalid);
                ai.SetTacticalRandomSource(null);
                ai.AssignTarget(hero);
                view.SetProfile(profile);
                anim.enabled = true;
                input.enabled = true;
                sandbox.ResetScenario();
            }
            yield return null;
            Check(guard == null && invalid == null && input.enabled && view.Profile == profile &&
                Object.FindObjectsByType<EnemyController>().Length == 1, "Temporary objects cleaned up");
        }
    }
}
