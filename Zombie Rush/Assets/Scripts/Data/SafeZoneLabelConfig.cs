using UnityEngine;

namespace ZombieRush.Data
{
    /// Tuning for the floating BASE emblem over the base (SafeZoneLabel): the base's name and emblem in a ring that
    /// is also the base power meter (BaseGates pit stop), with a status line under it.
    [CreateAssetMenu(fileName = "SafeZoneLabelConfig", menuName = "Zombie Rush/Safe Zone Label Config")]
    public class SafeZoneLabelConfig : ScriptableObject
    {
        [Header("Text")]
        [Tooltip("The base's name under the emblem.")]
        public string text = "BASE";
        public Color textColor = new Color(0.86f, 0.97f, 1f, 1f);
        public Color outlineColor = new Color(0f, 0.04f, 0.08f, 0.9f);
        [Tooltip("Dark glass disc behind the emblem, so it reads against the sky.")]
        public Color panelColor = new Color(0.03f, 0.05f, 0.07f, 0.75f);
        [Tooltip("Not used by the emblem (kept for older builds of the label).")]
        public Color accentColor = new Color(0.2f, 1f, 0.35f, 0.9f);

        [Header("Status line")]
        [Tooltip("Before the fight and with the gates off. Leave a status text empty to hide the line in that state (normal power shows nothing; only LOW and DOWN warn).")]
        public string statusSafe = "";
        [Tooltip("{0} = base power left, percent.")]
        public string statusPower = "";
        public string statusLow = "POWER LOW {0}%";
        public string statusDown = "POWER DOWN";

        [Header("State colours (ring, glow, emblem)")]
        public Color safeColor = new Color(0.35f, 0.85f, 1f, 1f);
        public Color lowColor = new Color(1f, 0.55f, 0.15f, 1f);
        public Color downColor = new Color(1f, 0.2f, 0.18f, 1f);
        [Tooltip("The empty part of the power ring.")]
        [Range(0f, 1f)] public float trackAlpha = 0.18f;

        [Header("Motion")]
        [Tooltip("Outer ring turn, degrees a second (normal and with the power low or down).")]
        public float spinSpeed = 12f;
        public float spinSpeedAlarm = 60f;
        [Tooltip("Glow pulses a second, and its alpha range.")]
        public float glowPulse = 0.6f;
        public Vector2 glowAlpha = new Vector2(0.25f, 0.6f);
        [Tooltip("How hard the emblem glitches (flicker and jitter) with the power low; down glitches twice as hard.")]
        [Range(0f, 1f)] public float glitch = 0.35f;
        [Tooltip("Emblem jitter in canvas units at full glitch.")]
        public float glitchJitter = 14f;

        [Header("Placement")]
        [Tooltip("Metres above the top of the base building.")]
        public float heightAboveRoof = 6f;
        [Tooltip("Turn only around the vertical axis (stays upright), instead of tilting to face the camera fully.")]
        public bool uprightOnly = true;
        public float bobHeight = 0.3f;
        public float bobSpeed = 1.1f;

        [Header("Size")]
        [Tooltip("Height of the emblem in metres at its normal size.")]
        public float worldHeight = 6f;
        [Tooltip("Never smaller than this share of the screen height (stays readable from across the map).")]
        [Range(0f, 0.5f)] public float minScreenShare = 0.06f;
        [Tooltip("Never bigger than this share of the screen height (when standing right under it).")]
        [Range(0.05f, 1f)] public float maxScreenShare = 0.2f;

        [Header("Fade")]
        [Tooltip("Fully hidden beyond this many metres from the camera.")]
        public float maxDistance = 320f;
        [Tooltip("Fades out over this many metres before maxDistance.")]
        public float fadeBand = 60f;
    }
}
