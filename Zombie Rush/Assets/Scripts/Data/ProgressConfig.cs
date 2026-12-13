using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// Score, XP and the player profile (Resources/ZombieRush/Progress/ProgressConfig).
    [CreateAssetMenu(fileName = "ProgressConfig", menuName = "Zombie Rush/Progress Config")]
    public class ProgressConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Progress/ProgressConfig";

        [Header("Score (added up on the results screen)")]
        [Tooltip("Points for each wave cleared.")]
        public int scorePerWave = 4;
        [Tooltip("Kills for one point (8 = a point for every 8 kills).")]
        [Min(1)] public int killsPerPoint = 8;
        [Tooltip("Headshots for one point.")]
        [Min(1)] public int headshotsPerPoint = 8;

        public int WavePoints(int wavesCleared) => wavesCleared * scorePerWave;
        public int KillPoints(int kills) => kills / Mathf.Max(1, killsPerPoint);
        public int HeadshotPoints(int headshots) => headshots / Mathf.Max(1, headshotsPerPoint);

        /// A run's score: waves cleared, kills and headshots (a 5-star run, wave 12, comes to about 80).
        public int ScoreFor(int wavesCleared, int kills, int headshots) =>
            WavePoints(wavesCleared) + KillPoints(kills) + HeadshotPoints(headshots);

        [Header("XP and level")]
        [Tooltip("XP for each kill.")]
        public int xpPerKill = 10;
        [Tooltip("Extra XP when the killing shot hit the head.")]
        public int xpPerHeadshot = 5;
        [Tooltip("XP for clearing a wave, multiplied by the wave number.")]
        public int xpPerWavePerWave = 20;
        [Tooltip("XP needed to go from level 1 to level 2.")]
        public int firstLevelXp = 500;
        [Tooltip("Each level needs this much more XP than the one before.")]
        public int levelXpGrowth = 250;
        [Tooltip("Highest level a player can reach.")]
        public int maxLevel = 99;

        [Serializable]
        public struct LevelReward
        {
            [Tooltip("Player level that gives this reward.")]
            public int level;
            [Tooltip("Coins paid into the wallet on reaching the level.")]
            public int coins;
        }

        [Header("Level rewards")]
        [Tooltip("Coins for reaching a level; levels not listed pay coinsPerLevel. (Guns open by wave: UnlockConfig.)")]
        public LevelReward[] levelRewards = Array.Empty<LevelReward>();
        [Tooltip("Coins for reaching a level that has no entry above.")]
        public int coinsPerLevel = 50;
        [Tooltip("Notice on a level up: {0} is the new level.")]
        public string levelUpText = "LEVEL {0} REACHED";
        [Tooltip("Added to the level-up notice for coins: {0} is the amount.")]
        public string coinsText = "+{0} COINS";

        /// Coins for reaching `level`.
        public int CoinsFor(int level)
        {
            bool listed = false; int coins = 0;
            foreach (var r in levelRewards) if (r.level == level) { listed = true; coins += r.coins; }
            return listed ? coins : coinsPerLevel;
        }

        [Header("Profile")]
        [Tooltip("Name shown until the player types their own.")]
        public string defaultName = "SURVIVOR";
        [Tooltip("Longest name the player can type.")]
        public int maxNameLength = 16;
        [Tooltip("Portraits the player can pick in Edit Profile.")]
        public Sprite[] avatars = Array.Empty<Sprite>();

        [Header("Edit Profile beside the profile window")]
        [Tooltip("Edit Profile window height, as a share of the screen height, when it opens beside the profile window.")]
        [Range(0.3f, 1f)] public float editorBesideHeight = 0.6f;
        [Tooltip("Edit Profile takes the profile window's height, so both frames, both headers and the close button line up (editorBesideHeight is then ignored).")]
        public bool editorBesideMatchHeight = true;
        [Tooltip("Gap between the profile window and Edit Profile, as a share of the screen width.")]
        [Range(0f, 0.1f)] public float editorBesideGap = 0.015f;
        [Tooltip("The two windows together never get wider than this share of the screen width (Edit Profile shrinks to fit).")]
        [Range(0.5f, 1f)] public float editorBesideMaxWidth = 0.94f;
        [Tooltip("Darkness of the backdrop behind Edit Profile when it opens beside the profile window (0 = clear, the profile stays bright).")]
        [Range(0f, 1f)] public float editorBesideDim = 0f;

        /// XP needed to go from `level` to level + 1.
        public int XpForLevel(int level) => firstLevelXp + levelXpGrowth * Mathf.Max(0, level - 1);

        static ProgressConfig current;
        public static ProgressConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<ProgressConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<ProgressConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
