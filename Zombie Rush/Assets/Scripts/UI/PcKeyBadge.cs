using UnityEngine;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// A keycap badge that names a PC key (the 1/2/3 and G badges on the HUD weapon squares). It only shows with
    /// mouse and keyboard and hides itself while touch controls are on, where the key means nothing.
    [RequireComponent(typeof(CanvasGroup))]
    public class PcKeyBadge : MonoBehaviour
    {
        CanvasGroup group;
        int shown = -1;

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
        }

        void Update()
        {
            int show = GameSettings.UseTouchControls ? 0 : 1;
            if (show == shown) return;
            shown = show;
            group.alpha = show;
        }
    }
}
