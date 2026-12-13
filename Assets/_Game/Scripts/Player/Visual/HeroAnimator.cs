using SilentBlade.Combat.Prototype;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Frame-by-frame animation for the hand-drawn hero: reads PlayerController's state each frame
    /// and shows the matching drawn frame (idle loop, walk cycle, light / heavy strike split over the
    /// windup, active and recovery stages, block and its impact, stagger, fall). Pure visuals: it
    /// never changes combat state.
    /// </summary>
    [RequireComponent(typeof(HeroAppearance))]
    public sealed class HeroAnimator : MonoBehaviour
    {
        public enum Anim { Idle, Walk, Light, Heavy, Block, Hurt, Death }

        [SerializeField] private float idleFps = 6f;
        [SerializeField] private float walkFps = 10f;
        [SerializeField] private float hurtFps = 10f;
        [SerializeField] private float deathFps = 8f;
        [Tooltip("How long the 'shield took a hit' frame shows after a blocked hit.")]
        [SerializeField] private float blockImpactSeconds = 0.15f;
        [SerializeField] private float hurtFlashSeconds = 0.18f;
        [SerializeField] private Color hurtTint = new Color(1f, 0.45f, 0.42f, 1f);

        private HeroAppearance _appearance;
        private PlayerController _controller;
        private PlayerCombatant _combatant;
        private Anim _anim;
        private PlayerAttackStage _stage;
        private float _animTime, _stageTime, _strikeTime, _time, _flash, _blockImpact;
        private bool _initialized;

        public Anim Current => _anim;
        public int CurrentFrame { get; private set; }

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _appearance = GetComponent<HeroAppearance>();
            _controller = GetComponent<PlayerController>();
            _combatant = GetComponent<PlayerCombatant>();
            _appearance.Build();
            if (Application.isPlaying && _controller != null && GetComponent<HeroStrikeFx>() == null)
                gameObject.AddComponent<HeroStrikeFx>();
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
            if (!result.WasApplied) return;
            if (result.WasBlocked) _blockImpact = blockImpactSeconds;
            else _flash = hurtFlashSeconds;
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

            Anim anim = Choose(state, attack);
            if (anim != _anim) { _anim = anim; _animTime = 0f; }
            else _animTime += dt;
            if (stage != _stage)
            {
                if (_stage == PlayerAttackStage.Windup || stage == PlayerAttackStage.Windup) _strikeTime = 0f;
                _stage = stage;
                _stageTime = 0f;
            }
            else _stageTime += dt;
            if (_stage != PlayerAttackStage.Windup) _strikeTime += dt;
            _blockImpact = Mathf.Max(0f, _blockImpact - dt);

            HeroWardrobe.FrameSet set = _appearance.Frames;
            HeroWardrobe.Clip clip = set != null ? ClipOf(set, _anim) : null;
            if (clip != null && clip.Length > 0)
            {
                CurrentFrame = FrameIndex(clip.Length);
                _appearance.ShowFrame(clip, CurrentFrame);
            }

            _flash = Mathf.Max(0f, _flash - dt);
            float k = hurtFlashSeconds > 0f ? _flash / hurtFlashSeconds : 0f;
            _appearance.SetTint(Color.Lerp(Color.white, hurtTint, k));

            float boost = attack == PlayerAttackKind.DarkStrike ? 0.7f + 0.3f * Mathf.Sin(_time * 30f) : 0f;
            if (_controller != null && _controller.DarkStrikeReady && attack == PlayerAttackKind.None)
                boost = 0.25f + 0.15f * Mathf.Sin(_time * 5f);
            _appearance.SetGlowBoost(boost);
        }

        private static Anim Choose(PlayerState state, PlayerAttackKind attack)
        {
            switch (state)
            {
                case PlayerState.Move: return Anim.Walk;
                case PlayerState.Block: return Anim.Block;
                case PlayerState.Hurt: return Anim.Hurt;
                case PlayerState.Dead: return Anim.Death;
                case PlayerState.Attack: return attack == PlayerAttackKind.Light ? Anim.Light : Anim.Heavy;
                default: return Anim.Idle;
            }
        }

        public static HeroWardrobe.Clip ClipOf(HeroWardrobe.FrameSet set, Anim anim)
        {
            HeroWardrobe.Clip clip;
            switch (anim)
            {
                case Anim.Walk: clip = set.walk; break;
                case Anim.Light: clip = set.light; break;
                case Anim.Heavy: clip = set.heavy; break;
                case Anim.Block: clip = set.block; break;
                case Anim.Hurt: clip = set.hurt; break;
                case Anim.Death: clip = set.death; break;
                default: clip = set.idle; break;
            }
            return clip != null && clip.Length > 0 ? clip : set.idle;
        }

        private int FrameIndex(int count)
        {
            switch (_anim)
            {
                case Anim.Walk: return Loop(walkFps, count);
                case Anim.Hurt: return Hold(hurtFps, count);
                case Anim.Death: return Hold(deathFps, count);
                case Anim.Block: return BlockFrame(count);
                case Anim.Light:
                case Anim.Heavy: return StrikeFrame(count);
                default: return Loop(idleFps, count);
            }
        }

        /// <summary>2 frames: guard, hit. 3 frames: raise (briefly), guard, hit.</summary>
        private int BlockFrame(int count)
        {
            if (_blockImpact > 0f && count > 1) return count - 1;
            if (count >= 3) return _animTime < 0.06f ? 0 : 1;
            return 0;
        }

        private int Loop(float fps, int count) => (int)(_animTime * fps) % count;
        private int Hold(float fps, int count) => Mathf.Min(count - 1, (int)(_animTime * fps));

        /// <summary>
        /// Strike frames are split over the stages: the first half (guard, gather, raise) plays during
        /// the windup and holds on the raise; from the hit onward the rest plays straight through the
        /// active and recovery stages and holds on the last frame.
        /// </summary>
        private int StrikeFrame(int count)
        {
            int activeStart = Mathf.Max(1, count / 2);
            if (_stage == PlayerAttackStage.Windup)
            {
                float windupStep = _anim == Anim.Heavy ? 0.085f : 0.04f;
                return Mathf.Min(activeStart - 1, (int)(_stageTime / windupStep));
            }
            float followStep = _anim == Anim.Heavy ? 0.07f : 0.05f;
            return Mathf.Min(count - 1, activeStart + (int)(_strikeTime / followStep));
        }
    }
}
