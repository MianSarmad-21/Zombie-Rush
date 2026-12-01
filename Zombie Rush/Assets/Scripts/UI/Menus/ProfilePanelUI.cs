using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// The PLAYER PROFILE panel on the main menu: portrait, name, level, XP bar and lifetime stats.
    public class ProfilePanelUI : MonoBehaviour
    {
        public Image avatar;
        public Text nameText;
        public Text levelText;
        public Image xpFill;
        public Text xpText;

        [Header("Stats")]
        public Text wavesText;
        public Text killsText;
        public Text highScoreText;
        public Text favoriteText;
        public Text turretsText;

        [Header("Text formats")]
        [Tooltip("{0} = XP into this level, {1} = XP this level needs.")]
        public string xpFormat = "{0:N0} / {1:N0}";
        [Tooltip("Shown as the favourite weapon before the first kill.")]
        public string noFavorite = "-";

        void OnEnable()
        {
            PlayerProfile.Changed += Refresh;
            Refresh();
        }

        void OnDisable() => PlayerProfile.Changed -= Refresh;

        public void Refresh()
        {
            if (avatar != null) { var s = PlayerProfile.AvatarSprite; avatar.enabled = s != null; if (s != null) avatar.sprite = s; }
            if (nameText != null) nameText.text = PlayerProfile.Name;
            int level = PlayerProfile.Level(out int into, out int needs);
            if (levelText != null) levelText.text = level.ToString();
            if (xpFill != null) xpFill.fillAmount = needs > 0 ? Mathf.Clamp01((float)into / needs) : 1f;
            if (xpText != null) xpText.text = string.Format(xpFormat, into, needs);
            if (wavesText != null) wavesText.text = PlayerProfile.WavesCompleted.ToString("N0");
            if (killsText != null) killsText.text = PlayerProfile.ZombiesKilled.ToString("N0");
            if (highScoreText != null) highScoreText.text = PlayerProfile.HighScore.ToString("N0");
            if (favoriteText != null) { string f = PlayerProfile.FavoriteWeapon; favoriteText.text = string.IsNullOrEmpty(f) ? noFavorite : f; }
            if (turretsText != null) turretsText.text = PlayerProfile.TurretsDeployed.ToString("N0");
        }
    }
}
