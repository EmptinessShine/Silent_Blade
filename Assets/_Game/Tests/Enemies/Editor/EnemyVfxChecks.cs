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
    public static partial class EnemyVfxChecks
    {
        private const string Scene = "Assets/_Game/Tests/Player/Scenes/Scene_PlayerTest.unity";
        private const string Key = "SilentBlade.EnemyVfxChecks";
        private static int _passed;

        private const string Path = "Silent Blade/Tests/Enemy VFX/";
        [MenuItem(Path + "Gameplay Equivalence")] public static void EquivalenceOnly() => StartChecks("Equivalence");
        [MenuItem(Path + "Effects and Lifecycle")] public static void EffectsOnly() => StartChecks("Effects");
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
                    Debug.LogError("Missing Enemy VFX.");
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
                    Debug.Log($"[Enemy VFX] {_passed}/{_passed} checks passed.");
                    SessionState.SetInt(Key, 0);
                    break;
                }
                yield return sequence.Current;
            }
            EditorApplication.ExitPlaymode();
        }

        private static void Check(bool ok, string description)
        {
            if (!ok) throw new InvalidOperationException("[Enemy VFX] FAIL " + description);
            _passed++;
            Debug.Log("[Enemy VFX] PASS " + description);
        }

        private static bool Near(float a, float b, float tolerance = 0.002f) => Mathf.Abs(a - b) <= tolerance;

        private static IEnumerator Sequence()
        {
            var tick = new WaitForFixedUpdate();
            yield return tick;
            var arena = new Arena();
            string suite = SessionState.GetString(Key + ".suite", "All");
            SessionState.EraseString(Key + ".suite");
            if (suite == "All" || suite == "Equivalence")
            {
                var checks = arena.Equivalence();
                while (checks.MoveNext()) yield return checks.Current;
            }
            if (suite == "All" || suite == "Effects")
            {
                var checks = arena.Effects();
                while (checks.MoveNext()) yield return checks.Current;
            }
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

            private int[] Trace(bool visible, bool flight)
            {
                _vfx.enabled = visible;
                Reset(flight ? 3f : 1.05f);
                Swing();
                int stageSignature = 0, damaged = 0;
                void Count(HitResult _) => damaged++;
                Hero.Damaged += Count;
                for (int frame = 0; frame < 230; frame++)
                {
                    Frame(.01f);
                    var shot = _runner.LatestProjectile;
                    if (shot) shot.Step(.01f);
                    unchecked
                    {
                        stageSignature = stageSignature * 31 + (int)_runner.Stage;
                        stageSignature = stageSignature * 31 + _runner.CurrentAttackIndex;
                        stageSignature = stageSignature * 31 + BitConverter.SingleToInt32Bits(_runner.StageProgress);
                        stageSignature = stageSignature * 31 + BitConverter.SingleToInt32Bits(_runner.CooldownRemaining);
                    }
                }
                Hero.Damaged -= Count;
                return new[] { stageSignature, damaged, Hero.CurrentHealth, _hp.CurrentHealth, _runner.SuccessfulHitCount,
                    _runner.CompletedSequenceCount, _runner.ReleasedProjectileCount, _runner.ActiveProjectileCount };
            }

            internal IEnumerator Equivalence()
            {
                int start = _passed;
                for (int i = 0; i < Names.Length; i++)
                {
                    string name = Names[i];
                    Load(name);
                    Reset();
                    var settings = _view.Profile.vfx;
                    string asset = EditorJsonUtility.ToJson(_view.Profile);
                    Check(_view.IsBuilt && _vfx && settings != null && settings.halo && settings.spark &&
                        settings.streak && settings.flame && _hp.CurrentHealth == Health[i] &&
                        _hp.OpponentData.baseDamage == Damage[i], name + " authored assets and original stats");
                    bool flight = settings.flightStyle == EnemyVfxSettings.FlightStyle.Magic;
                    int[] without = Trace(false, flight), with = Trace(true, flight);
                    Check(System.Linq.Enumerable.SequenceEqual(without, with) && with[1] == Elements[i] &&
                        with[2] == 100 - Elements[i] * Damage[i] && with[3] == Health[i] &&
                        with[4] == Elements[i] && with[5] == 1 && with[6] == (flight ? 1 : 0) && with[7] == 0,
                        name + " identical timed combat, hit events and HP with VFX off/on");

                    var behavior = _ai.Behavior;
                    float range = behavior.AttackRange(_hp.OpponentData);
                    float acquisition = behavior.DetectionRange;
                    float chaseDistance = (range + acquisition) * .5f;
                    Reset(chaseDistance);
                    float x = _motor.Position.x;
                    yield return _tick;
                    Check(_ai.State == EnemyState.Chase &&
                        Near(x - _motor.Position.x, behavior.ChaseSpeed(_hp.OpponentData) * Time.fixedDeltaTime, .012f),
                        name + " chase displacement and state");

                    Reset(1.05f);
                    _ai.SetTacticalRandomSource(() => .0f);
                    bool offered = _ai.NotifyIncomingAttack(Hero, 1);
                    var hit = _hp.ReceiveHit(new HitInfo(15, Hero));
                    int applied = (int)Math.Round(15 * (1d - behavior.BlockDamageReduction), MidpointRounding.AwayFromZero);
                    Check(offered && hit.WasBlocked && hit.DamageApplied == applied &&
                        _hp.CurrentHealth == Health[i] - applied && _vfx.BlockEffects == 1 && _vfx.IncomingEffects == 1,
                        name + " defense and block sparks preserve HP outcome");
                    Check(EditorJsonUtility.ToJson(_view.Profile) == asset, name + " retains shared visual asset values");
                }
                Debug.Log($"[VFX Equivalence] {_passed - start} checks passed.");
            }

            internal IEnumerator Effects()
            {
                int start = _passed;
                Load("ShadowStalker");
                Reset();
                _vfx.Step(0);
                Check(_vfx.TrailCapacity == 10 && _vfx.ParticleCapacity == 16 && _vfx.ActiveTrails == 0,
                    "Bounded pools with no idle trails");
                Vector2 tip = _vfx.PrimaryTip;
                Vector2 rear = _vfx.SecondaryTip;
                _motor.Face(1);
                _anim.ResetVisual();
                Check(Near(tip.x, -_vfx.PrimaryTip.x) && Near(rear.x, -_vfx.SecondaryTip.x),
                    "Both tip samples mirror with the actual equipment transforms");
                Reset();
                Swing();
                Frame(.18f);
                Check(_vfx.ActiveTrails == 0 && _vfx.ContactEffects == 0, "Windup cannot produce a trail or splash");
                bool first = false, second = false, fading = false;
                for (int i = 0; i < 100; i++)
                {
                    Frame(.01f);
                    if (_runner.Stage == Stage.Active && _vfx.ActiveTrails > 0)
                    {
                        first |= _runner.CurrentAttackIndex == 0;
                        second |= _runner.CurrentAttackIndex == 1;
                    }
                    fading |= _runner.Stage == Stage.Recovery && _vfx.ActiveTrails > 0;
                }
                Check(first && second && fading, "Both dagger strikes leave trails and fade in Recovery");
                Check(_vfx.ContactEffects == 2 && Hero.CurrentHealth == 76 && _vfx.ActiveTrails == 0,
                    "One burst per confirmed hit and no trails after completion");

                Reset(4);
                Swing();
                Frame(1.1f);
                Check(Hero.CurrentHealth == 100 && _vfx.ContactEffects == 0 && _vfx.BlockEffects == 0,
                    "Miss produces no contact burst");
                Reset();
                _hero.SetHeldBlock(true);
                _hero.Tick(0);
                Swing();
                Frame(1.1f);
                Check(Hero.CurrentHealth == 92 && _vfx.BlockEffects == 2 && _vfx.ContactEffects == 0,
                    "Blocked outcomes get only the block effect");

                for (int i = 0; i < 8; i++) { _vfx.enabled = false; _vfx.enabled = true; }
                Reset();
                _vfx.Step(0);
                Swing();
                Frame(1.1f);
                Check(_vfx.ContactEffects == 2, "Re-enable does not duplicate contact subscribers");
                int peak = 0;
                for (int i = 0; i < 24; i++)
                {
                    Reset();
                    Swing();
                    for (int sample = 0; sample < 88; sample++)
                    {
                        Frame(.01f);
                        peak = Mathf.Max(peak, _vfx.ActiveParticles);
                    }
                }
                Check(_vfx.AllocatedPoolSprites <= _vfx.ParticleCapacity + _vfx.TrailCapacity &&
                    peak > 0 && peak <= _vfx.ParticleCapacity, "24 cycles stay within the configured allocations");
                var rig = _view.Rig;
                int children = rig.GetComponentsInChildren<SpriteRenderer>(true).Length;
                for (int i = 0; i < 12; i++) _view.Build();
                Check(_view.Rig == rig && children == rig.GetComponentsInChildren<SpriteRenderer>(true).Length,
                    "Repeated appearance setup does not duplicate visual rig");
                Reset();
                Check(_vfx.ActiveTrails == 0 && _vfx.ActiveParticles == 0 && _vfx.ContactEffects == 0, "Reset clears every temporary effect");
                Swing();
                Frame(.27f);
                _hp.ReceiveHit(new HitInfo(999));
                Check(_vfx.ActiveParticles == 0 && _vfx.ActiveTrails == 0 && !_vfx.CueVisible && !_vfx.AuraVisible,
                    "Death hides the effects immediately");
                _anim.Step(1);
                Vector3 tipAtDeath = _view.Primary.position;
                for (int i = 0; i < 4; i++) { _anim.enabled = false; _anim.enabled = true; _anim.Step(.05f); }
                Check(_view.Primary.position == tipAtDeath && _anim.Current.RootAngle == -90, "Completed death pose and weapon stay stable");

                Reset();
                var original = _view.Profile;
                var optional = Object.Instantiate(original);
                optional.vfx = new EnemyVfxSettings();
                _view.SetProfile(optional);
                Swing();
                Frame(1.1f);
                Check(Hero.CurrentHealth == 76 && _vfx.ContactEffects == 0 && _vfx.ActiveParticles == 0,
                    "Missing VFX sprites fall back without changing gameplay");
                _view.SetProfile(original);
                Object.Destroy(optional);

                Load("AshWitch");
                Reset(3);
                Swing();
                Frame(.52f);
                Check(_vfx.CueVisible && _vfx.ReleaseEffects == 0 && Hero.CurrentHealth == 100,
                    "Crystal charges during real Windup without release");
                Frame(.14f);
                var orb = _runner.LatestProjectile;
                Check(orb && _vfx.ActiveFlights == 1 && _vfx.ReleaseEffects == 1 && !_vfx.CueVisible &&
                    Near(orb.VisualHalfSize, .12f) && Hero.CurrentHealth == 100, "One orb release drives live layers");
                orb.Step(1f);
                Check(!orb.IsAlive && Hero.CurrentHealth == 83 && _vfx.ActiveFlights == 0 &&
                    _vfx.ProjectileImpacts == 1 && _vfx.ContactEffects == 1, "Actual orb contact drives impact once");
                Reset(3);
                Place(_hero, 4f);
                Swing();
                Frame(.66f);
                orb = _runner.LatestProjectile;
                orb.Step(3f);
                Check(!orb.IsAlive && Hero.CurrentHealth == 100 && _vfx.ProjectileImpacts == 0 &&
                    _vfx.ActiveFlights == 0, "Flight limit or wall removal cannot create an impact");
                Reset(3);
                Swing();
                Frame(.66f);
                _ai.AssignTarget(null);
                Check(_runner.ActiveProjectileCount == 0 && _vfx.ActiveFlights == 0 &&
                    _vfx.ProjectileImpacts == 0, "Cancellation clears projectile decorations synchronously");
                Reset(3);
                Swing();
                Frame(.66f);
                orb = _runner.LatestProjectile;
                Hero.ReceiveHit(new HitInfo(100));
                orb.Step(.04f);
                Check(!orb.IsAlive && _vfx.ActiveFlights == 0 && _vfx.ProjectileImpacts == 0,
                    "Dead target clears the shot without a contact flash");

                Reset(3);
                var scene = SceneManager.CreateScene("Enemy VFX Cleanup");
                SceneManager.MoveGameObjectToScene(_ai.gameObject, scene);
                Swing();
                Frame(.66f);
                orb = _runner.LatestProjectile;
                Transform root = _ai.transform.Find("Enemy VFX");
                Check(orb && root && orb.gameObject.scene == scene && root.gameObject.scene == scene, "Projectile and pool belong to the owner scene");
                yield return SceneManager.UnloadSceneAsync(scene);
                Check(!orb && !root && !_ai, "Unloading owner scene leaves no projectile or effects");

                Load("BoneShieldbearer");
                Reset();
                _ai.SetTacticalRandomSource(() => 0);
                Check(_ai.NotifyIncomingAttack(Hero, 1), "Dummy opportunity enters real shield block");
                var shieldPosition = _view.Secondary.position;
                var blocked = _hp.ReceiveHit(new HitInfo(15, Hero));
                bool nearShield = false;
                foreach (var sprite in _ai.transform.Find("Enemy VFX").GetComponentsInChildren<SpriteRenderer>())
                    nearShield |= sprite.enabled && Vector2.Distance(sprite.transform.position, shieldPosition) < .1f;
                Check(blocked.WasBlocked && _vfx.BlockEffects == 1 && nearShield, "Incoming sparks originate at shield");

                Load("LordMalkar");
                Reset(3.6f);
                _hp.ReceiveHit(new HitInfo(90));
                _vfx.Step(0);
                Check(_boss.Phase == BossPhase.One && _vfx.PhasePulses == 0 && !_vfx.AuraVisible, "Exactly half HP shows no phase effect");
                _hp.ReceiveHit(new HitInfo(1));
                _vfx.Step(0);
                Check(_vfx.PhasePulses == 1 && _vfx.AuraVisible, "One transition pulse and persistent aura");
                _vfx.enabled = false;
                Check(!_vfx.AuraVisible && _vfx.ActiveParticles == 0, "Disable hides aura and transient particles");
                _vfx.enabled = true;
                _vfx.Step(0);
                Check(_vfx.AuraVisible && _vfx.PhasePulses == 1, "Re-enable restores aura without replay");
                yield return _tick;
                Frame(.63f);
                Check(_runner.IsSpecial && _vfx.CueVisible && _vfx.ReleaseEffects == 0, "Dark Flame Wave charge follows authoritative Windup");
                Frame(.19f);
                var flame = _runner.LatestProjectile;
                Check(flame && Near(flame.VisualHalfSize, .22f) && _vfx.ActiveFlights == 1 && _vfx.ReleaseEffects == 1,
                    "Dark Flame Wave uses 4 visual layers without resizing hitbox");
                flame.Step(1f);
                Check(_vfx.ActiveFlights == 0 && _vfx.ProjectileImpacts == 1 && Hero.CurrentHealth == 82,
                    "Fire contact burst matches real damage");
                Reset();
                Check(_vfx.PhasePulses == 0 && !_vfx.AuraVisible, "Reset clears phase presentation");
                _hp.ReceiveHit(new HitInfo(999));
                _vfx.Step(0);
                Check(_vfx.PhasePulses == 0 && !_vfx.AuraVisible, "Lethal damage cannot trigger a phase effect");

                Load("Valdrin");
                Reset(3.6f);
                _hp.ReceiveHit(new HitInfo(121));
                yield return _tick;
                Frame(.20f);
                Check(_runner.Stage == Stage.Prepare && _vfx.CueVisible && _vfx.LandingEffects == 0, "Violet preparation follows Prepare");
                Frame(.35f);
                var shadow = _ai.transform.Find("ShadowEcho1").GetComponent<SpriteRenderer>();
                Check(_runner.Stage == Stage.Reposition && shadow.enabled && Hero.CurrentHealth == 100 &&
                    _vfx.LandingEffects == 0, "Transit reuses the shadow trail and does not make a landing flash");
                Frame(.09f);
                Check(_runner.Stage == Stage.Windup && !shadow.enabled && _vfx.LandingEffects == 1 &&
                    Hero.CurrentHealth == 100, "Validated landing alone produces one flash");
                _vfx.Step(.01f);
                Check(_vfx.LandingEffects == 1, "Landing flash cannot repeat on subsequent samples");
                Reset(3.6f, -1, -1.65f);
                _hp.ReceiveHit(new HitInfo(121));
                yield return _tick;
                Frame(.47f);
                Check(_runner.LastRepositionResult == RepositionResult.OutsideArena && _vfx.LandingEffects == 0 &&
                    !_vfx.CueVisible && !shadow.enabled && Hero.CurrentHealth == 100, "Canceled landing clears cues and creates no flash");
                Debug.Log($"[VFX Effects] {_passed - start} checks passed.");
            }
        }
    }
}
