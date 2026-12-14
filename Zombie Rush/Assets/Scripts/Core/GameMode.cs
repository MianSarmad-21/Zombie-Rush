using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    public enum MatchType { Solo, Squad }

    /// Picked in the lobby (CHOOSE DIFFICULTY). Stored as an int: append only.
    public enum DifficultyLevel { Easy, Medium, Hard }

    /// The mode picked on the main menu. Lives for the session, so the gameplay scene knows how it was started.
    /// Squads are hidden in the lobby until the third-person animations are ready (the code stays).
    public static class GameMode
    {
        public const int SquadSize = 4;
        const string KeyLevel = "zr.difficulty";

        public static MatchType Mode { get; set; } = MatchType.Solo;

        /// The difficulty of the next match; the last choice is remembered between sessions.
        public static DifficultyLevel Level
        {
            get => (DifficultyLevel)Mathf.Clamp(PlayerPrefs.GetInt(KeyLevel, (int)DifficultyLevel.Medium), 0, 2);
            set { PlayerPrefs.SetInt(KeyLevel, (int)value); PlayerPrefs.Save(); }
        }
    }

    /// How hard a match is: the chosen difficulty (Resources/ZombieRush/DifficultyConfig) times the squad scaling.
    /// A squad's fight stays as tense as a solo run without multiplying it by 4: more zombies and tougher zombies
    /// per extra player, but each player's share of the horde shrinks as the squad grows (teammates cover each other).
    public static class Difficulty
    {
        // Extra zombies per wave for each player after the first (0.6 = +60%).
        public const float ExtraZombiesPerPlayer = 0.6f;
        // Extra zombie health for each player after the first (0.2 = +20%).
        public const float ExtraHealthPerPlayer = 0.2f;
        // Spawning speeds up by this much per extra player so big hordes still arrive on time.
        public const float FasterSpawnsPerPlayer = 0.25f;

        static DifficultyConfig.Level Current
        {
            get
            {
                var cfg = DifficultyConfig.Load();
                int i = (int)GameMode.Level;
                return cfg != null && cfg.levels != null && i < cfg.levels.Length && cfg.levels[i] != null ? cfg.levels[i] : null;
            }
        }

        /// Solo 1.0x, duo 1.6x, trio 2.2x, squad of four 2.8x, times the difficulty.
        public static float ZombieCountMultiplier(int players) => (1f + ExtraZombiesPerPlayer * Extra(players)) * (Current?.zombieCount ?? 1f);

        /// Solo 1.0x ... squad of four 1.6x, times the difficulty.
        public static float HealthMultiplier(int players) => (1f + ExtraHealthPerPlayer * Extra(players)) * (Current?.zombieHealth ?? 1f);

        /// Solo 1.0x ... squad of four 0.57x time between spawns, times the difficulty.
        public static float SpawnIntervalMultiplier(int players) => (Current?.spawnInterval ?? 1f) / (1f + FasterSpawnsPerPlayer * Extra(players));

        /// Damage zombies deal.
        public static float DamageMultiplier => Current?.zombieDamage ?? 1f;
        /// Scrap from kills.
        public static float ScrapMultiplier => Current?.scrap ?? 1f;
        /// Match score.
        public static float ScoreMultiplier => Current?.score ?? 1f;

        static int Extra(int players) => Mathf.Max(0, players - 1);
    }
}
