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
    public static partial class EnemyLocomotionChecks
    {
        private const string Scene = "Assets/_Game/Tests/Player/Scenes/Scene_PlayerTest.unity";
        private const string Key = "SilentBlade.EnemyLocomotionChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Enemy Locomotion/";
        [MenuItem(Path + "Run All (Play Mode)")]
        public static void Run() => StartChecks("All");

        private static void StartChecks(string suite)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before starting.");
            if (Application.isBatchMode) EditorSceneManager.OpenScene(Scene);
            else if (SceneManager.GetActiveScene().path != Scene || SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("Open the saved Scene_PlayerTest first.");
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
                var guard = Object.FindAnyObjectByType<PlayerSandbox>();
                if (guard != null) guard.StartCoroutine(Observe(Sequence()));
                else
                {
                    Debug.LogError("Missing Enemy Locomotion.");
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
                    Debug.Log($"[Enemy Locomotion] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Enemy Locomotion] FAIL " + description);
            _passed++;
            Debug.Log("[Enemy Locomotion] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            var checks = arena.Run();
            while (checks.MoveNext()) yield return checks.Current;
        }

        private sealed class Arena
        {
            private static readonly string[] Names = { "PossessedGuard", "ShadowStalker", "PlagueExecutioner",
                "LordMalkar", "BoneShieldbearer", "AshWitch", "FallenRoyalGuard", "Valdrin" };
            private static readonly int[] Health = { 100, 115, 140, 180, 165, 160, 195, 240 };
            private static readonly int[] Damage = { 10, 12, 15, 18, 16, 17, 19, 22 };
            private static readonly int[] Elements = { 1, 2, 1, 1, 1, 1, 1, 2 };

            private readonly WaitForFixedUpdate _tick = new WaitForFixedUpdate();
            private readonly PlayerController _hero = Object.FindAnyObjectByType<PlayerController>();
            private PlayerCombatant Hero => _hero.Combatant;
            private EnemyController _ai;
            private EnemyCombatant _hp;
            private EnemyAppearance _view;
            private EnemyAnimator _anim;
            private EnemyMotor2D _motor;
            private EnemyAttackRunner _runner;
            private EnemyVfxController _vfx;
            private BossPhaseController _boss;

            internal Arena()
            {
                Object.FindAnyObjectByType<EnemyController>().gameObject.SetActive(false);
                _hero.GetComponent<PlayerInputBridge>().enabled = false;
            }

            private void Load(string name)
            {
                _hero.AssignTarget(null);
                if (_ai)
                {
                    _ai.gameObject.SetActive(false);
                    Object.Destroy(_ai.gameObject);
                }
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Enemies/{name}.prefab");
                var actor = Object.Instantiate(prefab, new Vector3(0, -1.2f, 0), Quaternion.identity);
                _ai = actor.GetComponent<EnemyController>();
                _hp = actor.GetComponent<EnemyCombatant>();
                _view = actor.GetComponent<EnemyAppearance>();
                _anim = actor.GetComponent<EnemyAnimator>();
                _motor = actor.GetComponent<EnemyMotor2D>();
                _runner = actor.GetComponent<EnemyAttackRunner>();
                _vfx = actor.GetComponent<EnemyVfxController>();
                _boss = actor.GetComponent<BossPhaseController>();
                _motor.SetArenaBounds(-5.65f, 5.65f);
                _hero.AssignTarget(_hp);
                _ai.AssignTarget(Hero);
            }

            private static void Place(Component component, float x)
            {
                var rb = component.GetComponent<Rigidbody2D>();
                Vector2 position = new Vector2(x, rb.position.y);
                component.transform.position = position;
                rb.position = position;
                rb.MovePosition(position);
                Physics2D.SyncTransforms();
            }

            private void Reset(float distance = 1.05f, int side = -1, float origin = 0)
            {
                _ai.ResetEnemy();
                _hero.ResetPlayer();
                _ai.AssignTarget(Hero);
                Place(_ai, origin);
                Place(_hero, origin + side * distance);
                _motor.Face(side);
                _hero.GetComponent<PlayerMotor2D>().Face(-side);
                _ai.SetTacticalRandomSource(() => .99f);
            }

            private void Swing()
            {
                if (!_runner.TryStart(_ai.Behavior.BasicAttack, _ai.Behavior.FollowUpAttacks))
                    throw new InvalidOperationException("Test requires a ready melee or casting sequence.");
            }

            private void Frame(float seconds)
            {
                _runner.Advance(seconds, Hero);
                _anim.Step(seconds);
                _vfx.Step(seconds);
            }


            private float Floor => GameObject.Find("Ground").GetComponent<SpriteRenderer>().bounds.max.y;

            private static Vector2 Foot(Transform shin, Vector3 marker)
            {
                Vector3 heel = shin.TransformPoint(marker.x, marker.z, 0);
                Vector3 toe = shin.TransformPoint(marker.y, marker.z, 0);
                return new Vector2((heel.x + toe.x) * .5f, Mathf.Min(heel.y, toe.y));
            }

            private struct Measurements
            {
                public float Run, Lift, Lowest, Drift, MaximumPhaseStep, Travel, Actual, Speed, Angle, FootJump;
                public int Contacts, FrontSteps, BackSteps, PlantSamples;
            }

            // Run Rigidbody2D steps at the real patrol or chase speed. The AI is disabled
            // only to keep it from chasing/attacking different targets between visual comparisons.
            private IEnumerator Drive(float speed, int direction, int ticks, Action<Measurements> finish)
            {
                var p = _view.Profile;
                float floor = Floor;
                float start = _motor.Position.x, travel = _anim.LocomotionTravel;
                var result = new Measurements { Lowest = float.PositiveInfinity };
                float phase = _anim.LocomotionPhase;
                Vector2 lastFront = Foot(_view.ShinFront, p.frontSole), lastBack = Foot(_view.ShinBack, p.backSole);
                bool priorFront = _anim.FrontFootPlanted, priorBack = _anim.BackFootPlanted;
                for (int i = 0; i < ticks; i++)
                {
                    _motor.StepTowards(direction * 50, speed, Time.fixedDeltaTime);
                    yield return _tick;
                    _anim.Step(0);
                    Vector2 front = Foot(_view.ShinFront, p.frontSole);
                    Vector2 back = Foot(_view.ShinBack, p.backSole);
                    bool frontPlant = _anim.FrontFootPlanted, backPlant = _anim.BackFootPlanted;
                    float nextPhase = _anim.LocomotionPhase;
                    if (i > 6)
                    {
                        result.MaximumPhaseStep = Mathf.Max(result.MaximumPhaseStep, Mathf.Repeat(nextPhase - phase, 1));
                        result.Lowest = Mathf.Min(result.Lowest, Mathf.Min(front.y, back.y) - floor);
                        result.Lift = Mathf.Max(result.Lift, Mathf.Max(front.y, back.y) - floor);
                        result.FootJump = Mathf.Max(result.FootJump, Mathf.Max(Vector2.Distance(front, lastFront),
                            Vector2.Distance(back, lastBack)));
                        if (frontPlant && !priorFront) result.FrontSteps++;
                        if (backPlant && !priorBack) result.BackSteps++;
                        if (frontPlant || backPlant) result.Contacts++;
                        if (_anim.LocomotionWeight > .95f && nextPhase != phase)
                        {
                            if (frontPlant && priorFront)
                            {
                                result.Drift = Mathf.Max(result.Drift, Mathf.Abs(front.x - lastFront.x));
                                result.PlantSamples++;
                            }
                            if (backPlant && priorBack)
                            {
                                result.Drift = Mathf.Max(result.Drift, Mathf.Abs(back.x - lastBack.x));
                                result.PlantSamples++;
                            }
                        }
                    }
                    lastFront = front;
                    lastBack = back;
                    priorFront = frontPlant;
                    priorBack = backPlant;
                    phase = nextPhase;
                }
                result.Run = _anim.LocomotionRun;
                result.Speed = _anim.LocomotionSpeed;
                result.Travel = _anim.LocomotionTravel - travel;
                result.Actual = Mathf.Abs(_motor.Position.x - start);
                result.Angle = _anim.Current.BodyAngle;
                finish(result);
            }

            private void Fixture(float origin = -3.1f)
            {
                Reset(4f, 1, origin);
                Place(_hero, 5f);
                _ai.enabled = false;
                _motor.Face(1);
                _anim.ResetVisual();
            }

            private bool Gripping()
            {
                if (_view.Primary.parent != _view.HandFront ||
                    _view.Secondary && _view.Secondary.parent != _view.HandBack) return false;
                if (!_view.Profile.UsesSharedGrip) return true;
                Vector3 hand = _view.Primary.InverseTransformPoint(_view.HandBack.position);
                return Mathf.Abs(hand.x) < .05f && (!_view.Profile.gripSpacing.Equals(0f)
                    ? Near(hand.y, _view.Profile.gripSpacing, .04f) : hand.y > 0);
            }

            internal IEnumerator Run()
            {
                for (int i = 0; i < Names.Length; i++)
                {
                    string name = Names[i];
                    Load(name);
                    int start = _passed;
                    var p = _view.Profile;
                    string serialized = EditorJsonUtility.ToJson(p);
                    float speed = _ai.Behavior.ChaseSpeed(_hp.OpponentData);
                    float walkSpeed = speed * _ai.Behavior.PatrolSpeedMultiplier;
                    Fixture();
                    for (int n = 0; n < 5; n++) yield return _tick;
                    _anim.Step(.15f);
                    Check(p.locomotion != null && p.locomotion.enabled && _anim.LocomotionWeight == 0 &&
                        _anim.LocomotionTravel == 0 && _vfx.ActiveTrails == 0 && Gripping(), name + " configured and planted idle");

                    Measurements walk = default;
                    var cycle = Drive(walkSpeed, 1, 83, result => walk = result);
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Check(walk.FrontSteps > 0 && walk.BackSteps > 0 && walk.Contacts > 26 &&
                        walk.MaximumPhaseStep < .18f && walk.FootJump < .18f,
                        $"{name} continuous walking and alternating support ({walk.FrontSteps}/{walk.BackSteps})");
                    Check(walk.PlantSamples > 24 && walk.Lowest >= -.022f && walk.Drift <= .055f && walk.Lift >= .041f,
                        $"{name} walk plants and clears the floor (drift {walk.Drift:F4}, floor {walk.Lowest:F4}, lift {walk.Lift:F4})");
                    Check(Near(walk.Actual, walk.Travel, walkSpeed * Time.fixedDeltaTime * 2.1f) &&
                        Near(walk.Speed, walkSpeed, .07f) && walk.Run < .20f,
                        $"{name} distance and speed agree at walk ({walk.Actual:F3}/{walk.Travel:F3})");

                    // Starting from the same walking cycle, increase actual motor speed.
                    Measurements run = default;
                    cycle = Drive(speed, 1, 30, result => run = result);
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Check(run.Run > .78f && run.Angle < walk.Angle - .85f && run.Lift > walk.Lift + .021f &&
                        run.MaximumPhaseStep < .22f, $"{name} continuous walk-to-run with more lift and lean (run {run.Run:F3}, lift {walk.Lift:F3}/{run.Lift:F3}, lean {walk.Angle:F2}/{run.Angle:F2})");
                    Check(run.PlantSamples > 7 && run.Lowest >= -.026f && run.Drift <= .074f &&
                        Near(run.Actual, run.Travel, speed * Time.fixedDeltaTime * 2.1f) && Gripping(),
                        $"{name} running support and equipment (drift {run.Drift:F4}, floor {run.Lowest:F4})");

                    _motor.Stop();
                    for (int n = 0; n < 9; n++) yield return _tick;
                    _anim.Step(.25f);
                    Vector2 stand = _motor.Position;
                    float stoppedPhase = _anim.LocomotionPhase;
                    for (int n = 0; n < 8; n++) yield return _tick;
                    Check(_anim.LocomotionWeight == 0 && _anim.LocomotionPhase == stoppedPhase &&
                        _motor.Position == stand && _vfx.ActiveTrails == 0, name + " stops without winding legs or leaving a trail");

                    Fixture(1.2f);
                    Measurements back = default;
                    cycle = Drive(walkSpeed, -1, 71, result => back = result);
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Check(back.FrontSteps > 0 && back.BackSteps > 0 &&
                        _motor.Position.x < .6f && _motor.FacingDirection == 1 && _anim.LocomotionDirection == -1 &&
                        _anim.LocomotionRun < .15f && back.Lowest >= -.027f,
                        name + " backward gait uses signed actual motion");
                    _motor.Face(-1);
                    cycle = Drive(walkSpeed, -1, 12, _ => { });
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Check(_motor.FacingDirection == -1 && _anim.LocomotionDirection == 1 && Gripping() &&
                        _view.Rig.TransformVector(Vector3.right).x < 0, name + " pivot replants feet and mirrors weapon");

                    _motor.Stop();
                    float edge = _motor.Position.x;
                    float extent = _ai.GetComponent<BoxCollider2D>().bounds.extents.x;
                    _motor.SetArenaBounds(edge - extent, edge + extent);
                    cycle = Drive(speed, -1, 15, _ => { });
                    while (cycle.MoveNext()) yield return cycle.Current;
                    _anim.Step(.25f);
                    Check(Near(_motor.Position.x, edge, .004f) && _anim.LocomotionSpeed < .015f &&
                        _anim.LocomotionWeight == 0, name + " real wall eliminates the gait rather than locking full-speed pose");
                    _motor.SetArenaBounds(-5.65f, 5.65f);

                    Fixture();
                    var profileWithout = Object.Instantiate(p);
                    profileWithout.locomotion = new EnemyLocomotionSettings { enabled = false };
                    _view.SetProfile(profileWithout);
                    Measurements reference = default;
                    cycle = Drive(walkSpeed, 1, 45, r => reference = r);
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Fixture();
                    _view.SetProfile(p);
                    Measurements enabled = default;
                    cycle = Drive(walkSpeed, 1, 45, r => enabled = r);
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Check(Near(reference.Actual, enabled.Actual, .05f) && _hp.CurrentHealth == Health[i] &&
                        _hp.OpponentData.baseDamage == Damage[i] && EditorJsonUtility.ToJson(p) == serialized &&
                        _ai.gameObject.GetComponent<Rigidbody2D>().position == _motor.Position, name + " gait on/off preserves movement and combat data");
                    Object.Destroy(profileWithout);

                    _motor.Stop();
                    Reset(1.05f, 1);
                    _ai.enabled = true;
                    _ai.SetTacticalRandomSource(() => 0f);
                    Check(_ai.NotifyIncomingAttack(Hero, 1), name + " block still accepts frontal telegraph");
                    var block = _hp.ReceiveHit(new HitInfo(10, Hero));
                    _anim.Step(.22f);
                    Check(block.WasBlocked && _anim.State == EnemyState.Block && _vfx.BlockEffects == 1 &&
                        _anim.LocomotionWeight == 0 && Gripping(), name + " block and hurt reactions keep grip and effects");

                    Fixture();
                    cycle = Drive(walkSpeed, 1, 13, _ => { });
                    while (cycle.MoveNext()) yield return cycle.Current;
                    Place(_hero, _motor.Position.x + 1.05f);
                    float weightBefore = _anim.LocomotionWeight;
                    Vector2 frontBefore = Foot(_view.ShinFront, p.frontSole);
                    _motor.Stop();
                    Swing();
                    _anim.Step(0);
                    Check(weightBefore > .6f && _runner.Stage == Stage.Windup && _anim.AttackStage == Stage.Windup &&
                        Vector2.Distance(frontBefore, Foot(_view.ShinFront, p.frontSole)) < .09f &&
                        _vfx.ActiveTrails == 0, $"{name} moving pose transitions into authoritative windup (weight {weightBefore:F3}, foot change {Vector2.Distance(frontBefore, Foot(_view.ShinFront, p.frontSole)):F4}, stage {_runner.Stage}/{_anim.AttackStage})");

                    _runner.Cancel();
                    _hp.ReceiveHit(new HitInfo(999));
                    _anim.Step(1);
                    Vector3 dead = _view.Primary.position;
                    _anim.enabled = false;
                    _anim.enabled = true;
                    _anim.Step(.1f);
                    Check(_anim.Current.RootAngle == -90 && dead == _view.Primary.position && _vfx.ActiveParticles == 0 &&
                        _vfx.ActiveTrails == 0 && !_vfx.AuraVisible, name + " dead rig stays down across re-enable and clears VFX");
                    _ai.ResetEnemy();
                    _anim.Step(0);
                    Check(_hp.IsAlive && _anim.LocomotionPhase == 0 && _anim.LocomotionTravel == 0 &&
                        _anim.Current.RootAngle == 0 && Gripping(), name + " reset restores neutral gait");
                    Debug.Log($"[Locomotion] {name}: {_passed - start} checks passed");
                }
            }
        }
    }
}
