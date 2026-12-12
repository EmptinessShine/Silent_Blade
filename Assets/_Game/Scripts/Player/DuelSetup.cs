using System;
using System.Collections.Generic;
using SilentBlade.Data;
using SilentBlade.Enemies;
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
        [Serializable]
        public struct EnemyEntry
        {
            public OpponentData opponent;
            public GameObject prefab;
        }

        [SerializeField] private OpponentData editorDefaultOpponent;
        [SerializeField] private EnemyEntry[] enemyCatalog = Array.Empty<EnemyEntry>();

        public OpponentData EditorDefaultOpponent => editorDefaultOpponent;

        public bool TryResolveEnemy(OpponentData selected, out GameObject prefab, out string error)
        {
            prefab = null;
            if (!selected)
            {
                error = "No opponent selected.";
                return false;
            }

            var ids = new HashSet<int>();
            GameObject match = null;
            foreach (var entry in enemyCatalog ?? Array.Empty<EnemyEntry>())
            {
                if (!entry.opponent || !entry.prefab || entry.opponent.id < 0 || entry.opponent.maxHp <= 0)
                {
                    error = "Enemy catalog contains missing references or invalid opponent data.";
                    return false;
                }
                if (!ids.Add(entry.opponent.id))
                {
                    error = $"Duplicate enemy catalog ID {entry.opponent.id}.";
                    return false;
                }
                if (!IsValidEnemy(entry))
                {
                    error = $"Enemy catalog ID {entry.opponent.id} has mismatched data or invalid components.";
                    return false;
                }
                if (entry.opponent == selected) match = entry.prefab;
            }

            if (!match)
            {
                error = $"Opponent ID {selected.id} has no matching catalog asset.";
                return false;
            }
            prefab = match;
            error = null;
            return true;
        }

        private static bool IsValidEnemy(EnemyEntry entry)
        {
            var prefab = entry.prefab;
            if (!prefab.TryGetComponent(out EnemyCombatant combatant) || combatant.OpponentData != entry.opponent ||
                !prefab.TryGetComponent(out EnemyController ai) || !ai.Behavior ||
                ai.Behavior.BasicAttack == null || !ai.Behavior.BasicAttack.IsValid ||
                !prefab.TryGetComponent(out EnemyAppearance appearance) || !appearance.Profile ||
                !appearance.Profile.IsValid() || !prefab.transform.Find("Visual") ||
                !prefab.GetComponent<EnemyMotor2D>() || !prefab.GetComponent<EnemyAttackRunner>() ||
                !prefab.GetComponent<EnemyAnimator>() || !prefab.GetComponent<EnemyVfxController>() ||
                !prefab.GetComponent<Rigidbody2D>() || !prefab.GetComponent<BoxCollider2D>()) return false;

            var boss = prefab.GetComponent<BossPhaseController>();
            return entry.opponent.isBoss ? boss && boss.Profile && boss.Profile.IsValid : !boss;
        }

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
