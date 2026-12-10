using SilentBlade.Combat.Prototype;
using UnityEngine;

namespace SilentBlade.Tests.Enemies
{
    // Stationary, invulnerable stand-in. The panel exercises only the enemy's inbound damage.
    public sealed class TestCombatTarget : MonoBehaviour, ICombatTarget
    {
        [SerializeField] private SilentBlade.Enemies.EnemyCombatant enemy;

        private string _damageInput = "25";
        private string _lastAction = "Ready";
        private int _deathNotifications;

        public bool IsAlive => isActiveAndEnabled;
        public Vector2 Position => transform.position;
        public int FacingDirection => transform.right.x < 0f ? -1 : 1;

        public HitResult ReceiveHit(HitInfo hit) => default;

        private void OnEnable()
        {
            if (enemy != null) enemy.Died += CountDeath;
        }

        private void OnDisable()
        {
            if (enemy != null) enemy.Died -= CountDeath;
        }

        private void OnGUI()
        {
            GUILayout.BeginArea(new Rect(12f, 12f, 300f, 192f), GUI.skin.box);
            GUILayout.Label("Possessed Guard | Enemy AI Stage 1");

            if (enemy != null)
            {
                string status = enemy.IsAlive ? "Alive" : "Dead";
                GUILayout.Label($"HP: {enemy.CurrentHealth} / {enemy.MaxHealth}   {status}");
                GUILayout.Label($"Death notifications: {_deathNotifications}");

                GUILayout.BeginHorizontal();
                GUILayout.Label("Damage", GUILayout.Width(56f));
                _damageInput = GUILayout.TextField(_damageInput, 11);
                if (GUILayout.Button("Apply Damage")) ApplyDamage();
                GUILayout.EndHorizontal();

                if (GUILayout.Button("Reset Enemy"))
                {
                    enemy.ResetHealth();
                    _lastAction = "Enemy health reset";
                }

                GUILayout.Label(_lastAction);
            }
            else
            {
                GUILayout.Label("Enemy reference is missing.");
            }

            GUILayout.EndArea();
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
