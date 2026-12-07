using System;

namespace SilentBlade.Ads
{
    /// <summary>
    /// Contract for opt-in rewarded ads; bonus must be granted only in onRewardEarned.
    /// </summary>
    public interface IRewardedAdService
    {
        bool IsRewardedReady { get; }
        void ShowRewardedAd(Action onRewardEarned, Action onClosedWithoutReward = null);
    }
}
