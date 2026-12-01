using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.Player;

namespace ZombieRush.UI
{
    /// One row on the workbench panel (hand-built): the upgrade line's name, its level, what it does now,
    /// and a buy button with the price of the next level. WorkbenchUI fills it.
    public class UpgradeRowUI : MonoBehaviour
    {
        public UpgradeStat stat;
        public Text label;
        public Text levelText;
        public Text effectText;
        public Text costText;
        public Button buyButton;
        [Tooltip("Level text; {0} = level, {1} = top level.")]
        public string levelFormat = "LV {0}/{1}";
        [Tooltip("Effect text for damage and magazine; {0} = the bonus in percent.")]
        public string bonusFormat = "+{0}%";
        [Tooltip("Effect text for reload; {0} = how much faster in percent.")]
        public string fasterFormat = "-{0}% TIME";
        [Tooltip("Buy button text; {0} = price in scrap.")]
        public string costFormat = "{0}";
        [Tooltip("Buy button text when the line is maxed.")]
        public string maxText = "MAX";
        [Tooltip("Price colour when the player can pay, and when they cannot.")]
        public Color payColor = Color.white, needColor = new Color(1f, 0.35f, 0.3f);

        WorkbenchUI owner;

        public void Bind(WorkbenchUI ui)
        {
            owner = ui;
            if (buyButton != null) buyButton.onClick.AddListener(() => owner.Buy(stat));
        }

        public void Refresh(WeaponData gun, int coins)
        {
            var cfg = EconomyConfig.Current;
            var track = cfg.Track(stat);
            var up = WeaponUpgrades.Local;
            int level = up != null ? up.Level(gun, stat) : 0;
            int cost = up != null ? up.NextCost(gun, stat) : -1;

            if (label != null) label.text = track.label;
            if (levelText != null) levelText.text = string.Format(levelFormat, level, track.maxLevel);
            if (effectText != null)
            {
                int pct = Mathf.RoundToInt(level * track.bonusPerLevel * 100f);
                if (stat == UpgradeStat.Reload) pct = Mathf.RoundToInt((1f - Mathf.Max(cfg.minReloadScale, 1f - level * track.bonusPerLevel)) * 100f);
                effectText.text = stat == UpgradeStat.Reload ? string.Format(fasterFormat, pct) : string.Format(bonusFormat, pct);
            }
            bool maxed = cost < 0;
            bool afford = !maxed && coins >= cost;
            if (costText != null)
            {
                costText.text = maxed ? maxText : string.Format(costFormat, cost);
                costText.color = maxed || afford ? payColor : needColor;
            }
            if (buyButton != null) buyButton.interactable = afford;
        }
    }
}
