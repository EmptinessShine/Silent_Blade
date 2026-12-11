using System;
using SilentBlade.Combat.Prototype;
using SilentBlade.Core;
using SilentBlade.Player;
using SilentBlade.PlayerEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentBlade.Tests.Player
{
    /// <summary>
    /// Opens Scene_Duel, runs DuelBootstrap without Play Mode and checks the wiring.
    /// Menu: Silent Blade → Tests → Run Duel Bootstrap Checks. The scene is not saved.
    /// </summary>
    public static class DuelBootstrapChecks
    {
        private const string DuelScenePath = "Assets/_Game/Scenes/Scene_Duel.unity";

        [MenuItem("Silent Blade/Tests/Run Duel Bootstrap Checks")]
        public static void Run()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            DuelSetup setup = PlayerSceneBuilder.BuildDuelSetup(null);
            Require(setup.playerPrefab != null && setup.enemyPrefab != null, "DuelSetup must reference both prefabs.");
            Require(Resources.Load<DuelSetup>(DuelSetup.ResourcePath) == setup, "DuelSetup must load from Resources.");

            EditorSceneManager.OpenScene(DuelScenePath, OpenSceneMode.Single);
            var bootstrap = new GameObject("Duel Bootstrap").AddComponent<DuelBootstrap>();

            int enemyHpEvents = 0, lastEnemyHp = -1;
            bool? duelResult = null;
            Action<int, int> onEnemyHp = (current, _) => { enemyHpEvents++; lastEnemyHp = current; };
            Action<bool> onFinished = victory => duelResult = victory;
            CombatEvents.OnEnemyHpChanged += onEnemyHp;
            CombatEvents.OnDuelFinished += onFinished;
            try
            {
                bootstrap.Build(setup);
                PlayerController player = bootstrap.Player;
                var enemy = bootstrap.Enemy;
                Require(player != null && enemy != null, "Bootstrap must spawn the hero and the enemy.");
                enemy.ResetHealth(); // Awake does not run outside Play Mode
                Check("Fighters spawned and hero targets the enemy", () =>
                    Require(ReferenceEquals(player.Target, enemy) && player.Combatant.IsAlive && enemy.IsAlive, "Hero must target a living enemy."));
                Check("Camera framed for world sprites", () =>
                    Require(Camera.main != null && Camera.main.transform.position.z <= -1f, "Camera must sit in front of the arena."));
                Check("Arena walls exist", () =>
                    Require(bootstrap.transform.Find("Arena/Left Wall") != null && bootstrap.transform.Find("Arena/Right Wall") != null, "Walls missing."));

                Check("Enemy damage reaches the HUD", () =>
                {
                    enemy.ResetHealth();
                    enemyHpEvents = 0;
                    enemy.ReceiveHit(new HitInfo(10));
                    Require(enemyHpEvents == 1 && lastEnemyHp == enemy.MaxHealth - 10, "Enemy HP event not forwarded.");
                });

                Check("Enemy KO finishes the duel as a victory, once", () =>
                {
                    enemy.ReceiveHit(new HitInfo(int.MaxValue));
                    Require(duelResult == true && bootstrap.IsFinished, "Victory must be reported.");
                    duelResult = null;
                    player.Combatant.ReceiveHit(new HitInfo(int.MaxValue));
                    Require(duelResult == null, "A finished duel must not report twice.");
                });

                Check("Second Wind from the result window revives the hero", () =>
                {
                    CombatEvents.RaisePlayerHpChanged(40, 100);
                    Require(player.Combatant.IsAlive && player.Combatant.CurrentHealth == Mathf.RoundToInt(player.Combatant.MaxHealth * 0.4f),
                        "Hero must come back with 40% HP.");
                });

                Debug.Log("[Duel Checks] 6/6 checks passed.");
            }
            finally
            {
                CombatEvents.OnEnemyHpChanged -= onEnemyHp;
                CombatEvents.OnDuelFinished -= onFinished;
                Object.DestroyImmediate(bootstrap.gameObject);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        public static void RunBatch()
        {
            try
            {
                PlayerChecks.Run();
                Run();
                AssetDatabase.SaveAssets();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError(e);
                EditorApplication.Exit(1);
            }
        }

        private static void Check(string name, Action verify)
        {
            try
            {
                verify();
                Debug.Log($"[Duel Checks] PASS: {name}");
            }
            catch (Exception e)
            {
                throw new InvalidOperationException($"[Duel Checks] FAIL: {name}", e);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
