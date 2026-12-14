using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// What a match earned this player: counted from the local player's own kills and the waves the match cleared,
    /// paid into the Wallet once when the match ends (game over, or leaving / restarting the level mid-match).
    /// The amounts come from EconomyConfig ("Match rewards"). The results screen reads Last / listens to Granted.
    public static class MatchRewards
    {
        public struct Reward
        {
            public int wavesCleared, kills, headshots;
            public int waveCoins, killCoins, headshotCoins;
            public int Total => waveCoins + killCoins + headshotCoins;
        }

        /// The coins a match paid (after it ended).
        public static event Action<Reward> Granted;
        /// The last match's reward (zeros before the first one).
        public static Reward Last { get; private set; }
        /// The reward so far in the running match (what would be paid if it ended now).
        public static Reward Current => Count();

        static int wavesCleared, lastWave, kills, headshots, paidSoFar;
        static bool granted, playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Granted = null; Last = default; Clear(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Listen()
        {
            GameEvents.OnZombieKilled -= OnKill; GameEvents.OnZombieKilled += OnKill;
            GameEvents.OnWaveCompleted -= OnWave; GameEvents.OnWaveCompleted += OnWave;
            GameEvents.OnGameStateChanged -= OnState; GameEvents.OnGameStateChanged += OnState;
            SceneManager.sceneUnloaded -= OnUnloaded; SceneManager.sceneUnloaded += OnUnloaded;
            SceneManager.sceneLoaded -= OnLoaded; SceneManager.sceneLoaded += OnLoaded;
        }

        static void Clear() { wavesCleared = lastWave = kills = headshots = paidSoFar = 0; granted = false; playing = false; }

        /// The player was revived after the match was paid: it goes on, and its end pays only what is new since.
        public static void Reopen()
        {
            if (!granted) return;
            paidSoFar = Last.Total;
            granted = false;
            playing = true;
        }

        static void OnLoaded(Scene s, LoadSceneMode mode) { if (mode == LoadSceneMode.Single) Clear(); }

        static void OnKill(ZombieKilledInfo info)
        {
            if (granted) return;
            playing = true;
            kills++;
            if (info.Headshot) headshots++;
        }

        static void OnWave(int wave, float breather)
        {
            if (granted || wave <= lastWave) return;   // a wave is paid once (a squad's events may repeat it)
            playing = true;
            lastWave = wave;
            wavesCleared++;
        }

        static void OnState(GameState s)
        {
            if (s == GameState.Playing) playing = true;
            else if (s == GameState.GameOver) Pay();
        }

        // leaving the level mid-match (home, restart, a squad host leaving) still pays what was earned
        static void OnUnloaded(Scene s) { if (playing) Pay(); }

        static Reward Count()
        {
            var cfg = EconomyConfig.Current;
            var r = new Reward { wavesCleared = wavesCleared, kills = kills, headshots = headshots };
            for (int w = 1; w <= lastWave; w++)
                if (w > lastWave - wavesCleared) r.waveCoins += cfg.coinsPerWave + cfg.coinsPerWaveNumber * w;
            r.killCoins = kills * cfg.coinsPerKill;
            r.headshotCoins = headshots * cfg.coinsPerHeadshot;
            return r;
        }

        static void Pay()
        {
            if (granted) return;
            granted = true;
            var r = Count();
            Last = r;
            Wallet.AddCoins(Mathf.Max(0, r.Total - paidSoFar));
            if (r.Total > 0) Debug.Log($"[Zombie Rush] Match reward: {r.Total} coins ({r.wavesCleared} waves {r.waveCoins}, " +
                                       $"{r.kills} kills {r.killCoins}, {r.headshots} headshots {r.headshotCoins}).");
            Granted?.Invoke(r);
        }
    }
}
