using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// The game's one place for messages: one line at a time at the top centre of the screen, under the wave
    /// banner. Pick-ups ("+12 rifle ammo"), notices (safe base, turret...), hints and wave news each get a line
    /// in sentence case, white text on a blackish band that is solid in the middle and fades out to its ends.
    /// A line drops in, stays a few seconds and fades; messages that come meanwhile wait in a short queue and the
    /// shown line steps aside sooner for them. Hand-built on the HUD canvas:
    /// the Lines box holds a Line template (kept off: a CanvasGroup with a Bg image and a Label text) that is
    /// cloned for each message, one line-height apart.
    public class PickupToast : MonoBehaviour
    {
        [Tooltip("Most lines on screen at once.")]
        public int maxLines = 1;
        [Tooltip("Most messages waiting for the line; older waiting ones are dropped.")]
        public int maxQueued = 3;
        [Tooltip("With messages waiting, the shown line stays at least this long, seconds, then fades for the next.")]
        public float minShowTime = 1.6f;
        [Tooltip("...or this share of its own time if that is longer (long hint lines stay readable).")]
        [Range(0f, 1f)] public float minShowShare = 0.5f;
        [Tooltip("Every line in this one colour (caller colours and colour tags ignored); clear = keep caller colours.")]
        public Color textColor = Color.white;
        [Tooltip("Seconds a line stays (it fades out over the last fadeTime).")]
        public float lifeTime = 3.6f, fadeTime = 0.6f;
        [Tooltip("Seconds a new line takes to drop in.")]
        public float slideTime = 0.18f;
        [Tooltip("How quickly the lines close up when one goes.")]
        public float closeUpSpeed = 14f;
        [Tooltip("Colour of a pick-up line when the caller gives none.")]
        public Color defaultColor = new Color(0.94f, 0.78f, 0.37f);
        [Tooltip("Band width beyond the text, as a share of the feed's width (split between both ends, where it fades).")]
        [Range(0f, 1f)] public float bandPadding = 0.22f;
        [Tooltip("Narrowest band, as a share of the feed's width.")]
        [Range(0f, 1f)] public float bandMinWidth = 0.35f;
        [Tooltip("Words kept in capitals when a message is put in sentence case.")]
        public string[] keepUpper = { "HP", "AP", "XP", "AK", "HUD", "OK", "UV", "AI", "FPS", "TPP", "FPP" };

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

        class Line { public RectTransform rect, band; public Text text; public CanvasGroup group; public float age, life, full, y; public string key; }
        readonly List<Line> lines = new List<Line>();

        [Tooltip("The feed's box; lines stack down from its top.")]
        public RectTransform root;
        [Tooltip("One line (CanvasGroup with a Bg image and a Label text), kept off inside the box and cloned per message.")]
        public CanvasGroup template;

        void Awake()
        {
            instance = this;
            template.gameObject.SetActive(false);
        }

        void OnDestroy() { if (instance == this) instance = null; }

        float LineGap => ((RectTransform)template.transform).rect.height;

        /// One line in the given colour.
        public static void Show(string message, Color? color = null)
        {
            if (string.IsNullOrEmpty(message) || instance == null) return;
            instance.Add(message, color ?? instance.defaultColor, instance.lifeTime);
        }

        /// One line that stays `seconds` (hints that need reading).
        public static void ShowFor(string message, Color color, float seconds)
        {
            if (string.IsNullOrEmpty(message) || instance == null) return;
            instance.Add(message, color, Mathf.Max(seconds, instance.fadeTime + instance.slideTime));
        }

        /// A notice: the title in its colour, then the subtitle in plain white ("Safe base  ·  Step out to fight").
        public static void Notice(string title, string subtitle, Color titleColor)
        {
            // theme colours are dark (made for big banners): lift them so a thin line stays readable
            Color tc = Color.Lerp(titleColor, Color.white, 0.35f);
            string t = string.IsNullOrEmpty(title) ? "" : $"<color=#{ColorUtility.ToHtmlStringRGB(tc)}>{title}</color>";
            string s = string.IsNullOrEmpty(subtitle) ? "" : $"<color=#E8E2D6>{subtitle}</color>";
            Show(t.Length > 0 && s.Length > 0 ? $"{t}  <color=#9A9A9A>·</color>  {s}" : t + s, Color.white);
        }

        /// The message in sentence case: lower case, a capital to start and after ". ! ? ·", rich-text tags,
        /// [KEY] brackets and the keepUpper words left as they are.
        public string SentenceCase(string message)
        {
            var sb = new StringBuilder(message.Length);
            bool capNext = true;
            int i = 0;
            while (i < message.Length)
            {
                char ch = message[i];
                if (ch == '<')   // a rich-text tag: copied as is
                {
                    int end = message.IndexOf('>', i);
                    if (end < 0) end = message.Length - 1;
                    sb.Append(message, i, end - i + 1);
                    i = end + 1;
                    continue;
                }
                if (ch == '[')   // a key name ([E], [SPACE]): copied as is
                {
                    int end = message.IndexOf(']', i);
                    if (end < 0) end = message.Length - 1;
                    sb.Append(message, i, end - i + 1);
                    i = end + 1;
                    capNext = false;
                    continue;
                }
                if (char.IsLetter(ch))
                {
                    int end = i;
                    while (end < message.Length && (char.IsLetterOrDigit(message[end]) || message[end] == '\'')) end++;
                    string word = message.Substring(i, end - i);
                    if (System.Array.IndexOf(keepUpper, word.ToUpperInvariant()) >= 0) sb.Append(word.ToUpperInvariant());
                    else
                    {
                        string low = word.ToLowerInvariant();
                        sb.Append(capNext ? char.ToUpperInvariant(low[0]) + low.Substring(1) : low);
                    }
                    capNext = false;
                    i = end;
                    continue;
                }
                if (ch == '.' || ch == '!' || ch == '?' || ch == '·') capNext = true;
                sb.Append(ch);
                i++;
            }
            return sb.ToString();
        }

        struct Pending { public string message; public Color color; public float life; }
        readonly List<Pending> queue = new List<Pending>();

        void Add(string message, Color color, float life)
        {
            message = SentenceCase(message);
            if (textColor.a > 0f) { message = StripColorTags(message); color = textColor; }
            // the same message again (e.g. two ammo boxes): refresh it instead of showing a copy
            foreach (var l in lines)
                if (l.key == message) { l.age = Mathf.Min(l.age, slideTime); l.life = Mathf.Max(l.life, life); return; }
            foreach (var q in queue) if (q.message == message) return;
            if (lines.Count >= maxLines)
            {
                // the line is busy: wait, and ask the shown line to step aside soon
                queue.Add(new Pending { message = message, color = color, life = life });
                while (queue.Count > Mathf.Max(1, maxQueued))
                {
                    // too many waiting: drop the oldest ordinary line first, keeping long hint lines
                    int drop = queue.FindIndex(q => q.life <= lifeTime);
                    queue.RemoveAt(drop >= 0 ? drop : 0);
                }
                foreach (var l in lines) l.life = Mathf.Min(l.life, Mathf.Max(l.age + fadeTime, MinShow(l.full)));
                return;
            }
            Spawn(message, color, life);
        }

        float MinShow(float full) => Mathf.Max(minShowTime, full * minShowShare);

        static string StripColorTags(string s) =>
            System.Text.RegularExpressions.Regex.Replace(s, "</?color[^>]*>", "");

        void Spawn(string message, Color color, float life)
        {
            var g = Instantiate(template, root);
            g.name = "Line";
            g.gameObject.SetActive(true);
            g.alpha = 0f;   // the group fades colour-tagged text too (tags ignore the text's alpha)
            var line = new Line
            {
                group = g,
                rect = (RectTransform)g.transform,
                text = g.GetComponentInChildren<Text>(true),
                band = g.transform.Find("Bg") as RectTransform,
                life = life,
                full = life,
                key = message,
                y = -lines.Count * LineGap,
            };
            line.text.color = color;
            line.text.text = message;
            FitBand(line);
            lines.Add(line);
        }

        /// The grey band spans the text plus padding (anchors, so it scales with the screen).
        void FitBand(Line line)
        {
            if (line.band == null || root.rect.width <= 0f) return;
            float w = Mathf.Clamp(line.text.preferredWidth / root.rect.width + bandPadding, bandMinWidth, 1f);
            line.band.anchorMin = new Vector2(0.5f - w * 0.5f, line.band.anchorMin.y);
            line.band.anchorMax = new Vector2(0.5f + w * 0.5f, line.band.anchorMax.y);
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
                if (l.age >= l.life) { Destroy(l.group.gameObject); lines.RemoveAt(i); }
            }
            if (queue.Count > 0 && lines.Count < maxLines)
            {
                var next = queue[0]; queue.RemoveAt(0);
                Spawn(next.message, next.color, next.life);
                if (queue.Count > 0) lines[lines.Count - 1].life = Mathf.Min(next.life, Mathf.Max(MinShow(next.life), fadeTime + slideTime));
            }
            for (int i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                float slide = 1f - Mathf.Clamp01(l.age / Mathf.Max(0.01f, slideTime));   // drops in from above
                float fade = 1f - Mathf.Clamp01((l.age - (l.life - fadeTime)) / Mathf.Max(0.01f, fadeTime));
                l.group.alpha = Mathf.Min(fade, 1f - slide);
                // oldest on top; when one goes, the rest close up smoothly
                float wantY = -i * LineGap;
                l.y = Mathf.Lerp(l.y, wantY, 1f - Mathf.Exp(-closeUpSpeed * dt));
                l.rect.anchoredPosition = new Vector2(0f, l.y + LineGap * 0.5f * slide * slide);
            }
        }
    }
}
