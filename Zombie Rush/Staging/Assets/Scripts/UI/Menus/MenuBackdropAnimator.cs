using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ZombieRush.UI
{
    /// Brings the lobby's still backdrop to life (on LobbyCanvas/Menu): a slow camera drift over the art (zoom and
    /// pan), two fog layers sliding across at different speeds, embers rising and fading, and the red warning lights
    /// flickering. Everything runs on unscaled time and only while the menu is shown. The fog and ember images are
    /// hand-placed children; embers are clones of one hidden template image.
    public class MenuBackdropAnimator : MonoBehaviour
    {
        [Header("Camera drift")]
        public RectTransform backdrop;
        [Tooltip("Zoom swings between 1 and this.")]
        public float zoom = 1.07f;
        [Tooltip("Pan reach, as a share of the backdrop's size (x, y).")]
        public Vector2 pan = new Vector2(0.015f, 0.01f);
        [Tooltip("Seconds for one slow drift cycle.")]
        public float driftPeriod = 26f;

        [Header("Fog")]
        public RawImage[] fog = new RawImage[0];
        [Tooltip("How fast each fog layer slides, texture widths per second (one per layer).")]
        public float[] fogSpeed = { 0.008f, -0.013f };
        [Tooltip("Fog opacity breathes between these.")]
        public Vector2 fogAlpha = new Vector2(0.18f, 0.32f);

        [Header("Embers")]
        [Tooltip("One ember (small glow image), kept hidden; cloned.")]
        public Image emberTemplate;
        public RectTransform emberArea;
        public int emberCount = 28;
        [Tooltip("Rise speed, share of the area's height per second (min, max).")]
        public Vector2 emberSpeed = new Vector2(0.03f, 0.08f);
        [Tooltip("Size as a share of the area's height (min, max).")]
        public Vector2 emberSize = new Vector2(0.004f, 0.011f);
        [Tooltip("Sideways sway, share of the area's width.")]
        public float emberSway = 0.012f;
        public Color emberColor = new Color(1f, 0.55f, 0.2f, 0.9f);

        [Header("Warning lights")]
        [Tooltip("Glow images over the art's red lights; they flicker.")]
        public Image[] lights = new Image[0];
        public Vector2 lightAlpha = new Vector2(0.25f, 0.85f);
        [Tooltip("Flicker speed.")]
        public float flickerSpeed = 7f;

        class Ember { public RectTransform rt; public Image img; public float x, y, speed, size, phase, life; }
        readonly List<Ember> embers = new List<Ember>();
        float t;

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
        }

        void Respawn(Ember e, bool anywhere)
        {
            e.x = Random.value;
            e.y = anywhere ? Random.value : -0.05f;
            e.speed = Random.Range(emberSpeed.x, emberSpeed.y);
            e.size = Random.Range(emberSize.x, emberSize.y);
            e.phase = Random.value * 10f;
            e.life = Random.Range(0.55f, 1.05f);   // fades out by this height
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            float w = 2f * Mathf.PI / Mathf.Max(1f, driftPeriod);
            if (backdrop != null)
            {
                float z = Mathf.Lerp(1f, zoom, 0.5f + 0.5f * Mathf.Sin(t * w));
                backdrop.localScale = new Vector3(z, z, 1f);
                var size = backdrop.rect.size;
                backdrop.anchoredPosition = new Vector2(Mathf.Sin(t * w * 0.7f) * pan.x * size.x, Mathf.Sin(t * w * 0.5f + 1f) * pan.y * size.y);
            }
            for (int i = 0; i < fog.Length; i++)
            {
                if (fog[i] == null) continue;
                var r = fog[i].uvRect;
                r.x = Mathf.Repeat(r.x + (i < fogSpeed.Length ? fogSpeed[i] : 0.01f) * dt, 1f);
                fog[i].uvRect = r;
                var c = fog[i].color;
                c.a = Mathf.Lerp(fogAlpha.x, fogAlpha.y, 0.5f + 0.5f * Mathf.Sin(t * 0.3f + i * 2f));
                fog[i].color = c;
            }
            if (emberArea != null)
            {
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
                    float s = e.size * area.y;
                    e.rt.sizeDelta = new Vector2(s, s);
                }
            }
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] == null) continue;
                float n = Mathf.PerlinNoise(t * flickerSpeed, i * 3.7f);
                var c = lights[i].color;
                c.a = Mathf.Lerp(lightAlpha.x, lightAlpha.y, n * n);
                lights[i].color = c;
            }
        }
    }
}
