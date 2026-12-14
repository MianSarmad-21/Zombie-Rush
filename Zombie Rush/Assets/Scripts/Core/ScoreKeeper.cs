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
        public static int Score => Scaled(ProgressConfig.Current.WavePoints(WavesCleared)) + Scaled(ProgressConfig.Current.KillPoints(Kills))
                                   + Scaled(ProgressConfig.Current.HeadshotPoints(Headshots));

        /// Points times the difficulty's score multiplier (harder pays more); each results row is scaled the same
        /// way, so the rows always add up to the total.
        public static int Scaled(int points) => Mathf.RoundToInt(points * Difficulty.ScoreMultiplier);

        /// This match's rank change, once applied (results screen): RP before and after. Applied once per match,
        /// and only if the fight started (stepping out of the base): leaving from the lobby or the base costs nothing.
        public static bool RankApplied { get; private set; }
        public static int RankBefore { get; private set; }
        public static int RankAfter { get; private set; }
        static bool fightStarted;

        string weapon = "";

        void Awake()
        {
            Kills = 0; Headshots = 0; WavesCleared = 0;
            RankApplied = false; fightStarted = false;
            GameEvents.OnBattleStarted += OnBattle;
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
            GameEvents.OnBattleStarted -= OnBattle;
            GameEvents.OnZombieKilled -= OnKill;
            GameEvents.OnWaveCompleted -= OnWave;
            GameEvents.OnAmmoChanged -= OnAmmo;
            GameEvents.OnTurretDeployed -= OnTurret;
            GameEvents.OnPlayerDied -= Submit;
            GameEvents.OnGameStateChanged -= OnState;
            Submit();
        }

        static void OnBattle() => fightStarted = true;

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
            ApplyRank();
            PlayerProfile.Save();
            if (best) _ = OnlineLeaderboard.SubmitAsync(Score);   // the online leaderboard keeps each player's best
        }

        /// A revive carries the match on: undo its rank move so the real end ranks it with the final score.
        public static void ReopenAfterRevive()
        {
            if (!RankApplied) return;
            PlayerProfile.UndoMatchRank(RankBefore);
            RankApplied = false;
        }

        /// Moves the rank points for this match, once (the results screen may ask before the score is submitted).
        public static void ApplyRank()
        {
            if (RankApplied || !fightStarted) return;
            RankApplied = true;
            RankBefore = PlayerProfile.ApplyMatchRank(Score);
            RankAfter = PlayerProfile.RankPoints;
        }
    }
}
