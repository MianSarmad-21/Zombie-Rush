using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Player
{
    /// This player's upgrades for the current match, bought with scrap at the base workbench (EconomyConfig).
    /// Each gun has its own damage, magazine and reload levels; max health and scavenger are for the player.
    /// Sits on the player next to PlayerCurrency; the guns, health and scrap read their numbers through it.
    public class WeaponUpgrades : MonoBehaviour
    {
        public static WeaponUpgrades Local { get; private set; }

        /// Raised after any level changes (HUD ammo panel, workbench rows).
        public event Action Changed;

        readonly Dictionary<WeaponData, int[]> levels = new Dictionary<WeaponData, int[]>();
        readonly int[] playerLevels = new int[Enum.GetValues(typeof(UpgradeStat)).Length];   // the player-wide lines
        static readonly int StatCount = Enum.GetValues(typeof(UpgradeStat)).Length;

        static EconomyConfig Config => EconomyConfig.Current;

        void Awake()
        {
            var weapons = GetComponent<PlayerWeaponController>();
            if (weapons == null || !weapons.remote) Local = this;
        }

        void OnDestroy() { if (Local == this) Local = null; }

        public int Level(WeaponData gun, UpgradeStat stat) =>
            EconomyConfig.IsPlayerStat(stat) ? playerLevels[(int)stat]
          : gun != null && levels.TryGetValue(gun, out var l) ? l[(int)stat] : 0;

        public bool IsMaxed(WeaponData gun, UpgradeStat stat) => Level(gun, stat) >= Config.Track(stat).maxLevel;

        /// Scrap for this gun's next level in `stat`, or -1 when it is maxed.
        public int NextCost(WeaponData gun, UpgradeStat stat) =>
            IsMaxed(gun, stat) ? -1 : Config.Track(stat).CostFor(Level(gun, stat));

        /// Pays for and applies the next level. False when maxed, or not enough scrap.
        public bool TryBuy(WeaponData gun, UpgradeStat stat)
        {
            bool player = EconomyConfig.IsPlayerStat(stat);
            if ((gun == null && !player) || IsMaxed(gun, stat)) return false;
            var wallet = GetComponent<PlayerCurrency>() ?? PlayerCurrency.Instance;
            if (wallet == null || !wallet.TrySpendCoins(NextCost(gun, stat))) return false;
            if (player) playerLevels[(int)stat]++;
            else
            {
                if (!levels.TryGetValue(gun, out var l)) levels[gun] = l = new int[StatCount];
                l[(int)stat]++;
            }
            if (stat == UpgradeStat.Health) { var ph = GetComponent<PlayerHealth>(); if (ph != null) ph.RefreshMaxHealth(); }
            Changed?.Invoke();
            return true;
        }

        /// The player's max health multiplier (MAX HEALTH line).
        public float HealthScale => (1f + playerLevels[(int)UpgradeStat.Health] * Config.health.bonusPerLevel) * ZombieRush.Core.Boosters.Health;

        /// Scrap-from-kills multiplier (SCAVENGER line).
        public float ScrapScale => (1f + playerLevels[(int)UpgradeStat.Scavenger] * Config.scavenger.bonusPerLevel) * ZombieRush.Core.Boosters.Scrap;

        /// Damage multiplier for this gun.
        public float DamageScale(WeaponData gun) => (1f + Level(gun, UpgradeStat.Damage) * Config.damage.bonusPerLevel) * ZombieRush.Core.Boosters.Damage;

        /// Magazine size for this gun (rounded up, never below the base size).
        public int MagazineSize(WeaponData gun) =>
            gun == null ? 0 : Mathf.CeilToInt(gun.magazineSize * (1f + Level(gun, UpgradeStat.Magazine) * Config.magazine.bonusPerLevel) * ZombieRush.Core.Boosters.Magazine);

        /// Reload time for this gun, seconds.
        public float ReloadTime(WeaponData gun) =>
            gun == null ? 0f : gun.reloadTime * Mathf.Max(Config.minReloadScale, 1f - Level(gun, UpgradeStat.Reload) * Config.reload.bonusPerLevel) * ZombieRush.Core.Boosters.Reload;
    }
}
