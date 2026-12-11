using System;
using SilentBlade.Save;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Builds the hero's cut-out rig (body, head, arms, shins, sword, shield) under the Visual
    /// transform and dresses it from the Forge levels: armor level picks the armor set and its
    /// shield, blade level picks the sword. The hero always wears the best tier bought so far
    /// and re-dresses live when the save changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HeroAppearance : MonoBehaviour
    {
        [SerializeField] private HeroWardrobe wardrobe;
        [Tooltip("Parent of the rig. Defaults to a child named \"Visual\" (flipped by PlayerMotor2D).")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private int baseSortingOrder = 10;
        [Tooltip("Dress from SaveManager's Forge levels and follow its changes.")]
        [SerializeField] private bool followSaveData = true;

        private SpriteRenderer[] _renderers;
        private SpriteRenderer _shinBack, _shinFront, _body, _head, _weapon, _armFront, _armBack, _shield;
        private Transform _handFront, _handBack;
        private Color _tint = Color.white;
        private float _strike;
        private bool _subscribed;

        public HeroWardrobe Wardrobe => wardrobe;
        public HeroWardrobe.ArmorTier Armor { get; private set; }
        public int ArmorLevel { get; private set; } = -1;
        public int WeaponLevel { get; private set; } = -1;
        public int BlightLevel { get; private set; } = -1;
        public bool IsBuilt => PoseRoot != null;

        public Transform PoseRoot { get; private set; }
        public Transform Body { get; private set; }
        public Transform Head { get; private set; }
        public Transform ArmFront { get; private set; }
        public Transform ArmBack { get; private set; }
        public Transform ShinFront { get; private set; }
        public Transform ShinBack { get; private set; }
        public Transform Weapon { get; private set; }
        public Transform Shield { get; private set; }

        public Vector2 HipPosition => Armor != null ? Armor.hip : new Vector2(0f, 0.87f);
        public float ArmFrontDrawnAngle => Armor != null ? Armor.armFrontAngle : 0f;
        public float ArmBackDrawnAngle => Armor != null ? Armor.armBackAngle : 0f;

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
            SaveData data = SaveManager.Instance != null ? SaveManager.Instance.Data : null;
            if (data == null) return;
            Apply(data.armorLevel, data.bladeLevel, data.blightLevel);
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

            HeroWardrobe.ArmorTier armor = wardrobe != null ? wardrobe.GetArmor(armorLevel) : null;
            HeroWardrobe.WeaponTier weapon = wardrobe != null ? wardrobe.GetWeapon(weaponLevel) : null;
            Armor = armor;

            _body.sprite = armor?.body;
            _head.sprite = armor?.head;
            _armFront.sprite = armor?.armFront;
            _armBack.sprite = armor?.armBack;
            _shinFront.sprite = armor?.shinFront;
            _shinBack.sprite = armor?.shinBack;
            _shield.sprite = armor?.shield;
            _weapon.sprite = weapon?.sprite;

            if (armor != null)
            {
                Body.localPosition = armor.hip;
                Head.localPosition = armor.neck;
                ArmFront.localPosition = armor.shoulderFront;
                ArmBack.localPosition = armor.shoulderBack;
                ShinFront.localPosition = armor.kneeFront;
                ShinBack.localPosition = armor.kneeBack;
                _handFront.localPosition = armor.gripFront;
                _handBack.localPosition = armor.gripBack;
            }

            RefreshColors();
            AppearanceChanged?.Invoke();
        }

        /// <summary>Dark Strike glow on the sword, 0..1.</summary>
        public void SetGlowBoost(float boost)
        {
            boost = Mathf.Clamp01(boost);
            if (Mathf.Approximately(boost, _strike)) return;
            _strike = boost;
            RefreshColors();
        }

        /// <summary>Multiplies every part's colour (hurt flash). White = normal.</summary>
        public void SetTint(Color tint)
        {
            if (tint == _tint) return;
            _tint = tint;
            RefreshColors();
        }

        private void RefreshColors()
        {
            if (_renderers == null) return;
            foreach (SpriteRenderer r in _renderers) r.color = _tint;
            Color strike = wardrobe != null ? wardrobe.darkStrikeTint : new Color(1f, 0.55f, 0.3f);
            _weapon.color = Color.Lerp(Color.white, strike, _strike) * _tint;
        }

        /// <summary>Creates the rig once. Safe to call repeatedly.</summary>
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

            PoseRoot = NewNode("HeroRig", visualRoot);
            Body = NewNode("Body", PoseRoot);
            _body = AddRenderer(Body.gameObject, 2);
            _shinBack = NewPart("ShinBack", Body, 0);
            _shinFront = NewPart("ShinFront", Body, 1);
            _head = NewPart("Head", Body, 3);
            _armFront = NewPart("ArmFront", Body, 5);
            _handFront = NewNode("HandFront", _armFront.transform);
            _weapon = NewPart("Weapon", _handFront, 4);
            _armBack = NewPart("ArmBack", Body, 6);
            _handBack = NewNode("HandBack", _armBack.transform);
            _shield = NewPart("Shield", _handBack, 7);

            Head = _head.transform;
            ArmFront = _armFront.transform;
            ArmBack = _armBack.transform;
            ShinFront = _shinFront.transform;
            ShinBack = _shinBack.transform;
            Weapon = _weapon.transform;
            Shield = _shield.transform;

            _renderers = new[] { _shinBack, _shinFront, _body, _head, _weapon, _armFront, _armBack, _shield };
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

        private SpriteRenderer NewPart(string name, Transform parent, int order)
        {
            return AddRenderer(NewNode(name, parent).gameObject, order);
        }

        private SpriteRenderer AddRenderer(GameObject go, int order)
        {
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sortingOrder = baseSortingOrder + order;
            return r;
        }
    }
}
