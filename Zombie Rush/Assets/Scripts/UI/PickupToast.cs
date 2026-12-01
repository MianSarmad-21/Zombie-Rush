using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// The game's one place for messages (2026-11-17, user: "simple text notifications on the side"): a short
    /// feed of plain lines on the left side of the screen, under the health and score. Pick-ups ("+12 RIFLE
    /// AMMO"), notices (safe base, turret...) and wave news (WaveBannerUI forwards them here instead of its big
    /// banner) each get one line; a line slides in, stays a few seconds and fades. Up to 5 at once, newest at
    /// the bottom. Hand-built on the HUD canvas: the Lines box holds a Line template (kept off) that is cloned
    /// for each message, one line-height apart.
    public class PickupToast : MonoBehaviour
    {
        [Tooltip("Most lines on screen at once.")]
        public int maxLines = 5;
        [Tooltip("Seconds a line stays (it fades out over the last fadeTime).")]
        public float lifeTime = 3.6f, fadeTime = 0.6f;
        [Tooltip("Seconds a new line takes to slide in.")]
        public float slideTime = 0.18f;
        [Tooltip("How quickly the lines close up when one goes.")]
        public float closeUpSpeed = 14f;
        [Tooltip("Colour of a pick-up line when the caller gives none.")]
        public Color defaultColor = new Color(0.94f, 0.78f, 0.37f);
        static PickupToast instance;
        static bool gamePlaying = true;   // follows the same state event the pause / game-over screens use

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; gamePlaying = true; hooked = false; }
        static bool hooked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            if (hooked) return;
            hooked = true;
            ZombieRush.Core.GameEvents.OnGameStateChanged += st => gamePlaying = st == ZombieRush.Core.GameState.Playing;
        }

        class Line { public Text text; public CanvasGroup group; public float age; public float y; }
        readonly List<Line> lines = new List<Line>();

        [Tooltip("The feed's box; lines stack down from its top.")]
        public RectTransform root;
        [Tooltip("One line (Text + CanvasGroup), kept off inside the box and cloned per message.")]
        public Text template;

        void Awake()
        {
            instance = this;
            template.gameObject.SetActive(false);
        }

        void OnDestroy() { if (instance == this) instance = null; }

        float LineGap => template.rectTransform.rect.height;

        /// One line in the given colour.
        public static void Show(string message, Color? color = null)
        {
            if (string.IsNullOrEmpty(message) || instance == null) return;
            instance.Add(message, color ?? instance.defaultColor);
        }

        /// A notice: the title in its colour, then the subtitle in plain white ("SAFE BASE  ·  STEP OUT TO FIGHT").
        public static void Notice(string title, string subtitle, Color titleColor)
        {
            // theme colours are dark (made for big banners): lift them so a thin line stays readable
            Color tc = Color.Lerp(titleColor, Color.white, 0.35f);
            string t = string.IsNullOrEmpty(title) ? "" : $"<color=#{ColorUtility.ToHtmlStringRGB(tc)}>{title}</color>";
            string s = string.IsNullOrEmpty(subtitle) ? "" : $"<color=#E8E2D6>{subtitle}</color>";
            Show(t.Length > 0 && s.Length > 0 ? $"{t}  <color=#8A8A8A>·</color>  {s}" : t + s, Color.white);
        }

        void Add(string message, Color color)
        {
            // the same message again (e.g. two ammo boxes): refresh it instead of stacking a copy
            foreach (var l in lines)
                if (l.text.text == message) { l.age = Mathf.Min(l.age, 0.3f); return; }
            if (lines.Count >= maxLines) { Destroy(lines[0].text.gameObject); lines.RemoveAt(0); }
            var t = Instantiate(template, root);
            t.name = "Line";
            t.gameObject.SetActive(true);
            t.color = color;
            t.text = message;
            var g = t.GetComponent<CanvasGroup>();   // fades colour-tagged text too (tags ignore the text's alpha)
            g.alpha = 0f;
            var line = new Line { text = t, group = g };
            line.y = -lines.Count * LineGap;
            lines.Add(line);
        }

        void Update()
        {
            // only over the game itself: not over the pause / game-over screens or the HUD editor
            bool show = gamePlaying && !HudEditor.IsOpen;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            float dt = Time.unscaledDeltaTime;
            for (int i = lines.Count - 1; i >= 0; i--)
            {
                var l = lines[i];
                l.age += dt;
                if (l.age >= lifeTime) { Destroy(l.text.gameObject); lines.RemoveAt(i); }
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                float slide = 1f - Mathf.Clamp01(l.age / Mathf.Max(0.01f, slideTime));   // slides in from the left
                float fade = 1f - Mathf.Clamp01((l.age - (lifeTime - fadeTime)) / Mathf.Max(0.01f, fadeTime));
                float a = Mathf.Min(fade, 1f - slide);
                l.group.alpha = a;
                // oldest on top; when one goes, the rest close up smoothly
                float wantY = -i * LineGap;
                l.y = Mathf.Lerp(l.y, wantY, 1f - Mathf.Exp(-closeUpSpeed * dt));
                l.text.rectTransform.anchoredPosition = new Vector2(-LineGap * slide * slide, l.y);
            }
        }
    }
}
