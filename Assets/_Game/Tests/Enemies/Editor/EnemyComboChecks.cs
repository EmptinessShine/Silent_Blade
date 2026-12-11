using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static class EnemyComboChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_EnemyAITest.unity";
        private const string Key = "SilentBlade.EnemyComboChecks";
        private static int _passed;

        [MenuItem("Silent Blade/Tests/Run Enemy Combo Checks (Play Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting.");
            if (Application.isBatchMode) EditorSceneManager.OpenScene(Scene);
            else if (SceneManager.GetActiveScene().path != Scene || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_EnemyAITest first.");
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
                    Debug.LogError("Missing scene Guard.");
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
                    Debug.Log($"[Enemy Combo] {_passed}/{_passed} checks passed.");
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
            public int FacingDirection => -1;
            public bool IsAlive { get; set; } = true;
            public bool Lethal, Reject;
            public int Calls, Damage;

            public HitResult ReceiveHit(HitInfo hit)
            {
                Calls++;
                if (Reject) return default;
                Damage += hit.Damage;
                if (Lethal) IsAlive = false;
                return new HitResult(hit.Damage, Lethal);
            }
        }

        private static void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("[Enemy Combo] FAIL: " + name);
            _passed++;
            Debug.Log("[Enemy Combo] PASS: " + name);
        }

        private static bool Near(float a, float b) => Mathf.Abs(a - b) < 0.0001f;

        private static bool Idle(EnemyAttackRunner runner) =>
            runner.Stage == Stage.None && runner.CurrentAttackIndex == -1 && runner.AttackCount == 0 &&
            runner.CurrentAttackDefinition == null && runner.StageProgress == 0f;

        private static IEnumerator Sequence()
        {
            const string path = "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var instance = Object.Instantiate(prefab, new Vector3(20f, 0f), Quaternion.identity);
            EnemyBehaviorProfile profile = null;
            try
            {
                var ai = instance.GetComponent<EnemyController>();
                var hp = instance.GetComponent<EnemyCombatant>();
                var runner = instance.GetComponent<EnemyAttackRunner>();
                var guard = ai.Behavior;
                var start = hp.Position + Vector2.right;
                int damage = hp.OpponentData.baseDamage;
                float cooldown = hp.OpponentData.attackCooldown;
                var target = new Target { Position = start };
                ai.AssignTarget(target);
                yield return new WaitForFixedUpdate();
                Check(ai.State == EnemyState.Attack && runner.Stage == Stage.Windup && runner.AttackCount == 1 &&
                    runner.CurrentAttackDefinition == guard.BasicAttack && guard.FollowUpAttacks.Count == 0 &&
                    Near(guard.BasicAttack.WindupSeconds, 0.4f) && Near(guard.BasicAttack.ActiveSeconds, 0.12f) &&
                    Near(guard.BasicAttack.RecoverySeconds, 0.36f), "Guard starts its original single attack");
                runner.Advance(0.89f, target);
                Check(target.Calls == 1 && target.Damage == damage && runner.CompletedSequenceCount == 1 &&
                    Near(runner.CooldownRemaining, cooldown - 0.01f), "Guard timing and single contact");

                profile = Object.Instantiate(guard);
                JsonUtility.FromJsonOverwrite(
                    "{\"basicAttack\":{\"windupSeconds\":0.24,\"activeSeconds\":0.10,\"recoverySeconds\":0.12}," +
                    "\"followUpAttacks\":[{\"windupSeconds\":0.16,\"activeSeconds\":0.10,\"recoverySeconds\":0.30}]}", profile);
                using (var serialized = new SerializedObject(ai))
                {
                    serialized.FindProperty("behavior").objectReferenceValue = profile;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var first = profile.BasicAttack;
                var rest = profile.FollowUpAttacks;
                var second = rest[0];

                Target StartCombo()
                {
                    ai.ResetEnemy();
                    var next = new Target { Position = start };
                    ai.AssignTarget(next);
                    if (!runner.TryStart(first, rest)) throw new InvalidOperationException("Combo did not start.");
                    return next;
                }

                // Advance in game seconds, sampling strictly inside each window.
                target = StartCombo();
                runner.Advance(0.12f, target);
                Check(runner.Stage == Stage.Windup && target.Calls == 0, "First Windup has no contact");
                Check(runner.CurrentAttackIndex == 0 && runner.AttackCount == 2 &&
                    runner.CurrentAttackDefinition == first && Near(runner.StageProgress, 0.5f), "First element progress");
                runner.Advance(0.16f, target);
                runner.Advance(0.01f, target);
                Check(runner.Stage == Stage.Active && target.Calls == 1 && target.Damage == damage &&
                    Near(runner.StageProgress, 0.5f), "First Active resolves once");
                runner.Advance(0.09f, target);
                Check(runner.Stage == Stage.Recovery && runner.CurrentAttackIndex == 0 &&
                    target.Calls == 1 && Near(runner.StageProgress, 1f / 3f), "First Recovery has no contact");
                runner.Advance(0.16f, target);
                Check(runner.Stage == Stage.Windup && target.Calls == 1, "Second Windup has no contact");
                Check(runner.CurrentAttackIndex == 1 && runner.CurrentAttackDefinition == second &&
                    runner.AttackCount == 2 && Near(runner.StageProgress, 0.5f), "Second element progress");
                Check(!runner.IsReady && runner.CooldownRemaining == 0f && runner.CompletedSequenceCount == 0 &&
                    !runner.TryStart(first), "No cooldown or new attack between elements");
                runner.Advance(0.12f, target);
                runner.Advance(0.01f, target);
                Check(runner.Stage == Stage.Active && target.Calls == 2 && target.Damage == 2 * damage &&
                    runner.SuccessfulHitCount == 2 && Near(runner.StageProgress, 0.5f), "Second Active resolves once");
                runner.Advance(0.15f, target);
                Check(runner.Stage == Stage.Recovery && runner.CompletedSequenceCount == 0 &&
                    runner.CooldownRemaining == 0f && target.Calls == 2, "Final Recovery remains damage free");
                runner.Advance(0.21f, target);
                Check(Idle(runner) && runner.CompletedSequenceCount == 1 && target.Calls == 2,
                    "Only final Recovery completes the sequence");
                Check(Near(runner.CooldownRemaining, cooldown - 0.01f) && !runner.TryStart(first, rest),
                    "One shared cooldown with leftover time");

                target = StartCombo();
                target.Position = start + Vector2.right * 5f;
                runner.Advance(0.40f, target);
                target.Position = start;
                runner.Advance(0.64f, target);
                Check(target.Calls == 1 && runner.SuccessfulHitCount == 1 && runner.CompletedSequenceCount == 1,
                    "First miss permits second hit");

                foreach (bool behind in new[] { false, true })
                {
                    target = StartCombo();
                    runner.Advance(0.4f, target);
                    target.Position = hp.Position + (behind ? Vector2.left : Vector2.right * 5f);
                    runner.Advance(0.64f, target);
                    Check(target.Calls == 1 && runner.SuccessfulHitCount == 1 && runner.CompletedSequenceCount == 1,
                        behind ? "Second hit misses behind" : "Second hit misses outside range");
                }

                target = StartCombo();
                target.Lethal = true;
                runner.Advance(1.1f, target);
                Check(!target.IsAlive && target.Calls == 1 && runner.SuccessfulHitCount == 1 &&
                    Idle(runner) && runner.CompletedSequenceCount == 0, "Lethal first hit cancels remaining elements");

                target = StartCombo();
                runner.Advance(0.5f, target);
                target.IsAlive = false;
                runner.Advance(0.6f, target);
                Check(Idle(runner) && target.Calls == 1 && runner.CompletedSequenceCount == 0,
                    "Target death between hits cancels the sequence");

                target = StartCombo();
                runner.Advance(0.5f, target);
                hp.ReceiveHit(new HitInfo(hp.MaxHealth));
                Check(ai.State == EnemyState.Dead && Idle(runner) && target.Calls == 1 &&
                    runner.CompletedSequenceCount == 0 && !runner.TryStart(first), "Attacker death cancels immediately");

                target = StartCombo();
                runner.Advance(0.5f, target);
                ai.ResetEnemy();
                runner.Advance(1f, target);
                Check(Idle(runner) && runner.IsReady && runner.SuccessfulHitCount == 0 &&
                    runner.CompletedSequenceCount == 0 && target.Calls == 1, "Reset clears the pending second hit");

                target = StartCombo();
                runner.Advance(0.5f, target);
                var other = new Target { Position = start };
                runner.Advance(0.6f, other);
                Check(Idle(runner) && other.Calls == 0 && runner.CompletedSequenceCount == 0,
                    "Runner rejects a different target");
                target = StartCombo();
                runner.Advance(0.5f, target);
                runner.Advance(0.6f, null);
                Check(Idle(runner) && target.Calls == 1 && runner.CompletedSequenceCount == 0,
                    "Missing target cancels cleanly");

                target = StartCombo();
                target.Reject = true;
                runner.Advance(1.1f, target);
                Check(target.Calls == 2 && runner.SuccessfulHitCount == 0 && runner.CompletedSequenceCount == 1,
                    "Rejected contacts do not count as applied hits");

                ai.ResetEnemy();
                target = new Target { Position = start };
                bool began = runner.TryStart(first, Array.Empty<EnemyAttackDefinition>());
                runner.Advance(0.47f, target);
                Check(began && target.Calls == 1 && Idle(runner) && runner.CompletedSequenceCount == 1 &&
                    Near(runner.CooldownRemaining, cooldown - 0.01f), "Empty follow-ups preserve a single attack");
                runner.Advance(cooldown, target);
                began = runner.TryStart(first, rest);
                runner.Cancel();
                Check(began && Idle(runner) && runner.CompletedSequenceCount == 1 && runner.IsReady &&
                    runner.SuccessfulHitCount == 1, "Cancellation preserves prior completions without adding one");

                ai.ResetEnemy();
                var invalid = JsonUtility.FromJson<EnemyAttackDefinition>(
                    "{\"windupSeconds\":0.2,\"activeSeconds\":-1,\"recoverySeconds\":0.1}");
                Check(!runner.TryStart(null) && !runner.TryStart(invalid) &&
                    !runner.TryStart(first, new EnemyAttackDefinition[] { null }) &&
                    !runner.TryStart(first, new[] { second, invalid }) && runner.IsReady && Idle(runner),
                    "Reject invalid sequences before starting");
                target = new Target { Position = start };
                began = runner.TryStart(first, new[] { second, first });
                runner.Advance(1.5f, target);
                Check(began && target.Calls == 3 && runner.SuccessfulHitCount == 3 &&
                    runner.CompletedSequenceCount == 1 && Near(runner.CooldownRemaining, cooldown - 0.02f),
                    "Large step spans three independent windows");

                // Exercise the real controller and runner together on physics ticks.
                var tick = new WaitForFixedUpdate();
                ai.ResetEnemy();
                target = new Target { Position = start };
                ai.AssignTarget(target);
                yield return tick;
                Check(ai.State == EnemyState.Attack && runner.AttackCount == 2, "Controller starts configured combo");
                for (int i = 0; i < 100 && runner.CurrentAttackIndex == 0; i++) yield return tick;
                ai.AssignTarget(target);
                bool kept = runner.CurrentAttackIndex == 1;
                ai.AssignTarget(other);
                Check(kept && Idle(runner) && target.Calls == 1 && other.Calls == 0 &&
                    runner.CompletedSequenceCount == 0, "Only a changed assignment cancels the combo");

                ai.ResetEnemy();
                target = new Target { Position = start };
                ai.AssignTarget(target);
                yield return tick;
                for (int i = 0; i < 100 && runner.Stage != Stage.None; i++) yield return tick;
                Check(target.Calls == 2 && target.Damage == damage * 2 && runner.SuccessfulHitCount == 2 &&
                    runner.CompletedSequenceCount == 1 && ai.State == EnemyState.Chase,
                    "Repeated physics ticks deliver exactly two hits");

                ai.ResetEnemy();
                target = new Target { Position = start };
                ai.AssignTarget(target);
                ai.SetTacticalRandomSource(() => 0f);
                bool block = ai.NotifyIncomingAttack(target, 1);
                var hit = hp.ReceiveHit(new HitInfo(10, target));
                for (int i = 0; i < 100 && ai.CounterattackCount == 0; i++) yield return tick;
                bool single = runner.AttackCount == 1 && runner.CurrentAttackDefinition == first;
                for (int i = 0; i < 100 && runner.Stage != Stage.None; i++) yield return tick;
                Check(block && hit.WasBlocked && single && ai.CounterattackCount == 1 &&
                    runner.CompletedSequenceCount == 1 && target.Calls == 1 && runner.SuccessfulHitCount == 1,
                    "Counterattack stays single with configured follow-ups");
            }
            finally
            {
                Object.Destroy(instance);
                if (profile != null) Object.Destroy(profile);
            }
            yield return null;
            Check(instance == null && profile == null, "Temporary Guard and profile released");
        }
    }
}
