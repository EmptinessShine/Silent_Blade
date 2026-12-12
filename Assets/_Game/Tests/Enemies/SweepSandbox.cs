using SilentBlade.Enemies;
using SilentBlade.Player;
using UnityEngine;

namespace SilentBlade.Tests.Enemies
{
    // Read-only diagnostics beside PlayerSandbox. CombatFeel reports outgoing Hero push only.
    public sealed class SweepSandbox : MonoBehaviour
    {
        [SerializeField] private EnemyCombatant enemy;
        [SerializeField] private PlayerController player;
        private EnemyAttackRunner _runner;
        private EnemyController _ai;

        private void Start()
        {
            _runner = enemy.GetComponent<EnemyAttackRunner>();
            _ai = enemy.GetComponent<EnemyController>();
        }

        private void OnGUI()
        {
            if (!_runner || !_ai || !player) return;
            GUI.Box(new Rect(Screen.width - 287, 12, 275, 82),
                $"Sweep: {_runner.Stage} {_runner.StageProgress:P0}   CD: {_runner.CooldownRemaining:F2}s\n" +
                $"Hits: {_runner.SuccessfulHitCount}   Blocks: {_ai.SuccessfulBlocks}   Counters: {_ai.CounterattackCount}\n" +
                $"Hero X: {player.Combatant.Position.x:F3}   No Hero push API");
        }
    }
}
