using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Core;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// The NEW ZOMBIE card: when a wave brings a zombie type in for the first time, or later its ELITE
    /// (ZombieRosterConfig), its portrait, name and one line on how it fights slide in, hold, then fade. Every player sees it: the host's
    /// wave announcement reaches everyone (MatchNet), and the roster says which type joins on that wave.
    /// Runs on scaled time, so it freezes with the pause menu. The card is a saved scene object; this only fills it.
    public class NewZombieUI : MonoBehaviour
    {
        public CanvasGroup group;
        [Tooltip("Slides and settles in scale as the card appears.")]
        public RectTransform animRoot;
        public Text titleText;
        public Text nameText;
        public Text descriptionText;
        public Text waveText;
        public Image portrait;
        [Tooltip("Lines and glows tinted with the zombie's accent colour (each keeps its own alpha).")]
        public Graphic[] accentGraphics = new Graphic[0];
        [Tooltip("How far the card slides in from, as a share of its own height (down = positive).")]
        public float slideFrom = -0.25f;
        [Tooltip("Scale the card starts at before it settles to 1.")]
        public float startScale = 1.12f;

        float t;          // time since shown
        float hold, fade;
        Vector2 homePos;

        void Awake()
        {
            // Awake/OnDestroy, not OnEnable/OnDisable: this component disables itself while idle
            GameEvents.OnWaveAnnounced += HandleWaveAnnounced;
            if (animRoot != null) homePos = animRoot.anchoredPosition;
            if (group != null) { group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false; }
            enabled = false;
        }

        void OnDestroy() => GameEvents.OnWaveAnnounced -= HandleWaveAnnounced;

        void HandleWaveAnnounced(int wave)
        {
            var cfg = ZombieRosterConfig.Current;
            if (cfg.TryIntroducedOn(wave, out var z, out bool elite)) Show(cfg, z, wave, elite);
        }

        /// Fills the card with `z` (or its elite) and plays it (also used by the editor capture tools).
        public void Show(ZombieRosterConfig cfg, ZombieRosterConfig.Entry z, int wave, bool elite = false)
        {
            Color accent = elite ? cfg.eliteAccent : z.accent;
            var picture = elite && z.elitePortrait != null ? z.elitePortrait : z.portrait;
            if (titleText != null) titleText.text = elite ? cfg.eliteCardTitle : cfg.cardTitle;
            if (nameText != null) { nameText.text = elite ? string.Format(cfg.eliteNameFormat, z.displayName) : z.displayName; nameText.color = accent; }
            if (descriptionText != null) descriptionText.text = elite ? cfg.eliteDescription : z.description;
            if (waveText != null) waveText.text = string.Format(cfg.cardWaveFormat, wave);
            if (portrait != null) { portrait.sprite = picture; portrait.enabled = picture != null; }
            foreach (var g in accentGraphics)
            {
                if (g == null) continue;
                var c = accent; c.a = g.color.a; g.color = c;
            }
            hold = cfg.cardHoldSeconds;
            fade = cfg.cardFadeSeconds;
            t = 0f;
            enabled = true;
            Apply();
        }

        void Update()
        {
            t += Time.deltaTime;
            Apply();
            if (t >= fade + hold + fade) { if (group != null) group.alpha = 0f; enabled = false; }
        }

        void Apply()
        {
            float inK = Mathf.Clamp01(t / fade);                       // 0 -> 1 sliding in
            float outK = Mathf.Clamp01((t - fade - hold) / fade);      // 0 -> 1 fading out
            float ease = 1f - (1f - inK) * (1f - inK) * (1f - inK);    // ease-out cubic
            if (group != null) group.alpha = ease * (1f - outK);
            if (animRoot != null)
            {
                float h = animRoot.rect.height;
                animRoot.anchoredPosition = homePos + new Vector2(0f, slideFrom * h * (1f - ease));
                animRoot.localScale = Vector3.one * Mathf.Lerp(startScale, 1f, ease);
            }
        }
    }
}
