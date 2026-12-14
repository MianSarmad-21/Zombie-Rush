using UnityEngine;
using UnityEngine.UI;
using ZombieRush.Data;
using ZombieRush.World;

namespace ZombieRush.UI
{
    /// The floating BASE emblem high over the base building (it replaced the plain "SAFE ZONE" sign): the base's
    /// emblem in a ring that is the base power meter (BaseGates pit stop), its name and a status line. Cyan while
    /// safe, orange and glitching with the power low, broken red at power down (the ring then shows the refill). A
    /// small world-space canvas that turns to face the camera, bobs, keeps a readable size from far away and fades
    /// out at long range. Built by Zombie Rush > UI > Build Safe Zone Label into Resources and spawned by SafeBase.
    public class SafeZoneLabel : MonoBehaviour
    {
        public const string ResourcePath = "ZombieRush/SafeZoneLabel";

        public SafeZoneLabelConfig config;
        public CanvasGroup group;
        public Text title;
        [Tooltip("Status line under the name (SAFE, POWER 76%, POWER DOWN).")]
        public Text status;
        [Tooltip("The power ring (Filled, radial): its fill is the base power.")]
        public Image powerRing;
        public Image track;
        public Image glow;
        [Tooltip("Turns slowly; faster with the power low or down.")]
        public RectTransform spinner;
        public Image spinnerImage;
        public Image emblem;
        [Tooltip("Height of the canvas in its own units (its RectTransform height).")]
        public float canvasHeight = 260f;

        public static SafeZoneLabel Instance { get; private set; }
        static bool missingWarned;

        Vector3 anchor;
        Camera cam;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; missingWarned = false; }

        /// Puts the label over this base (once). Called by SafeBase when the level starts.
        public static void Ensure(SafeBase safeBase)
        {
            if (Instance != null || safeBase == null || !Application.isPlaying) return;
            var prefab = Resources.Load<SafeZoneLabel>(ResourcePath);
            if (prefab == null)
            {
                if (!missingWarned) Debug.LogWarning($"Zombie Rush: no safe zone label prefab at Resources/{ResourcePath}. Run Zombie Rush > UI > Build Safe Zone Label.");
                missingWarned = true;
                return;
            }
            var label = Instantiate(prefab);
            label.name = prefab.name;
            label.Place(safeBase);
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            if (title != null && config != null) title.text = config.text;
            DrawOverFog();
        }

        /// The zone's fog curtain is a 140 m tall see-through ring round the whole zone. See-through things are
        /// drawn far-to-near by their centres, and the ring's centre is nearer the camera than this label, so
        /// the ring's far side was drawn after the label and fogged it out (user: "the safe zone text hides in
        /// the fog"). The label now draws after the world's see-through effects; solid buildings in front still
        /// hide it (depth test unchanged).
        void DrawOverFog()
        {
            const int Queue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 150;
            foreach (var canvas in GetComponentsInChildren<Canvas>(true))
            {
                canvas.overrideSorting = true;
                canvas.sortingOrder = 500;
            }
            foreach (var g in GetComponentsInChildren<Graphic>(true))
            {
                var m = new Material(g.materialForRendering != null ? g.materialForRendering : Graphic.defaultGraphicMaterial)
                        { renderQueue = Queue, name = "SafeZoneLabel (over fog)" };
                g.material = m;
            }
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// Over the middle of the base building's roof, or over the base centre without one.
        void Place(SafeBase safeBase)
        {
            Vector3 top = safeBase.Center;
            if (safeBase.building != null)
            {
                var renderers = safeBase.building.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0)
                {
                    var b = renderers[0].bounds;
                    foreach (var r in renderers) b.Encapsulate(r.bounds);
                    top = new Vector3(b.center.x, b.max.y, b.center.z);
                }
            }
            anchor = top + Vector3.up * (config != null ? config.heightAboveRoof : 6f);
            transform.position = anchor;
        }

        void LateUpdate()
        {
            if (config == null) return;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) { group.alpha = 0f; return; }

            Vector3 pos = anchor + Vector3.up * (Mathf.Sin(Time.time * config.bobSpeed) * config.bobHeight);
            transform.position = pos;

            // A world-space canvas reads correctly when its forward points away from the viewer.
            Vector3 away = pos - cam.transform.position;
            float distance = away.magnitude;
            if (config.uprightOnly) away.y = 0f;
            if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up);

            // Normal size in metres, held between a minimum and maximum share of the screen.
            float screenWorldHeight = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float height = Mathf.Clamp(config.worldHeight, config.minScreenShare * screenWorldHeight, config.maxScreenShare * screenWorldHeight);
            float scale = height / Mathf.Max(1f, canvasHeight);
            transform.localScale = new Vector3(scale, scale, scale);

            float fadeStart = config.maxDistance - Mathf.Max(0.01f, config.fadeBand);
            float alpha = 1f - Mathf.Clamp01((distance - fadeStart) / Mathf.Max(0.01f, config.fadeBand));
            group.alpha = alpha * Emblem();
        }

        Vector2 emblemHome;
        bool homeSet;

        /// The power state on the emblem; returns the glitch flicker (1 = steady).
        float Emblem()
        {
            var g = BaseGates.Instance;
            bool gated = BaseGates.Active && g.PitStop && g.Phase == GatePhase.Sealed;
            bool down = gated && g.PowerDown;
            float share = gated ? g.PowerShare : 1f;
            bool low = gated && !down && share <= g.config.lowPowerShare;
            Color c = down ? config.downColor : low ? config.lowColor : config.safeColor;

            if (powerRing != null)
            {
                // at power down the ring shows the refill towards the restore point
                powerRing.fillAmount = down ? Mathf.Clamp01(share / Mathf.Max(0.01f, g.config.restoreShare)) : share;
                powerRing.color = c;
            }
            if (track != null) track.color = new Color(c.r, c.g, c.b, config.trackAlpha);
            if (spinnerImage != null) spinnerImage.color = c;
            if (spinner != null) spinner.Rotate(0f, 0f, -(low || down ? config.spinSpeedAlarm : config.spinSpeed) * Time.deltaTime);
            if (glow != null)
            {
                float k = 0.5f + 0.5f * Mathf.Sin(Time.time * config.glowPulse * Mathf.PI * 2f * (low || down ? 3f : 1f));
                glow.color = new Color(c.r, c.g, c.b, Mathf.Lerp(config.glowAlpha.x, config.glowAlpha.y, k));
            }
            if (status != null)
            {
                int pct = Mathf.RoundToInt(share * 100f);
                string line = !gated ? config.statusSafe : down ? config.statusDown : string.Format(low ? config.statusLow : config.statusPower, pct);
                bool show = !string.IsNullOrEmpty(line);   // an empty text in the config hides the line (normal power shows none)
                if (status.gameObject.activeSelf != show) status.gameObject.SetActive(show);
                status.text = line;
                status.color = c;
            }

            // glitch: flicker and jitter, harder at power down
            float strength = down ? config.glitch * 2f : low ? config.glitch : 0f;
            if (emblem != null)
            {
                emblem.color = c;
                if (!homeSet) { emblemHome = emblem.rectTransform.anchoredPosition; homeSet = true; }
                bool jolt = strength > 0f && Mathf.PerlinNoise(Time.time * 9f, 0.3f) < strength * 0.6f;
                emblem.rectTransform.anchoredPosition = emblemHome + (jolt ? new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * config.glitchJitter : Vector2.zero);
            }
            if (strength <= 0f) return 1f;
            return Mathf.PerlinNoise(Time.time * 14f, 0.71f) < strength * 0.5f ? 0.35f : 1f;
        }
    }
}
