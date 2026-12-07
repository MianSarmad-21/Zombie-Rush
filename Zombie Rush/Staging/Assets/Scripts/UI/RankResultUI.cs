using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The rank line on the results screen (hand-built row on the game-over panel): "RANK UP! GOLD I" when this run's
    /// score raised the best score into a higher tier, else the rank and what the next one needs.
    public class RankResultUI : MonoBehaviour
    {
        public Image badge;
        public Text label;
        public Text value;
        [Tooltip("Colour of the line on a rank up.")]
        public Color rankUpColor = new Color(1f, 0.82f, 0.3f);

        int bestAtStart = -1;

        void OnEnable() => GameEvents.OnGameStateChanged += HandleState;
        void OnDisable() => GameEvents.OnGameStateChanged -= HandleState;

        void HandleState(GameState s)
        {
            if (s == GameState.Playing && bestAtStart < 0) bestAtStart = PlayerProfile.HighScore;
            if (s == GameState.GameOver) Show();
        }

        void Show()
        {
            var cfg = RankConfig.Current;
            int before = bestAtStart < 0 ? PlayerProfile.HighScore : bestAtStart;
            int after = Mathf.Max(PlayerProfile.HighScore, ScoreKeeper.Score);
            int iBefore = cfg.IndexFor(before), iAfter = cfg.IndexFor(after);
            var tier = cfg.TierFor(after);
            if (badge != null) { if (cfg.badge != null) badge.sprite = cfg.badge; badge.color = tier.color; }
            if (label != null) label.text = iAfter > iBefore ? string.Format(cfg.rankUpText, tier.name) : tier.name;
            if (label != null) label.color = iAfter > iBefore ? rankUpColor : Color.Lerp(tier.color, Color.white, 0.35f);
            if (value != null)
                value.text = iAfter + 1 < cfg.tiers.Length
                    ? string.Format(cfg.nextRankText, cfg.tiers[iAfter + 1].name, cfg.tiers[iAfter + 1].minScore)
                    : cfg.topRankText;
        }
    }
}
