using System;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// Every look the hero can wear. Armor tier i (its hand-drawn animation frames and its shield)
    /// is worn at Forge "armor" level i; weapon tier i is held at Forge "blade" level i.
    /// The asset is written by Tools/HeroArt/cut_frames.py together with the frame sprites.
    /// </summary>
    [CreateAssetMenu(fileName = "HeroWardrobe", menuName = "Silent Blade/Hero Wardrobe")]
    public sealed class HeroWardrobe : ScriptableObject
    {
        public const string ResourcesPath = "Player/HeroWardrobe";

        /// <summary>
        /// One animation. Frame sprites have their pivot on the ground under the hero.
        /// weapon[i] / shield[i]: x, y = grip in units from that pivot; z = angle in degrees
        /// (0 = blade / shield upright, + = counter-clockwise); w = 1 drawn over the body,
        /// -1 drawn behind it, 0 hidden.
        /// </summary>
        [Serializable]
        public sealed class Clip
        {
            public Sprite[] frames = new Sprite[0];
            [Tooltip("Per frame: only the fists holding the sword / shield, drawn over them so the fingers close round the grip.")]
            public Sprite[] fists = new Sprite[0];
            public Vector4[] weapon = new Vector4[0];
            public Vector4[] shield = new Vector4[0];

            public int Length => frames != null ? frames.Length : 0;
            public Sprite Fists(int i) => fists != null && i < fists.Length ? fists[i] : null;
            public Vector4 Weapon(int i) => weapon != null && i < weapon.Length ? weapon[i] : Vector4.zero;
            public Vector4 Shield(int i) => shield != null && i < shield.Length ? shield[i] : Vector4.zero;
        }

        [Serializable]
        public sealed class FrameSet
        {
            public Clip idle, walk, light, heavy, block, hurt, death;
            public bool HasFrames => idle != null && idle.Length > 0;
        }

        [Serializable]
        public sealed class ArmorTier
        {
            public string id;
            public Sprite shield;
            public FrameSet frames;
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

        /// <summary>
        /// Frames for an armor level. A tier whose frames are not drawn yet borrows the closest
        /// lower tier that has them, so the hero is never invisible.
        /// </summary>
        public FrameSet GetFrames(int level)
        {
            if (armorTiers == null || armorTiers.Length == 0) return null;
            int start = Mathf.Clamp(level, 0, armorTiers.Length - 1);
            for (int i = start; i >= 0; i--)
                if (armorTiers[i].frames != null && armorTiers[i].frames.HasFrames) return armorTiers[i].frames;
            for (int i = start + 1; i < armorTiers.Length; i++)
                if (armorTiers[i].frames != null && armorTiers[i].frames.HasFrames) return armorTiers[i].frames;
            return null;
        }

        private static T Pick<T>(T[] tiers, int level) where T : class
        {
            if (tiers == null || tiers.Length == 0) return null;
            return tiers[Mathf.Clamp(level, 0, tiers.Length - 1)];
        }
    }
}
