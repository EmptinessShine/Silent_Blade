using System.Collections;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SilentBlade.Player
{
    /// <summary>
    /// Turns Rassul's generated Scene_Duel into a real fight at runtime:
    /// spawns the arena, the hero and Damir's enemy, links them to each other
    /// and to the HUD through CombatEvents. The UI scene file itself is never edited,
    /// so "Build UI Scenes" can regenerate it safely.
    /// </summary>
    public sealed class DuelBootstrap : MonoBehaviour
    {
        public const string DuelSceneName = "Scene_Duel";

        private DuelSetup _setup;
        private PlayerController _player;
        private EnemyCombatant _enemy;
        private OpponentData _opponent;
        private bool _finished;
        private bool _phase2Raised;

        public PlayerController Player => _player;
        public EnemyCombatant Enemy => _enemy;
        public bool IsFinished => _finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            HandleSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode _)
        {
            if (scene.name != DuelSceneName || FindAnyObjectByType<DuelBootstrap>() != null) return;
            if (FindAnyObjectByType<PlayerController>() != null) return; // scene already has a hand-placed hero

            var setup = Resources.Load<DuelSetup>(DuelSetup.ResourcePath);
            if (setup == null)
            {
                Debug.LogWarning($"[Duel] Resources/{DuelSetup.ResourcePath} missing; run Silent Blade → Player → Build Player Assets.");
                return;
            }

            var go = new GameObject("Duel Bootstrap");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<DuelBootstrap>().Build(setup);
        }

        /// <summary>Spawns and wires everything. Public so editor checks can run it without Play Mode.</summary>
        public void Build(DuelSetup setup)
        {
            _setup = setup;
            _opponent = GameSessionState.Instance != null ? GameSessionState.Instance.SelectedOpponent : null;

            FrameCamera();
            float left = -setup.arenaHalfWidth;
            float right = setup.arenaHalfWidth;
            BuildArena(left, right);

            if (setup.playerPrefab == null || setup.enemyPrefab == null)
            {
                Debug.LogError("[Duel] DuelSetup needs both a player and an enemy prefab.", setup);
                return;
            }

            _player = Instantiate(setup.playerPrefab, new Vector3(setup.playerSpawnX, setup.groundY, 0f), Quaternion.identity, transform)
                .GetComponent<PlayerController>();
            _enemy = Instantiate(setup.enemyPrefab, new Vector3(setup.enemySpawnX, setup.groundY, 0f), Quaternion.Euler(0f, 180f, 0f), transform)
                .GetComponent<EnemyCombatant>();
            _player.Initialize();
            _player.name = "Player";
            _enemy.name = "Enemy";

            _player.GetComponent<PlayerMotor2D>().SetArenaBounds(left, right);
            if (_enemy.TryGetComponent(out EnemyMotor2D enemyMotor)) enemyMotor.SetArenaBounds(left, right);

            _player.AssignTarget(_enemy);
            if (_enemy.TryGetComponent(out EnemyController ai)) ai.AssignTarget(_player.Combatant);

            _enemy.HealthChanged += HandleEnemyHealth;
            _enemy.Died += HandleEnemyDied;
            _player.Combatant.Died += HandlePlayerDied;
            CombatEvents.OnPlayerHpChanged += HandleHudPlayerHp;
        }

        private IEnumerator Start()
        {
            // CombatHUDController.Start paints demo values; overwrite them with the real fighters next frame.
            yield return null;
            if (_player == null || _enemy == null) yield break;
            CombatEvents.RaisePlayerHpChanged(_player.Combatant.CurrentHealth, _player.Combatant.MaxHealth);
            CombatEvents.RaiseEnemyHpChanged(_enemy.CurrentHealth, _enemy.MaxHealth);
            CombatEvents.RaiseBlightChanged(_player.Blight);
            CombatEvents.RaiseRoundUpdated(0, 0);
        }

        private void OnDestroy()
        {
            CombatEvents.OnPlayerHpChanged -= HandleHudPlayerHp;
            if (_enemy != null)
            {
                _enemy.HealthChanged -= HandleEnemyHealth;
                _enemy.Died -= HandleEnemyDied;
            }

            if (_player != null) _player.Combatant.Died -= HandlePlayerDied;
        }

        private void FrameCamera()
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            // The UI builder leaves the camera at z = 0, which would clip every sprite.
            camera.transform.position = new Vector3(0f, _setup.cameraY, -10f);
            camera.orthographic = true;
            camera.orthographicSize = _setup.cameraSize;
        }

        private void BuildArena(float left, float right)
        {
            var arena = new GameObject("Arena").transform;
            arena.SetParent(transform, false);
            float groundTop = _setup.groundY;
            CreateBlock(arena, "Ground", new Vector2(0f, groundTop - 1f), new Vector2((right - left) + 4f, 2f), _setup.groundColor, false);
            CreateBlock(arena, "Left Wall", new Vector2(left - 0.25f, groundTop + 2f), new Vector2(0.5f, 6f), _setup.wallColor, true);
            CreateBlock(arena, "Right Wall", new Vector2(right + 0.25f, groundTop + 2f), new Vector2(0.5f, 6f), _setup.wallColor, true);
        }

        private void CreateBlock(Transform parent, string name, Vector2 center, Vector2 size, Color color, bool solid)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            if (_setup.blockSprite != null)
            {
                var renderer = go.AddComponent<SpriteRenderer>();
                renderer.sprite = _setup.blockSprite;
                renderer.color = color;
                renderer.sortingOrder = -10;
                Vector2 spriteSize = _setup.blockSprite.bounds.size;
                go.transform.localScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
            }

            if (solid) go.AddComponent<BoxCollider2D>();
        }

        private void HandleEnemyHealth(int current, int max)
        {
            CombatEvents.RaiseEnemyHpChanged(current, max);
            if (!_phase2Raised && _opponent != null && _opponent.isBoss && current <= max * 0.5f)
            {
                _phase2Raised = true;
                CombatEvents.RaiseBossPhaseChanged(2);
            }
        }

        private void HandleEnemyDied() => Finish(true);
        private void HandlePlayerDied() => Finish(false);

        private void Finish(bool victory)
        {
            if (_finished) return;
            _finished = true;
            CombatEvents.RaiseRoundUpdated(victory ? 2 : 0, victory ? 0 : 2);
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(ShowResultLater(victory));
            else CombatEvents.RaiseDuelFinished(victory);
        }

        private IEnumerator ShowResultLater(bool victory)
        {
            yield return new WaitForSeconds(_setup.resultDelaySeconds);
            CombatEvents.RaiseDuelFinished(victory);
        }

        // The result window's "Second Wind" ad restores HP through the HUD (CombatHUDController.ApplySecondWindRestore).
        // Mirror that onto the real hero so the fight continues.
        private void HandleHudPlayerHp(int current, int max)
        {
            if (_player == null || !_finished || _player.Combatant.IsAlive || current <= 0 || max <= 0) return;
            _finished = false;
            _player.Combatant.Revive((float)current / max);
        }
    }
}
