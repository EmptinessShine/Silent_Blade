using UnityEngine;

namespace SilentBlade.Enemies
{
    // Reuses bounded sprite slots. Lifetimes and motion are independent of combat.
    internal sealed class EnemyVfxPool
    {
        private struct Slot
        {
            public SpriteRenderer Renderer;
            public Vector2 Position, Velocity, Size;
            public Color Color;
            public float Remaining, Lifetime, Angle, Growth;
            public bool Spark;
        }

        private readonly Transform _root;
        private readonly Slot[] _slots;
        private int _next;
        internal int Capacity => _slots.Length;
        internal int Allocated { get; private set; }
        internal int Active { get; private set; }

        internal EnemyVfxPool(Transform root, int capacity)
        {
            _root = root;
            _slots = new Slot[capacity];
        }

        internal static SpriteRenderer Create(Transform parent, string name)
        {
            var node = new GameObject(name, typeof(SpriteRenderer));
            node.transform.SetParent(parent, false);
            var renderer = node.GetComponent<SpriteRenderer>();
            renderer.enabled = false;
            return renderer;
        }

        internal static void Draw(SpriteRenderer renderer, Sprite sprite, Vector2 position,
            Vector2 size, float angle, Color color, int layer, int order)
        {
            if (!sprite)
            {
                renderer.enabled = false;
                return;
            }

            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingLayerID = layer;
            renderer.sortingOrder = order;
            Vector3 dimensions = sprite.bounds.size;
            renderer.transform.localScale = new Vector3(size.x / dimensions.x, size.y / dimensions.y, 1);
            renderer.transform.SetPositionAndRotation(new Vector3(position.x, position.y, 0),
                Quaternion.Euler(0, 0, angle));
            renderer.enabled = color.a > .005f;
        }

        internal void Emit(Sprite sprite, Vector2 position, Vector2 size, float angle, Color color,
            float lifetime, int layer, int order, Vector2 velocity = default, float growth = 0, bool spark = false)
        {
            if (!sprite || _slots.Length == 0) return;
            ref Slot slot = ref _slots[_next];
            _next = (_next + 1) % _slots.Length;
            if (!slot.Renderer)
            {
                slot.Renderer = Create(_root, "Pooled Sprite");
                Allocated++;
            }
            if (slot.Remaining <= 0) Active++;
            slot.Position = position;
            slot.Velocity = velocity;
            slot.Size = size;
            slot.Angle = angle;
            slot.Color = color;
            slot.Remaining = slot.Lifetime = lifetime;
            slot.Growth = growth;
            slot.Spark = spark;
            Draw(slot.Renderer, sprite, position, size, angle, color, layer, order);
        }

        internal void Step(float dt)
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                ref Slot slot = ref _slots[i];
                if (slot.Remaining <= 0) continue;
                slot.Remaining = Mathf.Max(0, slot.Remaining - dt);
                if (slot.Remaining == 0)
                {
                    slot.Renderer.enabled = false;
                    Active--;
                    continue;
                }

                slot.Position += slot.Velocity * dt;
                if (slot.Spark) slot.Velocity.y -= dt * 4;
                float fraction = slot.Remaining / slot.Lifetime;
                Color color = slot.Color;
                color.a *= fraction;
                Draw(slot.Renderer, slot.Renderer.sprite, slot.Position,
                    slot.Size * (1 + (1 - fraction) * slot.Growth), slot.Angle, color,
                    slot.Renderer.sortingLayerID, slot.Renderer.sortingOrder);
            }
        }

        internal void Clear()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].Remaining = 0;
                if (_slots[i].Renderer) _slots[i].Renderer.enabled = false;
            }
            Active = _next = 0;
        }
    }
}