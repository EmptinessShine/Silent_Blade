using System.Collections.Generic;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Strike effects drawn on top of the hand-drawn hero:
    /// a fading slash trail behind the sword while a strike connects, and the Dark Strike look:
    /// a dark trail with a burning edge, a pulsing aura, rising embers and a shock ring when it lands.
    /// Pure visuals: reads PlayerController, never changes combat state.
    /// HeroAnimator adds it at runtime, so prefabs need no changes.
    /// </summary>
    [DefaultExecutionOrder(100)] // after HeroAnimator has placed the sword for this frame
    [RequireComponent(typeof(HeroAppearance))]
    public sealed class HeroStrikeFx : MonoBehaviour
    {
        [Header("Slash trail")]
        [SerializeField] private float lightTrailSeconds = 0.12f;
        [SerializeField] private float heavyTrailSeconds = 0.18f;
        [SerializeField] private float darkTrailSeconds = 0.26f;
        [Tooltip("Where the trail starts along the blade, 0 = grip, 1 = tip.")]
        [SerializeField, Range(0f, 1f)] private float trailInner = 0.3f;
        [SerializeField] private Color trailColor = new Color(0.92f, 0.95f, 1f, 0.75f);
        [SerializeField] private Color darkTrailCore = new Color(0.12f, 0.02f, 0.08f, 0.95f);

        [Header("Dark Strike")]
        [SerializeField] private float auraReadyAlpha = 0.22f;
        [SerializeField] private float auraStrikeAlpha = 0.65f;
        [SerializeField] private float auraSize = 2.6f;
        [SerializeField] private int emberCount = 18;

        private const int Substeps = 6;
        private const int MaxSamples = 96;

        private struct Sample { public Vector2 pivot, dir; public float time; }

        private HeroAppearance _appearance;
        private PlayerController _controller;
        private readonly List<Sample> _samples = new List<Sample>(MaxSamples);
        private Vector2 _lastPivot, _lastDir;
        private bool _hasLast;
        private float _time, _trailLife;
        private bool _trailDark;

        private Mesh _mesh;
        private Transform _trailNode;
        private SpriteRenderer _aura, _ring;
        private readonly List<Ember> _embers = new List<Ember>();
        private float _ringAge = -1f, _emberClock;
        private PlayerAttackStage _prevStage;
        private bool _built;

        private sealed class Ember { public SpriteRenderer r; public Vector2 pos, vel; public float age = -1f, life; }

        private void Awake()
        {
            _appearance = GetComponent<HeroAppearance>();
            _controller = GetComponent<PlayerController>();
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
            if (_trailNode != null) Destroy(_trailNode.gameObject);
        }

        private void LateUpdate()
        {
            if (_controller == null || _appearance == null || !_appearance.IsBuilt) return;
            Build();
            float dt = Time.deltaTime;
            _time += dt;

            PlayerAttackKind attack = _controller.CurrentAttack;
            PlayerAttackStage stage = _controller.State == PlayerState.Attack ? _controller.AttackStage : PlayerAttackStage.None;
            bool dark = attack == PlayerAttackKind.DarkStrike && stage != PlayerAttackStage.None;

            UpdateTrail(attack, stage);
            UpdateDark(dark, stage, dt);
            _prevStage = stage;
        }

        // ---------- trail ----------

        private void UpdateTrail(PlayerAttackKind attack, PlayerAttackStage stage)
        {
            bool cutting = stage == PlayerAttackStage.Active
                || (stage == PlayerAttackStage.Recovery && _prevStage == PlayerAttackStage.Active);
            SpriteRenderer weapon = _appearance.WeaponRenderer;
            if (cutting && weapon != null && weapon.enabled && weapon.sprite != null)
            {
                _trailDark = attack == PlayerAttackKind.DarkStrike;
                _trailLife = _trailDark ? darkTrailSeconds : attack == PlayerAttackKind.Light ? lightTrailSeconds : heavyTrailSeconds;
                Transform w = weapon.transform;
                Vector2 pivot = w.position;
                Vector2 tip = w.TransformPoint(new Vector3(0f, weapon.sprite.bounds.max.y, 0f));
                AddSample(pivot, tip - pivot);
            }
            else _hasLast = false;

            while (_samples.Count > 0 && _time - _samples[0].time > _trailLife) _samples.RemoveAt(0);
            RebuildMesh();
        }

        private void AddSample(Vector2 pivot, Vector2 dir)
        {
            if (_hasLast && ((pivot - _lastPivot).sqrMagnitude > 1e-6f || Vector2.Angle(dir, _lastDir) > 0.5f))
            {
                // The drawn frames jump; fill the gap with an arc so the trail reads as one sweep.
                float a0 = Mathf.Atan2(_lastDir.y, _lastDir.x) * Mathf.Rad2Deg;
                float a1 = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                float l0 = _lastDir.magnitude, l1 = dir.magnitude;
                for (int i = 1; i <= Substeps; i++)
                {
                    float t = i / (float)Substeps;
                    float a = Mathf.LerpAngle(a0, a1, t) * Mathf.Deg2Rad;
                    float l = Mathf.Lerp(l0, l1, t);
                    Push(Vector2.Lerp(_lastPivot, pivot, t), new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * l);
                }
            }
            else if (!_hasLast) Push(pivot, dir);
            _lastPivot = pivot;
            _lastDir = dir;
            _hasLast = true;
        }

        private void Push(Vector2 pivot, Vector2 dir)
        {
            if (_samples.Count >= MaxSamples) _samples.RemoveAt(0);
            _samples.Add(new Sample { pivot = pivot, dir = dir, time = _time });
        }

        private readonly List<Vector3> _verts = new List<Vector3>();
        private readonly List<Color> _cols = new List<Color>();
        private readonly List<int> _tris = new List<int>();

        private void RebuildMesh()
        {
            _mesh.Clear();
            if (_samples.Count < 2) return;
            _verts.Clear(); _cols.Clear(); _tris.Clear();
            Color edge = _trailDark ? DarkEdge : trailColor;
            Color core = _trailDark ? darkTrailCore : new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
            for (int i = 0; i < _samples.Count; i++)
            {
                Sample s = _samples[i];
                float fade = 1f - Mathf.Clamp01((_time - s.time) / _trailLife);
                fade *= fade;
                Vector2 inner = s.pivot + s.dir * trailInner;
                Vector2 outer = s.pivot + s.dir;
                _verts.Add(_trailNode.InverseTransformPoint(inner));
                _verts.Add(_trailNode.InverseTransformPoint(outer));
                Color c0 = core; c0.a *= fade * (_trailDark ? 1f : 0.15f);
                Color c1 = edge; c1.a *= fade;
                _cols.Add(c0);
                _cols.Add(c1);
                if (i == 0) continue;
                int b = i * 2;
                _tris.Add(b - 2); _tris.Add(b - 1); _tris.Add(b);
                _tris.Add(b - 1); _tris.Add(b + 1); _tris.Add(b);
                _tris.Add(b - 2); _tris.Add(b); _tris.Add(b - 1);   // both windings: the hero flips
                _tris.Add(b - 1); _tris.Add(b); _tris.Add(b + 1);
            }
            _mesh.SetVertices(_verts);
            _mesh.SetColors(_cols);
            _mesh.SetTriangles(_tris, 0);
            _mesh.RecalculateBounds();
        }

        private Color DarkEdge => _appearance.Wardrobe != null ? _appearance.Wardrobe.darkStrikeTint : new Color(1f, 0.55f, 0.3f, 1f);

        // ---------- dark strike ----------

        private void UpdateDark(bool dark, PlayerAttackStage stage, float dt)
        {
            bool ready = _controller.DarkStrikeReady && _controller.CurrentAttack == PlayerAttackKind.None
                && _controller.State != PlayerState.Dead;
            float alpha = dark ? auraStrikeAlpha * (0.8f + 0.2f * Mathf.Sin(_time * 28f))
                : ready ? auraReadyAlpha * (0.7f + 0.3f * Mathf.Sin(_time * 4f)) : 0f;
            Color tint = DarkEdge;
            Color aura = Color.Lerp(new Color(0.25f, 0.03f, 0.12f), tint, 0.35f);
            _aura.enabled = alpha > 0.001f;
            _aura.color = new Color(aura.r, aura.g, aura.b, alpha);
            float pulse = dark ? 1.05f + 0.05f * Mathf.Sin(_time * 20f) : 1f + 0.04f * Mathf.Sin(_time * 3f);
            _aura.transform.localScale = Vector3.one * auraSize * pulse;
            SyncOrder();

            if (dark && stage == PlayerAttackStage.Active && _prevStage != PlayerAttackStage.Active)
            {
                _ringAge = 0f;
                SpriteRenderer weapon = _appearance.WeaponRenderer;
                Vector3 at = weapon != null && weapon.enabled && weapon.sprite != null
                    ? weapon.transform.TransformPoint(new Vector3(0f, weapon.sprite.bounds.max.y * 0.75f, 0f))
                    : _aura.transform.position;
                _ring.transform.position = at;
                for (int i = 0; i < 8; i++) SpawnEmber(at, 2.2f);
            }

            if (_ringAge >= 0f)
            {
                _ringAge += dt;
                float t = _ringAge / 0.3f;
                _ring.enabled = t < 1f;
                _ring.transform.localScale = Vector3.one * Mathf.Lerp(0.3f, 2.4f, 1f - (1f - t) * (1f - t));
                _ring.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(1f - t) * 0.9f);
                if (t >= 1f) _ringAge = -1f;
            }

            if (dark || ready)
            {
                _emberClock += dt * (dark ? 40f : 6f);
                while (_emberClock >= 1f)
                {
                    _emberClock -= 1f;
                    Vector3 c = _aura.transform.position;
                    float r = auraSize * 0.3f;
                    SpawnEmber(c + new Vector3(Random.Range(-r, r), Random.Range(-r * 1.2f, r * 0.6f), 0f), dark ? 0.9f : 0.4f);
                }
            }

            foreach (Ember e in _embers)
            {
                if (e.age < 0f) continue;
                e.age += dt;
                if (e.age >= e.life) { e.age = -1f; e.r.enabled = false; continue; }
                e.vel += new Vector2(0f, 1.2f) * dt;
                e.vel *= 1f - 2f * dt;
                e.pos += e.vel * dt;
                float k = 1f - e.age / e.life;
                e.r.transform.position = e.pos;
                e.r.transform.localScale = Vector3.one * (0.05f + 0.07f * k);
                e.r.color = new Color(tint.r, tint.g * (0.6f + 0.4f * k), tint.b * k, k);
            }
        }

        private void SpawnEmber(Vector3 at, float speed)
        {
            foreach (Ember e in _embers)
            {
                if (e.age >= 0f) continue;
                e.age = 0f;
                e.life = Random.Range(0.35f, 0.7f);
                e.pos = at;
                e.vel = Random.insideUnitCircle * speed + new Vector2(0f, 0.6f);
                e.r.enabled = true;
                return;
            }
        }

        // ---------- setup ----------

        private void Build()
        {
            if (_built) return;
            _built = true;
            Transform root = _appearance.Root;

            // The trail lives in world space under the hero's parent-free node so it does not flip with him.
            _trailNode = new GameObject("HeroStrikeTrail").transform;
            _trailNode.SetParent(transform.parent, false);
            _trailNode.position = Vector3.zero;
            _mesh = new Mesh { name = "HeroStrikeTrail" };
            _mesh.MarkDynamic();
            _trailNode.gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer mr = _trailNode.gameObject.AddComponent<MeshRenderer>();
            Material mat = new Material(_appearance.BodyRenderer.sharedMaterial) { mainTexture = Texture2D.whiteTexture };
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            Sprite glow = MakeSprite(true);
            Sprite ringSprite = MakeSprite(false);
            _aura = NewSprite("DarkAura", root, glow);
            _aura.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            _ring = NewSprite("DarkRing", root.parent != null ? root.parent : root, ringSprite);
            _ring.enabled = false;
            for (int i = 0; i < emberCount; i++)
            {
                SpriteRenderer r = NewSprite("Ember", _trailNode, glow);
                r.enabled = false;
                _embers.Add(new Ember { r = r });
            }
            SyncOrder();
        }

        private void SyncOrder()
        {
            SpriteRenderer body = _appearance.BodyRenderer;
            int layer = body.sortingLayerID, order = body.sortingOrder;
            MeshRenderer mr = _trailNode.GetComponent<MeshRenderer>();
            mr.sortingLayerID = layer;
            mr.sortingOrder = order + 1;                 // over the body, under the sword (body + 2)
            _aura.sortingLayerID = layer;
            _aura.sortingOrder = order - 3;              // behind everything the hero holds
            _ring.sortingLayerID = layer;
            _ring.sortingOrder = order + 6;
            foreach (Ember e in _embers) { e.r.sortingLayerID = layer; e.r.sortingOrder = order + 5; }
        }

        private static SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            return r;
        }

        private static Sprite _glowSprite, _ringSprite;

        /// <summary>A soft round glow (or a thin soft ring), one unit across, made in code.</summary>
        private static Sprite MakeSprite(bool glow)
        {
            Sprite cached = glow ? _glowSprite : _ringSprite;
            if (cached != null) return cached;
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = glow ? "FxGlow" : "FxRing",
            };
            Color[] px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = glow
                    ? Mathf.Pow(Mathf.Clamp01(1f - d), 2f)
                    : Mathf.Clamp01(1f - Mathf.Abs(d - 0.82f) / 0.14f);
                px[y * size + x] = new Color(1f, 1f, 1f, a);
            }
            tex.SetPixels(px);
            tex.Apply(false, true);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            if (glow) _glowSprite = s; else _ringSprite = s;
            return s;
        }
    }
}
