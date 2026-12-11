using SilentBlade.Enemies;
using SilentBlade.Player;
using SilentBlade.Tests.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SilentBlade.PlayerEditor
{
    /// <summary>
    /// Generates the hero's data asset, prefab and an isolated test arena against the Possessed Guard.
    /// Menu: Silent Blade → Player → Build Player Assets & Test Scene.
    /// </summary>
    public static class PlayerSceneBuilder
    {
        public const string ConfigPath = "Assets/_Game/Data/Player/PlayerConfig.asset";
        public const string PrefabPath = "Assets/_Game/Prefabs/Player/Player.prefab";
        public const string ScenePath = "Assets/_Game/Tests/Player/Scenes/Scene_PlayerTest.unity";
        public const string DuelSetupPath = "Assets/_Game/Resources/Player/DuelSetup.asset";
        private const string EnemyPrefabPath = "Assets/_Game/Prefabs/Enemies/PossessedGuard.prefab";
        private const string WhiteSpritePath = "Assets/_Game/Art/UI_White.png";

        [MenuItem("Silent Blade/Player/Build Player Assets & Test Scene")]
        public static void BuildAll()
        {
            PlayerConfig config = EnsureConfig();
            GameObject prefab = BuildPrefab(config);
            BuildScene(prefab);
            BuildDuelSetup(prefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Player] Built {ConfigPath}, {PrefabPath}, {ScenePath} and {DuelSetupPath}.");
        }

        public static PlayerConfig EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<PlayerConfig>(ConfigPath);
            if (config != null) return config;
            EnsureFolder("Assets/_Game/Data", "Player");
            config = ScriptableObject.CreateInstance<PlayerConfig>();
            AssetDatabase.CreateAsset(config, ConfigPath);
            return config;
        }

        private static GameObject BuildPrefab(PlayerConfig config)
        {
            EnsureFolder("Assets/_Game/Prefabs", "Player");
            Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);

            var root = new GameObject("Player");
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0f;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            body.constraints = RigidbodyConstraints2D.FreezePositionY | RigidbodyConstraints2D.FreezeRotation;
            var box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.8f, 1.5f);
            box.offset = new Vector2(0f, 0.75f);

            var visual = new GameObject("Visual").transform;
            visual.SetParent(root.transform, false);
            // Placeholder art until the real hero sprites / animator arrive.
            CreatePart(visual, "Placeholder Body", white, new Vector3(0f, 0.75f, 0f), new Vector3(20f, 37.5f, 1f), new Color(0.32f, 0.55f, 0.85f));
            CreatePart(visual, "Placeholder Blade", white, new Vector3(0.55f, 0.9f, 0f), new Vector3(22f, 3f, 1f), new Color(0.88f, 0.9f, 0.95f));

            var motor = root.AddComponent<PlayerMotor2D>();
            SetField(motor, "visual", visual);
            var combatant = root.AddComponent<PlayerCombatant>();
            SetField(combatant, "config", config);
            root.AddComponent<PlayerController>();
            root.AddComponent<PlayerInputBridge>();
            // Visual layer (Forge gear + procedural animation); the wardrobe loads itself from Resources/Player/HeroWardrobe.
            var appearance = root.AddComponent<HeroAppearance>();
            SetField(appearance, "visualRoot", visual);
            SetField(appearance, "wardrobe", AssetDatabase.LoadAssetAtPath<HeroWardrobe>("Assets/_Game/Resources/Player/HeroWardrobe.asset"));
            root.AddComponent<HeroAnimator>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildScene(GameObject playerPrefab)
        {
            EnsureFolder("Assets/_Game/Tests/Player", "Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);

            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraGo.transform.position = new Vector3(0f, 0.5f, -10f);
            var camera = cameraGo.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 4.25f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.07f, 0.06f, 0.09f);

            var arena = new GameObject("Arena").transform;
            CreatePart(arena, "Ground", white, new Vector3(0f, -1.4f, 0f), new Vector3(320f, 5f, 1f), new Color(0.22f, 0.19f, 0.24f));
            BoxCollider2D leftWall = CreateWall(arena, "Left Boundary", white, -5.9f);
            BoxCollider2D rightWall = CreateWall(arena, "Right Boundary", white, 5.9f);

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = new Vector3(-2.5f, -1.2f, 0f);

            var enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            EnemyCombatant enemy = null;
            if (enemyPrefab != null)
            {
                var enemyGo = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab);
                enemyGo.transform.position = new Vector3(2.5f, -1.2f, 0f);
                enemy = enemyGo.GetComponent<EnemyCombatant>();
            }
            else
            {
                Debug.LogWarning($"[Player] {EnemyPrefabPath} not found; test scene has no enemy.");
            }

            var sandbox = new GameObject("Player Sandbox").AddComponent<PlayerSandbox>();
            sandbox.Configure(player.GetComponent<PlayerController>(), enemy, leftWall, rightWall);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>Data that DuelBootstrap uses to put the hero and the enemy into Scene_Duel.</summary>
        public static DuelSetup BuildDuelSetup(GameObject playerPrefab)
        {
            EnsureFolder("Assets/_Game/Resources", "Player");
            var setup = AssetDatabase.LoadAssetAtPath<DuelSetup>(DuelSetupPath);
            if (setup == null)
            {
                setup = ScriptableObject.CreateInstance<DuelSetup>();
                AssetDatabase.CreateAsset(setup, DuelSetupPath);
            }

            setup.playerPrefab = playerPrefab != null ? playerPrefab : AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            setup.enemyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
            setup.blockSprite = AssetDatabase.LoadAssetAtPath<Sprite>(WhiteSpritePath);
            EditorUtility.SetDirty(setup);
            return setup;
        }

        private static BoxCollider2D CreateWall(Transform parent, string name, Sprite sprite, float x)
        {
            GameObject wall = CreatePart(parent, name, sprite, new Vector3(x, -0.2f, 0f), new Vector3(5f, 80f, 1f), new Color(0.35f, 0.3f, 0.38f));
            var collider = wall.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(0.04f, 0.04f);
            return collider;
        }

        private static GameObject CreatePart(Transform parent, string name, Sprite sprite, Vector3 position, Vector3 scale, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            return go;
        }

        private static void SetField(Object target, string field, Object value)
        {
            var serialized = new SerializedObject(target);
            serialized.FindProperty(field).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder($"{parent}/{child}")) AssetDatabase.CreateFolder(parent, child);
        }
    }
}
