using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Core;
using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// The hero's health. Enemies hit the hero through <see cref="ICombatTarget"/>,
    /// exactly like the hero hits <c>EnemyCombatant</c>.
    /// </summary>
    [RequireComponent(typeof(PlayerMotor2D))]
    public sealed class PlayerCombatant : MonoBehaviour, ICombatTarget
    {
        [SerializeField] private PlayerConfig config;
        [Tooltip("Raise CombatEvents (HUD / audio). Disable for isolated checks.")]
        [SerializeField] private bool broadcastEvents = true;

        private PlayerMotor2D _motor;
        private PlayerController _controller;
        private int _armorLevel;

        public PlayerConfig Config => config;
        public int MaxHealth { get; private set; }
        public int CurrentHealth { get; private set; }
        public bool IsAlive => CurrentHealth > 0;
        internal bool RoundCombatActive { get; set; } = true;
        public Vector2 Position => _motor != null ? _motor.Position : (Vector2)transform.position;
        public int FacingDirection => _motor != null ? _motor.FacingDirection : 1;

        public event Action<int, int> HealthChanged;
        /// <summary>Fires after a hit lands (even a blocked one).</summary>
        public event Action<HitResult> Damaged;
        public event Action Died;

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (_motor != null) return;
            _motor = GetComponent<PlayerMotor2D>();
            _motor.Initialize();
            _controller = GetComponent<PlayerController>();
            if (MaxHealth == 0) ResetHealth();
        }

        public void SetConfig(PlayerConfig newConfig) => config = newConfig;
        public void SetBroadcastEvents(bool enabled) => broadcastEvents = enabled;

        /// <summary>Forge armor level (0..3) from SaveManager; raises max HP.</summary>
        public void SetArmorLevel(int level)
        {
            _armorLevel = Mathf.Max(0, level);
            ResetHealth();
        }

        public HitResult ReceiveHit(HitInfo hit)
        {
            Initialize();
            if (!RoundCombatActive || !IsAlive || hit.Damage <= 0) return default;

            float reduction = 0f;
            bool blocked = _controller != null && _controller.TryBlockHit(hit.Source, out reduction);
            int damage = blocked
                ? (int)Math.Round(hit.Damage * (1d - reduction), MidpointRounding.AwayFromZero)
                : hit.Damage;
            int applied = Mathf.Min(Mathf.Max(0, damage), CurrentHealth);
            CurrentHealth -= applied;
            bool killed = !IsAlive;
            var result = new HitResult(applied, killed, blocked);

            if (broadcastEvents && blocked) CombatEvents.RaiseBlock();
            if (applied > 0) NotifyHealth();
            Damaged?.Invoke(result);
            if (killed) Died?.Invoke();
            return result;
        }

        public void ResetHealth()
        {
            if (config == null)
            {
                MaxHealth = 1;
                CurrentHealth = 1;
                Debug.LogError("PlayerCombatant requires a PlayerConfig asset.", this);
                return;
            }

            MaxHealth = Mathf.Max(1, Mathf.RoundToInt(config.baseMaxHp * (1f + _armorLevel * config.armorHpBonusPerLevel)));
            CurrentHealth = MaxHealth;
            NotifyHealth();
        }

        /// <summary>Restores a share of max HP (e.g. the rewarded-ad "Second Wind").</summary>
        public void Revive(float ratio)
        {
            CurrentHealth = Mathf.Clamp(Mathf.RoundToInt(MaxHealth * ratio), 1, MaxHealth);
            NotifyHealth();
        }

        private void NotifyHealth()
        {
            HealthChanged?.Invoke(CurrentHealth, MaxHealth);
            if (broadcastEvents) CombatEvents.RaisePlayerHpChanged(CurrentHealth, MaxHealth);
        }
    }
}
