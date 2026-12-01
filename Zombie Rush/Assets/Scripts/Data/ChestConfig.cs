using UnityEngine;

namespace ZombieRush.Data
{
    /// Loot chests (Resources/ZombieRush/Chests/ChestConfig): when they turn up, how many, and what they cost in scrap.
    [CreateAssetMenu(fileName = "ChestConfig", menuName = "Zombie Rush/Chest Config")]
    public class ChestConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Chests/ChestConfig";

        [Header("When they turn up")]
        [Tooltip("Chests per wave when playing solo.")]
        public int chestsPerWave = 2;
        [Tooltip("Extra chests per wave for each squad member after the first.")]
        public int extraPerPlayer = 1;
        [Tooltip("Each chest appears at a random moment this many seconds after its wave starts (min, max).")]
        public Vector2 spawnWindow = new Vector2(10f, 75f);
        [Tooltip("Waves an unopened chest stays before it sinks away.")]
        public int lifeWaves = 2;
        [Tooltip("Never more unopened chests standing than this (a squad gets more room: + extraPerPlayer per member).")]
        public int maxClosed = 5;

        [Header("Price in scrap")]
        [Tooltip("Scrap to open a chest on wave 1.")]
        public int baseCost = 60;
        [Tooltip("Extra scrap per wave after the first.")]
        public int costPerWave = 15;
        [Tooltip("Highest price.")]
        public int maxCost = 300;
        [Tooltip("Price share in a squad (kills, and so scrap, are split between players).")]
        [Range(0.1f, 1f)] public float squadCostScale = 0.75f;
        [Tooltip("Prices are rounded to this step.")]
        public int roundTo = 5;

        public int CostFor(int wave, bool squad)
        {
            float c = baseCost + costPerWave * Mathf.Max(0, wave - 1);
            if (squad) c *= squadCostScale;
            c = Mathf.Min(c, maxCost);
            int step = Mathf.Max(1, roundTo);
            return Mathf.Max(0, Mathf.RoundToInt(c / step) * step);
        }

        static ChestConfig current;
        public static ChestConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<ChestConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<ChestConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
