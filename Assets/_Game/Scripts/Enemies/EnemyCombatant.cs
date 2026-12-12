using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using UnityEngine;

namespace SilentBlade.Enemies
{
    public sealed class EnemyCombatant : MonoBehaviour, ICombatTarget
    {
        [SerializeField] private OpponentData opponentData;

        private EnemyMotor2D _motor;
        private EnemyController _controller;

        public OpponentData OpponentData => opponentData;
        public int MaxHealth { get; private set; }
        public int CurrentHealth { get; private set; }
        public bool IsAlive => CurrentHealth > 0;
        public Vector2 Position => _motor != null ? _motor.Position : (Vector2)transform.position;
        public int FacingDirection => _motor != null ? _motor.FacingDirection : (transform.right.x < 0f ? -1 : 1);

        public event Action<int, int> HealthChanged;
        public event Action Died;
        public bool CombatActive { get; private set; } = true;
        internal void SetCombatActive(bool active) => CombatActive = active;

        public event Action HealthReset;
        public event Action<HitResult> VisualHitReceived;

        private void Awake()
        {
            _motor = GetComponent<EnemyMotor2D>();
            _controller = GetComponent<EnemyController>();
            ResetHealth();
        }

        public HitResult ReceiveHit(HitInfo hit)
        {
            if (!CombatActive || !IsAlive || hit.Damage <= 0)
            {
                return default;
            }

            float reduction = 0f;
            bool blocked = _controller != null && _controller.TryBlockHit(hit.Source, out reduction);
            int damage = blocked
                ? (int)Math.Round(hit.Damage * (1d - reduction), MidpointRounding.AwayFromZero)
                : hit.Damage;
            int damageApplied = Mathf.Min(damage, CurrentHealth);
            CurrentHealth -= damageApplied;
            bool killed = !IsAlive;

            if (damageApplied > 0) HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            if (killed)
            {
                Died?.Invoke();
            }

            var result = new HitResult(damageApplied, killed, blocked);
            if (result.WasApplied || result.WasBlocked) VisualHitReceived?.Invoke(result);
            return result;
        }

        public void ResetHealth()
        {
            if (opponentData == null || opponentData.maxHp <= 0)
            {
                MaxHealth = 0;
                CurrentHealth = 0;
                Debug.LogError("EnemyCombatant requires OpponentData with positive maxHp.", this);
                HealthReset?.Invoke();
                HealthChanged?.Invoke(CurrentHealth, MaxHealth);
                return;
            }

            MaxHealth = opponentData.maxHp;
            CurrentHealth = MaxHealth;
            HealthReset?.Invoke();
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }
    }
}
