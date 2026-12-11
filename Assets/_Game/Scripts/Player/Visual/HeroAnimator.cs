using SilentBlade.Combat.Prototype;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Procedural animation for the cut-out hero: reads PlayerController's state each frame
    /// and eases the rig joints toward a pose (idle breathing, walk cycle, attack windup / swing,
    /// block, stagger, fall). Pure visuals: it never changes combat state.
    /// </summary>
    [RequireComponent(typeof(HeroAppearance))]
    public sealed class HeroAnimator : MonoBehaviour
    {
        /// <summary>Joint angles in degrees (arms: 0 = hanging down, + = raised forward) and offsets in units.</summary>
        public struct Pose
        {
            public float RootAngle, RootY, BodyAngle, BodyY, HeadAngle;
            public float ArmFront, ArmBack, Weapon, Shield, LegFront, LegBack;

            public static Pose Lerp(Pose a, Pose b, float t) => new Pose
            {
                RootAngle = Mathf.LerpAngle(a.RootAngle, b.RootAngle, t),
                RootY = Mathf.Lerp(a.RootY, b.RootY, t),
                BodyAngle = Mathf.LerpAngle(a.BodyAngle, b.BodyAngle, t),
                BodyY = Mathf.Lerp(a.BodyY, b.BodyY, t),
                HeadAngle = Mathf.LerpAngle(a.HeadAngle, b.HeadAngle, t),
                ArmFront = Mathf.Lerp(a.ArmFront, b.ArmFront, t),
                ArmBack = Mathf.Lerp(a.ArmBack, b.ArmBack, t),
                Weapon = Mathf.Lerp(a.Weapon, b.Weapon, t),
                LegFront = Mathf.Lerp(a.LegFront, b.LegFront, t),
                LegBack = Mathf.Lerp(a.LegBack, b.LegBack, t),
                Shield = Mathf.Lerp(a.Shield, b.Shield, t),
            };
        }

        [SerializeField] private float easeSpeed = 14f;
        [SerializeField] private float swingSpeed = 38f;
        [SerializeField] private float walkCycleSpeed = 11f;
        [SerializeField] private float hurtFlashSeconds = 0.18f;
        [SerializeField] private Color hurtTint = new Color(1f, 0.45f, 0.42f, 1f);

        private HeroAppearance _appearance;
        private PlayerController _controller;
        private PlayerCombatant _combatant;
        private Pose _pose;
        private float _time;
        private float _walkPhase;
        private float _flash;
        private bool _initialized;

        public Pose Current => _pose;

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _appearance = GetComponent<HeroAppearance>();
            _controller = GetComponent<PlayerController>();
            _combatant = GetComponent<PlayerCombatant>();
            _appearance.Build();
            _pose = IdlePose(0f);
            ApplyPose();
        }

        private void OnEnable()
        {
            Initialize();
            if (_combatant != null) _combatant.Damaged += HandleDamaged;
        }

        private void OnDisable()
        {
            if (_combatant != null) _combatant.Damaged -= HandleDamaged;
        }

        private void HandleDamaged(HitResult result)
        {
            if (result.WasApplied && !result.WasBlocked) _flash = hurtFlashSeconds;
        }

        private void LateUpdate() => Step(Time.deltaTime);

        /// <summary>Advances the animation by <paramref name="dt"/> seconds. Public for edit-mode checks.</summary>
        public void Step(float dt)
        {
            Initialize();
            _time += dt;

            PlayerState state = _controller != null ? _controller.State : PlayerState.Idle;
            PlayerAttackKind attack = _controller != null ? _controller.CurrentAttack : PlayerAttackKind.None;
            PlayerAttackStage stage = _controller != null ? _controller.AttackStage : PlayerAttackStage.None;

            if (state == PlayerState.Move) _walkPhase += dt * walkCycleSpeed;
            Pose target = TargetPose(state, attack, stage);
            float speed = state == PlayerState.Attack && stage == PlayerAttackStage.Active ? swingSpeed : easeSpeed;
            if (state == PlayerState.Dead) speed = 6f;
            _pose = Pose.Lerp(_pose, target, 1f - Mathf.Exp(-speed * dt));
            ApplyPose();

            _flash = Mathf.Max(0f, _flash - dt);
            float k = hurtFlashSeconds > 0f ? _flash / hurtFlashSeconds : 0f;
            _appearance.SetTint(Color.Lerp(Color.white, hurtTint, k));

            float boost = attack == PlayerAttackKind.DarkStrike ? 0.7f + 0.3f * Mathf.Sin(_time * 30f) : 0f;
            if (_controller != null && _controller.DarkStrikeReady && attack == PlayerAttackKind.None)
                boost = 0.25f + 0.15f * Mathf.Sin(_time * 5f);
            _appearance.SetGlowBoost(boost);
        }

        private Pose TargetPose(PlayerState state, PlayerAttackKind attack, PlayerAttackStage stage)
        {
            switch (state)
            {
                case PlayerState.Move: return WalkPose();
                case PlayerState.Block: return BlockPose();
                case PlayerState.Hurt: return HurtPose();
                case PlayerState.Dead: return DeadPose();
                case PlayerState.Attack: return AttackPose(attack, stage);
                default: return IdlePose(_time);
            }
        }

        private static Pose IdlePose(float time)
        {
            float breath = Mathf.Sin(time * 2.2f);
            return new Pose
            {
                BodyY = breath * 0.006f,
                HeadAngle = breath * 1.5f,
                ArmFront = 25f + breath * 2f,
                ArmBack = -5f - breath * 1.5f,
                Weapon = -63f,
            };
        }

        private Pose WalkPose()
        {
            float s = Mathf.Sin(_walkPhase);
            return new Pose
            {
                BodyY = Mathf.Abs(s) * 0.015f,
                BodyAngle = -4f,
                HeadAngle = 2f,
                ArmFront = 27f + s * 4f,
                ArmBack = -5f - s * 10f,
                Weapon = -63f,
                LegFront = s * 16f,
                LegBack = -s * 16f,
            };
        }

        private static Pose BlockPose() => new Pose
        {
            BodyY = -0.015f,
            BodyAngle = 5f,
            HeadAngle = -4f,
            ArmFront = 20f,
            ArmBack = 70f,
            Weapon = -60f,
            LegFront = 6f,
            LegBack = -5f,
        };

        private static Pose HurtPose() => new Pose
        {
            BodyAngle = 10f,
            HeadAngle = 8f,
            ArmFront = 40f,
            ArmBack = 15f,
            Weapon = -70f,
            LegFront = 6f,
            LegBack = -4f,
        };

        private static Pose DeadPose() => new Pose
        {
            RootAngle = 84f,
            RootY = 0.05f,
            BodyAngle = 6f,
            HeadAngle = 12f,
            ArmFront = 140f,
            ArmBack = 120f,
            Weapon = -40f,
            LegFront = 8f,
            LegBack = -4f,
        };

        private Pose AttackPose(PlayerAttackKind attack, PlayerAttackStage stage)
        {
            bool heavy = attack == PlayerAttackKind.Heavy || attack == PlayerAttackKind.DarkStrike;
            switch (stage)
            {
                case PlayerAttackStage.Windup:
                    return new Pose
                    {
                        BodyAngle = heavy ? 9f : 4f,
                        BodyY = heavy ? -0.03f : 0f,
                        HeadAngle = 4f,
                        ArmFront = heavy ? 215f : 200f,
                        ArmBack = heavy ? -20f : -10f,
                        Weapon = heavy ? -125f : -120f,
                        LegFront = heavy ? 10f : 8f,
                        LegBack = heavy ? -8f : -6f,
                    };
                case PlayerAttackStage.Active:
                    return new Pose
                    {
                        BodyAngle = heavy ? -16f : -10f,
                        BodyY = -0.03f,
                        HeadAngle = -6f,
                        ArmFront = heavy ? 50f : 60f,
                        ArmBack = heavy ? 30f : 20f,
                        Weapon = heavy ? -160f : -150f,
                        LegFront = heavy ? 14f : 10f,
                        LegBack = heavy ? -10f : -8f,
                    };
                default: // Recovery: drift back toward the idle stance.
                    Pose idle = IdlePose(_time);
                    idle.BodyAngle = -4f;
                    idle.ArmFront = 40f;
                    idle.Weapon = -90f;
                    return idle;
            }
        }

        private void ApplyPose()
        {
            if (!_appearance.IsBuilt) return;
            float drawnFront = _appearance.ArmFrontDrawnAngle;
            float drawnBack = _appearance.ArmBackDrawnAngle;
            _appearance.PoseRoot.localRotation = Quaternion.Euler(0f, 0f, _pose.RootAngle);
            _appearance.PoseRoot.localPosition = new Vector3(0f, _pose.RootY, 0f);
            Vector2 hip = _appearance.HipPosition;
            _appearance.Body.localPosition = new Vector3(hip.x, hip.y + _pose.BodyY, 0f);
            _appearance.Body.localRotation = Quaternion.Euler(0f, 0f, _pose.BodyAngle);
            _appearance.Head.localRotation = Quaternion.Euler(0f, 0f, _pose.HeadAngle);
            // Arm sprites are drawn hanging at drawnFront / drawnBack; pose angles are absolute.
            _appearance.ArmFront.localRotation = Quaternion.Euler(0f, 0f, _pose.ArmFront - drawnFront);
            _appearance.ArmBack.localRotation = Quaternion.Euler(0f, 0f, _pose.ArmBack - drawnBack);
            _appearance.Weapon.localRotation = Quaternion.Euler(0f, 0f, _pose.Weapon + drawnFront);
            _appearance.Shield.localRotation = Quaternion.Euler(0f, 0f, _pose.Shield - _pose.ArmBack + drawnBack);
            _appearance.ShinFront.localRotation = Quaternion.Euler(0f, 0f, _pose.LegFront);
            _appearance.ShinBack.localRotation = Quaternion.Euler(0f, 0f, _pose.LegBack);
        }
    }
}
