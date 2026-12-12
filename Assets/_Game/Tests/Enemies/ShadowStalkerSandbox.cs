using SilentBlade.Enemies;
using SilentBlade.Player;
using UnityEngine;

namespace SilentBlade.Tests.Enemies
{
    // PlayerSandbox owns input, reset, target assignment, arena bounds and combat effects.
    public sealed class ShadowStalkerSandbox : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private EnemyCombatant enemy;
        private EnemyController _ai;
        private EnemyAttackRunner _runner;

        private void Awake()
        {
            _ai = enemy.GetComponent<EnemyController>();
            _runner = enemy.GetComponent<EnemyAttackRunner>();
        }

        private void OnGUI()
        {
            float x = Screen.width >= 760 ? Screen.width - 320 : 12;
            GUILayout.BeginArea(new Rect(x, x > 12 ? 12 : 266, 308, 160), GUI.skin.box);
            GUILayout.Label($"Shadow Stalker   HP {enemy.CurrentHealth}/{enemy.MaxHealth}   {_ai.State}");
            GUILayout.Label($"Index {_runner.CurrentAttackIndex}   Stage {_runner.Stage}   Hits {_runner.SuccessfulHitCount}");
            GUILayout.Label($"Sequences {_runner.CompletedSequenceCount}   Retreats {_ai.RetreatCount}");
            GUILayout.Label($"Attack CD {_ai.CooldownRemaining:F2}s   Retreat CD {_ai.RetreatCooldownRemaining:F2}s");
            GUILayout.Label($"Distance {Vector2.Distance(player.Combatant.Position, enemy.Position):F2}   Counters {_ai.CounterattackCount}");
            GUILayout.EndArea();
        }
    }
}
