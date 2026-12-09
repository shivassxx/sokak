using UnityEngine;

namespace Sokak.World
{
    /// <summary>Frame pacing for phones. iOS runs at 30 fps unless asked for more; the game targets 60.</summary>
    public static class Performance
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        public static void Apply()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            // a table hand can run for minutes without a touch: keep the screen on
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
