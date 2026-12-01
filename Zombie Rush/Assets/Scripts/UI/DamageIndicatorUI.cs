using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;

namespace ZombieRush.UI
{
    /// Red markers round the crosshair pointing at whatever just hurt the player (top = in front, bottom = behind):
    /// a glowing crescent with a small chevron pointing out towards the attacker. Hand-built on the HUD canvas
    /// (DamageIndicators: four marker Images using UI/Classic/Sprites/cl_damage_arc); a new hit from about the
    /// same side refreshes that marker. It turns itself off when idle.
    public class DamageIndicatorUI : MonoBehaviour
    {
        // the picture's own geometry (cl_damage_arc, 640 x 200): the crescent is a slice of a ring of radius
        // ArcRadius pixels round a centre that lies below the picture; the crescent's middle sits ArcCentreY up it
        const float PictureW = 640f, PictureH = 200f, ArcRadius = 720f, ArcCentreY = 76f;

        [Tooltip("The four markers (Images with the crescent picture).")]
        public Image[] markerImages;
        [Tooltip("A new hit within this many degrees of a showing marker refreshes it instead of using another.")]
        public float sameSideDegrees = 35f;
        [Tooltip("How much a hit punches the marker outward (share of its size), over punchTime seconds.")]
        public float punch = 0.1f, punchTime = 0.12f;
        [Tooltip("Hit damage is divided by this for the marker's strength, kept in strengthRange.")]
        public float damageForFull = 20f;
        public Vector2 strengthRange = new Vector2(0.6f, 1.4f);
        [Tooltip("The marker holds full while its fade (0..1 left) is above 1/holdShare.")]
        public float holdShare = 2.5f;

        class Marker { public RectTransform rt; public Image image; public Vector3 source; public float age = float.MaxValue, strength; }

        static DamageIndicatorUI instance;
        Marker[] markers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        /// The player was hurt by something at `source`; `damage` makes bigger hits flash harder.
        public static void Show(Vector3 source, float damage = 15f)
        {
            if (instance != null) instance.Add(source, damage);
        }

        void Awake()
        {
            instance = this;
            var cfg = FeelConfig.Current;
            float radius = 1080f * cfg.indicatorRadius;   // canvas units from the screen centre to the crescent
            float k = radius / ArcRadius;                  // picture pixels -> canvas units
            markers = new Marker[markerImages.Length];
            for (int i = 0; i < markerImages.Length; i++)
            {
                var img = markerImages[i];
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(PictureW * k, PictureH * k);
                // the pivot is the screen centre (far below the picture), so turning the rect swings it round
                rt.pivot = new Vector2(0.5f, -(ArcRadius - ArcCentreY) / PictureH);
                rt.anchoredPosition = Vector2.zero;
                img.color = new Color(1f, 1f, 1f, 0f);
                markers[i] = new Marker { rt = rt, image = img };
            }
            enabled = false;
        }

        void OnDestroy() { if (instance == this) instance = null; }

        void Add(Vector3 source, float damage)
        {
            float angle = AngleTo(source);
            float window = FeelConfig.Current.indicatorTime;
            Marker pick = null;
            foreach (var m in markers)
                if (m.age < window && Mathf.Abs(Mathf.DeltaAngle(AngleTo(m.source), angle)) < sameSideDegrees) { pick = m; break; }
            if (pick == null)
            {
                pick = markers[0];
                foreach (var m in markers) if (m.age > pick.age) pick = m;   // the oldest (or unused) one
            }
            pick.source = source;
            pick.age = 0f;
            pick.strength = Mathf.Clamp(damage / Mathf.Max(0.01f, damageForFull), strengthRange.x, strengthRange.y);
            enabled = true;
        }

        /// Degrees clockwise from straight ahead to `source`, seen from the camera, flat on the ground.
        static float AngleTo(Vector3 source)
        {
            var cam = Camera.main;
            if (cam == null) return 0f;
            Vector3 to = source - cam.transform.position; to.y = 0f;
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            if (to.sqrMagnitude < 1e-4f || fwd.sqrMagnitude < 1e-4f) return 0f;
            return Vector3.SignedAngle(fwd, to, Vector3.up);
        }

        void Update()
        {
            var cfg = FeelConfig.Current;
            bool any = false;
            foreach (var m in markers)
            {
                if (m.age >= cfg.indicatorTime) continue;
                m.age += Time.unscaledDeltaTime;   // slow motion must not keep it on screen
                float k = 1f - Mathf.Clamp01(m.age / cfg.indicatorTime);
                float alpha = cfg.indicatorColor.a * Mathf.Min(1f, k * holdShare) * Mathf.Clamp01(m.strength);   // holds, then fades
                m.image.color = new Color(1f, 1f, 1f, alpha);   // the picture carries its own reds
                m.rt.localEulerAngles = new Vector3(0f, 0f, -AngleTo(m.source));   // follows the attacker as the player turns
                float pop = 1f + punch * m.strength * Mathf.Clamp01(1f - m.age / Mathf.Max(0.01f, punchTime));   // punches outward on the hit
                m.rt.localScale = new Vector3(pop, pop, 1f);
                any = true;
            }
            if (!any)
            {
                foreach (var m in markers) m.image.color = new Color(1f, 1f, 1f, 0f);
                enabled = false;
            }
        }
    }
}
