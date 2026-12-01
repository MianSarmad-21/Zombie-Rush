using UnityEngine;

namespace ZombieRush.Data
{
    /// Boss waves (Resources/ZombieRush/Waves/BossWaveConfig): every few waves one giant zombie leads the horde,
    /// with its own bar at the top of the HUD and a big scrap payout.
    [CreateAssetMenu(fileName = "BossWaveConfig", menuName = "Zombie Rush/Boss Wave Config")]
    public class BossWaveConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Waves/BossWaveConfig";

        [Tooltip("A boss comes every this many waves (5 = waves 5, 10, 15...). 0 turns boss waves off.")]
        [Min(0)] public int everyWaves = 5;
        [Tooltip("The zombie the boss is made from (a big, slow type reads best).")]
        public GameObject prefab;
        [Tooltip("Name on the boss bar and the wave banner.")]
        public string bossName = "THE BRUTE";
        [Tooltip("Banner subtitle when a boss wave starts.")]
        public string announceSubtitle = "A GIANT IS LEADING THE HORDE";

        [Header("How strong")]
        [Tooltip("Size of the boss compared to its normal zombie.")]
        [Min(1f)] public float scale = 1.55f;
        [Tooltip("Health compared to a normal zombie of its type on the same wave.")]
        [Min(1f)] public float healthMultiplier = 9f;
        [Tooltip("Extra health per boss already beaten this match (0.25 = each boss 25% tougher than the last).")]
        [Min(0f)] public float healthGrowthPerBoss = 0.35f;
        [Tooltip("Damage compared to a normal zombie of its type on the same wave.")]
        [Min(0.1f)] public float damageMultiplier = 1.6f;
        [Tooltip("Speed compared to a normal zombie of its type on the same wave.")]
        [Min(0.1f)] public float speedMultiplier = 0.9f;
        [Tooltip("Scrap it drops compared to its normal type.")]
        [Min(1f)] public float coinMultiplier = 12f;

        [Header("Its horde")]
        [Tooltip("Share of the wave's normal zombie count that still comes with the boss (the boss makes up the rest).")]
        [Range(0f, 1f)] public float hordeShare = 0.6f;

        public bool IsBossWave(int wave) => everyWaves > 0 && wave > 0 && wave % everyWaves == 0;

        static BossWaveConfig current;
        public static BossWaveConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<BossWaveConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<BossWaveConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
