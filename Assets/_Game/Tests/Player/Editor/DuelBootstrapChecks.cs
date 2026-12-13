using System;
using System.Reflection;
using SilentBlade.Combat.Prototype;
using SilentBlade.Core;
using SilentBlade.Data;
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
            Require(setup.playerPrefab != null && setup.TryResolveEnemy(setup.EditorDefaultOpponent, out _, out _),
                "DuelSetup must reference the Hero and the editor default enemy.");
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
                Check("Arena backgrounds match all eight opponents", () =>
                {
                    string[] expected = { "BG_01_ForsakenRoad", "BG_02_PlagueBastion", "BG_03_AshenCrypt", "BG_04_ThroneHall" };
                    for (int i = 0; i < 8; i++)
                    {
                        var opponent = AssetDatabase.LoadAssetAtPath<OpponentData>($"Assets/_Game/Data/Opponents/Opponent_{i + 1:00}.asset");
                        Sprite art = DuelSetup.LoadArenaBackground(opponent.arenaKey);
                        Require(art != null && art.name == expected[i / 2], $"Wrong background for {opponent.name}.");
                    }
                    Require(DuelSetup.LoadArenaBackground("arena.unknown") == null, "Unknown arenas should keep the prototype blocks.");
                });
                Check("Direct duel has aligned art, hidden blocks and solid walls", () =>
                {
                    Transform arena = bootstrap.transform.Find("Arena");
                    var background = arena.Find("Background").GetComponent<SpriteRenderer>();
                    Require(background.enabled && background.sprite.name == "BG_01_ForsakenRoad", "Expected the default road.");
                    Bounds bounds = background.bounds;
                    Require(Mathf.Abs(bounds.min.y + bounds.size.y * 0.3f - setup.groundY) < 0.001f, "Floor is misaligned.");
                    float margin = bootstrap.Feel.darkStrike.shakeAmplitude;
                    Require(bounds.extents.x >= setup.cameraSize * (21f / 9f) + margin &&
                        bounds.min.y <= setup.cameraY - setup.cameraSize - margin &&
                        bounds.max.y >= setup.cameraY + setup.cameraSize + margin, "Camera shake exposes the edge of the art.");
                    foreach (string part in new[] { "Ground", "Left Wall", "Right Wall" })
                        Require(!arena.Find(part).GetComponent<SpriteRenderer>().enabled, $"{part} covers the background.");
                    var left = arena.Find("Left Wall").GetComponent<BoxCollider2D>();
                    var right = arena.Find("Right Wall").GetComponent<BoxCollider2D>();
                    Require(left.enabled && right.enabled && Mathf.Abs(left.bounds.max.x + setup.arenaHalfWidth) < 0.001f &&
                        Mathf.Abs(right.bounds.min.x - setup.arenaHalfWidth) < 0.001f, "Arena bounds changed.");
                });

                Check("Enemy damage reaches the HUD", () =>
                {
                    enemy.ResetHealth();
                    enemyHpEvents = 0;
                    enemy.ReceiveHit(new HitInfo(10));
                    Require(enemyHpEvents == 1 && lastEnemyHp == enemy.MaxHealth - 10, "Enemy HP event not forwarded.");
                });

                Check("Hero getting hit shakes the camera", () =>
                {
                    CombatFeel feel = bootstrap.Feel;
                    Require(feel != null, "Bootstrap must add CombatFeel.");
                    player.Combatant.ReceiveHit(new HitInfo(5, enemy));
                    Require(Mathf.Approximately(feel.LastShakeAmplitude, feel.heroHurt.shakeAmplitude), "Hurt shake not played.");
                    player.ResetPlayer();
                });

                Check("Heavy hit knocks the enemy back and shakes harder", () =>
                {
                    CombatFeel feel = bootstrap.Feel;
                    PlaceHeroNextToEnemy(player, enemy);
                    player.RequestHeavyAttack();
                    player.Tick(0.02f);
                    player.Tick(player.Combatant.Config.heavyAttack.TotalSeconds);
                    Require(Mathf.Approximately(feel.LastKnockback, feel.heavy.knockback) || Mathf.Approximately(feel.LastKnockback, feel.blockedByEnemy.knockback),
                        $"Heavy knockback not played (got {feel.LastKnockback}).");
                    Require(feel.LastShakeAmplitude >= feel.blockedByEnemy.shakeAmplitude, "Hit shake not played.");
                    player.ResetPlayer();
                    enemy.ResetHealth();
                });

                Check("Holding the HUD buttons walks and blocks; releasing stops", () =>
                {
                    var bridge = player.GetComponent<PlayerInputBridge>();
                    Invoke(bridge, "Awake");
                    Require(bridge.HasHoldControls, "Btn_Left / Btn_Right / Btn_Block must get HoldButton.");
                    var hud = Object.FindAnyObjectByType<SilentBlade.UI.CombatHUDController>();
                    HoldButton left = hud.transform.Find("Btn_Left").GetComponent<HoldButton>();
                    HoldButton block = hud.transform.Find("Btn_Block").GetComponent<HoldButton>();

                    left.SetHeldForTests(true);
                    Invoke(bridge, "Update");
                    player.Tick(0.02f);
                    Require(player.State == PlayerState.Move && player.Combatant.FacingDirection == -1, "Held Left must walk left.");

                    left.SetHeldForTests(false);
                    block.SetHeldForTests(true);
                    Invoke(bridge, "Update");
                    player.Tick(0.02f);
                    Require(player.State == PlayerState.Block, "Held Block must guard.");

                    left.SetHeldForTests(true);
                    Invoke(bridge, "Update");
                    for (int i = 0; i < 5; i++) player.Tick(0.02f);
                    Require(player.State == PlayerState.Block, "Walking with the guard up must keep Block.");
                    left.SetHeldForTests(false);

                    block.SetHeldForTests(false);
                    Invoke(bridge, "Update");
                    player.Tick(0.02f);
                    Require(player.State == PlayerState.Idle, "Releasing must stop.");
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

                Debug.Log("[Duel Checks] 12/12 checks passed.");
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

        private static void PlaceHeroNextToEnemy(PlayerController player, SilentBlade.Enemies.EnemyCombatant enemy)
        {
            Vector2 spot = enemy.Position + Vector2.left;
            player.transform.position = spot;
            player.GetComponent<Rigidbody2D>().position = spot;
        }

        private static void Invoke(object target, string method) =>
            target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)?.Invoke(target, null);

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
