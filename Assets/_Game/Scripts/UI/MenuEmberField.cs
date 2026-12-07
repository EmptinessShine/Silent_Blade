using UnityEngine;
using UnityEngine.UI;

namespace SilentBlade.UI
{
    /// <summary>
    /// Animates the Main Menu with pooled rising fire embers, falling ash flakes,
    /// breathing firelight glow, and subtle key-art parallax scaling.
    /// </summary>
    public class MenuEmberField : MonoBehaviour
    {
        [Header("Sprites & Targets")]
        [SerializeField] private Sprite emberSprite;
        [SerializeField] private Sprite ashSprite;
        [SerializeField] private Image fireGlowImage;
        [SerializeField] private RectTransform backgroundRect;

        [Header("Particle Counts")]
        [SerializeField] private int emberCount = 34;
        [SerializeField] private int ashCount = 22;

        private struct Particle
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 AnchorPos;
            public float SpeedY;
            public float DriftX;
            public float SwayAmp;
            public float SwayFreq;
            public float RotSpeed;
            public float Phase;
            public float BaseAlpha;
            public Color BaseColor;
            public bool Rising;
        }

        private Particle[] _particles;
        private RectTransform _container;
        private Vector3 _bgBaseScale = Vector3.one;

        public void Configure(
            Sprite ember,
            Sprite ash = null,
            Image fireGlow = null,
            RectTransform bgRect = null,
            int embers = 34,
            int ashes = 22)
        {
            emberSprite = ember;
            ashSprite = ash;
            fireGlowImage = fireGlow;
            backgroundRect = bgRect;
            emberCount = embers;
            ashCount = ashes;
        }

        private void Start()
        {
            _container = GetComponent<RectTransform>();
            if (backgroundRect != null) _bgBaseScale = backgroundRect.localScale;
            if (_container == null) return;

            int eCount = emberSprite != null ? Mathf.Clamp(emberCount, 0, 50) : 0;
            int aCount = ashSprite != null ? Mathf.Clamp(ashCount, 0, 40) : 0;
            _particles = new Particle[eCount + aCount];

            float w = Mathf.Max(1920f, _container.rect.width);
            float h = Mathf.Max(1080f, _container.rect.height);

            for (int i = 0; i < eCount; i++)
            {
                _particles[i] = CreateParticle(i, true, emberSprite, w, h);
            }
            for (int i = 0; i < aCount; i++)
            {
                _particles[eCount + i] = CreateParticle(i, false, ashSprite, w, h);
            }
        }

        private Particle CreateParticle(int idx, bool rising, Sprite sprite, float w, float h)
        {
            GameObject go = new GameObject(rising ? $"Ember_{idx:00}" : $"Ash_{idx:00}", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            float size = rising ? Random.Range(7f, 18f) : Random.Range(6f, 14f);
            rt.sizeDelta = new Vector2(size, size);

            Image img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;

            Color c;
            if (rising)
            {
                c = (idx % 3 == 0)
                    ? new Color(0.95f, 0.28f, 0.16f, 1f)
                    : new Color(1.00f, 0.62f, 0.22f, 1f);
            }
            else
            {
                c = new Color(0.78f, 0.75f, 0.70f, 1f);
            }

            Vector2 pos = new Vector2(Random.Range(-w * 0.5f, w * 0.5f), Random.Range(-h * 0.5f, h * 0.5f));
            rt.anchoredPosition = pos;

            return new Particle
            {
                Rect = rt,
                Image = img,
                AnchorPos = pos,
                SpeedY = rising ? Random.Range(32f, 88f) : -Random.Range(18f, 44f),
                DriftX = rising ? Random.Range(-8f, 8f) : Random.Range(10f, 26f),
                SwayAmp = rising ? Random.Range(10f, 30f) : Random.Range(14f, 34f),
                SwayFreq = Random.Range(0.7f, 1.9f),
                RotSpeed = rising ? 0f : Random.Range(-90f, 90f),
                Phase = Random.Range(0f, Mathf.PI * 2f),
                BaseAlpha = rising ? Random.Range(0.35f, 0.88f) : Random.Range(0.18f, 0.48f),
                BaseColor = c,
                Rising = rising
            };
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float t = Time.unscaledTime;

            if (fireGlowImage != null)
            {
                float glowPulse = 0.42f + 0.26f * Mathf.Sin(t * 1.4f) + 0.10f * Mathf.Sin(t * 3.7f);
                Color gc = fireGlowImage.color;
                gc.a = Mathf.Clamp01(glowPulse);
                fireGlowImage.color = gc;
            }

            if (backgroundRect != null)
            {
                float scaleFactor = 1.015f + 0.015f * Mathf.Sin(t * 0.28f);
                backgroundRect.localScale = _bgBaseScale * scaleFactor;
            }

            if (_particles == null || _container == null) return;
            float halfW = Mathf.Max(960f, _container.rect.width * 0.5f);
            float halfH = Mathf.Max(540f, _container.rect.height * 0.5f);

            for (int i = 0; i < _particles.Length; i++)
            {
                Particle p = _particles[i];
                p.AnchorPos.y += p.SpeedY * dt;
                p.AnchorPos.x += p.DriftX * dt;

                if (p.Rising && p.AnchorPos.y > halfH + 28f)
                {
                    p.AnchorPos.y = -halfH - 28f;
                    p.AnchorPos.x = Random.Range(-halfW, halfW);
                }
                else if (!p.Rising && (p.AnchorPos.y < -halfH - 28f || p.AnchorPos.x > halfW + 28f))
                {
                    p.AnchorPos.y = halfH + 28f;
                    p.AnchorPos.x = Random.Range(-halfW * 1.1f, halfW * 0.8f);
                }

                float swayX = Mathf.Sin(t * p.SwayFreq + p.Phase) * p.SwayAmp;
                p.Rect.anchoredPosition = new Vector2(p.AnchorPos.x + swayX, p.AnchorPos.y);
                if (!p.Rising) p.Rect.Rotate(0f, 0f, p.RotSpeed * dt);

                float pulse = 0.62f + 0.38f * Mathf.Sin(t * (p.SwayFreq * 1.5f) + p.Phase);
                Color col = p.BaseColor;
                col.a = p.BaseAlpha * pulse;
                p.Image.color = col;

                _particles[i] = p;
            }
        }
    }
}
