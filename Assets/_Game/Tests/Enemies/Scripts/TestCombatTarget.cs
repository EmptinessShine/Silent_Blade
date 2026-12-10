using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEngine;

namespace SilentBlade.Tests.Enemies
{
    [RequireComponent(typeof(EnemyMotor2D))]
    public sealed class TestCombatTarget : MonoBehaviour, ICombatTarget
    {
        [SerializeField] private EnemyCombatant enemy;
        [SerializeField] private BoxCollider2D leftWall;
        [SerializeField] private BoxCollider2D rightWall;
        [SerializeField, Min(1)] private int maxHealth = 100;
        [SerializeField, Min(0f)] private float moveSpeed = 5.5f;
        [SerializeField, Min(1)] private int strikeDamage = 20;
        [SerializeField, Min(0.1f)] private float strikeRange = 1.6f;
        [SerializeField, Min(0.02f)] private float strikeWindup = 0.22f;

        private EnemyMotor2D _motor;
        private Rigidbody2D _body;
        private EnemyController _enemyController;
        private string _damageInput = "25";
        private string _lastAction = "Ready";
        private int _deathNotifications;
        private int _moveDirection;
        private bool _editingDamage;
        private bool _forceLowRolls;
        private float _strikeRemaining;
        private int _strikeFacing;
        private int _opportunityId;
        private bool _stepBehindAtImpact;

        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int CurrentHealth { get; private set; }
        public bool IsAlive => isActiveAndEnabled && CurrentHealth > 0;
        public Vector2 Position => _motor.Position;
        public int FacingDirection => _motor.FacingDirection;
        public bool IsPreparingStrike => _strikeRemaining > 0f;
        public HitResult LastStrikeResult { get; private set; }

        private void Awake()
        {
            _motor = GetComponent<EnemyMotor2D>();
            _body = GetComponent<Rigidbody2D>();
            if (enemy != null) _enemyController = enemy.GetComponent<EnemyController>();
            ResetHealth();
        }

        private void OnEnable()
        {
            if (enemy != null) enemy.Died += CountDeath;
        }

        private void OnDisable()
        {
            if (enemy != null) enemy.Died -= CountDeath;
            _strikeRemaining = 0f;
            if (_forceLowRolls) SetForcedRolls(false);
        }

        private void Start()
        {
            if (leftWall != null && rightWall != null)
            {
                float left = leftWall.bounds.max.x;
                float right = rightWall.bounds.min.x;
                _motor.SetArenaBounds(left, right);
                if (enemy != null && enemy.TryGetComponent(out EnemyMotor2D enemyMotor))
                {
                    enemyMotor.SetArenaBounds(left, right);
                }
            }

            if (_enemyController != null) _enemyController.AssignTarget(this);
        }

        private void Update()
        {
            bool left = !_editingDamage && (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow));
            bool right = !_editingDamage && (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow));
            _moveDirection = (right ? 1 : 0) - (left ? 1 : 0);
            if (!_editingDamage && Input.GetKeyDown(KeyCode.Space)) StartTestStrike();
        }

        private void FixedUpdate()
        {
            if (!IsAlive) return;
            if (IsPreparingStrike)
            {
                _motor.Stop();
                _strikeRemaining = Mathf.Max(0f, _strikeRemaining - Time.fixedDeltaTime);
                if (!IsPreparingStrike) ResolveTestStrike();
                return;
            }

            if (_moveDirection == 0)
            {
                _motor.Stop();
                return;
            }

            _motor.Face(_moveDirection);
            float destination = _motor.Position.x + _moveDirection * moveSpeed * Time.fixedDeltaTime;
            _motor.StepTowards(destination, moveSpeed, Time.fixedDeltaTime);
        }

        public HitResult ReceiveHit(HitInfo hit)
        {
            if (!IsAlive || hit.Damage <= 0) return default;

            int damageApplied = Mathf.Min(hit.Damage, CurrentHealth);
            CurrentHealth -= damageApplied;
            if (CurrentHealth == 0)
            {
                _strikeRemaining = 0f;
                _motor.Stop();
            }

            _lastAction = $"Enemy hit player for {damageApplied}";
            return new HitResult(damageApplied, CurrentHealth == 0);
        }

        public void ResetHealth() => CurrentHealth = MaxHealth;

        public void ResetScenario()
        {
            ResetHealth();
            _motor.ResetPose();
            _moveDirection = 0;
            _strikeRemaining = 0f;
            _strikeFacing = 0;
            _opportunityId = 0;
            _stepBehindAtImpact = false;
            LastStrikeResult = default;
            SetForcedRolls(false);
            ResetEnemy();
            _damageInput = "25";
            _deathNotifications = 0;
            _lastAction = "Scenario reset";
        }

        public bool StartTestStrike()
        {
            if (!IsAlive || enemy == null || !enemy.IsAlive || IsPreparingStrike) return false;

            _strikeFacing = FacingDirection;
            _strikeRemaining = Mathf.Max(0.02f, strikeWindup);
            LastStrikeResult = default;
            _lastAction = "Player strike: Windup";
            if (_enemyController != null) _enemyController.NotifyIncomingAttack(this, ++_opportunityId);
            return true;
        }

        private void ResolveTestStrike()
        {
            if (_stepBehindAtImpact && enemy != null && enemy.IsAlive)
            {
                PlaceRelativeToEnemy(-0.95f);
                _strikeFacing = FacingDirection;
            }

            _stepBehindAtImpact = false;
            if (enemy == null || !enemy.IsAlive)
            {
                _lastAction = "Player strike: no living enemy";
                return;
            }

            Vector2 offset = enemy.Position - Position;
            float range = Mathf.Max(0.1f, strikeRange);
            if (offset.x * _strikeFacing <= 0f || offset.sqrMagnitude > range * range)
            {
                _lastAction = "Player strike missed";
                return;
            }

            LastStrikeResult = enemy.ReceiveHit(new HitInfo(Mathf.Max(1, strikeDamage), this));
            string outcome = LastStrikeResult.WasBlocked ? "Blocked" : "Player hit enemy";
            _lastAction = $"{outcome}: {LastStrikeResult.DamageApplied} damage";
        }

        private void PlaceRelativeToEnemy(float frontalDistance)
        {
            Vector2 position = _body.position;
            position.x = _motor.ClampX(enemy.Position.x + enemy.FacingDirection * frontalDistance);
            _body.position = position;
            _motor.Stop();
            _motor.FaceTowards(enemy.Position.x);
        }

        private void StartPositionedStrike(bool rearAtImpact)
        {
            if (!IsAlive || !enemy.IsAlive || IsPreparingStrike) return;
            PlaceRelativeToEnemy(0.95f);
            _stepBehindAtImpact = rearAtImpact;
            StartTestStrike();
        }

        private void SetForcedRolls(bool enabled)
        {
            _forceLowRolls = enabled;
            if (_enemyController != null) _enemyController.SetTacticalRandomSource(enabled ? LowRoll : null);
        }

        private static float LowRoll() => 0f;

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, 365f, 400f), GUI.skin.box);
            GUILayout.Label("Possessed Guard | Enemy AI Stage 3");
            GUILayout.Label("Move: A / D or Left / Right   Attack: Space");
            GUILayout.Label($"Player HP: {CurrentHealth} / {MaxHealth}   {(IsAlive ? "Alive" : "Dead")}");

            if (enemy != null)
            {
                string status = enemy.IsAlive ? "Alive" : "Dead";
                GUILayout.Label($"Enemy HP: {enemy.CurrentHealth} / {enemy.MaxHealth}   {status}");
                GUILayout.Label($"Death notifications: {_deathNotifications}");
                GUILayout.Label($"Target distance: {Vector2.Distance(Position, enemy.Position):0.00}");
                if (_enemyController != null)
                {
                    GUILayout.Label($"State: {_enemyController.State}   Attack: {_enemyController.AttackStage}");
                    GUILayout.Label($"Attack cooldown: {_enemyController.CooldownRemaining:0.00}s   Hits: {_enemyController.SuccessfulHitCount}");
                    GUILayout.Label($"Block: {_enemyController.BlockRemaining:0.00}s   Cooldown: {_enemyController.BlockCooldownRemaining:0.00}s");
                    GUILayout.Label($"Retreat cooldown: {_enemyController.RetreatCooldownRemaining:0.00}s");
                    GUILayout.Label($"Blocks: {_enemyController.SuccessfulBlocks}   Counters: {_enemyController.CounterattackCount}   Retreats: {_enemyController.RetreatCount}");
                }

                bool forcedRolls = GUILayout.Toggle(_forceLowRolls, "Force low tactical rolls (test)");
                if (forcedRolls != _forceLowRolls) SetForcedRolls(forcedRolls);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Front Test")) { GUI.FocusControl(null); StartPositionedStrike(false); }
                if (GUILayout.Button("Rear Test")) { GUI.FocusControl(null); StartPositionedStrike(true); }
                if (GUILayout.Button("Retreat Test") && IsAlive && enemy.IsAlive && !IsPreparingStrike)
                {
                    GUI.FocusControl(null);
                    PlaceRelativeToEnemy(0.35f);
                }
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Damage", GUILayout.Width(56f));
                GUI.SetNextControlName("EnemyTestDamage");
                _damageInput = GUILayout.TextField(_damageInput, 11);
                if (GUILayout.Button("Apply Damage"))
                {
                    GUI.FocusControl(null);
                    ApplyDamage();
                }
                GUILayout.EndHorizontal();

                if (GUILayout.Button("Reset Enemy"))
                {
                    GUI.FocusControl(null);
                    _strikeRemaining = 0f;
                    _stepBehindAtImpact = false;
                    ResetEnemy();
                    _lastAction = "Enemy health reset";
                }

                if (GUILayout.Button("Reset Scenario"))
                {
                    GUI.FocusControl(null);
                    ResetScenario();
                }

                GUILayout.Label($"Last: {_lastAction}");
            }
            else
            {
                GUILayout.Label("Enemy reference is missing.");
            }

            _editingDamage = GUI.GetNameOfFocusedControl() == "EnemyTestDamage";
            GUILayout.EndArea();
        }

        private void ResetEnemy()
        {
            if (_enemyController != null) _enemyController.ResetEnemy();
            else if (enemy != null) enemy.ResetHealth();
        }

        private void ApplyDamage()
        {
            if (!int.TryParse(_damageInput, out int damage))
            {
                _lastAction = "Enter a whole number in the Int32 range";
                return;
            }

            HitResult result = enemy.ReceiveHit(new HitInfo(damage));
            _lastAction = result.WasApplied ? $"Damage applied: {result.DamageApplied}" : "Damage ignored";
        }

        private void CountDeath() => _deathNotifications++;
    }
}
