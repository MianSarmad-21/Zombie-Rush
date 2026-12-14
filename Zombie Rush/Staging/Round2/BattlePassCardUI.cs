using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// The lobby's BATTLE PASS card (right side, above START): the season's name, the player's tier and how far into
    /// the next one, and a dot while rewards wait to be claimed. Tapping it opens the pass (LobbyView.battlePassButton).
    public class BattlePassCardUI : MonoBehaviour
    {
        public Text season;
        public Text tier;
        public Image fill;
        [Tooltip("Shown while rewards are ready to claim.")]
        public GameObject dot;
        public Text dotCount;
        [Tooltip("{0} = tier, {1} = last tier.")]
        public string tierFormat = "TIER {0}/{1}";

        void OnEnable()
        {
            BattlePass.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => BattlePass.Changed -= Refresh;

        void Refresh()
        {
            var s = BattlePass.Season;
            if (s == null) { gameObject.SetActive(false); return; }
            if (season != null) season.text = s.title;
            if (tier != null) tier.text = string.Format(tierFormat, BattlePass.Tier, s.MaxTier);
            if (fill != null) fill.fillAmount = BattlePass.Tier >= s.MaxTier ? 1f : BattlePass.XpIntoTier / (float)Mathf.Max(1, s.xpPerTier);
            int n = BattlePass.Unclaimed;
            if (dot != null) dot.SetActive(n > 0);
            if (dotCount != null) dotCount.text = n > 9 ? "9+" : n.ToString();
        }
    }
}
