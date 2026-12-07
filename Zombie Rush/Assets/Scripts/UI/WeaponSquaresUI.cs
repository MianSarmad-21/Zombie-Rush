using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The squares under the weapon plate (hand-built on HUD/Weapon/Squares): the guns not in hand, in `order`
    /// (the AK, then the shotgun, then the pistol, skipping the one held), then the grenade square (GrenadeHUD lives
    /// there on its own). A gun not carried yet is faint with a padlock; tapping a carried gun's square switches to it.
    public class WeaponSquaresUI : MonoBehaviour
    {
        [System.Serializable]
        public class Square
        {
            public Button button;
            public Image icon;
            [Tooltip("The slot's key on PC (1, 2, 3).")]
            public Text key;
            [Tooltip("Shown while this gun isn't carried yet.")]
            public Image lockIcon;
            public CanvasGroup group;
        }

        [Tooltip("The gun squares, left to right (the grenade square is not one of them).")]
        public Square[] squares = new Square[0];
        [Tooltip("Which guns go in the squares, in this order; the one in hand is skipped.")]
        public WeaponData[] order = new WeaponData[0];
        [Tooltip("Square picture for each gun in `order`.")]
        public Sprite[] icons = new Sprite[0];
        [Tooltip("Opacity of a square whose gun isn't carried yet.")]
        [Range(0f, 1f)] public float lockedAlpha = 0.45f;

        ZombieRush.Player.PlayerWeaponController weapons;
        readonly int[] shownSlot = new int[8];
        int shownIndex = -2, shownMask = -1;

        void Awake()
        {
            for (int i = 0; i < squares.Length; i++)
            {
                int s = i;
                if (squares[i].button != null) squares[i].button.onClick.AddListener(() => Pick(s));
            }
        }

        void Update()
        {
            if (weapons == null)
            {
                var ph = ZombieRush.Player.PlayerHealth.Instance;
                weapons = ph != null ? ph.GetComponent<ZombieRush.Player.PlayerWeaponController>() : null;
                if (weapons == null || weapons.weapons == null) return;
            }
            int mask = 0;
            for (int i = 0; i < weapons.weapons.Length; i++)
                if (weapons.weapons[i] != null && weapons.IsUnlocked(weapons.weapons[i].data)) mask |= 1 << i;
            if (weapons.CurrentIndex == shownIndex && mask == shownMask) return;
            shownIndex = weapons.CurrentIndex; shownMask = mask;
            Rebuild();
        }

        void Rebuild()
        {
            var held = weapons.CurrentWeapon != null ? weapons.CurrentWeapon.data : null;
            int s = 0;
            for (int o = 0; o < order.Length && s < squares.Length; o++)
            {
                if (order[o] == null || order[o] == held) continue;
                int slot = System.Array.FindIndex(weapons.weapons, w => w != null && w.data == order[o]);
                if (slot < 0) continue;
                var sq = squares[s];
                bool carried = weapons.IsUnlocked(order[o]);
                if (sq.icon != null) sq.icon.sprite = o < icons.Length && icons[o] != null ? icons[o] : order[o].icon;
                if (sq.key != null) sq.key.text = (slot + 1).ToString();
                if (sq.lockIcon != null) sq.lockIcon.gameObject.SetActive(!carried);
                if (sq.group != null) sq.group.alpha = carried ? 1f : lockedAlpha;
                if (sq.button != null) sq.button.interactable = carried;
                shownSlot[s] = slot;
                s++;
            }
            for (; s < squares.Length; s++) if (squares[s].group != null) squares[s].group.alpha = 0f;
        }

        void Pick(int square)
        {
            if (weapons == null || square >= squares.Length) return;
            weapons.SelectWeapon(shownSlot[square]);
        }
    }
}
