using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// The three things a gun can be upgraded in at the base workbench.
    /// Damage, Magazine and Reload are per gun; Health and Scavenger are for the player (every gun).
    public enum UpgradeStat { Damage, Magazine, Reload, Health, Scavenger }

    /// One upgrade line on the workbench (damage, magazine or reload): its levels, prices and how much each level adds.
    [Serializable]
    public class UpgradeTrack
    {
        [Tooltip("Name on the workbench row.")]
        public string label = "DAMAGE";
        [Tooltip("Levels a gun can be raised to in this line.")]
        [Min(1)] public int maxLevel = 5;
        [Tooltip("Scrap for the first level.")]
        [Min(0)] public int baseCost = 100;
        [Tooltip("Extra scrap for each level after the first.")]
        [Min(0)] public int costPerLevel = 80;
        [Tooltip("What each level adds: +share of damage or magazine size, or -share of reload time (0.15 = 15%).")]
        [Range(0f, 1f)] public float bonusPerLevel = 0.15f;

        /// Scrap to go from `level` to level + 1.
        public int CostFor(int level) => baseCost + costPerLevel * Mathf.Max(0, level);
    }

    /// What scrap buys during a match (Resources/ZombieRush/Economy/EconomyConfig): the turret and the gun upgrades
    /// at the base workbench. Upgrades last for the match only.
    [CreateAssetMenu(fileName = "EconomyConfig", menuName = "Zombie Rush/Economy Config")]
    public class EconomyConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Economy/EconomyConfig";

        [Header("Turret")]
        [Tooltip("Scrap to unlock the turret for the rest of the match (an owned store purchase skips this).")]
        [Min(0)] public int turretCost = 250;
        [Tooltip("Scales the scrap every zombie drops (its own min-max range on the zombie prefab). 1 = as set on the prefab.")]
        [Min(0f)] public float scrapMultiplier = 1f;

        [Header("Gun upgrades (workbench)")]
        public UpgradeTrack damage = new UpgradeTrack { label = "DAMAGE", maxLevel = 4, baseCost = 95, costPerLevel = 90, bonusPerLevel = 0.25f };
        public UpgradeTrack magazine = new UpgradeTrack { label = "MAGAZINE", maxLevel = 3, baseCost = 70, costPerLevel = 65, bonusPerLevel = 0.35f };
        public UpgradeTrack reload = new UpgradeTrack { label = "RELOAD SPEED", maxLevel = 3, baseCost = 65, costPerLevel = 55, bonusPerLevel = 0.18f };
        [Tooltip("Notice on a bought upgrade: {0} gun, {1} upgrade, {2} its total effect, {3} level, {4} top level.")]
        public string boughtText = "{0} {1} {2}  ·  LEVEL {3}/{4}";
        [Tooltip("Short names on the weapon plate's upgrade line, in UpgradeStat order (damage, magazine, reload).")]
        public string[] shortNames = { "DMG", "MAG", "RLD", "HP", "SCRAP" };

        /// The total effect of `level` levels in `stat`, as shown ("+50%", "-36%").
        public string EffectText(UpgradeStat stat, int level)
        {
            int pct = Mathf.RoundToInt(Track(stat).bonusPerLevel * level * 100f);
            return (stat == UpgradeStat.Reload ? "-" : "+") + pct + "%";
        }

        [Tooltip("Shortest reload, as a share of the gun's base reload time.")]
        [Range(0.1f, 1f)] public float minReloadScale = 0.4f;
        [Tooltip("The player's max health, +share per level (for the whole match, every gun).")]
        public UpgradeTrack health = new UpgradeTrack { label = "MAX HEALTH", maxLevel = 3, baseCost = 80, costPerLevel = 70, bonusPerLevel = 0.2f };
        [Tooltip("Scrap from kills, +share per level (for the whole match).")]
        public UpgradeTrack scavenger = new UpgradeTrack { label = "SCAVENGER", maxLevel = 3, baseCost = 65, costPerLevel = 55, bonusPerLevel = 0.25f };

        [Header("Workbench panel: gun stat bars (a full bar is this much)")]
        [Tooltip("Damage of one shot (all of a shotgun's pellets; the bar follows its square root), reload time at its fastest " +
                 "and slowest (seconds; a faster reload fills more of its bar), rounds per second, magazine size.")]
        public float barDamage = 240f;
        public float barReloadFastest = 0.6f, barReloadSlowest = 5f;
        public float barFireRate = 10f;
        public int barMagazine = 45;

        [Header("Upgrade ready (HUD badge and notice)")]
        [Tooltip("Notice when the player first has the scrap for an upgrade (and again after each one they buy): title, subtitle.")]
        public string readyTitle = "UPGRADE READY";
        public string readySubtitle = "SPEND YOUR SCRAP AT THE WORKBENCH IN THE BASE";
        [Tooltip("Least seconds between two of those notices.")]
        [Min(0f)] public float readyNoticeGap = 45f;

        /// A line for the player, not for one gun.
        public static bool IsPlayerStat(UpgradeStat stat) => stat == UpgradeStat.Health || stat == UpgradeStat.Scavenger;

        [Header("Match rewards (lasting coins, paid when a match ends: Core.MatchRewards)")]
        [Tooltip("Coins for every wave the match cleared.")]
        [Min(0)] public int coinsPerWave = 20;
        [Tooltip("Extra coins per wave, times the wave's number (wave 5 pays coinsPerWave + 5 x this).")]
        [Min(0)] public int coinsPerWaveNumber = 5;
        [Tooltip("Coins for each zombie this player killed.")]
        [Min(0)] public int coinsPerKill = 2;
        [Tooltip("Extra coins for each of those kills that was a headshot.")]
        [Min(0)] public int coinsPerHeadshot = 1;

        [Header("Zombie ammo drops")]
        [Tooltip("Chance a killed zombie leaves an ammo pack (for a gun the killer carries).")]
        [Range(0f, 1f)] public float ammoDropChance = 0.17f;   // with the 6-kill guarantee: about 1 kill in 4
        [Tooltip("A pack is certain after this many kills in a row dropped none (0 = no guarantee).")]
        [Min(0)] public int ammoDropGuaranteeAfter = 6;
        [Tooltip("Bosses and elites always drop a pack.")]
        public bool bigZombiesAlwaysDropAmmo = true;

        public UpgradeTrack Track(UpgradeStat stat) =>
            stat == UpgradeStat.Damage ? damage : stat == UpgradeStat.Magazine ? magazine : stat == UpgradeStat.Reload ? reload
          : stat == UpgradeStat.Health ? health : scavenger;

        static EconomyConfig current;
        public static EconomyConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<EconomyConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<EconomyConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
