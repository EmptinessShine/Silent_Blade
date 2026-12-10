using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Data;
using SilentBlade.Enemies;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Enemies
{
    public static class EnemyFoundationChecks
    {
        private const string PrefabPath = "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab";
        private const string OpponentPath = "Assets/_Game/Data/Opponents/Opponent_01.asset";

        [MenuItem("Silent Blade/Tests/Run Enemy Foundation Checks")]
        public static void Run()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            OpponentData opponent = AssetDatabase.LoadAssetAtPath<OpponentData>(OpponentPath);
            Require(prefab != null && opponent != null, "Prefab and Opponent_01 must be available.");

            Check(prefab, "Health initialization from Opponent_01", enemy =>
            {
                Require(enemy.OpponentData == opponent, "Prefab must reference the existing Opponent_01 asset.");
                Require(enemy.MaxHealth == opponent.maxHp && enemy.CurrentHealth == opponent.maxHp && enemy.IsAlive,
                    "Reset must initialize current and maximum HP from Opponent_01.");
            });

            Check(prefab, "Normal damage and health notification", enemy =>
            {
                int notifications = 0;
                enemy.HealthChanged += (current, max) =>
                {
                    notifications++;
                    Require(current == opponent.maxHp - 1 && max == opponent.maxHp, "Incorrect HP event payload.");
                };
                HitResult result = enemy.ReceiveHit(new HitInfo(1));
                Require(result.WasApplied && result.DamageApplied == 1 && !result.Killed, "Unexpected hit result.");
                Require(enemy.IsAlive && enemy.CurrentHealth == opponent.maxHp - 1 && notifications == 1,
                    "A normal hit must update HP and notify once.");
            });

            Check(prefab, "Excessive damage clamps HP to zero", enemy =>
            {
                HitResult result = enemy.ReceiveHit(new HitInfo(int.MaxValue));
                Require(result.DamageApplied == opponent.maxHp && enemy.CurrentHealth == 0 && !enemy.IsAlive,
                    "Overkill must apply only the remaining HP.");
            });

            Check(prefab, "Zero and negative damage are ignored", enemy =>
            {
                int notifications = 0;
                enemy.HealthChanged += (_, _) => notifications++;
                Require(!enemy.ReceiveHit(new HitInfo(0)).WasApplied, "Zero damage must be ignored.");
                Require(!enemy.ReceiveHit(new HitInfo(int.MinValue)).WasApplied, "Negative damage must be ignored.");
                Require(enemy.CurrentHealth == opponent.maxHp && notifications == 0, "Invalid damage changed health.");
            });

            Check(prefab, "Death notification fires once", enemy =>
            {
                int deaths = 0;
                enemy.Died += () => deaths++;
                Require(enemy.ReceiveHit(new HitInfo(opponent.maxHp)).Killed, "Lethal hit must report death.");
                Require(!enemy.ReceiveHit(new HitInfo(1)).Killed && deaths == 1, "Death must notify once per life.");
            });

            Check(prefab, "Post-death damage is ignored", enemy =>
            {
                enemy.ReceiveHit(new HitInfo(opponent.maxHp));
                int notifications = 0;
                enemy.HealthChanged += (_, _) => notifications++;
                Require(!enemy.ReceiveHit(new HitInfo(25)).WasApplied && !enemy.IsAlive && enemy.CurrentHealth == 0
                    && notifications == 0, "Damage after death must leave HP and notifications unchanged.");
            });

            Check(prefab, "Reset revives the enemy and allows a new death", enemy =>
            {
                int deaths = 0;
                enemy.Died += () => deaths++;
                enemy.ReceiveHit(new HitInfo(opponent.maxHp));
                int resetNotifications = 0;
                void CheckResetHealth(int current, int max)
                {
                    resetNotifications++;
                    Require(current == opponent.maxHp && max == opponent.maxHp, "Reset must publish full HP.");
                }

                enemy.HealthChanged += CheckResetHealth;
                enemy.ResetHealth();
                enemy.HealthChanged -= CheckResetHealth;
                Require(enemy.IsAlive && enemy.CurrentHealth == opponent.maxHp && resetNotifications == 1,
                    "Reset must restore HP, alive status and notify once.");
                enemy.ReceiveHit(new HitInfo(opponent.maxHp));
                Require(deaths == 2, "The new life must have its own death notification.");
            });

            Debug.Log("[Enemy Foundation] 7/7 checks passed.");
        }

        private static void Check(GameObject prefab, string name, Action<EnemyCombatant> verify)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            try
            {
                EnemyCombatant enemy = instance.GetComponent<EnemyCombatant>();
                Require(enemy != null, "Prefab is missing EnemyCombatant.");
                enemy.ResetHealth();
                verify(enemy);
                Debug.Log($"[Enemy Foundation] PASS: {name}");
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException($"[Enemy Foundation] FAIL: {name}", exception);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
