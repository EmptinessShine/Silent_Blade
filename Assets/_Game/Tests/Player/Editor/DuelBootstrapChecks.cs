using System;
using System.Reflection;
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
                // Awake does not run outside Play Mode; run the enemy's own initialisation by hand.
                foreach (MonoBehaviour behaviour in enemy.GetComponents<MonoBehaviour>())
                    behaviour.GetType().GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(behaviour, null);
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

                DuelRoundManager rounds = bootstrap.Rounds;
                Require(rounds != null, "Bootstrap must add the round manager.");

                Check("First KO wins a round, not the duel", () =>
                {
                    enemy.ReceiveHit(new HitInfo(int.MaxValue));
                    Require(rounds.PlayerWins == 1 && rounds.EnemyWins == 0 && duelResult == null, "Round 1 should go to the hero only.");
                    Require(rounds.State == DuelRoundManager.Phase.RoundOver, "Duel must wait for the next round.");
                    player.Combatant.ReceiveHit(new HitInfo(int.MaxValue));
                    Require(rounds.EnemyWins == 0, "A KO after the round ended must not score.");
                });

                Check("Next round resets both fighters, keeps Blight and the clock restarts", () =>
                {
                    player.AddBlight(0.5f);
                    float blight = player.Blight;
                    rounds.StartNextRound();
                    Require(rounds.Round == 2 && rounds.State == DuelRoundManager.Phase.Fighting, "Round 2 must start.");
                    Require(player.Combatant.CurrentHealth == player.Combatant.MaxHealth && enemy.CurrentHealth == enemy.MaxHealth, "Both fighters must be at full HP.");
                    Require(Mathf.Approximately(player.Blight, blight), "Blight must carry over between rounds.");
                    Require(Mathf.Approximately(rounds.TimeRemaining, setup.roundSeconds), "Round clock must restart.");
                });

                Check("Time-out gives the round to the fighter with more HP", () =>
                {
                    enemy.ReceiveHit(new HitInfo(enemy.MaxHealth / 2));
                    rounds.AdvanceTimer(setup.roundSeconds + 1f);
                    Require(rounds.PlayerWins == 2 && duelResult == true && rounds.IsDuelOver, "Hero should win on time and take the duel 2-0.");
                });

                Check("Second Wind after a lost duel takes back the last round and revives the hero", () =>
                {
                    // Fresh duel lost 0-2, then the rewarded ad restores 40% HP through the HUD.
                    Object.DestroyImmediate(rounds);
                    var lost = bootstrap.gameObject.AddComponent<DuelRoundManager>();
                    player.ResetPlayer();
                    enemy.ResetHealth();
                    lost.Begin(setup, player, enemy, null);
                    player.Combatant.ReceiveHit(new HitInfo(int.MaxValue));
                    lost.StartNextRound();
                    duelResult = null;
                    player.Combatant.ReceiveHit(new HitInfo(int.MaxValue));
                    Require(lost.EnemyWins == 2 && duelResult == false, "Hero should lose 0-2.");
                    CombatEvents.RaisePlayerHpChanged(40, 100);
                    Require(player.Combatant.IsAlive && player.Combatant.CurrentHealth == Mathf.RoundToInt(player.Combatant.MaxHealth * 0.4f),
                        "Hero must come back with 40% HP.");
                    Require(lost.EnemyWins == 1 && lost.State == DuelRoundManager.Phase.Fighting, "Deciding round must be taken back.");
                });

                Debug.Log("[Duel Checks] 8/8 checks passed.");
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
