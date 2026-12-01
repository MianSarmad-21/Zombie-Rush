using UnityEngine;

namespace ZombieRush.Data
{
    /// The safe base's UV perimeter: why zombies never get in. UV floodlights on the yard wall and light curtains across
    /// the gates, fed by the generators outside the wall, light a strip round the base; the dead burn in it, so they wait
    /// just outside the light, and any that step in flinch back smoking. The safe zone is the wall line plus that strip
    /// (SafeBase.outline + lightBand). Used by SafeBase, ZombieAI, UVPerimeter and the editor tool SafeZoneUVTools.
    [CreateAssetMenu(fileName = "SafeZoneUVConfig", menuName = "Zombie Rush/Safe Zone UV Config")]
    public class SafeZoneUVConfig : ScriptableObject
    {
        [Header("Zone")]
        [Tooltip("Metres the UV light reaches past the yard wall line. The safe zone ends here: players in it are protected " +
                 "and can't fire, zombies never come in.")]
        public float lightBand = 1.2f;
        [Tooltip("Metres the outline sits past the wall's outer face (so a zombie's capsule stops clear of the stone).")]
        public float wallClearance = 0.3f;

        [Header("Zombies at the light")]
        [Tooltip("A zombie this close to the light's edge (metres, outside it) flinches back.")]
        public float flinchDepth = 0.5f;
        [Tooltip("How hard the light throws a zombie back (m/s, flat).")]
        public float pushBack = 4.5f;
        [Tooltip("Seconds the flinch slows the zombie.")]
        public float stagger = 0.7f;
        [Tooltip("Seconds before the same zombie flinches again.")]
        public float flinchCooldown = 1.4f;
        [Tooltip("Zombies waiting for players inside stand this far outside the light (metres, plus up to waitSpread).")]
        public float waitDistance = 2.0f;
        public float waitSpread = 1.2f;

        [Header("Burn effect")]
        [Tooltip("Zombies within this many metres outside the light smoke and sizzle (every machine draws it).")]
        public float burnRange = 0.15f;
        public float burnCooldown = 1.1f;
        public Color smokeColor = new Color(0.42f, 0.36f, 0.5f, 0.6f);
        public Color sparkColor = new Color(0.75f, 0.45f, 1f, 1f);
        public AudioClip sizzle;
        [Range(0f, 1f)] public float sizzleVolume = 0.8f;

        [Header("Light")]
        [Tooltip("UV violet: lamp lenses, light curtains, ground glow and the real lights.")]
        public Color uvColor = new Color(0.55f, 0.22f, 1f, 1f);
        [Tooltip("Lens glow (HDR multiplier on uvColor).")]
        public float lensGlow = 6f;
        [Tooltip("Real spot lights: intensity and range (only the gate lamps carry one, for phones).")]
        public float lightIntensity = 9f;
        public float lightRange = 11f;
        public float spotAngle = 75f;
        [Tooltip("Lamp flicker: share of the brightness and speed.")]
        [Range(0f, 0.5f)] public float flicker = 0.06f;
        public float flickerSpeed = 7f;

        [Header("Gate curtains and ground strip")]
        [Range(0f, 1f)] public float curtainAlpha = 0.28f;
        [Tooltip("Curtain shimmer: pulses per second and how much it pulses.")]
        public float curtainPulse = 0.8f;
        [Range(0f, 1f)] public float curtainPulseAmount = 0.25f;
        public float curtainHeight = 3.2f;
        [Range(0f, 1f)] public float groundAlpha = 0.55f;

        [Header("Lamps on the wall")]
        [Tooltip("Metres between lamps along the wall.")]
        public float lampSpacing = 9f;
        [Tooltip("Lamp height over the wall's foot (sits on the coping).")]
        public float lampHeight = 2.3f;
        [Tooltip("Lamps tip down this many degrees to light the strip outside the wall.")]
        public float lampTilt = 55f;

        [Header("Text")]
        public string noticeTitle = "SAFE BASE";
        public string noticeInside = "UV PERIMETER  ·  ZOMBIES CAN'T GET IN  ·  NO FIRING HERE";
        public string noticeStart = "UV PERIMETER IS UP  ·  GEAR UP  ·  STEP OUT TO FIGHT";
    }
}
