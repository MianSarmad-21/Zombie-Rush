using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The rank line on the results screen (hand-built row on the game-over panel): "RANK UP! GOLD I" or
    /// "RANK DOWN SILVER I" when this match's rank points (RankConfig) crossed a tier, else the rank; on the right
    /// the RP change and what the next rank needs.
    public class RankResultUI : MonoBehaviour
    {
        public Image badge;
        public Text label;
        public Text value;
        [Tooltip("Colour of the line on a rank up.")]
        public Color rankUpColor = new Color(1f, 0.82f, 0.3f);
        [Tooltip("Colour of the line on a rank down.")]
        public Color rankDownColor = new Color(1f, 0.32f, 0.25f);

        void OnEnable() => GameEvents.OnGameStateChanged += HandleState;
        void OnDisable() => GameEvents.OnGameStateChanged -= HandleState;

        void HandleState(GameState s)
        {
            if (s == GameState.GameOver) Show();
        }

        void Show()
        {
            var cfg = RankConfig.Current;
            ScoreKeeper.ApplyRank();
            int after = ScoreKeeper.RankApplied ? ScoreKeeper.RankAfter : PlayerProfile.RankPoints;
            int before = ScoreKeeper.RankApplied ? ScoreKeeper.RankBefore : after;
            int iBefore = cfg.IndexFor(before), iAfter = cfg.IndexFor(after);
            var tier = cfg.TierFor(after);
            cfg.ApplyBadge(badge, tier);
            if (label != null)
            {
                label.text = iAfter > iBefore ? string.Format(cfg.rankUpText, tier.name)
                           : iAfter < iBefore ? string.Format(cfg.rankDownText, tier.name) : tier.name;
                label.color = iAfter > iBefore ? rankUpColor : iAfter < iBefore ? rankDownColor : Color.Lerp(tier.color, Color.white, 0.35f);
            }
            if (value != null)
            {
                string next = iAfter + 1 < cfg.tiers.Length
                    ? string.Format(cfg.nextRankText, cfg.tiers[iAfter + 1].name, cfg.tiers[iAfter + 1].minScore)
                    : cfg.topRankText;
                value.text = ScoreKeeper.RankApplied
                    ? string.Format(cfg.resultValueText, string.Format(cfg.rpChangeText, after - before), next)
                    : next;
            }
        }
    }
}
