using System;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// Kinds of cosmetic that are not gun skins (gun skins are GunSkin assets).
    public enum CosmeticKind { Badge, Banner, TurretSkin, GrenadeSkin }

    /// One badge (profile icon), banner (profile / results backdrop), turret skin or grenade skin.
    /// Listed in CosmeticCatalog (Resources/ZombieRush/Cosmetics/CosmeticCatalog), owned and worn through Cosmetic.
    [CreateAssetMenu(fileName = "Cosmetic_", menuName = "Zombie Rush/Cosmetic Item")]
    public class CosmeticItem : ScriptableObject
    {
        [Tooltip("Saved id, never change it once players own it: <kind>.<name>, e.g. badge.gasmask.")]
        public string id;
        public string displayName;
        public CosmeticKind kind;
        public SkinRarity rarity = SkinRarity.Common;
        [Tooltip("Card picture (badges: the badge itself).")]
        public Sprite icon;
        [Tooltip("Banners: the wide picture shown behind the player's name.")]
        public Sprite art;
        [Tooltip("Turret / grenade skins: replacement for each of the model's materials, matched by index to `from`.")]
        public Material[] from = Array.Empty<Material>();
        public Material[] to = Array.Empty<Material>();
        [Header("Sold in the STORE (0 = not for that currency)")]
        public int coinPrice;
        public int gemPrice;
        [Tooltip("Shown under the name in the pass and the inventory, e.g. SEASON 1 · TOXIC OUTBREAK.")]
        public string note;

        public Material SwapFor(Material original)
        {
            if (original == null) return null;
            for (int i = 0; i < from.Length && i < to.Length; i++)
                if (from[i] == original) return to[i];
            return null;
        }
    }
}
