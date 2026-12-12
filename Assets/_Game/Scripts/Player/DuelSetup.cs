using UnityEngine;

namespace SilentBlade.Player
{
    /// <summary>
    /// What DuelBootstrap spawns into Scene_Duel: fighters, arena size and camera framing.
    /// Lives in Resources/Player so it can be found at runtime without touching the UI scene.
    /// </summary>
    [CreateAssetMenu(fileName = "DuelSetup", menuName = "Silent Blade/Duel Setup")]
    public sealed class DuelSetup : ScriptableObject
    {
        public const string ResourcePath = "Player/DuelSetup";

        [Header("Fighters")]
        public GameObject playerPrefab;
        public GameObject enemyPrefab;
        public float playerSpawnX = -2.5f;
        public float enemySpawnX = 2.5f;
        public float groundY = -1.2f;

        [Header("Arena")]
        [Tooltip("Inner edge of the side walls, measured from the centre.")]
        [Min(1f)] public float arenaHalfWidth = 5.8f;
        public Sprite blockSprite;
        public Color groundColor = new Color(0.22f, 0.19f, 0.24f);
        public Color wallColor = new Color(0.35f, 0.3f, 0.38f);

        // Resolve only the selected stage, so loading DuelSetup doesn't load all four textures.
        public static Sprite LoadArenaBackground(string arenaKey)
        {
            string path = arenaKey switch
            {
                null or "" or "arena.1.name" => "Arenas/BG_01_ForsakenRoad",
                "arena.2.name" => "Arenas/BG_02_PlagueBastion",
                "arena.3.name" => "Arenas/BG_03_AshenCrypt",
                "arena.4.name" => "Arenas/BG_04_ThroneHall",
                _ => null
            };
            return path == null ? null : Resources.Load<Sprite>(path);
        }

        [Header("Camera")]
        public float cameraY = 0.5f;
        [Min(1f)] public float cameraSize = 4.25f;

        [Header("Rounds")]
        [Tooltip("Rounds needed to win the duel (2 = best of 3).")]
        [Min(1)] public int roundsToWin = 2;
        [Min(5f)] public float roundSeconds = 90f;
        [Tooltip("Pause after a KO before fighters reset for the next round.")]
        [Min(0f)] public float roundRestartDelay = 1.5f;

        [Header("Flow")]
        [Tooltip("Pause after the KO before the result window opens.")]
        [Min(0f)] public float resultDelaySeconds = 1.0f;
    }
}
