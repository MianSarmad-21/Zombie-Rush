using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;

namespace ZombieRush.UI
{
    /// In-match booster bars (one per loadout slot): the booster's picture, a bar that fills with scrap picked up,
    /// and while it is on a glowing frame and the bar running down as the time left.
    public class BoosterHUDUI : MonoBehaviour
    {
        [System.Serializable]
        public class SlotView { public GameObject root; public Image icon; public Image fill; public GameObject glow; public Text label; }
        public SlotView[] slots = new SlotView[2];
        public Color chargeColor = new Color(0.55f, 1f, 0.12f), activeColor = new Color(1f, 0.8f, 0.3f);

        void Update()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var v = slots[i]; if (v == null || v.root == null) continue;
                var s = i < Boosters.Slots.Length ? Boosters.Slots[i] : null;
                v.root.SetActive(s != null);
                if (s == null) continue;
                if (v.icon != null && v.icon.sprite != s.booster.icon) { v.icon.sprite = s.booster.icon; v.icon.preserveAspect = true; }
                bool on = s.Active;
                if (v.fill != null)
                {
                    v.fill.fillAmount = on ? Mathf.Clamp01((s.activeUntil - Time.time) / Mathf.Max(0.01f, s.booster.activeSeconds)) : s.charge;
                    v.fill.color = on ? activeColor : chargeColor;
                }
                if (v.glow != null) v.glow.SetActive(on);
                if (v.label != null) v.label.text = on ? Mathf.CeilToInt(s.activeUntil - Time.time) + "s" : s.booster.displayName;
            }
        }
    }
}
