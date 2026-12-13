using System;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// A skin's heavy part: the materials (and through them the textures) it puts on the gun. It lives in a download
    /// pack, not in the game install: one Addressables asset per skin, address = the skin id, label = its pack's label.
    /// `materials[i]` replaces the skin's `swaps[i].from`. Made by SkinSetupTools / SkinPackTools.
    [CreateAssetMenu(fileName = "Look_", menuName = "Zombie Rush/Gun Skin Look")]
    public class GunSkinLook : ScriptableObject
    {
        [Tooltip("Same order as the skin's swaps: materials[i] replaces swaps[i].from.")]
        public Material[] materials = Array.Empty<Material>();
    }
}
