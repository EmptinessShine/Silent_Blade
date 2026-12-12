using System;
using System.Reflection;
using SilentBlade.Combat.Prototype;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Enemies
{
    public static class EnemyImpactContractChecks
    {
        private sealed class Receiver : ICombatTarget, IEnemyImpactReceiver
        {
            public bool IsAlive => Health > 0;
            public Vector2 Position { get; set; }
            public int FacingDirection => -1;
            public int Health = 100;
            public bool Block;
            public int Requests;
            public int Direction;
            public ICombatTarget Source;

            public HitResult ReceiveHit(HitInfo hit)
            {
                int applied = Math.Min(Health, hit.Damage);
                Health -= applied;
                return new HitResult(applied, !IsAlive, Block);
            }

            public void RequestEnemyImpact(ICombatTarget source, int direction)
            {
                Requests++;
                Source = source;
                Direction = direction;
            }
        }

        [MenuItem("Silent Blade/Tests/Run Enemy Impact Contract Checks")]
        public static void Run()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Prefabs/Enemies/FallenRoyalGuard.prefab");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                var combatant = instance.GetComponent<EnemyCombatant>();
                var ai = instance.GetComponent<EnemyController>();
                var motor = instance.GetComponent<EnemyMotor2D>();
                var runner = instance.GetComponent<EnemyAttackRunner>();
                foreach (var component in new MonoBehaviour[] { motor, combatant, ai, runner })
                    component.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(component, null);

                var right = Start(1);
                Advance(right);
                Advance(right);
                Require(right.Requests == 1 && right.Direction == 1 && ReferenceEquals(right.Source, combatant) &&
                    right.Health == 100 - combatant.OpponentData.baseDamage, "exactly one rightward request and unchanged damage");

                var left = Start(-1);
                Advance(left);
                Require(left.Requests == 1 && left.Direction == -1, "one leftward request");

                var miss = Start(1, 10f);
                Advance(miss);
                Require(miss.Requests == 0 && miss.Health == 100, "miss");

                var blocked = Start(1);
                blocked.Block = true;
                Advance(blocked);
                Require(blocked.Requests == 0, "blocked contact");

                var killed = Start(1);
                killed.Health = 1;
                Advance(killed);
                Require(!killed.IsAlive && killed.Requests == 0, "lethal contact");

                var closed = Start(1);
                ai.SetCombatActive(false);
                Advance(closed);
                Require(closed.Requests == 0 && closed.Health == 100, "closed round");
                Debug.Log("[Enemy Impact Contract] 6/6 checks passed.");

                Receiver Start(int direction, float distance = 1.3f)
                {
                    ai.SetCombatActive(true);
                    ai.ResetEnemy();
                    motor.Face(direction);
                    Require(runner.TryStart(ai.Behavior.BasicAttack), "sweep start");
                    return new Receiver { Position = motor.Position + Vector2.right * (direction * distance) };
                }

                void Advance(Receiver target) => runner.Advance(ai.Behavior.BasicAttack.WindupSeconds + .01f, target);
            }
            finally { Object.DestroyImmediate(instance); }
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        private static void Require(bool pass, string name)
        {
            if (!pass) throw new InvalidOperationException($"[Enemy Impact Contract] FAIL {name}");
        }
    }
}
