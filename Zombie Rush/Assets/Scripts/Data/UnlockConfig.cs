using System;
using UnityEngine;

namespace ZombieRush.Data
{
    /// Which guns and the grenades open on which wave of a match (Resources/ZombieRush/Progress/UnlockConfig).
    /// Every match starts with the pistol only; a gun listed here opens on the base wall racks in the break before
    /// its wave (once the wave before it is cleared). Guns not listed are open from the start.
    [CreateAssetMenu(fileName = "UnlockConfig", menuName = "Zombie Rush/Unlock Config")]
    public class UnlockConfig : ScriptableObject
    {
        public const string ResourcePath = "ZombieRush/Progress/UnlockConfig";

        [Serializable]
        public struct GunUnlock
        {
            public WeaponData weapon;
            [Tooltip("The wave it opens for: takeable from the break before this wave.")]
            public int wave;
        }

        public GunUnlock[] guns = Array.Empty<GunUnlock>();
        [Tooltip("The wave the grenades open for (0 = from the start).")]
        public int grenadeWave = 2;

        [Header("Text")]
        [Tooltip("Notice when a gun opens: {0} the gun.")]
        public string gunOpenedText = "{0} UNLOCKED  ·  TAKE IT FROM THE BASE WALL";
        public string grenadesOpenedText = "GRENADES UNLOCKED  ·  TAKE THEM FROM THE BASE WALL";
        [Tooltip("Trying to take a locked gun: {0} the gun, {1} the wave.")]
        public string gunLockedText = "{0} UNLOCKS AT WAVE {1}";
        [Tooltip("Trying to take or throw grenades while locked: {0} the wave.")]
        public string grenadesLockedText = "GRENADES UNLOCK AT WAVE {0}";
        [Tooltip("Label on a locked rack: {0} the wave.")]
        public string rackLockedLabel = "UNLOCKS AT WAVE {0}";
        [Tooltip("Guide arrow label on an opened rack.")]
        public string rackArrow = "NEW GUN";
        public string grenadeArrow = "GRENADES";

        /// The wave a gun opens for (0 = open from the start).
        public int WaveFor(WeaponData weapon)
        {
            if (weapon != null)
                foreach (var g in guns) if (g.weapon == weapon) return Mathf.Max(0, g.wave);
            return 0;
        }

        static UnlockConfig current;
        public static UnlockConfig Current
        {
            get
            {
                if (current != null) return current;
                current = Resources.Load<UnlockConfig>(ResourcePath);
                if (current == null) { current = CreateInstance<UnlockConfig>(); current.hideFlags = HideFlags.HideAndDontSave; }
                return current;
            }
        }
    }
}
