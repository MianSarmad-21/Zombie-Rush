using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// The compass strip along the top of the screen: bearings every few degrees (cardinal letters stand out), a
    /// centre notch, and a gold marker for the safe base. Hand-built on the HUD canvas: a Strip box with a Label
    /// template and a Base marker; the labels are cloned once and slide (by anchors) as the view turns.
    public class CompassStripUI : MonoBehaviour
    {
        [Tooltip("The strip box the labels slide across.")]
        public RectTransform strip;
        [Tooltip("One bearing label, kept off inside the strip and cloned per bearing.")]
        public Text template;
        [Tooltip("Marker for the safe base's direction (hidden when the base is out of the strip's view).")]
        public RectTransform baseMarker;
        [Tooltip("Degrees between labels.")]
        public int stepDegrees = 15;
        [Tooltip("Degrees from the centre to each edge of the strip.")]
        public float halfSpanDegrees = 75f;
        [Tooltip("Label width as a share of the strip.")]
        [Range(0.02f, 0.2f)] public float labelWidth = 0.08f;
        [Tooltip("Labels fade out over this share of the strip at each end.")]
        [Range(0f, 0.5f)] public float edgeFade = 0.25f;
        [Tooltip("Size and colour of the cardinal letters (N, E, S, W) next to the plain bearings.")]
        public int cardinalSize = 24, bearingSize = 17;
        public Color cardinalColor = new Color(0.95f, 0.95f, 0.93f), bearingColor = new Color(0.62f, 0.64f, 0.67f);
        [Tooltip("Names of the eight compass points, clockwise from north.")]
        public string[] points = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        struct Mark { public RectTransform rt; public Text text; public float bearing; }
        readonly List<Mark> marks = new List<Mark>();

        void Awake()
        {
            template.gameObject.SetActive(false);
            for (int b = 0; b < 360; b += Mathf.Max(1, stepDegrees))
            {
                var t = Instantiate(template, strip);
                t.name = "Bearing" + b;
                t.gameObject.SetActive(true);
                bool point = b % 45 == 0;
                t.text = point ? points[(b / 45) % points.Length] : b.ToString();
                t.fontSize = point ? cardinalSize : bearingSize;
                t.color = point ? cardinalColor : bearingColor;
                marks.Add(new Mark { rt = t.rectTransform, text = t, bearing = b });
            }
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-6f) return;
            float heading = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            foreach (var m in marks) Place(m.rt, m.text, Mathf.DeltaAngle(heading, m.bearing));

            if (baseMarker != null)
            {
                var sb = ZombieRush.World.SafeBase.Instance;
                bool show = sb != null;
                if (show)
                {
                    Vector3 to = sb.Center - cam.transform.position; to.y = 0f;
                    show = to.sqrMagnitude > 1f;
                    if (show) show = Place(baseMarker, null, Mathf.DeltaAngle(heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg));
                }
                if (baseMarker.gameObject.activeSelf != show) baseMarker.gameObject.SetActive(show);
            }
        }

        /// Puts a mark at its bearing on the strip; false when it is off the strip.
        bool Place(RectTransform rt, Text text, float delta)
        {
            float x = 0.5f + delta / (2f * halfSpanDegrees);
            bool on = x > -labelWidth && x < 1f + labelWidth;
            if (text != null && text.enabled != on) text.enabled = on;
            if (!on) return false;
            rt.anchorMin = new Vector2(x - labelWidth * 0.5f, 0f);
            rt.anchorMax = new Vector2(x + labelWidth * 0.5f, 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            if (text != null)
            {
                float edge = Mathf.Min(x, 1f - x);
                var c = text.color; c.a = edgeFade > 0f ? Mathf.Clamp01(edge / edgeFade) : 1f; text.color = c;
            }
            return true;
        }
    }
}
