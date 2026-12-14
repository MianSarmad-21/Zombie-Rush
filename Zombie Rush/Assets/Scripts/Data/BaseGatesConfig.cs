using UnityEngine;

namespace ZombieRush.Data
{
    /// The base gates: open between waves for a set time, sealed while a wave runs. A player outside at the seal can't
    /// get back in until the wave is cleared; if anyone is still inside at the seal, the generators overload and the power
    /// fence goes dead for that wave (no protection, firing allowed, zombies come in). Players cross the gates with the
    /// gate switches (GateCurrent, GateSwitch). Used by BaseGates, WaveManager, PowerFence, GateCurrent and GateStatusUI.
    [CreateAssetMenu(fileName = "BaseGatesConfig", menuName = "Zombie Rush/Base Gates Config")]
    public class BaseGatesConfig : ScriptableObject
    {
        [Header("Timing")]
        [Tooltip("Off: the old rules (base always open and always safe, WaveManager.breatherDuration between waves).")]
        public bool gatesEnabled = true;
        [Tooltip("Seconds the gates stay open between waves (replaces the breather). Not used in pit-stop mode.")]
        public float openSeconds = 20f;

        [Header("Pit stop (waves back to back)")]
        [Tooltip("On: no open window between waves (the next one starts waveGapSeconds after the last kill); the gates let " +
                 "players in and out any time (no lock-out, the outside switches always work); time spent inside during a " +
                 "wave drains the base power, and at zero the fence fails and zombies get in. Off: the old open-then-seal rules.")]
        public bool pitStop = true;
        [Tooltip("Seconds from the last kill to the next wave's announcement.")]
        public float waveGapSeconds = 1f;
        [Tooltip("Seconds of base power: how long players can stay inside during a wave before the fence fails.")]
        public float powerSeconds = 20f;
        [Tooltip("Seconds of power won back per second while nobody is inside (and between waves).")]
        public float rechargePerSecond = 0.5f;
        [Tooltip("After a failure the power comes back once it has refilled to this share and nobody is inside.")]
        [Range(0f, 1f)] public float restoreShare = 0.3f;
        [Tooltip("At or below this share, with someone inside: the fence flickers and the alarm sounds once a second.")]
        [Range(0f, 1f)] public float lowPowerShare = 0.3f;
        [Tooltip("Seconds between the 'power draining' reminders when a player walks in during a wave.")]
        public float pitStopNoticeGap = 25f;
        [Tooltip("Seconds from the first step out of the base to the gates sealing for wave 1. 0: no window, the gates " +
                 "seal and wave 1 starts as soon as someone steps out.")]
        public float firstWaveOpenSeconds = 0f;
        [Tooltip("The last this-many seconds of an open window: alarm, HUD countdown, lamps flicker.")]
        public float warnSeconds = 10f;

        [Header("Locked out")]
        [Tooltip("A sealed-out player who walks into the zone is put back this many metres outside its edge.")]
        public float pushOutside = 0.4f;
        [Tooltip("Metres above the player's feet the ground at the push-out spot is looked for (and as far below). Keep it low: a tall probe lands on tents and roofs.")]
        public float groundProbeHeight = 1.5f;
        [Tooltip("Metres over the ground the pushed-out player is set down.")]
        public float groundLift = 0.05f;
        [Tooltip("Seconds between 'gates sealed' reminders while a sealed-out player keeps trying the gate.")]
        public float lockedNoticeCooldown = 4f;

        [Header("Power failure (someone inside at the seal)")]
        [Tooltip("Seconds the fence sputters before going dead.")]
        public float powerFailSeconds = 1.8f;
        [Tooltip("Fence brightness while the power is down (0 = dead).")]
        [Range(0f, 1f)] public float powerDownGlow = 0f;
        [Tooltip("The walk map stops at the gate: zombies route to the first walkable spot found stepping out from the base's " +
                 "exit marker (SafeBase/GuideExit) away from the start point, this many metres a step...")]
        public float breachStep = 1f;
        [Tooltip("...looking up to this far out.")]
        public float breachSearch = 20f;
        [Tooltip("A zombie this close to that spot stops routing and walks straight in at the player.")]
        public float breachReach = 2f;
        [Tooltip("Name of the base's exit marker under PlayerBase (made by the base tools for the start guide).")]
        public string exitMarkerName = "GuideExit";

        [Header("Roof climbers (power down, player up high)")]
        [Tooltip("A player in the base standing this many metres above the gate's walk-map spot is out of the zombies' reach " +
                 "(hall roof, helipad, decks).")]
        public float roofHeight = 2.5f;
        [Tooltip("Seconds a player stays out of reach before zombies start climbing up to them.")]
        public float roofClimbDelay = 4f;
        [Tooltip("Seconds between climbs.")]
        public float roofClimbCooldown = 5f;
        [Tooltip("Zombies that climb up each time.")]
        public int roofClimbers = 2;
        [Tooltip("They climb out this many metres from the player (min, max).")]
        public Vector2 roofClimbDistance = new Vector2(2.5f, 5f);
        [Tooltip("A climb spot must be within this many metres of the player's height (same deck).")]
        public float roofSurfaceTolerance = 1f;
        [Tooltip("Zombies already this close to the player are left alone.")]
        public float roofLeaveNear = 6f;
        [Tooltip("Spots tried round the player for each climber.")]
        public int roofSpotTries = 16;
        [Tooltip("How hard the fence flickers in the warning seconds (share of the brightness).")]
        [Range(0f, 1f)] public float warnFlicker = 0.45f;
        public float warnFlickerSpeed = 18f;

        [Header("Sound")]
        [Tooltip("Played once a second through the warning seconds.")]
        public AudioClip alarm;
        [Range(0f, 1f)] public float alarmVolume = 0.55f;
        public AudioClip powerDown;
        [Range(0f, 1f)] public float powerDownVolume = 0.9f;

        [Header("HUD text")]
        [Tooltip("{0} = time left, m:ss.")]
        public string openFormat = "GATES OPEN  {0}";
        [Tooltip("{0} = seconds left.")]
        public string closingFormat = "GATES CLOSING  {0}";
        public string sealedText = "GATES SEALED";
        public string powerDownText = "POWER DOWN";
        [Tooltip("Pit stop: {0} = base power left, percent.")]
        public string powerFormat = "BASE POWER  {0}%";
        [Tooltip("Pit stop, power low: {0} = percent.")]
        public string powerLowFormat = "POWER LOW  {0}%";
        [Tooltip("HUD pill pulses this many times a second while the gates are closing or the power is down.")]
        public float hudPulseSpeed = 2.5f;
        [Tooltip("How far the pill fades on each pulse (share of full).")]
        [Range(0f, 1f)] public float hudPulseDepth = 0.45f;
        [Tooltip("Seconds the pill fades in or out.")]
        public float hudFadeSeconds = 0.25f;

        [Header("Notices")]
        public string noticeOpenTitle = "GATES OPEN";
        [Tooltip("{0} = seconds the gates stay open.")]
        public string noticeOpenSub = "{0}s TO RESUPPLY  ·  BE OUT BEFORE THEY SEAL";
        public string noticeSealedTitle = "GATES SEALED";
        public string noticeSealedSub = "NO WAY IN UNTIL THE WAVE IS CLEARED";
        public string noticePowerTitle = "FENCE POWER DOWN";
        public string noticePowerSub = "GENERATORS OVERLOADED  ·  THE BASE IS NOT SAFE";
        public string noticeLockedTitle = "GATES SEALED";
        public string noticeLockedSub = "CLEAR THE WAVE TO GET BACK IN";
        public string noticePitStopTitle = "BASE POWER DRAINING";
        public string noticePitStopSub = "GRAB WHAT YOU NEED  ·  GET BACK OUT BEFORE THE FENCE FAILS";
        public string noticePowerBackTitle = "FENCE POWER RESTORED";
        public string noticePowerBackSub = "THE BASE IS SAFE AGAIN";
    }
}
