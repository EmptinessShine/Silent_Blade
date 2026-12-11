using UnityEngine;

namespace SilentBlade.Enemies
{
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public sealed class EnemyMotor2D : MonoBehaviour
    {
        [SerializeField] private Transform visual;

        private Rigidbody2D _body;
        private BoxCollider2D _collider;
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

        public float ClampX(float x)
        {
            float halfWidth = _collider.bounds.extents.x;
            float min = _leftWall + halfWidth;
            float max = _rightWall - halfWidth;
            return min <= max ? Mathf.Clamp(x, min, max) : (_leftWall + _rightWall) * 0.5f;
        }

        public void StepTowards(float destinationX, float speed, float seconds)
        {
            Vector2 position = _body.position;
            float x = Mathf.MoveTowards(position.x, ClampX(destinationX), Mathf.Max(0f, speed) * seconds);
            if (x != position.x) _body.MovePosition(new Vector2(x, position.y));
            else Stop();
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
            _body.linearVelocity = Vector2.zero;
            _body.MovePosition(_body.position);
        }

        internal Bounds ColliderBounds => _collider.bounds;
        internal bool OwnsCollider(Collider2D other) => other.attachedRigidbody == _body;

        // Called only after the special has reserved time and freshly checked the landing.
        internal void CommitReposition(float x, float targetX)
        {
            _body.position = new Vector2(x, _body.position.y);
            Stop();
            FaceTowards(targetX);
        }

        public void ResetPose()
        {
            _body.position = new Vector2(ClampX(SpawnPosition.x), SpawnPosition.y);
            Stop();
            Face(_initialFacing);
        }
    }
}
