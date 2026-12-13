using System.Collections.Generic;
using SilentBlade.Data;
using SilentBlade.Save;
using UnityEngine;

namespace SilentBlade.Core
{
    /// <summary>
    /// Holds the selected opponent and opponent roster across MainMenu and Duel scenes.
    /// </summary>
    public class GameSessionState : MonoBehaviour
    {
        public static GameSessionState Instance { get; private set; }

        [SerializeField] private List<OpponentData> opponents = new List<OpponentData>();
        [SerializeField] private UpgradeConfig upgradeConfig;

        public IReadOnlyList<OpponentData> Opponents => opponents;
        public UpgradeConfig UpgradeConfig => upgradeConfig;
        public OpponentData SelectedOpponent { get; private set; }
        public string PendingMenuPanel { get; set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            if (SelectedOpponent == null && opponents.Count > 0)
            {
                SelectedOpponent = opponents[0];
            }
        }

        public void SetRoster(List<OpponentData> roster, UpgradeConfig config)
        {
            opponents = roster ?? new List<OpponentData>();
            upgradeConfig = config;
            if (SelectedOpponent == null && opponents.Count > 0)
            {
                SelectedOpponent = opponents[0];
            }
        }

        public bool SelectOpponent(int id)
        {
            if (id < 0 || id > (SaveManager.Instance?.Data.unlockedOpponentIndex ?? 0)) return false;
            foreach (var opp in opponents)
            {
                if (opp != null && opp.id == id)
                {
                    SelectedOpponent = opp;
                    return true;
                }
            }
            return false;
        }

        public OpponentData GetOpponentById(int id)
        {
            foreach (var opp in opponents)
            {
                if (opp != null && opp.id == id) return opp;
            }
            return opponents.Count > 0 ? opponents[0] : null;
        }
    }
}
