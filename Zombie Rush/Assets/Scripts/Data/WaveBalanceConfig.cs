using UnityEngine;

namespace ZombieRush.Data
{
    /// How the fight grows wave by wave, for both sides. Every value is "per wave after the first",
    /// so wave 1 always plays with the base numbers (zombie configs, PlayerHealth.maxHealth, WeaponData.damage).
    ///
    /// The balance: zombies get tougher faster than the player's guns get stronger, so each wave takes
    /// longer to clear (plus WaveManager adds more zombies each wave). Zombie hits grow slower than the
    /// player's health, so a late-wave zombie still needs about as many hits to kill as an early one:
    /// the pressure comes from numbers and toughness, never from being one-shot.
    [CreateAssetMenu(fileName = "WaveBalanceConfig", menuName = "Zombie Rush/Wave Balance Config")]
    public class WaveBalanceConfig : ScriptableObject
    {
        [Header("Zombies")]
        [Tooltip("Extra zombie health per wave (0.12 = +12% of base each wave).")]
        public float zombieHealthPerWave = 0.12f;
        [Tooltip("Most zombie health can grow to (times base).")]
        public float zombieHealthMax = 4f;
        [Tooltip("Extra zombie hit damage per wave.")]
        public float zombieDamagePerWave = 0.06f;
        [Tooltip("Most zombie hit damage can grow to (times base).")]
        public float zombieDamageMax = 2.2f;
        [Tooltip("Extra zombie walk/run speed per wave.")]
        public float zombieSpeedPerWave = 0.03f;
        [Tooltip("Most zombie speed can grow to (times base).")]
        public float zombieSpeedMax = 1.3f;

        [Header("Opening waves (a gentler start)")]
        [Tooltip("Waves eased in; from the wave after these, everything plays at full strength.")]
        [Min(0)] public int openingWaves = 2;
        [Tooltip("Zombie speed share on wave 1; it eases up to full over the opening waves.")]
        [Range(0.3f, 1f)] public float openingSpeedScale = 0.95f;
        [Tooltip("On wave 1 zombies surface this far from the player (min, max metres), easing to the normal ring over the opening waves.")]
        public Vector2 openingSpawnDistance = new Vector2(14f, 20f);

        [Header("Crowd attacks")]
        [Tooltip("Zombies that may swing at one player at the same moment on wave 1; the rest crowd round and wait their turn.")]
        public int attackersBase = 2;
        [Tooltip("One more attacker allowed every this many waves.")]
        public int wavesPerExtraAttacker = 4;
        [Tooltip("Most zombies that may swing at one player at once.")]
        public int attackersMax = 4;

        [Header("Crowd size")]
        [Tooltip("Most zombies alive at once with one player. The wave keeps its full size: the rest wait to spawn until some die. 0 = no limit.")]
        [Min(0)] public int maxAliveBase = 30;
        [Tooltip("Extra zombies allowed alive at once for each player after the first.")]
        [Min(0)] public int maxAlivePerExtraPlayer = 6;

        [Header("Player")]
        [Tooltip("Extra max health per wave (health points). The new health is added to the player's current health.")]
        public float playerHealthPerWave = 6f;
        [Tooltip("Most max health the player can reach.")]
        public float playerHealthMax = 200f;
        [Tooltip("Share of max health given back at each wave start (0.35 = 35%; 1 = full heal). Revives are always full.")]
        [Range(0f, 1f)] public float waveStartHeal = 0.35f;
        [Tooltip("Extra gun damage per wave.")]
        public float playerDamagePerWave = 0.05f;
        [Tooltip("Most gun damage can grow to (times WeaponData.damage).")]
        public float playerDamageMax = 1.6f;

        static float Grow(int wave, float perWave, float max) => Mathf.Min(max, 1f + Mathf.Max(0, wave - 1) * perWave);

        public float ZombieHealth(int wave) => Grow(wave, zombieHealthPerWave, zombieHealthMax);
        public float ZombieDamage(int wave) => Grow(wave, zombieDamagePerWave, zombieDamageMax);
        public float ZombieSpeed(int wave) => Grow(wave, zombieSpeedPerWave, zombieSpeedMax) * Mathf.Lerp(openingSpeedScale, 1f, Opening01(wave));

        /// 0 on wave 1, 1 once the opening waves are over.
        public float Opening01(int wave) => openingWaves <= 0 ? 1f : Mathf.Clamp01((wave - 1) / (float)openingWaves);
        public float PlayerDamage(int wave) => Grow(wave, playerDamagePerWave, playerDamageMax);
        public int MaxAttackers(int wave) =>
            Mathf.Clamp(attackersBase + Mathf.Max(0, wave - 1) / Mathf.Max(1, wavesPerExtraAttacker), 1, Mathf.Max(1, attackersMax));
        /// Most zombies alive at once for this many players (int.MaxValue when unlimited).
        public int MaxAlive(int players) =>
            maxAliveBase <= 0 ? int.MaxValue : maxAliveBase + Mathf.Max(0, players - 1) * maxAlivePerExtraPlayer;
        public float PlayerMaxHealth(float baseHealth, int wave) =>
            Mathf.Min(Mathf.Max(baseHealth, playerHealthMax), baseHealth + Mathf.Max(0, wave - 1) * playerHealthPerWave);

        static WaveBalanceConfig defaults;

        /// Fallback when no asset is assigned, so gameplay code never needs its own copy of these numbers.
        public static WaveBalanceConfig Defaults
        {
            get
            {
                if (defaults == null)
                {
                    defaults = CreateInstance<WaveBalanceConfig>();
                    defaults.hideFlags = HideFlags.HideAndDontSave;
                }
                return defaults;
            }
        }
    }
}
