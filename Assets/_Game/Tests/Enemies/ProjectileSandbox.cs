using SilentBlade.Enemies;
using UnityEngine;

namespace SilentBlade.Tests.Enemies
{
    public sealed class ProjectileSandbox : MonoBehaviour
    {
        [SerializeField] private EnemyCombatant enemy;
        private EnemyAttackRunner runner;
        private void Awake() => runner = enemy.GetComponent<EnemyAttackRunner>();

        private void OnGUI()
        {
            var shot = runner.LatestProjectile;
            bool wide = Screen.width > 750;
            GUILayout.BeginArea(new Rect(wide ? Screen.width - 310 : 12, wide ? 12 : 268, 298, 124), GUI.skin.box);
            GUILayout.Label($"Cast: {runner.Stage} {runner.StageProgress:P0}   CD {runner.CooldownRemaining:F2}s");
            GUILayout.Label($"Released {runner.ReleasedProjectileCount}   Flying {runner.ActiveProjectileCount}   Hits {runner.SuccessfulHitCount}");
            if (shot) GUILayout.Label($"Orb X {shot.Position.x:F2}   Speed {shot.Speed:F1}   Damage {shot.Damage}");
            GUILayout.EndArea();
        }
    }
}