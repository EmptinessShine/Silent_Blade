using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    public sealed class EnemyCombatant : MonoBehaviour, ICombatTarget
    {
        [SerializeField] private OpponentData opponentData;

        public OpponentData OpponentData => opponentData;
        public int MaxHealth { get; private set; }
        public int CurrentHealth { get; private set; }
        public bool IsAlive => CurrentHealth > 0;
        public Vector2 Position => transform.position;
        public int FacingDirection => transform.right.x < 0f ? -1 : 1;

        public event Action<int, int> HealthChanged;
        public event Action Died;

        private void Awake()
        {
            ResetHealth();
        }

        public HitResult ReceiveHit(HitInfo hit)
        {
            if (!IsAlive || hit.Damage <= 0)
            {
                return default;
            }

            int damageApplied = Mathf.Min(hit.Damage, CurrentHealth);
            CurrentHealth -= damageApplied;
            bool killed = !IsAlive;

            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            if (killed)
            {
                Died?.Invoke();
            }

            return new HitResult(damageApplied, killed);
        }

        public void ResetHealth()
        {
            if (opponentData == null || opponentData.maxHp <= 0)
            {
                MaxHealth = 0;
                CurrentHealth = 0;
                Debug.LogError("EnemyCombatant requires OpponentData with positive maxHp.", this);
                HealthChanged?.Invoke(CurrentHealth, MaxHealth);
                return;
            }

            MaxHealth = opponentData.maxHp;
            CurrentHealth = MaxHealth;
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }
    }
}
