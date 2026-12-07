using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// One row of the lobby LEADERBOARD window (hand-built template inside its list, cloned per player):
    /// place, name, rank badge and name, best score. The player's own row is lit.
    public class LeaderboardRowUI : MonoBehaviour
    {
        public Text place;
        public Text playerName;
        public Image rankBadge;
        public Text rankName;
        public Text score;
        public Image background;
    }
}
