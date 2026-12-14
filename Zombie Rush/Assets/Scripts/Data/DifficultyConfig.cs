using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// The three difficulties picked in the lobby (EASY, MEDIUM, HARD) and what each changes. Read by
    /// Core/Difficulty. Asset: Resources/ZombieRush/DifficultyConfig.
    [CreateAssetMenu(menuName = "Zombie Rush/Difficulty Config", fileName = "DifficultyConfig")]
    public class DifficultyConfig : ScriptableObject
    {
        [Serializable]
        public class Level
        {
            public string label = "MEDIUM";
            [Tooltip("Card text under the name.")]
            [TextArea] public string description = "";
            [Tooltip("Zombies per wave (1 = as set on the WaveManager).")]
            public float zombieCount = 1f;
            [Tooltip("Zombie health.")]
            public float zombieHealth = 1f;
            [Tooltip("Damage zombies deal to the player.")]
            public float zombieDamage = 1f;
            [Tooltip("Time between spawns (lower = the horde arrives faster).")]
            public float spawnInterval = 1f;
            [Tooltip("Scrap from kills.")]
            public float scrap = 1f;
            [Tooltip("Match score (and so rank points and the leaderboard): harder pays more.")]
            public float score = 1f;
            [Tooltip("Card accent colour (glow and outline).")]
            public Color accent = Color.white;
        }

        [Tooltip("EASY, MEDIUM, HARD, in that order (matches Core.DifficultyLevel).")]
        public Level[] levels = new Level[3];

        static DifficultyConfig cached;
        public static DifficultyConfig Load()
        {
            if (cached == null) cached = Resources.Load<DifficultyConfig>("ZombieRush/DifficultyConfig");
            return cached;
        }
    }
}
