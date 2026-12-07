using UnityEngine;
using UnityEngine.Serialization;

namespace ZombieRush.Data
{
    /// The safe base's power fence: why zombies never get in. Live wires on insulator posts run along the yard wall and a
    /// crackling current fills each gate, fed by the generators outside the wall. The dead get zapped at the wall, so they
    /// wait just outside; any that step up to it are thrown back in sparks. Players cross a gate with its switches: the one
    /// inside cuts the gate's current to walk out, the one outside to walk in (only while the gates are open between
    /// waves); the current comes back once the player is through, or after switchOffSeconds. The safe zone is the wall line
    /// plus shockReach (SafeBase.outline). Used by SafeBase, ZombieAI, PowerFence, GateCurrent, GateSwitch and the editor
    /// tool PowerFenceTools.
    [CreateAssetMenu(fileName = "SafeZonePowerConfig", menuName = "Zombie Rush/Safe Zone Power Config")]
    public class SafeZonePowerConfig : ScriptableObject
    {
        [Header("Zone")]
        [Tooltip("Metres the fence's shock reaches past the yard wall line. The safe zone ends here: players in it are " +
                 "protected and can't fire, zombies never come in.")]
        [FormerlySerializedAs("lightBand")] public float shockReach = 0.6f;
        [Tooltip("Metres the outline sits past the wall's outer face (so a zombie's capsule stops clear of the stone).")]
        public float wallClearance = 0.3f;

        [Header("Zombies at the fence")]
        [Tooltip("A zombie this close to the zone's edge (metres, outside it) is zapped back.")]
        public float flinchDepth = 0.5f;
        [Tooltip("How hard the shock throws a zombie back (m/s, flat).")]
        public float pushBack = 4.5f;
        [Tooltip("Seconds the shock slows the zombie.")]
        public float stagger = 0.7f;
        [Tooltip("Seconds before the same zombie is zapped again.")]
        public float flinchCooldown = 1.4f;
        [Tooltip("Zombies waiting for players inside stand this far outside the zone (metres, plus up to waitSpread).")]
        public float waitDistance = 2.0f;
        public float waitSpread = 1.2f;

        [Header("Shock effect")]
        [Tooltip("Zombies within this many metres outside the zone spark and buzz (every machine draws it).")]
        [FormerlySerializedAs("burnRange")] public float shockRange = 0.15f;
        [FormerlySerializedAs("burnCooldown")] public float shockCooldown = 1.1f;
        public Color smokeColor = new Color(0.45f, 0.47f, 0.5f, 0.55f);
        public Color sparkColor = new Color(0.65f, 0.9f, 1f, 1f);
        [FormerlySerializedAs("sizzle")] public AudioClip zap;
        [FormerlySerializedAs("sizzleVolume")] [Range(0f, 1f)] public float zapVolume = 0.8f;
        [Tooltip("Metres a zap can be heard.")]
        public float zapDistance = 25f;

        [Header("Current (gate arcs, wire crackles)")]
        [Tooltip("Electric blue-white of every arc, wire and glow.")]
        public Color currentColor = new Color(0.4f, 0.75f, 1f, 1f);
        [Tooltip("Arc brightness (HDR multiplier on currentColor; bloom picks it up).")]
        public float arcGlow = 1.6f;
        public float arcWidth = 0.09f;
        [Tooltip("Points along each gate arc (more = more jagged).")]
        public int arcPoints = 14;
        [Tooltip("How far an arc's points jump sideways (metres).")]
        public float arcJitter = 0.14f;
        [Tooltip("Seconds between arc reshapes.")]
        public float arcRefresh = 0.05f;
        [Tooltip("Heights of the gate arcs over the ground (metres): one arc per insulator on the gate pylons " +
                 "(Blender/power_fence_build.py PYLON_INSULATORS).")]
        public float[] gateArcHeights = { 0.35f, 0.8f, 1.25f, 1.7f, 2.15f };
        [Tooltip("Share of the arc brightness that flickers.")]
        [Range(0f, 1f)] public float arcFlicker = 0.35f;
        [Tooltip("The gate's glow light (one per gate, no shadows).")]
        public float gateLightIntensity = 2f;
        public float gateLightRange = 5f;
        public AudioClip hum;
        [Range(0f, 1f)] public float humVolume = 0.35f;
        [Tooltip("Metres the gate hum carries.")]
        public float humDistance = 14f;

        [Header("Wall wires")]
        [Tooltip("Metres between the insulator posts on the wall top.")]
        public float postSpacing = 6f;
        [Tooltip("Post sits this far in from the wall's outer line (metres).")]
        public float postInset = 0.15f;
        [Tooltip("Heights of the live wires over the coping (Blender/power_fence_build.py POST_INSULATORS).")]
        public float[] wireHeights = { 0.42f, 0.78f };
        [Tooltip("Wires run this far out from the post's centre (the insulator tips).")]
        public float wireOffset = 0.09f;
        [Tooltip("How far a wire sags midway between posts (metres).")]
        public float wireSag = 0.04f;
        public float wireWidth = 0.05f;
        [Range(0f, 1f)] public float wireAlpha = 0.6f;
        [Tooltip("Wire texture repeats per metre, and how fast its pulses run along (repeats per second).")]
        public float wireTiling = 0.35f;
        public float wireScroll = 0.6f;
        [Tooltip("Seconds between little crackles jumping between the wall wires (min, max).")]
        public Vector2 crackleEvery = new Vector2(0.8f, 2.5f);
        [Tooltip("Seconds a crackle lasts.")]
        public float crackleSeconds = 0.09f;
        [Range(0f, 1f)] public float crackleVolume = 0.25f;

        [Header("Gate switches")]
        [Tooltip("Seconds a switched-off gate stays off if the player doesn't go through.")]
        public float switchOffSeconds = 5f;
        [Tooltip("The last this-many seconds of a switched-off gate: the arcs sputter back.")]
        public float switchWarnSeconds = 1.5f;
        [Tooltip("How close (metres, flat) the player stands to use a switch.")]
        public float switchUseDistance = 1.6f;
        [Tooltip("Switch box height over the ground, and how far beside the gate's pillar it sits (metres).")]
        public float switchHeight = 1.25f;
        public float switchBeside = 0.45f;
        [Tooltip("The current's line sits this far inside the wall's outer line (metres).")]
        public float gateLineInset = 0.3f;
        [Tooltip("A player this close to the gate's current (metres either side) while it is live gets zapped back...")]
        public float blockDepth = 0.45f;
        [Tooltip("...this far back the way they came (metres).")]
        public float shockPushBack = 0.9f;
        [Tooltip("Camera shake when the player walks into a live gate (CameraShake amount).")]
        public float shockShake = 0.35f;
        [Tooltip("The player who cut the current is through once this far past it (metres): the current comes back.")]
        public float passThrough = 1.0f;
        [Tooltip("Lever angle between on and off (degrees; the sign picks the way it drops) and how fast it moves (degrees a second).")]
        public float leverAngle = 70f;
        public float leverSpeed = 500f;
        [Tooltip("Switch lamp: red while the gate is live, green while it is off (HDR multiplier).")]
        public Color lampLive = new Color(1f, 0.22f, 0.12f);
        public Color lampOff = new Color(0.2f, 1f, 0.3f);
        public float lampGlow = 4f;
        public AudioClip switchSound;
        [Range(0f, 1f)] public float switchVolume = 0.8f;
        public AudioClip powerUpSound;
        [Range(0f, 1f)] public float powerUpVolume = 0.6f;
        [Tooltip("Seconds between 'live current' notices when the player keeps walking into a gate.")]
        public float shockNoticeCooldown = 3f;

        [Header("Text")]
        public string noticeTitle = "SAFE BASE";
        public string noticeInside = "POWER FENCE  ·  ZOMBIES CAN'T GET IN  ·  NO FIRING HERE";
        public string noticeStart = "FENCE IS LIVE  ·  GEAR UP  ·  USE THE GATE SWITCH TO GO OUT";
        [Tooltip("Switch prompt with a keyboard; {0} is the interact key.")]
        public string promptKey = "[{0}]  CUT THE GATE CURRENT";
        public string promptTouch = "TAP  ·  CUT THE GATE CURRENT";
        public string promptOff = "CURRENT OFF  ·  GO THROUGH";
        public string promptSealed = "GATES SEALED  ·  CLEAR THE WAVE";
        public string promptNoPower = "NO POWER";
        public string noticeShockTitle = "LIVE CURRENT";
        public string noticeShockSub = "USE THE SWITCH BESIDE THE GATE";
    }
}
