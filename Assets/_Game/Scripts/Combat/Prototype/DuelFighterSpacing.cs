using UnityEngine;

namespace SilentBlade.Combat.Prototype
{
    // One shared reservation for the two kinematic bodies in a production duel.
    public sealed class DuelFighterSpacing
    {
        private readonly BoxCollider2D _hero;
        private readonly BoxCollider2D _enemy;
        private double _step = double.NaN;
        private float _heroX;
        private float _enemyX;

        public DuelFighterSpacing(BoxCollider2D hero, BoxCollider2D enemy)
        {
            _hero = hero;
            _enemy = enemy;
        }

        internal bool AtEnemyContact()
        {
            if (!_hero || !_enemy || !_hero.enabled || !_enemy.enabled) return false;
            Bounds hero = _hero.bounds;
            Bounds enemy = _enemy.bounds;
            return hero.min.y < enemy.max.y && hero.max.y > enemy.min.y &&
                Mathf.Abs(hero.center.x - enemy.center.x) - hero.extents.x - enemy.extents.x <= .01f;
        }

        public float ReserveX(BoxCollider2D collider, float proposedX)
        {
            if (!_hero || !_enemy || (collider != _hero && collider != _enemy)) return proposedX;
            if (_step != Time.fixedTimeAsDouble)
            {
                _step = Time.fixedTimeAsDouble;
                _heroX = _hero.attachedRigidbody.position.x;
                _enemyX = _enemy.attachedRigidbody.position.x;
            }

            bool hero = collider == _hero;
            var other = hero ? _enemy : _hero;
            float x = collider.attachedRigidbody.position.x;
            float otherX = other.attachedRigidbody.position.x;
            Bounds box = collider.bounds;
            Bounds obstacle = other.bounds;
            float result = proposedX;
            if (collider.enabled && other.enabled && box.min.y < obstacle.max.y && box.max.y > obstacle.min.y)
            {
                float ownOffset = collider.transform.TransformVector(collider.offset).x;
                float otherOffset = other.transform.TransformVector(other.offset).x;
                float center = x + ownOffset;
                float otherCenter = otherX + otherOffset;
                float reserved = hero ? _enemyX : _heroX;
                float separation = box.extents.x + obstacle.extents.x;
                bool onLeft = center < otherCenter || (center == otherCenter && hero);

                // Keep the current side even when already overlapping. Movement away is allowed.
                // Reserve against both the current position and any inward move already requested this tick.
                result = onLeft
                    ? Mathf.Min(proposedX, Mathf.Max(x, Mathf.Min(otherX, reserved) + otherOffset - ownOffset - separation))
                    : Mathf.Max(proposedX, Mathf.Min(x, Mathf.Max(otherX, reserved) + otherOffset - ownOffset + separation));
            }

            if (hero) _heroX = result;
            else _enemyX = result;
            return result;
        }
    }
}
