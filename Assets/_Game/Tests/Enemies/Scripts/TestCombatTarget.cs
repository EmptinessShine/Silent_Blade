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

        private EnemyMotor2D _motor;
        private EnemyController _enemyController;
        private string _damageInput = "25";
        private string _lastAction = "Ready";
        private int _deathNotifications;
        private int _moveDirection;
        private bool _editingDamage;

        public int MaxHealth => Mathf.Max(1, maxHealth);
        public int CurrentHealth { get; private set; }
        public bool IsAlive => isActiveAndEnabled && CurrentHealth > 0;
        public Vector2 Position => _motor.Position;
        public int FacingDirection => _motor.FacingDirection;

        private void Awake()
        {
            _motor = GetComponent<EnemyMotor2D>();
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
        }

        private void FixedUpdate()
        {
            if (!IsAlive) return;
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
            if (CurrentHealth == 0) _motor.Stop();

            return new HitResult(damageApplied, CurrentHealth == 0);
        }

        public void ResetHealth() => CurrentHealth = MaxHealth;

        public void ResetScenario()
        {
            ResetHealth();
            _motor.ResetPose();
            _moveDirection = 0;
            ResetEnemy();
            _damageInput = "25";
            _deathNotifications = 0;
            _lastAction = "Scenario reset";
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, 325f, 295f), GUI.skin.box);
            GUILayout.Label("Possessed Guard | Enemy AI Stage 2");
            GUILayout.Label("Move: A / D or Left / Right");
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
                    GUILayout.Label($"Cooldown: {_enemyController.CooldownRemaining:0.00}s   Hits: {_enemyController.SuccessfulHitCount}");
                }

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
                    ResetEnemy();
                    _lastAction = "Enemy health reset";
                }

                if (GUILayout.Button("Reset Scenario"))
                {
                    GUI.FocusControl(null);
                    ResetScenario();
                }

                GUILayout.Label(_lastAction);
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
