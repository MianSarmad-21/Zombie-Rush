using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The lobby's small "more" button (bottom left, beside the ZR mark): opens a little list with CREDITS and
    /// PRIVACY POLICY, kept out of the way of the main buttons. Tapping any entry or the button again closes it.
    public class MoreMenuUI : MonoBehaviour
    {
        public Button toggle;
        public GameObject popup;
        [Tooltip("Opens MonetizationConfig.privacyPolicyUrl; hidden while no address is set.")]
        public Button privacyButton;

        void Awake()
        {
            if (popup != null) popup.SetActive(false);
            if (toggle != null) toggle.onClick.AddListener(() => { if (popup != null) { popup.SetActive(!popup.activeSelf); MenuSounds.Open(); } });
            string url = MonetizationConfig.Current.privacyPolicyUrl;
            if (privacyButton != null)
            {
                privacyButton.gameObject.SetActive(!string.IsNullOrEmpty(url));
                privacyButton.onClick.AddListener(() => Application.OpenURL(MonetizationConfig.Current.privacyPolicyUrl));
            }
            if (popup != null)
                foreach (var b in popup.GetComponentsInChildren<Button>(true))
                    b.onClick.AddListener(() => popup.SetActive(false));
        }

        void OnDisable() { if (popup != null) popup.SetActive(false); }
    }
}
