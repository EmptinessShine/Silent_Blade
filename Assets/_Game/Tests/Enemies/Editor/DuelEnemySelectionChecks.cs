using System;
using System.Reflection;
using SilentBlade.Data;
using SilentBlade.Enemies;
using SilentBlade.Player;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Enemies
{
    public static class DuelEnemySelectionChecks
    {
        private static readonly string[] Names =
        {
            "PossessedGuard", "ShadowStalker", "PlagueExecutioner", "LordMalkar",
            "BoneShieldbearer", "AshWitch", "FallenRoyalGuard", "Valdrin"
        };

        [MenuItem("Silent Blade/Tests/Run Duel Enemy Selection Checks")]
        public static void Run()
        {
            var setup = Resources.Load<DuelSetup>(DuelSetup.ResourcePath);
            var entries = new DuelSetup.EnemyEntry[Names.Length];
            for (int i = 0; i < entries.Length; i++)
            {
                var opponent = AssetDatabase.LoadAssetAtPath<OpponentData>($"Assets/_Game/Data/Opponents/Opponent_{i + 1:00}.asset");
                var expected = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Enemies/{Names[i]}.prefab");
                Require(setup.TryResolveEnemy(opponent, out var prefab, out _) && expected && prefab == expected &&
                    opponent.id == i && prefab.GetComponent<EnemyCombatant>().OpponentData == opponent, $"catalog ID {i}");
                entries[i] = new DuelSetup.EnemyEntry { opponent = opponent, prefab = prefab };
            }

            var copy = Object.Instantiate(setup);
            var unknown = ScriptableObject.CreateInstance<OpponentData>();
            var malformed = new GameObject("Missing components");
            var field = typeof(DuelSetup).GetField("enemyCatalog", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                unknown.id = 100;
                Require(!copy.TryResolveEnemy(null, out _, out _), "null selection");
                Require(!copy.TryResolveEnemy(unknown, out _, out _), "unknown ID");
                unknown.id = entries[0].opponent.id;
                Require(!copy.TryResolveEnemy(unknown, out _, out _), "foreign asset with known ID");

                Reject(new[] { entries[0], entries[0] }, "duplicated entry");
                Reject(new[] { entries[0], new DuelSetup.EnemyEntry { opponent = unknown, prefab = entries[1].prefab } }, "duplicated ID");
                Reject(new[] { new DuelSetup.EnemyEntry { opponent = entries[0].opponent } }, "missing prefab");
                Reject(new[] { new DuelSetup.EnemyEntry { prefab = entries[0].prefab } }, "missing data");
                Reject(new[] { new DuelSetup.EnemyEntry { opponent = entries[0].opponent, prefab = malformed } }, "missing components");
                Reject(new[] { new DuelSetup.EnemyEntry { opponent = entries[0].opponent, prefab = entries[1].prefab } }, "mismatched data");
                var boss = Object.Instantiate(entries[3].prefab);
                try
                {
                    Object.DestroyImmediate(boss.GetComponent<BossPhaseController>());
                    Reject(new[] { entries[0], new DuelSetup.EnemyEntry { opponent = entries[3].opponent, prefab = boss } }, "missing boss configuration");
                }
                finally { Object.DestroyImmediate(boss); }
            }
            finally
            {
                Object.DestroyImmediate(malformed);
                Object.DestroyImmediate(unknown);
                Object.DestroyImmediate(copy);
            }
            Debug.Log("[Duel Enemy Selection] 18/18 checks passed.");

            void Reject(DuelSetup.EnemyEntry[] catalog, string name)
            {
                field.SetValue(copy, catalog);
                Require(!copy.TryResolveEnemy(entries[0].opponent, out var prefab, out _) && !prefab, name);
            }
        }

        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception exception) { Debug.LogException(exception); EditorApplication.Exit(1); }
        }

        private static void Require(bool passed, string name)
        {
            if (!passed) throw new InvalidOperationException($"[Duel Enemy Selection] FAIL {name}");
        }
    }
}
