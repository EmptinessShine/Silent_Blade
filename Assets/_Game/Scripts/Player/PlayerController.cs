using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Core;
using SilentBlade.Enemies;
using SilentBlade.Save;
using UnityEngine;

namespace SilentBlade.Player
{
    public enum PlayerState { Idle, Move, Attack, Block, Hurt, Dead }
    public enum PlayerAttackKind { None, Light, Heavy, DarkStrike }
    public enum PlayerAttackStage { None, Windup, Active, Recovery }

    /// <summary>
    /// The hero's brain: movement, light / heavy attacks, block, Blight gauge and Dark Strike.
    /// Input (keyboard or touch HUD) only calls the public request methods; all rules live here.
    /// </summary>
    [RequireComponent(typeof(PlayerCombatant), typeof(PlayerMotor2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        private const float InputBufferSeconds = 0.15f;

        [Tooltip("Read Forge levels from SaveManager on Start.")]
        [SerializeField] private bool applySavedUpgrades = true;
        [Tooltip("Raise CombatEvents (HUD / audio). Disable for isolated checks.")]
        [SerializeField] private bool broadcastEvents = true;

        private PlayerCombatant _combatant;
        private PlayerMotor2D _motor;
        private ICombatTarget _target;
        private EnemyController _targetAi;

        private int _heldMove;
        private float _tapMoveRemaining;
        private int _tapMoveDirection;
        private bool _heldBlock;
        private float _tapBlockRemaining;
        private PlayerAttackKind _bufferedAttack;
        private float _bufferRemaining;

        private PlayerAttackDefinition _attack;
        private float _stageRemaining;
        private bool _contactResolved;
        private float _hurtRemaining;
        private int _opportunityId;
        private int _bladeLevel;
        private int _blightLevel;

        public PlayerState State { get; private set; }
        public PlayerAttackKind CurrentAttack { get; private set; }
        public PlayerAttackStage AttackStage { get; private set; }
        public float Blight { get; private set; }
        public bool DarkStrikeReady => Blight >= 0.999f;
        public int SuccessfulHits { get; private set; }
        public int SuccessfulBlocks { get; private set; }
        public PlayerCombatant Combatant => _combatant;
        public ICombatTarget Target => _target;

        public event Action<PlayerState> StateChanged;
        public event Action<PlayerAttackKind> AttackStarted;
        public event Action<PlayerAttackKind, HitResult> AttackLanded;

        private PlayerConfig Config => _combatant != null ? _combatant.Config : null;

        private void Awake() => Initialize();

        public void Initialize()
        {
            if (_combatant != null) return;
            _combatant = GetComponent<PlayerCombatant>();
            _motor = GetComponent<PlayerMotor2D>();
            _motor.Initialize();
            _combatant.Initialize();
            _combatant.Damaged += HandleDamaged;
            _combatant.Died += HandleDied;
            if (Config != null) Blight = Config.startingBlight;
        }

        private void OnDisable()
        {
            if (_motor != null) _motor.Stop();
        }

        private void OnDestroy()
        {
            if (_combatant == null) return;
            _combatant.Damaged -= HandleDamaged;
            _combatant.Died -= HandleDied;
        }

        private void Start()
        {
            if (applySavedUpgrades && SaveManager.Instance != null)
            {
                SaveData data = SaveManager.Instance.Data;
                SetUpgradeLevels(data.bladeLevel, data.armorLevel, data.blightLevel);
            }

            RaiseBlight();
        }

        private void FixedUpdate() => Tick(Time.fixedDeltaTime);

        // ---------- Setup ----------

        public void SetBroadcastEvents(bool enabled)
        {
            broadcastEvents = enabled;
            Initialize();
            _combatant.SetBroadcastEvents(enabled);
        }

        public void SetUpgradeLevels(int blade, int armor, int blight)
        {
            Initialize();
            _bladeLevel = Mathf.Max(0, blade);
            _blightLevel = Mathf.Max(0, blight);
            _combatant.SetArmorLevel(armor);
        }

        /// <summary>The opponent to face and hit. EnemyController (if present) gets block warnings.</summary>
        public void AssignTarget(ICombatTarget target)
        {
            _target = target;
            _targetAi = target is Component component ? component.GetComponent<EnemyController>() : null;
            _opportunityId = 0;
        }

        /// <param name="keepBlight">True between rounds: the Blight gauge carries over.</param>
        public void ResetPlayer(bool keepBlight = false)
        {
            Initialize();
            _combatant.ResetHealth();
            _motor.ResetPose();
            CancelAttack();
            _heldMove = 0;
            _tapMoveRemaining = 0f;
            _heldBlock = false;
            _tapBlockRemaining = 0f;
            _bufferedAttack = PlayerAttackKind.None;
            _hurtRemaining = 0f;
            _opportunityId = 0;
            SuccessfulHits = 0;
            SuccessfulBlocks = 0;
            if (!keepBlight) Blight = Config != null ? Config.startingBlight : 0f;
            RaiseBlight();
            SetState(PlayerState.Idle);
        }

        internal void SetRoundCombatActive(bool active)
        {
            if (_combatant.RoundCombatActive == active) return;
            _combatant.RoundCombatActive = active;
            if (active) return;

            CancelAttack();
            _heldMove = 0;
            _tapMoveRemaining = 0f;
            _heldBlock = false;
            _tapBlockRemaining = 0f;
            _bufferedAttack = PlayerAttackKind.None;
            _hurtRemaining = 0f;
            _motor.Stop();
            SetState(_combatant.IsAlive ? PlayerState.Idle : PlayerState.Dead);
        }

        // ---------- Input API (keyboard / touch call these) ----------

        public void SetHeldMove(int direction) => _heldMove = Math.Sign(direction);

        public void TapMove(int direction)
        {
            if (Config == null || direction == 0) return;
            _tapMoveDirection = Math.Sign(direction);
            _tapMoveRemaining = Config.tapMoveSeconds;
        }

        public void SetHeldBlock(bool held) => _heldBlock = held;

        public void TapBlock()
        {
            if (Config != null) _tapBlockRemaining = Config.tapBlockSeconds;
        }

        public void RequestLightAttack() => BufferAttack(PlayerAttackKind.Light);
        public void RequestHeavyAttack() => BufferAttack(PlayerAttackKind.Heavy);

        public void RequestDarkStrike()
        {
            if (DarkStrikeReady) BufferAttack(PlayerAttackKind.DarkStrike);
        }

        /// <summary>Gives the hero Blight (0..1) from outside, e.g. debug tools.</summary>
        public void AddBlight(float amount)
        {
            Blight = Mathf.Clamp01(Blight + amount);
            RaiseBlight();
        }

        // ---------- Simulation ----------

        /// <summary>Advances the hero by <paramref name="seconds"/>. Called from FixedUpdate; public for checks.</summary>
        public void Tick(float seconds)
        {
            Initialize();
            if (Config == null || !_combatant.RoundCombatActive) return;
            if (!_combatant.IsAlive)
            {
                if (State != PlayerState.Dead) HandleDied();
                return;
            }

            _tapMoveRemaining = Mathf.Max(0f, _tapMoveRemaining - seconds);
            _tapBlockRemaining = Mathf.Max(0f, _tapBlockRemaining - seconds);
            _bufferRemaining = Mathf.Max(0f, _bufferRemaining - seconds);
            if (_bufferRemaining <= 0f) _bufferedAttack = PlayerAttackKind.None;

            switch (State)
            {
                case PlayerState.Hurt:
                    _motor.Stop();
                    _hurtRemaining -= seconds;
                    if (_hurtRemaining > 0f) return;
                    SetState(PlayerState.Idle);
                    break;
                case PlayerState.Attack:
                    _motor.Stop();
                    AdvanceAttack(seconds);
                    if (State == PlayerState.Attack) return;
                    break;
            }

            if (_bufferedAttack != PlayerAttackKind.None && TryStartAttack(_bufferedAttack)) return;

            int move = _heldMove != 0 ? _heldMove : (_tapMoveRemaining > 0f ? _tapMoveDirection : 0);

            if (WantsBlock)
            {
                if (State != PlayerState.Block) SetState(PlayerState.Block);
                // Shuffle forward / back behind the guard at reduced speed, still facing the enemy.
                float guardSpeed = Config.moveSpeed * Config.blockMoveSpeedMultiplier;
                if (move != 0 && guardSpeed > 0f) _motor.Move(move, guardSpeed, seconds);
                else _motor.Stop();
                FaceTarget();
                return;
            }

            if (move != 0)
            {
                SetState(PlayerState.Move);
                _motor.Move(move, Config.moveSpeed, seconds);
            }
            else
            {
                SetState(PlayerState.Idle);
                _motor.Stop();
            }
        }

        private bool WantsBlock => _heldBlock || _tapBlockRemaining > 0f;

        private void BufferAttack(PlayerAttackKind kind)
        {
            if (!_combatant.RoundCombatActive || !_combatant.IsAlive) return;
            _bufferedAttack = kind;
            _bufferRemaining = InputBufferSeconds;
        }

        private bool TryStartAttack(PlayerAttackKind kind)
        {
            if (State == PlayerState.Attack || State == PlayerState.Hurt || State == PlayerState.Dead) return false;

            PlayerAttackDefinition attack = Definition(kind);
            if (attack == null) return false;
            if (kind == PlayerAttackKind.DarkStrike)
            {
                if (!DarkStrikeReady) return false;
                Blight = 0f;
                RaiseBlight();
                if (broadcastEvents) CombatEvents.RaiseDarkStrike();
            }

            _bufferedAttack = PlayerAttackKind.None;
            _tapBlockRemaining = 0f;
            _attack = attack;
            CurrentAttack = kind;
            AttackStage = PlayerAttackStage.Windup;
            _stageRemaining = attack.windupSeconds;
            _contactResolved = false;
            _motor.Stop();
            FaceTarget();
            SetState(PlayerState.Attack);
            AttackStarted?.Invoke(kind);

            // Give the enemy AI its chance to raise a block during our windup.
            ICombatTarget target = LivingTarget();
            if (_targetAi != null && target != null) _targetAi.NotifyIncomingAttack(_combatant, ++_opportunityId);
            return true;
        }

        private void AdvanceAttack(float seconds)
        {
            while (AttackStage != PlayerAttackStage.None)
            {
                if (AttackStage == PlayerAttackStage.Active)
                {
                    TryHit();
                    if (AttackStage == PlayerAttackStage.None) return;
                }
                if (seconds < _stageRemaining)
                {
                    _stageRemaining -= seconds;
                    return;
                }

                seconds -= _stageRemaining;
                switch (AttackStage)
                {
                    case PlayerAttackStage.Windup:
                        AttackStage = PlayerAttackStage.Active;
                        _stageRemaining = _attack.activeSeconds;
                        break;
                    case PlayerAttackStage.Active:
                        AttackStage = PlayerAttackStage.Recovery;
                        _stageRemaining = _attack.recoverySeconds;
                        break;
                    case PlayerAttackStage.Recovery:
                        CancelAttack();
                        SetState(PlayerState.Idle);
                        return;
                }
            }
        }

        private void TryHit()
        {
            if (_contactResolved) return;
            ICombatTarget target = LivingTarget();
            if (target == null || !IsInReach(target, _attack.range)) return;

            _contactResolved = true;
            PlayerAttackKind kind = CurrentAttack;
            PlayerAttackDefinition attack = _attack;
            int damage = Mathf.RoundToInt(attack.damage * (1f + _bladeLevel * Config.bladeDamageBonusPerLevel));
            HitResult result = target.ReceiveHit(new HitInfo(damage, _combatant));
            if (!result.WasApplied && !result.WasBlocked) return;

            SuccessfulHits++;
            if (broadcastEvents) CombatEvents.RaiseAttackHit(attack.isHeavy);
            if (!result.WasBlocked) AddBlightScaled(attack.blightGainOnHit);
            AttackLanded?.Invoke(kind, result);
        }

        /// <summary>Called by PlayerCombatant when a hit arrives.</summary>
        internal bool TryBlockHit(ICombatTarget source, out float reduction)
        {
            reduction = 0f;
            if (State != PlayerState.Block || Config == null) return false;
            if (source != null && (source.Position.x - _motor.Position.x) * _motor.FacingDirection <= 0.001f) return false;

            reduction = Config.blockDamageReduction;
            SuccessfulBlocks++;
            AddBlightScaled(Config.blightGainOnBlock);
            return true;
        }

        private void HandleDamaged(HitResult result)
        {
            if (result.WasBlocked || !result.WasApplied || !_combatant.IsAlive || Config == null) return;
            if (Config.hurtStunSeconds <= 0f) return;
            CancelAttack();
            _hurtRemaining = Config.hurtStunSeconds;
            SetState(PlayerState.Hurt);
        }

        private void HandleDied()
        {
            CancelAttack();
            _motor.Stop();
            SetState(PlayerState.Dead);
        }

        private void CancelAttack()
        {
            _attack = null;
            CurrentAttack = PlayerAttackKind.None;
            AttackStage = PlayerAttackStage.None;
            _stageRemaining = 0f;
            _contactResolved = false;
        }

        private bool IsInReach(ICombatTarget target, float range)
        {
            Vector2 offset = target.Position - _motor.Position;
            return offset.x * _motor.FacingDirection > 0f && offset.sqrMagnitude <= range * range;
        }

        private void FaceTarget()
        {
            ICombatTarget target = LivingTarget();
            if (target != null) _motor.FaceTowards(target.Position.x);
        }

        private ICombatTarget LivingTarget()
        {
            if (_target == null || (_target is UnityEngine.Object obj && obj == null) || !_target.IsAlive) return null;
            return _target;
        }

        private PlayerAttackDefinition Definition(PlayerAttackKind kind) => kind switch
        {
            PlayerAttackKind.Light => Config.lightAttack,
            PlayerAttackKind.Heavy => Config.heavyAttack,
            PlayerAttackKind.DarkStrike => Config.darkStrike,
            _ => null
        };

        private void AddBlightScaled(float amount)
        {
            if (amount <= 0f) return;
            AddBlight(amount * (1f + _blightLevel * Config.blightGainBonusPerLevel));
        }

        private void RaiseBlight()
        {
            if (broadcastEvents) CombatEvents.RaiseBlightChanged(Blight);
        }

        private void SetState(PlayerState state)
        {
            if (State == state) return;
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
