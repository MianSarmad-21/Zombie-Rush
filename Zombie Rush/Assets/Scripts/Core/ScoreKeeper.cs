using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// This run's score (kills, headshots, cleared waves) and the feed into the lasting PlayerProfile.
    /// One per level; the score starts at 0 with every level load.
    public class ScoreKeeper : MonoBehaviour
    {
        public static int Score { get; private set; }
        public static int Kills { get; private set; }

        string weapon = "";

        void Awake()
        {
            Score = 0; Kills = 0;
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
            var cfg = ProgressConfig.Current;
            Kills++;
            Score += cfg.PointsFor(info.ZombieName) + (info.Headshot ? cfg.headshotBonus : 0);
            PlayerProfile.AddKill(weapon, info.Headshot);
            GameEvents.RaiseScoreChanged(Score, Kills);
        }

        void OnWave(int wave, float breather)
        {
            Score += ProgressConfig.Current.waveClearPointsPerWave * Mathf.Max(1, wave);
            PlayerProfile.AddWave(wave);
            GameEvents.RaiseScoreChanged(Score, Kills);
        }

        void OnTurret() => PlayerProfile.AddTurret();

        void OnState(GameState s) { if (s == GameState.GameOver) Submit(); }

        static void Submit() { PlayerProfile.SubmitScore(Score); PlayerProfile.Save(); }
    }
}
