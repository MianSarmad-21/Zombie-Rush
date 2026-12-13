using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.Player;
using ZombieRush.Weapons;

namespace ZombieRush.UI
{
    /// What a gun stat bar on the workbench panel shows.
    public enum GunStat { Damage, FireRate, Magazine, Reload }

    /// One stat bar on the workbench panel (hand-built): the gun's stat as a bar, the part its upgrades add in gold,
    /// the part the next level would add as a faint stripe, and the number. Full bar sizes: EconomyConfig "stat bars".
    /// WorkbenchUI fills it.
    public class WeaponStatBarUI : MonoBehaviour
    {
        public GunStat stat;
        public Text label;
        public Text valueText;
        [Tooltip("Filled images (Horizontal): the gun as it came, with its upgrades, and after the next level.")]
        public Image baseFill, upgradedFill, nextFill;
        public string damageLabel = "DAMAGE", fireRateLabel = "FIRE RATE", magazineLabel = "MAGAZINE", reloadLabel = "RELOAD";
        [Tooltip("Number formats: damage per shot, rounds a second, magazine, reload seconds.")]
        public string damageFormat = "{0:0}", fireRateFormat = "{0:0.#}/S", magazineFormat = "{0}", reloadFormat = "{0:0.0}S";

        /// The upgrade line that raises this stat, if any.
        public static bool UpgradedBy(GunStat stat, out UpgradeStat line)
        {
            line = stat == GunStat.Damage ? UpgradeStat.Damage : stat == GunStat.Magazine ? UpgradeStat.Magazine : UpgradeStat.Reload;
            return stat != GunStat.FireRate;
        }

        public void Refresh(WeaponBase gun)
        {
            var data = gun != null ? gun.data : null;
            if (label != null) label.text = stat == GunStat.Damage ? damageLabel : stat == GunStat.FireRate ? fireRateLabel
                                          : stat == GunStat.Magazine ? magazineLabel : reloadLabel;
            if (data == null) { Set(baseFill, 0f); Set(upgradedFill, 0f); Set(nextFill, 0f); if (valueText != null) valueText.text = ""; return; }

            var up = WeaponUpgrades.Local;
            int level = 0, max = 0;
            if (UpgradedBy(stat, out var line))
            {
                level = up != null ? up.Level(data, line) : 0;
                max = EconomyConfig.Current.Track(line).maxLevel;
            }
            float baseValue = Value(gun, 0), now = Value(gun, level), next = level < max ? Value(gun, level + 1) : now;
            Set(baseFill, Bar(baseValue));
            Set(upgradedFill, Bar(now));
            Set(nextFill, Bar(next));
            if (valueText != null) valueText.text = Format(now);
        }

        /// The stat at `level` levels of its upgrade line.
        float Value(WeaponBase gun, int level)
        {
            var cfg = EconomyConfig.Current;
            var data = gun.data;
            switch (stat)
            {
                case GunStat.Damage:
                    int pellets = gun is ShotgunWeapon sg ? Mathf.Max(1, sg.pelletCount) : 1;
                    return data.damage * pellets * (1f + level * cfg.damage.bonusPerLevel);
                case GunStat.FireRate:
                    return data.fireRate;
                case GunStat.Magazine:
                    return Mathf.CeilToInt(data.magazineSize * (1f + level * cfg.magazine.bonusPerLevel));
                default:
                    return data.reloadTime * Mathf.Max(cfg.minReloadScale, 1f - level * cfg.reload.bonusPerLevel);
            }
        }

        /// A value as a share of its full bar (reload: shorter is fuller).
        float Bar(float v)
        {
            var cfg = EconomyConfig.Current;
            switch (stat)
            {
                // damage on a square-root curve: guns differ a lot per shot (a shotgun blast is several pistol
                // shots), and the curve keeps every gun's upgrades visible on the bar
                case GunStat.Damage: return Mathf.Clamp01(Mathf.Sqrt(v / Mathf.Max(1f, cfg.barDamage)));
                case GunStat.FireRate: return Mathf.Clamp01(v / Mathf.Max(0.1f, cfg.barFireRate));
                case GunStat.Magazine: return Mathf.Clamp01(v / Mathf.Max(1, cfg.barMagazine));
                default: return Mathf.Clamp01(Mathf.InverseLerp(cfg.barReloadSlowest, cfg.barReloadFastest, v) * 0.9f + 0.1f);
            }
        }

        string Format(float v) =>
            stat == GunStat.Damage ? string.Format(damageFormat, v) : stat == GunStat.FireRate ? string.Format(fireRateFormat, v)
          : stat == GunStat.Magazine ? string.Format(magazineFormat, Mathf.RoundToInt(v)) : string.Format(reloadFormat, v);

        static void Set(Image img, float fill) { if (img != null) img.fillAmount = fill; }
    }
}
