using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// PC builds start in BootConfig.pcScreenMode at the monitor's native resolution, whatever the window mode Windows
    /// stored from the last run (Unity keeps it per PC in the registry). Phones and the Editor are left alone.
    static class PcScreenMode
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isEditor || Application.isMobilePlatform) return;
            var cfg = BootConfig.Current;
            if (cfg == null || !cfg.forcePcScreenMode) return;
            var d = Display.main;
            int w = d != null && d.systemWidth > 0 ? d.systemWidth : Screen.currentResolution.width;
            int h = d != null && d.systemHeight > 0 ? d.systemHeight : Screen.currentResolution.height;
            Screen.SetResolution(w, h, cfg.pcScreenMode);
        }
    }
}
