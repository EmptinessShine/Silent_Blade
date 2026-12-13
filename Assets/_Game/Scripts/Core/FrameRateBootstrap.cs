using UnityEngine;

namespace SilentBlade.Core
{
    /// <summary>
    /// Android caps games at 30 FPS unless they ask for more. Before the first scene loads,
    /// ask for 60 so combat stays smooth and the 30+ FPS target has headroom on weaker phones.
    /// </summary>
    public static class FrameRateBootstrap
    {
        public const int TargetFps = 60;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            QualitySettings.vSyncCount = 0;          // let targetFrameRate decide on every platform
            Application.targetFrameRate = TargetFps;
        }
    }
}
