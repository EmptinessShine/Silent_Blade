using SilentBlade.Enemies;
using SilentBlade.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentBlade.Tests.Player
{
    /// <summary>
    /// Test-scene glue: puts the real hero against Damir's Possessed Guard inside two walls,
    /// and draws a small debug panel. R = reset both fighters, B = fill Blight.
    /// </summary>
    public sealed class PlayerSandbox : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemyCombatant enemy;
        [SerializeField] private BoxCollider2D leftWall;
        [SerializeField] private BoxCollider2D rightWall;

        private EnemyController _enemyAi;
        private string _lastEvent = "Ready";

        public void Configure(PlayerController hero, EnemyCombatant opponent, BoxCollider2D left, BoxCollider2D right)
        {
            player = hero;
            enemy = opponent;
            leftWall = left;
            rightWall = right;
        }

        private void Start()
        {
            if (player == null || enemy == null) return;
            _enemyAi = enemy.GetComponent<EnemyController>();

            if (leftWall != null && rightWall != null)
            {
                float left = leftWall.bounds.max.x;
                float right = rightWall.bounds.min.x;
                player.GetComponent<PlayerMotor2D>().SetArenaBounds(left, right);
                if (enemy.TryGetComponent(out EnemyMotor2D enemyMotor)) enemyMotor.SetArenaBounds(left, right);
            }

            player.AssignTarget(enemy);
            if (_enemyAi != null) _enemyAi.AssignTarget(player.Combatant);
            gameObject.AddComponent<CombatFeel>().Bind(player, enemy, Camera.main);

            player.AttackLanded += (kind, result) =>
                _lastEvent = $"{kind} hit: {result.DamageApplied} dmg{(result.WasBlocked ? " (enemy blocked)" : "")}{(result.Killed ? " — KO" : "")}";
            player.Combatant.Damaged += result =>
                _lastEvent = $"Hero took {result.DamageApplied}{(result.WasBlocked ? " (blocked)" : "")}";
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.rKey.wasPressedThisFrame) ResetScenario();
            if (keyboard.bKey.wasPressedThisFrame && player != null) player.AddBlight(1f);
        }

        public void ResetScenario()
        {
            if (player != null) player.ResetPlayer();
            if (_enemyAi != null) _enemyAi.ResetEnemy();
            else if (enemy != null) enemy.ResetHealth();
            _lastEvent = "Scenario reset";
        }

        private void OnGUI()
        {
            if (player == null) return;
            GUILayout.BeginArea(new Rect(12, 12, 420, 250), GUI.skin.box);
            GUILayout.Label("<b>Silent Blade — Player Sandbox</b>", new GUIStyle(GUI.skin.label) { richText = true });
            PlayerCombatant hero = player.Combatant;
            GUILayout.Label($"Hero HP: {hero.CurrentHealth}/{hero.MaxHealth}   State: {player.State} {player.CurrentAttack} {player.AttackStage}");
            GUILayout.Label($"Blight: {Mathf.RoundToInt(player.Blight * 100)}%{(player.DarkStrikeReady ? "  DARK STRIKE READY" : "")}");
            if (enemy != null)
            {
                string aiState = _enemyAi != null ? _enemyAi.State.ToString() : "-";
                GUILayout.Label($"Enemy HP: {enemy.CurrentHealth}/{enemy.MaxHealth}   AI: {aiState}");
            }

            GUILayout.Label($"Hits: {player.SuccessfulHits}   Blocks: {player.SuccessfulBlocks}");
            GUILayout.Label($"Last: {_lastEvent}");
            GUILayout.Label("A/D move · J light · K heavy · L/Shift block · Space Dark Strike");
            GUILayout.Label("R reset · B fill Blight");
            if (GUILayout.Button("Reset Scenario")) ResetScenario();
            GUILayout.EndArea();
        }
    }
}
