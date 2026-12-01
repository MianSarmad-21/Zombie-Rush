using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// The weapon slots above the ammo: "1 Pistol   2 AK-47   3 Shotgun", the gun in hand highlighted, locked
    /// ones faint. Hand-built on the HUD canvas: a Row box with a Slot template (kept off), cloned per weapon.
    public class WeaponSlotsUI : MonoBehaviour
    {
        public RectTransform row;
        [Tooltip("One slot label, kept off inside the row and cloned per weapon.")]
        public Text template;
        [Tooltip("Slots fill the row from the right edge, each as wide as its text; this is the gap between them as a share of the row.")]
        [Range(0f, 0.2f)] public float gap = 0.05f;
        [Tooltip("Where the row of slots sits in its strip: 0 left edge, 0.5 centred, 1 right edge.")]
        [Range(0f, 1f)] public float alignment = 1f;
        [Tooltip("Show weapons not unlocked yet (faint), or leave them out.")]
        public bool showLocked = true;
        [Tooltip("Opacity of a locked weapon's slot.")]
        [Range(0f, 1f)] public float lockedAlpha = 0.3f;

        ZombieRush.Player.PlayerWeaponController weapons;
        readonly List<Text> slots = new List<Text>();
        int shownIndex = -2, shownUnlocked = -1;
        float shownWidth = -1f;

        void Awake() => template.gameObject.SetActive(false);

        void Update()
        {
            if (weapons == null)
            {
                var ph = ZombieRush.Player.PlayerHealth.Instance;
                weapons = ph != null ? ph.GetComponent<ZombieRush.Player.PlayerWeaponController>() : null;
                if (weapons == null || weapons.weapons == null) return;
            }
            int unlockedMask = 0;
            for (int i = 0; i < weapons.weapons.Length; i++)
                if (weapons.weapons[i] != null && weapons.IsUnlocked(weapons.weapons[i].data)) unlockedMask |= 1 << i;
            float width = row.rect.width;
            if (width <= 0f) return;
            if (weapons.CurrentIndex == shownIndex && unlockedMask == shownUnlocked && Mathf.Approximately(width, shownWidth)) return;
            shownIndex = weapons.CurrentIndex; shownUnlocked = unlockedMask; shownWidth = width;
            Rebuild(unlockedMask);
        }

        void Rebuild(int unlockedMask)
        {
            while (slots.Count < weapons.weapons.Length)
            {
                var t = Instantiate(template, row);
                t.gameObject.SetActive(true);
                slots.Add(t);
            }
            float x1 = 1f;
            for (int i = weapons.weapons.Length - 1; i >= 0; i--)   // right to left: the last weapon at the right edge
            {
                var w = weapons.weapons[i];
                var t = slots[i];
                bool unlocked = (unlockedMask & (1 << i)) != 0;
                bool show = w != null && w.data != null && (unlocked || showLocked);
                t.gameObject.SetActive(show);
                if (!show) continue;
                t.name = "Slot" + (i + 1);
                bool current = i == weapons.CurrentIndex;
                t.text = (i + 1) + "  " + w.data.weaponName;
                var c = current ? UITheme.Gold : UITheme.Bone;
                c.a = unlocked ? (current ? 1f : 0.7f) : lockedAlpha;
                t.color = c;
                float share = Mathf.Min(x1, t.preferredWidth / shownWidth);
                var rt = t.rectTransform;
                rt.anchorMin = new Vector2(x1 - share, 0f); rt.anchorMax = new Vector2(x1, 1f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                x1 = Mathf.Max(0f, x1 - share - gap);
            }
            // the slots were packed against the right edge: slide them over by the free space the alignment asks for
            float free = Mathf.Max(0f, x1 + gap), shift = -free * (1f - alignment);
            if (shift == 0f) return;
            foreach (var t in slots)
            {
                if (!t.gameObject.activeSelf) continue;
                var rt = t.rectTransform;
                rt.anchorMin += new Vector2(shift, 0f); rt.anchorMax += new Vector2(shift, 0f);
            }
        }
    }
}
