using UnityEngine;
using UnityEngine.UI;
using ZombieRush.UI.Kit;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// The HUD pill under the WAVE sign that tells the base gate state (BaseGates): open with the time left, closing
    /// with a pulsing countdown, sealed, or the fence power down. Hidden before the fight starts and with the gates off.
    /// Lives on the hand-built HUD/Gates object; text and timing in BaseGatesConfig, colours in KitStyle.
    public class GateStatusUI : MonoBehaviour
    {
        public CanvasGroup group;
        public Image icon;
        public Text label;
        [Tooltip("Gates open (safe to go in).")]
        public Sprite openIcon;
        [Tooltip("Closing and sealed.")]
        public Sprite lockIcon;
        [Tooltip("Fence power down.")]
        public Sprite powerIcon;

        void Awake()
        {
            if (group != null) group.alpha = 0f;
        }

        void Update()
        {
            var g = BaseGates.Instance;
            bool show = BaseGates.Active && g.Phase != GatePhase.Idle;
            var cfg = show ? g.config : null;
            float fade = cfg != null ? Mathf.Max(0.01f, cfg.hudFadeSeconds) : 0.25f;
            if (group != null) group.alpha = Mathf.MoveTowards(group.alpha, show ? Pulse(g, cfg) : 0f, Time.unscaledDeltaTime / fade);
            if (!show) return;

            var s = KitStyle.Current;
            string text; Sprite sprite; Color color;
            if (g.Phase == GatePhase.Open && !g.Warning)
            {
                int left = Mathf.CeilToInt(g.SecondsLeft);
                text = string.Format(cfg.openFormat, $"{left / 60}:{left % 60:00}");
                sprite = openIcon; color = s.safe;
            }
            else if (g.Phase == GatePhase.Open)
            {
                text = string.Format(cfg.closingFormat, Mathf.CeilToInt(g.SecondsLeft));
                sprite = lockIcon; color = s.neonOrange;
            }
            else if (g.PowerDown) { text = cfg.powerDownText; sprite = powerIcon; color = s.neonRed; }
            else if (g.PitStop)
            {
                // pit stop: the base power left (it drains while someone is inside during a wave)
                int pct = Mathf.RoundToInt(g.PowerShare * 100f);
                bool low = g.PowerShare <= cfg.lowPowerShare;
                text = string.Format(low ? cfg.powerLowFormat : cfg.powerFormat, pct);
                sprite = powerIcon; color = low ? s.neonOrange : s.safe;
            }
            else { text = cfg.sealedText; sprite = lockIcon; color = s.muted; }

            if (label != null) { label.text = text; label.color = color; }
            if (icon != null)
            {
                if (sprite != null) icon.sprite = sprite;
                icon.color = color;
            }
        }

        /// Full, or pulsing while the gates are closing or the power is down.
        static float Pulse(BaseGates g, Data.BaseGatesConfig cfg)
        {
            if (!g.Warning && !g.PowerDown) return 1f;
            float wave = 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * cfg.hudPulseSpeed * Mathf.PI * 2f);
            return 1f - cfg.hudPulseDepth * (1f - wave);
        }
    }
}
