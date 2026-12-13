using System;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// One player attack: timing (windup / active / recovery), damage, reach and Blight gain.
    /// </summary>
    [Serializable]
    public sealed class PlayerAttackDefinition
    {
        [Min(0)] public int damage = 15;
        [Min(0.1f)] public float range = 1.5f;
        [Min(0.01f)] public float windupSeconds = 0.12f;
        [Min(0.01f)] public float activeSeconds = 0.08f;
        [Min(0.01f)] public float recoverySeconds = 0.22f;
        [Tooltip("Blight gauge gained (0..1) when this attack lands.")]
        [Range(0f, 1f)] public float blightGainOnHit = 0.08f;
        [Tooltip("True for heavy hits and Dark Strike (used by audio / HUD).")]
        public bool isHeavy;

        public float TotalSeconds => windupSeconds + activeSeconds + recoverySeconds;
    }

    /// <summary>
    /// All tunable numbers of the hero in one data asset, so balance changes never touch code.
    /// </summary>
    [CreateAssetMenu(fileName = "PlayerConfig", menuName = "Silent Blade/Player Config")]
    public sealed class PlayerConfig : ScriptableObject
    {
        [Header("Health")]
        [Min(1)] public int baseMaxHp = 100;
        [Tooltip("Extra max HP per Forge armor level (0.05 = +5%).")]
        [Min(0f)] public float armorHpBonusPerLevel = 0.05f;

        [Header("Movement")]
        [Min(0f)] public float moveSpeed = 4.5f;
        [Tooltip("How long one tap on the on-screen Left/Right button keeps the hero walking.")]
        [Min(0.05f)] public float tapMoveSeconds = 0.25f;

        [Header("Attacks")]
        public PlayerAttackDefinition lightAttack = new PlayerAttackDefinition
        {
            damage = 15, range = 1.5f, windupSeconds = 0.12f, activeSeconds = 0.08f, recoverySeconds = 0.22f,
            blightGainOnHit = 0.08f, isHeavy = false
        };

        public PlayerAttackDefinition heavyAttack = new PlayerAttackDefinition
        {
            damage = 28, range = 1.8f, windupSeconds = 0.35f, activeSeconds = 0.10f, recoverySeconds = 0.40f,
            blightGainOnHit = 0.14f, isHeavy = true
        };

        public PlayerAttackDefinition darkStrike = new PlayerAttackDefinition
        {
            damage = 52, range = 2.2f, windupSeconds = 0.25f, activeSeconds = 0.12f, recoverySeconds = 0.50f,
            blightGainOnHit = 0f, isHeavy = true
        };

        [Tooltip("Extra damage per Forge blade level (0.05 = +5%).")]
        [Min(0f)] public float bladeDamageBonusPerLevel = 0.05f;

        [Header("Block")]
        [Tooltip("Share of frontal damage removed while blocking (0.7 = take 30%).")]
        [Range(0f, 1f)] public float blockDamageReduction = 0.7f;
        [Tooltip("How long one tap on the on-screen Block button holds the guard.")]
        [Min(0.05f)] public float tapBlockSeconds = 0.5f;
        [Tooltip("Walking speed while holding the guard, as a share of moveSpeed. The hero keeps facing the enemy.")]
        [Range(0f, 1f)] public float blockMoveSpeedMultiplier = 0.5f;
        [Range(0f, 1f)] public float blightGainOnBlock = 0.10f;

        [Header("Blight / Dark Strike")]
        [Range(0f, 1f)] public float startingBlight = 0f;
        [Tooltip("Extra Blight gain per Forge blight level (0.10 = +10%).")]
        [Min(0f)] public float blightGainBonusPerLevel = 0.10f;

        [Header("Hit Reaction")]
        [Tooltip("Short stagger after taking an unblocked hit; cancels the current attack.")]
        [Min(0f)] public float hurtStunSeconds = 0.18f;
    }
}
