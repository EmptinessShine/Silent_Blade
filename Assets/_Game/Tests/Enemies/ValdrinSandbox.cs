using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SilentBlade.Tests.Enemies
{
    public sealed class ValdrinSandbox : MonoBehaviour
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
                _phases.Phase == BossPhase.One && boss.CurrentHealth > 119)
                boss.ReceiveHit(new HitInfo(boss.CurrentHealth - 119));
        }

        private void OnGUI()
        {
            string attack = _attacks.Stage == EnemyAttackRunner.AttackStage.None ? "None" :
                _attacks.IsRepositionAttack ? "Shadow Dash" : "Sword";
            GUI.Box(new Rect(Screen.width - 334, 12, 322, 132),
                $"Phase {(int)_phases.Phase} · {_ai.State} · transitions {_phases.TransitionCount}\n" +
                $"{attack} · {_attacks.Stage} {_attacks.StageProgress:P0}\n" +
                $"Attack element: {_attacks.CurrentAttackIndex + 1}/{_attacks.AttackCount}\n" +
                $"Blocks: {_ai.SuccessfulBlocks} · counters: {_ai.CounterattackCount}\n" +
                $"Dashes: {_attacks.RepositionCount} · landed: {_attacks.LandingCount} · CD {_attacks.SpecialCooldownRemaining:F2}s\n" +
                $"Destination: {_attacks.LastRepositionResult}\n" +
                "P: set 119 HP for Phase 2 (sandbox only)");
        }
    }
}