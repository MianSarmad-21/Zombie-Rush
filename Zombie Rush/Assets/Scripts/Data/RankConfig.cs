using System;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.Data
{
    /// Rank tiers from the player's best run score (Resources/ZombieRush/Progress/RankConfig): Bronze III up to
    /// Legend. Shown on the lobby profile banner and window, the results screen (rank up) and the leaderboard.
    /// Also names the online leaderboard.
    [CreateAssetMenu(fileName = "RankConfig", menuName = "Zombie Rush/Rank Config")]
    public class RankConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Progress/RankConfig";

        [Serializable]
        public struct Tier
        {
            [Tooltip("Shown name, e.g. GOLD II.")]
            public string name;
            [Tooltip("Best score needed.")]
            public int minScore;
            [Tooltip("Text colour for the rank's name.")]
            public Color color;
            [Tooltip("The rank's badge (Assets/UI/Rush/Icons/Ranks); empty = the plain shield in the colour above.")]
            public Sprite icon;
        }

        [Tooltip("From the lowest to the highest; the first should need 0.")]
        public Tier[] tiers = Array.Empty<Tier>();
        [Tooltip("The shield badge (tinted with the tier's colour).")]
        public Sprite badge;

        [Header("Text")]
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
