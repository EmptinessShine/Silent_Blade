using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;
using Stage = SilentBlade.Enemies.EnemyAttackRunner.AttackStage;
using FlightStyle = SilentBlade.Enemies.EnemyVfxSettings.FlightStyle;

namespace SilentBlade.Enemies
{
    [DisallowMultipleComponent, DefaultExecutionOrder(150)]
    [RequireComponent(typeof(EnemyAppearance), typeof(EnemyCombatant), typeof(EnemyAttackRunner))]
    public sealed class EnemyVfxController : MonoBehaviour
    {
        private const int FlightSlots = 2;
        private const int Layers = 4;
        private readonly EnemyProjectile[] _shots = new EnemyProjectile[FlightSlots];
        private readonly SpriteRenderer[,] _flight = new SpriteRenderer[FlightSlots, Layers];
        private readonly Vector2[] _tips = new Vector2[2];
        private EnemyAppearance _appearance;
        private EnemyCombatant _hp;
        private EnemyAttackRunner _attacks;
        private EnemyAnimator _anim;
        private BossPhaseController _boss;
        private Transform _root;
        private EnemyVfxPool _trails, _particles;
        private SpriteRenderer _cue, _aura;
        private readonly SpriteRenderer[] _auraMotes = new SpriteRenderer[2];
        private Stage _previousStage;
        private int _previousElement, _previousFacing, _seenLandings, _seenRepositions;
        private float _clock;
        private EnemyVfxSettings Settings => _appearance && _appearance.Profile ? _appearance.Profile.vfx : null;
        public int ActiveTrails => _trails?.Active ?? 0;
        public int ActiveParticles => _particles?.Active ?? 0;
        public int ParticleCapacity => _particles?.Capacity ?? 0;
        public int TrailCapacity => _trails?.Capacity ?? 0;
        public int AllocatedPoolSprites => (_trails?.Allocated ?? 0) + (_particles?.Allocated ?? 0);
        public int ActiveFlights { get; private set; }
        public int ContactEffects { get; private set; }
        public int BlockEffects { get; private set; }
        public int IncomingEffects { get; private set; }
        public int ProjectileImpacts { get; private set; }
        public int ReleaseEffects { get; private set; }
        public int PhasePulses { get; private set; }
        public int LandingEffects { get; private set; }
        public bool AuraVisible => _aura && _aura.enabled;
        public bool CueVisible => _cue && _cue.enabled;
        public Vector2 PrimaryTip => Tip(_appearance.Primary);
        public Vector2 SecondaryTip => Tip(_appearance.Secondary);

        private void Awake()
        {
            _appearance = GetComponent<EnemyAppearance>();
            _attacks = GetComponent<EnemyAttackRunner>();
            _hp = GetComponent<EnemyCombatant>();
            _anim = GetComponent<EnemyAnimator>();
            _boss = GetComponent<BossPhaseController>();
        }

        private void OnEnable()
        {
            _hp.HealthReset += ResetVfx;
            _hp.Died += Clear;
            _hp.VisualHitReceived += OnIncoming;
            _attacks.VisualHit += OnContact;
            _attacks.VisualProjectileReleased += OnRelease;
            _attacks.VisualProjectileRemoved += RemoveFlight;
            if (_boss) _boss.PhaseChanged += OnPhase;
            _seenLandings = _attacks.LandingCount;
            _seenRepositions = _attacks.RepositionCount;
            if (_attacks.LatestProjectile) AttachFlight(_attacks.LatestProjectile);
        }

        private void OnDisable()
        {
            _hp.HealthReset -= ResetVfx;
            _hp.Died -= Clear;
            _hp.VisualHitReceived -= OnIncoming;
            _attacks.VisualHit -= OnContact;
            _attacks.VisualProjectileReleased -= OnRelease;
            _attacks.VisualProjectileRemoved -= RemoveFlight;
            if (_boss) _boss.PhaseChanged -= OnPhase;
            Clear();
        }

        private void OnDestroy()
        {
            if (_root) Destroy(_root.gameObject);
        }

        private bool Ready(EnemyVfxSettings settings) => settings != null && settings.HasSprites &&
            _hp.IsAlive && _appearance.IsBuilt && _attacks.isActiveAndEnabled;

        private void EnsurePools(EnemyVfxSettings s)
        {
            if (_root) return;
            _root = new GameObject("Enemy VFX").transform;
            _root.SetParent(transform, false);
            _trails = new EnemyVfxPool(_root, s.TrailCapacity);
            _particles = new EnemyVfxPool(_root, s.BurstCapacity);
        }

        private void ResetVfx()
        {
            Clear();
            ContactEffects = BlockEffects = IncomingEffects = ProjectileImpacts = ReleaseEffects = PhasePulses = LandingEffects = 0;
            _clock = 0;
            _seenLandings = _seenRepositions = 0;
        }

        private void Clear()
        {
            _previousStage = Stage.None;
            _previousElement = -1;
            _trails?.Clear();
            _particles?.Clear();
            for (int i = 0; i < FlightSlots; i++) HideFlight(i);
            ActiveFlights = 0;
            if (_cue) _cue.enabled = false;
            HideAura();
        }

        private void LateUpdate() => Step(Time.deltaTime);

        public void Step(float seconds)
        {
            var s = Settings;
            if (!isActiveAndEnabled) return;
            if (!Ready(s))
            {
                Clear();
                return;
            }
            EnsurePools(s);
            float dt = Mathf.Max(0f, seconds);
            _clock = Mathf.Repeat(_clock + dt, 100);
            _trails.Step(dt);
            _particles.Step(dt);
            Stage stage = _attacks.Stage;
            int element = _attacks.CurrentAttackIndex;
            if (stage == Stage.None || stage == Stage.Windup && element != _previousElement)
                _trails.Clear();
            if (stage == Stage.Windup)
            {
                if (s.primaryTrail) _tips[0] = PrimaryTip;
                if (s.secondaryTrail) _tips[1] = SecondaryTip;
            }
            else if (stage == Stage.Active && _attacks.CurrentAttackDefinition.Delivery == AttackDelivery.Melee)
                SampleTrails(s, element);
            _previousStage = stage;
            _previousElement = element;
            _previousFacing = _hp.FacingDirection;
            if (s.shadowDash && _attacks.RepositionCount != _seenRepositions)
            {
                _seenRepositions = _attacks.RepositionCount;
                if (stage == Stage.Prepare) Burst(_hp.Position + Vector2.up * .55f, s.accent, 4, .44f, s);
            }
            if (s.shadowDash && _attacks.LandingCount > _seenLandings)
            {
                _seenLandings = _attacks.LandingCount;
                if (_attacks.LastRepositionResult == RepositionResult.Landed)
                {
                    LandingEffects++;
                    Burst(_hp.Position + Vector2.up * .28f, s.accent, 8, .56f, s);
                }
            }
            UpdateCue(s, stage);
            UpdateAura(s);
            UpdateFlights(s);
        }

        private void SampleTrails(EnemyVfxSettings s, int element)
        {
            Color color = Accent(s, element);
            bool continuing = (_previousStage == Stage.Active || _previousStage == Stage.Windup) && _previousElement == element && _previousFacing == _hp.FacingDirection;
            if (s.primaryTrail && _appearance.Primary && (!s.secondaryTrail || element == 0)) Trail(0, PrimaryTip, s, color, continuing);
            if (s.secondaryTrail && _appearance.Secondary && element == 1) Trail(1, SecondaryTip, s, Color.Lerp(color, Color.white, .24f), continuing);
        }

        private static Vector2 Tip(Transform equipment)
        {
            if (!equipment || !equipment.TryGetComponent<SpriteRenderer>(out var rendered) || !rendered.sprite) return Vector2.zero;
            Bounds bounds = rendered.sprite.bounds;
            return equipment.TransformPoint(new Vector3(bounds.center.x, bounds.max.y, 0));
        }

        private void Trail(int index, Vector2 point, EnemyVfxSettings s, Color color, bool continuing)
        {
            Vector2 previous = _tips[index];
            _tips[index] = point;
            if (!continuing) return;
            Vector2 movement = point - previous;
            float length = movement.magnitude;
            if (length < .016f || length > 2.1f) return;
            color.a = .85f;
            _trails.Emit(s.streak, (point + previous) * .5f, new Vector2(length * 1.32f, s.trailWidth),
                Angle(movement), color, .13f, Layer, Order + 1);
        }

        private int Layer => _appearance.Profile.sortingLayerId;
        private int Order => _appearance.Profile.groupOrder;
        private static float Angle(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        private Color Accent(EnemyVfxSettings s, int element = 0) =>
            _attacks.IsSpecial || (_anim && _anim.IsCounterattack) || element > 0 ||
            _boss && _boss.Phase == BossPhase.Two ? s.alternate : s.accent;

        private void Burst(Vector2 position, Color tint, int count, float size, EnemyVfxSettings s)
        {
            EnsurePools(s);
            Color soft = tint;
            soft.a = .75f;
            _particles.Emit(s.halo, position, Vector2.one * size, 0, soft, .20f, Layer, Order + 3, growth: .6f);
            for (int i = 0; i < count; i++)
            {
                float angle = i * 137.5078f + ContactEffects * 14f;
                float rad = angle * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
                Color color = Color.Lerp(tint, Color.white, i % 2 == 0 ? .72f : .25f);
                color.a = .96f;
                _particles.Emit(s.spark, position + direction * .03f, new Vector2(size * .42f, size * .15f),
                    angle, color, .18f + i % 3 * .028f, Layer, Order + 4, direction * (1.1f + i % 3 * .75f), spark: true);
            }
        }

        private void OnContact(HitResult hit, ICombatTarget target, EnemyProjectile shot)
        {
            var s = Settings;
            if (!Ready(s)) return;
            if (hit.WasBlocked) BlockEffects++;
            else ContactEffects++;
            if (shot) ProjectileImpacts++;
            Vector2 point = target.Position + Vector2.up * .88f;
            if (target is Component actor && actor && actor.TryGetComponent<Collider2D>(out var collider))
                point = collider.ClosestPoint(shot ? shot.Position : _hp.Position + Vector2.up * .88f);
            Color tint = hit.WasBlocked ? new Color(.69f, .88f, 1f, 1) : Accent(s);
            Burst(point, tint, s.impactWeight > .7f ? 8 : 5, .36f + .24f * s.impactWeight, s);
            if (!shot && !hit.WasBlocked && s.impactWeight > .75f)
                _particles.Emit(s.halo, new Vector2(point.x, target.Position.y + .08f), new Vector2(.63f, .17f),
                    0, new Color(.73f, .65f, .58f, .47f), .24f, Layer, Order + 2, growth: .8f);
        }

        private void OnIncoming(HitResult hit)
        {
            var s = Settings;
            if (!Ready(s)) return;
            IncomingEffects++;
            Vector2 point = _hp.Position + new Vector2(_hp.FacingDirection * .38f, 1.05f);
            if (hit.WasBlocked && s.shieldSparks && _appearance.Secondary)
                point = _appearance.Secondary.position;
            if (hit.WasBlocked) BlockEffects++;
            Burst(point, hit.WasBlocked ? new Color(.85f, .94f, 1f, 1) : new Color(1f, .58f, .42f, 1),
                hit.WasBlocked ? 6 : 4, .42f, s);
        }

        private void OnPhase(BossPhase phase)
        {
            var s = Settings;
            if (phase != BossPhase.Two || !Ready(s) || !s.bossAura) return;
            PhasePulses++;
            Burst(_hp.Position + Vector2.up * .76f, s.alternate, 10, .88f, s);
        }

        private void HideAura()
        {
            if (_aura) _aura.enabled = false;
            foreach (var mote in _auraMotes) if (mote) mote.enabled = false;
        }

        private void UpdateAura(EnemyVfxSettings s)
        {
            if (!s.bossAura || !s.halo || !_boss || _boss.Phase != BossPhase.Two)
            {
                HideAura();
                return;
            }
            if (!_aura) _aura = EnemyVfxPool.Create(_root, "Phase Aura");
            Color tint = s.alternate;
            tint.a = .43f + .08f * Mathf.Sin(_clock * 4);
            EnemyVfxPool.Draw(_aura, s.halo, _hp.Position + Vector2.up * .13f, new Vector2(1.38f, .38f),
                0, tint, Layer, Order - 1);
            if (!s.spark) return;
            for (int i = 0; i < _auraMotes.Length; i++)
            {
                if (!_auraMotes[i]) _auraMotes[i] = EnemyVfxPool.Create(_root, "Phase Mote");
                float fraction = Mathf.Repeat(_clock * .75f + i * .5f, 1);
                var position = _hp.Position + new Vector2((i == 0 ? -.48f : .42f) + .1f * Mathf.Sin(fraction * 8),
                    .25f + 1.52f * fraction);
                tint.a = Mathf.Sin(fraction * Mathf.PI) * .61f;
                EnemyVfxPool.Draw(_auraMotes[i], s.spark, position, new Vector2(.075f, .15f),
                    75f, tint, Layer, Order + 1);
            }
        }

        private void UpdateCue(EnemyVfxSettings s, Stage stage)
        {
            bool cast = s.flightStyle != FlightStyle.None && stage == Stage.Windup &&
                _attacks.CurrentAttackDefinition.Delivery == AttackDelivery.Projectile;
            bool dash = s.shadowDash && (stage == Stage.Prepare || stage == Stage.Reposition);
            if ((!cast && !dash) || !s.halo)
            {
                if (_cue) _cue.enabled = false;
                return;
            }
            if (!_cue) _cue = EnemyVfxPool.Create(_root, "Attack Charge");
            float t = _attacks.StageProgress;
            Vector2 point = dash ? (Vector2)_appearance.Body.position :
                s.flightStyle == FlightStyle.Magic ? PrimaryTip :
                _hp.Position + new Vector2(.85f * _hp.FacingDirection, 1.13f);
            Color color = Accent(s);
            color.a = .42f + .47f * t;
            float size = dash ? .57f + .4f * t : .32f + .36f * t;
            EnemyVfxPool.Draw(_cue, s.halo, point, Vector2.one * size, _clock * 160,
                color, Layer, Order + 3);
        }

        private void OnRelease(EnemyProjectile shot)
        {
            var s = Settings;
            if (!Ready(s) || s.flightStyle == FlightStyle.None) return;
            AttachFlight(shot);
            ReleaseEffects++;
            Burst(shot.Position, Accent(s), 5, .49f, s);
        }

        private void AttachFlight(EnemyProjectile shot)
        {
            var s = Settings;
            if (!Ready(s) || s.flightStyle == FlightStyle.None) return;
            EnsurePools(s);
            for (int i = 0; i < FlightSlots; i++)
                if (!_shots[i] || !_shots[i].IsAlive || _shots[i] == shot)
                {
                    _shots[i] = shot;
                    return;
                }
        }

        private void RemoveFlight(EnemyProjectile shot)
        {
            for (int i = 0; i < FlightSlots; i++) if (_shots[i] == shot) HideFlight(i);
            ActiveFlights = 0;
            foreach (var flight in _shots) if (flight && flight.IsAlive) ActiveFlights++;
        }

        private void HideFlight(int i)
        {
            _shots[i] = null;
            for (int j = 0; j < Layers; j++)
                if (_flight[i, j]) _flight[i, j].enabled = false;
        }

        private void UpdateFlights(EnemyVfxSettings s)
        {
            ActiveFlights = 0;
            for (int i = 0; i < FlightSlots; i++)
            {
                var shot = _shots[i];
                if (!shot || !shot.IsAlive || s.flightStyle == FlightStyle.None)
                {
                    HideFlight(i);
                    continue;
                }
                ActiveFlights++;
                bool fire = s.flightStyle == FlightStyle.Fire;
                float diameter = 2 * shot.VisualHalfSize;
                float wave = Mathf.Sin(_clock * (fire ? 26 : 15));
                float direction = shot.FacingDirection;
                Vector2 center = shot.Position;
                for (int j = 0; j < Layers; j++)
                {
                    var sprite = j == 0 ? s.halo : j == 1 && fire ? s.flame : j == 1 ? s.halo : s.spark;
                    if (!sprite) continue;
                    if (!_flight[i, j]) _flight[i, j] = EnemyVfxPool.Create(_root, "Projectile Layer");
                    Vector2 offset = j < 2 ? Vector2.left * direction * j * diameter * .10f :
                        new Vector2(-direction * diameter * (.6f + (j - 2) * .48f + wave * .16f),
                            Mathf.Sin(_clock * 17 + j * 2) * diameter * .46f);
                    Vector2 size = j == 0 ? new Vector2(fire ? diameter * 1.5f : diameter * 2.2f, diameter * 1.82f) :
                        j == 1 ? new Vector2(diameter * (fire ? 1 : .95f), diameter * (.83f + .11f * wave)) :
                        new Vector2(diameter * .50f, diameter * .30f);
                    Color color = j == 1 ? Color.Lerp(s.alternate, Color.white, .62f) : s.accent;
                    color.a = j == 0 ? .49f : j == 1 ? .90f : .66f;
                    float angle = fire ? (direction > 0 ? 0 : 180) + wave * 7 : _clock * 170 + j * 80;
                    EnemyVfxPool.Draw(_flight[i, j], sprite, center + offset, size, angle, color, Layer, j == 0 ? 29 : 31);
                }
            }
        }
    }
}