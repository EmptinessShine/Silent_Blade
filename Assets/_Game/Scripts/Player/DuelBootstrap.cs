using System.Collections;
using SilentBlade.Combat.Prototype;
using SilentBlade.Core;
using SilentBlade.Data;
using SilentBlade.Enemies;
using SilentBlade.UI;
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

        public PlayerController Player => _player;
        public EnemyCombatant Enemy => _enemy;
        public DuelRoundManager Rounds { get; private set; }
        public CombatFeel Feel { get; private set; }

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

            var go = new GameObject("Duel Bootstrap");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<DuelBootstrap>().Build(setup);
        }

        /// <summary>Spawns and wires everything. Public so editor checks can run it without Play Mode.</summary>
        public void Build(DuelSetup setup)
        {
            if (_player || _enemy) return;
            var hud = FindAnyObjectByType<CombatHUDController>();
            // Even a configuration error must keep prototype damage and rewards out of production.
            if (hud) hud.SetExternalCombatBound(true);
            if (!setup || !setup.playerPrefab || !setup.playerPrefab.GetComponent<PlayerController>() ||
                !setup.playerPrefab.GetComponent<PlayerMotor2D>() || !setup.playerPrefab.GetComponent<PlayerCombatant>())
            {
                Debug.LogError("[Duel] Missing DuelSetup or invalid player prefab.", setup);
                return;
            }

            _setup = setup;
            var session = GameSessionState.Instance;
            _opponent = session ? session.SelectedOpponent : null;
#if UNITY_EDITOR
            if (!session) _opponent = setup.EditorDefaultOpponent;
#endif
            if (!setup.TryResolveEnemy(_opponent, out var enemyPrefab, out string error))
            {
                Debug.LogError($"[Duel] {error}", setup);
                return;
            }
            if (hud) hud.SetProductionOpponent(_opponent);

            FrameCamera();
            float left = -setup.arenaHalfWidth;
            float right = setup.arenaHalfWidth;
            BuildArena(left, right);

            _player = Instantiate(setup.playerPrefab, new Vector3(setup.playerSpawnX, setup.groundY, 0f), Quaternion.identity, transform)
                .GetComponent<PlayerController>();
            _enemy = Instantiate(enemyPrefab, new Vector3(setup.enemySpawnX, setup.groundY, 0f), Quaternion.Euler(0f, 180f, 0f), transform)
                .GetComponent<EnemyCombatant>();
            _player.Initialize();
            _player.name = "Player";
            _enemy.name = "Enemy";

            var playerMotor = _player.GetComponent<PlayerMotor2D>();
            var enemyMotor = _enemy.GetComponent<EnemyMotor2D>();
            playerMotor.SetArenaBounds(left, right);
            enemyMotor.SetArenaBounds(left, right);
            var spacing = new DuelFighterSpacing(_player.GetComponent<BoxCollider2D>(), _enemy.GetComponent<BoxCollider2D>());
            playerMotor.SetDuelSpacing(spacing);
            enemyMotor.SetDuelSpacing(spacing);

            _player.AssignTarget(_enemy);
            if (_enemy.TryGetComponent(out EnemyController ai)) ai.AssignTarget(_player.Combatant);

            Feel = gameObject.AddComponent<CombatFeel>();
            Feel.Bind(_player, _enemy, Camera.main);

            Rounds = gameObject.AddComponent<DuelRoundManager>();
            Rounds.Begin(setup, _player, _enemy, _opponent);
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

            Sprite background = DuelSetup.LoadArenaBackground(_opponent?.arenaKey);
            if (background == null) return; // Keep the visible prototype arena when art is missing.

            // The art already includes the floor. Preserve the wall colliders and their scale.
            foreach (var block in arena.GetComponentsInChildren<SpriteRenderer>())
                block.enabled = false;

            var backdrop = new GameObject("Background").AddComponent<SpriteRenderer>();
            backdrop.transform.SetParent(arena, false);
            backdrop.sprite = background;
            backdrop.sortingOrder = -20;

            // All four paintings have the walking line 30% up from the bottom.
            // Keep that line at groundY even on ultrawide screens or during camera shake.
            const float floorFraction = 0.30f;
            const float shake = 0.25f;
            float halfHeight = _setup.cameraSize;
            float aspect = Camera.main != null ? Camera.main.aspect : 16f / 9f;
            Vector2 size = background.bounds.size;
            float height = Mathf.Max(9.4f, 2f * (halfHeight * aspect + shake) * size.y / size.x);
            float cameraAboveFloor = _setup.cameraY - groundTop;
            height = Mathf.Max(height, (halfHeight + shake - cameraAboveFloor) / floorFraction,
                (halfHeight + shake + cameraAboveFloor) / (1f - floorFraction));
            backdrop.transform.localScale = Vector3.one * (height / size.y);
            backdrop.transform.position = new Vector3(0f, groundTop + (0.5f - floorFraction) * height, 0f);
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
    }
}
