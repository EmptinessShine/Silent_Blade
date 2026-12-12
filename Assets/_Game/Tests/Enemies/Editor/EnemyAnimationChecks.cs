using System;
using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Tests.Enemies
{
    public static class EnemyAnimationChecks
    {
        private const string Scene = "Assets/_Game/Tests/Enemies/Scenes/Scene_EnemyAITest.unity";
        private const string Key = "SilentBlade.EnemyAnimationChecks";
        private static int _passed;

        [MenuItem("Silent Blade/Tests/Run Enemy Animation Checks (Play Mode)")]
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
                if (guard != null) guard.StartCoroutine(Observe(Sequence(guard)));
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
                    Debug.Log($"[Enemy Animation] {_passed}/{_passed} checks passed.");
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
            public bool IsAlive => true;
            public int FacingDirection => -1;
            public int Hits, Damage;
            public HitResult ReceiveHit(HitInfo hit)
            {
                Hits++;
                Damage += hit.Damage;
                return new HitResult(hit.Damage, false);
            }
        }

        private static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("[Enemy Animation] FAIL: " + name);
            _passed++;
            Debug.Log("[Enemy Animation] PASS: " + name);
        }

        private static bool Gripping(EnemyAppearance view)
        {
            Vector3 hand = view.Primary.InverseTransformPoint(view.HandBack.position);
            return view.Primary.parent == view.HandFront &&
                Vector3.Distance(view.Primary.position, view.HandFront.position) < 0.001f &&
                Mathf.Abs(hand.x) < 0.002f && hand.y > 0f && hand.y < 1.5f;
        }

        private static void CheckDeathLifecycle(EnemyController ai, EnemyAnimator anim, EnemyAppearance view)
        {
            var hp = ai.GetComponent<EnemyCombatant>();
            var body = ai.GetComponent<Rigidbody2D>();
            var root = ai.transform;
            var position = root.position;
            var rotation = root.rotation;
            var scale = root.localScale;
            var physicsPosition = body.position;
            var physicsRotation = body.rotation;
            var velocity = body.linearVelocity;
            var fallen = view.Rig.localRotation;
            var offset = view.Rig.localPosition;
            var grip = view.Primary.position;
            float duration = view.Profile.fallSeconds;

            bool StillDown() => anim.Current.RootAngle == -90f && view.Rig.localRotation == fallen &&
                view.Rig.localPosition == offset && view.Primary.position == grip && Gripping(view);
            bool Unchanged() => hp.CurrentHealth == 0 && ai.State == EnemyState.Dead &&
                ai.AttackStage == Stage.None && root.position == position && root.rotation == rotation &&
                root.localScale == scale && body.position == physicsPosition && body.rotation == physicsRotation &&
                body.linearVelocity == velocity;

            bool gameplayStable = Unchanged();
            bool poseStable = true;
            for (int i = 0; i < 10; i++)
            {
                anim.enabled = false;
                poseStable &= StillDown();
                gameplayStable &= Unchanged();
                anim.enabled = true;
                poseStable &= StillDown(); // Catch even a one-frame upright pose.
                gameplayStable &= Unchanged();
                anim.Step(0.016f);
                poseStable &= StillDown();
                gameplayStable &= Unchanged();
                if (i == 0) Check(poseStable, "Completed death survives disable and re-enable");
            }
            Check(poseStable, "Ten dead animator cycles preserve the rig and grip");
            Check(gameplayStable, "Animator cycles preserve HP, FSM and physical root");

            ai.ResetEnemy();
            Check(hp.CurrentHealth == hp.MaxHealth && ai.State == EnemyState.Patrol &&
                anim.Current.RootAngle == 0f && view.Rig.localRotation == Quaternion.identity &&
                view.Body.GetComponent<SpriteRenderer>().color == Color.white && Gripping(view),
                "Reset restores living pose after animator cycles");

            hp.ReceiveHit(new HitInfo(hp.MaxHealth));
            anim.Step(duration * 0.5f);
            bool falling = anim.Current.RootAngle < 0f && anim.Current.RootAngle > -90f;
            anim.Step(duration);
            Check(falling && StillDown() && !hp.IsAlive && ai.State == EnemyState.Dead,
                "Next death animates normally after reset");

            ai.ResetEnemy();
            anim.enabled = false;
            hp.ReceiveHit(new HitInfo(hp.MaxHealth));
            anim.enabled = true;
            Check(StillDown() && !hp.IsAlive && ai.State == EnemyState.Dead,
                "Enable after unobserved death starts fully fallen");
        }

        private static IEnumerator Sequence(EnemyController ai)
        {
            yield return null; // Let the sandbox finish Start before assigning a deterministic target.
            var tick = new WaitForFixedUpdate();
            var target = new Target();
            var anim = ai.GetComponent<EnemyAnimator>();
            var view = ai.GetComponent<EnemyAppearance>();
            var motor = ai.GetComponent<EnemyMotor2D>();
            var hp = ai.GetComponent<EnemyCombatant>();
            var rb = ai.GetComponent<Rigidbody2D>();
            var box = ai.GetComponent<BoxCollider2D>();
            var profile = view.Profile;
            var color = view.Body.GetComponent<SpriteRenderer>();
            var data = hp.OpponentData;
            ai.ResetEnemy();
            ai.AssignTarget(target);
            target.Position = hp.Position + Vector2.right * 7f;
            Check(view.IsBuilt && anim.Current.BodyOffset == Vector2.zero && Gripping(view), "Idle ready");
            anim.Step(0.25f);
            Check(anim.Current.BodyOffset.y > 0f && anim.Current.ArmFront != 0f, "Breathing");
            Check(Mathf.Abs(view.Rig.position.y - GameObject.Find("Ground").GetComponent<SpriteRenderer>().bounds.max.y)
                < 0.002f, "Visual ground alignment");
            for (int i = 0; i < 9; i++) yield return tick;
            anim.Step(0.1f);
            Check(ai.State == EnemyState.Patrol && anim.Current.ShinFront * anim.Current.ShinBack < 0f &&
                Gripping(view), "Patrol");
            target.Position = hp.Position + Vector2.right * (ai.Behavior.DetectionRange - 0.05f);
            for (int i = 0; i < 9; i++) yield return tick;
            anim.Step(0.1f);
            Check(ai.State == EnemyState.Chase && anim.Current.BodyAngle < -3f &&
                anim.Current.ShinFront * anim.Current.ShinBack < 0f && Gripping(view), "Chase");

            target.Position = hp.Position + Vector2.right;
            yield return tick;
            float dt = Time.fixedDeltaTime;
            var attack = ai.Behavior.BasicAttack;
            for (int i = 0; i < Mathf.FloorToInt(attack.WindupSeconds * 0.8f / dt); i++) yield return tick;
            anim.Step(0f);
            float drawn = view.Primary.position.x - ai.transform.position.x;
            Check(ai.AttackStage == Stage.Windup && anim.Current.ArmFront < -15f &&
                !anim.IsCounterattack && target.Hits == 0 && Gripping(view), "Windup");
            for (int i = 0; i < 100 && ai.AttackStage == Stage.Windup; i++) yield return tick;
            anim.Step(0f);
            Check(ai.AttackStage == Stage.Active && view.Primary.position.x - ai.transform.position.x > drawn + 0.25f &&
                target.Hits == 1 && target.Damage == data.baseDamage && Gripping(view), "Active");
            var knee = view.ShinFront;
            var sole = profile.frontSole;
            float heel = knee.TransformPoint(sole.x, sole.z, 0f).y;
            float toe = knee.TransformPoint(sole.y, sole.z, 0f).y;
            Check(Mathf.Abs(Mathf.Min(heel, toe) - view.Rig.position.y) < 0.008f, "Thrust foot contact");
            var pos = rb.position;
            var velocity = rb.linearVelocity;
            var root = ai.transform.position;
            var size = box.size;
            var offset = box.offset;
            var health = hp.CurrentHealth;
            int facing = motor.FacingDirection;
            var cooldown = ai.CooldownRemaining;
            for (int i = 0; i < 100; i++) anim.Step(0.01f);
            Check(rb.position == pos && rb.linearVelocity == velocity && ai.transform.position == root &&
                box.size == size && box.offset == offset && motor.FacingDirection == facing &&
                hp.CurrentHealth == health && ai.State == EnemyState.Attack && ai.AttackStage == Stage.Active &&
                ai.CooldownRemaining == cooldown && target.Hits == 1 && target.Damage == data.baseDamage,
                "Animation cannot change combat or physics");
            for (int i = 0; i < 100 && ai.AttackStage == Stage.Active; i++) yield return tick;
            for (int i = 0; i < Mathf.FloorToInt(attack.RecoverySeconds * 0.6f / dt); i++) yield return tick;
            anim.Step(0f);
            Check(ai.AttackStage == Stage.Recovery && anim.Current.ArmFront > 0f &&
                anim.Current.ArmFront < 22f && target.Hits == 1 && Gripping(view), "Recovery");

            ai.ResetEnemy();
            ai.SetTacticalRandomSource(() => 0f);
            target.Position = hp.Position + Vector2.right;
            bool blocked = ai.NotifyIncomingAttack(target, 1);
            anim.Step(0.25f);
            Check(blocked && ai.State == EnemyState.Block && anim.Current.HeadAngle < -5f &&
                anim.Current.Primary > 10f && Gripping(view), "Block");
            var hit = hp.ReceiveHit(new HitInfo(10, target));
            for (int i = 0; i < 100 && ai.State == EnemyState.Block; i++) yield return tick;
            for (int i = 0; i < Mathf.FloorToInt(attack.WindupSeconds * 0.8f / dt); i++) yield return tick;
            anim.Step(0f);
            Check(hit.WasBlocked && ai.CounterattackCount == 1 && anim.IsCounterattack &&
                ai.AttackStage == Stage.Windup && anim.Current.ArmFront > -12f &&
                anim.Current.Primary > 14f && Gripping(view), "Counterattack");
            for (int i = 0; i < 100 && ai.AttackStage != Stage.Recovery; i++) yield return tick;
            Check(ai.AttackStage == Stage.Recovery && target.Hits == 2 &&
                target.Damage == 2 * data.baseDamage && ai.SuccessfulHitCount == 1, "Single counter hit");

            ai.ResetEnemy();
            target.Position = hp.Position + Vector2.right * (ai.Behavior.RetreatTriggerDistance * 0.8f);
            float start = hp.Position.x;
            for (int i = 0; i < 7; i++) yield return tick;
            anim.Step(0.15f);
            Check(ai.State == EnemyState.Retreat && hp.Position.x < start && motor.FacingDirection == 1 &&
                anim.Current.ShinFront < 0f && anim.Current.BodyAngle > 0f && Gripping(view), "Retreat");
            motor.Face(-1);
            Check(view.Primary.TransformVector(Vector3.right).x < 0f && view.Primary.position.x < view.Body.position.x && Gripping(view),
                "Mirrored grip");
            motor.Face(1);
            Check(view.Primary.TransformVector(Vector3.right).x > 0f && view.Primary.position.x > view.Body.position.x && Gripping(view),
                "Forward grip");
            ai.ResetEnemy();
            hp.ReceiveHit(new HitInfo(5));
            anim.Step(0.01f);
            Check(color.color != Color.white && anim.Current.BodyAngle > 0f && hp.CurrentHealth == hp.MaxHealth - 5,
                "Hurt");
            anim.Step(profile.flashSeconds);
            anim.Step(0f);
            Check(color.color == Color.white, "Tint expires");
            hp.ReceiveHit(new HitInfo(hp.MaxHealth));
            anim.Step(profile.fallSeconds * 0.65f);
            Check(ai.State == EnemyState.Dead && anim.Current.RootAngle < -5f && anim.Current.RootAngle > -90f,
                "Falling");
            anim.Step(profile.fallSeconds);
            var end = view.Primary.position;
            for (int i = 0; i < 120; i++) anim.Step(0.05f);
            Check(anim.Current.RootAngle == -90f && view.Primary.position == end && Gripping(view) &&
                ai.AttackStage == Stage.None && hp.CurrentHealth == 0, "Stable death");
            CheckDeathLifecycle(ai, anim, view);
            ai.ResetEnemy();
            Check(anim.Current.RootAngle == 0f && color.color == Color.white && hp.IsAlive &&
                ai.State == EnemyState.Patrol && !anim.IsCounterattack && Gripping(view), "Reset");
            var rest = view.Primary.localRotation;
            for (int i = 0; i < 500; i++) anim.ApplyPose(anim.Current);
            Check(Quaternion.Angle(rest, view.Primary.localRotation) < 0.01f &&
                view.Body.localPosition == (Vector3)profile.body.offset && Gripping(view), "No pose drift");
            var fallback = ai.transform.Find("Visual/Placeholder Body").GetComponent<SpriteRenderer>();
            view.SetProfile(null);
            anim.Step(0.1f);
            Check(!view.IsBuilt && fallback.enabled, "Missing profile");
            var invalid = Object.Instantiate(profile);
            try
            {
                invalid.head.sprite = null;
                view.SetProfile(invalid);
                anim.Step(0.1f);
                Check(!view.IsBuilt && fallback.enabled, "Invalid profile");
            }
            finally
            {
                Object.Destroy(invalid);
                view.SetProfile(profile);
                anim.ResetVisual();
            }
            Check(view.IsBuilt && !fallback.enabled && Gripping(view), "Profile restored");
        }
    }
}
