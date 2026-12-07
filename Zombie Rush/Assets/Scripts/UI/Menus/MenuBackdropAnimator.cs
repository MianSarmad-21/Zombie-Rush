using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// Brings the lobby's painted city backdrop to life (on LobbyCanvas/Menu): a slow push-in over the art, rain
    /// falling in two layers, lightning strikes that flash the sky, fires and street lamps flickering, the soldiers'
    /// muzzle flashing in bursts, and embers rising. Runs on unscaled time. The effect images are hand-placed
    /// children of the backdrop (so they ride its drift); embers are clones of one hidden template image.
    public class MenuBackdropAnimator : MonoBehaviour
    {
        [Header("Push-in")]
        public RectTransform backdrop;
        [Tooltip("Zoom swings between 1 and this.")]
        public float zoom = 1.05f;
        [Tooltip("Pan reach, as a share of the backdrop's size (x, y).")]
        public Vector2 pan = new Vector2(0.01f, 0.006f);
        [Tooltip("Seconds for one slow drift cycle.")]
        public float driftPeriod = 30f;

        [Header("Rain")]
        public RawImage[] rain = new RawImage[0];
        [Tooltip("Texture repeats per second each rain layer moves (x, y), one per layer.")]
        public Vector2[] rainSpeed = { new Vector2(0.25f, 1.6f), new Vector2(0.18f, 1.1f) };

        [Header("Lightning")]
        [Tooltip("Full-screen flash over the art.")]
        public Image flash;
        [Tooltip("Bolt images; one shows with each strike.")]
        public Image[] bolts = new Image[0];
        [Tooltip("Seconds between strikes (min, max).")]
        public Vector2 strikeGap = new Vector2(4f, 9f);
        [Tooltip("Brightest flash opacity.")]
        public float flashAlpha = 0.35f;

        [Header("Fires")]
        public Image[] fires = new Image[0];
        public Vector2 fireAlpha = new Vector2(0.35f, 0.9f);
        public float fireSpeed = 6f;

        [Header("Street lamps and searchlight")]
        public Image[] lamps = new Image[0];
        public Vector2 lampAlpha = new Vector2(0.45f, 0.75f);
        public float lampSpeed = 1.5f;

        [Header("Muzzle flashes")]
        public Image[] muzzles = new Image[0];
        [Tooltip("Seconds between bursts (min, max), shots per burst (min, max) and shots per second.")]
        public Vector2 burstGap = new Vector2(1.2f, 3.5f);
        public Vector2Int burstShots = new Vector2Int(3, 7);
        public float shotsPerSecond = 11f;

        [Header("Embers")]
        [Tooltip("One ember (small glow image), kept hidden; cloned.")]
        public Image emberTemplate;
        public RectTransform emberArea;
        public int emberCount = 30;
        [Tooltip("Rise speed, share of the area's height per second (min, max).")]
        public Vector2 emberSpeed = new Vector2(0.03f, 0.08f);
        [Tooltip("Size as a share of the area's height (min, max).")]
        public Vector2 emberSize = new Vector2(0.004f, 0.010f);
        [Tooltip("Sideways sway, share of the area's width.")]
        public float emberSway = 0.012f;
        public Color emberColor = new Color(1f, 0.55f, 0.2f, 0.9f);

        class Ember { public RectTransform rt; public Image img; public float x, y, speed, size, phase, life; }
        class Gun { public float nextBurst, nextShot; public int shotsLeft; public float lit; }
        readonly List<Ember> embers = new List<Ember>();
        Gun[] guns = new Gun[0];
        float t, nextStrike, strikeAt = -10f;
        int bolt;

        void Awake()
        {
            if (emberTemplate != null)
            {
                emberTemplate.gameObject.SetActive(false);
                for (int i = 0; i < emberCount; i++)
                {
                    var img = Instantiate(emberTemplate, emberArea != null ? emberArea : (RectTransform)emberTemplate.transform.parent);
                    img.gameObject.SetActive(true);
                    img.raycastTarget = false;
                    var e = new Ember { rt = img.rectTransform, img = img };
                    Respawn(e, true);
                    embers.Add(e);
                }
            }
            guns = new Gun[muzzles.Length];
            for (int i = 0; i < guns.Length; i++) guns[i] = new Gun { nextBurst = Random.Range(burstGap.x, burstGap.y) };
            nextStrike = Random.Range(1.5f, strikeGap.y);
        }

        void Respawn(Ember e, bool anywhere)
        {
            e.x = Random.value;
            e.y = anywhere ? Random.value : -0.05f;
            e.speed = Random.Range(emberSpeed.x, emberSpeed.y);
            e.size = Random.Range(emberSize.x, emberSize.y);
            e.phase = Random.value * 10f;
            e.life = Random.Range(0.55f, 1.05f);
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            Drift();
            Rain(dt);
            Lightning();
            Flicker(fires, fireAlpha, fireSpeed, 1.6f);
            Flicker(lamps, lampAlpha, lampSpeed, 1f);
            Guns(dt);
            Embers(dt);
        }

        void Drift()
        {
            if (backdrop == null) return;
            float w = 2f * Mathf.PI / Mathf.Max(1f, driftPeriod);
            float z = Mathf.Lerp(1f, zoom, 0.5f + 0.5f * Mathf.Sin(t * w));
            backdrop.localScale = new Vector3(z, z, 1f);
            var size = backdrop.rect.size;
            backdrop.anchoredPosition = new Vector2(Mathf.Sin(t * w * 0.7f) * pan.x * size.x, Mathf.Sin(t * w * 0.5f + 1f) * pan.y * size.y);
        }

        void Rain(float dt)
        {
            for (int i = 0; i < rain.Length; i++)
            {
                if (rain[i] == null) continue;
                var s = i < rainSpeed.Length ? rainSpeed[i] : rainSpeed[rainSpeed.Length - 1];
                var r = rain[i].uvRect;
                r.x = Mathf.Repeat(r.x - s.x * dt, 1f);
                r.y = Mathf.Repeat(r.y + s.y * dt, 1f);
                rain[i].uvRect = r;
            }
        }

        void Lightning()
        {
            if (t >= nextStrike)
            {
                strikeAt = t;
                nextStrike = t + Random.Range(strikeGap.x, strikeGap.y);
                bolt = bolts.Length > 0 ? Random.Range(0, bolts.Length) : -1;
            }
            // a strike: a bright flash, a dip, a second flash, then it fades
            float s = t - strikeAt;
            float k = s < 0f ? 0f
                    : s < 0.06f ? 1f
                    : s < 0.12f ? 0.25f
                    : s < 0.2f ? 0.85f
                    : Mathf.Clamp01(1f - (s - 0.2f) / 0.45f) * 0.6f;
            if (flash != null) { var c = flash.color; c.a = flashAlpha * k; flash.color = c; }
            for (int i = 0; i < bolts.Length; i++)
            {
                if (bolts[i] == null) continue;
                var c = bolts[i].color;
                c.a = i == bolt ? Mathf.Clamp01(k * 1.4f) : 0f;
                bolts[i].color = c;
            }
        }

        void Flicker(Image[] imgs, Vector2 alpha, float speed, float sharpness)
        {
            for (int i = 0; i < imgs.Length; i++)
            {
                if (imgs[i] == null) continue;
                float n = Mathf.PerlinNoise(t * speed, i * 3.7f + 0.5f);
                var c = imgs[i].color;
                c.a = Mathf.Lerp(alpha.x, alpha.y, Mathf.Pow(n, sharpness));
                imgs[i].color = c;
            }
        }

        void Guns(float dt)
        {
            for (int i = 0; i < muzzles.Length && i < guns.Length; i++)
            {
                var g = guns[i];
                if (muzzles[i] == null) continue;
                if (g.shotsLeft <= 0 && t >= g.nextBurst) { g.shotsLeft = Random.Range(burstShots.x, burstShots.y + 1); g.nextShot = t; }
                if (g.shotsLeft > 0 && t >= g.nextShot)
                {
                    g.lit = 1f;
                    g.shotsLeft--;
                    g.nextShot = t + 1f / Mathf.Max(1f, shotsPerSecond) * Random.Range(0.85f, 1.2f);
                    if (g.shotsLeft == 0) g.nextBurst = t + Random.Range(burstGap.x, burstGap.y);
                    muzzles[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                }
                g.lit = Mathf.MoveTowards(g.lit, 0f, dt * 18f);
                var c = muzzles[i].color;
                c.a = g.lit;
                muzzles[i].color = c;
            }
        }

        void Embers(float dt)
        {
            if (emberArea == null) return;
            var area = emberArea.rect.size;
            foreach (var e in embers)
            {
                e.y += e.speed * dt;
                if (e.y > e.life) Respawn(e, false);
                float fade = Mathf.Clamp01(e.y / 0.1f) * Mathf.Clamp01((e.life - e.y) / 0.25f);
                float flick = 0.7f + 0.3f * Mathf.Sin(t * 9f + e.phase);
                e.img.color = new Color(emberColor.r, emberColor.g, emberColor.b, emberColor.a * fade * flick);
                float px = (e.x + Mathf.Sin(t * 1.3f + e.phase) * emberSway) * area.x;
                e.rt.anchorMin = e.rt.anchorMax = Vector2.zero;
                e.rt.pivot = new Vector2(0.5f, 0.5f);
                e.rt.anchoredPosition = new Vector2(px, e.y * area.y);
                float sz = e.size * area.y;
                e.rt.sizeDelta = new Vector2(sz, sz);
            }
        }
    }
}
