using System;
using System.Collections;
using UnityEngine;

namespace SilentBlade.Ads
{
    /// <summary>
    /// AdMob Rewarded Ad wrapper configured exclusively with Google's official Android Test Unit ID.
    /// Grants rewards strictly inside the reward callback, never on button click.
    /// </summary>
    public class AdMobTestRewardedService : MonoBehaviour, IRewardedAdService
    {
        public const string AndroidTestRewardedUnitId = "ca-app-pub-3940256099942544/5224354917";

        public static AdMobTestRewardedService Instance { get; private set; }

        [SerializeField] private float simulatedAdDurationSeconds = 1.5f;

        private Coroutine _activeAdRoutine;
        private Action _pendingClosedWithoutReward;
        private bool _isShowing;

        public bool IsRewardedReady => !_isShowing;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void ShowRewardedAd(Action onRewardEarned, Action onClosedWithoutReward = null)
        {
            if (_isShowing) return;

            Debug.Log($"[AdMobTestRewardedService] Showing test rewarded ad ({AndroidTestRewardedUnitId})");
            _pendingClosedWithoutReward = onClosedWithoutReward;
            _activeAdRoutine = StartCoroutine(RunTestAdCoroutine(onRewardEarned));
        }

        public void CancelEarly()
        {
            if (!_isShowing) return;
            if (_activeAdRoutine != null) StopCoroutine(_activeAdRoutine);
            _activeAdRoutine = null;
            _isShowing = false;
            Action cancelCb = _pendingClosedWithoutReward;
            _pendingClosedWithoutReward = null;
            cancelCb?.Invoke();
        }

        private IEnumerator RunTestAdCoroutine(Action onRewardEarned)
        {
            _isShowing = true;
            yield return new WaitForSecondsRealtime(simulatedAdDurationSeconds);
            _isShowing = false;
            _activeAdRoutine = null;
            _pendingClosedWithoutReward = null;

            // Reward granted strictly inside the rewarded callback:
            onRewardEarned?.Invoke();
        }
    }
}
