using SilentBlade.Combat.Prototype;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Horizontal Rigidbody2D movement, facing and arena clamping for the hero.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class PlayerMotor2D : MonoBehaviour
    {
        [Tooltip("Child that holds the sprite; it is mirrored to face left/right.")]
        [SerializeField] private Transform visual;

        private Rigidbody2D _body;
        private BoxCollider2D _collider;
        private DuelFighterSpacing _duelSpacing;
        private Vector3 _visualScale = Vector3.one;
        private bool _initialized;
        private float _leftWall = float.NegativeInfinity;
        private float _rightWall = float.PositiveInfinity;

        public Vector2 Position => _body != null ? _body.position : (Vector2)transform.position;
        public Vector2 SpawnPosition { get; private set; }
        public int FacingDirection { get; private set; } = 1;

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            _body = GetComponent<Rigidbody2D>();
            _collider = GetComponent<BoxCollider2D>();
            SpawnPosition = _body.position;
            if (visual != null) _visualScale = visual.localScale;
            Face(transform.right.x < 0f ? -1 : 1);
        }

        public void SetArenaBounds(float leftInnerEdge, float rightInnerEdge)
        {
            _leftWall = leftInnerEdge;
            _rightWall = rightInnerEdge;
        }

        public void SetDuelSpacing(DuelFighterSpacing spacing) => _duelSpacing = spacing;

        public float ClampX(float x)
        {
            float halfWidth = _collider != null ? _collider.bounds.extents.x : 0f;
            float min = _leftWall + halfWidth;
            float max = _rightWall - halfWidth;
            return min <= max ? Mathf.Clamp(x, min, max) : (_leftWall + _rightWall) * 0.5f;
        }

        public void Move(int direction, float speed, float seconds)
        {
            if (direction == 0)
            {
                Stop();
                return;
            }

            Face(direction);
            Vector2 position = _body.position;
            float x = ClampX(position.x + Mathf.Sign(direction) * Mathf.Max(0f, speed) * seconds);
            if (_duelSpacing != null) x = _duelSpacing.ReserveX(_collider, x);
            if (!Mathf.Approximately(x, position.x)) _body.MovePosition(new Vector2(x, position.y));
            else Stop();
        }

        public void Face(int direction)
        {
            if (direction == 0) return;
            FacingDirection = direction < 0 ? -1 : 1;
            if (visual == null) return;
            Vector3 scale = _visualScale;
            scale.x = Mathf.Abs(scale.x) * FacingDirection;
            visual.localScale = scale;
        }

        public void FaceTowards(float x)
        {
            float offset = x - Position.x;
            if (Mathf.Abs(offset) > 0.001f) Face(offset < 0f ? -1 : 1);
        }

        public void Stop()
        {
            if (_body == null) return;
            _body.linearVelocity = Vector2.zero;
            if (_duelSpacing != null)
            {
                _duelSpacing.ReserveX(_collider, _body.position.x);
                _body.MovePosition(_body.position);
            }
        }

        public void ResetPose()
        {
            Initialize();
            _body.position = new Vector2(ClampX(SpawnPosition.x), SpawnPosition.y);
            transform.position = _body.position;
            Stop();
            Face(1);
        }
    }
}
