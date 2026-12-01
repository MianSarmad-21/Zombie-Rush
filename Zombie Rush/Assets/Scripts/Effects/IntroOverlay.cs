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
        }

        /// Letterbox bars: 0 = gone, 1 = fully in.
        public void SetBars(float amount)
        {
            float h = barHeight * Mathf.Clamp01(amount);
            if (barTop != null) { barTop.anchorMin = new Vector2(0f, 1f - h); barTop.anchorMax = Vector2.one; barTop.offsetMin = barTop.offsetMax = Vector2.zero; }
            if (barBottom != null) { barBottom.anchorMin = Vector2.zero; barBottom.anchorMax = new Vector2(1f, h); barBottom.offsetMin = barBottom.offsetMax = Vector2.zero; }
        }

        /// The intro is over: hide its screen and fade play in from black over `seconds` (0 = no fade).
        public void End(float seconds)
        {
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
