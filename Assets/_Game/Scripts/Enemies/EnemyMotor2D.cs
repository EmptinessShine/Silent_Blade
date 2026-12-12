using SilentBlade.Combat.Prototype;
using UnityEngine;

namespace SilentBlade.Enemies
{
    [DefaultExecutionOrder(-5)]
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class EnemyMotor2D : MonoBehaviour
    {
        [SerializeField] private Transform visual;

        private Rigidbody2D _body;
        private BoxCollider2D _collider;
        private EnemyCombatant _combatant;
        private DuelFighterSpacing _duelSpacing;
        private bool _combatMovementEnabled = true;
        private float _knockbackRemaining;
        private float _knockbackSpeed;
        private double _knockbackStep = double.NaN;
        private Vector3 _visualScale;
        private int _initialFacing;
        private float _leftWall = float.NegativeInfinity;
        private float _rightWall = float.PositiveInfinity;

        internal float LeftEdge => _leftWall;
        internal float RightEdge => _rightWall;
        public Vector2 Position => _body.position;
        public Vector2 SpawnPosition { get; private set; }
        public int FacingDirection { get; private set; }

        private void Awake()
        {
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            _combatant = GetComponent<EnemyCombatant>();
            SpawnPosition = _body.position;
            _initialFacing = transform.right.x < 0f ? -1 : 1;
            if (visual != null) _visualScale = visual.localScale;
            Face(_initialFacing);
        }

        public void SetArenaBounds(float leftInnerEdge, float rightInnerEdge)
        {
            _leftWall = leftInnerEdge;
            _rightWall = rightInnerEdge;
        }

        public void SetDuelSpacing(DuelFighterSpacing spacing) => _duelSpacing = spacing;

        internal bool IsAtDuelContact => _duelSpacing?.AtEnemyContact() ?? false;

        private bool CanMove => _combatMovementEnabled && (!_combatant || _combatant.IsAlive);

        internal void SetCombatMovement(bool enabled)
        {
            _combatMovementEnabled = enabled;
            if (!enabled) CancelMotion();
        }

        public bool RequestKnockback(int direction, float distance, float seconds)
        {
            if (!isActiveAndEnabled || !CanMove || direction == 0 || !float.IsFinite(distance) ||
                !float.IsFinite(seconds) || distance <= 0f || seconds <= 0f) return false;
            _knockbackRemaining = seconds;
            _knockbackSpeed = Mathf.Sign(direction) * distance / seconds;
            return true;
        }

        private void FixedUpdate()
        {
            if (_knockbackRemaining <= 0f) return;
            if (!CanMove)
            {
                CancelMotion();
                return;
            }
            float step = Mathf.Min(Time.fixedDeltaTime, _knockbackRemaining);
            _knockbackRemaining -= step;
            _knockbackStep = Time.fixedTimeAsDouble;
            MoveToX(_body.position.x + _knockbackSpeed * step);
        }

        public void CancelMotion()
        {
            _knockbackRemaining = _knockbackSpeed = 0f;
            _knockbackStep = double.NaN;
            Stop();
        }

        private void OnDisable()
        {
            if (_body) CancelMotion();
        }

        public float ClampX(float x)
        {
            float halfWidth = _collider.bounds.extents.x;
            float min = _leftWall + halfWidth;
            float max = _rightWall - halfWidth;
            return min <= max ? Mathf.Clamp(x, min, max) : (_leftWall + _rightWall) * 0.5f;
        }

        public void StepTowards(float destinationX, float speed, float seconds)
        {
            if (!CanMove || _knockbackStep == Time.fixedTimeAsDouble) return;
            MoveToX(Mathf.MoveTowards(_body.position.x, ClampX(destinationX), Mathf.Max(0f, speed) * seconds));
        }

        private void MoveToX(float x)
        {
            Vector2 position = _body.position;
            x = ClampX(x);
            if (_duelSpacing != null) x = _duelSpacing.ReserveX(_collider, x);
            _body.MovePosition(new Vector2(x, position.y));
        }

        public void Face(int direction)
        {
            if (direction == 0) return;
            FacingDirection = direction < 0 ? -1 : 1;
            if (visual != null)
            {
                Vector3 scale = _visualScale;
                scale.x *= FacingDirection * _initialFacing;
                visual.localScale = scale;
            }
        }

        public void FaceTowards(float x)
        {
            float offset = x - Position.x;
            if (Mathf.Abs(offset) > 0.001f) Face(offset < 0f ? -1 : 1);
        }

        public void Stop()
        {
            if (_knockbackStep == Time.fixedTimeAsDouble) return;
            _body.linearVelocity = Vector2.zero;
            if (_duelSpacing != null) _duelSpacing.ReserveX(_collider, _body.position.x);
            _body.MovePosition(_body.position);
        }

        internal Bounds ColliderBounds => _collider.bounds;
        internal bool OwnsCollider(Collider2D other) => other.attachedRigidbody == _body;

        // Called only after the special has reserved time and freshly checked the landing.
        internal void CommitReposition(float x, float targetX)
        {
            _body.position = new Vector2(x, _body.position.y);
            CancelMotion();
            FaceTowards(targetX);
        }

        public void ResetPose()
        {
            _body.position = new Vector2(ClampX(SpawnPosition.x), SpawnPosition.y);
            CancelMotion();
            Face(_initialFacing);
        }
    }
}
