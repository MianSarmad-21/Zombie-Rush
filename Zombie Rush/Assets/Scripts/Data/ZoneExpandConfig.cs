using UnityEngine;
using UnityEngine.Serialization;

namespace ZombieRush.Data
{
    /// The fight zone opens up as the match goes on: it starts at ZoneManager.minRadius and grows one step
    /// after every few cleared waves, up to ZoneManager.maxRadius. Nobody pays for it.
    [CreateAssetMenu(fileName = "ZoneExpandConfig", menuName = "Zombie Rush/Zone Expand Config")]
    public class ZoneExpandConfig : ScriptableObject
    {
        [Tooltip("The zone grows once after every this many cleared waves (5 = after waves 5, 10, 15 ...).")]
        [FormerlySerializedAs("wavesPerShrink")]
        [Min(1)] public int wavesPerExpand = 5;
        [Tooltip("Expansions it takes to go from the start size (ZoneManager.minRadius) to full size (maxRadius); each one is an equal step. " +
                 "6 with one every 5 waves = full size after wave 30.")]
        [FormerlySerializedAs("shrinksToSmallest")]
        [Min(1)] public int expansionsToFull = 6;
        [Tooltip("How fast the wall moves out, metres per second.")]
        [FormerlySerializedAs("shrinkSpeed")]
        [Min(0.1f)] public float expandSpeed = 5f;
        [Tooltip("Seconds after the wave is cleared before the wall starts moving.")]
        [FormerlySerializedAs("shrinkDelay")]
        [Min(0f)] public float expandDelay = 1.5f;

        [Header("Messages")]
        [Tooltip("Shown as the last wave before an expansion is announced.")]
        public string warnMessage = "ZONE EXPANDS AFTER THIS WAVE";
        [Tooltip("Shown when the wall starts moving out. {0} = the new radius in metres.")]
        [FormerlySerializedAs("shrinkMessage")]
        public string expandMessage = "ZONE EXPANDING  ·  {0:0} M";

        static ZoneExpandConfig defaults;

        /// Fallback when no asset is assigned, so gameplay code never needs its own copy of these numbers.
        public static ZoneExpandConfig Defaults
        {
            get
            {
                if (defaults == null)
                {
                    defaults = CreateInstance<ZoneExpandConfig>();
                    defaults.hideFlags = HideFlags.HideAndDontSave;
                }
                return defaults;
            }
        }
    }
}
