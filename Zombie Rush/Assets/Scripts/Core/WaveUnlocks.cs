using System;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// What this match has opened so far (UnlockConfig): a gun or the grenades for wave N are open once wave N-1
    /// is cleared (or wave N has begun). Raises Opened(weapon or null for the grenades) the moment something opens.
    public static class WaveUnlocks
    {
        static int cleared;   // highest wave cleared this match

        /// Something opened: the gun, or null for the grenades.
        public static event Action<WeaponData> Opened;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { cleared = 0; Opened = null; hooked = false; }
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            GameEvents.OnWaveCompleted += (wave, breather) => SetCleared(wave);
            GameEvents.OnWaveAnnounced += wave => { if (wave <= 1) cleared = 0; };   // a new match
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => cleared = 0;   // a restart reloads the level
        }

        public static bool IsOpen(WeaponData weapon)
        {
            int need = UnlockConfig.Current.WaveFor(weapon);
            return need <= 1 || cleared >= need - 1 || ReachedAtLeast(need);
        }

        public static bool GrenadesOpen
        {
            get
            {
                int need = UnlockConfig.Current.grenadeWave;
                return need <= 1 || cleared >= need - 1 || ReachedAtLeast(need);
            }
        }

        static bool ReachedAtLeast(int wave) => GameManager.Instance != null && GameManager.Instance.ReachedWave >= wave;

        static void SetCleared(int wave)
        {
            if (wave <= cleared) return;
            int before = cleared;
            cleared = wave;
            var cfg = UnlockConfig.Current;
            foreach (var g in cfg.guns)
                if (g.weapon != null && g.wave - 1 > before && g.wave - 1 <= cleared) Opened?.Invoke(g.weapon);
            if (cfg.grenadeWave - 1 > before && cfg.grenadeWave - 1 <= cleared) Opened?.Invoke(null);
        }
    }
}
