using System;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.Data
{
    /// Rank tiers from the player's rank points (RP) (Resources/ZombieRush/Progress/RankConfig): Bronze III up to
    /// Legend. Every match moves the RP by the run's score minus the tier's par (capped both ways), so a weak run
    /// loses rank and a strong one gains; a major tier once reached is kept (protection). Shown on the lobby
    /// profile banner and window and the results screen (rank up / rank down). The online leaderboard still
    /// lists best run scores.
    [CreateAssetMenu(fileName = "RankConfig", menuName = "Zombie Rush/Rank Config")]
    public class RankConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Progress/RankConfig";

        [Serializable]
        public struct Tier
        {
            [Tooltip("Shown name, e.g. GOLD II.")]
            public string name;
            [Tooltip("Rank points needed.")]
            public int minScore;
            [Tooltip("Run score this tier expects: a match scoring more gains the difference in RP, less loses it.")]
            public int par;
            [Tooltip("Text colour for the rank's name.")]
            public Color color;
            [Tooltip("The rank's badge (Assets/UI/Rush/Icons/Ranks); empty = the plain shield in the colour above.")]
            public Sprite icon;
        }

        [Tooltip("From the lowest to the highest; the first should need 0.")]
        public Tier[] tiers = Array.Empty<Tier>();
        [Tooltip("The shield badge (tinted with the tier's colour).")]
        public Sprite badge;

        [Header("Rank points per match")]
        [Tooltip("Most RP one match can add.")]
        [Min(0)] public int maxGain = 15;
        [Tooltip("Most RP one match can take away.")]
        [Min(0)] public int maxLoss = 10;
        [Tooltip("Tiers per major rank (Bronze III, II, I = 3): never fall below the first tier of the major rank reached.")]
        [Min(1)] public int tiersPerMajor = 3;
        [Tooltip("Keep the major rank once reached (a bad run can drop GOLD I to GOLD III, never to SILVER).")]
        public bool protectMajorRank = true;

        [Header("Text")]
        [Tooltip("Results screen when the run lowered the rank: {0} the new rank.")]
        public string rankDownText = "RANK DOWN  {0}";
        [Tooltip("RP change on the results screen: {0} the change.")]
        public string rpChangeText = "{0:+0;-0;0} RP";
        [Tooltip("Results screen right side: {0} the RP change, {1} the next-rank line.")]
        public string resultValueText = "{0}  ·  {1}";
        [Tooltip("Results screen when the run raised the rank: {0} the new rank.")]
        public string rankUpText = "RANK UP!  {0}";
        [Tooltip("Results screen otherwise: {0} the next rank, {1} the score it needs.")]
        public string nextRankText = "NEXT: {0} AT {1:N0}";
        public string topRankText = "TOP RANK";

        [Header("Online leaderboard")]
        [Tooltip("The leaderboard's ID in the Unity Dashboard (Leaderboards): sorted high to low, keeping each player's best.")]
        public string leaderboardId = "high_scores";
        [Tooltip("How many top players the lobby window lists.")]
        [Range(10, 100)] public int topCount = 100;

        /// The tier index for a best score (0 when there are no tiers).
        public int IndexFor(int score)
        {
            int best = 0;
            for (int i = 0; i < tiers.Length; i++) if (score >= tiers[i].minScore) best = i;
            return best;
        }

        public Tier TierFor(int score) => tiers.Length > 0 ? tiers[IndexFor(score)] : new Tier { name = "-", color = Color.white };

        /// RP after a match that scored `score`, starting from `rp`: + (score - par of the current tier), capped,
        /// never below 0 or (with protection) below the first tier of the current major rank.
        public int ApplyMatch(int rp, int score)
        {
            if (tiers.Length == 0) return Mathf.Max(0, rp + score);
            int i = IndexFor(rp);
            int delta = Mathf.Clamp(score - tiers[i].par, -maxLoss, maxGain);
            int after = Mathf.Max(0, rp + delta);
            if (protectMajorRank)
            {
                int floorTier = i / Mathf.Max(1, tiersPerMajor) * Mathf.Max(1, tiersPerMajor);
                after = Mathf.Max(after, tiers[Mathf.Min(floorTier, tiers.Length - 1)].minScore);
            }
            return after;
        }

        /// Puts a tier's badge on an image: its own icon in full colour, else the plain shield tinted.
        public void ApplyBadge(Image image, Tier tier)
        {
            if (image == null) return;
            if (tier.icon != null) { image.sprite = tier.icon; image.color = Color.white; }
            else { if (badge != null) image.sprite = badge; image.color = tier.color; }
            image.preserveAspect = true;
        }

        static RankConfig current;
        public static RankConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<RankConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<RankConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
