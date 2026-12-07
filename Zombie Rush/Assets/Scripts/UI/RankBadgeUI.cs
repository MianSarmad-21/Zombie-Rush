using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The player's own rank (RankConfig, from the best run score): a shield badge in the tier's colour and its name.
    /// Hand-built where it shows (lobby profile banner, profile window); refreshes when the profile changes.
    public class RankBadgeUI : MonoBehaviour
    {
        public Image badge;
        public Text label;
        [Tooltip("Text around the rank name: {0} the rank.")]
        public string format = "{0}";
        [Tooltip("Optional second line, e.g. the best score: {0} the best score.")]
        public Text detail;
        public string detailFormat = "BEST {0:N0}";

        void OnEnable() { PlayerProfile.Changed += Refresh; Refresh(); }
        void OnDisable() => PlayerProfile.Changed -= Refresh;

        public void Refresh()
        {
            var cfg = RankConfig.Current;
            var tier = cfg.TierFor(PlayerProfile.HighScore);
            cfg.ApplyBadge(badge, tier);
            if (label != null) { label.text = string.Format(format, tier.name); label.color = Color.Lerp(tier.color, Color.white, 0.35f); }
            if (detail != null) detail.text = string.Format(detailFormat, PlayerProfile.HighScore);
        }
    }
}
