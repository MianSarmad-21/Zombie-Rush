using System;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    public enum SkinRarity { Common, Rare, Epic, Legendary }
    public enum SkinGlow { None, Pulse, Flicker }
    /// Embers: soft glowing specks drifting up, a fire burst at the muzzle. Sparks: fast bright streaks, an electric burst.
    public enum SkinParticles { None, Embers, Sparks }
    /// Burn: the zombie bursts into flames, smoke and embers and is left charred. Zap: lightning arcs and sparks, left scorched.
    public enum SkinKill { None, Burn, Zap }

    /// A legendary skin's effects (GunSkinFx plays them). Colours may go above 1 to glow.
    [Serializable]
    public class SkinFx
    {
        public bool enabled;

        [Header("Glow on the gun (the skin material's own emission, animated)")]
        public SkinGlow glow = SkinGlow.None;
        [Tooltip("Emission strength range, as a multiple of the material's emission colour.")]
        public float glowMin = 0.5f, glowMax = 1.4f;
        [Tooltip("Pulses or flickers per second.")]
        public float glowSpeed = 1.5f;

        [Header("Particles coming off the gun")]
        public SkinParticles particles = SkinParticles.None;
        [ColorUsage(true, true)] public Color particleColor = Color.white;
        [Tooltip("Particles per second while the gun is out.")]
        public float particleRate = 10f;
        [Tooltip("Particle size in metres.")]
        public float particleSize = 0.008f;
        public float particleLife = 0.9f;
        [Tooltip("Metres per second (up for embers, outwards for sparks).")]
        public float particleSpeed = 0.12f;

        [Header("Shots (alpha 0 = the game's default)")]
        [ColorUsage(true, true)] public Color muzzleColor = Color.clear;
        [Tooltip("Particles in the muzzle burst of each shot.")]
        public int muzzleCount = 10;
        public float muzzleSize = 0.04f;
        [ColorUsage(true, true)] public Color tracerColor = Color.clear;

        [Header("Kill effect (zombies killed with this skin)")]
        public SkinKill kill = SkinKill.None;
        [ColorUsage(true, true)] public Color killColor = Color.white;
        [Tooltip("What the body is tinted to (charred or scorched).")]
        public Color killTint = new Color(0.12f, 0.1f, 0.09f, 1f);
        [Tooltip("Seconds the effect runs.")]
        public float killTime = 1.4f;
        [Tooltip("Strength of the light it gives off (0 = none).")]
        public float killLight = 3f;
    }

    /// One gun skin: how it shows in the shop, what it costs, and which of the gun's materials it replaces.
    /// Made by SkinSetupTools from the Blender skins (Blender/gun_skins.py), listed in GunSkinCatalog.
    [CreateAssetMenu(fileName = "Skin_", menuName = "Zombie Rush/Gun Skin")]
    public class GunSkin : ScriptableObject
    {
        [Serializable]
        public struct MaterialSwap
        {
            [Tooltip("A material the gun uses in its default look. What replaces it is in the skin's download pack (GunSkinLook).")]
            public Material from;
        }

        [Tooltip("Saved id, never change it once players own the skin: <weapon>.<name>, e.g. pistol.desertcamo.")]
        public string id;
        public string displayName;
        [Tooltip("Which gun it is for: pistol, rifle, shotgun.")]
        public string weaponKey;
        public Sprite icon;
        public SkinRarity rarity = SkinRarity.Common;
        [Tooltip("Download pack its look comes in (a GunSkinCatalog.packs id), e.g. inferno.")]
        public string pack;

        [Header("How it is unlocked (0 / empty = not this way)")]
        public int coinPrice;
        public int gemPrice;
        [Tooltip("Real-money store product id.")]
        public string productId;
        [Tooltip("Unlocked for free at this player level.")]
        public int unlockLevel;

        [Header("Look (the replacement materials are in the pack: GunSkinLook, address = id)")]
        public MaterialSwap[] swaps = Array.Empty<MaterialSwap>();

        [Header("Legendary effects")]
        public SkinFx fx = new SkinFx();

        public bool HasFx => fx != null && fx.enabled;

        /// The skin's material for `original`, or null when it doesn't replace it or its pack's look isn't loaded yet.
        public Material SwapFor(Material original)
        {
            if (original == null) return null;
            var look = SkinPacks.Look(id);
            if (look == null) return null;
            for (int i = 0; i < swaps.Length && i < look.materials.Length; i++)
                if (swaps[i].from == original) return look.materials[i];
            return null;
        }
    }
}
