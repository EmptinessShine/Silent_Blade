using System;

namespace SilentBlade.Save
{
    /// <summary>
    /// Serializable player progression and settings profile persisted locally on device.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int gold = 150;
        public int shards = 5;
        public int unlockedOpponentIndex = 0;

        public int bladeLevel = 0;
        public int armorLevel = 0;
        public int blightLevel = 0;

        public string language = "ru";
        public float musicVolume = 0.7f;
        public float sfxVolume = 0.85f;
        public bool musicMuted = false;
        public bool sfxMuted = false;
        public bool showFpsCounter = false;
    }
}
