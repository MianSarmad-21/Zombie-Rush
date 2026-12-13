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

        /// A download pack: one theme's skins for every gun (their looks), fetched from Unity Cloud Content Delivery.
        [Serializable]
        public class SkinPack
        {
            [Tooltip("Id the skins name in GunSkin.pack, e.g. inferno.")]
            public string id;
            [Tooltip("Name in the shop, e.g. INFERNO.")]
            public string displayName;
        }

        [Header("Download packs (Addressables label = labelPrefix + id)")]
        public SkinPack[] packs = Array.Empty<SkinPack>();
        public string labelPrefix = "skinpack_";

        [Header("Download host (used by the editor's Skin Packs tools, baked into the build)")]
        [Tooltip("Where the game downloads packs from, in the background. [BuildTarget] becomes Android, StandaloneWindows64...: one GitHub release per platform, tag = that name.")]
        public string packHostUrl = "https://github.com/MianSarmad-21/zombie-rush-skins/releases/download/[BuildTarget]";
        [Tooltip("Fixed pack-list name (catalog_<this>), so re-uploaded packs reach games already installed.")]
        public string packListVersion = "skins";

        public string LabelOf(string packId) => labelPrefix + packId;

        public SkinPack Pack(string packId)
        {
            foreach (var p in packs)
                if (p != null && p.id == packId) return p;
            return null;
        }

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
