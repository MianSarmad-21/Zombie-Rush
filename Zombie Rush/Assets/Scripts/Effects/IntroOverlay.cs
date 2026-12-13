using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.Effects
{
    /// The helicopter intro's screen, built by hand on the IntroCanvas: letterbox bars, the black fader, the title,
    /// captions, orders and the skip hint. IntroCutscene drives it while it plays; afterwards the canvas stays off,
    /// except for the play fade-in (PlayFade), which clears from black and then turns the canvas off again.
    [RequireComponent(typeof(Canvas))]
    public class IntroOverlay : MonoBehaviour
    {
        public static IntroOverlay Instance { get; private set; }

        [Header("Letterbox (anchored to the top / bottom edge; height = barHeight of the screen when fully in)")]
        public RectTransform barTop;
        public RectTransform barBottom;
        [Range(0f, 0.3f)] public float barHeight = 0.115f;

        [Header("Fades")]
        [Tooltip("Black under the words, so the title and the orders read on black.")]
        public Image fader;
        [Tooltip("Black over everything for the fade into play after the intro.")]
        public Image playFade;

        [Header("Words")]
        public Text title;
        public Text caption;
        public Text orders;
        public Text ordersSub;
        public Text skipHint;

        [Header("Night-vision camera feed (built by Zombie Rush > UI > Build Intro Camera HUD)")]
        [Tooltip("Everything of the camera feed: frame corners, REC, clock, telemetry, scanlines, static.")]
        public GameObject camHud;
        [Tooltip("Thin dark lines over the picture; tiled to the screen height.")]
        public RawImage scanlines;
        [Tooltip("Full-screen static, shown in bursts when the feed cuts.")]
        public RawImage noise;
        public Text feedLabel;
        public Text clockText;
        public Text telemetry;
        public Text status;
        public Graphic recDot;
        [Tooltip("Screen pixels from one scanline to the next (at 1080 high).")]
        public float scanlinePixels = 3f;

        Canvas canvas;
        float fadeSeconds, fadeTime = -1f;

        void Awake()
        {
            Instance = this;
            canvas = GetComponent<Canvas>();
            canvas.enabled = false;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        /// Shows the intro screen: bars closed, words clear, fader black, play fade off.
        public void Begin(string skipText)
        {
            fadeTime = -1f;
            canvas.enabled = true;
            if (playFade != null) playFade.gameObject.SetActive(false);
            SetBars(0f);
            foreach (var t in new[] { title, caption, orders, ordersSub, skipHint })
                if (t != null) { t.text = ""; var c = t.color; c.a = 0f; t.color = c; }
            if (skipHint != null) skipHint.text = skipText;
            if (fader != null) fader.color = Color.black;
            SetFeed(false);
        }

        /// Letterbox bars: 0 = gone, 1 = fully in.
        public void SetBars(float amount)
        {
            float h = barHeight * Mathf.Clamp01(amount);
            if (barTop != null) { barTop.anchorMin = new Vector2(0f, 1f - h); barTop.anchorMax = Vector2.one; barTop.offsetMin = barTop.offsetMax = Vector2.zero; }
            if (barBottom != null) { barBottom.anchorMin = Vector2.zero; barBottom.anchorMax = new Vector2(1f, h); barBottom.offsetMin = barBottom.offsetMax = Vector2.zero; }
        }

        /// Camera feed on or off (the HUD over the picture; static cleared).
        public void SetFeed(bool on)
        {
            if (camHud != null) camHud.SetActive(on);
            SetStatic(0f);
            if (on && scanlines != null)
            {
                // the texture is one line's period (a dark row, then clear rows): repeat it once per line
                float periods = Mathf.Max(1f, 1080f / Mathf.Max(1f, scanlinePixels));
                scanlines.uvRect = new Rect(0f, 0f, 1f, periods);
            }
        }

        /// Static over the picture, 0..1; its grain jumps every frame while it shows.
        public void SetStatic(float amount)
        {
            if (noise == null) return;
            bool show = amount > 0.001f;
            if (noise.gameObject.activeSelf != show) noise.gameObject.SetActive(show);
            if (!show) return;
            var c = noise.color; c.a = Mathf.Clamp01(amount); noise.color = c;
            noise.uvRect = new Rect(Random.value, Random.value, 1.6f, 0.9f);
        }

        /// The intro is over: hide its screen and fade play in from black over `seconds` (0 = no fade).
        public void End(float seconds)
        {
            SetFeed(false);
            SetBars(0f);
            foreach (var t in new[] { title, caption, orders, ordersSub, skipHint }) if (t != null) t.text = "";
            if (fader != null) fader.color = Color.clear;
            if (seconds <= 0f || playFade == null) { canvas.enabled = false; return; }
            fadeSeconds = seconds; fadeTime = 0f;
            playFade.gameObject.SetActive(true);
            playFade.color = Color.black;
        }

        void Update()
        {
            if (fadeTime < 0f) return;
            fadeTime += Time.unscaledDeltaTime;
            playFade.color = new Color(0f, 0f, 0f, 1f - Mathf.SmoothStep(0f, 1f, fadeTime / fadeSeconds));
            if (fadeTime < fadeSeconds) return;
            fadeTime = -1f;
            playFade.gameObject.SetActive(false);
            canvas.enabled = false;
        }
    }
}
