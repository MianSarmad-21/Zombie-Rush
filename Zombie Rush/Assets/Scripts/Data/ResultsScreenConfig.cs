using UnityEngine;

namespace ZombieRush.Data
{
    /// Timing, text and colours of the animated results screen (UI/ResultsScreenUI). Asset:
    /// Assets/Data/ResultsScreenConfig.asset. All times are seconds of real time (the game may be paused).
    [CreateAssetMenu(menuName = "Zombie Rush/Results Screen Config", fileName = "ResultsScreenConfig")]
    public class ResultsScreenConfig : ScriptableObject
    {
        [Header("Text")]
        public string title = "OVERRUN";
        [Tooltip("{0} = wave reached.")]
        public string subtitle = "WAVE {0} REACHED";
        public string newBest = "NEW BEST!";
        public string rankUp = "RANK UP!";
        public string rankDown = "RANK DOWN";
        [Tooltip("{0} = rank points won or lost.")]
        public string rpFormat = "{0:+0;-0;0} RP";
        public string[] cardLabels = { "WAVES CLEARED", "ZOMBIES KILLED", "HEADSHOTS", "COINS EARNED" };
        public string totalLabel = "SCORE";
        [Tooltip("Card points text: {0} = points.")]
        public string pointsFormat = "+{0:N0}";
        public string revive = "REVIVE";
        [Tooltip("Heading over the rank stage (shown while the rank points count, before the stats).")]
        public string rankHeader = "RANK POINTS";
        public string skipHint = "TAP TO SKIP";

        [Header("Sequence: first the rank stage (big, in the middle), then it moves aside for the stats")]
        public float introDelay = 0.35f;
        [Tooltip("The rank stage holds this long after the rank-point bar is full (longer after a rank change)...")]
        public float rankHold = 1.0f;
        public float rankHoldAfterChange = 1.6f;
        [Tooltip("...then moves to the left in this time, while the title and the stats come in.")]
        public float rankMove = 0.55f;
        [Tooltip("Each stat card: start gap after the one before, slide-in time, count-up time.")]
        public float cardStagger = 0.18f;
        public float cardSlide = 0.35f;
        public float cardCount = 0.55f;
        [Tooltip("Card slide distance, as a share of the card's width.")]
        public float cardSlideShare = 0.6f;
        public float totalDelay = 0.2f;
        public float totalCount = 0.8f;
        [Tooltip("Rank badge pop: time and peak scale.")]
        public float badgePop = 0.45f;
        public float badgePopScale = 1.25f;
        public float rpDelay = 0.25f;
        [Tooltip("The rank-point bar fills over this time.")]
        public float rpDuration = 1.4f;
        [Tooltip("Rank up/down flash and banner: flash time, banner stay time.")]
        public float flashTime = 0.45f;
        public float bannerTime = 1.6f;
        public float buttonsDelay = 0.35f;
        public float buttonsSlide = 0.35f;

        [Header("Background")]
        [Tooltip("The painted city behind the results: slow push-in scale over the whole screen time, and the dark tint over it.")]
        public float backdropZoom = 1.08f;
        public float backdropZoomTime = 25f;
        public Color backdropTint = new Color(0.08f, 0.02f, 0.02f, 0.72f);
        [Tooltip("REVIVE while no revive is offered (no ad ready): button alpha.")]
        [Range(0f, 1f)] public float reviveUnavailableAlpha = 0.4f;

        [Header("Motion")]
        [Tooltip("Light rays behind the badge: degrees a second, alpha.")]
        public float raysSpeed = 18f;
        public float raysAlpha = 0.55f;
        [Tooltip("Badge float: height (canvas units) and bobs a second.")]
        public float floatHeight = 6f;
        public float floatSpeed = 0.5f;
        [Tooltip("Rank down shake: strength (canvas units) and time.")]
        public float shake = 14f;
        public float shakeTime = 0.45f;
        [Tooltip("REVIVE button pulse: scale peak and pulses a second.")]
        public float revivePulse = 1.06f;
        public float revivePulseSpeed = 1.4f;

        [Header("Colours")]
        public Color gold = new Color(0.94f, 0.78f, 0.37f, 1f);
        public Color up = new Color(0.45f, 0.95f, 0.5f, 1f);
        public Color down = new Color(1f, 0.32f, 0.25f, 1f);
        public Color text = new Color(0.93f, 0.9f, 0.84f, 1f);
    }
}
