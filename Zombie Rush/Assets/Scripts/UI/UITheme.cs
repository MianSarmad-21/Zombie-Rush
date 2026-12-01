using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// The game's colour language: white text, gold = reward, red = danger, cyan = safety, on dark see-through
    /// backings. The colours themselves live in the KitStyle asset.
    public static class UITheme
    {
        // Every colour comes from the style asset (KitStyle), so the whole UI is restyled in one place.
        static Kit.KitStyle S => Kit.KitStyle.Current;
        public static Color Ink => S.charcoal;
        public static Color Panel => S.panel;
        public static Color PanelSoft => S.panelSoft;
        public static Color Line => S.line;

        public static Color Bone => S.bone;
        public static Color Muted => S.muted;
        public static Color Dim => S.dim;

        public static Color Blood => S.blood;
        public static Color BloodDark => S.bloodDark;
        public static Color Cyan => S.safe;
        public static Color Gold => S.gold;

        public static Color Hex(int rgb, float alpha = 1f) =>
            new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, alpha);

        public static Color WithAlpha(this Color c, float a) { c.a = a; return c; }

        /// Resizes a bar by moving its right anchor (works with any sprite/Image type).
        public static void SetBarFill(Image bar, float t01)
        {
            if (bar == null) return;
            t01 = Mathf.Clamp01(t01);
            var rt = bar.rectTransform;
            if (Mathf.Approximately(rt.anchorMax.x, t01)) return;
            rt.anchorMin = new Vector2(0f, rt.anchorMin.y);
            rt.anchorMax = new Vector2(t01, rt.anchorMax.y);
        }

        /// Sets alpha and turns the Graphic off entirely at 0, so invisible
        /// full-screen overlays cost no fill-rate (important on mobile GPUs).
        public static void SetAlpha(Graphic g, float a)
        {
            if (g == null) return;
            var c = g.color;
            if (!Mathf.Approximately(c.a, a)) { c.a = a; g.color = c; }
            bool visible = a > 0.001f;
            if (g.enabled != visible) g.enabled = visible;
        }
    }
}
