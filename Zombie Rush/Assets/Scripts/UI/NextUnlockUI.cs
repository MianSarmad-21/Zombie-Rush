using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The match's progress on the HUD (hand-built pill in the top-right column): what opens next on the base wall
    /// and on which wave ("NEXT UNLOCK: RIFLE · WAVE 3"), from UnlockConfig and WaveUnlocks. Hidden once
    /// everything is open.
    public class NextUnlockUI : MonoBehaviour
    {
        public GameObject pill;
        public Text label;
        [Tooltip("{0} the gun (or grenades), {1} the wave it opens for.")]
        public string format = "NEXT UNLOCK: {0}  ·  WAVE {1}";
        public string grenadesName = "GRENADES";

        float nextCheck;

        void OnEnable() { WaveUnlocks.Opened += HandleOpened; Refresh(); }
        void OnDisable() => WaveUnlocks.Opened -= HandleOpened;

        void HandleOpened(WeaponData w) => Refresh();

        void Update()
        {
            if (Time.unscaledTime < nextCheck) return;   // a restart or a squad host's waves can move things on too
            nextCheck = Time.unscaledTime + 1f;
            Refresh();
        }

        void Refresh()
        {
            var cfg = UnlockConfig.Current;
            string name = null; int wave = int.MaxValue;
            if (!WaveUnlocks.GrenadesOpen && cfg.grenadeWave > 1) { name = grenadesName; wave = cfg.grenadeWave; }
            foreach (var g in cfg.guns)
                if (g.weapon != null && !WaveUnlocks.IsOpen(g.weapon) && g.wave < wave) { name = g.weapon.weaponName.ToUpperInvariant(); wave = g.wave; }
            bool show = name != null;
            if (pill != null && pill.activeSelf != show) pill.SetActive(show);
            if (show && label != null) label.text = string.Format(format, name, wave);
        }
    }
}
