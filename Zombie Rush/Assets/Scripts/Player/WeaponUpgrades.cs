using System;
using System.Collections.Generic;
using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Player
{
    /// This player's gun upgrades for the current match, bought with scrap at the base workbench (EconomyConfig).
    /// Each gun has its own damage, magazine and reload levels. Sits on the player next to PlayerCurrency;
    /// the guns read their numbers through it (WeaponBase).
    public class WeaponUpgrades : MonoBehaviour
    {
        public static WeaponUpgrades Local { get; private set; }

        /// Raised after any level changes (HUD ammo panel, workbench rows).
        public event Action Changed;

        readonly Dictionary<WeaponData, int[]> levels = new Dictionary<WeaponData, int[]>();
        static readonly int StatCount = Enum.GetValues(typeof(UpgradeStat)).Length;

        static EconomyConfig Config => EconomyConfig.Current;

        void Awake()
        {
            var weapons = GetComponent<PlayerWeaponController>();
            if (weapons == null || !weapons.remote) Local = this;
        }

        void OnDestroy() { if (Local == this) Local = null; }

        public int Level(WeaponData gun, UpgradeStat stat) =>
            gun != null && levels.TryGetValue(gun, out var l) ? l[(int)stat] : 0;

        public bool IsMaxed(WeaponData gun, UpgradeStat stat) => Level(gun, stat) >= Config.Track(stat).maxLevel;

        /// Scrap for this gun's next level in `stat`, or -1 when it is maxed.
        public int NextCost(WeaponData gun, UpgradeStat stat) =>
            IsMaxed(gun, stat) ? -1 : Config.Track(stat).CostFor(Level(gun, stat));

        /// Pays for and applies the next level. False when maxed, or not enough scrap.
        public bool TryBuy(WeaponData gun, UpgradeStat stat)
        {
            if (gun == null || IsMaxed(gun, stat)) return false;
            var wallet = GetComponent<PlayerCurrency>() ?? PlayerCurrency.Instance;
            if (wallet == null || !wallet.TrySpendCoins(NextCost(gun, stat))) return false;
            if (!levels.TryGetValue(gun, out var l)) levels[gun] = l = new int[StatCount];
            l[(int)stat]++;
            Changed?.Invoke();
            return true;
        }

        /// Damage multiplier for this gun.
        public float DamageScale(WeaponData gun) => 1f + Level(gun, UpgradeStat.Damage) * Config.damage.bonusPerLevel;

        /// Magazine size for this gun (rounded up, never below the base size).
        public int MagazineSize(WeaponData gun) =>
            gun == null ? 0 : Mathf.CeilToInt(gun.magazineSize * (1f + Level(gun, UpgradeStat.Magazine) * Config.magazine.bonusPerLevel));

        /// Reload time for this gun, seconds.
        public float ReloadTime(WeaponData gun) =>
            gun == null ? 0f : gun.reloadTime * Mathf.Max(Config.minReloadScale, 1f - Level(gun, UpgradeStat.Reload) * Config.reload.bonusPerLevel);
    }
}
