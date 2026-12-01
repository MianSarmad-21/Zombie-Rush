using UnityEngine;

namespace ZombieRush.UI
{
    /// Something that can show a banner ad inside a screen rectangle (an ad network plugged in later).
    public interface IAdBannerProvider
    {
        /// Shows (or moves) the banner over this rectangle, in screen pixels.
        void ShowBanner(Rect screenRect);
        void HideBanner();
    }

    /// The main menu's ad space: a small framed slot kept free for a banner ad. No ad network is in the game yet, so
    /// the frame shows only as a placeholder in the editor and development builds and the slot hides in release builds.
    /// When a network arrives, set AdSlotUI.Provider and the banner is placed over this slot while the menu shows.
    public class AdSlotUI : MonoBehaviour
    {
        public static IAdBannerProvider Provider;

        [Tooltip("The placeholder look (frame and AD label), shown only in the editor and development builds.")]
        public GameObject placeholder;
        [Tooltip("Show the placeholder in the editor and development builds.")]
        public bool placeholderInDevBuilds = true;

        RectTransform rect;
        readonly Vector3[] corners = new Vector3[4];

        void OnEnable()
        {
            rect = (RectTransform)transform;
            bool dev = Application.isEditor || Debug.isDebugBuild;
            if (placeholder != null) placeholder.SetActive(Provider == null && dev && placeholderInDevBuilds);
            if (Provider != null) Provider.ShowBanner(ScreenRect());
        }

        void OnDisable()
        {
            if (Provider != null) Provider.HideBanner();
        }

        /// The slot in screen pixels (overlay canvas).
        public Rect ScreenRect()
        {
            rect.GetWorldCorners(corners);
            return new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y);
        }
    }
}
