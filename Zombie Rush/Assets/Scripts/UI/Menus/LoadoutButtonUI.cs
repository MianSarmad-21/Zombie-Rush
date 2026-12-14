using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The lobby's LOADOUT button beside START: shows the two boosters taken into the next match; tap to change them.
    public class LoadoutButtonUI : MonoBehaviour
    {
        public Image[] icons = new Image[2];

        void OnEnable() { Boosters.LoadoutChanged += Refresh; Refresh(); }
        void OnDisable() => Boosters.LoadoutChanged -= Refresh;

        void Refresh()
        {
            var cfg = BoosterConfig.Current;
            for (int i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null) continue;
                var b = cfg.Find(Boosters.Equipped(i));
                icons[i].sprite = b != null ? b.icon : null;
                icons[i].enabled = b != null && b.icon != null;
                icons[i].preserveAspect = true;
            }
        }
    }
}
