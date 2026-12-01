using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// Score, XP and the player profile (Resources/ZombieRush/Progress/ProgressConfig).
    [CreateAssetMenu(fileName = "ProgressConfig", menuName = "Zombie Rush/Progress Config")]
    public class ProgressConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Progress/ProgressConfig";

        [Serializable]
        public struct ZombiePoints
        {
            [Tooltip("ZombieConfigData.zombieName, as shown in the kill feed.")]
            public string zombieName;
            public int points;
        }

        [Header("Score in a run")]
        [Tooltip("Points for a kill when the zombie type has no entry below.")]
        public int pointsPerKill = 50;
        [Tooltip("Points per kill for particular zombie types.")]
        public ZombiePoints[] zombiePoints = Array.Empty<ZombiePoints>();
        [Tooltip("Extra points when the killing shot hit the head.")]
        public int headshotBonus = 25;
        [Tooltip("Points for clearing a wave, multiplied by the wave number.")]
        public int waveClearPointsPerWave = 100;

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

        [Header("Profile")]
        [Tooltip("Name shown until the player types their own.")]
        public string defaultName = "SURVIVOR";
        [Tooltip("Longest name the player can type.")]
        public int maxNameLength = 16;
        [Tooltip("Portraits the player can pick in Edit Profile.")]
        public Sprite[] avatars = Array.Empty<Sprite>();

        public int PointsFor(string zombieName)
        {
            foreach (var z in zombiePoints)
                if (string.Equals(z.zombieName, zombieName, StringComparison.OrdinalIgnoreCase)) return z.points;
            return pointsPerKill;
        }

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
