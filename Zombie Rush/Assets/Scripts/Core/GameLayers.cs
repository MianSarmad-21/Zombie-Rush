using UnityEngine;
using ZombieRush.Data;

namespace ZombieRush.Core
{
    /// Physics layer masks used in code. Layer names come from PerformanceConfig.
    public static class GameLayers
    {
        static int zombie = int.MinValue;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { zombie = int.MinValue; }

        /// The zombie layer index, or -1 when the layer is missing from Tags and Layers.
        public static int Zombie
        {
            get
            {
                if (zombie == int.MinValue) zombie = LayerMask.NameToLayer(PerformanceConfig.Current.zombieLayer);
                return zombie;
            }
        }

        public static int ZombieMask => Zombie >= 0 ? 1 << Zombie : 0;

        /// Everything but zombies: ground, walls, props, players. Use it for ground and line-of-sight checks.
        public static int WorldMask => ~ZombieMask;

        /// Puts a zombie's own colliders on the zombie layer (its root holds the CharacterController).
        public static void MakeZombie(GameObject root)
        {
            if (Zombie >= 0) root.layer = Zombie;
        }
    }
}
