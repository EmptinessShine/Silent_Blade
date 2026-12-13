using UnityEngine;

namespace SilentBlade.Data
{
    /// <summary>
    /// Data-driven configuration for each arena opponent and boss (shared by UI and Enemy AI).
    /// </summary>
    [CreateAssetMenu(fileName = "Opponent_01", menuName = "Silent Blade/Opponent Data")]
    public class OpponentData : ScriptableObject
    {
        [Header("Identity & Progression")]
        public int id;
        public int actIndex = 1;
        public bool isBoss;
        public string nameKey;
        public string arenaKey;
        public string descriptionKey;
        public Sprite portrait;

        [Header("Rewards")]
        public int goldReward = 100;
        public int shardReward = 3;

        [Header("Combat & AI FSM Parameters")]
        public int maxHp = 100;
        public float patrolDistance = 2.5f;
        public float chaseSpeed = 3.2f;
        public float attackRange = 1.6f;
        public float attackCooldown = 1.4f;
        public int baseDamage = 12;
        [Range(0f, 1f)]
        public float blockChance = 0.2f;
    }
}
