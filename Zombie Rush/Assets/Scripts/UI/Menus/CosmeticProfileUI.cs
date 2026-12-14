using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Cosmetics;

namespace ZombieRush.UI
{
    /// Shows the player's worn BANNER (behind the profile card) and BADGE (beside the name) on a profile panel:
    /// the lobby's profile card and the PROFILE window. Hidden while nothing of that kind is worn.
    public class CosmeticProfileUI : MonoBehaviour
    {
        public Image banner;
        [Range(0f, 1f)] public float bannerAlpha = 1f;
        [Tooltip("Shown when no banner is worn.")]
        public Sprite defaultBanner;
        public Image badge;

        void OnEnable()
        {
            Cosmetic.Changed += OnChanged;
            Refresh();
        }

        void OnDisable() => Cosmetic.Changed -= OnChanged;

        void OnChanged(CosmeticKind k) { if (k == CosmeticKind.Banner || k == CosmeticKind.Badge) Refresh(); }

        void Refresh()
        {
            var b = Cosmetic.Worn(CosmeticKind.Banner);
            if (banner != null)
            {
                var art = b != null && b.art != null ? b.art : defaultBanner;
                banner.enabled = art != null;
                if (banner.enabled) { banner.sprite = art; banner.color = new Color(1f, 1f, 1f, bannerAlpha); }
            }
            var g = Cosmetic.Worn(CosmeticKind.Badge);
            if (badge != null)
            {
                badge.enabled = g != null && g.icon != null;
                if (badge.enabled) { badge.sprite = g.icon; badge.preserveAspect = true; }
            }
        }
    }
}
