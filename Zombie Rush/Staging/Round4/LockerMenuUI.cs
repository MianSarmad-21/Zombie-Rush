using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Cosmetics;

namespace ZombieRush.UI
{
    /// LOCKER (LobbyCanvas/Menu/Locker): badges, banners, turret skins and grenade skins. A tab per kind; the kind's
    /// items as cards in a scrolling grid (cloned from `cardTemplate`, kept inside the list): owned ones can be worn,
    /// others show where they come from (the battle pass). The "default" card takes the kind's item off.
    public class LockerMenuUI : MonoBehaviour
    {
        [Serializable]
        public class Tab
        {
            public CosmeticKind kind;
            public Button button;
            public GameObject selected;
        }

        public MenuWindowUI window;
        public Tab[] tabs = new Tab[0];
        public Transform list;
        [Tooltip("One card (Icon, Name, Rarity, Lock, Worn, Button), inside the list, kept hidden.")]
        public GameObject cardTemplate;
        public ScrollRect scroll;
        [Tooltip("Card picture for the default look of each kind, in CosmeticKind order (badge, banner, turret, grenade).")]
        public Sprite[] defaultIcons = new Sprite[4];
        public string defaultName = "DEFAULT";
        public string lockedNote = "BATTLE PASS";
        public string[] rarityNames = { "COMMON", "RARE", "EPIC", "LEGENDARY" };
        [Tooltip("Card art by rarity (Common..Legendary); the default look uses the first.")]
        public Sprite[] rarityTiles = new Sprite[4];

        CosmeticKind current = CosmeticKind.Banner;
        readonly List<GameObject> cards = new List<GameObject>();

        public bool IsOpen => window != null && window.IsOpen;

        void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            foreach (var t in tabs)
            {
                var k = t.kind;
                if (t.button != null) t.button.onClick.AddListener(() => { current = k; MenuSounds.Tap(); Rebuild(); });
            }
            Cosmetic.Changed += _ => { if (IsOpen) Rebuild(); };
            Cosmetic.Owned += _ => { if (IsOpen) Rebuild(); };
        }

        public void Open(Action closed = null)
        {
            Rebuild();
            window.Open(closed);
            MenuSounds.Open();
        }

        public void Close() => window.Close();

        void Rebuild()
        {
            foreach (var t in tabs) if (t.selected != null) t.selected.SetActive(t.kind == current);
            foreach (var c in cards) Destroy(c);
            cards.Clear();
            if (list == null || cardTemplate == null) return;
            var worn = Cosmetic.Worn(current);
            Add(null, worn == null);
            foreach (var item in CosmeticCatalog.Current.OfKind(current))
                if (item.kind != CosmeticKind.Badge && (Cosmetic.IsOwned(item.id) || ZombieRush.Core.BattlePass.InSeason(item.id) || item.coinPrice > 0 || item.gemPrice > 0))
                    Add(item, worn == item);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        void Add(CosmeticItem item, bool isWorn)
        {
            var go = Instantiate(cardTemplate, list);
            go.SetActive(true);
            cards.Add(go);
            bool owned = item == null || Cosmetic.IsOwned(item.id);
            var plate = go.GetComponent<Image>();
            if (plate != null && rarityTiles.Length > 0)
            {
                var tile = rarityTiles[Mathf.Min(item != null ? (int)item.rarity : 0, rarityTiles.Length - 1)];
                if (tile != null) { plate.sprite = tile; plate.type = Image.Type.Simple; plate.color = owned ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f); }
            }
            var icon = Find<Image>(go, "Icon");
            if (icon != null)
            {
                icon.sprite = item != null ? item.icon : defaultIcons.Length > (int)current ? defaultIcons[(int)current] : null;
                icon.enabled = icon.sprite != null; icon.preserveAspect = true;
                icon.color = owned ? Color.white : new Color(1f, 1f, 1f, 0.35f);
            }
            var name = Find<Text>(go, "Name");
            if (name != null) name.text = item != null ? item.displayName.ToUpperInvariant() : defaultName;
            var rarity = Find<Text>(go, "Rarity");
            if (rarity != null)
            {
                rarity.text = item == null ? "" : owned ? rarityNames[(int)item.rarity] : lockedNote;
                if (item != null) rarity.color = GunSkinCatalog.Current.ColorOf(item.rarity);
            }
            var lockMark = Child(go, "Lock"); if (lockMark != null) lockMark.SetActive(!owned);
            var wornMark = Child(go, "Worn"); if (wornMark != null) wornMark.SetActive(isWorn);
            var button = Find<Button>(go, "Button");
            if (button != null)
            {
                button.interactable = owned && !isWorn;
                string id = item != null ? item.id : "";
                var kind = current;
                button.onClick.AddListener(() => { if (Cosmetic.Wear(kind, id)) MenuSounds.Item(); });
            }
        }

        static GameObject Child(GameObject root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name && t.gameObject != root) return t.gameObject;
            return null;
        }

        static T Find<T>(GameObject root, string name) where T : Component
        {
            foreach (var t in root.GetComponentsInChildren<T>(true))
                if (t.name == name) return t;
            return null;
        }
    }
}
