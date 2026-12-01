using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// Every gun skin in the game (Resources/ZombieRush/Skins/GunSkinCatalog), and the rarity colours the shop uses.
    [CreateAssetMenu(fileName = "GunSkinCatalog", menuName = "Zombie Rush/Gun Skin Catalog")]
    public class GunSkinCatalog : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Skins/GunSkinCatalog";

        public GunSkin[] skins = Array.Empty<GunSkin>();

        [Header("Rarity colours (Common, Rare, Epic, Legendary)")]
        public Color[] rarityColors =
        {
            new Color(0.72f, 0.72f, 0.70f), new Color(0.30f, 0.62f, 1.00f), new Color(0.72f, 0.36f, 1.00f), new Color(1.00f, 0.72f, 0.18f),
        };

        public Color ColorOf(SkinRarity r)
        {
            int i = (int)r;
            return rarityColors != null && i < rarityColors.Length ? rarityColors[i] : Color.white;
        }

        public GunSkin[] ForWeapon(string weaponKey)
        {
            var list = new List<GunSkin>();
            foreach (var s in skins)
                if (s != null && string.Equals(s.weaponKey, weaponKey, StringComparison.OrdinalIgnoreCase)) list.Add(s);
            return list.ToArray();
        }

        public GunSkin Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var s in skins)
                if (s != null && s.id == id) return s;
            return null;
        }

        static GunSkinCatalog current;
        public static GunSkinCatalog Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<GunSkinCatalog>(ResourcePath);
                if (current == null) { current = CreateInstance<GunSkinCatalog>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
