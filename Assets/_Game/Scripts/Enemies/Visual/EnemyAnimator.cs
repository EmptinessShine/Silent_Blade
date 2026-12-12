using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;

namespace SilentBlade.Enemies
{
    // Observe the controller after its physics tick, including on frames with several ticks.
    [DefaultExecutionOrder(100)]
    [DisallowMultipleComponent]
    public sealed class EnemyAnimator : MonoBehaviour
    {
        // All values are local deltas from the profile, never changes to the fighter root.
        public struct Pose
        {
            public Vector2 RootOffset, BodyOffset;
            internal Vector2 BackShoulder, FrontLegOffset, BackLegOffset;
            public float RootAngle, BodyAngle, HeadAngle;
            public float ArmFront, ArmBack, ShinFront, ShinBack;
            public float Primary, Secondary, LiftFront, LiftBack;

            public static Pose Blend(Pose a, Pose b, float t) => new Pose
            {
                RootOffset = Vector2.Lerp(a.RootOffset, b.RootOffset, t),
                BodyOffset = Vector2.Lerp(a.BodyOffset, b.BodyOffset, t),
                FrontLegOffset = Vector2.Lerp(a.FrontLegOffset, b.FrontLegOffset, t),
                BackLegOffset = Vector2.Lerp(a.BackLegOffset, b.BackLegOffset, t),
                RootAngle = Mathf.Lerp(a.RootAngle, b.RootAngle, t),
                BodyAngle = Mathf.Lerp(a.BodyAngle, b.BodyAngle, t),
                HeadAngle = Mathf.Lerp(a.HeadAngle, b.HeadAngle, t),
                ArmFront = Mathf.Lerp(a.ArmFront, b.ArmFront, t),
                ArmBack = Mathf.Lerp(a.ArmBack, b.ArmBack, t),
                ShinFront = Mathf.Lerp(a.ShinFront, b.ShinFront, t),
                ShinBack = Mathf.Lerp(a.ShinBack, b.ShinBack, t),
                Primary = Mathf.Lerp(a.Primary, b.Primary, t),
                Secondary = Mathf.Lerp(a.Secondary, b.Secondary, t),
                LiftFront = Mathf.Lerp(a.LiftFront, b.LiftFront, t),
                LiftBack = Mathf.Lerp(a.LiftBack, b.LiftBack, t)
            };
        }

        private EnemyAppearance _appearance;
        private EnemyLocomotionGait _gait;
        public float LocomotionTravel => _gait.Travel;
        public float LocomotionPhase => _gait.Phase;
        public float LocomotionSpeed => _gait.Speed;
        public float LocomotionWeight => _gait.Weight;
        public float LocomotionRun => _gait.Run;
        public float LocomotionDirection => _gait.Direction;
        public bool FrontFootPlanted => _gait.FrontSupport;
        public bool BackFootPlanted => _gait.BackSupport;
        private BossPhaseController _boss;
        private BossPhase _observedPhase;
        private EnemyShadowTrail _shadowTrail;
        private float _phaseFlash;
        private EnemyController _controller;
        private EnemyCombatant _combatant;
        private EnemyMotor2D _motor;
        private EnemyAttackRunner _attacks;
        private SpriteRenderer _ground;
        private Pose _basePose, _entry, _fallFrom;
        private Stage _stage;
        private int _seenCounters, _seenBlocks, _element = -1;
        private bool _blockedHit;
        private float _breath, _stride, _motion, _lastX, _hurt, _fall;
        private bool _sampled, _dying;

        public Pose Current { get; private set; }
        public bool IsCounterattack { get; private set; }
        public EnemyState State => _controller != null ? _controller.State : EnemyState.Patrol;
        public Stage AttackStage => _attacks != null ? _attacks.Stage : Stage.None;
        public int FacingDirection => _motor != null ? _motor.FacingDirection : 0;

        private void OnEnable()
        {
            _appearance = GetComponent<EnemyAppearance>();
            _boss = GetComponent<BossPhaseController>();
            _observedPhase = _boss ? _boss.Phase : BossPhase.One;
            _phaseFlash = 0f;
            _controller = GetComponent<EnemyController>();
            _combatant = GetComponent<EnemyCombatant>();
            _motor = GetComponent<EnemyMotor2D>();
            _attacks = GetComponent<EnemyAttackRunner>();
            var floor = GameObject.Find("Ground");
            _ground = floor != null && floor.scene == gameObject.scene ? floor.GetComponent<SpriteRenderer>() : null;
            if (_combatant != null) _combatant.HealthChanged += OnHealthChanged;
            // Death can also occur while unsubscribed. Show the final pose before the first frame.
            if (_combatant != null && !_combatant.IsAlive)
            {
                _fall = 1f;
                Step(0f);
                return;
            }
            ResetVisual();
        }

        private void OnDisable()
        {
            if (_combatant != null) _combatant.HealthChanged -= OnHealthChanged;
            _shadowTrail?.Hide();
            if (_combatant == null || _combatant.IsAlive) ResetVisual();
        }

        private void OnHealthChanged(int current, int max)
        {
            if (current == max && max > 0) ResetVisual();
            else if (_appearance != null && _appearance.IsBuilt)
            {
                int blocks = _controller != null ? _controller.SuccessfulBlocks : 0;
                _blockedHit = blocks > _seenBlocks;
                _seenBlocks = blocks;
                _hurt = _appearance.Profile.flashSeconds;
            }
        }

        public void ResetVisual()
        {
            _shadowTrail?.Hide();
            _gait = default;
            Current = _basePose = _entry = _fallFrom = default;
            _breath = _stride = _motion = _hurt = _fall = 0f;
            _dying = _sampled = IsCounterattack = false;
            _observedPhase = _boss ? _boss.Phase : BossPhase.One;
            _phaseFlash = 0f;
            _stage = Stage.None;
            _seenCounters = 0;
            _seenBlocks = 0;
            _blockedHit = false;
            _element = -1;
            if (_appearance == null || !_appearance.IsBuilt) return;
            _appearance.RestoreDefaultPose();
            if (Dual(_appearance.Profile)) _basePose = DualDaggerPoses.Ready(0f);
            if (isActiveAndEnabled) Present(_basePose, 0f);
        }

        private static bool Magic(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.MagicStaff;

        private static bool Shield(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.SwordShield;

        private static bool Inquisitor(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.Inquisitor;

        private static bool CursedKing(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.CursedKing;

        private static bool Sword(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.Greatsword;

        private static bool Heavy(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.HeavyAxe;

        private static bool Dual(EnemyVisualProfile p) =>
            p.animationStyle == EnemyVisualProfile.AnimationStyle.DualDaggers;

        private void ObserveStage()
        {
            var next = AttackStage;
            int count = _controller != null ? _controller.CounterattackCount : 0;
            if (next == Stage.None) IsCounterattack = false;
            else if (count > _seenCounters) IsCounterattack = true;
            _seenCounters = count;
            int element = _attacks != null ? _attacks.CurrentAttackIndex : -1;
            if (_stage == next && _element == element) return;
            bool walkingIntoAction = _stage == Stage.None && next != Stage.None && _gait.Weight > 0;
            _element = element;
            _stage = next;
            _entry = walkingIntoAction ? UnsnappedPose() : _basePose;
        }

        private void FixedUpdate()
        {
            if (_appearance == null || !_appearance.IsBuilt || _motor == null) return;
            ObserveStage();
            float x = _motor.Position.x;
            float dx = _sampled ? (x - _lastX) * FacingDirection : 0f;
            _sampled = true;
            _lastX = x;
            float speed = _combatant != null && _combatant.OpponentData != null
                ? _combatant.OpponentData.chaseSpeed : 0f;
            if (_appearance.Profile.animationStyle != EnemyVisualProfile.AnimationStyle.Default && _controller != null && _controller.Behavior != null && speed > 0f)
                speed = _controller.Behavior.ChaseSpeed(_combatant.OpponentData);
            float maxStep = speed * Time.fixedDeltaTime;
            if (maxStep <= 0f || Mathf.Abs(dx) > maxStep * 1.5f ||
                (State != EnemyState.Patrol && State != EnemyState.Chase && State != EnemyState.Retreat))
                dx = 0f;
            if (_stage != Stage.None) dx = 0f;
            _gait.Sample(_appearance.Profile.locomotion, dx, Time.fixedDeltaTime, FacingDirection);
            _motion = maxStep > 0f ? Mathf.Clamp01(Mathf.Abs(dx) / maxStep) : 0f;
            if (_motion > 0f)
                _stride = Mathf.Repeat(_stride + dx * _appearance.Profile.walkCycleSpeed / speed, 2f * Mathf.PI);
        }

        private void LateUpdate() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (!isActiveAndEnabled || _appearance == null || !_appearance.IsBuilt)
            {
                _shadowTrail?.Hide();
                return;
            }
            var profile = _appearance.Profile;
            dt = Mathf.Max(0f, dt);
            ObserveStage();
            float flash = profile.flashSeconds > 0f ? Mathf.Clamp01(_hurt / profile.flashSeconds) : 0f;
            _hurt = Mathf.Max(0f, _hurt - dt);
            if (State == EnemyState.Dead || (_combatant != null && !_combatant.IsAlive))
            {
                if (!_dying)
                {
                    _fallFrom = _gait.Weight > 0 ? UnsnappedPose() : _basePose;
                    _dying = true;
                }
                _fall = Mathf.Min(1f, _fall + dt / profile.fallSeconds);
                var down = new Pose
                {
                    RootAngle = -90f, RootOffset = Vector2.up * profile.fallenHeight,
                    HeadAngle = -10f, ArmFront = -10f, Primary = 83f,
                    ShinFront = -14f, ShinBack = 13f
                };
                // At -90 degrees local +X points into the floor. Fold the free arm
                // and keep independent equipment alongside the fallen body.
                if (_appearance.Secondary != null)
                {
                    down.ArmBack = -profile.armBack.restAngle - 5f;
                    down.Secondary = Mathf.DeltaAngle(profile.secondaryEquipment.restAngle - 5f, -6f);
                    down.Primary = Mathf.DeltaAngle(profile.armFront.restAngle + down.ArmFront
                        + profile.primaryEquipment.restAngle, 160f);
                }
                var fall = Magic(profile) ? MagicStaffPoses.Fall(profile, _fallFrom, _fall)
                    : Shield(profile) ? SwordShieldPoses.Fall(profile, _fallFrom, _fall)
                    : CursedKing(profile) ? GreatswordPoses.Fall(profile, _fallFrom, _fall)
                    : Inquisitor(profile) ? InquisitorPoses.Fall(profile, _fallFrom, _fall)
                    : Sword(profile) ? GreatswordPoses.Fall(profile, _fallFrom, _fall)
                    : Heavy(profile) ? HeavyAxePoses.Fall(profile, _fallFrom, _fall)
                    : Dual(profile) ? DualDaggerPoses.Fall(_fallFrom, down, _fall)
                    : Pose.Blend(_fallFrom, down, Mathf.SmoothStep(0f, 1f, _fall * _fall));
                if (profile.vfx != null && _fall > 0f && _fall < 1f)
                {
                    float settle = Mathf.Sin(_fall * Mathf.PI) * profile.vfx.motionWeight;
                    fall.HeadAngle -= 5f * settle;
                    fall.ShinBack += 6f * settle;
                }
                Present(fall, Mathf.Min(flash, 1f - _fall));
                return;
            }

            _breath = Mathf.Repeat(_breath + dt * 2.8f, 2f * Mathf.PI);
            if ((Inquisitor(profile) || CursedKing(profile)) && _boss && _boss.Phase != _observedPhase)
            {
                _observedPhase = _boss.Phase;
                _phaseFlash = _observedPhase == BossPhase.Two ? .35f : 0f;
            }
            bool movingState = State == EnemyState.Patrol || State == EnemyState.Chase || State == EnemyState.Retreat;
            _gait.Blend(dt, _stage == Stage.None && movingState);
            var stance = Stance(profile);
            if (_stage != Stage.None && _controller != null && _controller.Behavior != null)
                _basePose = AttackPose(profile, stance);
            else
                _basePose = Pose.Blend(_basePose, stance, 1f - Mathf.Exp(-profile.poseSmoothing * dt));

            var pose = _basePose;
            if (_stage == Stage.None && _phaseFlash > 0f)
                pose.BodyAngle += 14f * (_phaseFlash / .35f);
            bool reduced = Dual(profile) || Shield(profile) ? _blockedHit : State == EnemyState.Block;
            float recoil = flash * flash * (reduced ? 0.28f : 1f);
            if (Dual(profile))
            {
                pose.ArmFront -= 12f * recoil;
                pose.ArmBack -= 8f * recoil;
                pose.Primary += 14f * recoil;
                if (reduced) flash *= 0.45f;
            }
            if (Shield(profile) && reduced) flash *= 0.35f;
            pose.HeadAngle += recoil * 9f;
            pose.BodyAngle += recoil * 4f;
            pose.BodyOffset.x -= recoil * 0.036f;
            EnemyPosePolish.Apply(ref pose, profile, _attacks, State, _breath, _stride, _motion, recoil);
            Present(pose, flash, _stage == Stage.None && _gait.Weight > 0, recoil);
            _phaseFlash = Mathf.Max(0f, _phaseFlash - dt);
        }

        private Pose Stance(EnemyVisualProfile profile)
        {
            if (Magic(profile)) return MagicStaffPoses.Stance(profile, State, _breath, _stride, _motion);
            if (Shield(profile)) return SwordShieldPoses.Stance(profile, State, _breath, _stride, _motion);
            if (CursedKing(profile)) return CursedKingPoses.Stance(profile, State, _breath, _stride, _motion,
                _observedPhase == BossPhase.Two);
            if (Inquisitor(profile)) return InquisitorPoses.Stance(profile, State, _breath, _stride, _motion,
                _observedPhase == BossPhase.Two);
            if (Sword(profile)) return GreatswordPoses.Stance(profile, State, _breath, _stride, _motion);
            if (Heavy(profile)) return HeavyAxePoses.Stance(profile, State, _breath, _stride, _motion);
            if (Dual(profile)) return DualDaggerPoses.Stance(profile, State, _breath, _stride, _motion);
            if (State == EnemyState.Block)
                return new Pose { BodyAngle = 4f, HeadAngle = -10f, ArmFront = 12f,
                    Primary = 13f, BodyOffset = new Vector2(-0.035f, -0.025f) };

            float breath = Mathf.Sin(_breath);
            float swing = Mathf.Sin(_stride) * Mathf.Sqrt(_motion);
            float lean = State == EnemyState.Retreat ? 5f : State == EnemyState.Chase ? -6f : -2f;
            float lift = 0.035f * Mathf.Cos(_stride) * _motion;
            float arm = breath * 1.2f - swing * 4f;
            return new Pose
            {
                BodyOffset = Vector2.up * (breath * profile.breathingAmplitude + 0.016f * swing * swing),
                BodyAngle = lean * _motion, HeadAngle = -lean * _motion * 0.7f - breath,
                LiftFront = Mathf.Max(0f, lift), LiftBack = Mathf.Max(0f, -lift),
                ShinFront = swing * profile.strideDegrees, ShinBack = -swing * profile.strideDegrees,
                ArmFront = arm, ArmBack = -arm, Primary = -arm + swing * 1.5f + breath
            };
        }

        private Pose AttackPose(EnemyVisualProfile profile, Pose stance)
        {
            if (Magic(profile)) return MagicStaffPoses.Cast(_attacks, _entry, stance, profile.thrustReach);
            if (Shield(profile)) return SwordShieldPoses.Attack(_attacks, _entry, stance, IsCounterattack, profile.thrustReach);
            if (CursedKing(profile)) return CursedKingPoses.Attack(_attacks, _entry, stance, profile.thrustReach, IsCounterattack);
            if (Inquisitor(profile)) return InquisitorPoses.Attack(_attacks, _entry, stance, profile.thrustReach,
                IsCounterattack);
            if (Sword(profile)) return GreatswordPoses.Attack(_attacks, _entry, stance, profile.thrustReach);
            if (Heavy(profile)) return HeavyAxePoses.Attack(_attacks, _entry, stance, profile.thrustReach);
            if (Dual(profile))
                return DualDaggerPoses.Attack(_attacks, _entry, stance, IsCounterattack, profile.thrustReach);
            // The runner alone decides phase transitions. Only interpolate within the observed phase.
            float progress = _attacks.StageProgress;
            if (_stage == Stage.Windup)
            {
                var ready = new Pose
                {
                    BodyOffset = new Vector2(-profile.thrustReach * 0.65f, -0.025f),
                    BodyAngle = 5f, HeadAngle = -8f,
                    ArmFront = IsCounterattack ? -9f : -21f, Primary = IsCounterattack ? 18f : 8f
                };
                float t = progress;
                var draw = Pose.Blend(_entry, ready, Mathf.SmoothStep(0f, 1f, t * 1.35f));
                // Begin accelerating out of the held pose just before the phase boundary.
                return Pose.Blend(draw, Thrust(profile, 0f), 0.42f * Mathf.SmoothStep(0f, 1f, (t - 0.8f) * 5f));
            }
            if (_stage == Stage.Active)
            {
                // Contact can occur on the first Active tick. Extend immediately, then follow through.
                float follow = Mathf.Sin(Mathf.PI * progress);
                return Thrust(profile, follow);
            }
            return Pose.Blend(_entry, stance, Mathf.SmoothStep(0f, 1f, progress));
        }

        private static Pose Thrust(EnemyVisualProfile p, float follow) => new Pose
        {
            BodyOffset = new Vector2(p.thrustReach * (1f + follow * 0.18f), -0.018f),
            BodyAngle = -9f, HeadAngle = 6f, ArmFront = 26f + 3f * follow,
            Primary = -42f - 3f * follow, ShinFront = 6f, ShinBack = -7f
        };

        // Evaluate the lower end of the sole segment in rig space without reading last frame's transforms.
        private static float SoleY(EnemyVisualProfile.Part shin, Vector3 sole, float angle, float lift, float tilt, Vector2 offset)
        {
            float radians = (angle + shin.restAngle) * Mathf.Deg2Rad + tilt;
            float sin = Mathf.Sin(radians);
            return (shin.offset.x + offset.x) * Mathf.Sin(tilt) + (shin.offset.y + offset.y + lift) * Mathf.Cos(tilt)
                + Mathf.Min(sole.x * sin, sole.y * sin) + sole.z * Mathf.Cos(radians);
        }

        private float FloorOffset(EnemyVisualProfile profile)
        {
            if (!_ground || profile.groundSnapLimit <= 0) return 0;
            float offset = _ground.bounds.max.y - transform.position.y;
            return Mathf.Abs(offset) <= profile.groundSnapLimit ? offset : 0;
        }

        private Pose UnsnappedPose()
        {
            var pose = Current;
            if (_appearance && _appearance.Profile) pose.RootOffset.y -= FloorOffset(_appearance.Profile);
            return pose;
        }

        private void Present(Pose pose, float flash, bool locomotion = false, float recoil = 0)
        {
            var p = _appearance.Profile;
            float localHeight = pose.RootOffset.y;
            pose.RootOffset.y += FloorOffset(p);
            if (p.frontSole.z < 0f && p.backSole.z < 0f && pose.RootAngle > -75f)
            {
                float tilt = (pose.BodyAngle + p.body.restAngle + pose.RootAngle) * Mathf.Deg2Rad;
                float low = Mathf.Min(SoleY(p.shinFront, p.frontSole, pose.ShinFront, pose.LiftFront, tilt, pose.FrontLegOffset),
                    SoleY(p.shinBack, p.backSole, pose.ShinBack, pose.LiftBack, tilt, pose.BackLegOffset));
                Vector2 hip = p.body.offset + pose.BodyOffset;
                float root = pose.RootAngle * Mathf.Deg2Rad;
                float contact = low + hip.x * Mathf.Sin(root) + hip.y * Mathf.Cos(root);
                // Keep the origin at the scene floor. Transfer stance corrections to the hip.
                if (p.animationStyle != EnemyVisualProfile.AnimationStyle.Default)
                {
                    if (!_dying) pose.BodyOffset.y -= contact + 0.002f;
                    else pose.RootOffset.y += Mathf.Max(0f, -contact - localHeight);
                }
                else if (!_dying) pose.BodyOffset.y += Mathf.Max(0f, -contact - 0.004f);
                else pose.RootOffset.y += Mathf.Max(0f, -contact - p.fallenHeight * (-pose.RootAngle / 90f));
            }
            if (locomotion && p.locomotion != null && p.locomotion.enabled)
                _gait.Solve(ref pose, p, transform.position.x, recoil);
            if (p.UsesSharedGrip) AlignGrip(ref pose, p, locomotion);
            bool cursed = CursedKing(p);
            bool transit = cursed && !_dying && _stage == Stage.Reposition;
            float displacement = 0f;
            if (transit)
            {
                float progress = Mathf.SmoothStep(0, 1, _attacks.StageProgress);
                displacement = Mathf.Lerp(_attacks.RepositionOrigin, _attacks.RepositionDestination, progress)
                    - _motor.Position.x;
                pose.RootOffset.x += displacement * FacingDirection;
            }
            ApplyPose(pose);
            if (transit)
            {
                _shadowTrail ??= new EnemyShadowTrail();
                _shadowTrail.Draw(_appearance, transform, displacement, _attacks.StageProgress);
            }
            else _shadowTrail?.Hide();

            Color tint = Color.white;
            if (Inquisitor(p) && !_dying && _observedPhase == BossPhase.Two)
            {
                bool windingFlame = _stage == Stage.Windup &&
                    _attacks.CurrentAttackDefinition?.Delivery == SilentBlade.Data.AttackDelivery.Projectile;
                float flare = Mathf.Max(_phaseFlash / .35f, windingFlame ? _attacks.StageProgress : 0f);
                tint = Color.Lerp(new Color(1f, .82f, .80f), new Color(1f, .46f, .44f), flare);
            }
            if (cursed && !_dying && _observedPhase == BossPhase.Two)
            {
                float cue = _stage == Stage.Prepare ? _attacks.StageProgress : 0f;
                tint = Color.Lerp(new Color(.82f, .72f, 1f), new Color(.74f, .38f, 1f),
                    Mathf.Max(cue, _phaseFlash / .35f));
                if (transit) tint.a = .42f;
            }
            Color color = Color.Lerp(tint, p.damageTint, flash);
            if (transit) color.a = tint.a;
            _appearance.SetTint(color);
        }

        // Intersect the shaft line with the arc reachable by the rear hand in body space.
        // The forward intersection keeps the arm rigid and lets its grip slide along the shaft.
        private static void AlignGrip(ref Pose pose, EnemyVisualProfile p, bool locomotion)
        {
            float front = p.armFront.restAngle + pose.ArmFront;
            Vector2 grip = p.armFront.offset + (Vector2)(Quaternion.Euler(0f, 0f, front) *
                (p.handFront + p.primaryEquipment.offset));
            Vector2 axis = Quaternion.Euler(0f, 0f, front + p.primaryEquipment.restAngle + pose.Primary) * Vector3.up;
            Vector2 delta = grip - p.armBack.offset;
            if (p.gripSpacing > 0f)
            {
                // Let the hidden shoulder follow the fixed grip, keeping the arm rigid.
                Vector2 toHand = delta + axis * (p.gripSpacing * p.primaryScale);
                pose.ArmBack = Mathf.DeltaAngle(p.armBack.restAngle, Vector2.SignedAngle(p.handBack, toHand));
                pose.BackShoulder = toHand - toHand.normalized * p.handBack.magnitude;
                return;
            }
            float along = Vector2.Dot(delta, axis);
            float radius = p.handBack.magnitude;
            if (radius < 0.0001f) return;
            float reach = Mathf.Sqrt(Mathf.Max(0f, radius * radius - delta.sqrMagnitude + along * along));
            float spacing = locomotion ? Mathf.Clamp(reach - along, .08f, 1.05f) : reach - along;
            Vector2 arm = delta + axis * spacing;
            if (locomotion) pose.BackShoulder = arm - arm.normalized * radius;
            pose.ArmBack = Mathf.DeltaAngle(p.armBack.restAngle, Vector2.SignedAngle(p.handBack, arm));
        }

        public void ApplyPose(Pose pose)
        {
            var rig = _appearance;
            if (!isActiveAndEnabled || rig == null || !rig.IsBuilt) return;
            Current = pose;
            var profile = rig.Profile;
            rig.Rig.SetLocalPositionAndRotation(pose.RootOffset, Quaternion.Euler(0f, 0f, pose.RootAngle));
            rig.Body.localPosition = profile.body.offset + pose.BodyOffset;
            Rotate(rig.Body, profile.body, pose.BodyAngle);
            Rotate(rig.Head, profile.head, pose.HeadAngle);
            Rotate(rig.ArmFront, profile.armFront, pose.ArmFront);
            if (profile.UsesSharedGrip)
                rig.ArmBack.localPosition = profile.armBack.offset + pose.BackShoulder;
            Rotate(rig.ArmBack, profile.armBack, pose.ArmBack);
            rig.ShinFront.localPosition = profile.shinFront.offset + Vector2.up * pose.LiftFront + pose.FrontLegOffset;
            rig.ShinBack.localPosition = profile.shinBack.offset + Vector2.up * pose.LiftBack + pose.BackLegOffset;
            Rotate(rig.ShinFront, profile.shinFront, pose.ShinFront);
            Rotate(rig.ShinBack, profile.shinBack, pose.ShinBack);
            Rotate(rig.Primary, profile.primaryEquipment, pose.Primary);
            Rotate(rig.Secondary, profile.secondaryEquipment, pose.Secondary);
        }

        private static void Rotate(Transform node, EnemyVisualProfile.Part part, float delta)
        {
            if (node != null) node.localRotation = Quaternion.Euler(0f, 0f, part.restAngle + delta);
        }
    }
}
