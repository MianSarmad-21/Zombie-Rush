using UnityEngine;

namespace ZombieRush.Data
{
    /// Tuning for the night's mood (AtmosphereDirector): a distant storm, ash in the air and the dead moaning
    /// out in the dark. Every part can be switched off.
    [CreateAssetMenu(menuName = "Zombie Rush/Atmosphere Config", fileName = "AtmosphereConfig")]
    public class AtmosphereConfig : ScriptableObject
    {
        [Header("Distant storm")]
        public bool lightning = true;
        [Tooltip("Seconds between flashes (random in this range).")]
        public Vector2 lightningInterval = new Vector2(25f, 60f);
        [Tooltip("The moonlight is multiplied by this at the peak of a flash.")]
        public float flashBrightness = 3.5f;
        [Tooltip("The sky light (ambient) is lifted by this much at the peak of a flash.")]
        public float flashAmbient = 0.35f;
        [Tooltip("Flash brightness over its length (0..1 over flashLength seconds): a strike, a gap, a weaker second strike, a fade.")]
        public AnimationCurve flashShape = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.11f, 1f), new Keyframe(0.23f, 0.15f), new Keyframe(0.34f, 0.7f), new Keyframe(1f, 0f));
        [Tooltip("Seconds a whole flash lasts.")]
        public float flashLength = 0.7f;
        [Tooltip("Colour of the flash's sky light.")]
        public Color flashTint = new Color(0.75f, 0.82f, 1f);
        [Tooltip("How much of the sky light lift reaches the horizon and the ground light.")]
        [Range(0f, 1f)] public float flashEquatorShare = 0.6f, flashGroundShare = 0.25f;
        [Tooltip("Seconds from the flash to the thunder (light travels faster than sound).")]
        public Vector2 thunderDelay = new Vector2(1f, 3f);
        [Range(0f, 1f)] public float thunderVolume = 0.55f;
        [Tooltip("Random pitch change of each thunder, +/-.")]
        [Range(0f, 0.5f)] public float thunderPitchJitter = 0.12f;
        [Tooltip("The first flash comes after this share of a normal interval.")]
        [Range(0f, 1f)] public float firstFlashShare = 0.5f;

        [Header("Ash in the air")]
        public bool ash = true;
        [Tooltip("Flakes per second around the player (halved on phones).")]
        public float ashRate = 40f;
        [Tooltip("Size of the box around the player the ash falls through, metres.")]
        public Vector3 ashArea = new Vector3(26f, 12f, 26f);
        public Vector2 ashSize = new Vector2(0.025f, 0.06f);
        [Tooltip("Falling speed, metres per second.")]
        public float ashFall = 0.35f;
        [Tooltip("Random spread of the falling speed, as a share of ashFall.")]
        [Range(0f, 1f)] public float ashFallSpread = 0.3f;
        [Tooltip("Sideways drift (wind), metres per second: min and max along x, then along z.")]
        public Vector2 ashDriftX = new Vector2(-0.15f, 0.25f), ashDriftZ = new Vector2(-0.15f, 0.15f);
        [Tooltip("Turbulence: how strongly and how fast the flakes wobble.")]
        public float ashTurbulence = 0.25f, ashTurbulenceFrequency = 0.35f;
        [Tooltip("Spin of each flake, radians per second (+/-).")]
        public float ashSpin = 1.2f;
        [Tooltip("Seconds a flake lives (random in this range).")]
        public Vector2 ashLifetime = new Vector2(10f, 16f);
        public int ashMaxFlakes = 900;
        [Tooltip("Share of the flakes on phones.")]
        [Range(0f, 1f)] public float ashPhoneShare = 0.5f;
        [Tooltip("Where the ash box sits above the camera, as a share of its height.")]
        [Range(0f, 1f)] public float ashAboveCamera = 0.3f;
        public Color ashColor = new Color(0.72f, 0.7f, 0.66f, 0.55f);
        [Tooltip("Share of a flake's life spent fading in, and again fading out, so none ever pop.")]
        [Range(0f, 0.5f)] public float ashFadeShare = 0.15f;

        [Header("Moans in the dark")]
        public bool distantMoans = true;
        [Tooltip("Seconds between distant moans (random in this range).")]
        public Vector2 moanInterval = new Vector2(10f, 26f);
        [Tooltip("How far out in the dark they come from, metres.")]
        public Vector2 moanDistance = new Vector2(40f, 80f);
        [Range(0f, 1f)] public float moanVolume = 0.5f;
        [Tooltip("Pitch of a distant moan (random in this range): a little lower sounds further and bigger.")]
        public Vector2 moanPitch = new Vector2(0.75f, 0.95f);
        [Tooltip("A moan is heard out to this many times its farthest distance.")]
        public float moanHearingScale = 1.6f;
    }
}
