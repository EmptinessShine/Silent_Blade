using System;
using SilentBlade.Save;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Shows the hand-drawn hero under the Visual transform and dresses him from the Forge levels:
    /// armor level picks the animation frames and the shield, blade level picks the sword.
    /// The hero always wears the best tier bought so far and re-dresses live when the save changes.
    /// HeroAnimator chooses which frame to show; this places the sword and shield in his fists.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroAppearance : MonoBehaviour
    {
        private const int BehindBody = 0, Body = 2, OverBody = 4, Fists = 6;

        [SerializeField] private HeroWardrobe wardrobe;
        [Tooltip("Parent of the hero sprites. Defaults to a child named \"Visual\" (flipped by PlayerMotor2D).")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private int baseSortingOrder = 10;
        [Tooltip("Uniform scale of the drawn hero. The idle frame is ~1.63 units tall; 1.18 makes him ~1.92, the height of the regular enemies (~1.9; bosses ~2.1).")]
        [SerializeField, Min(0.1f)] private float heroScale = 1.18f;
        [Tooltip("Dress from SaveManager's Forge levels and follow its changes.")]
        [SerializeField] private bool followSaveData = true;

        private SpriteRenderer _body, _weapon, _shield, _fists;
        private Color _tint = Color.white;
        private float _strike;
        private bool _subscribed;

        public HeroWardrobe Wardrobe => wardrobe;
        public HeroWardrobe.ArmorTier Armor { get; private set; }
        public HeroWardrobe.FrameSet Frames { get; private set; }
        public int ArmorLevel { get; private set; } = -1;
        public int WeaponLevel { get; private set; } = -1;
        public int BlightLevel { get; private set; } = -1;
        public bool IsBuilt => Root != null;

        public Transform Root { get; private set; }
        public SpriteRenderer BodyRenderer => _body;
        public SpriteRenderer WeaponRenderer => _weapon;
        public SpriteRenderer ShieldRenderer => _shield;

        public event Action AppearanceChanged;

        private void Awake() => Build();

        private void OnEnable()
        {
            if (!followSaveData || SaveManager.Instance == null || _subscribed) return;
            SaveManager.Instance.OnSaveChanged += ApplyFromSave;
            _subscribed = true;
        }

        private void Start()
        {
            OnEnable();
            if (followSaveData && SaveManager.Instance != null) ApplyFromSave();
            else if (ArmorLevel < 0) Apply(0, 0, 0);
        }

        private void OnDisable()
        {
            if (!_subscribed) return;
            if (SaveManager.Instance != null) SaveManager.Instance.OnSaveChanged -= ApplyFromSave;
            _subscribed = false;
        }

        public void SetWardrobe(HeroWardrobe newWardrobe)
        {
            wardrobe = newWardrobe;
            if (ArmorLevel >= 0) ForceApply(ArmorLevel, WeaponLevel, BlightLevel);
        }

        public void SetFollowSaveData(bool follow) => followSaveData = follow;

        public void ApplyFromSave()
        {
            SaveManager save = SaveManager.Instance;
            if (save == null || save.Data == null) return;
            Apply(save.GetEquippedLevel("armor"), save.GetEquippedLevel("blade"), save.Data.blightLevel);
        }

        /// <summary>Dresses the hero for the given Forge levels (clamped to the wardrobe's tiers).</summary>
        public void Apply(int armorLevel, int weaponLevel, int blightLevel)
        {
            armorLevel = Mathf.Max(0, armorLevel);
            weaponLevel = Mathf.Max(0, weaponLevel);
            blightLevel = Mathf.Max(0, blightLevel);
            if (armorLevel == ArmorLevel && weaponLevel == WeaponLevel && blightLevel == BlightLevel) return;
            ForceApply(armorLevel, weaponLevel, blightLevel);
        }

        private void ForceApply(int armorLevel, int weaponLevel, int blightLevel)
        {
            Build();
            ArmorLevel = armorLevel;
            WeaponLevel = weaponLevel;
            BlightLevel = blightLevel;

            Armor = wardrobe != null ? wardrobe.GetArmor(armorLevel) : null;
            Frames = wardrobe != null ? wardrobe.GetFrames(armorLevel) : null;
            HeroWardrobe.WeaponTier weapon = wardrobe != null ? wardrobe.GetWeapon(weaponLevel) : null;
            _shield.sprite = Armor?.shield;
            _weapon.sprite = weapon?.sprite;
            ShowFrame(Frames?.idle, 0);

            RefreshColors();
            AppearanceChanged?.Invoke();
        }

        /// <summary>Shows frame <paramref name="index"/> of <paramref name="clip"/> with the sword and shield in his fists.</summary>
        public void ShowFrame(HeroWardrobe.Clip clip, int index)
        {
            Build();
            if (clip == null || clip.Length == 0)
            {
                _body.sprite = null;
                _fists.sprite = null;
                _weapon.enabled = _shield.enabled = false;
                return;
            }
            index = Mathf.Clamp(index, 0, clip.Length - 1);
            _body.sprite = clip.frames[index];
            _fists.sprite = clip.Fists(index);
            Place(_weapon, clip.Weapon(index));
            Place(_shield, clip.Shield(index));
        }

        private void Place(SpriteRenderer r, Vector4 grip)
        {
            r.enabled = grip.w != 0f && r.sprite != null;
            if (!r.enabled) return;
            r.transform.localPosition = new Vector3(grip.x, grip.y, 0f);
            r.transform.localRotation = Quaternion.Euler(0f, 0f, grip.z);
            int layer = grip.w > 0f ? OverBody : BehindBody;
            r.sortingOrder = baseSortingOrder + layer + (r == _shield ? 1 : 0);
        }

        /// <summary>Dark Strike glow on the sword, 0..1.</summary>
        public void SetGlowBoost(float boost)
        {
            boost = Mathf.Clamp01(boost);
            if (Mathf.Approximately(boost, _strike)) return;
            _strike = boost;
            RefreshColors();
        }

        /// <summary>Multiplies the hero's colour (hurt flash). White = normal.</summary>
        public void SetTint(Color tint)
        {
            if (tint == _tint) return;
            _tint = tint;
            RefreshColors();
        }

        private void RefreshColors()
        {
            if (!IsBuilt) return;
            _body.color = _tint;
            _fists.color = _tint;
            _shield.color = _tint;
            Color strike = wardrobe != null ? wardrobe.darkStrikeTint : new Color(1f, 0.55f, 0.3f);
            _weapon.color = Color.Lerp(Color.white, strike, _strike) * _tint;
        }

        /// <summary>Creates the sprite renderers once. Safe to call repeatedly.</summary>
        public void Build()
        {
            if (IsBuilt) return;
            if (wardrobe == null) wardrobe = Resources.Load<HeroWardrobe>(HeroWardrobe.ResourcesPath);
            if (visualRoot == null)
            {
                Transform found = transform.Find("Visual");
                visualRoot = found != null ? found : transform;
            }

            HidePlaceholders();
            Root = NewNode("Hero", visualRoot);
            Root.localScale = new Vector3(heroScale, heroScale, 1f);
            _body = AddRenderer(NewNode("Body", Root), Body);
            _weapon = AddRenderer(NewNode("Weapon", Root), OverBody);
            _shield = AddRenderer(NewNode("Shield", Root), OverBody + 1);
            _fists = AddRenderer(NewNode("Fists", Root), Fists);
        }

        private void HidePlaceholders()
        {
            foreach (SpriteRenderer r in visualRoot.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (r.gameObject.name.StartsWith("Placeholder", StringComparison.Ordinal)) r.enabled = false;
            }
        }

        private static Transform NewNode(string name, Transform parent)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private SpriteRenderer AddRenderer(Transform t, int order)
        {
            SpriteRenderer r = t.gameObject.AddComponent<SpriteRenderer>();
            r.sortingOrder = baseSortingOrder + order;
            return r;
        }
    }
}
