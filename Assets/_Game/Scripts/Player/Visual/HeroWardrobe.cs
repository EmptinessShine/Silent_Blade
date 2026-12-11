using System;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Every look the hero can wear, cut from the hand-drawn art. Armor tier i (and its shield)
    /// is worn at Forge "armor" level i; weapon tier i is held at Forge "blade" level i.
    /// The asset is written by Tools/HeroArt/cut_hero.py together with the sprites.
    /// </summary>
    [CreateAssetMenu(fileName = "HeroWardrobe", menuName = "Silent Blade/Hero Wardrobe")]
    public sealed class HeroWardrobe : ScriptableObject
    {
        public const string ResourcesPath = "Player/HeroWardrobe";

        /// <summary>One armor set: its parts plus where their joints sit (units, relative to the hip, y up).</summary>
        [Serializable]
        public sealed class ArmorTier
        {
            public string id;
            public Sprite body;
            public Sprite head;
            public Sprite armFront;
            public Sprite armBack;
            public Sprite shinFront;
            public Sprite shinBack;
            public Sprite shield;

            [Header("Rig layout")]
            [Tooltip("Hip position relative to the feet.")]
            public Vector2 hip = new Vector2(0f, 0.87f);
            public Vector2 neck;
            public Vector2 shoulderFront;
            public Vector2 shoulderBack;
            public Vector2 kneeFront;
            public Vector2 kneeBack;
            [Tooltip("Sword grip relative to the front shoulder, as drawn.")]
            public Vector2 gripFront;
            [Tooltip("Shield grip relative to the back shoulder, as drawn.")]
            public Vector2 gripBack;
            [Tooltip("Angle of the drawn front arm (0 = hanging straight down, + = toward the enemy).")]
            public float armFrontAngle;
            public float armBackAngle;
        }

        [Serializable]
        public sealed class WeaponTier
        {
            public string id;
            [Tooltip("Blade pointing up, pivot on the grip.")]
            public Sprite sprite;
        }

        public ArmorTier[] armorTiers = new ArmorTier[0];
        public WeaponTier[] weaponTiers = new WeaponTier[0];

        [Header("Dark Strike")]
        public Color darkStrikeTint = new Color(1f, 0.55f, 0.3f, 1f);

        public ArmorTier GetArmor(int level) => Pick(armorTiers, level);
        public WeaponTier GetWeapon(int level) => Pick(weaponTiers, level);

        private static T Pick<T>(T[] tiers, int level) where T : class
        {
            if (tiers == null || tiers.Length == 0) return null;
            return tiers[Mathf.Clamp(level, 0, tiers.Length - 1)];
        }
    }
}
