using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.Player;

namespace ZombieRush.UI
{
    /// One upgrade card on the workbench panel (hand-built): the line's name, a pip per level (bought ones lit),
    /// what it gives now and after the next level, and a buy button with the price. While the player can pay, the
    /// card's glow pulses. WorkbenchUI fills it. Every field but `stat` is optional.
    public class UpgradeRowUI : MonoBehaviour
    {
        public UpgradeStat stat;
        public Text label;
        public Text levelText;
        public Text effectText;
        public Text costText;
        public Button buyButton;
        [Tooltip("One image per level, in order; the first `level` are lit. Pips past the line's top level are hidden.")]
        public Image[] pips;
        [Tooltip("Pip colours: bought, the next one (the one the button buys), and not bought yet.")]
        public Color pipOn = new Color(0.94f, 0.78f, 0.37f), pipNext = new Color(0.94f, 0.78f, 0.37f, 0.45f), pipOff = new Color(1f, 1f, 1f, 0.12f);
        [Tooltip("Pulses while the player can pay for the next level.")]
        public Graphic readyGlow;
        [Tooltip("Glow alpha at the bottom and the top of a pulse, and pulses per second.")]
        public Vector2 glowRange = new Vector2(0.25f, 0.9f);
        public float glowSpeed = 1.2f;
        [Tooltip("Level text; {0} = level, {1} = top level.")]
        public string levelFormat = "LV {0}/{1}";
        [Tooltip("Effect text: {0} = the bonus now, {1} = after the next level (\"+25%\", reload \"-18% TIME\").")]
        public string effectFormat = "{0}  >  <color=#F0C75E>{1}</color>";
        [Tooltip("Effect text before the first level; {1} = what the first level gives.")]
        public string firstFormat = "NEXT  <color=#F0C75E>{1}</color>";
        [Tooltip("Effect text once the line is maxed; {0} = the bonus.")]
        public string maxedFormat = "{0}  ·  MAXED";
        [Tooltip("After a reload bonus: it shortens the reload time.")]
        public string reloadSuffix = " TIME";
        [Tooltip("Buy button text; {0} = price in scrap.")]
        public string costFormat = "{0}";
        [Tooltip("Buy button text when the line is maxed.")]
        public string maxText = "MAX";
        [Tooltip("Price colour when the player can pay, and when they cannot.")]
        public Color payColor = Color.white, needColor = new Color(1f, 0.35f, 0.3f);

        WorkbenchUI owner;
        bool ready;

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
            bool maxed = cost < 0;
            bool afford = !maxed && coins >= cost;

            if (label != null) label.text = track.label;
            if (levelText != null) levelText.text = string.Format(levelFormat, level, track.maxLevel);
            if (effectText != null)
            {
                bool reload = stat == UpgradeStat.Reload;
                string Show(int pct) => (reload ? "-" : "+") + pct + "%" + (reload ? reloadSuffix : "");
                string now = Show(Percent(cfg, track, level)), next = Show(Percent(cfg, track, level + 1));
                effectText.text = maxed ? string.Format(maxedFormat, now)
                                : string.Format(level == 0 ? firstFormat : effectFormat, now, next);
            }
            if (pips != null)
                for (int i = 0; i < pips.Length; i++)
                {
                    if (pips[i] == null) continue;
                    pips[i].gameObject.SetActive(i < track.maxLevel);
                    pips[i].color = i < level ? pipOn : i == level ? pipNext : pipOff;
                }
            if (costText != null)
            {
                costText.text = maxed ? maxText : string.Format(costFormat, cost);
                costText.color = maxed || afford ? payColor : needColor;
            }
            if (buyButton != null) buyButton.interactable = afford;
            ready = afford;
            if (readyGlow != null) { readyGlow.enabled = ready; Pulse(); }
        }

        /// The line's total effect at `level`, in percent (reload: how much shorter, never past the shortest reload).
        int Percent(EconomyConfig cfg, UpgradeTrack track, int level)
        {
            level = Mathf.Clamp(level, 0, track.maxLevel);
            if (stat == UpgradeStat.Reload) return Mathf.RoundToInt((1f - Mathf.Max(cfg.minReloadScale, 1f - level * track.bonusPerLevel)) * 100f);
            return Mathf.RoundToInt(level * track.bonusPerLevel * 100f);
        }

        void Update() { if (ready && readyGlow != null) Pulse(); }

        void Pulse()
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * glowSpeed * Mathf.PI * 2f);
            var c = readyGlow.color; c.a = Mathf.Lerp(glowRange.x, glowRange.y, k); readyGlow.color = c;
        }
    }
}
