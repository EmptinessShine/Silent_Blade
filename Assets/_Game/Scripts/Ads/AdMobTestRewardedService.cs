using System;
using System.Collections;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;
using UnityEngine;

namespace SilentBlade.Ads
{
    // Android demo inventory only. The Unity Editor uses the plugin's own preview.
    public class AdMobTestRewardedService : MonoBehaviour, IRewardedAdService
    {
        public const string AndroidTestRewardedUnitId = "ca-app-pub-3940256099942544/5224354917";
        public static AdMobTestRewardedService Instance { get; private set; }
        public static event Action AvailabilityChanged;

        private RewardedAd _ad;
        private bool _showing;
        private int _retrySeconds = 2;
        private Action _onEarned;
        private Action _onSkipped;

        public bool IsRewardedReady => !_showing && _ad != null && _ad.CanShowAd();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Start()
        {
#if UNITY_ANDROID || UNITY_EDITOR
            if (Instance != this) return;
            MobileAds.Initialize(_ => MobileAdsEventExecutor.ExecuteInUpdate(Load));
#endif
        }

        private void Load()
        {
            if (this == null || Instance != this) return;
            RewardedAd.Load(AndroidTestRewardedUnitId, new AdRequest(), (ad, error) =>
                MobileAdsEventExecutor.ExecuteInUpdate(() =>
                {
                    if (this == null || Instance != this)
                    {
                        ad?.Destroy();
                        return;
                    }
                    if (error != null || ad == null)
                    {
                        ad?.Destroy();
                        Debug.LogWarning($"[AdMob] Load failed. Retrying in {_retrySeconds}s. {error}");
                        StartCoroutine(Retry());
                        return;
                    }
                    _retrySeconds = 2;
                    _ad = ad;
                    ad.OnAdFullScreenContentClosed += () =>
                        MobileAdsEventExecutor.ExecuteInUpdate(() => Finish(ad));
                    ad.OnAdFullScreenContentFailed += failure =>
                        MobileAdsEventExecutor.ExecuteInUpdate(() =>
                        {
                            Debug.LogWarning($"[AdMob] Show failed. {failure}");
                            Finish(ad);
                        });
                    AvailabilityChanged?.Invoke();
                }));
        }

        private IEnumerator Retry()
        {
            // Result screens can pause the game clock.
            yield return new WaitForSecondsRealtime(_retrySeconds);
            _retrySeconds = Math.Min(60, _retrySeconds * 2);
            Load();
        }

        public void ShowRewardedAd(Action onRewardEarned, Action onClosedWithoutReward = null)
        {
            if (!IsRewardedReady)
            {
                if (!_showing && _ad != null) Finish(_ad);
                onClosedWithoutReward?.Invoke();
                return;
            }

            var ad = _ad;
            _showing = true;
            _onEarned = onRewardEarned;
            _onSkipped = onClosedWithoutReward;
            AvailabilityChanged?.Invoke();
            try
            {
                ad.Show(reward => MobileAdsEventExecutor.ExecuteInUpdate(() =>
                {
                    if (this == null || ad != _ad || !_showing) return;
                    // Consume the callback before touching game state, even if the SDK repeats it.
                    var grant = _onEarned;
                    _onEarned = null;
                    _onSkipped = null;
                    grant?.Invoke();
                }));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Finish(ad);
            }
        }

        private void Finish(RewardedAd ad)
        {
            if (this == null || ad != _ad) return;
            var skipped = _onSkipped;
            _onSkipped = null;
            _onEarned = null;
            _showing = false;
            _ad = null;
            ad.Destroy();
            Load();
            AvailabilityChanged?.Invoke();
            skipped?.Invoke();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            _ad?.Destroy();
            _ad = null;
        }
    }
}
