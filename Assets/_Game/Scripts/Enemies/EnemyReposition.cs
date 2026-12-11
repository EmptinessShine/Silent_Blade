using SilentBlade.Combat.Prototype;
using UnityEngine;

namespace SilentBlade.Enemies
{
    public enum RepositionResult
    {
        None, Validating, Planned, Landed, TargetInvalid, TargetMoved,
        ArenaUnavailable, OutsideArena, Occupied, Interrupted
    }

    // The two checks use current physics bounds. There is no physical sweep through the target.
    internal sealed class EnemyReposition
    {
        private const float WallClearance = .04f;
        // Leave room for the Hero to finish its queued 0.09-unit movement this physics tick.
        private const float FighterClearance = .14f;
        private readonly EnemyMotor2D _motor;
        private readonly Collider2D[] _results = new Collider2D[8];
        private readonly ContactFilter2D _solidFilter = new ContactFilter2D { useTriggers = false };
        private int _behind;
        public float Origin { get; private set; }
        public float Destination { get; private set; }

        internal EnemyReposition(EnemyMotor2D motor) => _motor = motor;

        internal RepositionResult Plan(ICombatTarget target, float separation)
        {
            Origin = _motor.Position.x;
            if (!TryGetTargetCollider(target, out var collider)) return RepositionResult.TargetInvalid;
            _behind = target.FacingDirection < 0 ? 1 : -1;
            Bounds body = _motor.ColliderBounds;
            Bounds obstacle = collider.bounds;
            float offset = body.center.x - Origin;
            float gap = Mathf.Max(separation, body.extents.x + obstacle.extents.x + FighterClearance);
            Destination = obstacle.center.x + gap * _behind - offset;
            return Validate(collider);
        }

        internal RepositionResult Land(ICombatTarget target)
        {
            if (!TryGetTargetCollider(target, out var collider)) return RepositionResult.TargetInvalid;
            var result = Validate(collider);
            if (result != RepositionResult.Planned) return result;
            _motor.CommitReposition(Destination, target.Position.x);
            return RepositionResult.Landed;
        }

        private static bool TryGetTargetCollider(ICombatTarget target, out Collider2D collider)
        {
            collider = null;
            return target is Behaviour actor && actor && actor.isActiveAndEnabled && target.IsAlive &&
                actor.TryGetComponent(out collider) && collider.enabled && !collider.isTrigger;
        }

        private RepositionResult Validate(Collider2D target)
        {
            if (!float.IsFinite(_motor.LeftEdge) || !float.IsFinite(_motor.RightEdge))
                return RepositionResult.ArenaUnavailable;

            Bounds body = _motor.ColliderBounds;
            Vector2 center = body.center;
            center.x += Destination - _motor.Position.x;
            float half = body.extents.x;
            if (center.x - half < _motor.LeftEdge + WallClearance ||
                center.x + half > _motor.RightEdge - WallClearance)
                return RepositionResult.OutsideArena;

            Bounds obstacle = target.bounds;
            if ((center.x - obstacle.center.x) * _behind < half + obstacle.extents.x + FighterClearance)
                return RepositionResult.TargetMoved;

            int count = Physics2D.OverlapBox(center, body.size, 0f, _solidFilter, _results);
            bool occupied = count == _results.Length;
            for (int i = 0; i < count; i++)
            {
                if (_results[i] && !_motor.OwnsCollider(_results[i])) occupied = true;
                _results[i] = null;
            }
            return occupied ? RepositionResult.Occupied : RepositionResult.Planned;
        }
    }
}