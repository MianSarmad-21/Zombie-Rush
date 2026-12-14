using UnityEngine;
using ZombieRush.Player;

namespace ZombieRush.UI
{
    /// Shows HUD controls that only make sense in third person (the shoulder swap) only while the player is in third
    /// person. View switching is off (PlayerViewConfig.allowViewSwitch) until the third-person animations are ready,
    /// so for now they stay hidden. Keep this on an always-active object (it shows and hides `targets`).
    public class ThirdPersonOnlyUI : MonoBehaviour
    {
        public GameObject[] targets;

        void LateUpdate()
        {
            var switcher = PlayerViewSwitcher.Local;
            bool show = switcher != null && switcher.IsThirdPerson;
            foreach (var t in targets)
                if (t != null && t.activeSelf != show) t.SetActive(show);
        }
    }
}
