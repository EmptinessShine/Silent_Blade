using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentBlade.Enemies
{
    // The caster owns the lifetime, but the flight is independent of the attack sequence.
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class EnemyProjectile : MonoBehaviour, ICombatTarget
    {
        private EnemyAttackRunner _runner;
        private ICombatTarget _target;
        private Collider2D _collider;
        private Vector2 _previousCenter;
        private float _radius, _remaining, _lifetime, _edge;
        private bool _hasCollider;
        private float _visualPulse;
        public EnemyCombatant Owner { get; private set; }
        public int Damage { get; private set; }
        public int FacingDirection { get; private set; }
        public float Speed { get; private set; }
        public float VisualHalfSize => _radius;
        public bool IsAlive { get; private set; }
        public Vector2 Position { get; private set; }

        // A hit source, never a damageable fighter.
        HitResult ICombatTarget.ReceiveHit(HitInfo hit) => default;

        internal static EnemyProjectile Launch(EnemyAttackRunner runner, EnemyCombatant owner,
            EnemyMotor2D motor, ICombatTarget target, ProjectileSettings settings, int direction, int damage)
        {
            var go = new GameObject("EnemyProjectile", typeof(SpriteRenderer));
            if (go.scene != owner.gameObject.scene) SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
            var shot = go.AddComponent<EnemyProjectile>();
            var sprite = go.GetComponent<SpriteRenderer>();
            sprite.sprite = settings.sprite;
            sprite.sortingOrder = 30;
            sprite.flipX = direction < 0;
            shot._runner = runner;
            shot.Owner = owner;
            shot.Damage = damage;
            shot.FacingDirection = direction;
            shot.Speed = settings.speed;
            shot._remaining = settings.distance;
            shot._lifetime = settings.lifetime;
            shot._radius = settings.halfSize;
            shot._visualPulse = settings.visualPulse;
            shot._edge = direction > 0 ? motor.RightEdge : motor.LeftEdge;
            shot._target = target;
            if (target is Component actor) shot._hasCollider = actor.TryGetComponent(out shot._collider);
            shot._previousCenter = shot.Center;
            shot.Position = motor.Position + new Vector2(direction * settings.origin.x, settings.origin.y);
            go.transform.position = shot.Position;
            shot.IsAlive = true;
            return shot;
        }

        private Vector2 Center => _hasCollider ? (Vector2)_collider.bounds.center : _target.Position;
        private void FixedUpdate() => Step(Time.fixedDeltaTime);

        public void Step(float seconds)
        {
            if (!IsAlive) return;
            if (!Owner || !Owner.isActiveAndEnabled || !Owner.CombatActive || !Owner.IsAlive || ReferenceEquals(_target, Owner)
                || (_target is Object obj && !obj) || (_target is Behaviour actor && !actor.isActiveAndEnabled)
                || !_target.IsAlive || (_hasCollider && (!_collider || !_collider.enabled)))
            {
                Despawn();
                return;
            }
            if (!float.IsFinite(seconds) || seconds <= 0f) return;

            float wall = (_edge - Position.x) * FacingDirection - _radius;
            if (wall <= 0f) { Despawn(); return; }
            float travel = Mathf.Min(Mathf.Min(seconds, _lifetime) * Speed, Mathf.Min(_remaining, wall));
            Vector2 next = Position + Vector2.right * (FacingDirection * travel);
            Vector2 center = Center;
            // Sweep in the target's frame, including movement between physics samples.
            Vector2 start = Position - _previousCenter;
            // A coarse tick can outlast the flight. Only consider target motion up to expiry.
            float fraction = Mathf.Clamp01(travel / (Speed * seconds));
            Vector2 delta = next - Vector2.Lerp(_previousCenter, center, fraction) - start;
            Vector2 half = (_hasCollider ? (Vector2)_collider.bounds.extents : Vector2.zero) + Vector2.one * _radius;
            float enter = 0, exit = 1;
            if (Clip(start.x, delta.x, half.x, ref enter, ref exit) &&
                Clip(start.y, delta.y, half.y, ref enter, ref exit))
            {
                // Player reads Source.Position during ReceiveHit. Report the incoming side even
                // when a large step or an overlapping spawn would put the center past the target.
                Position = center - Vector2.right * (FacingDirection * half.x);
                var runner = _runner;
                Despawn();
                var hit = _target.ReceiveHit(new HitInfo(Damage, this));
                if (runner) runner.RecordProjectileContact(hit, _target, this);
                return;
            }
            _previousCenter = center;
            Position = next;
            transform.position = next;
            _lifetime -= seconds;
            if (_visualPulse > 0f)
                transform.localScale = new Vector3(1f, 1f + Mathf.Sin(_lifetime * 25f) * _visualPulse, 1f);
            _remaining -= travel;
            if (travel >= wall || _lifetime <= 0f || _remaining <= 0f) Despawn();
        }

        private static bool Clip(float start, float delta, float half, ref float enter, ref float exit)
        {
            if (Mathf.Abs(delta) < 0.000001f) return Mathf.Abs(start) <= half;
            float a = (-half - start) / delta, b = (half - start) / delta;
            enter = Mathf.Max(enter, Mathf.Min(a, b));
            exit = Mathf.Min(exit, Mathf.Max(a, b));
            return enter <= exit;
        }

        internal void Despawn()
        {
            if (!IsAlive) return;
            IsAlive = false;
            if (_runner) _runner.Forget(this);
            if (gameObject.activeInHierarchy) gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable() => Despawn();
    }
}
