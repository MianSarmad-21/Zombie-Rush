using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The upgrade line on the weapon plate (hand-built text on HUD/Weapon): the gun in hand's workbench upgrades,
    /// "DMG +50%  MAG +35%", empty while it has none. Updates when the gun changes or an upgrade is bought.
    public class WeaponUpgradeBadgeUI : MonoBehaviour
    {
        public Text label;
        [Tooltip("Space between the upgrades on the line.")]
        public string separator = "   ";

        ZombieRush.Player.PlayerWeaponController weapons;
        ZombieRush.Player.WeaponUpgrades upgrades;
        int shownIndex = -2;
        bool dirty = true;

        void OnDisable() { if (upgrades != null) upgrades.Changed -= MarkDirty; upgrades = null; }

        void MarkDirty() => dirty = true;

        void Update()
        {
            if (label == null) return;
            if (weapons == null)
            {
                var ph = ZombieRush.Player.PlayerHealth.Instance;
                weapons = ph != null ? ph.GetComponent<ZombieRush.Player.PlayerWeaponController>() : null;
                if (weapons == null) return;
            }
            var up = ZombieRush.Player.WeaponUpgrades.Local;
            if (up != upgrades)
            {
                if (upgrades != null) upgrades.Changed -= MarkDirty;
                upgrades = up;
                if (upgrades != null) upgrades.Changed += MarkDirty;
                dirty = true;
            }
            if (weapons.CurrentIndex != shownIndex) { shownIndex = weapons.CurrentIndex; dirty = true; }
            if (!dirty) return;
            dirty = false;
            var gun = weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            var eco = EconomyConfig.Current;
            var sb = new System.Text.StringBuilder();
            if (gun != null && upgrades != null)
                foreach (UpgradeStat stat in System.Enum.GetValues(typeof(UpgradeStat)))
                {
                    if (EconomyConfig.IsPlayerStat(stat)) continue;   // the plate shows this gun's lines
                    int level = upgrades.Level(gun, stat);
                    if (level <= 0) continue;
                    if (sb.Length > 0) sb.Append(separator);
                    string name = (int)stat < eco.shortNames.Length ? eco.shortNames[(int)stat] : stat.ToString();
                    sb.Append(name).Append(' ').Append(eco.EffectText(stat, level));
                }
            label.text = sb.ToString();
        }
    }
}
