using System;
using UnityEngine;

namespace SilentBlade.Data
{
    /// <summary>
    /// Data-driven Forge upgrade costs and stat bonuses (max 3 tiers per stat).
    /// </summary>
    [CreateAssetMenu(fileName = "UpgradeConfig", menuName = "Silent Blade/Upgrade Config")]
    public class UpgradeConfig : ScriptableObject
    {
        [Serializable]
        public class UpgradeTrack
        {
            public string id;
            public string titleKey;
            public string descriptionKey;
            public int[] goldCosts = { 100, 180, 280 };
            public float bonusPerLevel = 0.05f;
        }

        public UpgradeTrack bladeDamage = new UpgradeTrack
        {
            id = "blade",
            titleKey = "ui.forge.blade_title",
            descriptionKey = "ui.forge.blade_desc",
            goldCosts = new[] { 100, 180, 280 },
            bonusPerLevel = 0.05f
        };

        public UpgradeTrack armorDurability = new UpgradeTrack
        {
            id = "armor",
            titleKey = "ui.forge.armor_title",
            descriptionKey = "ui.forge.armor_desc",
            goldCosts = new[] { 100, 180, 280 },
            bonusPerLevel = 0.05f
        };

        public UpgradeTrack blightCharge = new UpgradeTrack
        {
            id = "blight",
            titleKey = "ui.forge.blight_title",
            descriptionKey = "ui.forge.blight_desc",
            goldCosts = new[] { 120, 200, 300 },
            bonusPerLevel = 0.10f
        };

        public UpgradeTrack GetTrack(string id)
        {
            if (id == "blade") return bladeDamage;
            if (id == "armor") return armorDurability;
            if (id == "blight") return blightCharge;
            return null;
        }
    }
}
