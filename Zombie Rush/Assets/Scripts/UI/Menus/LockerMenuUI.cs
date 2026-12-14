using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Cosmetics;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// COLLECTION (LobbyCanvas/Menu/Locker): only what the player owns. Two sections at the top, WEAPONS and OTHERS;
    /// each lists its categories on the left (WEAPONS: one per gun, OTHERS: banners, avatars, turret, grenade) and the
    /// owned items of the picked category as cards on the right (cloned from `cardTemplate`, kept inside the list).
    /// Tap a card to wear it; the "default" card goes back to the standard look. Locked items live in the STORE.
    public class LockerMenuUI : MonoBehaviour
    {
        public enum Section { Weapons, Others }
        public enum CatType { Weapon, Cosmetic, Avatar }

        [Serializable]
        public class Weapon
        {
            [Tooltip("WeaponData key: pistol, rifle, shotgun.")]
            public string key;
            public string label;
            [Tooltip("The standard look's card picture.")]
            public Sprite standardIcon;
        }

        public MenuWindowUI window;

        [Header("Sections (top)")]
        public Button weaponsButton;
        public GameObject weaponsSelected;
        public Button othersButton;
        public GameObject othersSelected;

        [Header("Categories (left)")]
        public Transform categoryList;
        [Tooltip("One category button (Label, Selected), inside the category list, kept hidden.")]
        public GameObject categoryTemplate;
        public Weapon[] weapons = new Weapon[0];

        [Header("Items (right)")]
        public Transform list;
        [Tooltip("One card (Icon, Name, Rarity, Worn, Button), inside the list, kept hidden.")]
        public GameObject cardTemplate;
        public ScrollRect scroll;
        [Tooltip("Card picture for the default look of each kind, in CosmeticKind order (badge, banner, turret, grenade).")]
        public Sprite[] defaultIcons = new Sprite[4];
        public string defaultName = "DEFAULT";
        public string[] rarityNames = { "COMMON", "RARE", "EPIC", "LEGENDARY" };
        [Tooltip("Card art by rarity (Common..Legendary); the default look uses the first.")]
        public Sprite[] rarityTiles = new Sprite[4];
        [Tooltip("Shown when a category has nothing owned yet.")]
        public Text emptyNote;

        class Cat { public string label; public CatType type; public string weaponKey; public CosmeticKind kind; public Sprite icon; }

        Section section = Section.Weapons;
        int catIndex;
        readonly List<GameObject> cards = new List<GameObject>();
        readonly List<GameObject> catButtons = new List<GameObject>();

        public bool IsOpen => window != null && window.IsOpen;

        void Awake()
        {
            if (cardTemplate != null) cardTemplate.SetActive(false);
            if (categoryTemplate != null) categoryTemplate.SetActive(false);
            if (weaponsButton != null) weaponsButton.onClick.AddListener(() => ShowSection(Section.Weapons));
            if (othersButton != null) othersButton.onClick.AddListener(() => ShowSection(Section.Others));
            Cosmetic.Changed += _ => { if (IsOpen) RebuildItems(); };
            Cosmetic.Owned += _ => { if (IsOpen) RebuildItems(); };
            GunSkins.Changed += _ => { if (IsOpen) RebuildItems(); };
            GunSkins.Owned += _ => { if (IsOpen) RebuildItems(); };
            PlayerProfile.Changed += () => { if (IsOpen) RebuildItems(); };
        }

        public void Open(Action closed = null)
        {
            ShowSection(section, silent: true);
            window.Open(closed);
            MenuSounds.Open();
        }

        public void Close() => window.Close();

        void ShowSection(Section s, bool silent = false)
        {
            if (!silent) MenuSounds.Tap();
            section = s; catIndex = 0;
            if (weaponsSelected != null) weaponsSelected.SetActive(s == Section.Weapons);
            if (othersSelected != null) othersSelected.SetActive(s == Section.Others);
            RebuildCategories();
            RebuildItems();
        }

        List<Cat> Categories()
        {
            var c = new List<Cat>();
            if (section == Section.Weapons)
                foreach (var w in weapons) c.Add(new Cat { label = w.label, type = CatType.Weapon, weaponKey = w.key, icon = w.standardIcon });
            else
            {
                c.Add(new Cat { label = "BANNERS", type = CatType.Cosmetic, kind = CosmeticKind.Banner });
                c.Add(new Cat { label = "AVATARS", type = CatType.Avatar });
                c.Add(new Cat { label = "TURRET", type = CatType.Cosmetic, kind = CosmeticKind.TurretSkin });
                c.Add(new Cat { label = "GRENADE", type = CatType.Cosmetic, kind = CosmeticKind.GrenadeSkin });
            }
            return c;
        }

        void RebuildCategories()
        {
            foreach (var b in catButtons) Destroy(b);
            catButtons.Clear();
            if (categoryList == null || categoryTemplate == null) return;
            var cats = Categories();
            for (int i = 0; i < cats.Count; i++)
            {
                var go = Instantiate(categoryTemplate, categoryList); go.SetActive(true); go.name = "Cat_" + cats[i].label;
                var label = Find<Text>(go, "Label"); if (label != null) label.text = cats[i].label;
                int idx = i;
                var btn = go.GetComponent<Button>();
                if (btn != null) btn.onClick.AddListener(() => { catIndex = idx; MenuSounds.Tap(); MarkCategory(); RebuildItems(); });
                catButtons.Add(go);
            }
            MarkCategory();
        }

        void MarkCategory()
        {
            for (int i = 0; i < catButtons.Count; i++) { var s = Child(catButtons[i], "Selected"); if (s != null) s.SetActive(i == catIndex); }
        }

        void RebuildItems()
        {
            foreach (var c in cards) Destroy(c);
            cards.Clear();
            if (list == null || cardTemplate == null) return;
            var cats = Categories(); if (cats.Count == 0) return;
            var cat = cats[Mathf.Clamp(catIndex, 0, cats.Count - 1)];
            int owned = 0;
            switch (cat.type)
            {
                case CatType.Weapon:
                    string on = GunSkins.Equipped(cat.weaponKey);
                    AddCard(cat.icon, defaultName, null, on == "", () => GunSkins.Equip(cat.weaponKey, ""));
                    foreach (var s in GunSkinCatalog.Current.ForWeapon(cat.weaponKey))
                    {
                        if (!GunSkins.IsOwned(s.id)) continue;
                        owned++; var id = s.id;
                        AddCard(s.icon, s.displayName.ToUpperInvariant(), s.rarity, on == s.id, () => GunSkins.Equip(cat.weaponKey, id));
                    }
                    break;
                case CatType.Cosmetic:
                    var worn = Cosmetic.Worn(cat.kind);
                    var k = cat.kind;
                    AddCard(defaultIcons.Length > (int)k ? defaultIcons[(int)k] : null, defaultName, null, worn == null, () => Cosmetic.Wear(k, ""));
                    foreach (var item in CosmeticCatalog.Current.OfKind(k))
                    {
                        if (item.kind == CosmeticKind.Badge || !Cosmetic.IsOwned(item.id)) continue;
                        owned++; var id = item.id;
                        AddCard(item.icon, item.displayName.ToUpperInvariant(), item.rarity, worn == item, () => Cosmetic.Wear(k, id));
                    }
                    break;
                case CatType.Avatar:
                    var pics = ProgressConfig.Current.avatars;
                    for (int i = 0; i < pics.Length; i++)
                    {
                        if (!AvatarShop.IsOwned(i)) continue;
                        owned++; int a = i;
                        AddCard(pics[i], "", AvatarShop.IsFree(i) ? (SkinRarity?)null : AvatarShop.RarityOf(i), PlayerProfile.Avatar == i, () => { PlayerProfile.Avatar = a; return true; });
                    }
                    break;
            }
            if (emptyNote != null) emptyNote.gameObject.SetActive(owned == 0 && cat.type != CatType.Avatar);
            if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        }

        void AddCard(Sprite pic, string title, SkinRarity? rarity, bool isWorn, Func<bool> wear)
        {
            var go = Instantiate(cardTemplate, list);
            go.SetActive(true);
            cards.Add(go);
            var plate = go.GetComponent<Image>();
            if (plate != null && rarityTiles.Length > 0)
            {
                var tile = rarityTiles[Mathf.Min(rarity.HasValue ? (int)rarity.Value : 0, rarityTiles.Length - 1)];
                if (tile != null) { plate.sprite = tile; plate.type = Image.Type.Simple; plate.color = Color.white; }
            }
            var icon = Find<Image>(go, "Icon");
            if (icon != null) { icon.sprite = pic; icon.enabled = pic != null; icon.preserveAspect = true; icon.color = Color.white; }
            var name = Find<Text>(go, "Name"); if (name != null) name.text = title;
            var rt = Find<Text>(go, "Rarity");
            if (rt != null)
            {
                rt.text = rarity.HasValue ? rarityNames[(int)rarity.Value] : "";
                if (rarity.HasValue) rt.color = GunSkinCatalog.Current.ColorOf(rarity.Value);
            }
            var lockMark = Child(go, "Lock"); if (lockMark != null) lockMark.SetActive(false);
            var wornMark = Child(go, "Worn"); if (wornMark != null) wornMark.SetActive(isWorn);
            var button = Find<Button>(go, "Button");
            if (button != null)
            {
                button.interactable = !isWorn;
                button.onClick.AddListener(() => { if (wear()) { MenuSounds.Item(); RebuildItems(); } });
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
