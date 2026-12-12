using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentBlade.Tests.Enemies
{
    public sealed class BossSandbox : MonoBehaviour
    {
        [SerializeField] private EnemyCombatant boss;
        private EnemyController _ai;
        private EnemyAttackRunner _attacks;
        private BossPhaseController _phases;

        private void Awake()
        {
            _ai = boss.GetComponent<EnemyController>();
            _attacks = boss.GetComponent<EnemyAttackRunner>();
            _phases = boss.GetComponent<BossPhaseController>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.pKey.wasPressedThisFrame &&
                _phases.Phase == BossPhase.One && boss.CurrentHealth > 89)
                boss.ReceiveHit(new HitInfo(boss.CurrentHealth - 89));
        }

        private void OnGUI()
        {
            string attack = _attacks.Stage == EnemyAttackRunner.AttackStage.None ? "None" :
                _attacks.IsSpecial ? "Dark Flame Wave" : "Sword";
            GUI.Box(new Rect(Screen.width - 310, 12, 298, 106),
                $"Phase {(int)_phases.Phase} · {_ai.State} · transitions {_phases.TransitionCount}\n" +
                $"{attack} · {_attacks.Stage} {_attacks.StageProgress:P0}\n" +
                $"Special cooldown: {_attacks.SpecialCooldownRemaining:F2}s\n" +
                $"Waves released: {_attacks.ReleasedProjectileCount} · active: {_attacks.ActiveProjectileCount}\n" +
                "P: set 89 HP for Phase 2 (sandbox only)");
        }
    }
}