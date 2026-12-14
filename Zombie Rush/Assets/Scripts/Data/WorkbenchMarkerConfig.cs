using UnityEngine;

namespace ZombieRush.Data
{
    /// Settings for the floating sign over the base workbench and the glowing ring on the floor around it
    /// (UI/WorkbenchMarker.cs). Asset: Assets/Data/WorkbenchMarkerConfig.asset.
    [CreateAssetMenu(menuName = "Zombie Rush/Workbench Marker Config", fileName = "WorkbenchMarkerConfig")]
    public class WorkbenchMarkerConfig : ScriptableObject
    {
        [Header("Text")]
        [Tooltip("Label on the sign while nothing is affordable.")]
        public string idleText = "UPGRADES";
        [Tooltip("Label while the player has the scrap for an upgrade.")]
        public string readyText = "UPGRADE READY";

        [Header("Colours")]
        [Tooltip("Ring, icon glow and floor ring while nothing is affordable (the bench light's neon cyan).")]
        public Color idleColor = new Color(0.35f, 0.85f, 1f, 1f);
        [Tooltip("The same while an upgrade is affordable (the HUD's UPGRADE READY gold).")]
        public Color readyColor = new Color(0.94f, 0.78f, 0.37f, 1f);
        [Tooltip("Icon and label colour.")]
        public Color iconColor = new Color(1f, 0.95f, 0.85f, 1f);

        [Header("Motion")]
        [Tooltip("Bob height, metres, and bobs per second.")]
        public float bobHeight = 0.06f;
        public float bobSpeed = 0.5f;
        [Tooltip("Pulses per second, idle and when an upgrade is ready.")]
        public float idlePulseSpeed = 0.6f;
        public float readyPulseSpeed = 1.6f;
        [Tooltip("Glow alpha at the bottom and the top of a pulse, idle and ready.")]
        public Vector2 idleGlow = new Vector2(0.25f, 0.6f);
        public Vector2 readyGlow = new Vector2(0.5f, 1f);
        [Tooltip("Sign scale at the top of a ready pulse (1 = no growth).")]
        public float readyPulseScale = 1.08f;

        [Header("Distance")]
        [Tooltip("The sign shows within this flat distance of the player, metres.")]
        public float showDistance = 40f;
        [Tooltip("Within this distance the sign is its built size; further away it grows so it stays readable.")]
        public float fullSizeDistance = 6f;
        [Tooltip("The most it grows with distance.")]
        public float maxDistanceScale = 1.8f;
        [Tooltip("Sign alpha while the player stands at the bench (its own prompt shows then).")]
        [Range(0f, 1f)] public float atBenchAlpha = 0f;
        [Tooltip("Seconds to fade between states.")]
        public float fadeTime = 0.25f;

        [Header("Floor ring")]
        [Tooltip("Floor ring alpha at the bottom and the top of a pulse.")]
        public Vector2 floorGlow = new Vector2(0.35f, 0.85f);

        [Header("Layout (used when the marker is built: Zombie Rush > UI > Build Workbench Marker)")]
        [Tooltip("Height of the sign's bottom edge above the workbench's floor, metres (clear of the table top; the sign grows upward from it).")]
        public float signBottom = 1.6f;
        [Tooltip("The sign sits this far in front of the bench's middle, metres (off the wall, so turning to face the camera never cuts it).")]
        public float signForward = 0.6f;
        [Tooltip("The sign's built height in the world, metres (disc and plate).")]
        public float signWorldHeight = 0.85f;
        [Tooltip("The floor ring sits this far in front of the bench (where the player stands), metres.")]
        public float floorRingOffset = 1.3f;
        [Tooltip("Floor ring diameter, metres, and its height over the floor (stops flicker).")]
        public float floorRingDiameter = 1.7f;
        public float floorRingLift = 0.03f;
    }
}
