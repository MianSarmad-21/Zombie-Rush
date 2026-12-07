using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// This run's counts (waves cleared, kills, headshots), its score from them (ProgressConfig.ScoreFor, added up
    /// on the results screen, not shown during the run) and the feed into the lasting PlayerProfile.
    /// One per level; everything starts at 0 with every level load.
    public class ScoreKeeper : MonoBehaviour
    {
        public static int Kills { get; private set; }
        public static int Headshots { get; private set; }
        public static int WavesCleared { get; private set; }
        public static int Score => ProgressConfig.Current.ScoreFor(WavesCleared, Kills, Headshots);

        string weapon = "";

        void Awake()
        {
            Kills = 0; Headshots = 0; WavesCleared = 0;
            GameEvents.OnZombieKilled += OnKill;
            GameEvents.OnWaveCompleted += OnWave;
            GameEvents.OnAmmoChanged += OnAmmo;
            GameEvents.OnTurretDeployed += OnTurret;
            GameEvents.OnPlayerDied += Submit;
            GameEvents.OnGameStateChanged += OnState;
        }

        void Start() => GameEvents.RaiseScoreChanged(Score, Kills);

        void OnDestroy()
        {
            GameEvents.OnZombieKilled -= OnKill;
            GameEvents.OnWaveCompleted -= OnWave;
            GameEvents.OnAmmoChanged -= OnAmmo;
            GameEvents.OnTurretDeployed -= OnTurret;
            GameEvents.OnPlayerDied -= Submit;
            GameEvents.OnGameStateChanged -= OnState;
            Submit();
        }

        void OnAmmo(AmmoInfo info) { if (!string.IsNullOrEmpty(info.WeaponName)) weapon = info.WeaponName; }

        void OnKill(ZombieKilledInfo info)
        {
            Kills++;
            if (info.Headshot) Headshots++;
            PlayerProfile.AddKill(weapon, info.Headshot);
            GameEvents.RaiseScoreChanged(Score, Kills);
        }

        void OnWave(int wave, float breather)
        {
            WavesCleared = Mathf.Max(WavesCleared, wave);
            PlayerProfile.AddWave(wave);
            GameEvents.RaiseScoreChanged(Score, Kills);
        }

        void OnTurret() => PlayerProfile.AddTurret();

        void OnState(GameState s) { if (s == GameState.GameOver) Submit(); }

        static void Submit()
        {
            bool best = Score > PlayerProfile.HighScore;
            PlayerProfile.SubmitScore(Score);
            PlayerProfile.Save();
            if (best) _ = OnlineLeaderboard.SubmitAsync(Score);   // the online leaderboard keeps each player's best
        }
    }
}
