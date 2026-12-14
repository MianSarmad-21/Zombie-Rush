using System.Collections.Generic;
using UnityEngine;

namespace ZombieRush.Cosmetics
{
    /// Put on a turret or grenade (and its first-person copy): wears the player's chosen turret / grenade skin by
    /// swapping the matching materials on every renderer below it, and swaps back when the skin is taken off.
    public class CosmeticSkinTarget : MonoBehaviour
    {
        public CosmeticKind kind = CosmeticKind.TurretSkin;

        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();

        void OnEnable()
        {
            Cosmetic.Changed += OnChanged;
            Apply();
        }

        void OnDisable() => Cosmetic.Changed -= OnChanged;

        void OnChanged(CosmeticKind k) { if (k == kind) Apply(); }

        public void Apply()
        {
            var item = Cosmetic.Worn(kind);
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (!originals.TryGetValue(r, out var orig)) { orig = r.sharedMaterials; originals[r] = orig; }
                var mats = (Material[])orig.Clone();
                if (item != null)
                    for (int i = 0; i < mats.Length; i++) { var s = item.SwapFor(mats[i]); if (s != null) mats[i] = s; }
                r.sharedMaterials = mats;
            }
        }
    }
}
